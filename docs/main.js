'use strict'
const $=q=>document.querySelector(q)
const tabs=[...document.querySelectorAll('[role=tab]')]
const notes=[
  '在画布和角色工作室之间按 <kbd>Ctrl</kbd> + <kbd>Enter</kbd>，就能把补好的图传回原来的骨架。',
  '拖动骨骼调整姿势，给头发和衣袖加一点摆动。按 <kbd>F5</kbd>，就能预览整套动作。',
  '把莉莉娅丝拖到桌面一角。点开角色问答还能一起玩小游戏，文字聊天需要另配本地模型。'
]
function choose(i){
  tabs.forEach((tab,n)=>{
    tab.setAttribute('aria-selected',String(n===i))
    tab.tabIndex=n===i?0:-1
    document.getElementById(tab.getAttribute('aria-controls')).hidden=n!==i
  })
  $('.tools .intro').innerHTML=notes[i]
}
tabs.forEach((t,i)=>{
  t.addEventListener('click',()=>choose(i))
  t.addEventListener('keydown',e=>{
    const n=({ArrowRight:i+1,ArrowDown:i+1,ArrowLeft:i-1,ArrowUp:i-1,Home:0,End:tabs.length-1})[e.key]
    if(n===undefined)return
    e.preventDefault()
    const target=(n+tabs.length)%tabs.length
    tabs[target].focus()
    choose(target)
  })
})
const direction=matchMedia('(max-width:920px)')
function updateDirection(){$('.tabs').setAttribute('aria-orientation',direction.matches?'horizontal':'vertical')}
direction.addEventListener('change',updateDirection)
updateDirection()
const info=$('#install')
$('#how').addEventListener('click',e=>{if(info.showModal){e.preventDefault();info.showModal()}})
$('#close').onclick=()=>info.close()
info.addEventListener('click',e=>{
  if(e.target!==info)return
  const r=info.getBoundingClientRect()
  if(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom)info.close()
})
const entry=$('#entry'),note=$('#note')
const value=id=>$(id).value.trim()||$(id).placeholder
function compose(){
  entry.textContent=['莉莉娅丝',value('#company'),value('#role')+'（兼职）'].join(' · ')
  note.textContent='只在浏览器中生成'
}
for(const input of document.querySelectorAll('.draft input'))input.addEventListener('input',compose)
compose()
$('#copyButton').addEventListener('click',async()=>{
  try{await navigator.clipboard.writeText(entry.textContent);note.textContent='已复制到剪贴板'}
  catch{
    const r=document.createRange()
    r.selectNodeContents(entry)
    const selection=window.getSelection()
    selection.removeAllRanges()
    selection.addRange(r)
    note.textContent='已选中，请手动复制'
  }
})
const sections=[...document.querySelectorAll('main > section')]
const navLinks=[...document.querySelectorAll('nav a')]
const quiet=matchMedia('(prefers-reduced-motion: reduce)')
const quote=$('.mo-wh__text')
const letters=[...quote.childNodes].flatMap(node=>{
  if(node.nodeType!==3)return []
  const parts=Array.from(node.data).map(letter=>{const span=document.createElement('span');span.textContent=letter;return span})
  node.replaceWith(...parts)
  return parts
})
let queued=false
function scrollUI(){
  queued=false
  const i=sections.findLastIndex(el=>el.getBoundingClientRect().top<innerHeight*.42)
  navLinks.forEach((a,n)=>a.classList.toggle('active',i===n))
  const pos=quiet.matches?1:Math.min(1,(innerHeight*.92-quote.getBoundingClientRect().top)/(innerHeight*.38))
  letters.forEach((el,n)=>el.classList.toggle('lit',n<pos*letters.length))
}
function update(){if(!queued){queued=true;requestAnimationFrame(scrollUI)}}
window.addEventListener('scroll',update,{passive:true})
window.addEventListener('resize',update)
quiet.addEventListener('change',update)
scrollUI()
