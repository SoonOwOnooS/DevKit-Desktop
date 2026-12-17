'use strict'
const {fs,path,file,inside}=require('../../app/core.cjs')
const {createCanvas,loadImage,ImageData}=require('@napi-rs/canvas')
const {parse}=require('../mesh/schema.cjs'),{surface}=require('../mesh/grid.cjs')
const {createChain}=require('../bones/chain.cjs')
const {prepare}=require('./paint.cjs')
const rigRoot=path.resolve(__dirname,'companion')
const read=f=>JSON.parse(fs.readFileSync(f,'utf8').replace(/^\uFEFF/,''))
const fmt='devkit-rig-1'
function check(test,msg='工程数据不完整。'){if(!test)throw Error(msg)}
function point(p){return Array.isArray(p)&&p.length===2&&p.every(n=>Number.isFinite(n)&&Math.abs(n)<1e5)}
// Full projects can key composite parents too. The old mesh-only
// interchange format remains limited to the original clothing groups.
function projectMesh(mesh){
 if(!mesh?.frames||mesh.format!=='bloom-mesh-2')return parse(mesh)
 const frames={},extra=[]
 let count=0
 for(const [k,frame] of Object.entries(mesh.frames)){
   check(frame&&typeof frame==='object'&&!Array.isArray(frame))
   frames[k]={...frame}
   for(const name of ['head','base','torso'])if(Object.hasOwn(frame,name)){
     const rows=frame[name]
     check(Array.isArray(rows))
     for(const row of rows)check(++count<=140000&&Array.isArray(row)&&row.length===8&&row[0]===name&&row[1]===0&&
       row.slice(1).every(x=>Number.isFinite(x)&&Math.abs(x)<=4000)&&row[4]>=16&&row[4]<=260&&row[7]===0)
     extra.push([k,name,rows]);delete frames[k][name]
   }
 }
 const data=parse({...mesh,frames})
 for(const [k,name,rows] of extra)data.frames[k][name]=rows
 return data
}
function validate(doc,parts){
 if(doc.bloom){
   const presets={},layers={}
   for(const [id,values] of Object.entries(doc.effects||{})){
     check(id!=='__proto__')
     if(id.startsWith('layer'))layers[id]=values
     else presets[id]=values
   }
   require('./effects.cjs').check(presets)
   require('./motion.cjs').check(layers,parts)
 }else require('./motion.cjs').check(doc.effects,parts)
 if(doc.clips){
  require('./clips.cjs').validate(doc,parts,validate)
 }
 check(Array.isArray(doc.chains)&&doc.chains.length>0&&doc.chains.length<=100)
 check(Array.isArray(doc.pairs)&&doc.pairs.length===parts.length&&doc.pairs.every((q,i)=>q===-1||Number.isInteger(q)&&q>=0&&q<parts.length&&q!==i&&doc.pairs[q]===i&&!doc.bloom),'正反面配对无效。')
 check(Array.isArray(doc.bindings)&&doc.bindings.length===parts.length&&doc.bindings.every(i=>Number.isInteger(i)&&i>=-1&&i<doc.chains.length))
 check(Number.isInteger(doc.pose)&&doc.pose>=0&&doc.pose<=100&&Array.isArray(doc.hidden)&&doc.hidden.every(i=>Number.isInteger(i)&&parts[i]))
 check(Number.isInteger(doc.layer)&&parts[doc.layer])
 for(const [index,chain] of doc.chains.entries()){
   check(typeof chain.name==='string'&&chain.keys?.length===3)
   if(chain.parent!=null){
     const {chain:up,joint,origin}=chain.parent
     check((!doc.bloom||index>=2)&&Number.isInteger(up)&&up>=0&&up<index&&[0,1,2].includes(joint)&&Array.isArray(origin)&&origin.length===3&&origin.every(Number.isFinite),'子骨链锚点无效。')
   }
   if(chain.fold!=null){
     check(doc.bloom&&index<2&&typeof chain.fold==='object'&&chain.fold[0]===0&&chain.fold[100]===100&&Object.entries(chain.fold).every(([k,v])=>/^(0|[1-9]\d?|100)$/.test(k)&&Number.isFinite(v)&&v>=0&&v<=100),'交叠动作轨道无效。')
   }
   if(chain.limits!=null)check(require("../bones/limits.cjs").valid(chain.limits),"骨链活动范围无效。")
   if(!doc.bloom||index>=2){
    check(chain.rest?.length===3&&chain.rest.every(point))
    for(let i=0;i<2;i++)check(Math.hypot(...chain.rest[i].map((x,j)=>x-chain.rest[i+1][j]))>=.01)
   }
   for(const track of chain.keys)for(const [key,p] of Object.entries(track))check(/^(0|[1-9]\d?|100)$/.test(key)&&point(p))
 }
 if(doc.mounts){
  check(typeof doc.mounts==='object'&&!Array.isArray(doc.mounts))
  for(const [id,at] of Object.entries(doc.mounts||{})){
    check(parts[id]?.id===Number(id)&&Array.isArray(at?.xy)&&at.xy.length===parts[id].src.length/2&&at.xy.every(v=>Number.isFinite(v)&&Math.abs(v)<1e5))
    if(at.arm)check(Array.isArray(at.arm)&&at.arm.length===3&&at.arm.every(point)&&at.arm.slice(1).every((v,i)=>Math.hypot(v[0]-at.arm[i][0],v[1]-at.arm[i][1])>.009))
  }
 }
 if(doc.bloom){
  check(doc.chains.length>=2)
  doc.mesh=projectMesh(doc.mesh)
 }else{
  let count=0
  for(const [key,tracks] of Object.entries(doc.mesh.frames)){
   check(/^(0|[1-9]\d?|100)$/.test(key))
   for(const [g,rows] of Object.entries(tracks)){
    check(parts.some(m=>m.group===g)&&Array.isArray(rows))
    for(const row of rows)check(++count<140000&&row.length===8&&row[0]===g&&row[1]===0&&row[4]>0&&row[7]===0&&row.slice(1).every(x=>Number.isFinite(x)&&Math.abs(x)<1e5))
   }
  }
 }
}
function fromPsd(src){
 const psd=require('ag-psd')
 psd.initializeCanvas(createCanvas,(w,h)=>new ImageData(w,h))
 const bytes=fs.readFileSync(src)
 const options={skipCompositeImageData:true,skipThumbnail:true}
 const info=psd.readPsd(bytes,{...options,skipLayerImageData:true})
 let sum=0,n=0
 function scan(tree){for(const item of tree.children||[]){
   if(item.children)scan(item)
   else {sum+=(item.right-item.left)*(item.bottom-item.top);n++}
 }}
 scan(info);check(n<=300&&sum<=100000000,'PSD 超过 300 层或图层总面积超过 1 亿像素。请先精简素材。')
 const d=psd.readPsd(bytes,options),images=[]
 function walk(tree,prefix='',hidden=false,alpha=1){
  for(const l of tree.children||[]){
   const name=prefix+(l.name||'图层'),hide=hidden||!!l.hidden,opacity=alpha*(l.opacity??1)
   if(l.children)walk(l,name+' / ',hide,opacity)
   else if(l.canvas&&l.right>l.left&&l.bottom>l.top)images.push({name,x:l.left,y:l.top,hidden:hide,opacity,png:l.canvas.toBuffer('image/png').toString('base64')})
  }
 }
 walk(d)
 check(images.length,'没有可导入的像素图层。')
 return {images,width:d.width,height:d.height,notice:'按像素层导入。复杂蒙版、剪贴、混合和图层效果可能与 PSD 有差异。'}
}
async function load(input){
 let obj,raw,src,origin
 if(input==='atlas'){obj=read(path.join(__dirname,'examples/atlas/atlas.rig.json'));origin='星澜'}
 else if(input==='arm-fold'){obj=read(path.join(__dirname,'../bones/examples/arm-fold.rig.json'));origin='双手交叠'}
 else if(input==='devkit'||input==='bloom'){obj=read(path.join(rigRoot,'pose.json'));origin='DevKit'}
 else{
  src=file(path.resolve(input));origin=path.basename(src)
  check(fs.statSync(src).size<=512*1024*1024,'单个输入文件上限为 512 MB。')
  if(/\.json$/i.test(src))obj=read(src)
  else if(/\.psd$/i.test(src))raw=fromPsd(src)
  else if(/\.(?:png|webp|jpg|jpeg)$/i.test(src)){
   const im=await loadImage(fs.readFileSync(src))
   check(im.width*im.height<=36000000,'单幅位图上限为 3600 万像素。')
   const c=createCanvas(im.width,im.height);c.getContext('2d').drawImage(im,0,0)
   raw={width:im.width,height:im.height,images:[{name:origin,x:0,y:0,png:c.toBuffer('image/png').toString('base64')}]}
  }else throw Error('请选择工程 JSON、分层 PSD 或 PNG、JPG、WebP。')
 }
 const saved=obj?.format===fmt, bloom=saved?obj.profile==='bloom':!!obj
 if(bloom&&!saved)check(/^bloom-mesh-[12]$/.test(obj.format),'无法识别工程格式。')
 if(saved)check(['bloom','layers'].includes(obj.profile),'未知的工程配置。')
 const asset=bloom?{width:2048,height:3072,images:read(path.join(rigRoot,'assets','rig.json'))}:saved?obj.assets:raw
 const {width,height,images}=asset
 check(Number.isInteger(width)&&Number.isInteger(height)&&width>0&&height>0&&width<=40000&&height<=40000)
 check(Array.isArray(images)&&images.length>0&&images.length<=300)
 const parts=[]
 let area=0
 for(const [i,l] of images.entries()){
  check(point([l.x,l.y])&&(bloom||typeof l.name==='string'))
  if(!bloom)check(!l.type&&!l.s&&(l.opacity==null||Number.isFinite(l.opacity)&&l.opacity>=0&&l.opacity<=1))
  const bytes=bloom?fs.readFileSync(path.join(rigRoot,'assets',l.file)):Buffer.from(l.png,'base64')
  check(bytes.toString('ascii',1,4)==='PNG'&&(area+=bytes.readUInt32BE(16)*bytes.readUInt32BE(20))<=100000000,'图层图片无效或总面积超限。')
  const im=await loadImage(bytes),w=im.width,h=im.height
  check(w>0&&h>0&&(!bloom||w===l.w&&h===l.h))
  const ctx=createCanvas(w,h).getContext('2d');ctx.drawImage(im,0,0)
  const image=prepare({width:w,height:h,pixels:ctx.getImageData(0,0,w,h).data},l.type)
  parts.push(surface(l,image,bloom,i))
 }
 const first=parts.find(m=>!images[m.id].hidden)||parts[0]
 const mesh=bloom?(saved?projectMesh(obj.mesh):parse(obj)):saved?obj.mesh:{frames:{}}
 const doc=saved?{...obj,bloom,mesh}:{format:fmt,profile:bloom?'bloom':'layers',bloom,name:origin,pose:mesh.pose??0,
  layer:bloom?parts.find(m=>m.group===mesh.active&&m.face===1)?.id??17:first.id,
  mesh,bindings:parts.map(m=>bloom?(m.s===1?0:m.s===-1?1:-1):(parts.length===1?0:-1)),
  chains:bloom?['左臂','右臂'].map(name=>({name,keys:[{},{},{}]})):[createChain('骨链 1',first.x,first.y,first.w,first.h)],
  hidden:images.flatMap((l,i)=>l.hidden?[i]:[])}
 const assets=bloom?null:asset
 if(bloom)doc.effects??=require('./effects.cjs').defaults()
 else doc.effects??={}
 require('./clips.cjs').init(doc)
 doc.pairs??=parts.map(()=>-1)
 delete doc.assets
 validate(doc,parts)
 return {doc,parts,assets,width,height,origin,notice:asset.notice||''}
}
module.exports={load,check,validate,read}
