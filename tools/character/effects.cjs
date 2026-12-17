'use strict'
// Source-space controls for the layered companion. The same metadata drives
// project validation, the editor and the command-line edit operation.
const slider=(key,name,initial,min=0,max=200,step=1,unit='%')=>({key,name,initial,min,max,step,unit})
const amount=slider('amount','摆动幅度',100)
const speed=slider('speed','摆动速度',100,20)
const push=slider('push','点击力度',100)
const tracks=[]
function add(id,title,section,keys,params){
 tracks.push({id,title,section,keys,params:[slider('enabled','启用',1,0,1,1,''),...params]})
}
for(const [id,title,x,y,end,section,shadow] of [
 ['flowL','左侧卷发',775,276,1296,'长发'],
 ['flowR','右侧卷发',1265,269,1296,'长发'],
 ['back','后发',1020,296,1306,'长发','backSh'],
 ['plaitL','左辫',910,514,1148,'发辫','plaitLs'],
 ['plaitR','右辫',1163,514,1148,'发辫','plaitRs'],
 ['frL','左刘海',930,213,465,'刘海'],
 ['frC','中间刘海',973,208,480,'刘海','fshadow'],
 ['frR','右刘海',1060,209,561,'刘海'],
 ['frOuter','外层刘海',910,208,550,'刘海'],
 ['frSide','侧发',1028,213,432,'刘海']
]){
 const span=end-y
 add(id,title,section,shadow?[id,shadow]:[id],[
   amount,speed,slider('damping','阻尼',100,45,180),push,
   slider('cx','发根 X',x,x-145,x+145,1,' px'),
   slider('top','发根 Y',y,y-Math.min(120,y),y+Math.round(span*.38),1,' px'),
   slider('end','发梢 Y',end,end-Math.round(span*.37),end+95,1,' px')
 ])
}
add('gaze','视线跟随','眼睛',['eyeL','eyeR'],[slider('amount','跟随幅度',100,0,125),slider('speed','跟随速度',100,15)])
add('blink','眨眼','眼睛',['lashL','lashR','eyeL','eyeR'],[
 slider('auto','自动眨眼',1,0,1,1,''),slider('interval','间隔',3.5,1,12,.5,' 秒'),slider('duration','时长',210,120,600,10,' ms'),slider('depth','闭合度',100,10,100)])
add('bow','蝴蝶结','配饰',['knot','ribbonL','ribbonR','bowSh'],[amount,speed,push])
add('badge','工牌','配饰',['tag','tagSh'],[amount,speed])
add('idle','身体待机','身体',['face'],[slider('amount','重心幅度',100,0,180),slider('speed','摇晃速度',100,35,160),slider('loose','手臂跟随',100,0,180),slider('breath','呼吸幅度',100,0,160)])
const defaults=()=>Object.fromEntries(tracks.map(t=>[t.id,Object.fromEntries(t.params.map(a=>[a.key,a.initial]))]))
function check(data){
 const bad=()=>{throw Error('动效部件或参数超出范围。')}
 if(!data||typeof data!=='object'||Object.keys(data).length!==tracks.length)bad()
 for(const t of tracks){
   const part=data[t.id]
   if(!part||Object.keys(part).length!==t.params.length)bad()
   for(const p of t.params){
     const v=part[p.key]
     if(!Number.isFinite(v)||v<p.min||v>p.max||Math.abs(v/p.step-Math.round(v/p.step))>1e-6)bad()
   }
 }
}
function edit(doc,op){
 const t=tracks.find(v=>v.id===op.track)
 if(!doc.bloom||!t)throw Error('找不到对应的动效部件。')
 if(op.reset===true){doc.effects[t.id]=defaults()[t.id];return}
 if(!op.values||typeof op.values!=='object'||!Object.keys(op.values).length)throw Error('缺少动效参数。')
 doc.effects[t.id]={...doc.effects[t.id],...op.values}
}
module.exports={tracks,defaults,check,edit}
