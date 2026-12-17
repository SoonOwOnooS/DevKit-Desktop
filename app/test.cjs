'use strict'
// Exercise the actual CLI from a different working directory, through both pipes and paths.
const {fs,path,cp,root}=require('./core.cjs')
const assert=require('node:assert/strict')
const base=process.argv[2]?path.resolve(process.argv[2]):require('node:os').tmpdir()
const cwd=fs.mkdtempSync(path.join(base,'DevKit-test-'))
const dk=path.join(root,'dk.exe')
function execute(args,input,exit=0){
  const p=cp.spawnSync(dk,args,{cwd,encoding:'utf8',windowsHide:true,input,timeout:120000})
  if(p.error)throw p.error
  assert.equal(p.status,exit,p.stderr+' '+p.stdout.slice(0,500))
  const obj=JSON.parse(p.stdout)
  assert.equal(obj.ok,exit===0)
  return obj
}
const tools=execute(['list','--json']).tools
const out='测试 输出 & 文件'
const t=id=>tools.find(x=>x.id===id)
assert.equal(tools.length,10)
for(const item of tools)assert(fs.existsSync(item.examples))
console.log(execute(['doctor','--json']).versions)
fs.copyFileSync(t('assets').sample,path.join(cwd,"图层 'A' & 空格.psd"))
const job=[
 {tool:'project',input:'开发 样例',option:'node'},
 {tool:'assets',input:"图层 'A' & 空格.psd"},
 {tool:'web',input:t('web').sample},
 {tool:'media',input:t('media').sample,option:4},
 {tool:'backup',input:t('backup').sample},
 {tool:'motion',input:'0.18,0.78,0.24,1',option:480}
]
const batch=execute(['batch','-','--data','--out',out],JSON.stringify(job))
const [project,psd,web,video,snap,motion]=batch.results
for(const item of batch.results){
 assert.equal(path.dirname(item.dir),path.join(cwd,out))
 assert(item.files.length>0)
 if(item.report)assert(fs.existsSync(item.report))
 console.log(item.tool,'PASS')
}
assert.equal(psd.data.layers.length,4)
assert.equal(web.data.length,2)
assert(web.data.every(v=>!v.overflow&&!v.brokenImages&&!v.errors.length))
assert.equal(video.data.frames.length,4)
assert.equal(snap.data.list.length,2)
assert.equal(motion.data.durationMs,480)
assert.equal(motion.data.progress.length,101)
assert.equal(motion.data.progress[0],0)
assert.equal(motion.data.progress[100],1)
assert(motion.data.progress[50]>.8)
assert(fs.readFileSync(path.join(motion.dir,'curve.css'),'utf8').includes('480ms'))
const jobs=[job[0],{tool:'motion',input:'linear',option:820}]
fs.writeFileSync(path.join(cwd,'jobs.json'),'\uFEFF'+JSON.stringify(jobs))
const mixed=execute(['batch','jobs.json','--data','--out',out],null,1)
assert(!mixed.results[0].ok&&mixed.results[1].ok)
assert(mixed.results[1].data.progress.every((v,i)=>Math.abs(v-i/100)<1e-8))
execute(['backup',project.dir,'--out',path.join(project.dir,'nested'),'--json'],null,1)
assert(!fs.existsSync(path.join(project.dir,'nested')))
execute(['project','../bad','--out',out,'--json'],null,1)
execute(['motion','1,2,3,4','--out',out,'--json'],null,1)
execute(['motion','settle','0','--out',out,'--json'],null,1)
execute(['motion','settle','--out',t('motion').examples,'--json'],null,1)
execute(['nonexistent','--json'],null,1)
const check=(exe,args)=>cp.execFileSync(exe,args,{windowsHide:true,cwd})
check(process.execPath,[path.join(project.dir,'test.cjs')])
check('python.exe',['-B',path.join(t('project').examples,'python','test_main.py')])
console.log('PASS cross-directory, UTF-8, CLI JSON, batch errors, no-clobber, presets and templates')
console.log('Test data:',cwd)
