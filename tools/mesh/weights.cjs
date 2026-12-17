'use strict'
const {sm}=require('../bones/fold.cjs')
const tier=g=>g==='frill'||g==='cuff'
const cloth=g=>tier(g)||g==='upper'||g==='cape'
const rear=t=>['frillBack','back','topBack','lining'].includes(t)
const surfaces=[],fieldCache=new WeakMap()
function interval(p,g,frames){
 const ks=Object.keys(frames).filter(k=>frames[k][g]).map(Number)
 let a=0,b=100
 for(let k of ks){if(k<=p&&k>a)a=k;if(k>=p&&k<b)b=k}
 const f=a===b?0:sm(a,b,p)
 return [frames[a]?.[g],frames[b]?.[g],f]
}
function field(stamps,m){
 if(!stamps?.length)return null
 let cache=fieldCache.get(stamps)
 if(!cache)fieldCache.set(stamps,cache=new Map())
 if(cache.has(m))return cache.get(m)
 let delta=null
 for(const [g,side,x,y,r,dx,dy,face] of stamps){
  if(g!==m.group||side!==m.s||face&&face!==m.face)continue
  if(!delta)delta=new Float32Array(m.src.length/2)
  let inv=1/(r*r)
  let x1=Math.max(0,Math.floor((x-m.x-r)*m.n/m.w)),x2=Math.min(m.n,Math.ceil((x-m.x+r)*m.n/m.w))
  let y1=Math.max(0,Math.floor((y-m.y-r)*m.k/m.h)),y2=Math.min(m.k,Math.ceil((y-m.y+r)*m.k/m.h))
  for(let j=y1;j<=y2;j++)for(let i=x1;i<=x2;i++){
   let k=2*(j*(m.n+1)+i),u=m.src[2*k]-x,v=m.src[2*k+1]-y
   let t=1-(u*u+v*v)*inv
   if(t<=0)continue
   delta[k]+=dx*t*t;delta[k+1]+=dy*t*t
  }
 }
 cache.set(m,delta)
 return delta
}
// Check the actual two WebGL triangles of every cell. Apply a common limit
// on paired layers so that a strong pull cannot flip one of the linings.
function fits(m,d,f){
 const p=m.pos,stride=(m.n+1)*4,min=.105*m.w*m.h/(m.n*m.k)
 for(let j=1;j<=m.k;j++)for(let i=1;i<=m.n;i++){
  let c=j*stride+i*4,a=c-stride-4,b=a+4,e=c-4
  let ax=p[a]+f*d[a/2],ay=p[a+1]+f*d[a/2+1]
  let bx=p[b]+f*d[b/2]-ax,by=p[b+1]+f*d[b/2+1]-ay
  let cx=p[c]+f*d[c/2]-ax,cy=p[c+1]+f*d[c/2+1]-ay
  let ex=p[e]+f*d[e/2]-ax,ey=p[e+1]+f*d[e/2+1]-ay
  if(bx*cy-by*cx<min||cx*ey-cy*ex<min)return false
 }
 return true
}
function safeAdd(list){
 let lim=1
 for(let [m,d] of list){
  if(fits(m,d,lim))continue
  let lo=0,hi=lim
  for(let n=0;n<11;n++){let mid=(lo+hi)/2;if(fits(m,d,mid))lo=mid;else hi=mid}
  lim=lo
 }
 for(let [m,d] of list){
  for(let i=0;i<d.length;i+=2){m.pos[2*i]+=lim*d[i];m.pos[2*i+1]+=lim*d[i+1]}
 }
 return lim
}

module.exports={interval,field,fits,safeAdd,rear,tier,cloth}
