'use strict'
const fs=require('node:fs'),path=require('node:path'),{once}=require('node:events')
const {loadImage,createCanvas}=require('@napi-rs/canvas')
const {prepare,raster}=require('../../tools/character/paint.cjs')
const base=path.resolve(__dirname,'../../tools/character/companion')
const read=file=>JSON.parse(fs.readFileSync(path.join(base,file),'utf8'))
const trailingHair=new Set(['back','backSh','flowL','flowR','plaitL','plaitR','plaitLs','plaitRs'])
// Apply drag to the freshly sampled pet, before either renderer packs the
// vertices. The body pivots at the shoulders. The hair roots stay attached.
function swayPet(parts,sway){
 if(!Array.isArray(sway)||sway.length!==3||!sway.every(Number.isFinite))return
 const [side,vertical,lag]=sway.map(v=>Math.min(1,Math.max(-1,v)))
 const angle=.0175*side,cs=Math.cos(angle),sn=Math.sin(angle)
 for(const {key,v} of parts){
   const hair=trailingHair.has(key)
   const badge=key==='tag'||key==='tagSh',watch=key==='time'||key==='timeSh'
   const hinge=lag*(badge ? .096 : watch ? .071 : 0)
   const c=Math.cos(hinge),s=Math.sin(hinge),ox=badge?1031:1009,oy=badge?757:1179
   for(let j=0;j<v.length;j+=4){
     let x=v[j],y=v[j+1]
     if(hair)x-=Math.max(0,y-475)*.025*lag
     if(hinge){
       const dx=x-ox,dy=y-oy
       x=ox+dx*c-dy*s;y=oy+dx*s+dy*c
     }
     x-=1015;y-=780
     v[j]=1015+x*cs-y*sn
     v[j+1]=780+x*sn+y*cs-10*vertical
   }
 }
}
async function loadPart(p){
 const {w,h}=p
  const img=await loadImage(fs.readFileSync(path.join(base,'assets',p.file)))
  if(img.width!==w||img.height!==h)throw Error('Invalid texture '+p.key)
  const c=createCanvas(w,h),g=c.getContext('2d');g.drawImage(img,0,0)
  p.image=prepare({width:w,height:h,pixels:g.getImageData(0,0,w,h).data},p.type)
}
async function open(full=false,includeLegs=false){
 const parts=read('assets/main.json').filter(a=>full||includeLegs||a.key!=='legs')
 const preset=read('pose.json')
 const look=require("./gaze.cjs")(parts)
 const sample=require('./companion-motion.cjs')(parts,{...preset,pose:full?100:0})
 let bytes=0
 for(const p of parts){
  await loadPart(p)
  p.n=p.nx;p.k=p.ny;p.pos=p.v;p.opacity=1;p.offset=bytes;bytes+=p.v.byteLength
 }
 const packet=Buffer.alloc(bytes+parts.length)
 // Keep texture coordinates on the renderer and transmit XY at 1/16 art-pixel
 // precision. Out-of-range geometry can still use the full XYUV path.
 const shortBytes=bytes/4,compact=Buffer.alloc(shortBytes+parts.length)
 const coords=new Uint16Array(compact.buffer,compact.byteOffset,shortBytes/2)
 let primed=false
 function pack(){
   let j=0
   for(let index=0;index<parts.length;index++){
     const {v,opacity}=parts[index]
     for(let i=0;i<v.length;i+=4){
       const x=Math.round(v[i]*16)+4096,y=Math.round(v[i+1]*16)+4096
       if((x|y)>>>16)return false
       coords[j++]=x;coords[j++]=y
     }
     compact[shortBytes+index]=opacity>.22?1:0
   }
   return true
 }
 const tex=parts.map(p=>({w:p.w,h:p.h,n:p.n,k:p.k,opacity:1}))
 const closed=parts.find(p=>p.key==='rest'),speaking=parts.find(p=>p.key==='speak')
 function articulate(amount){
   const lip=Math.min(1,Math.max(0,Number(amount)||0))
   closed.opacity=lip>0.07?0:1
   speaking.opacity=1-closed.opacity
   if(!speaking.opacity)return
   // The pose sampler rebuilds the mouth quad in head space every frame.
   const v=speaking.v
   let x=0,y=0
   for(let i=0;i<v.length;i+=4){x+=v[i];y+=v[i+1]}
   x*=4/v.length;y*=4/v.length
   for(let i=0;i<v.length;i+=4){
     v[i]=x+(v[i]-x)*(.84+.2*lip)
     v[i+1]=y+(v[i+1]-y)*(.33+1.28*lip)
   }
 }

 let lastView,blinkAt=-1
 function frame(t,aim,turn,box,w,h,gpu,packed=false,lip=0,folded,wide,sway){
   const [gx,gy,hx,hy]=Array.isArray(aim)?aim:[0,0,1010,520]
   // Only the first presented frame of a change cues the existing blink.
   const view=typeof wide==='boolean'?wide:folded
   const blink=typeof view==='boolean'&&typeof lastView==='boolean'&&view!==lastView&&t-blinkAt>.45
   if(blink)blinkAt=t
   lastView=view
   const m=sample(t,turn,hx,hy,blink,undefined,folded)
   look(m.dt,m.blink,gx,gy)
   articulate(lip)
   if(full&&sway)swayPet(parts,sway)
   if(!gpu)return [m,raster(parts,box,w,h,p=>p.opacity>.01)]
   if(packed&&primed&&pack())return [m,compact]
   primed=true
   for(let i=0;i<parts.length;i++){
     const p=parts[i]
     packet.set(new Uint8Array(p.v.buffer,p.v.byteOffset,p.v.byteLength),p.offset)
     packet[bytes+i]=p.opacity>.22?1:0
   }
   return [m,packet]
 }
 return {tex,parts,frame}
}
async function serve(){
 const rl=require('node:readline').createInterface({input:process.stdin,crlfDelay:Infinity})
 let scene
 for await(const line of rl){
   let meta,buffers=[]
   try{
     const q=JSON.parse(line)
     if(q.open && q.t==null){
       scene=await open(q.full===true,q.includeLegs===true);meta={info:{},textures:q.gpu?scene.tex:null}
       if(q.gpu)buffers=scene.parts.map(p=>p.image.pixels)
     }else{
       const {t,aim,turn,box,w,h,gpu}=q
       if(!(w>0&&h>0&&w*h<=4000000&&box.length===4&&box.every(Number.isFinite)))throw Error('Invalid viewport')
       const [m,pixels]=scene.frame(t,aim,turn,box,w,h,gpu,q.packed,q.lip,q.folded,q.wide,q.sway)
       meta={W:w,H:h,box:gpu?box:null,size:pixels.byteLength,blink:m.blink}
       buffers=[pixels]
     }
   }catch(e){meta={error:e.message};buffers=[]}
   const data=Buffer.from(JSON.stringify(meta)),prefix=Buffer.alloc(4);prefix.writeInt32LE(data.length)
   for(const b of [prefix,data,...buffers])if(!process.stdout.write(b))await once(process.stdout,'drain')
 }
}
if(require.main===module)serve().catch(()=>{process.exitCode=1})
module.exports={open,loadPart}
