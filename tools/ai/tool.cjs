'use strict'
const fs=require('node:fs'),path=require('node:path'),os=require('node:os')
const {spawn}=require('node:child_process')
const {file,root}=require('../../app/core.cjs')
const runtime=path.join(root,'runtime','llama')
const exe=path.join(runtime,'llama-completion.exe')
const model=path.join(root,'runtime','models','Qwen3-1.7B-Q8_0.gguf')
const tasks={
 ask:'直接完成用户的文本任务，跟随用户要求的语言和格式。信息不足时说明缺什么。',
 summary:'用中文简洁总结所给文本，保留关键数字、结论、待确认事项。没有的信息不要猜测。',
 review:'作为代码评审员，检查输入中的代码。用中文指出具体问题、触发条件、修复建议。找不到明确问题就说明，不要猜测。',
 logs:'分析给出的日志。引用出错信息，用中文区分已证实的故障、可能原因和可执行的下一步检查。',
 todo:'提取可执行的待办清单。仅列出文本中出现的事项、负责人和时间，缺失字段省略。用中文输出。',
 translate:'翻译用户文本。以中文为主的输入翻译成英文，其他语言翻译成简体中文。保留代码、标识符和格式，只输出译文。'
}
function getText(input){
 let v=input
 if(input==='-')v=fs.readFileSync(0,'utf8')
 else if(input.startsWith('@')){
  const f=file(path.resolve(input.slice(1)))
  if(fs.statSync(f).size>128*1024)throw Error('请选择较短的 UTF-8 文本文件。')
  v=fs.readFileSync(f,'utf8')
 }
 return v
}
function generate(input,mode='ask',hooks={}){
 if(!Object.hasOwn(tasks,mode))throw Error('任务类型支持 '+Object.keys(tasks).join(' / '))
 const text=input.trim().replace(/<\|(?:im_start|im_end|endoftext)\|>/g,' ')
 if(!text||text.includes('\0'))throw Error('请输入文本或提供 UTF-8 文本文件。')
 if(text.length>12000)throw Error('文本超过 12000 字符，请分段处理。')
 const selected=hooks.model||model
 if(!/^[a-z]:[\\/]/i.test(selected)||!selected.toLowerCase().endsWith('.gguf')||!fs.existsSync(selected)||!fs.existsSync(exe))throw Error('请配置 runtime/llama/llama-completion.exe 并选择本机 GGUF 模型。')
 const instruction=hooks.target&&mode==='translate'?'翻译为 '+hooks.target+'，只输出译文。':mode==='translate'?(/[\u4e00-\u9fff]/.test(text)?'把以下内容翻译成英文，只输出译文。':'把以下内容翻译成简体中文，只输出译文。'):tasks[mode]
 const clean=text.replace(/<(start_of_turn|end_of_turn)>/g,' ')
 const prompt=instruction+'\n\n'+clean
 const fmt=hooks.companion||/gemma/i.test(path.basename(selected))?'<start_of_turn>user\n'+prompt+'<end_of_turn>\n<start_of_turn>model\n':
 /llama[-_ ]?3/i.test(path.basename(selected))?'<|start_header_id|>user<|end_header_id|>\n\n'+prompt+'<|eot_id|><|start_header_id|>assistant<|end_header_id|>\n\n':
 '<|im_start|>system\n你是简洁的工作助手。只输出答案，不虚构操作结果。<|im_end|>\n<|im_start|>user\n'+instruction+'\n\n'+text+'\n/no_think<|im_end|>\n<|im_start|>assistant\n<think>\n\n</think>\n\n'
 const tmp=fs.mkdtempSync(path.join(os.tmpdir(),'DevKitAI-')),f=path.join(tmp,'prompt.txt')
 const cleanup=()=>{try{fs.unlinkSync(f)}catch{}try{fs.rmdirSync(tmp)}catch{}}
 function attempt(gpu){
   return new Promise((resolve,reject)=>{
    const args=['-m',selected,'-f',f,'--no-display-prompt','--no-conversation','--no-escape','--simple-io','--no-warmup','--no-context-shift','-fa','off','--seed','42','--temp','0.3','-c','8192','-n','768','-t','4','-b','512','-ub','256',...(gpu?['--device','Vulkan1','-ngl','99']:['--device','none','-ngl','0'])]
    const child=spawn(exe,args,{cwd:runtime,windowsHide:true,stdio:['ignore','pipe','pipe'],timeout:180000})
    let answer='',log='',loop=false
    const cancel=()=>child.kill()
    if(hooks.signal?.aborted)cancel()
    hooks.signal?.addEventListener('abort',cancel,{once:true})
    child.stdout.setEncoding('utf8');child.stderr.setEncoding('utf8')
    child.stdout.on('data',s=>{
      answer+=s
      if(/(.{5,80}\r?\n)\1{4}$/.test(answer.slice(-450))){loop=true;child.kill();return}
      hooks.text?.(answer.replace(/\s*\[end of text\]\s*$/,'').trimStart())
    })
    child.stderr.on('data',s=>{log=(log+s).slice(-8000)})
    child.on('error',reject)
    child.on('close',(code,signal)=>{
      hooks.signal?.removeEventListener('abort',cancel)
      if(hooks.signal?.aborted)return reject(Error('任务已停止。'))
      if(loop)return reject(Error('本机模型重复输出，已停止。请缩短输入或改写指令。'))
      if(signal)return reject(Error('本机推理超时。'))
      if(/prompt is too long|prompt too long|exceeds.*context|context size exceeded/i.test(log))return reject(Error('超出本机上下文长度，请把内容分段。'))
      if(code!==0&&gpu)return resolve(attempt(false))
      const content=answer.replace(/\s*\[end of text\]\s*$/,'').trim()
      if(code!==0||!content)return reject(Error('本地模型未返回有效文本，请检查内存和输入长度。'))
      const tokens=+(log.match(/n_predict\s*=\s*(\d+)/)?.[1]||768)
      const used=+(log.match(/(?:^| )eval time\s*=[^/]+\/\s*(\d+) runs/m)?.[1]||0)
      resolve({answer:content,model:path.basename(selected,'.gguf'),device:gpu?'Vulkan1':'CPU',mode,limited:used>=tokens-1})
    })
   })
 }
 try{fs.writeFileSync(f,fmt,{encoding:'utf8',flag:'wx'})}catch(e){cleanup();throw e}
 return attempt(process.env.DEVKIT_AI_CPU!=='1').finally(cleanup)
}
module.exports={title:'本地 AI',kind:'ai',usage:'"文本" 或 @文件 或 -  [ask|summary|review|logs|todo|translate]',intro:'在本机执行文本任务，按需加载模型，完成后释放进程。',generate,tasks,
 async run(ctx,value,choice){
  const data=await generate(getText(value),choice||'ask')
  const result={message:data.answer,model:data.model,device:data.device,mode:data.mode,limited:data.limited}
  if(ctx.destination){
   const dir=ctx.output('ai')
   fs.writeFileSync(path.join(dir,'answer.md'),data.answer+'\n',{flag:'wx'})
   ctx.write(path.join(dir,'ai.json'),data);result.dir=dir
  }
  return result
 }}
