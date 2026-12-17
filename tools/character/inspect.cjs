'use strict'
const {quality}=require('../mesh/grid.cjs')
const motion=require('./motion.cjs')
const clips=require('./clips.cjs')
function inspect(s,verify){
 const source=s.doc
 if(source.bloom)return require('../bones/check.cjs').inspect(s,verify)
 const tracks=motion.tracks(s.parts)
 const result={profile:source.profile,width:s.width,height:s.height,clipIndex:source.clipIndex,
  layers:tracks.map(({layer:id,title:name,id:track,box})=>({id,name,track,box})),
  ...s.bindingMap(),clips:[],parameters:tracks[0].parameters,presets:['breath','sway','float','local','follow','touch','gravity']}
 const errors=[],warnings=[]
 try{
   s.doc=structuredClone(source)
   for(let i=0;i<source.clips.length;i++){
     clips.edit(s.doc,{kind:'clipSelect',index:i})
     const {seconds,pose,effects,mesh,hidden}=s.doc
     const item={index:i,name:source.clips[i].name,seconds,pose,effects,hidden,
       meshKeys:Object.keys(mesh.frames).map(Number),boneKeys:s.state().boneKeys}
     result.clips.push(item)
     if(!verify)continue
     const moved=new Set()
     let base,delta=0,min=Infinity,limited=0
     for(let p=0;p<=100;p++){
       const a=s.calculate(p)
       const fx=motion.apply(s,{time:seconds*p/100,tapTime:seconds*p/100,aim:[s.width*p/100,s.height*.35]})
       if(Math.min(a,fx.limit)<.999)limited++
       if(!p)base=s.parts.map(m=>m.pos.slice())
       for(const m of s.parts){
         const q=quality(m)
         if(!Number.isFinite(q.minAreaRatio)||q.flippedCells)errors.push({clip:i,pose:p,layer:m.id,kind:'invalidSurface'})
         min=Math.min(min,q.minAreaRatio)
         if(s.doc.hidden.includes(m.id))continue
         for(let j=0;j<m.pos.length;j+=4){
           if(!m.cover[j/4])continue
           const dist=Math.hypot(m.pos[j]-base[m.id][j],m.pos[j+1]-base[m.id][j+1])
           if(dist>.01)moved.add(m.id)
           delta=Math.max(delta,dist)
         }
       }
     }
     item.check={poses:101,moved:[...moved],maxTravel:+delta.toFixed(3),minimumAreaRatio:min,limited}
     if(!moved.size)warnings.push({clip:i,kind:'noVisibleMotion'})
     if(limited)warnings.push({clip:i,kind:'limited',poses:limited})
   }
 }finally{s.doc=source;s.calculate(source.pose)}
 if(verify)result.verification={poses:source.clips.length*101,passed:!errors.length,errors,warnings}
 return result
}
module.exports={inspect}
