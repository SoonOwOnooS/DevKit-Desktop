'use strict'
// Portable desktop bridge. Only the child process's stdin/stdout carry the conversation.
const { generate } = require('./tool.cjs')
const input = require('node:readline').createInterface({ input: process.stdin })
const send = value => process.stdout.write(JSON.stringify(value)+'\n')
let running
input.on('close', () => running?.abort())
input.on('line', async line => {
  try {
    const q = JSON.parse(line)
    if(q.warm || q.mute) return
    if(q.cancel){if(running?.id===q.id) running.abort();return}
    if(q.voice) throw Error('便携版提供文字回复，未附带日语朗读引擎。')
    if(running) throw Error('另一个本地任务还在运行。')
    const control = new AbortController()
    control.id=q.id
    running=control
    try {
      const context = (q.history||[]).slice(-4).map(v=>'用户：'+v.question+'\n莉莉娅丝：'+v.answer).join('\n').slice(-2600)
      const text = q.companion ? '你是莉莉娅丝，DevKit 的桌面助手。喜欢咖啡、茶和跟朋友玩游戏。跟随对方的语言，自然简短地回应。\n'+context+'\n用户：'+q.text : q.text
      const response=await generate(text,q.mode||'ask',{model:q.model,target:q.target,companion:q.companion,signal:control.signal,text:partial=>send({partial})})
      send(response)
    } finally { running=null }
  } catch(e) { send({error:e.message}) }
})

