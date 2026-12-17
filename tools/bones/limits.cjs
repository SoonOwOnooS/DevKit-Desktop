'use strict'
// Offsets of child joints are stored in parent space on constrained chains.
// The arm solver supplies the current nominal pose for the bundled character.
const rad=Math.PI/180
function valid(r){
 return r&&(r.ribbon==null||typeof r.ribbon==='boolean')&&(r.pinChildTips==null||typeof r.pinChildTips==='boolean')&&(r.softness==null||Number.isFinite(r.softness)&&r.softness>=5&&r.softness<=80)&&typeof r.enabled==='boolean'&&Number.isFinite(r.radius)&&r.radius>=0&&r.radius<=1e5&&
   [1,2].every(i=>Number.isFinite(r['min'+i])&&Number.isFinite(r['max'+i])&&
    -180<=r['min'+i]&&r['min'+i]<=0&&0<=r['max'+i]&&r['max'+i]<=180)
}
function rotate(x,y,t){const c=Math.cos(t),s=Math.sin(t);return [c*x-s*y,s*x+c*y]}
function root(x,y,l){
 const f=Math.min(1,l.radius/(Math.hypot(x,y)||1))
 return [x*f,y*f]
}
function angle(v,x,y,l,j){
 const [a,b]=v
 if(Math.hypot(x,y)<1e-7)return 0
 const r=Math.atan2(a*y-b*x,a*x+b*y)
 return Math.max(l['min'+j]*rad,Math.min(l['max'+j]*rad,r))
}
const diff=(p,q)=>[p[0]-q[0],p[1]-q[1]]
function solve(from,delta,l,f=1){
 const d=root(...delta[0],l),to=[[from[0][0]+f*d[0],from[0][1]+f*d[1]]]
 let theta=0
 for(let j=1;j<=2;j++){
   const v=diff(from[j],from[j-1])
   theta+=f*angle(v,v[0]+delta[j][0],v[1]+delta[j][1],l,j)
   const [x,y]=rotate(...v,theta)
   to.push([to[j-1][0]+x,to[j-1][1]+y])
 }
 return to
}
function move(from,delta,l,j,dx,dy){
 const to=solve(from,delta,l)
 if(!j)return root(to[0][0]-from[0][0]+dx,to[0][1]-from[0][1]+dy,l)
 const [x,y]=diff(to[j],to[j-1]),v=diff(from[j],from[j-1])
 const u=diff(from[1],from[0]),w=diff(to[1],to[0])
 const parent=j<2?0:Math.atan2(u[0]*w[1]-u[1]*w[0],u[0]*w[0]+u[1]*w[1])
 const p=rotate(x+dx,y+dy,-parent)
 return diff(rotate(...v,angle(v,...p,l,j)),v)
}
module.exports={valid,solve,move}
