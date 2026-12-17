'use strict'
const {createCanvas,ImageData}=require('@napi-rs/canvas')
function prepare(image,part){
 const {width:w,height:h,pixels:pix}=image
 // Match the original wrist fade and premultiply before texture filtering.
 for(let y=0;y<h;y++){
  const smooth=t=>{t=Math.max(0,Math.min(1,t));return t*t*(3-2*t)}
  const q=y/h,f=part==='hand'?smooth((q-.05)/.126):1
  const light=part==='hand'?1-smooth((q-.16)/.27):0,shade=part==='fore'?smooth((q-.64)/.25):0
  for(let j=y*w*4;j<(y+1)*w*4;j+=4){
   const a=pix[j+3]=Math.round(pix[j+3]*f)
   if(!a){pix[j]=pix[j+1]=pix[j+2]=0;continue}
   pix[j]=Math.round(Math.min(255,(pix[j]+light*29)*(1-.127*shade))*a/255)
   pix[j+1]=Math.round(Math.min(255,(pix[j+1]+light*54)*(1-.235*shade))*a/255)
   pix[j+2]=Math.round(Math.min(255,(pix[j+2]+light*49)*(1-.201*shade))*a/255)
  }
 }
 return image
}
// Inverse texture mapping on two triangles per cell. A half-open scanline
// keeps adjacent translucent faces from leaving a crack or a double edge.
function raster(parts,box,W,H,visible){
 const out=Buffer.alloc(W*H*4),sx=W/box[2],sy=H/box[3]
 for(const m of parts){
  if(!visible(m))continue
  const {width:w,height:h,pixels}=m.image,p=m.pos,opacity=m.opacity
  const v=m.raster??=new Float64Array(p.length)
  for(let j=0;j<p.length;j+=4){
    v[j]=(p[j]-box[0])*sx-.5;v[j+1]=(p[j+1]-box[1])*sy-.5
    v[j+2]=p[j+2]*w-.5;v[j+3]=p[j+3]*h-.5
  }
  for(let y=1;y<=m.k;y++)for(let x=1;x<=m.n;x++){
   const c=(y*(m.n+1)+x)*4,a=c-(m.n+2)*4,b=a+4,d=c-4
   triangle(a,b,c);triangle(a,c,d)
  }
  function triangle(a,b,c){
   const ax=v[a],ay=v[a+1],bx=v[b],by=v[b+1],cx=v[c],cy=v[c+1]
   const low=Math.max(0,Math.ceil(Math.min(ay,by,cy))),high=Math.min(H,Math.ceil(Math.max(ay,by,cy)))
   if(high<=low||Math.max(ax,bx,cx)<0||Math.min(ax,bx,cx)>=W)return
   const div=(bx-ax)*(cy-ay)-(by-ay)*(cx-ax)
   if(div<1e-10)return
   const u=v[a+2],t=v[a+3],du=v[b+2]-u,dv=v[c+2]-u,dt=v[b+3]-t,ds=v[c+3]-t
   const ux=(du*(cy-ay)-dv*(by-ay))/div,uy=(dv*(bx-ax)-du*(cx-ax))/div
   const vx=(dt*(cy-ay)-ds*(by-ay))/div,vy=(ds*(bx-ax)-dt*(cx-ax))/div
   for(let y=low;y<high;y++){
    let first,last
    if((ay<=y)!==(by<=y))first=ax+(bx-ax)*(y-ay)/(by-ay)
    if((by<=y)!==(cy<=y)){const x=bx+(cx-bx)*(y-by)/(cy-by);if(first===undefined)first=x;else last=x}
    if((ay<=y)!==(cy<=y))last=ax+(cx-ax)*(y-ay)/(cy-ay)
    const x0=Math.max(0,Math.ceil(Math.min(first,last))),x1=Math.min(W,Math.ceil(Math.max(first,last)))
    let px=u+ux*(x0-ax)+uy*(y-ay),py=t+vx*(x0-ax)+vy*(y-ay)
    for(let x=x0;x<x1;x++,px+=ux,py+=vx){
     let tx=Math.max(0,Math.min(w-1,px)),ty=Math.max(0,Math.min(h-1,py)),ix=tx|0,iy=ty|0
     let k=(iy*w+ix)*4,r=ix<w-1?k+4:k,q=iy<h-1?w*4:0
     if(!(pixels[k+3]|pixels[r+3]|pixels[k+q+3]|pixels[r+q+3]))continue
     tx-=ix;ty-=iy
     const aa=(1-tx)*(1-ty)*opacity,bb=tx*(1-ty)*opacity,cc=(1-tx)*ty*opacity,dd=tx*ty*opacity
     const alpha=pixels[k+3]*aa+pixels[r+3]*bb+pixels[k+q+3]*cc+pixels[r+q+3]*dd,left=1-alpha/255
     const o=4*(y*W+x)
     for(let j=0;j<3;j++)out[o+2-j]=Math.min(255,pixels[k+j]*aa+pixels[r+j]*bb+pixels[k+q+j]*cc+pixels[r+q+j]*dd+out[o+2-j]*left+.5)
     out[o+3]=Math.min(255,alpha+out[o+3]*left+.5)
    }
   }
  }
 }
 return out
}
function canvas(buffer,w,h){
 const a=new Uint8ClampedArray(buffer.length)
 for(let i=0;i<a.length;i+=4){
   const z=buffer[i+3];if(!z)continue
   for(let j=0;j<3;j++)a[i+j]=buffer[i+2-j]*255/z
   a[i+3]=z
 }
 const c=createCanvas(w,h)
 c.getContext('2d').putImageData(new ImageData(a,w,h),0,0)
 return c
}
function overlay(c,box,points,bones){
 const g=c.getContext('2d'),sx=c.width/box[2],sy=c.height/box[3]
 const pt=p=>[(p.x-box[0])*sx,(p.y-box[1])*sy]
 g.lineCap='round';g.lineJoin='round'
 function line(a,b,color,width){g.beginPath();g.moveTo(...pt(a));g.lineTo(...pt(b));g.lineWidth=width;g.strokeStyle=color;g.stroke()}
 function dot(p,r,color){g.beginPath();g.arc(...pt(p),r,0,Math.PI*2);g.fillStyle=color;g.fill();g.strokeStyle='white';g.lineWidth=1.4;g.stroke()}
 if(bones)for(const row of bones){
   const pts=row.to.map(([x,y])=>({x,y}))
   for(let i=1;i<pts.length;i++){line(pts[i-1],pts[i],'#103b42',7);line(pts[i-1],pts[i],'#67f9ca',3)}
   for(let p of pts)dot(p,6,'#007864')
 }
 if(points){
   const x={},y={}
   for(let p of points){for(const q of [x[p.i],y[p.j]])if(q)line(q,p,'#007060cc',1.4);x[p.i]=y[p.j]=p}
   for(let p of points)dot(p,3.5,'#057965')
 }
 return c
}
module.exports={raster,canvas,overlay,prepare}
