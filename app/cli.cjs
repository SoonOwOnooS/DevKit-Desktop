'use strict'
const base=require('./core.cjs')
const {fs,path,root,inside}=base
const list=['project','web','assets','motion','media','backup','mesh','bones','character','ai']
const registry=Object.fromEntries(list.map(id=>[id,require('../tools/'+id+'/tool.cjs')]))
const reports={ai:'ai.json',mesh:'rig-report.json',bones:'rig-report.json',character:'rig-report.json',web:'report.json',assets:'metadata.json',motion:'curve.json',media:'frames.json',backup:'manifest.json'}
function context(out) {
  if(!out)return base
  // Keep relative arguments anchored at the caller, including calls from other drives.
  const dir=path.resolve(out)
  if(!/^[a-z]:[\\/]/i.test(dir))throw Error('请指定本地输出目录。')
  let ancestor=dir
  while(!fs.existsSync(ancestor)){
    const up=path.dirname(ancestor)
    if(up===ancestor)throw Error('找不到输出磁盘。')
    ancestor=up
  }
  const dest=path.resolve(base.file(ancestor,true),path.relative(ancestor,dir))
  if(inside(path.join(root,'tools'),dest)) throw Error('请把结果放在工具及案例目录之外。')
  return {...base, destination:dest,output:(key)=>{
    fs.mkdirSync(dest,{recursive:true})
    return base.output(key,dest)
  }}
}
async function run(key,value='',choice='',opts={}){
  if(!list.includes(key))throw Error('不支持的工具 '+key)
  const t=registry[key],ctx=context(opts.out)
  if(typeof value!=='string'||!['string','number'].includes(typeof choice))throw Error('请检查 input 与 option 类型。')
  if(choice!==''&&!t.choices&&key!=='motion'&&t.kind!=='rig'&&t.kind!=='ai')throw Error('此工具不接受第二个参数。')
  if(['file','folder'].includes(t.kind)){
    if(!value.trim())throw Error('缺少输入路径。')
    value=path.resolve(value.trim().replace(/^"|"$/g,''))
  }
  const r=await t.run(ctx,value,String(choice))
  const result={ok:true,tool:key,...r}
  if(key==='ai'){
    result.answer=r.message
    if(opts.data)result.data={answer:r.message,model:r.model,device:r.device,mode:r.mode,limited:r.limited}
    if(!r.dir)return {...result,files:[]}
  }
  if(!r.dir&&r.data)return {...result,files:[]}
  if(reports[key]) {
    result.report=path.join(r.dir,reports[key])
    if(opts.data)result.data=JSON.parse(fs.readFileSync(result.report,'utf8'))
  }
  result.files=fs.readdirSync(r.dir)
  return result
}
function catalog(){
  return list.map(id=>{
    const {title,usage,kind,choices,presets,sample,label,intro}=registry[id]
    return {id,title,usage,kind,choices,presets,label,intro,examples:path.join(root,'tools',id,'examples',id==='motion'?'curves':''),
      sample:sample&&path.join(root,'tools',id,sample),report:reports[id]}
  })
}
function parse(argv){
  const opts={},pos=[]
  for(let i=0;i<argv.length;i++){
    const arg=argv[i]
    if(arg==='--out'){
      if(!argv[i+1]||argv[i+1].startsWith('--'))throw Error('--out 缺少目录。')
      opts.out=argv[++i]
    }else if(arg==='--data')opts.data=true
    else if(arg==='--json')opts.json=true
    else if(arg==='--help')pos.push('help')
    else if(arg.startsWith('--'))throw Error('未知选项 '+arg)
    else pos.push(arg)
  }
  if(pos.length>3)throw Error('参数过多，路径中有空格时请加引号。')
  return {opts,pos}
}
const failure=(tool,e)=>({ok:false,tool,error:e.message||String(e)})
async function batch(file,opts) {
  if(!file)throw Error('batch 需要任务文件路径或 - 表示标准输入。')
  const tasks=JSON.parse(fs.readFileSync(file==='-'?0:base.file(path.resolve(file)),'utf8').replace(/^\uFEFF/,''))
  if(!Array.isArray(tasks)||!tasks.length)throw Error('任务应为非空 JSON 数组。')
  const results=[]
  for (const t of tasks){
    try{
      if(!t||typeof t.tool!=='string'||Object.keys(t).some(k=>!['tool','input','option'].includes(k)))throw Error('每项可使用 tool、input 和 option。')
      results.push(await run(t.tool,t.input,t.option,opts))
    }catch(e){results.push(failure(t?.tool,e))}
  }
  return {ok:results.every(r=>r.ok),tool:'batch',results}
}
async function main(argv){
  const {pos:[id='help',input,option],opts}=parse(argv)
  if(['help','list','doctor'].includes(id)&&input!==undefined||id==='batch'&&option!==undefined)throw Error('多余的参数。')
  if(id==='doctor')return {ok:true,tool:id,versions:base.env()}
  if(id==='list'||id==='help')return {ok:true,tool:id,root,tools:catalog(),usage:'dk.exe <tool> [input] [option] [--json | --data] [--out DIR]\ndk.exe doctor | list | batch FILE.json | batch -'}
  if(id==='batch')return batch(input,opts)
  return run(id,input,option,opts)
}
function describe(r){
  if(r.results)return r.results.map(describe).join('\n')
  if(!r.ok)return (r.tool||'DevKit')+' · '+r.error
  if(r.tools)return r.usage+'\n'+r.tools.map(t=>t.id.padEnd(9)+' '+t.usage).join('\n')
  if(r.versions)return Object.entries(r.versions).map(([k,v])=>k+'  '+v).join('\n')
  return r.message+(r.dir?'\n'+r.dir:'')
}
module.exports={run,list,registry,main}
if(require.main===module){
  const args=process.argv.slice(2)
  main(args).catch(e=>failure(args[0],e)).then(r=>{
    if(!r.ok)process.exitCode=1
    if(args.includes('--json')||args.includes('--data'))console.log(JSON.stringify(r))
    else (r.ok?console.log:console.error)(describe(r))
  })
}
