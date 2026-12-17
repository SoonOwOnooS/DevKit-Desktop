'use strict'
// Felted keys. The body and two short sympathetic modes have stationary pitch.
// A half-cosine window at both ends keeps the PCM exactly at zero on contact.
const fs=require('node:fs'),path=require('node:path'),dir=path.join(__dirname,'design')
function render(name,ms,hz,peak,rise,decay,second=0){
 const rate=44100,n=Math.round(rate*ms/1000),wave=new Float64Array(n)
 const wav=Buffer.alloc(44+n*2)
 wav.write('RIFF');wav.writeUInt32LE(wav.length-8,4);wav.write('WAVEfmt ',8);wav.writeUInt32LE(16,16)
 wav.writeUInt16LE(1,20);wav.writeUInt16LE(1,22);wav.writeUInt32LE(rate,24);wav.writeUInt32LE(rate*2,28)
 wav.writeUInt16LE(2,32);wav.writeUInt16LE(16,34);wav.write('data',36);wav.writeUInt32LE(n*2,40)
 const fade=u=>.5-.5*Math.cos(Math.PI*Math.min(1,Math.max(0,u)))
 function note(t,f){
   const p=2*Math.PI*t*f/1000
   return fade(t/rise)*Math.exp(-t/decay)*(Math.sin(p)+.19*Math.sin(2.01*p+.25)*Math.exp(-t/14)+.057*Math.sin(3.18*p)*Math.exp(-t/10))
 }
 let max=0
 for(let i=0;i<n;i++){
   const t=i*1000/rate
   const dry=note(t,hz)+.095*note(t-3.2,hz*1.501)
   const x=(dry+(second?.52*note(t-28,second):0))*fade((n-1-i)*1000/rate/24)
   wave[i]=x;max=Math.max(max,Math.abs(x))
 }
 for(let i=0;i<n;i++)wav.writeInt16LE(Math.round(wave[i]*peak/max*32767),44+2*i)
 fs.writeFileSync(path.join(dir,name+'.wav'),wav)
}
// A short felted sound for selection. Keep the default peak below -30 dBFS.
render('hover',76,440,.045,7,17)
render('touch',80,369.99,.059,7,19)
render('tap',76,369.99,.055,7,17)
render('open',94,392,.067,8,22)
render('done',117,493.88,.060,10,25)
render('hold',142,329.63,.052,12,28,493.88)
render('fabric',131,293.66,.052,15,27,369.99)
render('back',152,493.88,.074,6,28,329.63)
