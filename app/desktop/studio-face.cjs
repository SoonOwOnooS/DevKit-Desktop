'use strict'
// Motion editing and running share the same detailed textures and solver.
// The composite parents keep their original mesh IDs and bone attachments.
const {tracks}=require('../../tools/character/effects.cjs')
const {loadPart}=require('./scene.cjs')
const createMotion=require('./companion-motion.cjs')
const gaze=require('./gaze.cjs')
const manifest=require('../../tools/character/companion/assets/main.json')

// Transport each animated vertex through the parent mesh's two triangles.
// This also supports manually binding the head or back layer to a new chain.
function carry(v,host){
 const {n,k,x,y,w,h,src,pos}=host
 for(let i=0;i<v.length;i+=4){
   const u=Math.min(n,Math.max(0,(v[i]-x)*n/w))
   const t=Math.min(k,Math.max(0,(v[i+1]-y)*k/h))
   const col=Math.min(n-1,Math.floor(u)),row=Math.min(k-1,Math.floor(t))
   const dx=u-col,dy=t-row,a=4*(row*(n+1)+col),b=a+4,c=a+4*(n+1),d=c+4
   const lower=dx+dy>1
   for(let q=0;q<2;q++){
     const base=(lower?d:a)+q
     v[i+q]+=Math.abs(1-dx-dy)*(pos[base]-src[base])+
       (lower?1-dy:dx)*(pos[b+q]-src[b+q])+(lower?1-dx:dy)*(pos[c+q]-src[c+q])
   }
 }
}

module.exports=async function open(session){
 const base=session.parts.find(p=>p.group==='base')
 const head=session.parts.find(p=>p.group==='head')
 const cut=manifest.findIndex(p=>p.key==='mantle'),top=manifest.findIndex(p=>p.key==='collar')
 if(!base||!head||cut<1||top<=cut)throw Error('内置角色的分层资源不完整。')
 const sheets=manifest.slice(0,cut).concat(manifest.slice(top)).map((a,i)=>({...a,owner:i<cut?base:head}))
 let sample,look,started=-1,lastBlink=0,solo
 function reset(){
   look=gaze(sheets)
   sample=createMotion(sheets,{frames:{},pose:100,effects:session.doc.effects},true)
   for(const p of sheets){
     p.n=p.nx;p.k=p.ny;p.pos=p.v;p.opacity=1
   }
   lastBlink=0
 }
 reset()
 for(const p of sheets)await loadPart(p)
 if(session.doc.paintTextures)await require("./paint-link.cjs").applyBuiltIn(session,sheets)
 const layers=session.parts.flatMap(m=>m===base?[m,...sheets.slice(0,cut)]:m===head?[m,...sheets.slice(cut)]:[m])
 return {
   layers,blink:0,guide:null,
   tracks:tracks.map(t=>{
      const layer=sheets.find(a=>a.key===t.keys[0])
      return {id:t.id,title:t.title,keys:t.keys,section:t.section,parameters:t.params,file:layer.file,parent:layer.owner.title}
   }),
   visible(p,running,show,full=false){
     if(running&&!full&&solo&&!solo.includes(p.key))return false
     if(p.owner)return running&&p.opacity>.22&&show(p.owner)
     return (!running||p!==head&&p!==base)&&show(p)
   },
   update(rt,idle,pose){
     if(started!==rt.instance){
       if(started!==-1)reset()
       started=rt.instance
     }
     const {time=0,tap=0,hitX=1010,hitY=520,blink=0,aim}=rt
     const settings=session.doc.effects
     const track=tracks.find(t=>t.id===rt.track)
     solo=rt.single&&track?.id!=='idle'?track?.keys:null
     const event=sample(time,tap,hitX,hitY,blink!==lastBlink,settings)
     lastBlink=blink;this.blink=event.blink
     const focus=[1015,470]
     // Composite keys and layer motion deform the same parents as binding.
     const moved=new Set([base,head].filter(m=>session.doc.bindings[m.id]>=0||session.doc.mounts?.[m.id]||
       Object.values(session.doc.mesh.frames).some(f=>f[m.group])||
       Object.keys(settings).some(id=>id.split('.')[0]==='layer'+m.id&&settings[id].enabled)))
     if(moved.has(head))carry(focus,head)
     const dx=aim?Math.tanh((aim[0]-focus[0])/370):0
     const dy=aim?Math.tanh((aim[1]-focus[1])/305):0
     look(event.dt,event.blink,dx,dy,settings.gaze)
     for(const p of sheets){
       if(moved.has(p.owner))carry(p.pos,p.owner)
     }
     const strand=track&&event.motion[track.id]
     this.guide=null
     if(strand&&rt.guide){
       const part=sheets.find(a=>a.key===track.id)
       const line={key:track.id,pos:new Float64Array(strand.rig.flatMap(p=>[p.x,p.y,0,0]))}
       if(moved.has(part.owner))carry(line.pos,part.owner)
       if(idle!=null)session.idle(idle,pose/100,[line],settings.idle)
       this.guide=strand.rig.map((v,i)=>[line.pos[4*i],line.pos[4*i+1]])
     }
     if(idle!=null)session.idle(idle,pose/100,layers,settings.idle)
   }
 }
}
