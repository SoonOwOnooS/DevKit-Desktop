'use strict'
const {interval,field,safeAdd,rear}=require('./weights.cjs')
const {groups}=require('./schema.cjs')
const {sm}=require('../bones/fold.cjs')
const labels={cape:'披肩',upper:'上袖',frill:'中层荷叶边',cuff:'下层袖口',arm:'上臂',fore:'前臂',hand:'手掌',head:'头部',torso:'躯干',base:'底层'}
function surface(layer,image,bloom,index){
 const {width:w,height:h,pixels}=image
 const {x=0,y=0,type='image',s=0}=layer
 const pair=Object.keys(groups).find(k=>groups[k].includes(type))
 const group=bloom?pair||type:'layer'+index
 const face=bloom&&rear(type)?2:1
 const dynamic=bloom&&!!pair
 const title=bloom?(s>0?'左 · ':s<0?'右 · ':'')+labels[group]+(face===2?' / 背':''):layer.name
 const unit=dynamic?13:Math.max(4,Math.max(w,h)/(bloom?32:36))
 const n=Math.max(2,Math.ceil(w/unit)),total=Math.max(2,Math.ceil(h/unit))
 const first=bloom&&group==='cuff'?5:0,last=bloom&&group==='frill'?(s===1?21:20):total
 const k=last-first,src=new Float32Array((n+1)*(k+1)*4),cover=[]
 for(let j=0;j<=k;j++)for(let i=0;i<=n;i++){
   const l=4*(j*(n+1)+i),u=i/n,v=(first+j)/total
   src[l]=x+u*w;src[l+1]=y+v*h;src[l+2]=u;src[l+3]=v
   let covered=false
   const X=Math.round(u*w),Y=Math.round(v*h)
   const gap=Math.min(6,Math.max(1,Math.round(unit/3)))
   for(let r=-gap;r<=gap&&!covered;r+=gap)for(let q=-gap;q<=gap;q+=gap){
    if(X+q>=0&&X+q<w&&Y+r>=0&&Y+r<h&&pixels[4*((Y+r)*w+X+q)+3]>40){covered=true;break}
   }
   cover.push(covered)
 }
 // A narrow transparent strand can fall entirely between sample points.
 // Retain the enclosing cell for each occupied area on imported bitmaps.
 if(!bloom){
   for(let py=0;py<h;py++)for(let px=0;px<w;px++){
     if(pixels[(py*w+px)*4+3]<4)continue
     const col=Math.floor(px*n/w),cell=Math.floor(py*k/h)*(n+1)+col
     cover[cell]=cover[cell+1]=cover[cell+n+1]=cover[cell+n+2]=true
     px=Math.ceil((col+1)*w/n)-1
   }
 }
 return {id:index,group,face,n,k,type,title,s,src,cover,pos:src.slice(),x,y:y+h*first/total,w,h:h*k/total,image,dynamic,
   key:type==='head'?'face':type==='base'?'legs':type==='torso'?'skirt':type,opacity:layer.opacity??1}
}
function meshEdits(list,frames,p,pairs,phases){
 const patches=new Map()
 for(const m of list){
   const [a,b,t]=interval(phases&&m.s?phases[m.s===1?0:1]:p,m.group,frames),left=field(a,m),right=field(b,m)
   if(!left&&!right)continue
   const d=new Float32Array(m.pos.length/2)
   for(let j=0;j<d.length;j++)d[j]=(left?left[j]*(1-t):0)+(right?right[j]*t:0)
   const g=pairs[m.id]>=0?'pair'+Math.min(pairs[m.id],m.id):m.group
   if(!patches.has(g))patches.set(g,[])
   patches.get(g).push([m,d])
 }
 const limits={}
 for(const [name,group] of patches)limits[name]=safeAdd(group)
 return limits
}
function pull(m,frames,p,x,y,r,dx,dy){
 const g=m.group,[a,b,t]=interval(p,g,frames)
 const rows=[]
 for(const [list,w] of [[a,1-t],[b,t]])if(list&&w>0)for(const row of list){
   const copy=row.slice();copy[5]*=w;copy[6]*=w;rows.push(copy)
 }
 rows.push([g,m.s,x,y,r,dx,dy,0])
 // Merging identical stamps keeps repeated drags and interpolated keys compact.
 const table=new Map()
 for(const item of rows){
   const key=[...item.slice(0,5),item[7]].join(',')
   if(!table.has(key))table.set(key,item)
   else {const v=table.get(key);v[5]+=item[5];v[6]+=item[6]}
 }
 ;(frames[p]??={})[g]=[...table.values()].filter(v=>Math.hypot(v[5],v[6])>1e-6)
}
function handles(m,dense=false){
 const out=[],skip=dense?1:Math.max(1,Math.round(Math.max(m.n,m.k)/12))
 for(let j=0;j<=m.k;j++)for(let i=0;i<=m.n;i++){
   const l=j*(m.n+1)+i
   if(!m.cover[l]||(i%skip&&i!==m.n)||(j%skip&&j!==m.k))continue
   out.push({id:l,x:m.pos[4*l],y:m.pos[4*l+1],sx:m.src[4*l],sy:m.src[4*l+1],i,j})
 }
 if(!out.length&&!dense)return handles(m,true)
 return out
}
function quality(m){
 let min=Infinity,flipped=0
 for(let j=1;j<=m.k;j++)for(let i=1;i<=m.n;i++){
   const c=4*(j*(m.n+1)+i),a=c-4*(m.n+2),b=a+4,e=c-4,p=m.pos
   const x=p[c]-p[a],y=p[c+1]-p[a+1]
   const val=Math.min((p[b]-p[a])*y-(p[b+1]-p[a+1])*x,x*(p[e+1]-p[a+1])-y*(p[e]-p[a]))
   if(val<=0)flipped++
   min=Math.min(min,val)
 }
 return {minAreaRatio:+(min*m.n*m.k/(m.w*m.h)).toFixed(4),flippedCells:flipped}
}
module.exports={surface,meshEdits,pull,handles,quality}
