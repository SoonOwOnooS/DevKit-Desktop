'use strict';
const assets=@@ASSETS@@
const bloomProject=@@PRESET@@
const $=id=>document.getElementById(id), canvas=$('view'), panel=$('ui');
const {min,max,abs,sin,cos,exp,PI}=Math, clamp=(a,l,h)=>min(h,max(l,a)),mix=(a,b,t)=>a+(b-a)*t;
function smooth(a,b,x){let f=clamp((x-a)/(b-a),0,1);return f*f*(3-2*f)}
const specs={pose:'手臂 · 收放速度',idle:'身体与手臂 · 待机',drape:'橙色披肩',hair:'长卷发',plait:'双辫',fringe:'刘海',badge:'工牌',clock:'怀表',bow:'蝴蝶结',left:'左袖（画面左侧）',right:'右袖（画面右侧）',skirt:'裙摆',breath:'呼吸',blink:'自动眨眼',speech:'说话 · 嘴线',shade:'动态投影'}
let on={},gain={},amplitude=1,amp=1,voice=false,voiceStart=0,mouth=0,time=0
let settings={},phase={},values={},blink=0,blinkTime=-1,blinkWait=2.6,manual=false
const controlsFor=id=>id==='idle'?[['amount','重心幅度',0,180,5,100,'%'],['speed','速度',45,160,5,100,'%'],['loose','手臂跟随',0,180,5,100,'%']]:id==='drape'?[['amount','牵引',0,150,5,100,'%'],['wind','风摆',0,180,5,100,'%'],['follow','惯性',0,145,5,100,'%'],['damp','阻尼',70,150,5,100,'%']]:id==='pose'?[['speed','速度',35,180,5,100,'%']]:id==='blink'?[['interval','间隔',1,12,.5,4,' 秒'],['duration','时长',120,600,10,240,' ms'],['depth','闭合度',20,100,5,100,'%']]:id==='shade'?[['dx','水平',-200,200,1,95,' px'],['dy','垂直',-200,200,1,48,' px'],['alpha','浓度',0,100,1,100,'%']]:id==='speech'?[['speed','语速',30,200,5,100,'%'],['ink','线色加深',0,175,5,0,'%']]:['left','right'].includes(id)?[['amount','幅度',0,200,5,100,'%'],['speed','风速',20,200,5,100,'%'],['follow','惯性',0,150,5,100,'%'],['damp','阻尼',65,150,5,100,'%']]:[['amount','幅度',0,200,5,100,'%'],['speed','速度',20,200,5,100,'%']]
for(const [id,label] of Object.entries(specs)){
 const o=document.createElement('option');o.value=id;o.textContent=label;$('piece').append(o)
}
function defaults(){
 for(let id in specs){
 on[id]=gain[id]=1;phase[id]=0
 settings[id]={amount:100,speed:100}
 for(let [key,,,,,v] of controlsFor(id))settings[id][key]=v
 values[id]=1
 }
}
defaults()
function showSettings(){
 const id=$('piece').value
 $('enable').style.visibility=(id==='speech'||id==='pose')?'hidden':'visible'
 $('enable').setAttribute('aria-checked',String(!!on[id]))
 $('shadow').setAttribute('aria-checked',String(!!on.shade))
 $('sliders').replaceChildren()
 for(const [key,caption,minV,maxV,stepV,,unit] of controlsFor(id)){
 let wrap=document.createElement('label'),r=document.createElement('input'),o=document.createElement('output')
 wrap.className='knob';wrap.textContent=caption;r.type='range';r.min=minV;r.max=maxV;r.step=stepV;r.value=settings[id][key]
 r.setAttribute('aria-label',specs[id]+caption)
 o.textContent=r.value+unit
 r.oninput=()=>{settings[id][key]=+r.value;o.textContent=r.value+unit;if(key==='interval')blinkWait=+r.value}
 wrap.append(r,o);$('sliders').append(wrap)
 }
}
$('piece').value='drape';$('piece').onchange=showSettings
function togglePart(id){on[id]=!on[id];if(id==='blink'){blinkWait=.8;if(!on[id])blinkTime=-1}showSettings()}
$('enable').onclick=()=>togglePart($('piece').value)
$('shadow').onclick=()=>togglePart('shade')
function blinkOnce(){manual=true;blinkTime=0}
$('blinkNow').onclick=blinkOnce
$('resetAll').onclick=()=>{
 showLining(false);setNet(false);freeze(false)
 resetArms();restoreCloth();defaults();amplitude=amp=1;$('strength').value=100;$('strength').oninput({target:$('strength')})
 blink=mouth=0;blinkTime=-1;blinkWait=2.6;manual=false;setVoice(false);fit()
 for(let sp of [badge,watch,bow,...rigs.flatMap(r=>r.nodes)])sp.a=sp.v=0
 showSettings()
}
showSettings()
function animateParams(dt){
 for(let k in specs){
 phase[k]+=dt*settings[k].speed/100
 values[k]+=(settings[k].amount/100-values[k])*(1-exp(-dt*12))
 }
 let spec=settings.blink
 if(blinkTime<0&&on.blink&&(blinkWait-=dt)<=0)blinkTime=0
 if(blinkTime>=0){
 blinkTime+=dt
 let f=blinkTime*1000/spec.duration
 blink=spec.depth*.01*smooth(0,.39,f)*(1-smooth(.49,1,f))
 if(f>=1){blinkTime=-1;blink=0;manual=false;blinkWait=spec.interval}
 }else blink=0
}
$('strength').oninput=e=>{let v=Number(e.target.value);amplitude=v/100;$('amount').textContent=v+'%';e.target.style.setProperty('--pct',v/2+'%')};
function setVoice(v){
 if(voice!==v||v)voiceStart=phase.speech;
 voice=v;if(!v)mouth=0;$('closed').setAttribute('aria-pressed',String(!v));$('talk').setAttribute('aria-pressed',String(v))
}
$('closed').onclick=()=>setVoice(false);$('talk').onclick=()=>setVoice(true)
$('mobile').onclick=()=>$('mobile').setAttribute('aria-expanded',String(panel.classList.toggle('open')))
function hideUI(){
 let hide=document.body.classList.toggle('clean');panel.inert=hide;
 panel.setAttribute('aria-hidden',String(hide))
 if(hide){showLining(false);canvas.focus({preventScroll:true});panel.classList.remove('open');$('mobile').setAttribute('aria-expanded','false')}
}
$('hide').onclick=hideUI
let W,H,dpr,unit,homeX,homeY;
const cam={x:0,y:0,z:1},goal={...cam},baseX=1021,baseY=1535;
let paused=false,detail=false,showGrid=false
// The lining inspector only changes draw visibility. Neither the update
// nor the gesture path has a mode switch or a second texture.
const reverseParts=new Set(["mantle","blouseBack","neckBack","skirt","pleat","waistBack","beltBack","underL","underR","insideL","insideR","frillBackL","frillBackR"])
let reverseLayers
let armView=false,armLayers,liningView=false
function showArms(value){
 showLining(false);armView=value
 $('anatomy').setAttribute('aria-pressed',String(value))
 $('leaveLining').hidden=!value
 if(value)$('leaveLining').textContent='手臂图层　× 返回角色'
}
$('anatomy').onclick=()=>showArms(!armView)
function showLining(value){
 armView=false;$('anatomy').setAttribute('aria-pressed','false')
 $('leaveLining').textContent='里层预览　× 返回角色'
 liningView=value
 $('reverse').setAttribute('aria-pressed',String(value))
 $('leaveLining').hidden=!value
}
$('reverse').onclick=()=>showLining(!liningView)
$('leaveLining').onclick=()=>showLining(false)
const netCanvas=$('netView')
function setNet(enabled){
 showGrid=enabled
 $('net').setAttribute('aria-pressed',String(enabled))
 netCanvas.style.display=enabled?'block':'none'
}
$('net').onclick=()=>setNet(!showGrid)
function edgesFor(a){
 const {nx,ny,img}=a,c=document.createElement('canvas')
 c.width=nx+1;c.height=ny+1
 const g=c.getContext('2d');if(a.panel){const p=a.panel;g.drawImage(img,0,a.h*p.first/p.total,a.w,a.h*p.k/p.total,.5,.5,nx,ny)}else g.drawImage(img,.5,.5,nx,ny)
 const d=g.getImageData(0,0,c.width,c.height).data,edges=[]
 for(let y=0;y<=ny;y++)for(let x=0;x<=nx;x++){
  const from=4*(y*(nx+1)+x)
  const pair=to=>{if(d[from+3]>105&&d[to+3]>105)edges.push(from,to)}
  if(x<nx&&y%3===0)pair(from+4)
  if(y<ny&&x%3===0)pair(from+4*(nx+1))
 }
 return edges
}
function drawNet(dx,dy,k){
 if(!showGrid)return
 netCanvas.style.display=panel.inert?'none':'block'
 if(panel.inert)return
 if(netCanvas.width!==canvas.width||netCanvas.height!==canvas.height){
  netCanvas.width=canvas.width;netCanvas.height=canvas.height
 }
 const g=netCanvas.getContext('2d')
 g.setTransform(1,0,0,1,0,0);g.clearRect(0,0,netCanvas.width,netCanvas.height)
 const u=netCanvas.width/W,h=netCanvas.height/H
 g.setTransform(u*k,0,0,h*k,u*dx,h*dy);g.lineWidth=.92/k
 for(const a of assets)if(armView?['arm','fore','hand'].includes(a.type):liningView?reverseParts.has(a.key):['frill','cuff','top','cape'].includes(a.type)){
  const es=a.edges||(a.edges=edgesFor(a)),v=a.v
  g.beginPath()
  for(let i=0;i<es.length;i+=2){
   let f=es[i],t=es[i+1];g.moveTo(v[f],v[f+1]);g.lineTo(v[t],v[t+1])
  }
  g.strokeStyle=a.type==='frill'?'#952444b8':liningView?'rgba(255,248,224,.75)':/^(inside|under)/.test(a.key)?'rgba(142,44,88,.32)':'rgba(11,96,99,.76)'
  g.stroke()
 }
}

