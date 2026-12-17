'use strict'
const {fs,path,root,cp}=require('./core.cjs')
const assert=require('node:assert/strict')
const {Session}=require('../tools/character/session.cjs')
const {quality}=require('../tools/mesh/grid.cjs')
const {armEase}=require('../tools/bones/fold.cjs')
const cwd=fs.mkdtempSync(path.join(process.argv[2]?path.resolve(process.argv[2]):require('node:os').tmpdir(),'DevKit-rig-'))
const call=(...args)=>{
 const buf=cp.execFileSync(path.join(root,'dk.exe'),[...args,'--out',cwd,'--data'],{cwd,windowsHide:true,timeout:120000,encoding:'utf8',maxBuffer:8*1024*1024})
 return JSON.parse(buf)
}
;(async()=>{
 const b=await Session.open('bloom'),project=b.project()
 const preset=require('../tools/character/companion/pose.json')
 assert.deepEqual(b.bloomPreset(),preset)
 assert.equal(b.parts.filter(m=>m.dynamic).length,20)
 assert.equal(Object.values(preset.frames).flatMap(g=>Object.values(g).flat()).length,48)
 let max=0
 for(let p=0;p<=100;p++){
    b.calculate(p)
    for(const m of b.parts.filter(a=>a.dynamic)){
      const q=quality(m)
      assert.equal(q.flippedCells,0,'Folded surface '+m.title+' at '+p)
    }
    for(const c of b.chains)max=Math.max(max,Math.abs(c.from[0][1]-(c.index===0?832:834)))
 }
 assert(max<2.56)
 console.log('PASS 101 poses × 20 original surfaces, 48 original edits, peak shoulder delta',max)
 const baseline=b.parts.map(m=>m.pos.slice())
 const pull={kind:'pull',layer:17,pose:100,x:705,y:1324.5,radius:92,dx:-9,dy:4}
 b.change(pull)
 const diff=()=>b.parts.filter((m,i)=>m.pos.some((v,k)=>Math.abs(baseline[i][k]-v)>.0001)).map(m=>m.id)
 assert.deepEqual(diff(),[7,17])
 b.change({kind:'undo'});b.calculate(100);assert.deepEqual(diff(),[])
 b.change({kind:'redo'});b.calculate(100);assert.deepEqual(diff(),[7,17])
 b.change({kind:'undo'});b.change({...pull,layer:15,y:1450})
 assert.deepEqual(diff(),[5,15])
 b.change({kind:'undo'});b.change({kind:'joint',chain:0,joint:2,dx:-8,dy:3,pose:100})
 assert(diff().includes(14)&&diff().includes(15)&&!diff().includes(13))
 const wrist=b.chains[0].to[2]
 const file=path.join(cwd,'角色 副本.rig.json');b.save(file,'project')
 const clone=await Session.open(file);clone.calculate(100)
 assert.deepEqual(clone.chains[0].to[2],wrist)
 assert.deepEqual(clone.bloomPreset().frames,preset.frames)
 console.log('PASS independent paired frill and cuff, undo/redo, one-arm pose and reopen')
 const job=path.join(root,'tools/bones/examples/pose.json')
 const psd=path.join(root,'tools/bones/examples/layers.psd')
 const bone=call('bones',psd,job)
 assert.equal(bone.data.layers.length,3);assert.equal(bone.data.bindings[1],0)
 assert(bone.files.includes('skeleton.json')&&bone.files.includes('sheet.png'))
 const png=path.join(bone.dir,'pose.png')
 const mesh=call('mesh',png,'10')
 assert.equal(mesh.data.pose,10);assert(mesh.files.includes('vertices.json'))
 const ch=call('character',path.join(mesh.dir,'project.rig.json'),'15')
 assert.equal(ch.data.pose,15);assert.equal(ch.data.layers.length,1)
 console.log('PASS arbitrary PSD, PNG, native CLI, layer binding, mesh and character outputs')
 const constraint={kind:'limits',chain:0,enabled:true,radius:4,min1:-18,max1:21,min2:-14,max2:30}
 const len=(a,b)=>Math.hypot(a[0]-b[0],a[1]-b[1])
 function verify(s,p){
   s.calculate(p)
   const {from,to}=s.chains[0]
   assert(len(from[0],to[0])<=4.00001)
   let angle=0
   for(let j=1;j<=2;j++){
     assert(Math.abs(len(from[j-1],from[j])-len(to[j-1],to[j]))<1e-5)
     const a=([x,y],[u,v])=>Math.atan2(v-y,u-x)
     const next=a(to[j-1],to[j])-a(from[j-1],from[j])
     const deg=Math.atan2(Math.sin(next-angle),Math.cos(next-angle))*180/Math.PI
     assert(deg>=constraint['min'+j]-.0001&&deg<=constraint['max'+j]+.0001,'angle outside range '+deg)
     angle=next
   }
 }
 for(const source of [psd,'devkit']){
   const s=await Session.open(source)
   if(source===psd)s.change({kind:'bind',layer:0,chain:0})
   assert.throws(()=>s.change({...constraint,min1:1}))
   s.change(constraint);s.change({kind:'undo'});assert(!s.doc.chains[0].limits)
   s.change({kind:'redo'})
   for(let j=0;j<3;j++){
     s.change({kind:'joint',pose:50,chain:0,joint:j,dx:s.extent*.75,dy:s.extent*.45})
     verify(s,50)
   }
   assert(len(s.chains[0].from[0],s.chains[0].to[0])>0.01)
   for(let p=0;p<=100;p+=5)verify(s,p)
   const sample=path.join(cwd,'constrained-'+s.doc.profile+'.rig.json')
   s.save(sample,'project');const after=await Session.open(sample)
   assert.equal(after.state().ranges[0].min2,-14);verify(after,50)
   after.change({...constraint,radius:0,min1:0,max1:0,min2:0,max2:0})
   after.calculate(50)
   assert(after.chains[0].to.every((v,i)=>len(v,after.chains[0].from[i])<1e-6))
 }
 console.log('PASS local angle and root limits, bone lengths, lock, undo/redo and reopen for PSD and bundled rig')


 console.log(cwd)
})().catch(e=>{console.error(e.stack);process.exitCode=1})
