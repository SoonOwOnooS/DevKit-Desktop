'use strict'
// Compare two instances at the same simulation time, one interactive and one idle.
const assert=require('node:assert/strict')
const scene=require('./scene.cjs')
const {abs,min,max}=Math
function signedAreas(p){
 const a=p.v,idx=p.indices
 let smallest=Infinity
 for(let j=0;j<idx.length;j+=3){
  const i=4*idx[j],k=4*idx[j+1],l=4*idx[j+2]
  const det=(a[k]-a[i])*(a[l+1]-a[i+1])-(a[l]-a[i])*(a[k+1]-a[i+1])
  smallest=min(smallest,det)
 }
 return smallest
}
async function checkSway(){
 const [idle,pet]=await Promise.all([scene.open(true,true),scene.open(true,true)])
 const box=[392,-30,1240,3110]
 for(const [i,sway] of [[1,[1,0,0]],[2,[0,0,-1]],[3,null]]){
   const frame=[i/30,null,0,box,310,778,true,true,0,undefined,true]
   idle.frame(...frame)
   pet.frame(...frame,sway)
   for(let j=0;j<pet.parts.length;j++){
     const {key,v}=pet.parts[j],ref=idle.parts[j].v
     if(!sway){assert.deepEqual(v,ref,key+' retained drag pose');continue}
     if(i===1&&key==='legs')assert(v[0]<ref[0]-20,'feet must trail rightward motion')
     if(i===2){
       if(['face','legs','collar'].includes(key))assert.deepEqual(v,ref,key+' moved with hair')
       if(['flowL','plaitR','tag','time'].includes(key))assert(v[v.length-4]>ref[v.length-4]+6,key+' did not follow')
     }
   }
 }
 console.log('PASS pet lean, independent hair, badge and watch lag, exact return to idle')
}
async function check(){
 const [a,b]=await Promise.all([scene.open(),scene.open()])
 let rest=0,blinks=0,minArea=Infinity
 const peak={},samples=[]
 for(let i=0;i<=180;i++){
   const t=i/30,turn=i<20?0:i<100?1:2
   const aim=[i<52?1:i<138?-1:0,i<52?.1:i<138?-.45:0,turn===1?842:1260,551]
   const box=[420,0,1140,1460]
   const [m]=a.frame(t,[0,0,1010,520],0,box,370,420,true)
   b.frame(t,aim,turn,box,370,420,true)
   if(m.blink>.92)blinks++
   let diff={}
   for(let j=0;j<a.parts.length;j++){
     const p=a.parts[j],q=b.parts[j],k=p.key
     let d=0
     for(let z=0;z<p.v.length;z+=4)d=max(d,abs(p.v[z]-q.v[z]),abs(p.v[z+1]-q.v[z+1]))
     assert(Number.isFinite(d),k+' not finite')
     peak[k]=max(peak[k]||0,d)
     diff[k]=d
     if(/^eye/.test(k)){
        if(m.blink>.92)assert.equal(d,0,'gaze while eyes closed')
        if(m.blink<.1)minArea=min(minArea,signedAreas(q))
     }
     if(i===180)rest=max(rest,d)
   }
   if([19,24,28,42,84,104,112,180].includes(i))samples.push([i,...['flowL','flowR','plaitL','ribbonL','eyeL','palmL'].map(k=>+diff[k].toFixed(2))])
 }
 console.log('frame, flowL, flowR, plaitL, ribbonL, eyeL, palmL',samples)
 console.log({rest,blinks,minArea})
 for(const key of ['armL','armR','forearmL','forearmR','palmL','palmR','lashL','lashR','tag'])assert.equal(peak[key],0,key)
 for(const key of ['flowL','flowR','plaitL','plaitR','frL','frR','ribbonL','ribbonR','eyeL','eyeR'])assert(peak[key]>1,key)
 assert(minArea>0,'folded iris triangle')
 assert(rest<.55,'hair or gaze did not settle')
 assert(blinks>0)
 const closeup=[970,505,120,100], mouth=k=>a.parts.find(p=>p.key===k)
 const draw=(v,gpu=false)=>a.frame(7,null,2,closeup,240,200,gpu,true,v)[1]
 const quiet=draw(0),loud=draw(.95)
 assert(!quiet.equals(loud))
 assert.equal(mouth('speak').opacity,1)
 const height=()=>Math.abs(mouth('speak').v[9]-mouth('speak').v[1])
 const high=height()
 draw(.25,true)
 assert(height()<high*.65)
 const end=draw(0,true)
 assert.equal(end[end.length-a.parts.length+a.parts.indexOf(mouth('speak'))],0)
 assert.equal(mouth('rest').opacity,1)

 console.log('PASS portrait interaction')
 await checkSway()
}
check().catch(e=>{console.error(e);process.exitCode=1})
