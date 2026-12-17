'use strict'
// A private child process per native window. No TCP port or resident daemon.
const {Session}=require('./session.cjs')
const {phase,duration,poseClock,armEase,armDuration}=require('../bones/fold.cjs')
const {once}=require('node:events')
const {check}=require('./project.cjs')
let session,details,liveFrame=false,clock=0,oldTime=0,dir=1
// Mesh and skeleton keys already ease at the ends. Advance linearly through
// each authored leg, then hold only the pose while secondary effects continue.
const layerHold=.5
function layerClock(p,d,seconds){
 if(p===0)return 0
 if(p===100)return seconds+layerHold
 return d<0?seconds+layerHold+seconds*(1-p/100):seconds*(p/100)
}
function layerPose(time,seconds){
 const leg=seconds+layerHold,t=time%(2*leg)
 if(t<seconds)return 100*(t/seconds)
 if(t<leg)return 100
 if(t>=leg+seconds)return 0
 return 100*Math.max(0,1-(t-leg)/seconds)
}
async function request(q){
 if(q.open){
   const next=await Session.open(q.open)
   const info=next.info()
   for(const m of next.parts)info.layers[m.id].thumb=require("./thumbnail.cjs")(m)
   details=next.doc.bloom?await require("../../app/desktop/studio-face.cjs")(next):null
   info.tracks=[...(details?.tracks||[]),...require('./motion.cjs').tracks(next.parts)]
   const textureParts=details?.layers||next.parts
   session=next;liveFrame=false;dir=session.doc.pose===100?-1:1
   const textures=q.gpu?textureParts.map(m=>({w:m.image.width,h:m.image.height,n:m.n,k:m.k,opacity:m.opacity})):null
   return [{info,state:session.state(),textures},null,textures?textureParts.map(m=>m.image.pixels):null]
 }
 const s=session
 check(s,'请先打开工程。')
 if(q.save){
   const {target,kind}=q.save
   check(['preset','png','project'].includes(kind)&&((kind==='png'&&/\.png$/i.test(target))||(kind!=='png'&&/\.json$/i.test(target))),'请检查保存类型和扩展名。')
   s.save(target,kind,true,kind==='png'&&liveFrame?{frame:details||true}:{})
   return [{state:s.state(),saved:true}]
 }
 if(q.edits)for(const op of q.edits)s.change(op)
 const before=s.doc
 try{
   if(q.edit)s.change(q.edit,q.preview,!!q.view)
   const view=q.view
   if(!view)return [{state:s.state()}]
   let p=s.doc.pose
   let finished=false
   if(q.runtime){
     const {elapsed,origin,goal,direction,dt}=q.runtime
     view.dt=dt
     if(!s.doc.bloom||s.doc.loop){
       const seconds=s.doc.seconds
       if(goal<0)p=elapsed===0?origin:layerPose(layerClock(origin,direction,seconds)+elapsed,seconds)
       else{
         const travel=seconds*Math.abs(goal-origin)/100
         finished=elapsed+1e-10>=travel
         p=finished?goal:origin+(goal-origin)*(elapsed/travel)
       }
     }else if(goal<0)p=phase((poseClock(origin/100,direction)+elapsed*.7/s.doc.seconds)%duration)*100
     else{
       const distance=Math.abs(goal-origin)/100
       const blend=distance?armEase(elapsed*.7/s.doc.seconds/armDuration(goal>origin,distance)):1
       p=origin+(goal-origin)*blend
       finished=blend===1
     }
     view.pose=p
   }else if(q.tick!=null){
     if(q.begin){
        if(p===0)dir=1
        if(p===100)dir=-1
        clock=s.doc.bloom&&!s.doc.loop?poseClock(p/100,dir):layerClock(p,dir,s.doc.seconds);oldTime=q.tick
     }
     const elapsed=Math.max(0,q.tick-oldTime)
     view.dt=Math.min(.16,elapsed)
     oldTime=q.tick
     if(s.doc.bloom&&!s.doc.loop){
       const last=p
       clock=(clock+view.dt*.7/s.doc.seconds)%duration
       p=phase(clock)*100
       if(Math.abs(p-last)>.001)dir=p>last?1:-1
     }else{
       const leg=s.doc.seconds+layerHold
       clock=(clock+elapsed)%(2*leg)
       if(!q.begin)p=layerPose(clock,s.doc.seconds)
       dir=clock<leg?1:-1
     }
     s.doc.pose=Math.round(p)
     view.pose=p
   }
   const live=q.runtime||view.effects||(q.tick!=null&&(!s.doc.bloom||Object.keys(s.doc.effects).some(id=>id.startsWith('layer')))?{time:q.tick,aim:view.aim}:null)
   if(live)live.continuous=true
   const {W,H,points,bones,pixels,limit,guide:layerGuide}=s.draw(view,details,live)
   liveFrame=!!live
   const blink=details&&live?details.blink:0
   const guide=layerGuide??(details&&view.effects?details.guide:null)
   let bounds=null
   if(view.mode==='bones'&&view.highlight>=0&&s.parts[view.highlight]){
     const part=s.parts[view.highlight]
     let l=Infinity,r=-Infinity,t=Infinity,b=-Infinity
     for(const layer of s.linked(part)){
       const v=layer.pos
       for(let j=0;j<v.length;j+=4){
         l=Math.min(l,v[j]);r=Math.max(r,v[j]);t=Math.min(t,v[j+1]);b=Math.max(b,v[j+1])
       }
     }
     bounds=[l,t,r,b]
   }
   return [{W,H,points,bones,limit,blink,guide,bounds,runPose:p,finished,state:s.state(),size:pixels.byteLength,box:view.geometry?view.box:null},pixels]
 }finally{if(q.preview)s.doc=before}
}
async function serve(){
 const rl=require('node:readline').createInterface({input:process.stdin,crlfDelay:Infinity})
 for await(const line of rl){
   let meta,bytes,extra,packed
   try{
     const q=JSON.parse(line)
     ;[meta,bytes,extra]=await request(q)
     if(q.packedHandles&&meta.points?.length){
       // Native editor only. CLI and the direct JS API keep named fields.
       const data=new Float32Array(meta.points.length*7)
       let n=0
       for(const p of meta.points){
         data[n++]=p.id;data[n++]=p.i;data[n++]=p.j
         data[n++]=p.x;data[n++]=p.y;data[n++]=p.sx;data[n++]=p.sy
       }
       packed=Buffer.from(data.buffer);meta.handleCount=meta.points.length;meta.points=[]
     }
   }
   catch(e){meta={error:e.message||'无法读取工程，请检查格式和数值。'}}
   const data=Buffer.from(JSON.stringify(meta)),size=Buffer.alloc(4)
   size.writeUInt32LE(data.length)
   for(const b of [size,data,packed,bytes,...(extra||[])])if(b&&!process.stdout.write(b))await once(process.stdout,'drain')
 }
}
if(require.main===module)serve().catch(()=>{process.exitCode=1})
module.exports={request}
