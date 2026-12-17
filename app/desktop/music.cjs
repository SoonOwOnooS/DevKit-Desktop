'use strict'
// "纸间微光" — original 32-bar loop. Render once at build time, never on the UI thread.
const fs=require('node:fs'),path=require('node:path')
const file=path.resolve(__dirname,'../../resources/desktop/starlight.wav')
const rate=32000, beat=.75, length=96*rate, tau=Math.PI*2
if(!fs.existsSync(file)||fs.statSync(file).size!==44+length*4||fs.statSync(file).mtimeMs<fs.statSync(__filename).mtimeMs)render()

function render(){
 const L=new Float32Array(length),R=new Float32Array(length)
 let seed=719
 const random=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296)
 // Soft hammers, plucked bass, bowed glass and quiet, wide strings.
 function tone(when,note,hold,amp,pan,kind=0){
   const freq=440*2**((note-69)/12),start=Math.round(when*beat*rate)
   const dur=hold*beat,tail=[1.05,.55,1.65,1.25][kind]
   const n=Math.ceil(rate*(dur+tail)),a=amp*Math.sqrt(1-pan),b=amp*Math.sqrt(1+pan)
   const w=tau*freq,detune=.0017+random()*.001,phase=random()*tau
   for(let j=0;j<n;j++){
     const t=j/rate,rel=Math.max(0,t-dur)/tail
     const x=w*t,env=(1-rel)**3
     let s
     if(kind===2){
       const drift=.26*Math.sin(phase+t*3)
       s=.35*(Math.sin(x*.998+drift)+Math.sin(x*1.002)+.32*Math.sin(x*2))*(1-Math.exp(-3*t))*Math.exp(-.14*t)
     }else if(kind===1){
       s=(Math.sin(x)+.30*Math.sin(2*x)+.08*Math.sin(x*3))*Math.exp(-1.7*t)*(1-Math.exp(-40*t))
     }else if(kind===3){
       s=(Math.sin(x)+.12*Math.sin(3.01*x)*Math.exp(-3*t))*(1-Math.exp(-95*t))*Math.exp(-2.55*t)
     }else{
       const body=.62*Math.sin(x)+.38*Math.sin(x*(1+detune))
       const hit=.29*Math.sin(2.001*x)*Math.exp(-1.4*t)+.12*Math.sin(3.004*x)*Math.exp(-2.8*t)+.035*Math.sin(5.02*x)*Math.exp(-9*t)
       s=(body+hit)*(1-Math.exp(-115*t))*Math.exp(-t*(1.1+freq*.001))
     }
     const i=(start+j)%length
     L[i]+=a*s*env;R[i]+=b*s*env
   }
 }
 const chords=[
   [38,54,57,61,64],[37,52,57,59,64],[35,50,54,57,61],[33,49,52,57,59],
   [31,50,54,57,59],[30,49,52,57,62],[28,47,50,54,57],[33,52,55,59,62],
   [38,54,57,61,64],[37,52,55,57,61],[35,50,54,57,61],[33,50,54,57,62],
   [31,50,54,57,59],[30,49,52,57,62],[28,47,50,54,57],[33,49,52,55,59],
   [35,50,54,57,61],[30,49,54,57,61],[31,50,54,57,59],[38,54,57,61,64],
   [28,47,50,54,59],[30,49,54,57,61],[31,50,54,57,59],[33,52,55,57,62],
   [38,54,57,61,64],[37,52,57,59,64],[35,50,54,57,61],[33,49,52,57,59],
   [31,50,54,57,59],[28,47,50,54,57],[33,49,52,55,59],[38,50,54,57,64]
 ]
 // Melody events in eighths. Leave space for the character's voice.
 const phrases=[
  '2:69 5:73 6:76','0:71 4:69','1:66 3:69 6:73','0:71 5:64',
  '0:66 2:69 5:71','0:69 3:66','2:64 5:66 6:62','0:64',
  '1:69 3:73 6:76','0:78 4:76 6:73','0:74 5:73','0:69 5:66',
  '0:71 4:69 7:66','0:64 4:62','0:59 4:62 6:66','0:64 6:61',
  '0:62 3:66 6:69','0:73 4:69','0:71 2:74 5:78','0:76 4:73',
  '1:71 4:67 6:66','0:64 3:66 6:69','0:71 5:69','0:64 6:62',
  '0:69 5:73 6:76','0:71 4:69','1:66 3:69 6:73','0:71 5:64',
  '0:66 2:69 5:71','0:69 3:66 6:62','0:64 4:61','0:62'
 ]
 for(const [i,[bass,...c]] of chords.entries()){
   const t=i*4,soft=i===31?.7:1
   tone(t,bass,2.05,.21*soft,-.04,1)
   if(i%4!==3)tone(t+2.53,bass+12,.8,.088,-.14,1)
   for(let j=0;j<3;j++)tone(t+.12+j*.05,c[j],3.2,.041*soft,j===1?.56:-.46,2)
   const pattern=i%2?[0,2,1,3,2]:[0,1,3,2,1]
   for(const [j,k] of pattern.entries()){
     if(i===31&&j>1)break
     tone(t+[.02,.54,1.03,2.04,3.01][j]+random()*.023,c[k],1.48,(.083+random()*.02)*soft,j%2?.27:-.32)
   }
   for(const token of phrases[i].split(' ')){
     const [e,n]=token.split(':').map(Number)
     tone(t+e/2+.024+random()*.018,n,e===0?2:1,.134+random()*.023,.09)
     if((i%4===1||i===31)&&e===0)tone(t+.06,n+12,.84,.029,.35,3)
   }
 }
 // Cross-channel early reflections and a diffuse tail. Keep the reverb across the loop seam.
 for(const [ms,amp] of [[91,.084],[143,.083],[263,.06],[377,.043],[469,.03],[696,.025]]){
   let d=Math.round(rate*ms/1000),v=0,w=0
   for(let j=-d;j<length;j++){
     const i=(j-d+length)%length
     v+=.31*(L[i]-v);w+=.31*(R[i]-w)
     if(j>=0){L[j]+=w*amp;R[j]+=v*amp}
   }
 }
 const out=Buffer.alloc(length*4+44);out.write('RIFF');out.writeUInt32LE(out.length-8,4);out.write('WAVEfmt ',8)
 out.writeUInt32LE(16,16);out.writeUInt16LE(1,20);out.writeUInt16LE(2,22);out.writeUInt32LE(rate,24)
 out.writeUInt32LE(rate*4,28);out.writeUInt16LE(4,32);out.writeUInt16LE(16,34);out.write('data',36);out.writeUInt32LE(out.length-44,40)
 for(let i=0;i<length;i++){
   const edge=Math.min(1,i/600,(length-1-i)/1800)
   out.writeInt16LE(Math.round(29400*edge*Math.tanh(L[i]*1.33)),44+i*4)
   out.writeInt16LE(Math.round(29400*edge*Math.tanh(R[i]*1.33)),46+i*4)
 }
 fs.mkdirSync(path.dirname(file),{recursive:true});fs.writeFileSync(file,out)
}
