'use strict'
const {fs,path}=require('../../app/core.cjs')
const {load,check,validate,read}=require('./project.cjs')
const {meshEdits,pull,handles,quality}=require('../mesh/grid.cjs')
const {progress,sweep}=require('../bones/gesture.cjs')
const {skeleton,joint,skin,createChain,anchor,offset}=require('../bones/chain.cjs')
const {Dynamics,stepSize}=require('../bones/fold.cjs')
const {raster,canvas,overlay}=require('./paint.cjs')
function number(n,min,max){check(Number.isFinite(n)&&n>=min&&n<=max,'数值超出范围 '+min+' ~ '+max);return n}
function int(n,min,max){check(Number.isInteger(n),'需要整数。');return number(n,min,max)}
class Session{
 static async open(src){const s=new Session();Object.assign(s,await load(src));s.init();return s}
 init(){
  this.sim=this.doc.bloom?new Dynamics():null
  this.idle=require('./idle.cjs')()
  this.history=[];this.future=[]
  this.extent=Math.max(this.width,this.height)
  this.home=this.doc.bloom?[403,0,1260,1830]:[0,0,this.width,this.height]
 }
 get selected(){return this.parts[this.doc.layer]}
 get minR(){return this.doc.bloom?16:1}
 get maxR(){return this.doc.bloom?260:Math.max(20,this.extent)}
 get defaultR(){return this.doc.bloom?92:Math.max(2,Math.round(this.extent*.15))}
 info(){
  const d=this.doc
  return {sweep:d.bloom&&d.chains.slice(0,2).every(c=>c.fold)?sweep:null,name:d.name,profile:d.profile,origin:this.origin,width:this.width,height:this.height,home:this.home,notice:this.notice,
   layers:this.parts.map(m=>({id:m.id,name:m.title,group:m.group,side:m.s,face:m.face,columns:m.n,rows:m.k})),
   minR:this.minR,maxR:this.maxR,radius:this.defaultR}
 }
 // Used only to explain the chain's support regions in the editor. It does
 // not add hard per-joint bindings or change the existing two-bone solver.
 jointMasks(){
   const d=this.doc
   if(this.regions?.doc===d)return this.regions.list
   const list=this.parts.map(m=>{
     const id=d.bindings[m.id],mount=d.mounts?.[m.id]
     if(d.bloom&&!mount){
       if(m.group==='cape')return 1
       if(id===0||id===1)return ({arm:3,upper:3,fore:6,frill:6,cuff:4,hand:4})[m.group]||0
     }
     if(id<0)return 0
     const joints=mount?.arm||d.chains[id].rest
     if(!joints)return 7
     const influence=[0,0,0]
     for(let i=0;i<m.cover.length;i++){
       if(!m.cover[i])continue
       const x=mount?mount.xy[2*i]:m.src[4*i],y=mount?mount.xy[2*i+1]:m.src[4*i+1]
       let best=Infinity,segment=0,travel=0
       for(let j=0;j<2;j++){
         const [ax,ay]=joints[j],ux=joints[j+1][0]-ax,uy=joints[j+1][1]-ay
         const ratio=Math.min(1,Math.max(0,((x-ax)*ux+(y-ay)*uy)/(ux*ux+uy*uy||1)))
         const distance=(x-ax-ratio*ux)**2+(y-ay-ratio*uy)**2
         if(distance<best){best=distance;segment=j;travel=ratio}
       }
       influence[segment]+=1-travel;influence[segment+1]+=travel
     }
     const total=influence[0]+influence[1]+influence[2]
     return total?influence.reduce((bits,w,i)=>w/total>=.14?bits|(1<<i):bits,0):7
   })
   for(let i=0;i<list.length;i++)for(const layer of this.linked(this.parts[i]))list[i]=list[layer.id]=list[i]|list[layer.id]
   this.regions={doc:d,list}
   return list
 }

