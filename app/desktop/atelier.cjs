'use strict'
const fs=require('fs'),path=require('path'),{createCanvas}=require('@napi-rs/canvas')
const dir=path.join(__dirname,'design')
const save=(k,c)=>fs.writeFileSync(path.join(dir,k+'.png'),c.toBuffer('image/png'))
const tau=2*Math.PI
function ramp(g,a,b,x,y,...ink){const t=g.createLinearGradient(a,b,x,y);ink.forEach((c,i)=>t.addColorStop(i/(ink.length-1),c));return t}
function flower(g,x,y,r,a){
 g.save();g.translate(x,y);g.scale(r,r);g.rotate(a)
 for(let i=0;i<6;i++){
   g.rotate(tau/6);g.beginPath();g.moveTo(0,0);g.bezierCurveTo(-.44,-.37,-.19,-.75,0,-1);g.bezierCurveTo(.14,-.72,.38,-.58,0,0)
   g.fillStyle=ramp(g,0,0,0,-1,'#df975e','#fff1d8','#fffcf3');g.fill()
   g.strokeStyle='#b978454f';g.lineWidth=.013;g.stroke();g.beginPath();g.moveTo(0,0);g.lineTo(0,-.74);g.stroke()
 }
 for(let i=0;i<8;i++){g.rotate(tau/8);g.beginPath();g.arc(0,.21,.06,0,tau);g.fillStyle='#af633b';g.fill()}
 g.beginPath();g.arc(0,0,.17,0,tau);g.fillStyle='#ffcb60';g.fill();g.restore()
}
function sprig(g,x,y,scale,angle){
 g.save();g.translate(x,y);g.rotate(angle);g.scale(scale,scale)
 g.beginPath();g.moveTo(0,0);g.bezierCurveTo(40,-20,67,14,118,-8);g.lineWidth=1.1;g.strokeStyle='#dbaf72';g.stroke()
 for(let i=0;i<7;i++){
   g.save();g.translate(14+14*i,-5+Math.sin(i/2)*6);g.scale(1-(i%3)*.14,i%2?-1:1)
   g.beginPath();g.moveTo(0,0);g.quadraticCurveTo(5,-16,26,-17);g.quadraticCurveTo(15,-2,0,0)
   g.fillStyle=ramp(g,0,0,26,-17,i%2?'#6a7663':'#b27b52',i%2?'#b2c7a3':'#ebc48a');g.fill()
   g.beginPath();g.moveTo(0,0);g.lineTo(20,-14);g.lineWidth=.55;g.strokeStyle='#ffedc0';g.stroke();g.restore()
 }
 g.restore()
}
for(const band of [false,true]){
 const w=1000,h=band?112:684,c=createCanvas(w*2,h*2),g=c.getContext('2d');g.scale(2,2)
 g.fillStyle=band?ramp(g,15,60,980,170,'#4C3E51','#705462','#886B79','#534554'):ramp(g,38,60,975,420,'#fffaf1','#fff8f0','#f9e8d8','#f5e1d7')
 g.fillRect(0,0,w,h)
 if(band){
   for(let a=-134;a<1000;a+=23){g.strokeStyle='#ffedc105';g.lineWidth=8;g.beginPath();g.moveTo(a,0);g.lineTo(a+105,h);g.stroke()}
   for(let y of [3,h-3,8,h-8]){g.setLineDash(y===3||y===h-3?[]:[4,3]);g.strokeStyle=y===3||y===h-3?'#ddc0a5':'#e6be8755';g.lineWidth=1.1;g.beginPath();g.moveTo(0,y);g.lineTo(w,y);g.stroke()}
   g.setLineDash([]);save("bar",c);sprig(g,-22,83,.94,-.62);sprig(g,544,37,.93,2.5);sprig(g,981,104,1.2,-2.05)
   flower(g,30,46,30,.38);flower(g,66,71,13,.9);flower(g,482,58,19,.5);flower(g,966,64,24,.6)
 }else{
   for(let i=-15;i<54;i++){g.fillStyle=i%2?'#88402203':'#FFF9E51B';g.fillRect(0,i*24,w,20);g.fillRect(i*24,0,20,h)}
   g.save();g.translate(726,380)
   const disk=g.createRadialGradient(0,0,12,0,0,290);disk.addColorStop(0,'#fff4ea');disk.addColorStop(.92,'#fffbef');disk.addColorStop(1,'#f3e3c7')
   g.fillStyle=disk;g.beginPath();g.arc(0,0,280,0,tau);g.fill()
   for(let r of [240,264,271,280,289]){g.beginPath();g.arc(0,0,r,0,tau);g.strokeStyle=r===271?'#b48552a9':'#c4935c7a';g.lineWidth=r===271?3:1;g.stroke()}
   for(let i=0;i<60;i++){
     g.rotate(tau/60);g.fillStyle=i%5?'#d2a377a8':'#ba824aa9';g.fillRect(i%5?-1:-2,-260,i%5?2:4,i%5?8:15)
     if(i%5===0){g.font='21px Georgia';g.textAlign='center';g.fillStyle='#ac764475';g.fillText(['I','II','III','IV','V','VI','VII','VIII','IX','X','XI','XII'][i/5],0,-212)}
   }
   g.restore()
   for(const [x,y,r] of [[10,556,1.2],[5,642,1.46],[10,296,.93],[934,608,1.15],[997,576,1.1],[440,560,.68],[410,645,1.12]]){
     g.save();g.globalAlpha=.45;sprig(g,x,y,r,x<20?-1.56:-1.18);g.restore()
   }
   flower(g,422,579,24,.32);flower(g,450,548,15,1.2);flower(g,976,525,31,.1);flower(g,953,557,15,.1)
 }
 save(band?'night':'frost',c)
}

require('./audio.cjs')
