// Rebuild after replacing any bundled track. No microphone or loopback capture.
'use strict'
const {execFileSync}=require('node:child_process'),fs=require('node:fs'),path=require('node:path')
const ffmpeg=path.resolve(__dirname,'../../../../runtime/ffmpeg/ffmpeg.exe')
const fps=20,rate=8000,step=rate/fps
const bins=[60,90,130,180,250,350,470,640,850,1150,1550,2050,2700,3500]
const blocks=[]
for(const id of ['lobby-time','george-street-shuffle','easy-lemon','night-in-venice','just-as-soon','cool-vibes']){
 const buf=execFileSync(ffmpeg,['-loglevel','error','-i',path.join(__dirname,id+'.mp3'),'-vn','-ac','1','-ar',String(rate),'-f','f32le','-'],{windowsHide:true,maxBuffer:20000000})
 const pcm=new Float32Array(buf.buffer,buf.byteOffset,buf.length/4)
 const n=Math.floor(pcm.length/step),header=Buffer.alloc(4),data=Buffer.alloc(n*bins.length)
 header.writeInt32LE(n)
 // Measure the energy between successive low pass cutoffs, then scale
 // each band by its own 95th percentile. Keep space for louder accents.
 let previous=new Float32Array(pcm.length)
 for(let k=0;k<bins.length;k++){
   const a=1-Math.exp(-2*Math.PI*bins[k]/rate)
   const level=new Float32Array(n)
   let low=0
   for(let f=0;f<n;f++){
     let energy=0
     for(let i=f*step;i<(f+1)*step;i++){
       low+=a*(pcm[i]-low)
       energy+=(low-previous[i])**2
       previous[i]=low
     }
     level[f]=Math.sqrt(energy/step)
   }
   const peak=level.slice().sort()[Math.floor(n*.95)]||1
   for(let f=0;f<n;f++)data[f*bins.length+k]=Math.min(255,Math.round(level[f]/peak*225))
 }
 blocks.push(header,data)
 console.log(id,n)
}
fs.writeFileSync(path.join(__dirname,'levels.bin'),Buffer.concat(blocks))
