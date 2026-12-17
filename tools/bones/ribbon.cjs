'use strict'
// Bend a narrow strip through the two attachments and the sag handle.
// Each half is a straight tangent joined to a circular bend. Measure the
// texture along the resulting path, so a deep U has no pinched inner tip.
function ribbon([s,,w],[S,M,W]){
 const rx=w[0]-s[0],ry=w[1]-s[1],base=Math.hypot(rx,ry)
 const dx=W[0]-S[0],dy=W[1]-S[1],span=Math.hypot(dx,dy)
 if(base<.01||span<.01)return null
 const mx=M[0]-(S[0]+W[0])/2,my=M[1]-(S[1]+W[1])/2
 const along=(dx*mx+dy*my)/span,rise=(dx*my-dy*mx)/span
 const h=Math.abs(rise),sign=rise<0?-1:1
 if(h<.001)return (x,y)=>{
   const t=((x-s[0])*rx+(y-s[1])*ry)/(base*base)
   const v=((y-s[1])*rx-(x-s[0])*ry)/base
   return [S[0]+t*dx-v*dy/span,S[1]+t*dy+v*dx/span]
 }
 // Rotate the tangent towards the user's handle. Keep each endpoint
 // above the tangent even when the handle approaches one of the ends.
 const b=Math.abs(along)
 const angle=Math.sign(along)*Math.min(Math.atan2(b,h),Math.atan2(h,span/2-b))
 const c=Math.cos(angle),z=Math.sin(angle)
 const tx=(dx*c+sign*dy*z)/span,ty=(dy*c-sign*dx*z)/span
 const nx=-sign*ty,ny=sign*tx
 const [u,v]=M
 function branch([x,y]){
   const radius=Math.max(.001,Math.abs((x-u)*tx+(y-v)*ty))
   const depth=Math.max(0,(u-x)*nx+(v-y)*ny)
   const q=Math.min(depth,radius)
   const turn=2*Math.atan2(q,2*radius-q)
   const arc=radius*turn
   return {radius,turn,arc,length:arc+Math.abs(depth-radius)}
 }
 const left=branch(S),right=branch(W)
 return (x,y)=>{
   const t=((x-s[0])*rx+(y-s[1])*ry)/(base*base)
   const side=((y-s[1])*rx-(x-s[0])*ry)/base*sign
   const dist=t*(left.length+right.length)-left.length
   const k=dist<0?-1:1,{radius,arc,turn}=dist<0?left:right
   const extra=Math.max(0,Math.abs(dist)-arc)
   const theta=extra?turn:Math.abs(dist)/radius
   const sn=Math.sin(theta),cs=Math.cos(theta)
   const i=k*((radius+side)*sn+extra*cs),j=(radius+side)*cs-radius-extra*sn
   return [u+i*tx+j*nx,v+i*ty+j*ny]
 }
}
module.exports={ribbon}
