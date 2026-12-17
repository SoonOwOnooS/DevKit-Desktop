'use strict'
const assert=require('node:assert/strict'),fs=require('fs'),path=require('path'),os=require('os')
const {Session}=require('../tools/character/session.cjs')
const {request}=require('../tools/character/worker.cjs')
const {inspect}=require('../tools/character/inspect.cjs')
const {quality}=require('../tools/mesh/grid.cjs')
const dir=path.resolve(__dirname,'../tools/character/examples/atlas')
const output=fs.mkdtempSync(path.join(os.tmpdir(),'studio-import-'))
const image=path.join(dir,'atlas.png'),psd=path.join(dir,'atlas.psd')
const vertices=s=>s.parts.map(m=>m.pos.slice())
const moved=(a,b)=>a.some((v,i)=>Math.abs(v-b[i])>.001)
// Check the desktop worker in both directions. A valid mesh alone will not
// catch a sliding heel, a strap popping at mid-lift or a missed viewfinder.
async function playback(atlas){
 const [{textures}]=await request({open:'atlas',gpu:true})
 const offsets=[]
 let offset=0
 for(const t of textures){offsets.push(offset);offset+=(t.n+1)*(t.k+1)*4}
 const straps=require('../tools/bones/ribbon.cjs')
 for(let i=0;i<4;i++){
   await request({edit:{kind:'clipSelect',index:i}})
   const seconds=atlas.doc.clips[i].seconds??atlas.doc.seconds
   const duration=2*(seconds+.5),steps=Math.ceil(duration*30)
   let last,initial,extreme
   const points=[0,0]
   for(let n=0;n<=steps;n++){
     const time=duration*n/steps
     const [f,buf]=await request({view:{mode:'bones',width:400,height:600,geometry:true},
       runtime:{elapsed:time,time,dt:duration/steps,origin:0,goal:-1,direction:1,instance:i}})
     const data=new Float32Array(buf.buffer,buf.byteOffset,offset)
     assert.equal(f.limit,1,'surface limited during live clip '+i)
     const [legs]=atlas.parts
     for(let j=0;j<legs.src.length;j+=4)if(legs.src[j+1]>atlas.doc.chains[0].rest[1][1]+145){
       assert(Math.hypot(data[j]-legs.src[j],data[j+1]-legs.src[j+1])<.01,'foot slid')
     }
     const head=f.bones[1].to[2]
     initial??=head
     if(f.runPose===100)extreme=head
     if(i===2){
       for(const k of [0,1]){
         const strip=f.bones[12+k],cuff=f.bones[7+k].to[2],elbow=f.bones[9+k].to[2]
         assert(Math.hypot(cuff[0]-elbow[0],cuff[1]-elbow[1])<24,'elbow left sleeve')
         const [a,,b]=strip.to,neck=f.bones[1].to[1]
         assert(Math.hypot(b[0]-neck[0]-(k?59:-59),b[1]-neck[1])<2,'strap left neck')
         const curve=straps.ribbon([[0,0],[0,50],[0,100]],strip.to)
         let prev=a,length=0
         for(let t=1;t<=100;t++){
            const pt=curve(0,t)
            length+=Math.hypot(pt[0]-prev[0],pt[1]-prev[1])
            prev=pt
         }
         assert(Math.abs(length-326)<1,'strap changed length')
         assert(Math.hypot(prev[0]-b[0],prev[1]-b[1])<.01)
         for(let j=offsets[6+k];last&&j<offsets[7+k];j+=4){
           points[k]=Math.max(points[k],Math.hypot(last[j]-data[j],last[j+1]-data[j+1]))
         }
       }
       if(f.runPose===100){
         // Landmark vertices in the painted eye and viewfinder.
         const xy=(layer,x,y)=>{
           const src=atlas.parts[layer].src
           let id=0,best=Infinity
           for(let j=0;j<src.length;j+=4){
             const d=Math.hypot(src[j]-x,src[j+1]-y)
             if(d<best){best=d;id=offsets[layer]+j}
           }
           return [data[id],data[id+1]]
         }
         const [x,y]=xy(3,467,261),[u,v]=xy(18,416,442)
         assert(Math.hypot(x-u,y-v)<14,'camera missed eye')
       }
     }
     last=data
   }
   assert(Math.hypot(initial[0]-extreme[0],initial[1]-extreme[1])>28)
   assert(Math.max(...points)<20,'strap jumped during pickup or return')
 }
 console.log('PASS live round trips, feet planted, eye alignment, elbow contact and strap travel')
}
async function run(){
 const plain=await Session.open(image)
 assert.equal(plain.parts.length,1)
 const view={width:214,height:243}
 const base=plain.draw(view).pixels
 assert.deepEqual(plain.draw(view,null,{time:1}).pixels,base)
 for(const preset of ['breath','sway','local','float','follow','touch']){
   plain.change({kind:'effect',track:'layer0',preset})
   const res=plain.draw(view,null,{time:.7,tapTime:.12,aim:[200,440]})
   assert(!res.pixels.equals(base),preset+' was static')
   assert.equal(quality(plain.selected).flippedCells,0)
 }
 plain.change({kind:'effect',track:'layer0.1',preset:'breath'})
 assert.throws(()=>plain.change({kind:'effect',track:'layer0.1',values:{amount:199}}))
 assert.throws(()=>plain.change({kind:'effect',track:'layer1',preset:'sway'}))
 assert.throws(()=>plain.change({kind:'clipDuration',seconds:-2}))
 plain.change({kind:'effect',track:'layer0.1',move:{tip:true,dx:-plain.width*.05,dy:plain.height*.05}})
 assert.equal(plain.doc.effects['layer0.1'].bx,45)
 assert.equal(plain.doc.effects['layer0.1'].by,45)
 console.log('PASS unedited PNG, six distinct effects, local anchor and track validation')
 const s=await Session.open(path.resolve(__dirname,'../tools/bones/examples/layers.psd'))
 s.change({kind:'pair',layer:1,other:2})
 const clean=vertices(s)
 s.change({kind:'pull',pose:100,layer:1,x:129,y:148,dx:7,dy:5,radius:23})
 assert(moved(clean[1],s.parts[1].pos)&&moved(clean[2],s.parts[2].pos))
 assert(!moved(clean[0],s.parts[0].pos))
 s.calculate(37);const at37=vertices(s)
 s.change({kind:'keyMesh',pose:37});s.parts.forEach((m,i)=>assert(!moved(m.pos,at37[i])))
 s.change({kind:'keyBones',chain:0,pose:54})
 s.change({kind:'clipNew',copy:true,name:'新动作'})
 s.change({kind:'clearMesh',pose:37});s.change({kind:'clearBones',chain:0,pose:54})
 s.change({kind:'addChain',layer:1})
 s.change({kind:'clipSelect',index:0})
 assert.deepEqual(s.state().meshKeys,[37,100]);assert.deepEqual(s.state().boneKeys,[[54],[]])
 s.change({kind:'removeChain',chain:1})
 s.change({kind:'clipSelect',index:1})
 assert.deepEqual(s.state().meshKeys,[100]);assert.deepEqual(s.state().boneKeys,[[]])
 s.change({kind:'clipDelete'});s.change({kind:'undo'});assert.equal(s.doc.clips.length,2)
 assert.throws(()=>s.change({kind:'clipRename',name:'动作 1'}))
 const file=path.join(output,'roundtrip.rig.json')
 s.save(file,'project')
 const saved=await Session.open(file)
 assert.deepEqual(saved.doc,s.doc)
 for(let i=0;i<2;i++){
   saved.change({kind:'clipSelect',index:i});s.change({kind:'clipSelect',index:i})
   for(const pose of [0,37,55,100]){
     saved.calculate(pose);s.calculate(pose);assert.deepEqual(vertices(saved),vertices(s))
   }
 }
 console.log('PASS offset pair, pin keys, clip isolation, skeleton resizing, undo and mesh reload')
 const built=await Session.open('atlas'),authored=await Session.open(psd)
 for(const op of JSON.parse(fs.readFileSync(path.join(dir,'atlas.json'),'utf8')).operations)authored.change(op)
 await playback(built)
 assert.equal(built.doc.clipIndex,2)
 assert.equal(built.doc.clips[2].name,'举起相机')
 assert.equal(built.parts.length,22)
 assert.equal(built.doc.chains.length,14)
 assert.deepEqual(built.doc.bindings.slice(12,18),[7,8,7,8,9,10])
 assert(built.parts[12].title.includes('上臂')&&built.parts[13].title.includes('上臂'))
 assert.deepEqual(built.doc.hidden,[8,9,10,11])
 assert.deepEqual(built.doc.bindings.slice(18,21),[6,6,6])
 assert.deepEqual(built.doc.bindings.slice(6,8),[12,13])
 assert(built.doc.chains.slice(12).every(c=>c.limits.ribbon))
 // Even between authored keys, all points of the camera and both grips
 // must translate together without changing the scale of the lens.
 // No corrective key should be required to assemble either painted pose.
 const baseArt=await Session.open(psd)
 assert.deepEqual([baseArt.width,baseArt.height],[1024,1960])
 assert.deepEqual(baseArt.doc.hidden,[6,7,12,13,14,15,16,17,18,19,20])
 built.calculate(0)
 for(const [i,m] of built.parts.entries()){
   if(i!==6&&i!==7)assert(!moved(m.src,m.pos),'painted pose changed by rig at frame zero on '+i)
 }
 let lastX=-Infinity,lastY=Infinity
 for(let pose=0;pose<=100;pose++){
   built.calculate(pose)
   const [x,y]=built.chains[6].to[0],dx=x-309,dy=y-568
   assert(402+dx<built.width/2-28)
   assert(x>=lastX&&y<=lastY)
   lastX=x;lastY=y
   for(const m of built.parts.slice(18,21)){
     for(let j=0;j<m.pos.length;j+=4){
       assert(Math.abs(m.pos[j]-m.src[j]-dx)<.001&&Math.abs(m.pos[j+1]-m.src[j+1]-dy)<.001)
     }
   }
   for(const k of [0,1]){
     const wrist=built.chains[9+k].to[0],elbow=built.chains[9+k].to[2],cuff=built.chains[7+k].to[2]
     assert(Math.hypot(wrist[0]-x-k*199,wrist[1]-y-k*41)<.01)
     assert(Math.hypot(elbow[0]-cuff[0],elbow[1]-cuff[1])<3)
   }
 }
 console.log('PASS left-biased rigid camera, synchronized wrists and elbow travel for 101 poses')
 for(const [pose,dx,dy] of [[0,-20,-8],[52,-31,18],[100,19,-8],[100,0,-245]]){
   built.calculate(pose)
   const endpoints=built.chains.filter((_,i)=>i>=9&&i!==11).map(c=>c.to[2])
   const grips=built.chains.filter((_,i)=>i>=9&&i!==11).map(c=>c.to[0])
   const old=built.chains[6].to[0]
   built.change({kind:'joint',pose,chain:6,joint:0,dx,dy})
   const [mx,my]=built.chains[6].to[0].map((v,i)=>v-old[i])
   for(const [k,c] of built.chains.filter((_,i)=>i>=9&&i!==11).entries()){
     assert(Math.hypot(c.to[2][0]-endpoints[k][0],c.to[2][1]-endpoints[k][1])<.001,'elbows and neck anchors must stay fixed')
     assert(Math.hypot(c.to[0][0]-grips[k][0]-mx,c.to[0][1]-grips[k][1]-my)<.001,'wrists and strap lugs must follow camera')
   }
   built.change({kind:'undo'})
 }
 console.log('PASS root drags hold both elbows at keyed and interpolated poses, including clamped travel')
 const prior=JSON.stringify(built.doc)
 const audit=inspect(built,true)
 assert.equal(JSON.stringify(built.doc),prior)
 assert.equal(audit.verification.poses,404);assert.deepEqual(audit.verification.errors,[])
 assert.deepEqual(audit.verification.warnings,[])
 for(const clip of audit.clips){
   assert.deepEqual(clip.hidden,clip.index===2?[8,9,10,11]:[12,13,14,15,16,17,19,20])
   assert.equal(clip.check.moved.length,clip.index===2?18:14)
   for(const model of [built,authored])model.change({kind:'clipSelect',index:clip.index})
   for(const pose of [0,20,45,80,100]){
     const frame={...view,pose},live={time:pose/100*clip.seconds,tapTime:.22}
     assert.deepEqual(authored.draw(frame,null,live).pixels,built.draw(frame,null,live).pixels)
   }
 }
 built.calculate(0)
 const neutral=vertices(built)
 built.change({kind:'rest',pose:0,chain:0,joint:2,dx:35,dy:-7})
 built.parts.forEach((part,i)=>assert(!moved(part.pos,neutral[i])))
 built.change({kind:'undo'})
 built.change({kind:'joint',pose:50,chain:0,joint:2,dx:12,dy:0})
 assert(moved(neutral[10],built.parts[10].pos))
 console.log('PASS four clips, 404 poses, PSD job reproduces shipped pixels and rest calibration protects children')
 await request({open:image})
 const edit={kind:'effect',track:'layer0',preset:'local'}
 const pose={...view,effects:{time:.65,guide:true,track:'layer0'}}
 const [meta,pixels]=await request({edits:[edit],view:pose})
 assert.equal(meta.guide.length,2)
 const [peek]=await request({edit:{kind:'pull',x:600,y:850,dx:8,dy:9},preview:true,view})
 assert.deepEqual(peek.state.meshKeys,[0])
 const [run,rendered]=await request({view:{...view},runtime:{time:.65,elapsed:0,goal:-1,origin:0,direction:1,dt:0}})
 assert.deepEqual(run.state.meshKeys,[]);assert.deepEqual(pixels,rendered)
 const t=await Session.open(image);t.change(edit)
 assert.deepEqual(t.draw(view,null,{time:.65}).pixels,pixels)
 const out=path.join(output,'export.png')
 await request({save:{target:out,kind:'png'}})
 assert.deepEqual(fs.readFileSync(out),t.picture({runtime:{time:.65}}).toBuffer('image/png'))
 const [mid]=await request({view:{...view},runtime:{time:1,elapsed:1,goal:-1,origin:0,direction:1,dt:0}})
 assert.equal(mid.runPose,50)
 console.log('PASS native worker, preview rollback, F5, full PNG export and shared sampling')
}
run().catch(err=>{console.error(err.message.slice(0,500),err.stack?.split('\n').slice(-3));process.exitCode=1})
