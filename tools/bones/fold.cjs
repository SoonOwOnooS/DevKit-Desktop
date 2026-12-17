'use strict'
const clamp=(a,l=0,h=1)=>Math.min(h,Math.max(l,a)),mix=(a,b,p)=>a+(b-a)*p
function sm(l,h,v){let t=clamp((v-l)/(h-l));return t*t*(3-2*t)}
const PI=Math.PI,stepSize=1/120
const foldTime=.70,returnTime=.75,releaseAt=foldTime+1.13,downAt=releaseAt+returnTime,duration=downAt+1.38
function armDuration(inward,distance){
 return (inward?foldTime:returnTime)*(.20+.8*Math.sqrt(distance))
}
// Speed is proportional to q^1.4 (1-q^14), q = 1-t. In both directions
// it peaks early and reaches zero at the destination.
function armEase(t){
 if(t<=0)return 0
 if(t>=1)return 1
 const q=1-t
 return 1-q**2.4*(1+(2.4/14)*(1-q**14))
}
function phase(u){return u<releaseAt?armEase(u/foldTime):1-armEase((u-releaseAt)/returnTime)}
// Recover the same point on the correct branch when playback resumes mid-pose.
function poseClock(p,dir){
 if(p<=0)return 0
 if(p>=1)return releaseAt-.28
 const progress=dir>0?p:1-p
 let lo=0,hi=1
 for(let i=0;i<22;i++){
  const t=(lo+hi)*.5
  if(armEase(t)<progress)lo=t
  else hi=t
 }
 return dir>0?mix(0,foldTime,(lo+hi)*.5):mix(releaseAt,downAt,(lo+hi)*.5)
}
const bones=[null,
 {s:[853,832],e:[794,1177],w:[750,1469],endX:950,elbowX:858,turn:.839,
  edge:[[722,1688],[720,1687],[709,1676]]},
 {s:[1222,834],e:[1267,1182],w:[1314,1471],endX:1125,elbowX:1204,turn:.838,
  edge:[[1341,1697],[1356,1689],[1360,1685]]}]
