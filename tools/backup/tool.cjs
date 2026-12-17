module.exports={title:'项目快照',intro:'复制项目到独立目录，逐文件核对 SHA-256 并记录跳过项。',label:'待备份的项目文件夹',kind:'folder',usage:'项目目录',sample:'examples/sample',example:'两份文件的微型项目，可验证备份流程',run({fs,path,inside,file,root,destination,output,crypto,write},value){
 const src=file(value,true),base=path.join(root,'backups')
 if(inside(src,base)||inside(base,src)||(destination&&inside(src,destination)))throw Error('请仅选择一个项目，避免把快照目录也备份进去。')
 const list=[],skipped=[]
 let size=0
 function scan(dir){
  for(const item of fs.readdirSync(dir,{withFileTypes:true})){
   const full=path.join(dir,item.name),rel=path.relative(src,full)
   if(item.isSymbolicLink()||!inside(src,fs.realpathSync.native(full))||/^(?:\.git|node_modules|\.venv|__pycache__|\.env(?:\..*)?|\.ssh|\.npmrc|\.DS_Store|.*\.(?:pem|pfx|key))$/i.test(item.name)){skipped.push(rel);continue}
   if(item.isDirectory())scan(full)
   else if(item.isFile()){
    const bytes=fs.statSync(full).size
    size+=bytes
    if(size>4*1024**3||list.length>=25000)throw Error('快照超过 4 GB 或 25000 个文件。请分子目录处理。')
    list.push({rel,bytes})
   }
  }
 }
 scan(src)
 if(!list.length)throw Error('目录中没有可备份的常规文件。')
 const dir=output('snapshot','backups')
 function hash(p){
  const h=crypto.createHash('sha256'),fd=fs.openSync(p,'r'),buf=Buffer.alloc(256*1024)
  try{for(let n;(n=fs.readSync(fd,buf))>0;)h.update(buf.subarray(0,n))}finally{fs.closeSync(fd)}
  return h.digest('hex')
 }
 for(const item of list){
  const current=path.join(src,item.rel),dest=path.join(dir,'files',item.rel)
  fs.mkdirSync(path.dirname(dest),{recursive:true})
  fs.copyFileSync(current,dest,fs.constants.COPYFILE_EXCL);item.sha256=hash(dest)
  if(hash(current)!==item.sha256)throw Error('源文件读取中发生变化，请重新备份。')
 }
 write(path.join(dir,'manifest.json'),{project:path.basename(src),time:new Date(),size,list,skipped})
 return {dir,message:'已核对 '+list.length+' 个文件 · 跳过 '+skipped.length+' 项。文件位于 files 目录。'}
}}