function freeze(enabled){
 paused=enabled
 $('pause').textContent=paused?'继续':'暂停'
 $('pause').setAttribute('aria-pressed',String(paused))
}
function setDetail(enabled){
 detail=enabled
 $('detail').textContent=detail?'全身':'特写'
 $('detail').setAttribute('aria-pressed',String(detail))
}
function closeUp(){
 setDetail(true)
 const mobile=W<=780,left=mobile||panel.inert?0:panel.offsetLeft+panel.offsetWidth+14
 const available=mobile&&!panel.inert?H-82:H
 const k=min((W-left)/1230,available/1240,12*unit)
 Object.assign(goal,{x:(left+W)/2-homeX+(baseX-1035)*k,y:available/2-homeY+(baseY-1195)*k,z:k/unit})
 if(mobile){panel.classList.remove('open');$('mobile').setAttribute('aria-expanded','false')}
}
$('detail').onclick=()=>detail?fit():closeUp()
$('pause').onclick=()=>freeze(!paused)
function resize(){
 W=Math.max(1,innerWidth);H=Math.max(1,innerHeight)
 dpr=Math.min(devicePixelRatio||1,2.5,4750/W,4750/H,Math.sqrt(9500000/(W*H)))
 canvas.width=Math.round(W*dpr);canvas.height=Math.round(H*dpr)
 let mobile=W<=780, free=mobile?Math.max(80,H-85):H
 unit=Math.min(free*.962/3024,(W-(mobile?30:40))/1280)
 homeY=free*.5+(mobile?5:0);
 let clearance=panel.offsetLeft+panel.offsetWidth+24+560*unit;
 homeX=mobile?W/2:clamp(W*.51,Math.min(clearance,W-670*unit-16),Math.max(W*.51,W-670*unit-16))
 if(mobile&&W>H&&H<540){homeY=H*.49;unit=.935*H/3024;homeX=W*.70}
}
function limit(){
 let f=unit*goal.z
 goal.x=clamp(goal.x,50-homeX-485*f,W-50-homeX+485*f)
 goal.y=clamp(goal.y,50-homeY-1410*f,H-50-homeY+1410*f)
}
function fit(){
 setDetail(false)
 const full=panel.inert||W>780
 const x=full?W/2-homeX:0,y=full?H/2-homeY:0
 Object.assign(goal,{x,y,z:1})
}
function zoom(f,x=homeX+goal.x,y=homeY+goal.y){
 let z=clamp(goal.z*f,.45,12),v=z/goal.z;
 goal.x=mix(x-homeX,goal.x,v);goal.y=mix(y-homeY,goal.y,v);goal.z=z;limit()
}
$('minus').onclick=()=>zoom(1/1.22);$('plus').onclick=()=>zoom(1.22)
$('fit').onclick=$('zoomVal').onclick=fit;
window.addEventListener('resize',()=>{resize();if(detail)closeUp();else limit()});resize()
addEventListener('wheel',e=>{
 if(panel.contains(e.target)&&document.querySelector('.box').scrollHeight>document.querySelector('.box').clientHeight+2&&!e.ctrlKey)return
 e.preventDefault()
 let delta=e.deltaY*(e.deltaMode===1?18:e.deltaMode===2?220:1)
 zoom(exp(-clamp(delta*(e.ctrlKey?.009:.00175),-.48,.48)),e.clientX,e.clientY)
},{passive:false})
addEventListener('keydown',e=>{
 if(e.ctrlKey||e.altKey||e.metaKey||e.isComposing)return
 let k=e.code||e.key
 if(!e.repeat&&k==='KeyG'){setNet(!showGrid);return}
 if(!e.repeat&&k==='KeyP'){freeze(!paused);return}
 if(!e.repeat&&k==='KeyF'){$('detail').onclick();return}
 if(k==='KeyA'&&!e.repeat){toggleArms();e.preventDefault();return}if(k==='KeyB'&&!e.repeat){blinkOnce();return}
 if(['Digit1','Numpad1','Space','Digit0','Numpad0','Minus','Equal','Escape'].includes(k)||e.key==='1'){
 e.preventDefault();if(e.repeat)return
 if(e.key==='1'||k==='Digit1'||k==='Numpad1')hideUI()
 else if(k==='Space')setVoice(!voice)
 else if(k==='Escape')fit()
 else if(k==='Minus'||k==='Equal')zoom(k==='Minus'?1/1.25:1.25)
 else fit()
 }
})
// Shallow water, lit from the upper left. Reuse the distance and light fields.
let waterField;
function ripple(x,y){
 const host=$('waves'),c=document.createElement('canvas'),n=240,scale=n/168
 if(host.childElementCount>=8)host.firstElementChild.remove()
 c.width=c.height=n;c.className='wave';c.style.left=x+'px';c.style.top=y+'px'
 host.appendChild(c)
 const g=c.getContext('2d'),frame=g.createImageData(n,n),rgba=frame.data
 if(!waterField){
  const dist=new Uint16Array(n*n),light=new Float32Array(n*n)
  for(let i=0;i<n*n;i++){
   const u=(i%n+.5-n/2)/scale,v=(Math.floor(i/n)+.5-n/2)/scale
   const d=Math.hypot(u,v),a=Math.atan2(v,u)
   dist[i]=Math.round(10*d*(1+.009*Math.sin(3*a+.4)+.005*Math.cos(5*a)))
   light[i]=(-.55*u-.835*v)/(d+.2)
  }
  waterField={dist,light}
 }
 const {dist,light}=waterField,start=performance.now(),slope=new Float32Array(1240),crest=new Float32Array(1240)
 function run(now){
  const t=Math.max(0,(now-start)/1080)
  if(t>=1||!c.isConnected){c.remove();return}
  slope.fill(0);crest.fill(0)
  for(let j=0;j<3;j++){
   const u=t-[0,.121,.247][j]
   if(u<0)continue
   const radius=(1-Math.exp(-1.65*u))*89*(1-j*.093)+1.2
   const width=1.65+u*3.7+j*.24
   const h=[1,.52,.21][j]*Math.min(1,u*21)*Math.pow(1-t,1.53)
   for(let d=Math.max(0,Math.floor((radius-width*4)*10));d<(radius+width*4)*10;d++){
    const q=(d*.1-radius)/width,f=h*Math.exp(-.5*q*q)
    slope[d]+=q*f;crest[d]+=f
   }
  }
  for(let i=0;i<dist.length;i++){
   const d=dist[i],p=i*4,h=crest[d]
   if(h<.001){rgba[p+3]=0;continue}
   const shade=slope[d]*(.35+light[i]*.94)
   const spec=Math.max(0,shade),low=Math.max(0,-shade)
   const glint=.44*spec+.24*h,depth=.46*low+.18*Math.abs(slope[d])+.046*h
   const a=glint+depth,l=glint/a
   rgba[p]=78+171*l;rgba[p+1]=130+124*l;rgba[p+2]=145+110*l;rgba[p+3]=255*a
  }
  g.putImageData(frame,0,0);requestAnimationFrame(run)
 }
 requestAnimationFrame(run)
}
document.addEventListener('pointerdown',e=>{if(e.button===0)ripple(e.clientX,e.clientY)},true)
const pointers=new Map();let tap=null,prevTap=-Infinity,prevX=0,prevY=0;
function pinch(){
 let pts=Array.from(pointers.values()),p=pts[0],q=pts[1]||p;
 return {x:(p.x+q.x)/2,y:(p.y+q.y)/2,d:Math.max(1,Math.hypot(p.x-q.x,p.y-q.y))}
}
canvas.onpointerdown=e=>{
 if(e.button!==0)return;canvas.setPointerCapture(e.pointerId);pointers.set(e.pointerId,{x:e.clientX,y:e.clientY});
 tap=pointers.size===1?{x:e.clientX,y:e.clientY,t:performance.now()}:null
}
canvas.onpointermove=e=>{
 if(!pointers.has(e.pointerId))return
 let p=pinch();pointers.set(e.pointerId,{x:e.clientX,y:e.clientY});let q=pinch()
 if(tap&&Math.hypot(q.x-tap.x,q.y-tap.y)>5)tap=null
 let dx=q.x-p.x,dy=q.y-p.y
 if(pointers.size>=2)zoom(q.d/p.d,p.x,p.y)
 goal.x+=dx;goal.y+=dy;limit()
 if(!tap)canvas.classList.add('panning')
}
function release(e){
 if(!pointers.has(e.pointerId))return
 pointers.delete(e.pointerId)
 if(tap&&e.type==='pointerup'&&performance.now()-tap.t<650){
 const now=performance.now()
 if(panel.inert&&now-prevTap<315&&Math.hypot(prevX-tap.x,prevY-tap.y)<30){hideUI();prevTap=-Infinity}
 else {kick(tap.x,tap.y);prevTap=now;prevX=tap.x;prevY=tap.y}
 }
 tap=null;if(!pointers.size)canvas.classList.remove('panning')
}
canvas.onpointerup=canvas.onpointercancel=canvas.onlostpointercapture=release;
canvas.ondblclick=e=>e.preventDefault();
// Suspended cloth. State variables are angular positions and angular velocities.
// Scale the simulation clock per garment, keeping its damping ratio unchanged.
class Hinge {
 constructor(period,damping,stop){
  this.g=(2*PI/period)**2; this.loss=2*damping*Math.sqrt(this.g)
  this.stop=stop; this.clear()
 }
 clear(){this.a=this.v=0}
 drive(torque,h){
  const resistance=this.loss+.35*abs(this.v)
  const over=this.a-clamp(this.a,-this.stop,this.stop)
  this.v+=(this.g*(torque-sin(this.a)-6*over)-resistance*this.v)*h
  this.a+=this.v*h
  return this.a
 }
 push(v){this.v=clamp(this.v+v,-3*this.stop*Math.sqrt(this.g),3*this.stop*Math.sqrt(this.g))}
}
const fabrics={
 skirt:{hips:new Hinge(1.43,.49,.027),base:new Hinge(1.63,.52,.057),lift:new Hinge(1.08,.4,.19),edge:new Hinge(.82,.41,.056)}
}
for(const side of ['left','right'])fabrics[side]={
 arm:new Hinge(.86,.62,.058),bell:new Hinge(.76,.37,.085),cuff:new Hinge(1.09,.39,.11),
 lining:new Hinge(.9,.49,.095),lift:new Hinge(.67,.48,.19)
}
function restoreCloth(){
 for(const set of Object.values(fabrics))for(const h of Object.values(set))h.clear()
}
function breezeImpulse(x,y,dir){
 const f=fabrics.skirt,near=exp(-Math.hypot(x-1015,y-2120)/580)
 const n=dir*(.3+.7*near)
 f.hips.push(.078*n);f.base.push(.245*n)
 f.lift.push(.58*abs(n));f.edge.push(.13*n)
 for(const id of ['left','right']){
  const b=fabrics[id],l=id==='left',d=.32+.83*exp(-Math.hypot(x-(l?790:1270),y-1410)/290)
  b.arm.push(.24*dir*d);b.cuff.push(.76*dir*d);b.bell.push(.51*dir*d)
  b.lining.push(.19*dir*d);b.lift.push(1.28*d)
 }
}
function clothStep(dt){
 const s=fabrics.skirt,t=phase.skirt,h=dt*settings.skirt.speed/100
 const wind=-breeze(t-.09,1.36),gust=.76+.23*sin(.73*t+1.1)
 const drive=wind*gust-.16*sin(3.28*t+.46)
 s.hips.drive(.015*drive,h)
 s.base.drive(.027*drive+.34*s.hips.a-.005*breeze(t-.35,.82),h)
 s.lift.drive(.059*abs(wind)+.14*abs(s.base.v),h)
 s.edge.drive(.39*s.base.a-.065*s.base.v,h)
 for(const id of ['left','right']){
  const b=fabrics[id],side=id==='left'?-1:1,t=phase[id],h=dt*settings[id].speed/100
  const w=-breeze(t+.11*side,side*.68+1.2)*(.87+.22*cos(.91*t+side))
  const billow=.5+.5*sin(2.38*t+side*.6)
  b.arm.drive(.035*w+.009*side*sin(1.59*t-.9),h)
  b.bell.drive(.048*w+.26*b.arm.a+.013*side*sin(3.18*t),h)
  b.cuff.drive(.48*b.bell.a+.045*w+.13*b.arm.v-.022*side*billow,h)
  b.lining.drive(.74*b.cuff.a+.18*b.arm.a,h)
  b.lift.drive(.096*abs(w)+.045*billow+.13*abs(b.cuff.v),h)
 }
}
const dressParts=new Set(['skirt','pleat','overdress','clasp'])
const bodyParts=new Set([...dressParts,'waist','waistBack','belt','beltBack','blouse','blouseSh','neck','neckBack','collar','time','timeSh','braidShade'])
const clothKeys=new Set(bodyParts)
// Share a waist seam across the tucked shirt, leather, back band and both
// layers of the skirt. Evaluate the watch at its loop to keep it rigid.
function waistPose(x,y,p){
 const w=smooth(815,1090,y)*(1-smooth(1200,1730,y))
 if(!w)return
 const tilt=arms.R.u-arms.L.u,open=(arms.R.u+arms.L.u)*.5
 const pull=clamp(fabrics.skirt.hips.a*balance.skirt*62,-2,2)
 p.x+=w*(tilt*2.7+pull-(x-1034)*.008*open)
 p.y+=w*(1.65*open+tilt*(x-1034)*.009)
}
function hemPose(k,x,y,p){
 bottomPose(y,p)
 // The base layer drives the lining; the cut front can slip along the
 // bias below the side clasp. The waist and attachment share zero slip.
 const w=smooth(1630,2345,y),s=smooth(827,1190,x)
 const f=fabrics.skirt,lag=balance.skirt*clamp((f.edge.a-f.base.a)*310,-10,10)
 const slip=k==='overdress'?s:k==='pleat'?.32:0
 p.x+=w*slip*lag
 p.y-=w*slip*(.26*abs(lag)+.08*lag)
}