 state(){
   const d=this.doc
   const keys=new Set(Object.keys(d.mesh.frames).filter(k=>d.mesh.frames[k][this.selected.group]).map(Number))
   for(const c of d.chains)for(const track of [...c.keys,c.fold||{}])for(const k of Object.keys(track))keys.add(+k)
   const meshKeys=Object.keys(d.mesh.frames).filter(k=>d.mesh.frames[k][this.selected.group]).map(Number)
   const boneKeys=d.chains.map(c=>[...new Set(c.keys.flatMap(track=>Object.keys(track).map(Number)))].sort((a,b)=>a-b))
   return {clips:d.clips?.map(c=>c.name),clipIndex:d.clipIndex,seconds:d.seconds,effects:d.effects,meshKeys,boneKeys,jointMasks:this.jointMasks(),parents:d.chains.map(c=>c.parent?.chain??-1),joints:d.chains.map(c=>c.parent?.joint??-1),sharedCape:!!d.bloom&&!this.parts.some(m=>m.group==='cape'&&d.mounts?.[m.id]),pose:d.pose,layer:d.layer,hidden:d.hidden,bindings:d.bindings,ranges:d.chains.map(c=>c.limits||null),pairs:d.pairs,chains:d.chains.map(c=>c.name),undo:!!this.history.length,redo:!!this.future.length,keys:[...keys].sort((a,b)=>a-b)}
 }
 linked(m){
   const d=this.doc
   if(d.bloom)return this.parts.filter(a=>a.s===m.s&&a.group===m.group)
   return [m,this.parts[d.pairs[m.id]]].filter(Boolean)
 }
 owners(m){
   const d=this.doc,i=d.bindings[m.id]
   if(d.bloom&&m.group==='cape'&&!d.mounts?.[m.id])return [0,1]
   return i<0?[]:[i]
 }
 bindingMap(){
   const d=this.doc
   const parts=this.parts.map(m=>({id:m.id,name:m.title,linked:this.linked(m).map(a=>a.id),
     joints:[0,1,2].filter(j=>this.jointMasks()[m.id]&(1<<j)),chains:this.owners(m),hidden:d.hidden.includes(m.id)}))
   const chains=d.chains.map((c,id)=>({id,name:c.name,protected:!!d.bloom&&id<2,
     layers:parts.filter(m=>m.chains.includes(id)).map(m=>m.id),limits:c.limits||null}))
   for(const c of chains){
     c.parent=d.chains[c.id].parent||null
     c.children=chains.filter(child=>d.chains[child.id].parent?.chain===c.id).map(child=>child.id)
     c.branchLayers=c.layers.slice()
   }
   for(const c of chains.slice().reverse())if(c.parent)chains[c.parent.chain].branchLayers.push(...c.branchLayers)

   return {parts,chains,unbound:parts.filter(m=>!m.chains.length).map(m=>m.id)}
 }
 attach(layers,target){
   const d=this.doc
   const changed=layers.filter(a=>{
     const current=this.owners(a)
     return (current.length===2?-2:current[0]??-1)!==target
   })
   if(!changed.length)return
   // Freeze only the base surface. Mesh brush keys continue to interpolate once.
   const bones=this.calculate(d.pose,0,null,-1,true)
   for(const a of changed){
     const native=a.s===1?0:a.s===-1?1:a.group==='cape'?-2:-1
     if(d.bloom&&target===native){
       if(d.mounts)delete d.mounts[a.id]
     }else if(d.bloom||d.mounts?.[a.id]||bones[target]?.changed||bones[d.bindings[a.id]]?.changed){
       d.mounts??={}
       const mount=d.mounts[a.id]={xy:Array.from(a.pos).filter((_,i)=>i%4<2)}
       if(target>=0&&(d.bloom&&target<2||bones[target].changed))mount.arm=structuredClone(bones[target].to)
     }
     d.bindings[a.id]=Math.max(-1,target)
   }
 }

