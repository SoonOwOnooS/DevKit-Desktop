module.exports={title:'网页检查',intro:'用桌面和手机两种视口截图，检查横向溢出与脚本错误。',label:'本地 HTML 文件',kind:'file',usage:'网页文件路径',example:'双栏响应式页面，可直接运行检查',sample:'examples/responsive/index.html',async run({fs,path,file,write,output},value){
 const src=file(value)
 if(!/\.html?$/i.test(src))throw Error('请选择 HTML 文件。')
 const {chromium}=require('playwright-core')
 let b
 for(const channel of ['chrome','msedge'])try{b=await chromium.launch({channel,headless:true,timeout:12000});break}catch{}
 if(!b)throw Error('没有找到可运行的 Chrome 或 Edge。')
 const dir=output('web'),items=[]
 try{
  for(const [name,width,height] of [['desktop',1440,900],['mobile',390,844]]){
   const p=await b.newPage({viewport:{width,height},isMobile:name==='mobile',hasTouch:name==='mobile',serviceWorkers:'block',acceptDownloads:false})
   const errors=[],blocked=[]
   await p.route(/^https?:/i,r=>{blocked.push(r.request().resourceType());return r.abort()})
   p.on('pageerror',e=>errors.push(e.message.slice(0,300)))
   p.on('console',e=>{if(e.type()==='error')errors.push(e.text().slice(0,300))})
   await p.goto(require('node:url').pathToFileURL(src).href,{waitUntil:'load',timeout:15000})
   await p.waitForTimeout(650)
   const r=await p.evaluate(()=>({title:document.title,scrollWidth:document.documentElement.scrollWidth,viewWidth:innerWidth,brokenImages:[...document.images].filter(x=>x.complete&&!x.naturalWidth).length}))
   await p.screenshot({path:path.join(dir,name+'.png'),timeout:15000})
   items.push({name,width,height,...r,overflow:Math.max(0,r.scrollWidth-width),errors,blockedNetworkRequests:blocked.length})
   await p.close()
  }
 }finally{await b.close()}
 write(path.join(dir,'report.json'),items)
 return {dir,message:items.map(i=>(i.name==='mobile'?'手机':'桌面')+' · 溢出 '+i.overflow+' px · 错误 '+i.errors.length+' · 外部请求已拦截 '+i.blockedNetworkRequests).join('\n')}
}}
