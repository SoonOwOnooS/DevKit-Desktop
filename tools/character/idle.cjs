'use strict'
const {sm:smooth,mix}=require('../bones/fold.cjs')
const {sin,abs}=Math
module.exports=function createIdle(){
const dressParts=new Set(['skirt','pleat','overdress','clasp']),settings={idle:{loose:100}},gain={idle:1,breath:1},values={idle:1,breath:1},arms={L:{},R:{}},phase={};let amp=1
// A planted stance in PSD pixels. Compute one kinematic chain per frame.
// Hair, wrist contacts, shadow passes and lining use the same anchors.
const idleMotion=(()=>{
 const cx=1033,hip=1150,shoulder=826,neck=614
 const faceKeys=new Set('face speak rest eyeL eyeR lashL lashR cap fshadow frR frL bowSh rootSh hat ribbonR ribbonL knot brows frC frOuter frSide'.split(' '))
 const hairKeys=new Set('back flowL flowR backSh plaitL plaitR plaitLs plaitRs'.split(' '))
 const sides=[{},{}]
 let power=0,dx=0,dy=0,roll=0,head=0,headX=0,shoulderX=0,drift=0
 let handX=0,handY=0,handRoll=0,hairLag=0
 const weight=t=>.76*sin(t*.91+.29*sin(.41*t))+.19*sin(1.47*t+.73)+.14*sin(.48*t-1.3)
 function sample(){
  const o=settings.idle,t=phase.idle
  power=amp*gain.idle*values.idle
  power=power<=1?power:1+.64*Math.tanh((power-1)/.64)
  if(power<1e-5){power=0;return}
  const w=weight(t),trailing=weight(t-.28),b=sin(phase.breath*1.64)*gain.breath*values.breath
  dx=power*10.8*w
  dy=power*(1.15*(w*w-.28)+.56*sin(1.58*t+.38))
  roll=power*(.009*weight(t-.13)+.0022*sin(t*1.29+.21))
  shoulderX=dx+(hip-shoulder)*roll
  headX=dx+(hip-neck)*roll
  head=power*(.0046*weight(t-.36)+.0031*sin(1.19*t+.12))
  hairLag=power*(trailing-w)*10
  drift=power*(weight(t-.43)-w)*7
  handX=power*(11.2*weight(t-.26)+1.5*sin(1.18*t-.22))
  handRoll=.43*roll
  handY=dy+power*(.85*b+.45*sin(1.12*t+1.4))
  for(let j=0;j<2;j++){
   const sign=j?1:-1,s=sides[j],open=j?arms.R.u:arms.L.u
   s.x=j?1222:853
   s.dy=dy+(s.x-cx)*roll
   s.open=smooth(0,1,open)
   // Pendulum lag follows lateral weight transfer. Breathing opens
   // the relaxed elbows slightly. Both wrists share a frame at contact.
   const lag=weight(t-(j?.35:.30))-w
   s.roll=power*o.loose*.01*(.020*lag+.0037*sin(1.51*t+sign*.72)+sign*(.0028*b+.002*sin(.77*t+.5)))
  }
 }
 function apply(a){
  if(!power||a.key==='legs')return
  const {key:k,type,s,v}=a
  const face=faceKeys.has(k),hair=hairKeys.has(k),cape=type==='cape'||type==='lining'
  const limb=type&&!cape,skirt=dressParts.has(k)
  const side=s===1?sides[0]:sides[1]
  for(let j=0;j<v.length;j+=4){
   const x=v[j],y=v[j+1],u=x-cx
   let tx=dx+(hip-y)*roll,ty=dy+u*roll
   if(face||hair){
    tx=headX+(neck-y)*head;ty=dy+u*head
    if(hair){
     const tail=smooth(505,1230,y)
     tx=mix(tx,headX+hairLag,tail)
     ty=mix(ty,dy+u*roll,tail*.46)
    }
   }else if(skirt){
    const h=smooth(hip,2410,y)
    tx=dx*(1-.91*h)+drift*h+(hip-y)*roll*(1-smooth(hip,1590,y))
    ty*=1-h
   }else if(limb||cape){
    const r=cape?(u<0?sides[0]:sides[1]):side
    const attach=smooth(shoulder-42,shoulder+100,y)
    const grip=smooth(1030,1410,y)*(1-r.open)
    const ax=shoulderX-(y-shoulder)*r.roll
    const ay=r.dy+(x-r.x)*r.roll
    const wx=handX-(y-1580)*handRoll,wy=handY+u*handRoll
    const influence=cape?.69*attach*smooth(144,329,abs(u)):attach
    tx=mix(tx,mix(ax,wx,grip),influence)
    ty=mix(ty,mix(ay,wy,grip),influence)
   }
   v[j]=x+tx;v[j+1]=y+ty
  }
 }
 return {sample,apply}
})()


return function(time,p,parts,options){
 const o=options||{enabled:1,speed:100,amount:100,loose:100,breath:100}
 values.idle=o.enabled*o.amount/100
 values.breath=o.breath/100
 settings.idle.loose=o.loose
 phase.idle=phase.breath=time*o.speed/100;arms.L.u=arms.R.u=1-p;idleMotion.sample();for(const m of parts)idleMotion.apply({key:m.key,type:m.dynamic?m.type:null,s:m.s,v:m.pos})}
}
