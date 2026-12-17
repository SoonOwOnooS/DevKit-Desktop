'use strict'
const assert=require('node:assert/strict')
const {Session}=require('../../tools/character/session.cjs')
const detail=require('./studio-face.cjs')
async function main(){
 const s=await Session.open('arm-fold')
 const before=JSON.stringify(s.project())
 const a=await detail(s),b=await detail(s)
 const groups=s.bindingMap().parts
 assert.deepEqual(groups[17].joints,[1,2])
 assert.deepEqual(groups[15].joints,[2])
 assert.deepEqual(groups[21].joints,[0])
 assert.deepEqual(groups[21].chains,[0,1])
 const peak={}
 let closed=0,manual=0
 const view={width:550,height:550,geometry:true,mode:'character',pose:100}
 for(let i=0;i<=127;i++){
   const time=i/30,ctx={time,instance:1,aim:[1015,470],tap:0}
   view.pose=i<70?100:0
   s.draw(view,a,ctx)
   s.draw(view,b,{...ctx,aim:i<23?[60,540]:[1990,410],tap:i>=24?1:0,hitX:862,hitY:490,blink:i>103?1:0})
   if(a.blink>.85)closed++
   if(i>103&&b.blink>.85)manual++
   for(const key of ['eyeL','eyeR','flowL','flowR','plaitL','plaitR']){
     const u=a.layers.find(m=>m.key===key),v=b.layers.find(m=>m.key===key)
     let d=0
     for(let j=0;j<u.pos.length;j+=4)d=Math.max(d,Math.abs(u.pos[j]-v.pos[j]),Math.abs(u.pos[j+1]-v.pos[j+1]))
     assert(Number.isFinite(d),key)
     if(i<103)peak[key]=Math.max(peak[key]||0,d)
   }
 }
 assert(closed&&manual,'automatic and manual blink')
 for(const [key,extent] of Object.entries(peak))assert(extent>1,key+' '+extent)
 assert.equal(JSON.stringify(s.project()),before,'runtime must not change editor project')
 const still=s.draw(view,a),editor=s.draw(view)
 assert(still.pixels.length>editor.pixels.length,'stable GPU layer slots')
 const software={width:184,height:220,box:[515,0,1045,1250],pose:100}
 const ordinary=s.draw(software).pixels
 const layered=s.draw(software,a).pixels
 assert.deepEqual(ordinary,layered,'leaving runtime must restore editor textures')
 console.log('PASS linked joints, animated eyes and hair, blink, original project and editor pixels',peak)
 const change=(track,values)=>s.change({kind:'effect',track,values})
 assert.equal(a.tracks.length,15)
 for(const t of a.tracks)for(const key of t.keys)assert(a.layers.some(l=>l.key===key),key)
 change('flowL',{amount:0,cx:757,top:229,end:1215})
 change('blink',{depth:50,auto:0})
 const motion=(instance,i,track)=>({instance,time:i/30,track,guide:true,tap:1,blink:i>2?1:0,aim:[1290,443]})
 let moved=false,peakBlink=0
 for(let i=0;i<=14;i++){
   s.draw(view,a,motion(2,i,'flowL'))
   s.draw(view,b,motion(2,i,'flowR'))
   assert.deepEqual(a.guide[0],[757,229])
   assert(a.guide.every(p=>p[0]===757))
   if(b.guide.some(p=>Math.abs(p[0]-1265)>4))moved=true
   peakBlink=Math.max(peakBlink,a.blink)
 }
 assert(moved&&peakBlink>.43&&peakBlink<=.5,'right strand independent, edited blink depth')
 assert.throws(()=>change('flowL',{top:-1234}))
 assert.throws(()=>change('unknown',{amount:1}))
 s.change({kind:'undo'});assert.equal(s.doc.effects.blink.depth,100)
 s.change({kind:'redo'});assert.equal(s.doc.effects.blink.depth,50)
 const fs=require('fs'),path=require('path'),folder=fs.mkdtempSync(path.join(require('os').tmpdir(),'studio-effects-'))
 const file=path.join(folder,'saved.rig.json')
 try{
   s.save(file,'project')
   const other=await Session.open(file)
   assert.deepEqual(other.doc.effects,s.doc.effects)
   const run=await detail(other)
   for(let i=0;i<8;i++){
     const rt=motion(3,i,'plaitR')
     const left=s.draw(view,a,rt)
     const right=other.draw(view,run,{...rt,guide:false,track:null})
     assert(left.pixels.equals(right.pixels),'live editor must match reopened runtime geometry')
   }
   const old=s.project();delete old.effects
   fs.writeFileSync(file,JSON.stringify(old))
   assert.deepEqual((await Session.open(file)).doc.effects,require('../../tools/character/effects.cjs').defaults())
 }finally{fs.rmSync(file,{force:true});fs.rmdirSync(folder)}
 console.log('PASS authored hair/eyes, independent tracks, bounds, undo, F5 geometry, legacy and project round trip')
}
main().catch(e=>{console.error(e.message.slice(0,180));process.exitCode=1})

