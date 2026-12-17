// Local coordinates and timing agree with the adjustable sleeve editor.
const garment=(()=>{
/*ENGINE*/
const frames=bloomProject.frames,sim=new Dynamics(d=>{
 const id=d>0?'left':'right',z=settings[id]
 return {damp:z.damp*.01,follow:z.follow*.01*gain[id]}
})
let left=0,right=0,tickAcc=0
function prepare(a){
 const {type,s,x,y,w,h}=a,n=Math.ceil(w/13),total=Math.ceil(h/13)
 const first=(type==='cuff'||type==='back')?5:0
 const last=(type==='frill'||type==='frillBack')?(s===1?21:20):total
 const k=last-first,src=new Float32Array((n+1)*(k+1)*4),ids=[]
 for(let j=0;j<=k;j++)for(let i=0;i<=n;i++){
  const p=j*(n+1)+i
  src[4*p]=x+w*i/n;src[4*p+1]=y+h*(j+first)/total
  src[4*p+2]=i/n;src[4*p+3]=(j+first)/total
  if(i&&j)ids.push(p-n-2,p,p-1,p-n-2,p-n-1,p)
 }
 a.indices=new Uint16Array(ids);a.nx=n;a.ny=k;a.v=src.slice();a.opacity=1
 const g=Object.keys(groups).find(g=>groups[g].includes(type))
 const m=a.panel={type,group:g,face:rear(type)?2:1,s,n,k,src,pos:a.v,x,y:y+h*first/total,w,h:h*k/total,first,total}
 m.delta=new Float32Array(src.length/2)
 surfaces.push(m)
}
function advance(dt,reset=false){
 left=1-arms.L.u;right=1-arms.R.u
 if(reset){sim.update(left,true,right);tickAcc=0;return}
 tickAcc+=dt
 while(tickAcc>=stepSize-1e-8){sim.update(left,false,right);tickAcc-=stepSize}
}
function renderMesh(){
 const patches=new Map(),ranges={}
 for(const m of surfaces){
  const {type,s,src,pos,delta,group}=m
  const range=ranges[group]??=[interval(left*100,group),interval(right*100,group)]
  const [a,b,wL]=range[0],[c,e,wR]=range[1]
  const la=field(a,m),lb=field(b,m),ra=field(c,m),rb=field(e,m)
  const edited=la||lb||ra||rb
  for(let i=0;i<src.length;i+=4){
   const x=src[i],y=src[i+1],d=s||(x<1033?1:-1)
   const [u,v]=sim.map(type,s,x,y)
   pos[i]=u;pos[i+1]=v
   if(!edited)continue
   const t=d===1?wL:wR,j=i/2,down=d===1?la:ra,fold=d===1?lb:rb
   delta[j]=(down?down[j]*(1-t):0)+(fold?fold[j]*t:0)
   delta[j+1]=(down?down[j+1]*(1-t):0)+(fold?fold[j+1]*t:0)
  }
  if(edited){
   if(!patches.has(m.group))patches.set(m.group,[])
   patches.get(m.group).push([m,delta])
  }
 }
 for(let pair of patches.values())safeAdd(pair)
 // Secondary motion is shared by both faces, and fades out at the wrist.
 for(const m of surfaces){
  const {pos,src,s,group}=m
  for(let i=0;i<src.length;i+=4){
   const x=src[i],y=src[i+1],d=s||(x<1033?1:-1)
   const id=d>0?'left':'right',wind=fabrics[id],a=sim.arms[d]
   const anchored=sm(785,1210,y)
   if(group==='cape'){
    const edge=sm(158,332,Math.abs(x-1033))*sm(770,1230,y),z=settings.drape
    const gait=28*a.a+20*(a.cap-a.a)
    const drag=28*a.a+20*(a.cap-a.a)*z.follow/z.damp
    pos[i]+=edge*(d*(gain.drape*values.drape*drag-gait)+clamp(wind.arm.a*120,-6,6)*z.wind*.01*gain.drape*amp)
   }else if(group==='upper'||group==='frill'||group==='cuff'){
    const u=sm(1170,1550,y),f=balance[id],z=settings[id]
    const flap=group==='upper'?wind.arm.a*80:mix(wind.bell.a*68,wind.cuff.a*77,u)
    const inertia=group==='upper'?d*15*(a.hem-a.a)*sm(1130,1300,y):0
    pos[i]+=clamp(f*flap*anchored,-12,12)+inertia*(gain[id]*z.follow/z.damp-1)
   }
   if(group!=='hand')pos[i+1]+=lift*(1-sm(670,1430,y))
  }
 }
}
return {prepare,advance,renderMesh,sim,armDuration,armEase,duration,releaseAt}
})()
function resetArms(){
 cycle=false;clockArms=0;rate=1
 for(const a of [arms.L,arms.R]){a.u=a.target=a.command=a.from=1-bloomProject.pose/100;a.age=2;a.span=1;a.v=0}
 garment.advance(0,true);uiArm()
}
function armStep(dt){
 rate=settings.pose.speed*.01
 if(cycle){
  clockArms+=dt*rate
  let f=clockArms%garment.duration
  arms.L.target=arms.R.target=f<garment.releaseAt?0:1
 }
 for(const a of [arms.L,arms.R]){
  if(a.command!==a.target){
   a.command=a.target;a.age=0;a.from=a.u
   a.span=garment.armDuration(a.target<a.u,abs(a.u-a.target))
  }
  a.age+=dt*rate
  const t=min(1,a.age/a.span),old=a.u
  a.u=t>=1?a.target:mix(a.from,a.target,garment.armEase(t))
  a.v=dt>0?(a.u-old)/dt:0
 }
 garment.advance(dt)
}
function shoulderSeam(x,y,p){
 const arm=garment.sim.arms[x<1033?1:-1]
 p.y+=arm.shrug*smooth(600,765,y)*(1-smooth(835,1110,y))
}
