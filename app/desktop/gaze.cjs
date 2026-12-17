'use strict'
// The iris and upper lid share one texture on each side of this particular rig.
// Keep the eye outline and eyelid pixels stationary. Fade travel near each corner.
const {abs,min,max,hypot,exp}=Math
function smooth(a,b,v){const x=min(1,max(0,(v-a)/(b-a)));return x*x*(3-2*x)}
function createGaze(assets){
 const eyes=assets.filter(a=>a.key==='eyeL'||a.key==='eyeR')
 for(const a of eyes){a.nx=Math.ceil(a.w/2.5);a.ny=Math.ceil(a.h/2.5)}
 const weights=new Map()
 let gazeX=0,gazeY=0
 return function look(dt,blink,gx,gy,options){
   if(options&&!options.enabled){gazeX=gazeY=0;return}
   const length=max(1,hypot(gx,gy))
   const smoothFollow=1-exp(-dt*(options?options.speed/100:1)*(length===1&&abs(gx)+abs(gy)<.001?7.8:15.6))
   gazeX+=(gx/length-gazeX)*smoothFollow;gazeY+=(gy/length-gazeY)*smoothFollow
   const visible=(1-smooth(.12,.92,blink))*(options?options.amount/100:1)
   if(visible<.001)return
   for(const a of eyes){
     const left=a.key==='eyeL',v=a.v
     let list=weights.get(a)
     if(!list){
       // UV and lid boundaries never change for this rig. Only move vertices
       // inside the eye, with the same falloff as the reference solver.
       const centre=left?934:1096,lower=left?496:485,values=[]
       for(let i=0;i<v.length;i+=4){
         const dx=a.x+a.w*v[i+2]-centre,y=a.y+a.h*v[i+3]
         const lid=left?459-.044*dx:448-.056*dx,travel=1-smooth(25,47,abs(dx))
         const wx=travel*smooth(lid-3,lid+4,y)*(1-smooth(lower-7,lower+2,y))
         const wy=smooth(lid,lid+12,y)*(1-smooth(lower-13,lower,y))*travel
         if(wx||wy)values.push(i,wx,wy)
       }
       weights.set(a,list=new Float64Array(values))
     }
     const sx=11.4*gazeX*visible,sy=4.8*gazeY*visible
     for(let j=0;j<list.length;j+=3){
       const i=list[j],lateral=sx*list[j+1]
       v[i]+=lateral
       v[i+1]+=sy*list[j+2]-lateral*(left?.044:.056)
     }
   }
 }
}
module.exports=createGaze
