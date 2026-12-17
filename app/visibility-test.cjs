'use strict'
const assert=require('node:assert/strict')
const fs=require('node:fs'),path=require('node:path'),os=require('node:os')
const {execFileSync}=require('node:child_process')
const {createCanvas,ImageData}=require('@napi-rs/canvas')
const psd=require('ag-psd')
const {Session}=require('../tools/character/session.cjs')
const {inspect}=require('../tools/character/inspect.cjs')
const {request}=require('../tools/character/worker.cjs')
const tmp=fs.mkdtempSync(path.join(os.tmpdir(),'devkit-visibility-'))
const file=n=>path.join(tmp,n)
const saved=file('test.rig.json'),input=file('accessories.psd')
const clip=index=>({kind:'clipSelect',index})
const hide=(layer,hidden=true)=>({kind:'hide',layer,hidden})
const labels=(s,hidden)=>{
 assert.deepEqual(s.state().hidden,hidden)
 const flags=s.draw({geometry:true}).pixels.subarray(-s.parts.length)
 assert.deepEqual([...flags],s.parts.map(m=>hidden.includes(m.id)?0:1))
}
function fixture(){
 psd.initializeCanvas(createCanvas,(w,h)=>new ImageData(w,h))
 const item=(name,left,color,hidden=false)=>{
   const canvas=createCanvas(16,16),ctx=canvas.getContext('2d')
   ctx.fillStyle=color;ctx.fillRect(0,0,16,16)
   return {name,left,top:0,canvas,hidden}
 }
 const base=item('body',0,'#808080')
 fs.writeFileSync(file('flat.png'),base.canvas.toBuffer('image/png'))
 fs.writeFileSync(input,psd.writePsdBuffer({width:64,height:16,children:[
    base,item('rest hand',16,'#df7541'),item('camera',32,'#224477',true),
    {name:'alternate',hidden:true,children:[item('grip',48,'#84ab42')]}
 ]}))
}
async function run(){
 fixture()
 const s=await Session.open(input)
 labels(s,[2,3])
 const rest=s.draw().pixels
 const capture=[{kind:'clipNew',name:'photo'},hide(1),hide(2,false),hide(3,false)]
 for(const op of capture)s.change(op)
 labels(s,[1])
 const photo=s.draw().pixels
 assert(!rest.equals(photo))
 s.change({kind:'clipNew',copy:true})
 labels(s,[1])
 s.change(hide(2));labels(s,[1,2])
 s.change({kind:'undo'});labels(s,[1])
 s.change({kind:'redo'});labels(s,[1,2])
 s.change({kind:'clipNew'});labels(s,[2,3])
 s.change({kind:'clipDelete'});labels(s,[1,2])
 s.change(clip(1));labels(s,[1])
 assert.deepEqual(s.draw().pixels,photo)
 s.change(clip(0));labels(s,[2,3])
 assert.deepEqual(s.draw().pixels,rest)
 assert.throws(()=>s.change(hide(3,'false')))
 const before=JSON.stringify(s.doc)
 assert.deepEqual(inspect(s,true).clips.map(c=>c.hidden),[[2,3],[1],[1,2]])
 assert.equal(JSON.stringify(s.doc),before)
 s.save(saved,'project')
 const reopen=await Session.open(saved)
 for(const [i,hidden] of [[2,[1,2]],[1,[1]],[0,[2,3]]]){
   reopen.change(clip(i));labels(reopen,hidden)
 }
 const old=JSON.parse(fs.readFileSync(saved,'utf8'))
 old.hidden=[1]
 for(const c of old.clips)delete c.hidden
 fs.writeFileSync(file('old.json'),JSON.stringify(old))
 const legacy=await Session.open(file('old.json'))
 for(const i of [0,1,2]){legacy.change(clip(i));labels(legacy,[1])}
 legacy.change(hide(0));legacy.change(clip(1));labels(legacy,[1])
 old.clips[1].hidden=[999]
 fs.writeFileSync(file('bad.json'),JSON.stringify(old))
 await assert.rejects(Session.open(file('bad.json')))
 const flat=await Session.open(file('flat.png'))
 flat.change({kind:'hide',layer:0});flat.change({kind:'clipNew'});labels(flat,[])
 flat.change(clip(0));labels(flat,[0])
 console.log('PASS PSD defaults, blank and copied takes, PNG layers, undo, persistence, old projects and validation')
 await request({open:saved})
 for(const [i,expected] of [[1,photo],[0,rest],[1,photo]]){
   const [meta,pixels]=await request({edits:[clip(i)],view:{},runtime:{time:.25,elapsed:.25,origin:0,goal:-1,direction:1,dt:0}})
   assert.equal(meta.state.clipIndex,i)
   assert.deepEqual(meta.state.hidden,i?[1]:[2,3])
   assert.deepEqual(pixels,expected)
 }
 await request({save:{kind:'png',target:file('current.png')}})
 s.change(clip(1));assert.deepEqual(fs.readFileSync(file('current.png')),s.picture().toBuffer('image/png'))
 s.change({kind:'effect',track:'layer1',preset:'local'})
 assert.equal(s.draw({},null,{time:.2,guide:true,track:'layer1'}).guide,null)
 assert(s.draw({},null,{time:.2,single:true,guide:true,track:'layer1'}).guide)
 console.log('PASS worker clip changes, exact rendered colors, frame export and isolated handles')
 fs.writeFileSync(file('job.json'),JSON.stringify({operations:capture}))
 const cli=(source,job)=>JSON.parse(execFileSync(process.execPath,[path.join(__dirname,'cli.cjs'),'character',source,job,'--out',tmp,'--data'],{cwd:tmp,windowsHide:true,encoding:'utf8'}))
 const output=cli(input,file('job.json'))
 assert(output.ok);assert.deepEqual(output.data.hidden,[1])
 const info=cli(path.join(output.dir,'project.rig.json'),'inspect')
 assert.deepEqual(info.data.clips.map(c=>c.hidden),[[2,3],[1]])
 console.log('PASS CLI hide, clipNew and character inspect')
}
run().catch(e=>{console.error(e);process.exitCode=1})
