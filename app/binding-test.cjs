'use strict'
const assert=require('node:assert/strict')
const {fs,path,cp,root}=require('./core.cjs')
const {Session}=require('../tools/character/session.cjs')
const {inspect}=require('../tools/bones/check.cjs')
const out=fs.mkdtempSync(path.join(process.argv[2]||require('os').tmpdir(),'DevKit-bind-'))
const psd=path.join(root,'tools/bones/examples/layers.psd')
const cli=(args,code=0)=>{
 const p=cp.spawnSync(path.join(root,'dk.exe'),[...args,'--data'],{cwd:out,encoding:'utf8',windowsHide:true,maxBuffer:4000000,timeout:120000})
 assert.equal(p.status,code,p.stderr+' '+p.stdout.slice(0,240))
 return JSON.parse(p.stdout)
}
function coords(s){return s.parts.map(m=>m.pos.slice())}
function changed(s,before){
 return s.parts.filter(m=>m.pos.some((n,i)=>Math.abs(n-before[m.id][i])>.001)).map(m=>m.id)
}
;(async()=>{
 {
   const s=await Session.open(psd)
   const a=s.doc.chains.length
   s.change({kind:'addChain',unbound:true,rest:[[20,20],[20,50],[20,80]]})
   s.change({kind:'addChain',parent:a,anchor:2,unbound:true,rest:[[20,80],[45,80],[70,80]]})
   s.change({kind:'addChain',parent:a+1,anchor:2,unbound:true,rest:[[70,80],[70,110],[70,140]]})
   s.change({kind:'bind',layer:0,chain:a+2})
   const before=coords(s)
   s.change({kind:'joint',chain:a,joint:0,dx:12,dy:7})
   assert.deepEqual(s.chains[a+2].to[2],[82,147])
   assert(changed(s,before).includes(0))
   s.change({kind:'joint',chain:a,joint:2,dx:6,dy:1})
   assert.deepEqual(s.chains[a+1].to[0],s.chains[a].to[2])
   assert(Math.hypot(...s.chains[a+2].to[0].map((x,k)=>x-s.chains[a+1].to[2][k]))<1e-5)
   assert.throws(()=>s.change({kind:'removeChain',chain:a}))
   const file=path.join(out,'child.rig.json')
   s.save(file,'project')
   const again=await Session.open(file);again.calculate(again.doc.pose)
   assert.deepEqual(again.bindingMap().chains[a].branchLayers,[0])
   assert.deepEqual(again.chains[a+2].to,s.chains[a+2].to)
   const view=again.draw({geometry:true,isolate:a,width:120,height:100,mode:'bones'})
   assert.deepEqual(view.bones.map(c=>c.index),[a,a+1,a+2])
   assert(inspect(again,true).verification.passed)
   console.log('PASS child follow, grandchild, protected parent, reload, isolate and verify')
 }

 for(const [input,layers,expected] of [['arm-fold',[17,15,7],[5,7,15,17]],[psd,[1,2],[1,2]]]){
   const s=await Session.open(input)
   if(input===psd)s.change({kind:'pair',layer:1,other:2})
   const d=s.doc,chain=d.chains.length
   s.change({kind:'addChain',unbound:true,rest:[[685,1150],[695,1250],[720,1380]]})
   s.change({kind:'bindMany',chain,layers})
   const baseline=coords(s)
   assert.deepEqual(s.bindingMap().chains[chain].layers,expected)
   s.change({kind:'undo'})
   assert.deepEqual(s.bindingMap().chains[chain].layers,[])
   s.change({kind:'redo'})
   assert.throws(()=>s.change({kind:'bindMany',chain:-1,layers:[1,100000]}))
   assert.deepEqual(s.bindingMap().chains[chain].layers,expected)
   s.change({kind:'joint',chain,joint:0,pose:100,dx:40,dy:20})
   s.change({kind:'joint',chain,joint:2,pose:100,dx:7,dy:-2})
   const at=coords(s)
   assert.deepEqual(changed(s,baseline),expected)
   for(let i=0;i<4;i++){
     s.change({kind:'bindMany',layers,chain:-1})
     assert.deepEqual(changed(s,at),[])
     s.change({kind:'bindMany',layers,chain})
     assert.deepEqual(changed(s,at),[])
   }
   const file=path.join(out,'重绑-'+chain+'.rig.json')
   s.save(file,'project')
   const reopened=await Session.open(file);reopened.calculate(100)
   assert.deepEqual(changed(reopened,at),[])
   const orig=JSON.stringify(reopened.project())
   const v=inspect(reopened,true).verification
   assert.equal(JSON.stringify(reopened.project()),orig)
   assert(v.passed,JSON.stringify(v.errors.slice(0,2)))
   assert.deepEqual(v.probes.find(x=>x.chain===chain).moved,expected)
   const preview=s.draw({geometry:true,isolate:chain,width:100,height:100,mode:'bones'})
   const visible=Array.from(preview.pixels.subarray(-s.parts.length)).flatMap((on,id)=>on?[id]:[])
   assert.deepEqual(visible,expected)
   assert.deepEqual(preview.bones.map(c=>c.index),[chain])
   s.change({kind:'removeChain',chain})
   assert.deepEqual(changed(s,at),[])
   s.change({kind:'undo'})
   s.change({kind:'joint',chain,joint:0,pose:100,dx:4,dy:1})
   assert.deepEqual(changed(s,at),expected)
   console.log('PASS',d.profile,'paired rebind x4, pose retention, delete, undo, reopen, isolated render and response')
 }
 const info=cli(['bones','arm-fold','inspect'])
 assert.deepEqual(info.data.parts[17].linked.sort((a,b)=>a-b),[7,17])
 assert.deepEqual(info.data.parts[1].chains,[0,1])
 assert.deepEqual(info.files,[])
 fs.writeFileSync(path.join(out,'edits.json'),JSON.stringify({width:280,isolate:2,sheet:true,operations:[
   {kind:'addChain',unbound:true,rest:[[710,1150],[730,1250],[785,1430]]},
   {kind:'bindMany',chain:2,layers:[17,15]},
   {kind:'joint',chain:2,joint:0,pose:100,dx:5,dy:2}]}))
 const edit=cli(['bones','arm-fold','edits.json','--out',out])
 assert.deepEqual(edit.data.bindingMap.chains[2].layers,[5,7,15,17])
 const edited=await Session.open(path.join(edit.dir,'project.rig.json'))
 assert.deepEqual(fs.readFileSync(path.join(edit.dir,'pose.png')),edited.picture({width:280,isolate:2}).toBuffer('image/png'))
 assert.deepEqual(edited.doc.hidden,[])
 const corrupt=await Session.open('arm-fold')
 corrupt.doc.bindings[7]=1
 const issues=inspect(corrupt,true).verification
 assert(!issues.passed&&issues.errors.some(e=>e.kind==='splitPair'))
 const audited=cli(['bones',path.join(edit.dir,'project.rig.json'),'verify','--out',out])
 assert.deepEqual(audited.files,['rig-report.json'])
 assert.deepEqual(audited.data.verification.probes[2].moved,[5,7,15,17])
 assert.equal(audited.data.verification.poses,101)
 fs.writeFileSync(path.join(out,'invalid.json'),JSON.stringify({operations:[{kind:'select',layer:15},{kind:'bindMany',layers:[15,500],chain:0}]}))
 const bad=cli(['bones','arm-fold','invalid.json','--out',out],1)
 assert(bad.error.includes('operations[1] bindMany'))
 console.log('PASS CLI inspect, bindMany, verify, report-only and indexed errors')
})().catch(e=>{console.error(e.stack);process.exitCode=1})
