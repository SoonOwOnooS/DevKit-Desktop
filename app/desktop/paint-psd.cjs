'use strict'
// Exchange cropped, straight-alpha BGRA planes with the native paint workspace.
// This helper writes a new normal-blend PSD and never writes into the input.
const fs=require('fs'),path=require('path')
const {readPsd,writePsdBuffer,initializeCanvas}=require('ag-psd')
const {createCanvas,ImageData}=require('@napi-rs/canvas')
initializeCanvas(createCanvas,(w,h)=>new ImageData(w,h))
const [mode,dir,input]=process.argv.slice(2)
const file=name=>path.join(dir,name)
function checkSize(w,h){
 if(!Number.isInteger(w)||!Number.isInteger(h)||w<1||h<1||w*h>24000000||w>12000||h>12000)throw Error('画布超出 2400 万像素或单边 12000 像素限制。')
}
function unpack(){
 const bytes=fs.readFileSync(input)
 const summary=readPsd(bytes,{skipThumbnail:true,skipLayerImageData:true,skipCompositeImageData:true})
 checkSize(summary.width,summary.height)
 if(summary.bitsPerChannel!==8||summary.colorMode!==3)throw Error('请先转为 8 位 RGB 模式。')
 let pixels=0,count=0
 function scan(items){
   for(const x of items||[]){
     if(x.children)scan(x.children)
     else{pixels+=(x.right-x.left)*(x.bottom-x.top);count++}
   }
 }
 scan(summary.children)
 if(pixels>110000000||count>650)throw Error('图层过大，请分组导入。')
 const src=readPsd(bytes,{useImageData:true,skipThumbnail:true,skipCompositeImageData:count>0})
 const out={width:src.width,height:src.height,layers:[],complex:false,masked:false}
 function walk(items,groups=[],masks=[],opacity=1,hidden=false){
  for(const x of items){
   if(x.effects||x.clipping||x.vectorMask||x.adjustment||x.text||x.placedLayer||x.blendMode&&!['normal','pass through'].includes(x.blendMode))out.complex=true
   const strength=opacity*(x.opacity??1),hide=hidden||!!x.hidden
   const active=x.mask&&!x.mask.disabled&&x.mask.imageData?[...masks,x.mask]:masks
   if(x.children){walk(x.children,[...groups,x.name||'组'],active,strength,hide);continue}
   const data=x.imageData
   if(!data&&(x.adjustment||x.text))out.complex=true
   const w=data?.width||1,h=data?.height||1
   const info={name:x.name||'图层',x:x.left||0,y:x.top||0,w,h,opacity:strength,visible:!hide,groups}
   const rgba=data?.data||new Uint8Array(4)
   const plane=Buffer.from(rgba.buffer,rgba.byteOffset,rgba.byteLength)
   if(plane.length!==w*h*4)throw Error('此通道格式暂不支持。')
   for(let i=0;i<plane.length;i+=4){const v=plane[i];plane[i]=plane[i+2];plane[i+2]=v}
   // Keep a layer's raster mask editable. Group masks still need flattening
   // because the workspace displays individual planes.
   const local=mode==='read-layers'&&x.mask?.imageData?x.mask:null
   for(const mask of local?[...masks,local]:masks){
     const own=mask===local
     const raw=own?Buffer.alloc(w*h):null
     if(!own)out.masked=true
     const m=mask.imageData
     for(let j=0;j<h;j++)for(let i=0;i<w;i++){
       const u=info.x+i-mask.left,v=info.y+j-mask.top
       const alpha=u>=0&&v>=0&&u<m.width&&v<m.height?m.data[(v*m.width+u)*4]:(mask.defaultColor??255)
       const k=(j*w+i)*4+3
       if(own)raw[j*w+i]=alpha
       else plane[k]=Math.round(plane[k]*alpha/255)
     }
     if(own){
       info.hasMask=true;info.maskOff=!!mask.disabled
       fs.writeFileSync(file(out.layers.length+'.mask'),raw)
     }
   }
   fs.writeFileSync(file(out.layers.length+'.raw'),plane)
   out.layers.push(info)
  }
 }
 walk(count?src.children:[{name:'背景',imageData:src.imageData}])
 fs.writeFileSync(file('layers.json'),JSON.stringify(out))
}
function pack(){
 const data=JSON.parse(fs.readFileSync(file('layers.json'),'utf8'))
 checkSize(data.width,data.height)
 const root={width:data.width,height:data.height,children:[]}
 const canvas=createCanvas(root.width,root.height),ctx=canvas.getContext('2d')
 data.layers.forEach((x,i)=>{
   const buf=fs.readFileSync(file(i+'.raw'))
   if(buf.length!==x.w*x.h*4)throw Error('图层像素不完整。')
   for(let n=0;n<buf.length;n+=4){const t=buf[n+2];buf[n+2]=buf[n];buf[n]=t}
   const imageData=new ImageData(new Uint8ClampedArray(buf.buffer,buf.byteOffset,buf.byteLength),x.w,x.h)
   let parent=root
   for(const name of x.groups||[]){
     const last=parent.children.at(-1)
     if(!last?.children||last.name!==name)parent.children.push({name,children:[],opened:true})
     parent=parent.children.at(-1)
   }
   const layer={name:x.name,left:x.x,top:x.y,opacity:x.opacity,hidden:!x.visible,imageData}
   let shown=imageData
   if(x.hasMask){
     const raw=fs.readFileSync(file(i+'.mask'))
     if(raw.length!==x.w*x.h)throw Error('图层蒙版数据不完整。')
     const mono=new ImageData(x.w,x.h)
     if(!x.maskOff)shown=new ImageData(new Uint8ClampedArray(imageData.data),x.w,x.h)
     for(let p=0;p<raw.length;p++){
       const k=p*4
       mono.data[k]=mono.data[k+1]=mono.data[k+2]=raw[p];mono.data[k+3]=255
       if(!x.maskOff)shown.data[k+3]=Math.round(imageData.data[k+3]*raw[p]/255)
     }
     layer.mask={left:x.x,top:x.y,right:x.x+x.w,bottom:x.y+x.h,defaultColor:255,disabled:!!x.maskOff,imageData:mono}
   }
   parent.children.push(layer)
   if(x.visible){
     const surface=createCanvas(x.w,x.h)
     surface.getContext('2d').putImageData(shown,0,0)
     ctx.globalAlpha=x.opacity;ctx.drawImage(surface,x.x,x.y)
   }
 })
 root.imageData=ctx.getImageData(0,0,root.width,root.height)
 fs.writeFileSync(file('result.psd'),writePsdBuffer(root),{flag:'wx'})
}
function brushes(){
 const {readAbr}=require('ag-psd')
 const pack=path.basename(input,path.extname(input))
 if(fs.statSync(input).size>256*1024*1024)throw Error('笔刷包超过 256 MB，请拆分导入。')
 const {brushes,samples,patterns}=readAbr(fs.readFileSync(input),{totalMemoryLimit:384*1024*1024})
 const bitmap=new Map(samples.map(x=>[x.id,x]))
 const list=[]
 let bytes=0
 for(const b of brushes){
   const s=b.shape
   if(!s||!['computed','sampled'].includes(s.type))continue
   const m=bitmap.get(s.sampledData)
   if(!m&&s.type==='sampled')continue
   const tip={group:(b.group?.length?b.group:[pack]).join(' / '),name:b.name||s.name||pack+' '+(list.length+1),kind:'abr',
     diameter:Math.round(Math.min(300,Math.max(1,s.size||30))),hardness:Math.round(100*(s.hardness??1)),density:100,
     aspect:Math.max(.03,s.roundness||1),angle:s.angle||0,spacing:s.spacingOn?Math.min(4,Math.max(.03,s.spacing||.1)):.08}
   tip.minSize=b.shapeDynamics?.sizeDynamics?.control==='pen pressure'?b.shapeDynamics.minimumDiameter??0:1
   tip.minFlow=b.transfer?.opacityDynamics?.control==='pen pressure'?b.transfer.opacityDynamics.minimum??0:1
   const tex=b.texture,pattern=tex&&patterns.find(p=>p.id===tex.id)
   if(pattern){
     const {w,h}=pattern.bounds
     tip.tw=Math.max(1,Math.min(512,Math.round(w*tex.scale)))
     tip.th=Math.max(1,Math.min(512,Math.round(h*tex.scale)))
     const noise=Buffer.alloc(tip.tw*tip.th)
     for(let y=0;y<tip.th;y++)for(let x=0;x<tip.tw;x++){
       const v=pattern.data[(Math.floor(y*h/tip.th)*w+Math.floor(x*w/tip.tw))*4]
       noise[y*tip.tw+x]=Math.round(255-(tex.invert?v:255-v)*tex.depth)
     }
     fs.writeFileSync(file(list.length+'.grain'),noise)
   }
   if(m){
     const {w,h}=m.bounds,scale=Math.max(1,w/1024,h/1024)
     if(w<1||h<1)continue
     tip.w=Math.max(1,Math.round(w/scale));tip.h=Math.max(1,Math.round(h/scale))
     const raw=Buffer.alloc(tip.w*tip.h)
     bytes+=raw.length
     if(bytes>64*1024*1024||list.length>=1000)throw Error('笔刷包过大，请分组导入。')
     for(let y=0;y<tip.h;y++)for(let x=0;x<tip.w;x++){
       const u=Math.floor((s.flipX?tip.w-x-.5:x+.5)*w/tip.w)
       const v=Math.floor((s.flipY?tip.h-y-.5:y+.5)*h/tip.h)
       raw[y*tip.w+x]=m.alpha[v*w+u]
     }
     const dual=bitmap.get(b.dualBrush?.shape?.sampledData)
     if(dual&&b.dualBrush.blendMode==='overlay'){
       for(let y=0;y<tip.h;y++)for(let x=0;x<tip.w;x++){
         const k=y*tip.w+x
         const v=dual.alpha[Math.floor(y*dual.bounds.h/tip.h)*dual.bounds.w+Math.floor(x*dual.bounds.w/tip.w)]/255
         const a=raw[k]/255
         raw[k]=Math.round(255*(a<.5?2*a*v:1-2*(1-a)*(1-v)))
       }
     }
     fs.writeFileSync(file(list.length+'.tip'),raw)
   }
   list.push(tip)
 }
 if(!list.length)throw Error('没有可读取的圆头或采样笔尖。')
 fs.writeFileSync(file('tips.json'),JSON.stringify(list))
}
try{
 if(mode==='abr')brushes()
 else if(mode==='read'||mode==='read-layers')unpack()
 else if(mode==='write')pack()
 else throw Error('未知的图层读写操作。')
}catch(e){console.error(e.message);process.exitCode=1}
