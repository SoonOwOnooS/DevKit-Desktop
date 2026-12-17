module.exports={title:'项目起步',intro:'从空白模板创建独立项目，保留现有文件。',label:'项目名称',choices:[['web','网页'],['node','Node.js'],['python','Python']],usage:'项目名 [web|node|python]',kind:'name',example:'网页、Node.js 与 Python 最小可运行模板',run({fs,path,root,destination},value,kind){
 kind=kind||'web'
 if(!['web','node','python'].includes(kind))throw Error('请选择项目类型。')
 const name=value.trim()
 if(!/^[\p{L}\p{N}_-][\p{L}\p{N} _.-]{0,69}$/u.test(name)||/[. ]$/.test(name)||/^(con|prn|nul|aux|com\d|lpt\d)(\.|$)/i.test(name))throw Error('请用中英文、数字、下划线或短横线命名。')
 const parent=destination||path.join(root,'projects');fs.mkdirSync(parent,{recursive:true});const dir=path.join(parent,name)
 if(fs.existsSync(dir))throw Error('项目已存在。请换一个名称。')
 fs.mkdirSync(dir)
 fs.cpSync(path.join(__dirname,'examples',kind),dir,{recursive:true,force:false,errorOnExist:true})
 fs.copyFileSync(path.join(root,'resources','PROJECT.md'),path.join(dir,'PROJECT.md'))
 return {dir,message:'已创建 '+name+'。项目使用独立文件，修改不会影响模板。'}
}}
