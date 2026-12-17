'use strict'
const {sm,mix,clamp,bone}=require('./fold.cjs')
const rules=require('./limits.cjs')
const {safeAdd,fits}=require('../mesh/weights.cjs')
function offset(track={},p){
 const keys=Object.keys(track).map(Number).sort((a,b)=>a-b)
 let a=0,b=100
 for(const k of keys){if(k<=p)a=k;if(k>=p){b=k;break}}
 const t=a===b?0:sm(a,b,p)
 return [0,1].map(j=>mix(track[a]?.[j]||0,track[b]?.[j]||0,t))
}
function skeleton(doc,sim,p){
 return doc.chains.map((chain,i)=>{
  const arm=i<2&&sim?.arms[i?-1:1],from=arm?[arm.S,arm.E,arm.W]:chain.rest
  if(chain.limits?.enabled){
    const deltas=chain.keys.map(track=>offset(track,p))
    const range=chain.fold?require('./gesture.cjs').available(chain.limits,arm,i):chain.limits
    const at=f=>rules.solve(from,deltas,range,f)
    const to=at(1)
    const row={name:chain.name,from,to,range:chain.fold?range:undefined,index:i,changed:to.some((v,k)=>dist(v,from[k])>.00001)}
    Object.defineProperty(row,'at',{value:at,writable:true})
    return row
  }
  let dx=0,dy=0
  const to=from.map((v,k)=>{
    const delta=offset(chain.keys[k],p)
    dx+=delta[0];dy+=delta[1]
    return [v[0]+dx,v[1]+dy]
  })
  return {name:chain.name,from,to,index:i,changed:!!to.find((v,k)=>Math.hypot(v[0]-from[k][0],v[1]-from[k][1])>.00001)}
 })
}
function joint(doc,p,i,j,dx,dy,bind,sim){
 const chain=doc.chains[i]
 if(!chain||![0,1,2].includes(j))throw Error('找不到关节。')
 if(bind){
   if(doc.bloom&&i<2||!chain.rest)throw Error('原角色的绑定锚点由其专用骨架定义。')
   const before=chain.rest.map(p=>p.slice())
   const q=chain.rest[j]
   chain.rest[j]=[q[0]+dx,q[1]+dy]
   for(let k=1;k<=2;k++)if(dist(chain.rest[k-1],chain.rest[k])<.01)throw Error('相邻绑定点不能重合。')
   // Keep the child's neutral transform unchanged when only its parent's
   // calibration changes. Origins may have been recorded at a posed frame.
   for(const {parent} of doc.chains)if(parent?.chain===i){
     const a=anchor({to:before},parent.joint),b=anchor({to:chain.rest},parent.joint)
     const [x,y,r]=parent.origin,t=r-a[2],u=b[0]-a[0],v=b[1]-a[1]
     parent.origin=[x+u*Math.cos(t)-v*Math.sin(t),y+v*Math.cos(t)+u*Math.sin(t),r+b[2]-a[2]]
   }
 }else{
   const track=chain.keys[j],[x,y]=offset(track,p)
   if(chain.limits?.enabled){
      const arm=i<2&&sim?.arms[i?-1:1],from=arm?[arm.S,arm.E,arm.W]:chain.rest
      const range=chain.fold?require('./gesture.cjs').available(chain.limits,arm,i):chain.limits
      track[p]=rules.move(from,chain.keys.map(k=>offset(k,p)),range,j,dx,dy)
   }else track[p]=[x+dx,y+dy]
 }
}
function dist(a,b){return Math.hypot(a[0]-b[0],a[1]-b[1])}
// Store each child in the coordinate system in which it was drawn.
// Parent chains precede children, so the parent's clamped pose is final here.
function anchor(row,j){
 const a=row.to[j===0?0:j-1],b=row.to[j===0?1:j]
 return [...row.to[j],Math.atan2(b[1]-a[1],b[0]-a[0])]
}
function follow(row,link,rows){
 const [x,y,theta]=anchor(rows[link.chain],link.joint),[a,b,start]=link.origin
 const t=row.rotation=theta-start,cs=Math.cos(t),sn=Math.sin(t)
 const apply=points=>points.map(([u,v])=>[x+(u-a)*cs-(v-b)*sn,y+(u-a)*sn+(v-b)*cs])
 const at=row.at
 if(at)row.at=f=>apply(at(f))
 row.from=apply(row.from);row.to=apply(row.to)
 row.changed||=Math.abs(t)>1e-8||Math.hypot(x-a,y-b)>1e-6
}

