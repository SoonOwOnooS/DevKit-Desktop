'use strict'
const fs=require('node:fs'),path=require('node:path'),cp=require('node:child_process'),crypto=require('node:crypto')
const root=path.resolve(__dirname,'..'),ffmpeg=path.join(root,'runtime','ffmpeg','ffmpeg.exe')
const stamp=()=>new Date().toISOString().replace(/[-:T.Z]/g,'').slice(0,17)+'-'+crypto.randomBytes(2).toString('hex')
const inside=(base,f)=>{const rel=path.relative(base,f);return !rel||(!rel.startsWith('..'+path.sep)&&rel!=='..'&&!path.isAbsolute(rel))}
const file=(name,folder=false)=>{
 const v=String(name||'').trim().replace(/^"|"$/g,'')
 if(!v||!path.isAbsolute(v)||!(/^[a-z]:[\\/]/i.test(v)))throw Error('请选择本机磁盘上的完整路径。')
 const p=fs.realpathSync.native(v)
 if(!/^[a-z]:[\\/]/i.test(p)||!(folder?fs.statSync(p).isDirectory():fs.statSync(p).isFile()))throw Error('文件或文件夹类型不符。')
 return p
}
const output=(key,dir='reports')=>{let d=path.resolve(root,dir,key+'-'+stamp());fs.mkdirSync(d,{recursive:false});return d}
const write=(f,data)=>fs.writeFileSync(f,JSON.stringify(data,null,2)+'\n',{flag:'wx'})
const cli=(exe,args)=>cp.execFileSync(exe,args,{windowsHide:true,timeout:60000,encoding:'utf8',maxBuffer:4*1024*1024})
const env=()=>{let out={Node:process.versions.node};for(const [key,exe,args] of [['Git','git.exe',['--version']],['Python','python.exe',['--version']],['FFmpeg',ffmpeg,['-version']]])try{out[key]=cli(exe,args).split(/\r?\n/)[0].split(' Copyright')[0].trim()}catch{out[key]='未找到'}
for(const name of ['playwright-core','ag-psd','@napi-rs/canvas'])try{out[name]=require('../node_modules/'+name+'/package.json').version}catch{out[name]='未找到'}
return out}
module.exports={fs,path,cp,crypto,root,ffmpeg,inside,file,output,write,cli,env}
