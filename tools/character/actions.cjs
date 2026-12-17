'use strict'
const {Session}=require('./session.cjs')
const {read,check}=require('./project.cjs')
const {createCanvas}=require('@napi-rs/canvas')
module.exports=function tool(mode,title,intro,sample) {
 const usage='arm-fold|atlas|devkit|工程.json|图片|PSD [0…100|操作.json|sheet'+(mode!=='mesh'?'|inspect|verify':'')+']'
 return {title,intro,sample,kind:'rig',usage,async run({path,file,output,write,fs,destination},value,opt){
  check(value,'请指定本地文件或内置双手交叠案例 arm-fold。')
  const s=await Session.open(value)
  if(mode!=='mesh'&&(opt==='inspect'||opt==='verify')){
    const data=(mode==='bones'?require('../bones/check.cjs'):require('./inspect.cjs')).inspect(s,opt==='verify'),v=data.verification
    const message=data.chains.map(c=>c.name+' · '+c.layers.length+' 层').join(' / ')+
     (v?' · '+v.poses+' 个姿势，'+v.errors.length+' 个问题，'+v.warnings.length+' 条提醒':'')
    const result={data,message}
    if(v&&!v.passed){result.ok=false;result.error=message}
    if(destination){
      result.dir=output(mode)
      write(path.join(result.dir,'rig-report.json'),data)
    }
    return result
  }

  let job={}
  if(opt==='sheet')job.sheet=true
  else if(/^\d+$/.test(opt))job.pose=Number(opt)
  else if(opt)job=read(file(path.resolve(opt)))
  check(job&&typeof job==='object'&&!Array.isArray(job)&&Object.keys(job).every(k=>['pose','layer','operations','sheet','solo','isolate','width','box','idle','motionTime','aim','clip','tapTime'].includes(k)),'操作文件需要 pose、layer、operations 或预览设置。')
  if(job.clip!=null){
    const index=typeof job.clip==='string'?s.doc.clips?.findIndex(c=>c.name===job.clip):job.clip
    s.change({kind:'clipSelect',index})
  }
  if(job.aim!=null)check(Array.isArray(job.aim)&&job.aim.length===2&&job.aim.every(Number.isFinite),'aim 需要两个画布坐标。')
  if(job.operations!=null){
   check(Array.isArray(job.operations),'operations 应为数组。')
   for(const [i,op] of job.operations.entries()){
     try{check(op&&typeof op.kind==='string','请指定 kind。');s.change(op)}
     catch(e){throw Error('operations['+i+'] '+(op?.kind||'')+' · '+e.message)}
   }
  }
  s.edit({kind:'select',pose:job.pose,layer:job.layer})
  const dir=output(mode),dest=f=>path.join(dir,f)
  const {width,box,solo,idle,isolate}=job
  if(isolate!=null)check(Number.isInteger(isolate)&&isolate>=0&&isolate<s.doc.chains.length,'isolate 需要有效的骨链编号。')
  if(idle!=null)check(Number.isFinite(idle)&&s.doc.bloom,'待机时间仅用于原角色，单位为秒。')
  const opts={width,box,solo,idle,isolate}
  if(job.tapTime!=null)check(!s.doc.bloom&&Number.isFinite(job.tapTime)&&job.tapTime>=0&&job.tapTime<=30,'tapTime 适用于图层动效，范围为 0 至 30 秒。')
  if((job.aim!=null||job.tapTime!=null)&&job.motionTime==null)job.motionTime=0
  if(job.motionTime!=null){
    check(Number.isFinite(job.motionTime)&&job.motionTime>=0&&job.motionTime<=30,'motionTime 范围为 0 至 30 秒。')
    if(s.doc.bloom)opts.details=await require('../../app/desktop/studio-face.cjs')(s)
    // Integrate the same spring solver used by F5, including the blink clock.
    for(let i=0;opts.details&&i/20<job.motionTime;i++)opts.details.update({instance:1,time:i/20},null,s.doc.pose)
    opts.runtime={instance:1,time:job.motionTime,aim:job.aim,tapTime:job.tapTime}
  }
  if(!width&&!box&&Math.max(s.width,s.height)>4096)opts.width=Math.max(1,Math.round(s.width*4096/Math.max(s.width,s.height)))
  s.save(dest('pose.png'),'png',false,opts)
  if(mode!=='character')s.save(dest(mode+'.png'),'png',false,{...opts,mode})
  if(job.sheet){
    const rect=box??s.home,w=380,h=Math.min(1300,Math.max(1,Math.round(w*rect[3]/rect[2])))
    const c=createCanvas(w*5,h),g=c.getContext('2d')
    g.fillStyle='#fbf8f4';g.fillRect(0,0,w*5,h)
    for(let i=0;i<5;i++){
      const runtime=s.doc.bloom?opts.runtime:{time:(job.motionTime||0)+s.doc.seconds*i/4,aim:job.aim,tapTime:job.tapTime==null?null:job.tapTime+s.doc.seconds*i/4}
      g.drawImage(s.picture({...opts,box:rect,width:w,height:h,pose:i*25,mode,solo,isolate,runtime}),w*i,0)
    }
    fs.writeFileSync(dest('sheet.png'),c.toBuffer('image/png'),{flag:'wx'})
  }
  const report=s.report()
  s.save(dest('project.rig.json'),'project')
  if(s.doc.bloom)s.save(dest('mesh.devkit.json'),'preset')
  if(mode==='mesh'&&opts.runtime&&!s.doc.bloom)require('./motion.cjs').apply(s,opts.runtime)
  if(mode==='mesh')write(dest('vertices.json'),s.parts.filter(m=>m.dynamic||!s.doc.bloom).map(m=>({id:m.id,group:m.group,side:m.s,face:m.face,n:m.n,k:m.k,xyuv:[...m.pos]})))
  if(mode==='bones')write(dest('skeleton.json'),{chains:s.doc.chains,bindings:s.doc.bindings,posed:s.chains})
  write(dest('rig-report.json'),report)
  return {dir,message:title+' · '+s.parts.length+' 层 · '+s.chains.length+' 条骨链 · '+s.doc.pose+'%'}
 }}
}