 edit(op){
   const d=this.doc
   if(op.pose!=null)d.pose=int(op.pose,0,100)
   if(op.layer!=null)d.layer=int(op.layer,0,this.parts.length-1)
   const m=this.selected,p=d.pose,peer=this.parts[d.pairs[m.id]]
   if(!op.kind||op.kind==='select')return
   if(op.kind.startsWith('clip'))return require('./clips.cjs').edit(d,op,this.assets?.images)
   if(op.kind==='effect')return d.bloom&&!op.track?.startsWith('layer')?require('./effects.cjs').edit(d,op):require('./motion.cjs').edit(this,op)
   if(op.kind==='keyBones'){
     const c=d.chains[int(op.chain,0,d.chains.length-1)]
     for(const track of c.keys)track[p]=offset(track,p)
     return
   }
   if(op.kind==='keyMesh'){
     for(const a of this.linked(m))pull(a,d.mesh.frames,p,a.x,a.y,1,0,0)
     return
   }
   if(op.kind==='pull'){
     const x=number(op.x,m.x-.002,m.x+m.w+.002),y=number(op.y,m.y-.002,m.y+m.h+.002)
     const r=number(op.radius??this.defaultR,this.minR,this.maxR)
     pull(m,d.mesh.frames,p,x,y,r,number(op.dx,-4000,4000),number(op.dy,-4000,4000))
     if(peer){
       // Keep a common canvas seam where the layers overlap. For separate
       // artwork, map the stroke into the peer's own rectangle.
       const aligned=x>=peer.x&&x<=peer.x+peer.w&&y>=peer.y&&y<=peer.y+peer.h
       const sx=peer.w/m.w,sy=peer.h/m.h
       const px=aligned?x:peer.x+(x-m.x)*sx,py=aligned?y:peer.y+(y-m.y)*sy
       const radius=aligned?r:Math.min(this.maxR,r*Math.sqrt(sx*sy))
       pull(peer,d.mesh.frames,p,px,py,Math.max(radius,Math.hypot(peer.w/peer.n,peer.h/peer.k)),op.dx,op.dy)
     }
   }else if(op.kind==='pair'){
     check(!d.bloom,'此案例已按原服装结构配对。')
     const target=int(op.other,-1,this.parts.length-1)
     check(target!==m.id,'请选择另一个图层。')
     if(peer)d.pairs[peer.id]=-1
     if(target>=0){
       check(d.pairs[target]===-1,'目标图层已配对，请先解除原配对。')
       this.attach([this.parts[target]],d.bindings[m.id]);d.pairs[target]=m.id
     }
     d.pairs[m.id]=target
   }else if(op.kind==='limits'){
     const chain=d.chains[int(op.chain,0,d.chains.length-1)]
     const {enabled,radius,min1,max1,min2,max2}=op
     const softness=op.softness??chain.limits?.softness
     const pinChildTips=op.pinChildTips??chain.limits?.pinChildTips
     check(pinChildTips==null||typeof pinChildTips==='boolean','子链末端选项应为开关。')
     const ribbon=op.ribbon??chain.limits?.ribbon
     check(ribbon==null||typeof ribbon==='boolean'&&(!ribbon||!d.bloom||op.chain>=2),'请在自建骨链上设置长带。')
     chain.limits={enabled,radius,min1,max1,min2,max2}
     if(ribbon&&!enabled)chain.limits.ribbon=true
     if(pinChildTips)chain.limits.pinChildTips=true
     if(softness!=null)chain.limits.softness=softness
     check(require('../bones/limits.cjs').valid(chain.limits),'请检查活动半径和两个关节的角度。')
   }else if(op.kind==='joint'||op.kind==='rest'){
     if(this.sim&&d.chains[op.chain]?.limits?.enabled)this.sim.update(progress(d.chains[0],p,0),true,progress(d.chains[1],p,1))
     let dx=number(op.dx,-this.extent,this.extent),dy=number(op.dy,-this.extent,this.extent)
     const i=int(op.chain,0,d.chains.length-1)
     if(d.chains[i].parent){
       this.calculate(p)
       const t=this.chains[i].rotation
       ;[dx,dy]=[dx*Math.cos(t)+dy*Math.sin(t),dy*Math.cos(t)-dx*Math.sin(t)]
     }
     if(op.kind==='rest'&&(!d.bloom||i>=2)){
       // A rebind at a posed frame stores a private reference skeleton.
       // Bake its neutral vertices once before changing that skeleton.
       const mounted=this.parts.filter(a=>d.bindings[a.id]===i&&d.mounts?.[a.id]?.arm)
       if(mounted.length){
         const rest=d.chains[i].rest
         for(const a of mounted){
           const {xy}=d.mounts[a.id]
           for(let j=0;j<a.pos.length;j+=4){a.pos[j]=xy[j/2];a.pos[j+1]=xy[j/2+1]}
         }
         skin(mounted,[{index:0,from:rest,to:rest.map(v=>v.slice()),changed:false}],
           {chains:[{}],bindings:this.parts.map(()=>0),mounts:d.mounts})
         for(const a of mounted)d.mounts[a.id]={xy:Array.from(a.pos).filter((_,j)=>j%4<2)}
       }
     }
     const pin=op.kind==='joint'&&op.joint===0&&d.chains[i].limits?.pinChildTips
     if(pin)this.calculate(p)
     const before=pin&&this.chains[i].to[0]
     joint(d,p,i,int(op.joint,0,2),dx,dy,op.kind==='rest',this.sim)
     if(pin){
       // A translated prop moves both wrists. Write ordinary local keys on
       // free child chains so the opposite ends stay in their sleeves.
       // Use the actual travel after radius clamping, not the pointer delta.
       this.calculate(p)
       const [x,y]=this.chains[i].to[0],u=before[0]-x,v=before[1]-y
       for(const [k,c] of d.chains.entries()){
         if(c.parent?.chain!==i||c.limits?.enabled||Math.hypot(u,v)<1e-7)continue
         const t=this.chains[k].rotation,cs=Math.cos(t),sn=Math.sin(t)
         const a=(u*cs+v*sn)/2,b=(v*cs-u*sn)/2
         for(const j of [1,2])joint(d,p,k,j,a,b,false,this.sim)
       }
     }

   }else if(op.kind==='hide'){
     check(op.hidden===undefined||typeof op.hidden==='boolean','图层可见性请使用 hidden: true 或 false。')
     d.hidden=d.hidden.filter(i=>i!==m.id);if(op.hidden!==false)d.hidden.push(m.id)
   }else if(op.kind==='clearMesh'){
     const f=d.mesh.frames[p];if(f){delete f[m.group];if(peer)delete f[peer.group];if(!Object.keys(f).length)delete d.mesh.frames[p]}
   }else if(op.kind==='clearBones'){
     const c=d.chains[int(op.chain,0,d.chains.length-1)];for(const track of c.keys)delete track[p]
   }else if(op.kind==='bindMany'){
     check(Array.isArray(op.layers)&&op.layers.length>0,'请指定要绑定的部件编号。')
     const chosen=[...new Set(op.layers.flatMap(id=>this.linked(this.parts[int(id,0,this.parts.length-1)])))]
     this.attach(chosen,int(op.chain,-1,d.chains.length-1))

   }else if(op.kind==='bind'||op.kind==='addChain'){
     let target
     if(op.kind==='addChain'){
       check(d.chains.length<100,'骨链已达上限。')
       let n=d.chains.length+1
       while(d.chains.some(c=>c.name==='骨链 '+n))n++
       const chain=createChain('骨链 '+n,m.x,m.y,m.w,m.h)
       if(op.rest!=null)chain.rest=structuredClone(op.rest)
       else if(!op.unbound){
         this.calculate(p)
         let l=Infinity,r=-Infinity,t=Infinity,b=-Infinity
         for(let j=0;j<m.pos.length;j+=4){
           l=Math.min(l,m.pos[j]);r=Math.max(r,m.pos[j]);t=Math.min(t,m.pos[j+1]);b=Math.max(b,m.pos[j+1])
         }
         chain.rest=createChain(chain.name,l,t,r-l,b-t).rest
       }
       if(op.parent!=null){
         const parent=int(op.parent,0,d.chains.length-1),at=int(op.anchor,0,2)
         check(op.rest!=null,'请提供子骨链的三个坐标。')
         this.calculate(p)
         chain.parent={chain:parent,joint:at,origin:anchor(this.chains[parent],at)}
       }

       target=d.chains.push(chain)-1;require('./clips.cjs').resize(d)
       if(op.unbound)return
     }else target=int(op.chain,d.bloom&&m.group==='cape'?-2:-1,d.chains.length-1)
     this.attach(this.linked(m),target)
   }else if(op.kind==='removeChain'){
     const i=int(op.chain,0,d.chains.length-1)
     check(d.chains.length>1&&(!d.bloom||i>=2),'请保留基础骨架。')
     check(!d.chains.some(c=>c.parent?.chain===i),'这条骨链有子骨链，请先处理子骨链。')
     this.attach(this.parts.filter(a=>d.bindings[a.id]===i),-1)
     for(const c of d.chains)if(c.parent?.chain>i)c.parent.chain--
     d.chains.splice(i,1);require('./clips.cjs').resize(d,i)
     d.bindings=d.bindings.map(v=>v===i?-1:v>i?v-1:v)
   }else if(op.kind==='renameChain'){
     const c=d.chains[int(op.chain,0,d.chains.length-1)]
     check(typeof op.name==='string'&&op.name.trim()&&op.name.length<=32&&!/[\r\n]/.test(op.name),'请输入 1 到 32 字的名称。')
     check(!d.chains.some(a=>a!==c&&a.name===op.name.trim()),'这个名称已使用。')
     c.name=op.name.trim()

   }else throw Error('未知编辑类型 '+op.kind)
 }
 change(op,preview=false,deferDraw=false){
   if(!op||op.kind==='select'){if(op)this.edit(op);return}
   if(op.kind==='undo'||op.kind==='redo'){
     const back=op.kind==='undo',a=back?this.history:this.future,b=back?this.future:this.history
     if(a.length){b.push(this.doc);this.doc=a.pop()}
     return
   }
   const before=this.doc
   if(preview&&deferDraw&&op.kind==='pull'){
     // A brush only replaces stamp lists at one time. Copy that frame and
     // its containers, never the PNG assets, mounts or unrelated animations.
     const p=op.pose??before.pose
     const frames={...before.mesh.frames,[p]:{...before.mesh.frames[p]}}
     this.doc={...before,mesh:{...before.mesh,frames}}
   }else this.doc=structuredClone(before)
   // A temporary preview is followed immediately by draw(), which solves
   // the same pose. Persistent edits still solve before entering history.
   try{this.edit(op);validate(this.doc,this.parts);if(!preview||!deferDraw)this.calculate(this.doc.pose)}
   catch(e){this.doc=before;throw e}
   if(!preview){this.history.push(before);if(this.history.length>60)this.history.shift();this.future=[]}
 }
 calculate(p,dt=0,idle=null,restChain=-1,baseOnly=false){
   const doc=this.doc,sim=this.sim,arms=p/100
   let phases,resting
   if(sim){
     const left=progress(doc.chains[0],p,0),right=progress(doc.chains[1],p,1)
     if(doc.chains.some(c=>c.fold))phases=[left*100,right*100]
     if(!dt){
       sim.update(left,true,right)
       // At rest the sleeve mapping depends solely on the two arm
       // progresses. Reuse it before skinning and mesh edits; moving
       // cloth still integrates and samples every frame.
       if(!sim.response){
         if(this.resting?.left!==left||this.resting?.right!==right)this.resting={left,right,vertices:[]}
         resting=this.resting.vertices
       }
     }
     else for(let i=0;i<Math.max(1,Math.min(24,Math.round(dt/stepSize)));i++)sim.update(left,false,right)
   }
   for(const m of this.parts){
    const {pos,src}=m
    const mount=doc.mounts?.[m.id]
    if(mount){
      for(let j=0;j<src.length;j+=4){pos[j]=mount.xy[j/2];pos[j+1]=mount.xy[j/2+1]}
      continue
    }
    if(!m.dynamic){pos.set(src);continue}
    if(resting?.[m.id]){pos.set(resting[m.id]);continue}

    for(let j=0;j<src.length;j+=4){
     const a=sim.map(m.type,m.s,src[j],src[j+1]);pos[j]=a[0];pos[j+1]=a[1]
    }
    if(resting)resting[m.id]=pos.slice()
   }
   const chains=skeleton(doc,sim,p)
   if(restChain>=0&&chains[restChain]&&(!doc.bloom||restChain>=2)){
     const c=chains[restChain];c.to=c.from;c.changed=false
   }
   if(baseOnly){skin(this.parts,chains,doc);return chains}
   const limits={...skin(this.parts,chains,doc),...meshEdits(this.parts,doc.mesh.frames,p,doc.pairs,phases)}
   if(idle!=null&&sim)this.idle(idle,arms,this.parts,doc.effects.idle)
   this.chains=chains;this.limits=limits
   return Math.min(1,...Object.values(limits))
 }
 draw(options={},details=null,runtime=null){
   const {box=[0,0,this.width,this.height],solo=false,mode='character',rest=false}=options
   check(Array.isArray(box)&&box.length===4&&box.every(Number.isFinite)&&box[2]>0&&box[3]>0)
   const W=int(options.width??Math.min(2048,this.width),1,8192),H=int(options.height??Math.max(1,Math.round(W*box[3]/box[2])),1,8192)
   check(W*H<=36000000,'预览尺寸太大。')
   const p=number(options.pose??this.doc.pose,0,100),m=this.selected
   const animated=!!(details&&runtime)
   let limit=this.calculate(p,options.dt,animated?null:options.idle,rest?options.restChain:-1),guide=null
   if(runtime){
     const fx=require('./motion.cjs').apply(this,runtime)
     limit=Math.min(limit,fx.limit);guide=fx.guide
   }
   if(animated)details.update(runtime,options.idle,p)
   if(rest&&options.restChain==null&&!this.doc.bloom){
    for(const item of this.parts)item.pos.set(item.src)
    for(const chain of this.chains)chain.to=chain.from
   }
   const isolate=Number.isInteger(options.isolate)&&options.isolate<this.doc.chains.length?options.isolate:-1
   const branch=new Set([isolate])
   if(isolate>=0)this.doc.chains.forEach((c,i)=>{if(c.parent&&branch.has(c.parent.chain))branch.add(i)})
   const single=runtime?.single&&runtime.track?.startsWith('layer')?Number(runtime.track.split('.')[0].slice(5)):null
   const show=a=>single!==null?a.id===single:isolate>=0?this.owners(a).some(i=>branch.has(i)):solo?a.id===m.id:!this.doc.hidden.includes(a.id)
   if(guide&&single===null&&this.doc.hidden.includes(Number(runtime.track.split('.')[0].slice(5))))guide=null
   const layers=details?details.layers:this.parts
   const visible=details?a=>details.visible(a,animated,show):show
   let pixels
   if(options.geometry){
     const bytes=layers.reduce((n,a)=>n+a.pos.byteLength,0)
     pixels=Buffer.allocUnsafe(bytes+layers.length)
     let offset=0,index=0
     for(const a of layers){
       pixels.set(new Uint8Array(a.pos.buffer,a.pos.byteOffset,a.pos.byteLength),offset)
       offset+=a.pos.byteLength
       pixels[bytes+index++]=visible(a)?1:0
     }
   }else pixels=raster(layers,box,W,H,visible)
   const points=mode==='mesh'&&show(m)?handles(m,!this.doc.bloom):[]
   const bones=mode==='bones'?(isolate>=0?this.chains.filter(c=>branch.has(c.index)):this.chains):[]
   return {pixels,box,W,H,points,bones,limit,guide,pose:p}
 }
 picture(options={}){
   // The worker freezes drawing while the file picker is open. Rasterize the
   // same deformed vertices at artwork resolution without the solo filter.
   if(options.frame){
     const {frame}=options,W=this.width,H=this.height
     const show=p=>!this.doc.hidden.includes(p.id)
     if(!this.doc.bloom)return canvas(raster(this.parts,[0,0,W,H],W,H,show),W,H)
     return canvas(raster(frame.layers,[0,0,W,H],W,H,p=>frame.visible(p,true,show,true)),W,H)
   }
   const r=this.draw(options,options.details,options.runtime)
   const img=canvas(r.pixels,r.W,r.H)
   return overlay(img,r.box,r.points,r.bones)
 }
 project(){
   const {bloom,...doc}=this.doc
   return bloom?{...doc,mesh:{...this.bloomPreset(),frames:doc.mesh.frames}}:{...doc,assets:this.assets}
 }
 bloomPreset(){
   check(this.doc.bloom)
   const {format,id,frames,active}=this.doc.mesh
   const clothing=Object.fromEntries(Object.entries(frames).map(([k,frame])=>[k,Object.fromEntries(
     Object.entries(frame).filter(([name])=>!['head','base','torso'].includes(name)))]).filter(([,v])=>Object.keys(v).length))
   return {format,id,pose:this.doc.pose,active:this.selected.dynamic?this.selected.group:active,frames:clothing}
 }
 save(filename,kind,replace=false,options={}){
   const data=kind==='png'?this.picture(options).toBuffer('image/png'):JSON.stringify(kind==='preset'?this.bloomPreset():this.project())
   if(!replace)return fs.writeFileSync(filename,data,{flag:'wx'})
   const tmp=filename+'.'+require('node:crypto').randomUUID()+'.tmp'
   fs.writeFileSync(tmp,data,{flag:'wx'});fs.renameSync(tmp,filename)
 }
 report(){
   this.calculate(this.doc.pose)
   return {...this.info(),...this.state(),bones:this.chains,limits:this.limits,bindingMap:this.bindingMap(),
    surfaces:this.parts.map(m=>({id:m.id,...quality(m)})),controls:handles(this.selected)}
 }
}
module.exports={Session}