const balance={left:0,right:0,skirt:0}
@@IDLE@@
function setWeights(){
 idleMotion.sample()
 for(const id of ['skirt','left','right']){
  const u=amp*gain[id]*values[id]
  balance[id]=u<=1?u:1+.96*Math.tanh((u-1)*.92)
 }
}
function swing(p,cx,cy,theta,pitch,weight=1){
 // Orthographic projection of a rigid panel rotating about its suspension point.
 const dx=p.x-cx,dy=p.y-cy
 const sn=sin(theta),cs=cos(theta),vertical=cos(pitch)*dy
 p.x+=weight*((cs-1)*dx-sn*vertical)
 p.y+=weight*(sn*dx+cs*vertical-dy)
}
// The trim, pleats, buckle and red cloth are sewn together on one mesh.
// Only distance down the dress contributes to the follow-through.
function bottomPose(y,p){
 const b=fabrics.skirt,a=balance.skirt
 if(y<=1162||!a)return
 const root=clamp(b.hips.a*a,-.028,.028)
 const angle=clamp(b.base.a*a,-.056,.056)
 const lag=clamp(b.edge.a*a,-.022,.022)
 const lift=clamp(b.lift.a*a,0,.16)
 swing(p,1018,2070,lag,0,smooth(2030,2380,y))
 swing(p,1018,1600,angle,lift,smooth(1650,2070,y))
 swing(p,1033,1145,root,0,smooth(1162,1480,y))
}

function clothPose(k,x,y,p){
 if(bodyParts.has(k)){
  if(dressParts.has(k))hemPose(k,x,y,p)
  if(k==='time'||k==='timeSh'){rotate(p,1009,1179,clockAngle);waistPose(1009,1179,p)}
  else {waistPose(x,y,p);if(k.startsWith('blouse'))shoulderSeam(x,y,p)}
 }
}

const arms={L:{side:1,sx:842,sy:823,ex:850,ey:1230,wx:951,wy:1492},R:{side:-1,sx:1230,sy:824,ex:1210,ey:1227,wx:1121,wy:1490}}
let cycle=false,clockArms=0,rate=1
for(const s of ['L','R'])Object.assign(arms[s],{u:0,target:0,v:0,fore:0,shoulder:0,hand:0})
@@GARMENT@@
function uiArm(){
 const p=arms.L.target,q=arms.R.target
 $('armsIn').setAttribute('aria-pressed',String(!cycle&&p===0&&q===0))
 $('armsOut').setAttribute('aria-pressed',String(!cycle&&p===1&&q===1))
 $('armsPlay').setAttribute('aria-pressed',String(cycle))
 for(let s of ['L','R']){
  const value=Math.round(100*(cycle?arms[s].u:arms[s].target))
  $('side'+s).value=value;$('val'+s).textContent=value+'%'
 }
}
function setArms(x){freeze(false);cycle=false;arms.L.target=arms.R.target=x;uiArm()}
function toggleArms(){setArms(arms.L.target+arms.R.target>=1?0:1)}
$('armsIn').onclick=()=>setArms(0);$('armsOut').onclick=()=>setArms(1)
$('armsPlay').onclick=()=>{
 freeze(false)
 cycle=!cycle
 if(cycle){clockArms=(arms.L.u+arms.R.u>1?0:garment.releaseAt)}
 else for(let s of ['L','R']){let a=arms[s];a.target=a.u;a.v=0}
 uiArm()
}
for(let s of ['L','R'])$('side'+s).oninput=e=>{
 freeze(false)
 cycle=false;arms[s].target=Number(e.target.value)/100
 uiArm()
}
for(const a of assets)if(a.type)clothKeys.add(a.key)
// A display filter for the two original sprites. Work on luminance along
// the existing ink, leaving the skin, highlights and alpha coverage alone.
function lipTone(a){
 const img=a.img,w=img.width,h=img.height,open=a.key==='speak'
 const surface=document.createElement('canvas')
 surface.width=w;surface.height=h
 const g=surface.getContext('2d',{willReadFrequently:true})
 g.drawImage(img,0,0)
 const pixels=g.getImageData(0,0,w,h),raw=pixels.data.slice(),out=pixels.data
 const tone=new Float32Array(w*h),fine=new Float32Array(w*h)
 for(let p=0;p<w*h;p++)tone[p]=max(0,226-raw[4*p+1])*raw[4*p+3]/255
 const line=p=>(tone[p-2]+4*tone[p-1]+6*tone[p]+4*tone[p+1]+tone[p+2])/16
 for(let i=3;i<h-3;i++)for(let j=2;j<w-2;j++){
  const p=i*w+j
  const here=line(p),band=(line(p-w)+line(p+w))*.5,far=(line(p-w*2)+line(p+w*2))*.5
  const local=here*.7+tone[p]*.18+band*.12
  const edge=max(0,local-.43*band-.57*far)
  const signal=smooth(2.8,7.4,local)
  // Limit corner contrast and keep the delicate reflected light under the lip.
  const gain=open?(.39*local+1.62*edge):(.26*local+.63*edge)
  fine[p]=signal*((open?23:17)*Math.tanh(gain/(open?20:21))+.49*(local-tone[p]))
 }
 a.img=surface
 let last=-1
 a.refreshInk=()=>{
  const level=settings.speech.ink
  if(last===level)return false
  last=level
  for(let p=0;p<w*h;p++){
   const t=level*.01*fine[p],i=p*4
   out[i]=raw[i]-.91*t;out[i+1]=raw[i+1]-t;out[i+2]=raw[i+2]-.82*t
  }
  g.putImageData(pixels,0,0)
  return true
 }
 a.refreshInk()
}
function prepareLipTone(){
 for(const a of assets)if(a.key==='rest'||a.key==='speak')lipTone(a)
}

