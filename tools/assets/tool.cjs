module.exports={title:'图像与 PSD',intro:'读取画幅、透明边界、图层层级和蒙版，输出可复用清单。',label:'PSD、PNG、JPEG 或 WebP',kind:'file',usage:'图片或 PSD 路径',sample:'examples/layers.psd',example:'含图层组与透明留边的 PSD 校准文件',async run({fs,path,file,output,write},value){
 const src=file(value),ext=path.extname(src).toLowerCase()
 if(!['.psd','.png','.webp','.jpg','.jpeg'].includes(ext))throw Error('不支持这个文件格式。')
 if(fs.statSync(src).size>512*1024*1024)throw Error('当前只支持 512 MB 以内的文件。')
 const raw=fs.readFileSync(src)
 let out={name:path.basename(src),bytes:raw.length},summary
 if(ext==='.psd'){
  const d=require('ag-psd').readPsd(raw,{skipLayerImageData:true,skipCompositeImageData:true,skipThumbnail:true})
  out.width=d.width;out.height=d.height;out.layers=[]
  function walk(tree,names,visible){for(const l of tree.children||[]){
   const p=[...names,l.name||'未命名'],v=visible&&!l.hidden
   out.layers.push({name:p.join('/'),id:l.id,group:!!l.children,x:l.left,y:l.top,width:l.right-l.left,height:l.bottom-l.top,visible:v,localVisibility:!l.hidden,opacity:l.opacity,mask:!!l.mask,clipped:!!l.clipping})
   if(l.children)walk(l,p,v)
  }}
  walk(d,[],true)
  out.comps=d.imageResources?.layerComps?.list?.map(c=>c.name)||[]
  const groups=out.layers.filter(l=>l.group).length
  summary=(out.layers.length-groups)+' 个图层 · '+groups+' 个组 · '+out.comps.length+' 个图层复合'
 }else{
  const {loadImage,createCanvas}=require('@napi-rs/canvas'),im=await loadImage(raw)
  const w=out.width=im.width,h=out.height=im.height
  if(!w||!h||w*h>36000000)throw Error('无法读取或解码后超过 3600 万像素。')
  const g=createCanvas(w,h).getContext('2d');g.drawImage(im,0,0)
  const a=g.getImageData(0,0,w,h).data
  let l=w,r=-1,t=h,b=-1,n=0
  for(let i=3;i<a.length;i+=4){if(a[i]<255)n++;if(a[i]===0)continue;const p=i>>2,x=p%w,y=Math.floor(p/w);l=Math.min(x,l);r=Math.max(x,r);t=Math.min(t,y);b=Math.max(b,y)}
  out.alphaBounds=r<0?null:{x:l,y:t,width:r-l+1,height:b-t+1}
  out.translucentOrClear=n
  summary=n?'含透明或半透明像素 '+n+' 个':'画面完全不透明'
 }
 const dir=output('assets');write(path.join(dir,'metadata.json'),out)
 return {dir,message:out.width+' × '+out.height+' px · '+summary}
}}
