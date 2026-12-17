module.exports={title:'视频抽帧',intro:'从一段本地视频均匀抽取画面，输出独立帧与时间索引。',label:'MP4、MOV、MKV 或 WebM 视频',kind:'file',usage:'视频路径 [4|8|12]',choices:[['8','8 帧'],['4','4 帧'],['12','12 帧']],sample:'examples/chart.mp4',example:'4 秒动态校准色卡',run({path,file,output,write,ffmpeg,cp,cli},value,opt){
 const src=file(value),n=Number(opt||8)
 if(![4,8,12].includes(n)||!/\.(mp4|mov|mkv|webm|m4v)$/i.test(src))throw Error('请检查视频格式和帧数。')
 const args=['-hide_banner','-nostdin','-protocol_whitelist','file,pipe','-i',src]
 const probe=cp.spawnSync(ffmpeg,args,{windowsHide:true,encoding:'utf8',timeout:15000})
 if(probe.error)throw probe.error
 const match=/Duration:\s*(\d+):(\d+):([\d.]+)/.exec(probe.stderr)
 if(!match)throw Error('无法读出视频时长。')
 const seconds=+match[1]*3600+ +match[2]*60+ +match[3]
 const dir=output('media'),frames=[]
 for(let i=0;i<n;i++){
  const at=seconds*(i+.25)/n,f='frame-'+String(i+1).padStart(2,'0')+'.jpg'
  cli(ffmpeg,['-loglevel','error','-ss',at.toFixed(4),...args,'-map','0:v:0','-frames:v','1','-q:v','2',path.join(dir,f)])
  if(require('node:fs').existsSync(path.join(dir,f)))frames.push({file:f,time:+at.toFixed(4)})
 }
 if(frames.length===0)throw Error('没有读到有效画面。')
 write(path.join(dir,'frames.json'),{seconds,frames})
 return {dir,message:seconds.toFixed(2)+' 秒 · 已提取 '+frames.length+' 张画面和时间索引。'}
}}