function skin(parts,chains,doc){
 const limits={}
 for(const chain of chains){
   const parent=doc.chains[chain.index].parent
   const rest=chain.from
   if(parent)follow(chain,parent,chains)
   const {from,to,index}=chain
   const affected=parts.filter(m=>doc.bindings[m.id]===index||
     doc.bloom&&index<2&&m.group==='cape'&&!doc.mounts?.[m.id])
   if(!chain.changed&&!affected.some(m=>doc.mounts?.[m.id]?.arm))continue
   function displace(pose){
   const [S,E,W]=pose,entries=[]
   if(Math.min(dist(S,E),dist(E,W))<.01)throw Error('相邻关节不能重合。')
   for(const m of affected){
     // A layer attached at a posed frame has its own reference joints.
     // Transform directly from those joints, never apply a second rest offset.
     const [s,e,w]=doc.mounts?.[m.id]?.arm||rest
     const segment=Math.min(dist(s,e),dist(e,w))
     const zone=segment*(doc.chains[index].limits?.softness??28)/100
     if(segment<.01)throw Error('相邻关节不能重合。')
     const len=dist(s,w)||1,ux=(w[0]-s[0])/len,uy=(w[1]-s[1])/len
     const cape=doc.bloom&&index<2&&m.group==='cape'&&!doc.mounts?.[m.id]
     const d=new Float32Array(m.pos.length/2)
     const strip=(!doc.bloom||index>=2)&&doc.chains[index].limits?.ribbon&&!chain.at&&
       require('./ribbon.cjs').ribbon([s,e,w],pose)

     for(let j=0;j<m.pos.length;j+=4){
       const x=m.pos[j],y=m.pos[j+1]
       if(strip){
         const [u,v]=strip(x,y)
         d[j/2]=u-x;d[j/2+1]=v-y
         continue
       }
       if(cape&&(x<1033)!==(index===0))continue
       const blend=sm(-zone,zone,(x-e[0])*ux+(y-e[1])*uy)
       const a=bone(x,y,s,e,S,E),b=bone(x,y,e,w,E,W)
       const influence=cape?sm(72,320,Math.abs(x-1033))*sm(700,1120,y):1
       d[j/2]=(mix(a[0],b[0],blend)-x)*influence
       d[j/2+1]=(mix(a[1],b[1],blend)-y)*influence
     }
     entries.push([m,d])
   }
   return entries
   }
   const i=index
   let entries=displace(to)
   if(!chain.at&&doc.chains[i].limits?.ribbon&&!entries.every(([m,d])=>fits(m,d,1))){
     // A tight fold can pinch the inner edge. Ease only the bend first,
     // keeping the two attachments on the parent and the pinned endpoint.
     const [a,b,c]=to,mid=[(a[0]+c[0])*.5,(a[1]+c[1])*.5]
     if(dist(a,c)>.02){
       const at=t=>[a,[mix(mid[0],b[0],t),mix(mid[1],b[1],t)],c]
       let lo=0,hi=1
       for(let k=0;k<11;k++){
         const t=(lo+hi)/2
         if(displace(at(t)).every(([m,d])=>fits(m,d,1)))lo=t
         else hi=t
       }
       to[1]=at(lo)[1]
       entries=displace(to)
       limits['ribbon'+i]=lo
     }
   }
   if(chain.at){
     // Reduce angular travel before skinning. Interpolating Cartesian points
     // after solving would shorten bones and break local limits.
     let f=1,work=entries
     const safe=items=>items.every(([m,d])=>fits(m,d,1))
     if(!safe(work)){
       let lo=0,hi=1
       for(let k=0;k<10;k++){
         const mid=(lo+hi)*.5
         if(safe(displace(chain.at(mid))))lo=mid
         else hi=mid
       }
       f=lo;chain.to=chain.at(f);work=displace(chain.to)
     }
     limits['bone'+i]=f
     if(f>0)safeAdd(work)
     continue
   }
   const limit=limits['bone'+i]=safeAdd(entries)
   for(const [k,q] of chains[i].to.entries()){
     const f=chains[i].from[k]
     q[0]=mix(f[0],q[0],limit);q[1]=mix(f[1],q[1],limit)
   }
 }
 return limits
}
function createChain(name,x,y,w,h){
 return {name,rest:[.12,.5,.88].map(t=>[x+w/2,y+h*t]),keys:[{},{},{}]}
}
module.exports={skeleton,joint,skin,createChain,anchor,offset}