const motion={};
class Spring{
 constructor(w,d){this.w=w;this.d=d;this.v=0;this.a=0}
 step(target,dt){
 let w=this.w;this.v+=dt*(w*w*(target-this.a)-2*this.d*w*this.v);this.a+=dt*this.v
 }
}
class Strand{
 constructor(name,mode,cx,top,end,parts,amount,lag,phase,stiffness,norm=1){
 Object.assign(this,{name,mode,cx,top,end,parts,amount,lag,phase,norm})
 this.len=(end-top)/parts;this.nodes=Array.from({length:parts},(_,i)=>new Spring(stiffness*(1-.24*i/parts),.55))
 this.rig=Array.from({length:parts+1},()=>({x:0,y:0,rot:0}));motion[name]=this
 }
 update(dt,t){
 let parent=0,root=this.rig[0];root.y=this.top;root.x=this.cx;root.rot=0;
 let scale=Math.min(2.15,amp*gain[this.mode]*values[this.mode])
 for(let i=0;i<this.parts;i++){
 let u=(i+1)/this.parts,p=this.nodes[i],a=this.rig[i],b=this.rig[i+1];
 let wake=t-u*this.lag,wind=breeze(wake,this.phase)
 let taper=.16+.91*Math.pow(u,.85)
 let value=-wind*this.amount*taper+.11*this.amount*sin(t*3.34-u*3.9+this.phase)
 if(i)value=mix(value,parent,.20)
 p.step(value,dt);parent=p.a;
 let angle=scale*clamp(p.a,-this.amount*1.75,this.amount*1.75)
 b.x=a.x-this.len*sin(angle);b.y=a.y+this.len*cos(angle);b.rot=angle
 }
 }
 map(x,y,pt){
 if(y<=this.top)return
 let s=Math.min((y-this.top)/this.len,this.parts),i=Math.min(Math.floor(s),this.parts-1),k=s-i;
 let a=this.rig[i],b=this.rig[i+1],d=(x-this.cx),r=mix(a.rot,b.rot,k)*this.norm,tail=max(0,y-this.end)
 pt.x=mix(a.x,b.x,k)+d*cos(r)-tail*sin(r);pt.y=mix(a.y,b.y,k)+d*sin(r)+tail*cos(r);
 }
}
function breeze(t,p=0){return .69*sin(t*1.78+p*.22)+.26*sin(2.71*t+.63+p)+.22*sin(1.12*t+p*.6+.91)+.095*sin(4.37*t+p*1.9)}
new Strand('flowL','hair',775,276,1296,12,.107,.91,.2,8,.14)
new Strand('flowR','hair',1265,269,1296,12,.105,.82,1.5,8.7,.14)
new Strand('back','hair',1020,296,1306,10,.055,.98,.8,7.2,.12)
new Strand('plaitL','plait',910,514,1148,13,.087,.52,2.1,10,.82)
new Strand('plaitR','plait',1163,514,1148,13,.084,.61,1.1,10.5,.82)
new Strand('frOuter','fringe',910,208,550,8,.123,.42,.65,11,.38)
new Strand('frL','fringe',930,213,465,7,.102,.34,1.21,12,.56)
new Strand('frR','fringe',1060,209,561,8,.094,.48,2.54,10.2,.32)
new Strand('frSide','fringe',1028,213,432,6,.101,.29,2.3,12,.6)
new Strand('frC','fringe',973,208,480,8,.117,.36,.15,11.4,.64)
new Strand('ribbonL','bow',1197,298,515,7,.205,.40,.2,9,.9)
new Strand('ribbonR','bow',1205,302,515,7,.249,.48,1.25,8.6,.94)
let badge=new Spring(5.9,.19),watch=new Spring(6.86,.145),bow=new Spring(9.4,.52)
const rigs=Object.values(motion)
function kick(x,y){
 let sx=baseX+(x-homeX-cam.x)/(cam.z*unit),sy=baseY+(y-homeY-cam.y)/(cam.z*unit)
 let force=(cx,cy)=>.68+.5*exp(-Math.hypot(sx-cx,sy-cy)/533),dir=sx<1021?-1:1;
 breezeImpulse(sx,sy,dir)
 for(let r of rigs){
 let f=force(r.cx,r.end)
 r.nodes.forEach((p,i)=>p.v=clamp(p.v+dir*f*(.23+.77*(i+1)/r.parts)*r.amount*p.w*1.8,-4,4))
 }
 badge.v=clamp(badge.v+dir*force(1031,820)*2.05,-3.2,3.2)
 watch.v=clamp(watch.v+dir*force(1009,1260)*2.65,-4.2,4.2)
 bow.v=clamp(bow.v+dir*force(1202,305)*1.3,-2,2)
}
function lips(t){
 const u=t%4.7;
 let open=0;
 for(let [beat,width,size] of [[.12,.17,.95],[.37,.14,.60],[.62,.22,1],[.88,.12,.46],[1.12,.18,.79],[1.5,.2,.9],[1.76,.16,.53],[2.26,.19,.99],[2.58,.18,.56],[2.8,.14,.92],[3.05,.22,.77],[3.42,.12,.52],[3.67,.18,.98],[3.96,.185,.81],[4.19,.16,.48]]){
 let k=abs(u-beat)/width;if(k<1)open=max(open,size*(.5+.5*cos(k*PI)))
 }
 return clamp(open*1.38,0,1)
}
function step(dt){
 time+=dt;animateParams(dt);clothStep(dt);armStep(dt);
 let damping=1-exp(-12*dt);
 amp+=damping*(amplitude-amp)
 for(let key in on)gain[key]+=damping*((on[key]?1:0)-gain[key])
 for(let r of rigs)r.update(dt,phase[r.mode])
 badge.step(.126*breeze(phase.badge-.31,1.23)+.036*sin(4.12*phase.badge),dt)
 watch.step(.157*breeze(phase.clock-.45,2.13)+.053*sin(phase.clock*4.78+1.7),dt)
 bow.step(.059*breeze(phase.bow,.96),dt)
 mouth+=((voice?lips(phase.speech-voiceStart):0)-mouth)*(1-exp(-dt*(voice?26:40)))
 if(!voice&&mouth<.001)mouth=0;
}
function rotate(pt,cx,cy,r){
 let x=pt.x-cx,y=pt.y-cy;pt.x=cx+x*cos(r)-y*sin(r);pt.y=cy+x*sin(r)+y*cos(r)
}
let lift=0,tagAngle=0,clockAngle=0,bowAngle=0
function pose(k,x,y,p){
 p.x=x;p.y=y
 if(clothKeys.has(k))clothPose(k,x,y,p)
 else if(k==='eyeL'||k==='eyeR'||k==='lashL'||k==='lashR'){
 const left=k.endsWith('L'),center=left?921:1105,d=clamp((x-center)/58,-1,1)
 const line=(left?486:475)-9*d*d-(left?1.8:2.6)*d
 if(k.startsWith('lash')){
 let mid=(left?459:446)-(left?4:3)*d+3*d*d
 p.y+=blink*(line-mid-(y-mid)*.22)
 }else p.y=mix(y,line,blink)
 }
 else if(motion[k])motion[k].map(x,y,p)
 else if(k==='tag'||k==='tagSh')rotate(p,1031,757,tagAngle)
 else if(k==='plaitLs'||k==='plaitRs')motion[k.slice(0,-1)].map(x,y,p)
 else if(k==='knot'){rotate(p,1201,303,bowAngle);p.y+=abs(x-1201)*bowAngle*.46}
 else if(k==='bowSh')rotate(p,1201,303,bowAngle*smooth(280,400,y)*1.6)
 else if(k==='backSh')motion.back.map(x,y,p)
 else if(k==='fshadow'){motion.frC.map(x,y,p);p.x=mix(x,p.x,.56);p.y=mix(y,p.y,.43)}
 p.y+=lift*(1-smooth(670,1590,y))
}
const point={x:0,y:0}
function mesh(a){
 if(a.type){garment.prepare(a);return}
 if(/^(waist|belt)/.test(a.key)){a.nx=20;a.ny=6}
 const {nx,ny}=a,ids=[];a.v=new Float32Array((nx+1)*(ny+1)*4)
 for(let j=0;j<=ny;j++)for(let i=0;i<=nx;i++){const p=j*(nx+1)+i; a.v[p*4+2]=i/nx;a.v[p*4+3]=j/ny; if(i<nx&&j<ny)ids.push(p,p+1,p+nx+1,p+nx+1,p+1,p+nx+2)}
 a.indices=new Uint16Array(ids)
}
function updateMesh(a){
 if(a.type){idleMotion.apply(a);return}
 const {x,y,w,h,v,key:k}=a
 if(a.source){const p=a.source.v;for(let j=0;j<v.length;j+=4){v[j]=p[j]+8;v[j+1]=p[j+1]+15}return}
 for(let j=0;j<v.length;j+=4){
  pose(k,x+w*v[j+2],y+h*v[j+3],point)
  v[j]=point.x;v[j+1]=point.y
 }
 idleMotion.apply(a)
 a.opacity=(k==='eyeL'||k==='eyeR')?1-smooth(.76,.97,blink):k==='rest'?Number(mouth<=.32):k==='speak'?Number(mouth>.32):1
}



