'use strict'
const assert=require('node:assert/strict'),path=require('node:path')
const {request}=require('../tools/character/worker.cjs')
const {phase,poseClock,duration,armDuration,armEase}=require('../tools/bones/fold.cjs')

const near=(a,b)=>assert(Math.abs(a-b)<1e-8,a+' vs '+b)
const view=()=>({width:48,height:28,geometry:true})
const frame=(elapsed,origin=0,goal=-1,direction=1)=>request({
 view:view(),runtime:{elapsed,origin,goal,direction,dt:0,time:elapsed}
})
const tick=(time,begin=false)=>request({view:view(),tick:time,begin})

async function run(){
 await request({open:path.resolve(__dirname,'../tools/bones/examples/layers.psd')})
 await request({edits:[
   {kind:'pull',layer:0,x:160,y:120,radius:65,pose:100,dx:12,dy:-4},
   {kind:'select',pose:0}
 ]})
 assert.equal((await frame(1))[0].runPose,50)
 for(const seconds of [.4,1.55,2,12]){
   await request({edits:[{kind:'clipDuration',seconds},{kind:'select',pose:0}]})
   const leg=seconds+.5
   const samples=[[0,0],[seconds/4,25],[seconds,100],[seconds+.49,100],
     [leg+seconds/4,75],[leg+seconds,0],[leg+seconds+.49,0],[2*leg+seconds/4,25]]
   for(const [time,pose] of samples){
     const [play,drawn]=await tick(time,time===0)
     const [live,rendered]=await frame(time)
     near(play.runPose,pose);near(live.runPose,pose)
     assert.equal(live.finished,false)
     assert.deepEqual(drawn,rendered)
   }
   for(const direction of [1,-1]){
     near((await frame(0,47.25,-1,direction))[0].runPose,47.25)
     near((await frame(seconds*.05,47.25,-1,direction))[0].runPose,47.25+5*direction)
     const origin=direction===1?40:60,goal=direction===1?100:0
     const [move]=await frame(seconds*.15,origin,goal,direction)
     near(move.runPose,origin+15*direction);assert.equal(move.finished,false)
     const [reached]=await frame(seconds*.60,origin,goal,direction)
     near(reached.runPose,goal);assert.equal(reached.finished,true)
     assert.equal((await frame(0,goal,goal,direction))[0].finished,true)
   }
   near((await frame(.1*seconds,100,-1,-1))[0].runPose,90)
 }
 console.log('PASS layer preview/F5, 0.5 s endpoint holds, mid-pose continuity, proportional seek at 0.4–12 s')
 await request({edits:[{kind:'clipDuration',seconds:2},{kind:'effect',track:'layer0',preset:'float'}]})
 const [a,first]=await frame(2.05),[b,second]=await frame(2.4)
 assert.equal(a.runPose,100);assert.equal(b.runPose,100)
 assert.notDeepEqual(first,second)
 console.log('PASS secondary motion continues during holds')
 await request({open:'arm-fold'})
 for(const direction of [1,-1]){
   const start=37,goal=direction>0?100:0,dt=.18
   near((await frame(dt,start,-1,direction))[0].runPose,100*phase((poseClock(start/100,direction)+dt)%duration))
   const t=dt/armDuration(direction>0,Math.abs(goal-start)/100)
   near((await frame(dt,start,goal,direction))[0].runPose,start+(goal-start)*armEase(t))
 }
 console.log('PASS independent arm-fold clock and easing')
}
run().catch(e=>{console.error(e);process.exitCode=1})
