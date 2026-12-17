'use strict'
// Exchange rest-pose pixels only. The rig snapshot is taken at the moment
// of applying paint, so changes to the animation since opening paint survive.
const fs=require('node:fs'),path=require('node:path')
const {createCanvas,loadImage,ImageData}=require('@napi-rs/canvas')
const root=path.resolve(__dirname,'../../tools/character/companion/assets')
const rig=require(path.join(root,'rig.json')),detail=require(path.join(root,'main.json'))
const check=(ok,msg)=>{if(!ok)throw Error(msg)}
const detailNames={back:'后发',flowL:'左侧发',flowR:'右侧发',backSh:'后发投影',legs:'腿部',collar:'衣领',face:'脸',rest:'嘴',speak:'口型',hat:'帽子',brows:'眉毛',eyeL:'左眼',eyeR:'右眼',tag:'吊牌',cap:'刘海',plaitL:'左辫',plaitR:'右辫'}
function slots(project){
 if(project.profile!=='bloom')return project.assets.images.map((p,i)=>({...p,owner:i}))
 const cut=detail.findIndex(d=>d.key==='mantle'),top=detail.findIndex(d=>d.key==='collar')
 return rig.flatMap((p,owner)=>{
   const pieces=p.type==='base'?detail.slice(0,cut):p.type==='head'?detail.slice(top):[p]
   return pieces.map(item=>({...item,owner,slot:item.key?'part_'+item.key:'rig_'+owner,
      name:detailNames[item.key]||item.key||p.type,png:project.paintTextures?.[item.key?'part_'+item.key:'rig_'+owner]}))
 })
}
function bytes(p){return p.png?Buffer.from(p.png,'base64'):fs.readFileSync(path.join(root,p.file))}
async function decode(p){
 const blob=bytes(p)
 check(blob.length>24&&blob.toString('ascii',1,4)==='PNG'&&blob.readUInt32BE(16)*blob.readUInt32BE(20)<=36000000,'无效的部件贴图')
 const image=await loadImage(blob),w=image.width,h=image.height
 check(!p.file||w===p.w&&h===p.h,'部件尺寸不匹配')
 const ctx=createCanvas(w,h).getContext('2d');ctx.drawImage(image,0,0)
 return {w,h,ctx}
}
function swap(raw){for(let i=0;i<raw.length;i+=4){let v=raw[i];raw[i]=raw[i+2];raw[i+2]=v}return raw}
function dimensions(project){return project.profile==='bloom'?{width:2048,height:3072}:{width:project.assets.width,height:project.assets.height}}
async function unpack(project,file){
 const doc={...dimensions(project),layers:[]}
 check(doc.width*doc.height<=24000000&&Math.max(doc.width,doc.height)<=12000,'角色超过绘画区的尺寸上限')
 for(const p of slots(project)){
   const {w,h,ctx}=await decode(p)
   fs.writeFileSync(file(doc.layers.length+'.raw'),swap(Buffer.from(ctx.getImageData(0,0,w,h).data)))
   doc.layers.push({name:p.name,ownerId:p.owner,x:p.x,y:p.y,w,h,opacity:p.opacity??1,visible:!project.hidden.includes(p.owner)&&p.key!=='speak'})
 }
 fs.writeFileSync(file('layers.json'),JSON.stringify(doc))
}
async function apply(project,file){
 const input=JSON.parse(fs.readFileSync(file('layers.json')))
 const list=slots(project),base=dimensions(project)
 check(input.width===base.width&&input.height===base.height,'画布尺寸已改变。请撤销裁剪后再回传，或另存为分层 PSD。')
 check(input.layers.length===list.length,'部件数量已改变，无法按原绑定回传。')
 const bloom=project.profile==='bloom',rebuild=new Set()
 for(const [i,l] of input.layers.entries()){
   const p=list[i],{w,h,ctx}=await decode(p)
   const original=Buffer.from(ctx.getImageData(0,0,w,h).data)
   const raw=swap(fs.readFileSync(file(i+'.raw')))
   check(raw.length===l.w*l.h*4,'图层像素不完整')
   // Keep the old mesh rectangle, regardless of the painting tile padding.
   let x=p.x,y=p.y,end=x+w,bottom=y+h
   for(let j=0;j<l.h;j++)for(let k=0;k<l.w;k++){
     if(!raw[(j*l.w+k)*4+3])continue
     const a=k+l.x,b=j+l.y
     if(a<x)x=a;if(a>=end)end=a+1;if(b<y)y=b;if(b>=bottom)bottom=b+1
   }
   const cols=end-x,rows=bottom-y
   check(cols*rows<=36000000,'补图范围过大')
   check(!(bloom||project.mounts?.[p.owner])||cols===w&&rows===h,'「'+l.name+'」超出已绑定的贴图范围。请收回边缘或使用锁透明后再回传。')
   const rgba=Buffer.alloc(cols*rows*4)
   const first=Math.max(l.x,x),last=Math.min(l.x+l.w,end)
   if(first<last)for(let j=Math.max(l.y,y);j<Math.min(bottom,l.y+l.h);j++){
     const off=((j-l.y)*l.w+first-l.x)*4
     raw.copy(rgba,((j-y)*cols+first-x)*4,off,off+(last-first)*4)
   }
   if(bloom&&l.opacity!==1)for(let k=3;k<rgba.length;k+=4)rgba[k]=Math.round(rgba[k]*l.opacity)
   const changed=cols!==w||rows!==h||!original.equals(rgba)
   if(!bloom){
     const entry=project.assets.images[p.owner]
     entry.opacity=l.opacity
     const name=[...(l.groups||[]),l.name].join(' / ')
     if(name!==p.name)entry.name=name
   }
   if(!changed)continue
   const canvas=createCanvas(cols,rows)
   canvas.getContext('2d').putImageData(new ImageData(new Uint8ClampedArray(rgba.buffer,rgba.byteOffset,rgba.length),cols,rows),0,0)
   const png=canvas.toBuffer('image/png').toString('base64')
   if(bloom){
     project.paintTextures??={}
     project.paintTextures[p.slot]=png
     if(p.key)rebuild.add(p.owner)
   }else Object.assign(project.assets.images[p.owner],{x,y,png})
 }
 // A head or hair parent uses one composite in the mesh editor, then
 // separate live pieces in playback. Rebuild only the changed parents.
 for(const id of rebuild){
   const host=rig[id],c=createCanvas(host.w,host.h),ctx=c.getContext('2d')
   for(const item of slots(project))if(item.owner===id&&item.key!=='speak')
     ctx.drawImage(await loadImage(bytes(item)),item.x-host.x,item.y-host.y)
   project.paintTextures['rig_'+id]=c.toBuffer('image/png').toString('base64')
 }
 project.layer=list[input.current].owner
 return project
}
async function applyBuiltIn(session,sheets){
 const overrides=session.doc.paintTextures
 if(!overrides)return
 const {prepare}=require('../../tools/character/paint.cjs')
 const {surface}=require('../../tools/mesh/grid.cjs')
 for(const part of [...session.parts,...sheets]){
   const key=part.owner?'part_'+part.key:'rig_'+part.id,png=overrides[key]
   if(!png)continue
   const spec=part.owner?part:rig[part.id]
   check(typeof png==='string','补图数据无效')
   const data=Buffer.from(png,'base64')
   check(data.length>24&&data.readUInt32BE(16)===spec.w&&data.readUInt32BE(20)===spec.h,'补图尺寸已改变')
   const {w,h,ctx}=await decode({...spec,png})
   part.image=prepare({width:w,height:h,pixels:ctx.getImageData(0,0,w,h).data},spec.type)
   if(!part.owner)part.cover=surface(spec,part.image,true,part.id).cover
 }
}
module.exports={applyBuiltIn}
async function main(){
 const [mode,dir,src]=process.argv.slice(2),file=name=>path.join(dir,name)
 const {Session}=require('../../tools/character/session.cjs')
 if(mode==='paint-create'){
   const meta=JSON.parse(fs.readFileSync(file('layers.json')))
   const s=await Session.open(src)
   check(s.parts.length===meta.layers.length,'有图层未能传入。请检查空图层及图层范围。')
   s.doc.name=meta.name;s.doc.layer=meta.current
   s.save(file('next.rig.json'),'project')
   return
 }
 const project=JSON.parse(fs.readFileSync(src))
 if(mode==='paint-read')return unpack(project,file)
 check(mode==='paint-apply','未知的工作室操作')
 const next=await apply(project,file)
 fs.writeFileSync(file('next.rig.json'),JSON.stringify(next),{flag:'wx'})
}
if(require.main===module)main().catch(e=>{console.error(e.message);process.exitCode=1})