const baseGarment=assets.find(o=>o.key==='skirt')
function garmentCast(key){return key.startsWith('cast_')}
function trimTile(d,X,Y,w,h,z,stride){
 const b=baseGarment.tile
 if(!b){d.fill(0);return}
 const mask=baseGarment.im.data,step=baseGarment.fb.width
 for(let j=0;j<h;j++){
  const y=Math.floor((Y-b.Y+j/z)*b.z)
  for(let i=0;i<w;i++){
   const p=4*(j*stride+i)+3
   if(!d[p])continue
   const x=Math.floor((X-b.X+i/z)*b.z)
   d[p]=x<0||y<0||x>=b.w||y>=b.h?0:d[p]*mask[4*(y*step+x)+3]/255
  }
 }
}

// Sample the real hemline in UV space just once. Each sample stores
// barycentric weights on its own source triangle, so the shadow follows
// the moving folds without dragging a baked-in shadow across a wrist.
function hems(a){
 const {img,w,h,nx,ny}=a
 const c=document.createElement('canvas');c.width=w;c.height=h
 const g=c.getContext('2d');g.drawImage(img,0,0)
 const rgba=g.getImageData(0,0,w,h).data,edge=[]
 for(let x=1;x<w;x+=2){
  let y=h-1
  while(y>0&&rgba[(y*w+x)*4+3]<140)y--
  if(!y)continue
  const u=x*nx/w,v=a.panel?y*a.panel.total/h-a.panel.first:y*ny/h,i=u|0,j=v|0,rx=u-i,ry=v-j
  if(v<0||j>=ny)continue
  let n=j*(nx+1)+i,d=rx+ry<=1?1:-1
  if(d<0)n+=nx+2
  edge.push({k:n*4,r:(n+d)*4,t:(n+d*(nx+1))*4,u:d>0?rx:1-rx,v:d>0?ry:1-ry})
 }
 return {source:a,edge,line:new Float32Array(1300),blur:new Float32Array(1300)}
}
function castEdge(h){
 const {source,edge,line,blur}=h,p=source.v
 line.fill(0)
 let lastX=0,lastY=0
 for(const b of edge){
  const f=1-b.u-b.v
  const x=Math.round(p[b.k]*f+p[b.r]*b.u+p[b.t]*b.v)-380
  const y=p[b.k+1]*f+p[b.r+1]*b.u+p[b.t+1]*b.v
  if(lastY&&abs(x-lastX)<28){
   const l=min(x,lastX),r=max(x,lastX)
   for(let k=l;k<=r;k++){
    const v=x===lastX?max(lastY,y):mix(lastY,y,(k-lastX)/(x-lastX))
    if(v>line[k])line[k]=v
   }
  }
  lastX=x;lastY=y
 }
 let sum=0,n=0
 for(let i=9;i<1291;i++){
  const enter=line[i+8],leave=line[i-9]
  if(enter){sum+=enter;n++}
  if(leave){sum-=leave;n--}
  blur[i]=n?sum/n:0
 }
}
let contacts=[]
function prepareContact(){
 const get=k=>assets.find(a=>a.key===k)
 for(let s of ['L','R'])for(const [from,to,amount,len] of [
   ['upper','frill',.26,50],['frill','drop',.29,51],['drop','palm',.46,56],['drop','forearm',.46,56]
 ]){
  const rec=get(to+s);rec.shade=new Float32Array(rec.v.length/4)
  contacts.push({h:hems(get(from+s)),rec,amount,len})
 }
}
function shadowPass(){
 for(const {h,rec,amount,len} of contacts){
  const {v,shade}=rec
  if(armView||liningView){shade.fill(0);continue}
  castEdge(h)
  for(let i=0;i<shade.length;i++){
   const p=i*4,x=Math.round(v[p])-384,y=v[p+1]
   let f=0
   for(let k=-9;k<=9;k+=9){
    const z=y-h.blur[x+k]
    if(z>-90&&z<len)f+=(k===0?.5:.25)*smooth(-90,-9,z)*(1-smooth(-7,len,z))
   }
   shade[i]=amount*f
  }
 }
}