// Horizontal reach uses the same shoulder and elbow rotations as the folded pose.
for(const b of bones.slice(1)){
 const {s,e,w,endX,elbowX}=b
 b.upper=Math.hypot(e[0]-s[0],e[1]-s[1])
 b.fore=Math.hypot(w[0]-e[0],w[1]-e[1])
 b.a0=Math.asin((e[0]-s[0])/b.upper);b.a1=Math.asin((elbowX-s[0])/b.upper)
 b.b0=Math.asin((w[0]-e[0])/b.fore);b.b1=Math.asin((endX-elbowX)/b.fore)
}
// Support vertices on the actual opaque fingertip contour of the source art.
// Translate the complete palm as a unit so its lowest point stays on its own
// horizontal guide, even when a different finger becomes the lowest point.
function handOffset(ref,d,a,angle){
 const dx=(d===1?-2:13)*a,c=Math.cos(angle),s=Math.sin(angle)
 let low=-Infinity
 for(const [x,y] of ref.edge)
   low=Math.max(low,(y-ref.w[1])*c+(x-ref.w[0]-dx)*(1+.029*a)*s)
 return ref.edge[0][1]-ref.w[1]-low
}
function rig(d,p){
 const ref=bones[d>0?1:2],{s,e,w,turn}=ref
 const a=p-d*.065*p*(1-p)
 const shrug=-2.55*sm(0,.36,a)*(1-sm(.36,1,a))
 const S=[s[0],s[1]+shrug]
 const alpha=mix(ref.a0,ref.a1,a),beta=mix(ref.b0,ref.b1,a)
 const E=[s[0]+ref.upper*Math.sin(alpha),s[1]+ref.upper*Math.cos(alpha)]
 const angle=-d*turn*a
 const offset=handOffset(ref,d,a,angle)
 const W=[E[0]+ref.fore*Math.sin(beta),w[1]+Math.max(0,offset)]
 return {ref,d,a,shrug,S,E,W,angle,offset,
  elbowX:E[0]-e[0],wristX:W[0]-w[0]}
}
function bone(x,y,a,b,A,B){
 let dx=b[0]-a[0],dy=b[1]-a[1],n=Math.hypot(dx,dy),u=((x-a[0])*dx+(y-a[1])*dy)/(n*n),v=((x-a[0])*dy-(y-a[1])*dx)/n
 let i=B[0]-A[0],j=B[1]-A[1],m=Math.hypot(i,j)
 return [A[0]+u*i+v*j/m,A[1]+u*j-v*i/m]
}
function elbowSkin(r,x,y,fore){
 const {ref,S,E,W}=r,along=y-ref.e[1],outer=fore?1:-1
 const blend=sm(-54,54,along)
 // Both images share one bending zone, with the rounded end of the forearm
 // fitted inside the upper arm where they overlap.
 if(fore){
 const mid=ref.e[0]-r.d*.15*along
 x-=(x-mid)*.069*(1-sm(-8,57,along))
 }
 if(along*outer>=54)return fore?bone(x,y,ref.e,ref.w,E,W):bone(x,y,ref.s,ref.e,S,E)
 const u=bone(x,y,ref.s,ref.e,S,E),v=bone(x,y,ref.e,ref.w,E,W)
 return [mix(u[0],v[0],blend),mix(u[1],v[1],blend)]
}
const nx=18,ny=21,gridX=24,gridY=20,x0=216,y0=1170
function axis(d,y){return d===1?805-(y-1180)*.138:1298+(y-1180)*.069}
// Source-to-pose guides traced on the two PSD sleeve silhouettes. Each row
// stores displacements at five positions across the cloth, outside to inside.
// The centre of the fold runs outward under the elbow then curves into the wrist.
const profile=[
 //  y    left dx                right dx              left dy               right dy
 [1170,[48,44,44,49,53],    [94,91,87,86,82],    [30,29,27,26,25],    [28,27,26,25,24]],
 [1250,[66,61,53,57,69],    [99,93,80,83,91],    [41,34,25,15,10],    [39,32,24,13, 9]],
 [1320,[67,57,52,76,98],    [92,82,74,91,105],   [47,31,17,2,-10],    [42,31,20,3,-12]],
 [1400,[55,60,74,101,114],  [82,82,85,92,96],    [54,33,13,-12,-33],  [42,33,18,-13,-33]],
 [1460,[69,85,102,121,137], [96,99,108,110,113], [54,42,25,-11,-38], [41,34,19,-12,-35]],
 [1530,[90,105,122,132,127],[109,115,124,114,110],[44,43,23,-20,-55],[36,26,6,-23,-42]],
 [1590,[98,109,133,138,131],[115,119,130,119,116],[42,43,21,-19,-52],[37,25,5,-22,-42]]
]
function hermite(a,b,c,d,t){
 const k=t*(1-t)*.5
 return mix(b,c,t)+k*((1-t)*(2*b-a-c)+t*(2*c-b-d))
}
function section(v,u){
 const i=clamp(Math.floor(u),0,3)
 return hermite(v[i-1]??2*v[0]-v[1],v[i],v[i+1],v[i+2]??2*v[4]-v[3],u-i)
}
function pattern(d,lat,y){
 const portion=sm(1390,1520,y)
 const width=d===1?(lat<0?134:129):(lat<0?137:mix(151,145,portion))
 const u=2+2*clamp(lat/width,-1.24,1.24)
 let j=0
 while(j<profile.length-2&&y>profile[j+1][0])j++
 const t=(y-profile[j][0])/(profile[j+1][0]-profile[j][0])
 function sample(col){
  const f=k=>section(profile[clamp(k,0,profile.length-1)][col],u)
  return hermite(f(j-1),f(j),f(j+1),f(j+2),t)
 }
 const b=(cx,cy,wx,wy)=>Math.exp(-(((lat-cx)/wx)**2+((y-cy)/wy)**2))
 const center=b(-16,1406,30,55),rolled=b(40,1380,32,48)
 // Keep the turn-under at the lower hem in the panel's local frame. Abrupt
 // changes in shear here flatten the curls next to the wrist.
 const rim=sm(1440,1520,y),outer=1-sm(-135,-78,lat),lip=b(98,1452,35,65)
 const dx=2*center-2*rolled+2*b(9,1512,40,46)-3*outer*b(-136,1486,52,50)
 const tuck=d===1?2*b(-44,1526,39,64):-6*b(24,1546,27,45)-2.75*b(27,1548,15,18)
 const dy=2*center-rolled+tuck-6*outer*rim-5*lip
 return [d*(sample(d>0?1:2)+dx),sample(d>0?3:4)+dy]
}
class Panel{
 constructor(d){
 this.d=d;this.nodes=[];this.links=[]
 for(let j=0;j<=ny;j++)for(let i=0;i<=nx;i++){
  const k=this.nodes.length, y=y0+gridY*j, lat=i*gridX-x0,x=axis(d,y)+lat*d
  const lock=sm(0,72,y-y0)*(1-.83*sm(1320,1530,y)*sm(12,117,lat))
  let loose=lock*(1-.52*sm(-114,113,lat))*sm(1170,1470,y)
  const [dx,dy]=pattern(d,lat,y)
  this.nodes.push({x,y,X:x,Y:y,rx:x,ox:x,vx:0,lock,loose,dx,dy,sx:0,sy:0,
    follow:sm(1190,1530,y)*(.72+.28*sm(-122,88,lat))})
  if(i)this.links.push([k-1,k,.41])
  if(j)this.links.push([k-nx-1,k,.48])
  if(i&&j)this.links.push([k-nx-2,k,.13])
  if(i<nx&&j)this.links.push([k-nx,k,.13])
 }
 }
 update(r,reset,control){
 const dt=stepSize,nodes=this.nodes
 const e=clamp(r.elbowX/(r.ref.elbowX-r.ref.e[0]))
 const w=clamp(r.wristX/(r.ref.endX-r.ref.w[0]))
 const bend=clamp(Math.sin(Math.abs(r.angle))/Math.sin(r.ref.turn))
 for(let n of nodes){
  let X=n.x+n.dx*mix(e,w,n.follow),ox=n.X
  // Bend about the wrist line without an extra lift in the middle of the motion.
  n.Y=n.y+n.dy*bend
  const du=X-n.rx
  n.rx=X
  if(reset||!n.lock){n.X=X;n.vx=0;continue}
  const f=22-11*n.loose,k=f*f*dt,b=2*f*(.82-.29*n.loose)*dt*(control?.damp??1)
  let follow=1-(.17+.86*n.loose)*(control?.follow??1)
  n.vx+=(X-ox-du)*k+b*(du*follow/dt-n.vx)
  let lim=6+33*n.loose
  n.X=X+clamp(ox+n.vx*dt-X,-lim,lim)*n.lock
  n.ox=ox
 }
 if(reset){for(let n of nodes){n.sx=n.X-n.x;n.sy=n.Y-n.y}return}
 for(let iter=0;iter<3;iter++)for(let k=0;k<this.links.length;k++){
  const link=this.links[k],a=nodes[link[0]],b=nodes[link[1]]
  const i=b.X-a.X,j=b.Y-a.Y,dx=b.rx-a.rx
  let err=(1-Math.sqrt((dx*dx+j*j)/Math.max(1,i*i+j*j)))*link[2]*.62,scale=1/(a.lock+b.lock+.001)
  let u=(i*err+(i-dx)*.019)*scale
  a.X+=u*a.lock;b.X-=u*b.lock
 }
 for(let n of nodes){
  if(n.lock)n.vx=(n.X-n.ox)/dt
  n.sx=n.X-n.x;n.sy=n.Y-n.y
 }
 }
 point(x,y){
 let u=clamp(((x-axis(this.d,y))*this.d+x0)/gridX,0,nx-.0001),v=clamp((y-y0)/gridY,0,ny-.0001)
 let i=u|0,j=v|0,n=this.nodes;u-=i;v-=j
 const row=(field,k)=>{
  const s=clamp(k,0,ny)*(nx+1)
  return hermite(n[s+Math.max(0,i-1)][field],n[s+i][field],n[s+i+1][field],n[s+Math.min(nx,i+2)][field],u)
 }
 const bicubic=field=>hermite(row(field,j-1),row(field,j),row(field,j+1),row(field,j+2),v)
 return [x+bicubic('sx'),y+bicubic('sy')]
 }
}
class Dynamics{
 constructor(response=null){
 this.response=response
 this.sheet={1:new Panel(1),'-1':new Panel(-1)}
 this.arms={};this.update(0,true)
 }
 update(p,reset=false,rightP=p){
 this.p=p
 for(let d of [1,-1]){
 const prev=this.arms[d],r=this.arms[d]=rig(d,d===1?p:rightP)
 this.sheet[d].update(r,reset,this.response?.(d))
 for(let name of ['cap','hem']){
 let target=r.a
 if(reset){r[name]=target;r[name+'v']=0;continue}
 const w=name==='hem'?16:12,f=prev[name],v=prev[name+'v']
 const dv=(target-f)*w*w-1.68*w*v
 r[name+'v']=v+dv*stepSize
 r[name]=f+r[name+'v']*stepSize
 }
 }
 // As the wrists meet, the far hand rests a little farther back along
 // its forearm. An isolated arm never needs to clear the near palm.
 this.contact=sm(.48,1,Math.min(this.arms[1].a,this.arms[-1].a))
 }
 map(type,d,x,y){
 if(type==='cape'||type==='lining'){
 const z=x-1033,s=z<0?1:-1,r=this.arms[s],h=sm(770,1230,y)
 const edge=h*sm(158,332,Math.abs(z))
 return [x+s*(28*r.a+20*(r.cap-r.a))*edge,y]
 }
 if(!d)return [x,y]
 const r=this.arms[d],{ref,S,E,W,a}=r
 const tuck=d===-1?this.contact:0
 switch(type){
 case 'arm':{
 const [bx,by]=elbowSkin(r,x,y,false),t=sm(850,960,y)
 return [mix(x,bx,t),mix(y+r.shrug,by,t)]
 }
 case 'fore':{
 let [px,py]=elbowSkin(r,x,y,true)
 let v=y-ref.w[1],ax=Math.atan2(E[0]-W[0],W[1]-E[1])
 let u=(x-ref.w[0]-.13*v*(-d))*(1-.28*sm(-45,24,v))
 let t=sm(-98,0,v),rot=mix(ax,r.angle,.54*sm(-61,30,v))
 let cy=v
 const ease=tuck*sm(ref.e[1]+45,ref.w[1]-50,y)
 return [mix(px,W[0]+u*Math.cos(rot)-cy*Math.sin(rot),t)+20*ease,mix(py,W[1]+u*Math.sin(rot)+cy*Math.cos(rot),t)-11*ease]
 }
 case 'hand':{
 let v=y-ref.w[1],ax=Math.atan2(E[0]-W[0],W[1]-E[1])
 let corr=d===1?-3-.226*v:17+.21*v
 let k=sm(-8,79,v),u=(x-ref.w[0]-mix(corr,(d===1?-2:13)*a,k))*(1+.029*a)
 let rad=mix(ax,r.angle,sm(-62,40,v)),cs=Math.cos(rad),sn=Math.sin(rad)
 return [W[0]+u*cs-v*sn+20*tuck,ref.w[1]+r.offset+u*sn+v*cs-11*tuck]
 }
 case 'top':
 case 'topBack':{
 let q=sm(849,1205,y),edge=sm(1130,1300,y),u=(x-(d===1?787:1301))*d
 const roll=sm(-120,100,u)
 const outer=1-sm(-99,35,u), flare=sm(900,1130,y)*(1-sm(1170,1285,y))
 // Register the underside just behind the rolled edge on the outside of each elbow.
 const tip=sm(1140,1270,y)*(1-sm(-114,-54,u))
 const back=type==='topBack'
 const reach=d>0?.96:1.02
 return [x+reach*r.elbowX*q+d*(edge*(.052*u*a+15*(r.hem-a))-a*40*outer*flare+tip*(back?(d>0?-3:-1.85):9)),
   y+a*edge*((d>0?40:25)*(1-roll)-10*roll)+tip*(back?(d>0?-.8:3.3):3)]
 }
 default:return this.sheet[d].point(x,y)
 }
 }
}


module.exports={Dynamics,rig,bones,armEase,phase,poseClock,armDuration,clamp,mix,sm,bone,stepSize,duration,foldTime,returnTime}
