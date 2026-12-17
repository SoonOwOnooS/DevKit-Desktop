'use strict'
// One live set of tracks, plus inactive takes. Layer art, mounts and the rest
// skeleton are shared. Editing never copies PNG data into the undo stack.
const ensure=(test,msg)=>{if(!test)throw Error(msg||'动作数据无效。')}
const emptyKeys=()=>[{},{},{}]
function init(doc){
 doc.clips??=[{name:doc.bloom?'双手交叠':'动作 1'}];doc.clipIndex??=0;doc.seconds??=doc.bloom?.7:2
 // Older projects used a single visibility list for all clips. Preserve
 // their previous appearance on first open, including manual changes.
 if(Array.isArray(doc.clips)&&Array.isArray(doc.hidden)){
   doc.clips.forEach((c,i)=>{
     if(i!==doc.clipIndex&&c&&c.hidden===undefined)c.hidden=doc.hidden.slice()
   })
 }
}
function validate(doc,parts,validateProject){
 const {clips,clipIndex}=doc
 ensure(Array.isArray(clips)&&clips.length>0&&clips.length<=40&&Number.isInteger(clipIndex)&&clips[clipIndex])
 ensure(new Set(clips.map(c=>c.name)).size===clips.length,'动作名称重复。')
 for(const [i,c] of clips.entries()){
   ensure(typeof c.name==='string'&&c.name.trim()===c.name&&c.name.length>=1&&c.name.length<=24&&!/[\r\n]/.test(c.name),'动作名称需要 1 至 24 个字符。')
   const time=i===clipIndex?doc.seconds:c.seconds
   ensure(Number.isFinite(time)&&time>=.4&&time<=12,'单程时长应为 0.4 至 12 秒。')
   if(i===clipIndex){ensure(Object.keys(c).length===1);continue}
   ensure(Array.isArray(c.keys)&&c.keys.length===doc.chains.length)
   validateProject({...doc,clips:undefined,pose:c.pose,mesh:c.mesh,effects:c.effects,hidden:c.hidden,
     chains:doc.chains.map((chain,index)=>({...chain,keys:c.keys[index]}))},parts)
 }
}
function snapshot(d){
 return {pose:d.pose,seconds:d.seconds,mesh:d.mesh,effects:d.effects,hidden:d.hidden,keys:d.chains.map(c=>c.keys)}
}
function select(d,id){
 const prev=d.clipIndex
 ensure(Number.isInteger(id)&&id>=0&&id<d.clips.length,'找不到指定动作。')
 if(id===prev)return
 const c=d.clips[id]
 Object.assign(d.clips[prev],snapshot(d))
 d.clipIndex=id;d.pose=c.pose;d.seconds=c.seconds;d.mesh=c.mesh;d.effects=c.effects;d.hidden=c.hidden
 d.chains.forEach((chain,i)=>chain.keys=c.keys[i])
 d.clips[id]={name:c.name}
}
function edit(d,op,images){
 const i=d.clipIndex,clips=d.clips
 switch(op.kind){
 case 'clipSelect':select(d,op.index);break
 case 'clipNew':{
   let no=clips.length+1
   while(clips.some(c=>c.name==='动作 '+no))no++
   // A blank take uses the original PSD visibility, so props enabled for
   // just one take cannot leak into the next. Duplicates keep that take.
   const data=op.copy?structuredClone(snapshot(d)):{
     pose:0,seconds:2,mesh:d.bloom?{...d.mesh,pose:0,frames:{}}:{frames:{}},
     effects:d.bloom?require('./effects.cjs').defaults():{},keys:d.chains.map(emptyKeys),
     hidden:images?images.flatMap((m,i)=>m.hidden?[i]:[]):d.hidden.slice()
   }
   clips.push({name:op.name??'动作 '+no,...data})
   select(d,clips.length-1);break
 }
 case 'clipDelete':
   ensure(clips.length>1,'至少保留一个动作。')
   select(d,i===0?1:i-1);clips.splice(i,1);if(i===0)d.clipIndex=0
   break
 case 'clipRename':clips[i].name=op.name;if(op.seconds!=null)d.seconds=op.seconds;break
 case 'clipDuration':d.seconds=op.seconds;break
 default:throw Error('未知动作操作。')
 }
}
function resize(doc,remove){
 for(const c of doc.clips||[])if(c.keys){
   if(remove==null)c.keys.push(emptyKeys())
   else c.keys.splice(remove,1)
 }
}
module.exports={init,validate,edit,resize}