function startGL(gl){
 function shader(type,str){
 let s=gl.createShader(type);gl.shaderSource(s,str);gl.compileShader(s)
 if(!gl.getShaderParameter(s,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(s));return s
 }
 let prog=gl.createProgram()
 let vertex=shader(gl.VERTEX_SHADER,`#version 300 es
 layout(location=0) in vec2 position;
 layout(location=2) in float occlusion;out float ambient;
 out vec2 world;
 layout(location=1) in vec2 uv;
 uniform vec4 project;
 out vec2 v;out vec2 garmentUV;
 void main(){world=position;ambient=occlusion;garmentUV=(position-vec2(466.,1094.))/vec2(1088.,1410.);v=uv;gl_Position=vec4(position*project.xy+project.zw,0.,1.);}`)
 let fragment=shader(gl.FRAGMENT_SHADER,`#version 300 es
 precision highp float;
 in vec2 v;
 uniform sampler2D tex;in vec2 garmentUV;uniform sampler2D baseGarment;uniform bool trimShadow;
 uniform float opacity;in float ambient;
 uniform bool silhouette; uniform float darkness;
 in vec2 world;
 uniform sampler2D shadow;
 uniform int kind;
 uniform float underHand;
 vec4 tap(vec2 q){return texture(shadow,vec2(q.x,1.-q.y));}
 vec4 finishFabric(vec4 c){
 if(c.a<.001)discard;
 if(kind==2||kind==3){c.rgb+=vec3(.113,.212,.192)*c.a*(1.-smoothstep(.16,.43,v.y));c*=smoothstep(.05,.176,v.y);}
if(kind==4){c.rgb*=vec3(1.)-vec3(.127,.235,.201)*smoothstep(.64,.89,v.y);}
if(kind>0&&world.y>703.&&world.y<1850.){
float wid=kind==1?9.:(kind==5?10.:(kind==6?8.:5.));vec2 q=(world-vec2(448.,698.)-(kind==1?vec2(4.,17.):(kind==5?vec2(1.,14.):vec2(3.,9.))))/1152.;
vec4 sh=tap(q)*.2;
for(int i=0;i<4;i++){float a=float(i)*1.570796;vec2 t=vec2(cos(a),sin(a))*wid/1152.;sh+=tap(q+t)*.115+tap(q+vec2(t.x+t.y,t.x-t.y)*1.2)*.085;}
if(kind==1)c.rgb*=vec3(1.)-vec3(.224,.30,.269)*sh.g;
if(kind==2&&world.y>1390.)c.rgb*=vec3(1.)-vec3(.123,.252,.226)*sh.r;
if(kind==6&&world.y<1390.)c.rgb*=vec3(1.)-vec3(.073,.149,.123)*sh.r;
if(kind>=2&&kind<=4)c.rgb*=vec3(1.)-vec3(.094,.23,.19)*sh.a;
if(kind==5)c.rgb*=vec3(1.)-vec3(.098,.212,.173)*sh.b;}

 if(kind==2)c.rgb*=underHand;
 return c;
 }
 out vec4 outColor;
 void main(){
 vec4 color=texture(tex,v);
 if(kind<0){outColor=color.aaaa;return;}
 if(kind>0)color=finishFabric(color);color.rgb*=vec3(1.)-vec3(.41,.81,.68)*ambient;if(trimShadow){color*=textureLod(baseGarment,garmentUV,1.8).a;}

 outColor=opacity*(silhouette?vec4(vec3(230.,223.,214.)/255.,1.)*color.a*darkness:color);
 }`)
 gl.attachShader(prog,vertex);gl.attachShader(prog,fragment);gl.linkProgram(prog)
 if(!gl.getProgramParameter(prog,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(prog))
 gl.useProgram(prog)

 const darkness=gl.getUniformLocation(prog,'darkness');const proj=gl.getUniformLocation(prog,'project'),op=gl.getUniformLocation(prog,'opacity'),flag=gl.getUniformLocation(prog,'silhouette')
 gl.clearColor(1,1,1,1);gl.enable(gl.BLEND);gl.blendFunc(gl.ONE,gl.ONE_MINUS_SRC_ALPHA)
 const anisotropy=gl.getExtension('EXT_texture_filter_anisotropic')
 gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL,true)
 for(let a of assets){
 a.tex=gl.createTexture();gl.bindTexture(gl.TEXTURE_2D,a.tex)
 gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE)
 gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR_MIPMAP_LINEAR)
 if(anisotropy&&a.skin)gl.texParameterf(gl.TEXTURE_2D,anisotropy.TEXTURE_MAX_ANISOTROPY_EXT,min(4,gl.getParameter(anisotropy.MAX_TEXTURE_MAX_ANISOTROPY_EXT)))
 gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,a.img);gl.generateMipmap(gl.TEXTURE_2D)
 a.vao=gl.createVertexArray();gl.bindVertexArray(a.vao)
 a.buf=gl.createBuffer();gl.bindBuffer(gl.ARRAY_BUFFER,a.buf);gl.bufferData(gl.ARRAY_BUFFER,a.v.byteLength,gl.DYNAMIC_DRAW)
 gl.enableVertexAttribArray(0);gl.vertexAttribPointer(0,2,gl.FLOAT,false,16,0)
 gl.enableVertexAttribArray(1);gl.vertexAttribPointer(1,2,gl.FLOAT,false,16,8)

 if(a.shade){
  a.shadeBuf=gl.createBuffer();gl.bindBuffer(gl.ARRAY_BUFFER,a.shadeBuf)
  gl.bufferData(gl.ARRAY_BUFFER,a.shade.byteLength,gl.DYNAMIC_DRAW)
  gl.enableVertexAttribArray(2);gl.vertexAttribPointer(2,1,gl.FLOAT,false,4,0)
 }
 a.index=gl.createBuffer();gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER,a.index);gl.bufferData(gl.ELEMENT_ARRAY_BUFFER,a.indices,gl.STATIC_DRAW)
 }
 gl.bindVertexArray(null)
 const trim=gl.getUniformLocation(prog,'trimShadow')
 gl.uniform1i(gl.getUniformLocation(prog,'baseGarment'),1)
 gl.activeTexture(gl.TEXTURE1);gl.bindTexture(gl.TEXTURE_2D,baseGarment.tex);gl.activeTexture(gl.TEXTURE0)
 const kind=gl.getUniformLocation(prog,'kind'),under=gl.getUniformLocation(prog,'underHand')
 gl.uniform1i(gl.getUniformLocation(prog,'shadow'),2)
 const target=gl.createFramebuffer(),atlas=gl.createTexture()
 gl.activeTexture(gl.TEXTURE2);gl.bindTexture(gl.TEXTURE_2D,atlas)
 gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,480,480,0,gl.RGBA,gl.UNSIGNED_BYTE,null)
 for(const key of [gl.TEXTURE_MIN_FILTER,gl.TEXTURE_MAG_FILTER])gl.texParameteri(gl.TEXTURE_2D,key,gl.LINEAR)
 for(const key of [gl.TEXTURE_WRAP_S,gl.TEXTURE_WRAP_T])gl.texParameteri(gl.TEXTURE_2D,key,gl.CLAMP_TO_EDGE)
 gl.bindFramebuffer(gl.FRAMEBUFFER,target)
 gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,atlas,0)
 gl.bindFramebuffer(gl.FRAMEBUFFER,null);gl.activeTexture(gl.TEXTURE0)
 const bodyShade=new Set(['skirt','pleat','overdress','clasp','belt','waist','blouse','time','timeSh','blouseSh','braidShade'])
 for(let a of assets){
  const t=a.type
  a.lighting=bodyShade.has(a.key)?1:t==='hand'?(a.s===-1?2:3):t==='fore'?4:['cuff','back','frillBack'].includes(t)?5:t==='frill'?6:0
 }
 return (x,y,k)=>{
 gl.viewport(0,0,canvas.width,canvas.height);gl.clear(gl.COLOR_BUFFER_BIT)
 for(let a of assets){
 if(a.opacity<.002)continue;
 if(a.refreshInk&&a.refreshInk()){
  gl.bindTexture(gl.TEXTURE_2D,a.tex)
  gl.texSubImage2D(gl.TEXTURE_2D,0,0,0,gl.RGBA,gl.UNSIGNED_BYTE,a.img)
  gl.generateMipmap(gl.TEXTURE_2D)
 }
 if(a.shade){gl.bindBuffer(gl.ARRAY_BUFFER,a.shadeBuf);gl.bufferSubData(gl.ARRAY_BUFFER,0,a.shade)}
 gl.bindBuffer(gl.ARRAY_BUFFER,a.buf);gl.bufferSubData(gl.ARRAY_BUFFER,0,a.v)

 }
 gl.activeTexture(gl.TEXTURE2);gl.bindTexture(gl.TEXTURE_2D,null);gl.activeTexture(gl.TEXTURE0)
 gl.bindFramebuffer(gl.FRAMEBUFFER,target);gl.viewport(0,0,480,480)
 gl.clearColor(0,0,0,0);gl.clear(gl.COLOR_BUFFER_BIT)
 gl.uniform4f(proj,2/1152,-2/1152,-1-896/1152,1+1396/1152)
 gl.uniform1i(kind,-1)
 for(const a of (armView?armLayers:liningView?reverseLayers:assets)){
  if(!a.s)continue
  const t=a.type
  gl.colorMask((t==='hand'&&a.s===1)||t==='top',true,t==='frill'||t==='top',t==='cuff')
  gl.bindVertexArray(a.vao);gl.bindTexture(gl.TEXTURE_2D,a.tex)
  gl.drawElements(gl.TRIANGLES,a.indices.length,gl.UNSIGNED_SHORT,0)
 }
 gl.colorMask(true,true,true,true)
 gl.bindFramebuffer(gl.FRAMEBUFFER,null);gl.viewport(0,0,canvas.width,canvas.height)
 gl.clearColor(1,1,1,1)
 gl.activeTexture(gl.TEXTURE2);gl.bindTexture(gl.TEXTURE_2D,atlas);gl.activeTexture(gl.TEXTURE0)
 gl.uniform1f(under,1-.032*(1-arms.R.u))
 // Render the same articulated meshes with the source PSD's shadow tint and offset.
 for(let pass=on.shade?1:0;pass>=0;pass--){
 gl.uniform1i(flag,pass);gl.uniform1f(darkness,settings.shade.alpha/100)
 gl.uniform4f(proj,k*2/W,-k*2/H,(x+pass*settings.shade.dx*k)*2/W-1,1-(y+pass*settings.shade.dy*k)*2/H)
 let op0=-1;
 for(let a of (armView?armLayers:liningView?reverseLayers:assets)){
 if(a.opacity<.002)continue
 if(a.opacity!==op0){gl.uniform1f(op,a.opacity);op0=a.opacity}

 gl.uniform1i(kind,a.lighting);gl.uniform1i(trim,garmentCast(a.key)?1:0);gl.bindVertexArray(a.vao);gl.bindTexture(gl.TEXTURE_2D,a.tex)
 gl.drawElements(gl.TRIANGLES,a.indices.length,gl.UNSIGNED_SHORT,0)
 }
 }
 }
}
// Rasterise only the moving cloth in software, using exactly the same triangle
// positions and UVs when WebGL is unavailable. Reuse the result for its shadow.
function rasterCloth(a,t,k,l,x,y,dx,dy){
 const v=a.v,indices=a.indices
 let l0=Infinity,t0=Infinity,r0=-Infinity,b0=-Infinity
 for(let j=0;j<v.length;j+=4){
  let xx=v[j]*k,yy=v[j+1]*l
  l0=min(l0,xx);r0=max(r0,xx);t0=min(t0,yy);b0=max(b0,yy)
 }
 const sx=on.shade?settings.shade.dx*k:0,sy=on.shade?settings.shade.dy*l:0
 const x0=x*dx-sx,y0=y*dy-sy
 let X=Math.floor(max(l0,-x0-max(0,sx)-2)),Y=Math.floor(max(t0,-y0-max(0,sy)-2))
 let dw=Math.ceil(min(r0,canvas.width-x0-min(0,sx)+2))-X,dh=Math.ceil(min(b0,canvas.height-y0-min(0,sy)+2))-Y
 if(dw<1||dh<1)return null
 let z=min(1,Math.sqrt(600000/(dw*dh))),w=Math.ceil(dw*z),h=Math.ceil(dh*z)
 if(!a.fb){a.fb=document.createElement('canvas');a.gc=a.fb.getContext('2d')}
 let g=a.gc
 if(a.fb.width<w||a.fb.height<h||a.fb.width*a.fb.height>4*w*h+64000){
  a.fb.width=w+28;a.fb.height=h+28;a.im=g.createImageData(a.fb.width,a.fb.height)
 }
 if(!a.im)a.im=g.createImageData(a.fb.width,a.fb.height)
 const out=a.im.data,sw=t.width,sh=t.height,stride=a.fb.width
 if(a.chosen!==t){
  let q=document.createElement('canvas');q.width=sw;q.height=sh
  const gg=q.getContext('2d');gg.drawImage(t,0,0);a.rgba=gg.getImageData(0,0,sw,sh).data;a.chosen=t
 }
 let src=a.rgba
 out.fill(0)
 for(let j=0;j<indices.length;j+=3){
  const j0=indices[j]*4,j1=indices[j+1]*4,j2=indices[j+2]*4
  let xa=(v[j0]*k-X)*z-.5,ya=(v[j0+1]*l-Y)*z-.5
  let xb=(v[j1]*k-X)*z-.5,yb=(v[j1+1]*l-Y)*z-.5
  let xc=(v[j2]*k-X)*z-.5,yc=(v[j2+1]*l-Y)*z-.5
  const det=(xb-xa)*(yc-ya)-(xc-xa)*(yb-ya)
  if(det<.0001)continue
  const du=(yc-ya)/det,dv=(ya-yb)/det,eu=(xa-xc)/det,ev=(xb-xa)/det
  const u0=v[j0+2]*sw-.5,v0=v[j0+3]*sh-.5,u1=(v[j1+2]-v[j0+2])*sw,v1=(v[j1+3]-v[j0+3])*sh,u2=(v[j2+2]-v[j0+2])*sw,v2=(v[j2+3]-v[j0+3])*sh
  let left=max(0,Math.ceil(min(xa,xb,xc))),right=min(w-1,Math.floor(max(xa,xb,xc)))
  let top=max(0,Math.ceil(min(ya,yb,yc))),bottom=min(h-1,Math.floor(max(ya,yb,yc)))
  for(let r=top;r<=bottom;r++){
   let m=du*(left-xa)+eu*(r-ya),n=dv*(left-xa)+ev*(r-ya)
   for(let col=left;col<=right;col++,m+=du,n+=dv){
    if(m<-.00001||n<-.00001||m+n>1.00001)continue
    let u=clamp(u0+m*u1+n*u2,0,sw-1.001),v_=clamp(v0+m*v1+n*v2,0,sh-1.001)
    let ix=u|0,iy=v_|0,jj=4*(iy*sw+ix),kk=jj+4*sw,o=4*(r*stride+col)
    let a0=u-ix,b=v_-iy
    let q0=(1-a0)*(1-b),q1=a0*(1-b),q2=(1-a0)*b,q3=a0*b
    let alpha=q0*src[jj+3]+q1*src[jj+7]+q2*src[kk+3]+q3*src[kk+7]
    if(alpha<.5)continue
    if(alpha<254.99){
     q0*=src[jj+3]/alpha;q1*=src[jj+7]/alpha;q2*=src[kk+3]/alpha;q3*=src[kk+7]/alpha
    }
    out[o+3]=alpha
    for(let c=0;c<3;c++)out[o+c]=q0*src[jj+c]+q1*src[jj+4+c]+q2*src[kk+c]+q3*src[kk+4+c]
    if(a.shade){const f=(1-m-n)*a.shade[j0>>2]+m*a.shade[j1>>2]+n*a.shade[j2>>2];out[o]*=1-.41*f;out[o+1]*=1-.81*f;out[o+2]*=1-.68*f}
   }
  }
 }
 if(garmentCast(a.key))trimTile(out,X,Y,w,h,z,stride)
 g.putImageData(a.im,0,0,0,0,w,h)
 return {X,Y,w,h,z}
}

