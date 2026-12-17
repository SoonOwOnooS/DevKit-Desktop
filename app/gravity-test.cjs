'use strict'
const assert=require('node:assert/strict')
const path=require('node:path')
const {Session}=require('../tools/character/session.cjs')
const {apply}=require('../tools/character/motion.cjs')
const {quality}=require('../tools/mesh/grid.cjs')

async function run(){
 const s=await Session.open(path.resolve(__dirname,'../tools/character/examples/atlas/atlas.png'))
 const view={width:192,height:288}
 const rest=s.draw(view).pixels,base=s.selected.pos.slice()
 const values={ax:50,ay:15,bx:50,by:84,radius:65,amount:3,period:.8}
 s.change({kind:'effect',track:'layer0',preset:'gravity',values})
 assert.equal(s.doc.effects.layer0.mode,6)
 assert.throws(()=>s.change({kind:'effect',track:'layer0',values:{period:0}}))
 assert.equal(s.doc.effects.layer0.period,values.period)

 // CLI samples must be independent of previous frames or the wall clock.
 function sample(time,tapTime){
   const {pixels}=s.draw(view,null,{time,tapTime})
   const m=s.selected
   let displacement=0
   for(let i=0;i<m.pos.length;i+=4)
     displacement=Math.max(displacement,Math.hypot(m.pos[i]-base[i],m.pos[i+1]-base[i+1]))
   assert.equal(quality(m).flippedCells,0)
   return {pixels,displacement}
 }
 for(const t of [0,.12,.44,1.1,3.05]){
   const frame=sample(t)
   assert(frame.pixels.equals(rest)&&frame.displacement<.001,'unprompted motion at '+t)
 }
 const hit=sample(1.12,.12)
 assert(hit.displacement>Math.max(s.width,s.height)*.001&&!hit.pixels.equals(rest),'tap had no visible effect')
 // Check more than one phase so an undamped swing crossing zero cannot pass.
 for(const age of [3,3.2]){
   const late=sample(1+age,age)
   assert(late.displacement<hit.displacement*.05,'residual motion at '+age+'s: '+late.displacement)
 }
 assert(sample(1.12,.12).pixels.equals(hit.pixels),'seek changed the same tap sample')
 assert(sample(5).pixels.equals(rest),'tap persisted after returning to rest')
 console.log('PASS gravity at rest, tap response, damping and deterministic seeking')

 const atlas=await Session.open('atlas')
 for(const id of ['layer4','layer5','layer4.1','layer5.1']){
   const track=atlas.doc.effects[id]
   assert(track&&track.enabled&&track.mode===6&&track.amount>0,'missing gravity on atlas '+id)
 }
 console.log('PASS all four atlas hair tracks have active gravity')

 // Subtract the equilibrium shape at the same pose to isolate inertia.
 function play(hz){
   const m=atlas.parts[4],offsets=[],peaks=[]
   for(let frame=0;frame<=3*hz;frame++){
     const time=frame/hz,pose=Math.min(time*100,100)
     atlas.calculate(pose);apply(atlas,{time})
     const rest=m.pos.slice()
     atlas.calculate(pose);apply(atlas,{time,continuous:true,instance:hz})
     let peak=0
     for(let i=0;i<m.pos.length;i+=4)if(m.cover[i/4]){
       const dx=m.pos[i]-rest[i],dy=m.pos[i+1]-rest[i+1]
       peak=Math.max(peak,Math.hypot(dx,dy))
       if(frame%(hz/30)===0)offsets.push(dx,dy)
     }
     peaks.push(peak)
   }
   const peak=Math.max(...peaks),tail=Math.max(...peaks.slice(-hz/5))
   console.log(hz+' Hz: peak '+peak.toFixed(4)+' px, last 0.2 s '+tail.toFixed(4)+' px')
   assert.equal(peaks[0],0,'inherited momentum from previous playback')
   assert(peak>.1,'hair did not lag during playback')
   assert(tail<peak*.05,'hair did not settle after holding the final pose')
   return {offsets,peak}
 }
 const slow=play(30),fast=play(60)
 let error=0
 for(let i=0;i<slow.offsets.length;i+=2)
   error=Math.max(error,Math.hypot(slow.offsets[i]-fast.offsets[i],slow.offsets[i+1]-fast.offsets[i+1]))
 assert(error<fast.peak*.1,'30/60 Hz displacement mismatch: '+error+' px')
 console.log('PASS 30/60 Hz gravity convergence, maximum deviation '+error.toFixed(4)+' px')
}
run().catch(err=>{console.error(err);process.exitCode=1})
