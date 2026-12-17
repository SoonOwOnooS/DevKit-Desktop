'use strict'
// The two sleeve tiers use different UV slices of the same texture.
const {raster,canvas}=require('./paint.cjs')
module.exports=function thumbnail(m){
 const {width:w,height:h,pixels}=m.image
 const first=Math.round(m.src[3]*h),last=Math.round(m.src.at(-1)*h)
 let left=w,right=-1,top=h,bottom=-1
 for(let y=first;y<last;y++)for(let x=0;x<w;x++){
   if(pixels[(y*w+x)*4+3]<8)continue
   left=Math.min(left,x);right=Math.max(right,x);top=Math.min(top,y);bottom=Math.max(bottom,y)
 }
 if(right<left)return null
 const span=Math.max(right-left+1,bottom-top+1)*1.08
 const box=[m.x+(left+right+1-span)/2,m.y-first+(top+bottom+1-span)/2,span,span]
 const bytes=raster([{...m,opacity:1}],box,96,96,()=>true)
 return canvas(bytes,96,96).toBuffer('image/png').toString('base64')
}