function start2D(){
 const c=canvas.getContext('2d',{alpha:true})
 for(let a of assets){
 a.mip=[a.img]
 if(a.refreshInk||a.w<80)continue;
 while(a.mip.at(-1).width>60&&a.mip.length<4){
 const prev=a.mip.at(-1),small=document.createElement('canvas')
 small.width=Math.ceil(prev.width/2);small.height=Math.ceil(prev.height/2);
 small.getContext('2d').drawImage(prev,0,0,small.width,small.height);a.mip.push(small)
 }
 }
 return (cx,cy,s)=>{
 shadowPass();let dx=canvas.width/W,dy=canvas.height/H,k=s*dx,l=s*dy
 c.setTransform(1,0,0,1,0,0);c.globalAlpha=1;c.clearRect(0,0,canvas.width,canvas.height)
 for(let pass=on.shade?1:0;pass>=0;pass--){
 let x=cx+pass*settings.shade.dx*s,y=cy+pass*settings.shade.dy*s

 c.imageSmoothingEnabled=true;c.imageSmoothingQuality='low'
 for(let a of (armView?armLayers:liningView?reverseLayers:assets)){
 if(a.opacity<.002)continue;
 if(a.refreshInk)a.refreshInk()
 if(!clothKeys.has(a.key)&&((a.x-200)*s+x>W||(a.x+a.w+200)*s+x<0||(a.y-100)*s+y>H||(a.y+a.h+100)*s+y<0))continue
 let {w,h,v,nx,ny}=a,t=a.mip[clamp(Math.floor(Math.log2(1/k)+.25),0,a.mip.length-1)]
 let step=(nx+1)*4,rh=h/ny,sh=t.height/ny;
 c.globalAlpha=a.opacity
 if(clothKeys.has(a.key)){
  if(pass===Number(!!on.shade))a.tile=rasterCloth(a,t,k,l,x,y,dx,dy)
  if(a.tile){
   const {X,Y,w,h,z}=a.tile
   c.setTransform(1,0,0,1,0,0);c.drawImage(a.fb,0,0,w,h,X+x*dx,Y+y*dy,w/z,h/z)
  }
  continue
 }
 if((a.key==='lashL'||a.key==='lashR')&&blink>.001){
  for(let ix=0;ix<nx;ix++){
   let j=ix*4
   let l0=(v[j]+x/s)*k,l1=(v[j+4]+x/s)*k,dy0=(v[j+1]+y/s)*l
   let stretch=(v[j+step+1]-v[j+1])/h*l
   let slope=(v[j+5]-v[j+1])*l/(w/nx)
   c.save();c.setTransform(1,0,0,1,0,0);c.beginPath();c.rect(Math.round(l0),0,Math.round(l1)-Math.round(l0),canvas.height);c.clip()
   c.setTransform(k,slope,0,stretch,l0,dy0);c.drawImage(t,-ix*w/nx,0,w,h);c.restore()
  }
  continue
 }
 for(let j=0;j<ny;j++){
 let p=j*step,r=p+nx*4,q=p+step,b=r+step
 let xx=(v[r]-v[p]+v[b]-v[q])/(w*2),yx=(v[r+1]-v[p+1]+v[b+1]-v[q+1])/(w*2)
 let xy=(v[q]-v[p]+v[b]-v[r])/(rh*2),yy=(v[q+1]-v[p+1]+v[b+1]-v[r+1])/(rh*2)
 let ox=(v[p]+v[r]-w*xx)*.5,oy=(v[p+1]+v[r+1]-w*yx)*.5
 if(ny===1){
 c.setTransform(k*xx,l*yx,k*xy,l*yy,k*ox+x*dx,l*oy+y*dy)
 c.drawImage(t,0,0,w,h)
 }else{
 // Snap only shared strip boundaries in the software renderer. Adjacent semi-transparent layers must not darken seams.
 const topY=(v[p+1]+v[r+1])*.5*l+y*dy,btmY=(v[q+1]+v[b+1])*.5*l+y*dy
 const top=Math.round(topY),bottom=Math.round(btmY)
 if(bottom<=top)continue
 let u0=(v[p]+v[r])*.5-w*xx*.5
 c.setTransform(1,0,0,1,0,0);c.save()
 c.beginPath();c.rect(0,top,canvas.width,bottom-top);c.clip()
 c.setTransform(k*xx,0,k*xy,l*yy,k*u0+x*dx,topY)
 const pad=1.1/(l*yy),pad1=j>0?pad:0,pad2=j+1<ny?pad:0
 c.drawImage(t,0,j*sh-pad1*t.height/h,t.width,sh+(pad1+pad2)*t.height/h,0,-pad1,w,rh+pad1+pad2)
 c.restore()
 }
 }
 }
 if(pass){
 c.setTransform(1,0,0,1,0,0);c.globalAlpha=1;c.globalCompositeOperation='source-in';c.globalAlpha=settings.shade.alpha/100;c.fillStyle='#e6dfd6';c.fillRect(0,0,canvas.width,canvas.height);
 c.globalAlpha=1;c.globalCompositeOperation='source-over'
 }
 }
 c.setTransform(1,0,0,1,0,0);c.globalAlpha=1;c.globalCompositeOperation='destination-over';c.fillStyle='#fff';c.fillRect(0,0,canvas.width,canvas.height);c.globalCompositeOperation='source-over'
 }
}
// Shadows use the animated geometry, including the fingers. A soft
// material-space alpha map is made once and clipped to the moving skirt.
function prepareCast(){
 const cast=[]
 for(const source of assets){
  const {key,w,h,x,y,nx,ny,indices}=source
  if(!/^(upper|palm|inside|frill)[LR]$/.test(key))continue
  const hand=key.startsWith('palm')
  const img=document.createElement('canvas')
  img.width=w;img.height=h
  const g=img.getContext('2d'),r=hand?10:12
  g.filter='blur('+r+'px)';g.drawImage(source.img,0,0);g.filter='none'
  g.globalCompositeOperation='source-in'
  g.fillStyle=hand?'rgba(57,6,27,.39)':'rgba(61,7,26,.32)'
  g.fillRect(0,0,w,h)
  // The wrist cutouts end just past the fingertip. Fade the penumbra
  // over the padded border instead of clipping it against a rectangle.
  g.globalCompositeOperation='destination-in'
  for(const q of [g.createLinearGradient(0,0,w,0),g.createLinearGradient(0,0,0,h)]){
   q.addColorStop(0,'transparent');q.addColorStop(.055,'black')
   q.addColorStop(.945,'black');q.addColorStop(1,'transparent')
   g.fillStyle=q;g.fillRect(0,0,w,h)
  }
  const a={key:'cast_'+key,w,h,x,y,nx,ny,indices,img,source,v:source.v.slice(),opacity:1}
  clothKeys.add(a.key);cast.push(a)
 }
 assets.splice(assets.indexOf(baseGarment)+4,0,...cast)
}

// Build permanent reverse surfaces once, before either renderer uploads
// materials. Use the unbroken weave of the original inside folds under
// the painted turnbacks. No pose, animation time or target is used here.

