'use strict'
const {generate}=require('./tool.cjs')
const controller=new AbortController()
let started=false
const emit=data=>process.stdout.write(JSON.stringify(data)+'\n')
const io=require('node:readline').createInterface({input:process.stdin,crlfDelay:Infinity})
io.on('line',async line=>{
 let job=false
 try{
  const msg=JSON.parse(line.replace(/^\uFEFF/,''))
  if(msg.cancel){controller.abort();return}
  if(started)return
  started=true;job=true
  const result=await generate(msg.text,msg.mode,{signal:controller.signal,text:partial=>emit({partial})})
  emit(result)
 }catch(e){emit({error:e.message})}
 finally{if(job||!started){io.close();process.stdin.destroy()}}
})
io.on('close',()=>controller.abort())
