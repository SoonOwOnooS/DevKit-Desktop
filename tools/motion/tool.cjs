'use strict'
const presets = require('./examples/curves/curves.json')
function parseCurve(value) {
  if (!value) return presets.settle
  if (Object.hasOwn(presets, value)) return presets[value]
  const nums = value.split(',').map(s => s.trim() ? Number(s) : NaN)
  if (nums.length !== 4 || !nums.every(Number.isFinite)
    || nums.some((n,i) => i%2 ? Math.abs(n)>10 : n<0 || n>1))
    throw Error('请用预设或 x1,y1,x2,y2。横坐标在 0 至 1 之间，纵坐标在 -10 至 10 之间。')
  return nums
}
function sample([a,b,c,d], x) {
  if (x===0 || x===1) return x
  const cubic = (t,u,v) => 3*(1-t)**2*t*u + 3*(1-t)*t*t*v + t**3
  let lo=0,hi=1
  for (let i=0;i<40;i++) {
    const m=(lo+hi)/2
    if(cubic(m,a,c)<x)lo=m
    else hi=m
  }
  return +cubic((lo+hi)/2,b,d).toFixed(10)
}
module.exports={
  title:'动效曲线',intro:'用预设或自定义控制点生成 CSS 与 101 个时间采样点。',kind:'motion',
  usage:'[settle|smooth|linear|rebound|x1,y1,x2,y2] [毫秒]',presets,
  example:'四组动效曲线和时间采样示例',
  run({path,fs,output,write},value,opt){
    const bezier=parseCurve(value),durationMs=Number(opt||700)
    if (!Number.isInteger(durationMs)||durationMs<1||durationMs>600000)throw Error('时长须为 1 至 600000 的整数毫秒。')
    const progress=Array.from({length:101},(_,i)=>sample(bezier,i/100))
    const css='transition: transform '+durationMs+'ms cubic-bezier('+bezier.join(', ')+');'
    const dir=output('motion')
    write(path.join(dir,'curve.json'),{durationMs,bezier,progress})
    fs.writeFileSync(path.join(dir,'curve.css'),'.motion {\n  '+css+'\n}\n',{flag:'wx'})
    return {dir,message:css}
  }
}