function finishPatterns(){
 const find=k=>assets.find(a=>a.key===k)
 function surface(a,fn){
  const c=document.createElement('canvas')
  c.width=a.w;c.height=a.h
  const g=c.getContext('2d');g.imageSmoothingQuality='high'
  fn(g,a.img);a.img=c
 }
 function fillStrip(g,source,x0,y0,w0,h0,rows,color){
  for(let i=1;i<rows.length;i++){
   const [y0a,l0,r0]=rows[i-1],[y1a,l1,r1]=rows[i]
   for(let y=y0a;y<y1a;y++){
    const f=(y-y0a)/(y1a-y0a)
    const edge=(k,p,q)=>{
     const prev=rows[max(0,i-2)],next=rows[min(rows.length-1,i+1)]
     const a=(q-prev[k])*(y1a-y0a)/(y1a-prev[0]),b=(next[k]-p)*(y1a-y0a)/(next[0]-y0a)
     return mix(p,q,f*f*(3-2*f))+f*(1-f)*((1-f)*a-f*b)
    }
    const l=edge(1,l0,l1),r=edge(2,r0,r1)
    const v=(y-rows[0][0])/(rows.at(-1)[0]-rows[0][0])
    const offset=sin(v*4.7)*2.2+v*2
    g.drawImage(source,x0+offset,y0+h0*v,w0,1.5,l-1,y,r-l+2,1)
   }
  }
  // Supersample the continuous outline, retaining the shaded textile inside.
  const path=new Path2D()
  for(const k of [1,2]){
   const seq=k===1?rows:rows.slice().reverse()
   path.lineTo(seq[0][k],seq[0][0])
   for(let i=1;i<seq.length;i++){
    const a=seq[i-1],b=seq[i],p=seq[max(0,i-2)],q=seq[min(i+1,seq.length-1)]
    const d=(b[0]-a[0])/3
    path.bezierCurveTo(a[k]+d*(b[k]-p[k])/(b[0]-p[0]),a[0]+d,b[k]-d*(q[k]-a[k])/(q[0]-a[0]),b[0]-d,b[k],b[0])
   }
  }
  path.closePath();g.globalCompositeOperation='destination-in';g.fillStyle='black';g.fill(path)
  const tone=g.createLinearGradient(0,rows[0][0],0,rows.at(-1)[0])
  for(let i=0;i<color.length;i++)tone.addColorStop(i/(color.length-1),color[i])
  g.globalCompositeOperation='source-atop';g.fillStyle=tone;g.fillRect(0,0,g.canvas.width,g.canvas.height)
  g.globalCompositeOperation='source-over'
 }
 // The cut bias edge has a light matte from the source artwork.
 // Use its luminance for the narrow return, lit below the front fold.
 surface(find('overdress'),(g,src)=>{
  g.drawImage(src,0,0)
  const im=g.getImageData(0,0,src.width,src.height),d=im.data
  for(let j=4*430*src.width;j<d.length;j+=4){
   if(!d[j+3]||d[j+1]<104)continue
   const w=smooth(104,178,d[j+1]),v=d[j+2]/255
   d[j]=mix(d[j],82+v*19,w);d[j+1]=mix(d[j+1],15+v*9,w);d[j+2]=mix(d[j+2],31+v*15,w)
  }
  g.putImageData(im,0,0)
 })
 // A back yoke links the standing collar and the tucked shirt. Use the
 // unobstructed cloth from the sides of the placket, without the buttons.
 const shirt=find('blouse')
 const back={key:'blouseBack',x:shirt.x,y:618,w:shirt.w,h:512,nx:18,ny:23}
 bodyParts.add(back.key);clothKeys.add(back.key);mesh(back)
 surface(back,g=>{
  const rows=[[3,143,239],[42,138,241],[79,130,248],[124,50,330],[224,23,355],[276,25,353],[346,71,307],[412,69,309],[480,48,330],[511,45,333]]
  // Bias-cut facing, softly darkened around the neck seam.
  const m=document.createElement('canvas');m.width=204;m.height=272
  const c=m.getContext('2d')
  c.drawImage(shirt.img,72,73,100,270,0,0,102,272)
  c.drawImage(shirt.img,209,73,100,270,102,0,102,272)
  fillStrip(g,m,5,2,192,264,rows,['#6b263a7a','#a94f654d','#77283d58','#77283d78'])
  g.strokeStyle='#ffe6de77';g.lineWidth=2.3
  g.beginPath();g.moveTo(120,87);g.quadraticCurveTo(188,130,259,87);g.stroke()
 })
 assets.splice(assets.indexOf(find('waistBack')),0,back)
 // The inspector draws inside-out, so the tucked shirt and overskirt
 // cannot obscure the back band. The same buffers animate in both views.
 reverseLayers=[...reverseParts].map(find)


 // The rear belt is plain leather all the way around, even under the
 // buckle. Preserve its original curved lip behind the tucked blouse.
 for(const k of ['beltBack','waistBack']){
  const band=find(k),belt=k==='beltBack'
  surface(band,(g,lip)=>{
   const w=band.w,h=band.h
   g.beginPath();g.moveTo(4,7)
   g.bezierCurveTo(26,-2,w-26,-2,w-4,7)
   g.quadraticCurveTo(w,h/2,w-5,h-13)
   g.bezierCurveTo(w-60,h-2,60,h-2,5,h-13)
   g.quadraticCurveTo(0,h/2,4,7);g.closePath()
   const shade=g.createLinearGradient(0,1,0,h)
   shade.addColorStop(0,belt?'#683f37':'#812039')
   shade.addColorStop(.15,belt?'#412121':'#621329')
   shade.addColorStop(.8,belt?'#53302e':'#772035')
   shade.addColorStop(1,belt?'#2f141b':'#501123')
   g.fillStyle=shade;g.fill()
   if(!belt)g.drawImage(lip,0,0)
   else{
    // Wrap the leather grain continuously around the back. The centre
    // of the source lip is missing where the front buckle was masked.
    g.save();g.clip();g.globalAlpha=.22
    const leather=find('belt').img
    for(let i=0;i<w;i+=31)g.drawImage(leather,10,20,31,39,i,0,31,h)
    g.restore()
    for(const [dy,color] of [[0,'#32181bec'],[1.4,'#aa796848']]){
     for(const y of [8,h-15]){
      g.beginPath();g.moveTo(6,y+dy)
      g.bezierCurveTo(64,y+dy+(y<15?-6:8),w-64,y+dy+(y<15?-6:8),w-6,y+dy)
      g.lineWidth=1.3;g.strokeStyle=color;g.stroke()
     }
    }
    g.save();g.globalAlpha=.72;g.drawImage(lip,0,0,w,6,0,0,w,6);g.restore()
   }
  })
 }
}


let render,last=0,frameID=0,lastZoom=0
function frame(now){
 let dt=last?clamp((now-last)*.001,0,.06):1/60;last=now;
 let count=max(1,Math.ceil(dt*120-1e-6))
 if(!paused)for(let n=0;n<count;n++)step(dt/count)
 if(cycle)uiArm();let follow=1-exp(-dt*(pointers.size?35:18))
 for(let prop in cam)cam[prop]=Math.abs(cam[prop]-goal[prop])<.0001?goal[prop]:mix(cam[prop],goal[prop],follow)
 let z=Math.round(cam.z*100)
 if(lastZoom!==z){lastZoom=z;$('zoomVal').textContent=z+'%'}
 lift=-2.9*amp*gain.breath*values.breath*sin(phase.breath*1.64)
 tagAngle=clamp(badge.a*gain.badge*values.badge*amp,-.47,.47)
 clockAngle=clamp(watch.a*gain.clock*values.clock*amp,-.59,.59)
 bowAngle=clamp(bow.a*gain.bow*values.bow*amp,-.19,.19)
 setWeights();garment.renderMesh();for(const a of assets)if(!a.source)updateMesh(a);for(const a of assets)if(a.source)updateMesh(a)
 let k=unit*cam.z,dx=homeX+cam.x-baseX*k,dy=homeY+cam.y-baseY*k;render(dx,dy,k);drawNet(dx,dy,k)
 frameID=requestAnimationFrame(frame)
}
async function init(){
 await Promise.all(assets.map(a=>new Promise((resolve,reject)=>{
 mesh(a);a.img=new Image();a.img.onload=()=>resolve();a.img.onerror=()=>reject(Error('图层载入失败 '+a.key));a.img.src=a.src;delete a.src
 })))
 finishPatterns()
 armLayers=assets.filter(a=>a.type?['arm','fore','hand','lining'].includes(a.type):!(/^(tag|blouseSh|braidShade)/.test(a.key)))
 prepareLipTone()
 let gl=canvas.getContext('webgl2',{alpha:false,antialias:true,depth:false,stencil:false,powerPreference:'low-power'})
 if(gl){
 render=startGL(gl)
 canvas.addEventListener('webglcontextlost',e=>{e.preventDefault();cancelAnimationFrame(frameID)})
 canvas.addEventListener('webglcontextrestored',()=>{render=startGL(gl);last=0;frameID=requestAnimationFrame(frame)})
 }else {prepareCast();prepareContact();render=start2D()}
 resetArms();for(let i=0;i<148;i++)step(.01)
 frame(performance.now());document.body.classList.add('ready')
}
document.addEventListener('visibilitychange',()=>{last=0;if(document.hidden){pointers.clear();canvas.classList.remove('panning')}})
init().catch(err=>{console.error(err);$('loading').querySelector('span').textContent='角色载入失败，请用新版 Chrome 或 Edge 打开此文件。'})
