'use strict'
const {createCanvas}=require('@napi-rs/canvas'),fs=require('node:fs'),path=require('node:path')
const dest=path.join(__dirname,'design')
fs.mkdirSync(dest,{recursive:true})
const pi=Math.PI,cos=Math.cos,sin=Math.sin
function start(n=480){
 const c=createCanvas(n,n),g=c.getContext('2d');g.scale(n/200,n/200)
 g.lineJoin=g.lineCap='round';return {c,g}
}
function save(c,n){fs.writeFileSync(path.join(dest,n+'.png'),c.toBuffer('image/png'))}
function grad(g,a,b,c,d,colors){
 const v=g.createLinearGradient(a,b,c,d)
 colors.forEach((t,i)=>v.addColorStop(i/(colors.length-1),t));return v
}
function star(g,x,y,r,alpha=1){
 g.save();g.translate(x,y);g.scale(r,r);g.globalAlpha=alpha;g.fillStyle='white'
 g.beginPath();g.moveTo(0,-1);g.quadraticCurveTo(.05,-.06,.88,0);g.quadraticCurveTo(.05,.06,0,1);g.quadraticCurveTo(-.05,.06,-.88,0);g.quadraticCurveTo(-.05,-.06,0,-1);g.fill();g.restore()
}

function brand(g){
 const {Path2D}=require('@napi-rs/canvas')
 const shape=(d,v)=>{g.fillStyle=v;g.fill(new Path2D(d))}
 const gem='M100 1L199 100L100 199L1 100Z'
 shape(gem,grad(g,0,0,68,180,['#FFF9FF','#746691','#B5DBEE','#FAF8FF']))
 shape('M100 8L192 100L100 192L8 100Z',grad(g,43,42,135,159,['#A779AD','#4F3A69','#27233F','#305378']))
 shape('M100 8L192 100L110 81Z','#865285')
 shape('M8 100L100 8L83 91Z',grad(g,21,101,96,13,['#513165','#F7CCE7']))
 shape('M8 100L100 192L85 114Z','#554574')
 shape('M100 192L192 100L109 113Z',grad(g,182,96,95,184,['#69558D','#68E5E3']))
 shape('M100 8L119 75L190 99L124 106L100 191L89 118L12 100L81 86Z','#E9D5FF55')
 if(g.canvas.width>30){
  g.save();g.strokeStyle='#FFFFFF90';g.lineWidth=1.6;g.stroke(new Path2D('M100 25L175 100L100 175L25 100Z'));g.restore()
 }
 shape('M100 11 C111 79 121 90 188 100 C119 110 113 119 100 189 C89 120 78 111 11 100 C79 89 90 80 100 11Z','#FFFFFF')
 shape('M100 69L121 100L100 131L79 100Z',grad(g,87,77,109,122,['#B787C4','#483461','#52ABBE']))
}
{
 const {g,c}=start(400);brand(g);save(c,'mark')
 const sizes=[16,24,32,48,64,128,256],header=Buffer.alloc(6+16*sizes.length),parts=[]
 header.writeUInt16LE(1,2);header.writeUInt16LE(sizes.length,4);let offset=header.length
 for(let i=0;i<sizes.length;i++){
  const n=sizes[i],s=start(n);brand(s.g);const buf=s.c.toBuffer('image/png')
  const j=6+16*i;header[j]=header[j+1]=n%256;header.writeUInt16LE(1,j+4);header.writeUInt16LE(32,j+6);header.writeUInt32LE(buf.length,j+8);header.writeUInt32LE(offset,j+12);offset+=buf.length;parts.push(buf)
 }
 fs.writeFileSync(path.join(__dirname,'DevKit.ico'),Buffer.concat([header,...parts]))
}


require('./atelier.cjs')
