'use strict'
// Imported layers have no anatomical assumptions. Each track lives in its
// layer's UV space, so its influence follows skinning and keyed mesh edits.
const {safeAdd}=require('../mesh/weights.cjs')
const param=(key,name,initial,min,max,step=1,unit='%')=>({key,name,initial,min,max,step,unit})
const parameters=[
 param('enabled','启用',0,0,1),param('mode','动作',0,0,6),
 param('amount','幅度',1.6,0,18,.1),param('period','周期',3.6,.4,12,.1,' 秒'),
 param('phase','相位',0,-180,180,1,'°'),param('angle','方向',0,-180,180,1,'°'),
 param('radius','影响半径',22,3,100),param('ax','固定点 X',50,0,100,.1),
 param('ay','固定点 Y',85,0,100,.1),param('bx','作用点 X',50,0,100,.1),
 param('by','作用点 Y',40,0,100,.1)
]
const initial=Object.fromEntries(parameters.map(p=>[p.key,p.initial]))
const presets={
 breath:{},sway:{mode:1,amount:4,period:2.8,ay:12,by:87},
 float:{mode:2,amount:3,period:3,angle:-90},
 local:{mode:3,amount:2.2,period:2.4,ay:35,by:65,radius:23},
 touch:{mode:5,amount:3.6,period:.8,ay:33,by:66,radius:21},
 gravity:{mode:6,amount:2.8,period:.9,ax:50,ay:14,bx:50,by:84,radius:68},
 follow:{mode:4,amount:3,ay:30,by:50,radius:20}
}
function tracks(parts){
 return parts.slice().reverse().map(m=>({id:'layer'+m.id,layer:m.id,title:m.title,section:'图层',keys:[m.title],
   box:[m.x,m.y,m.w,m.h],parameters}))
}
function layer(id,parts){
 const match=/^layer(0|[1-9]\d{0,2})(?:\.([1-9]|1[0-5]))?$/.exec(id)
 if(!match||!parts[+match[1]])throw Error('请指定有效图层和动效轨道。')
 return parts[+match[1]]
}
function check(data,parts){
 if(!data||typeof data!=='object'||Array.isArray(data)||Object.keys(data).length>600)throw Error('请检查动效轨道数量。')
 for(const [key,o] of Object.entries(data)){
   layer(key,parts)
   if(!o||Object.keys(o).length!==parameters.length)throw Error('动效参数不完整。')
   for(const p of parameters){
     const n=o[p.key]
     if(!Number.isFinite(n)||n<p.min||n>p.max||Math.abs(Math.round(n/p.step)-n/p.step)>1e-6)
       throw Error(p.name+' 超出可用范围。')
   }
 }
}
function edit(session,op){
 const {doc,parts}=session,m=layer(op.track,parts),id=op.track
 doc.layer=m.id
 if(op.reset===true){delete doc.effects[id];return}
 let o=doc.effects[id]||initial
 if(op.preset!=null){
    if(!Object.hasOwn(presets,op.preset))throw Error('未知的图层动效。')
    const local=o.mode>=3&&presets[op.preset].mode>=3
    const handles=local?{ax:o.ax,ay:o.ay,bx:o.bx,by:o.by,radius:o.radius}:{}
    o={...initial,...presets[op.preset],...handles,enabled:1}
 }else if(!op.values&&!op.move)throw Error('请指定动效或参数。')
 if(op.move){
    const {tip,dx,dy}=op.move
    if(![dx,dy].every(Number.isFinite))throw Error('拖动坐标无效。')
    session.calculate(doc.pose)
    const x=tip?'bx':'ax',y=tip?'by':'ay'
    const [u,v]=locate(m,o[x],o[y])
    const [a,b]=inverse(m,u+dx,v+dy,o[x],o[y])
    o={...o,[x]:a,[y]:b}
 }
 doc.effects[id]={...o,...op.values}
}
function locate(m,u,v){
 const x=u*m.n/100,y=v*m.k/100,i=Math.min(m.n-1,Math.floor(x)),j=Math.min(m.k-1,Math.floor(y))
 const p=m.pos,l=4*(j*(m.n+1)+i),stride=(m.n+1)*4,s=x-i,t=y-j
 return [0,1].map(k=>p[l+k]*(1-Math.max(s,t))+p[l+k+4]*Math.max(0,s-t)+p[l+k+stride]*Math.max(0,t-s)+p[l+k+stride+4]*Math.min(s,t))
}
const clamp=n=>Math.min(100,Math.max(0,n))
function inverse(m,x,y,u,v){
 // The two triangles may be rotated or sheared by a parent bone.
 for(let i=0;i<8;i++){
   const [a,b]=locate(m,u,v),du=u>99.9?-.1:.1,dv=v>99.9?-.1:.1
   const [c,d]=locate(m,u+du,v),[e,f]=locate(m,u,v+dv)
   const det=(c-a)*(f-b)-(d-b)*(e-a)
   if(Math.abs(det)<1e-12)break
   u=clamp(u+du*((x-a)*(f-b)-(y-b)*(e-a))/det)
   v=clamp(v+dv*((y-b)*(c-a)-(x-a)*(d-b))/det)
 }
 return [u,v].map(n=>Math.round(n*10)/10)
}
function apply(session,live){
 const {parts,doc}=session,deltas=new Map()
 let guide=null
 if(live.guide&&live.track?.startsWith('layer')){
   const o=doc.effects[live.track]
   if(o&&o.mode!==2){
     const m=layer(live.track,parts),end=locate(m,o.bx,o.by)
     if(o.mode>=3)end.push(Math.max(m.w,m.h)*o.radius/100)
     guide=[locate(m,o.ax,o.ay),end]
   }
 }
 for(const [id,o] of Object.entries(doc.effects)){
   if(!id.startsWith('layer')||!o.enabled||!o.amount)continue
   const m=layer(id,parts)
   if(!deltas.has(m))deltas.set(m,new Float32Array(m.pos.length/2))
   const d=deltas.get(m),extent=Math.max(m.w,m.h)
   const origin=o.mode===6?locate(m,o.ax,o.ay):null
   const gravity=o.mode===6?require('./gravity.cjs').turn(session,id,o,live,m,locate):0
   const t=2*Math.PI*(live.time||0)/o.period+o.phase*Math.PI/180
   const angle=o.angle*Math.PI/180,amplitude=extent*o.amount/100
   const ax=m.w*o.ax/100,ay=m.h*o.ay/100,ux=m.w*o.bx/100-ax,uy=m.h*o.by/100-ay
   const len=Math.hypot(ux,uy)||1,r=Math.max(.001,extent*o.radius/100)
   let dx=amplitude*Math.sin(t)*Math.cos(angle),dy=amplitude*Math.sin(t)*Math.sin(angle)
   if(o.mode===5){
     const cycles=live.tapTime==null?-1:live.tapTime/o.period
     const pulse=cycles<0?0:1.5*Math.sin(2*Math.PI*cycles)*Math.exp(-cycles*1.75)
     dx=amplitude*pulse*Math.cos(angle);dy=amplitude*pulse*Math.sin(angle)
   }
   if(o.mode===4){
     const [x,y]=locate(m,o.bx,o.by)
     dx=live.aim?live.aim[0]-x:0;dy=live.aim?live.aim[1]-y:0
     const f=amplitude/Math.max(.01,extent*.4,Math.hypot(dx,dy))
     dx*=f;dy*=f
   }
   for(let j=0;j<m.src.length;j+=4){
     const x=m.src[j+2]*m.w-ax,y=m.src[j+3]*m.h-ay
     const along=(x*ux+y*uy)/(len*len)
     let a=dx,b=dy
     if(o.mode===0){
       const w=Math.min(1,Math.max(0,along)),rise=amplitude*Math.sin(t)*w*w*(3-2*w)
       a=rise*ux/len+x*rise/extent*.55;b=rise*uy/len
     }else if(o.mode===1){
       const w=Math.min(1,Math.max(0,along))
       const theta=o.amount*.01*Math.sin(t-.85*w)*w
       a=x*(Math.cos(theta)-1)-y*Math.sin(theta);b=x*Math.sin(theta)+y*(Math.cos(theta)-1)
     }else if(o.mode>=3){
       const w=Math.max(0,1-((x-ux)**2+(y-uy)**2)/(r*r))**2*Math.min(1,Math.max(0,along))
       if(o.mode===6){
         const i=m.pos[j]-origin[0],k=m.pos[j+1]-origin[1]
         const theta=gravity*w,cs=Math.cos(theta)-1,sn=Math.sin(theta)
         a=i*cs+k*sn;b=k*cs-i*sn
       }else{a*=w;b*=w}
     }
     d[j/2]+=a;d[j/2+1]+=b
   }
 }
 let limit=1
 for(const [m,d] of deltas)limit=Math.min(limit,safeAdd([[m,d]]))
 return {limit,guide}
}
module.exports={tracks,check,edit,apply}
