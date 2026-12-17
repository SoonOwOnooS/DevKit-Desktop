'use strict'
const {quality}=require('../mesh/grid.cjs')

// Use the same constrained joint edits as the editor. Testing a wrist alone
// would miss a sleeve carried by the upper segment or a fixed root.
function probe(session,chain){
 const {doc,parts}=session
 const pose=doc.pose
 session.calculate(pose)
 const base=parts.map(m=>m.pos.slice())
 const start=session.chains[chain.id].to
 const moved=new Set(),step=Math.min(10,session.extent*.018)
 let responsive=false
 try{
   for(const joint of [0,1,2]){
     for(const sign of [-1,1]){
       session.doc=doc
       session.change({kind:'joint',chain:chain.id,joint,dx:sign*step,dy:-sign*step*.43},true)
       if(session.chains[chain.id].to.some(([x,y],i)=>Math.hypot(x-start[i][0],y-start[i][1])>.005))responsive=true
       for(const m of parts){
         if(m.pos.some((v,i)=>Math.abs(v-base[m.id][i])>.005))moved.add(m.id)
       }
       if(responsive&&chain.layers.every(id=>moved.has(id)))break
     }
     if(responsive&&chain.layers.every(id=>moved.has(id)))break
   }
 }finally{session.doc=doc;session.calculate(pose)}
 return {chain:chain.id,responsive,moved:[...moved].sort((a,b)=>a-b),
   missing:chain.layers.filter(id=>!moved.has(id)),unexpected:[...moved].filter(id=>!chain.layers.includes(id))}
}
function inspect(session,verify=false){
 const {doc,parts}=session, map=session.bindingMap()
 const result={profile:doc.profile,pose:doc.pose,width:session.width,height:session.height,...map}
 if(!verify)return result
 const errors=[],warnings=[],probes=[]
 for(const part of map.parts)for(const id of part.linked){
   if(id>part.id&&String(part.chains)!==String(map.parts[id].chains))errors.push({kind:'splitPair',layers:[part.id,id]})
 }
 let minimum=Infinity,limited=0
 for(let p=0;p<=100;p++){
   if(session.calculate(p)<.999)limited++
   for(const m of parts){
     const {minAreaRatio,flippedCells}=quality(m)
     if(!Number.isFinite(minAreaRatio)||flippedCells)errors.push({kind:'invalidMesh',pose:p,layer:m.id,flippedCells})
     minimum=Math.min(minimum,minAreaRatio)
   }
 }
 session.calculate(doc.pose)
 for(const c of map.chains){
   if(!c.branchLayers.length){warnings.push({kind:'unboundChain',chain:c.id});continue}
   const test=probe(session,{...c,layers:c.branchLayers})
   probes.push(test)
   if(!test.responsive)warnings.push({kind:'noTravelAtPose',chain:c.id,pose:doc.pose})
   else if(test.missing.length)warnings.push({kind:'noMovementDetected',chain:c.id,layers:test.missing})
   if(test.unexpected.length)errors.push({kind:'unexpectedMotion',chain:c.id,layers:test.unexpected})
 }
 result.verification={passed:!errors.length,poses:101,minimumAreaRatio:minimum,limitedPoses:limited,probes,warnings,errors}
 return result
}
module.exports={inspect}
