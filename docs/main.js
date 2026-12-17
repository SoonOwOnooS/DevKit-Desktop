'use strict'

const $ = selector => document.querySelector(selector)
const root = document.documentElement
const quiet = matchMedia('(prefers-reduced-motion: reduce)')
const actors = [$('#actor'), $('#standing')]
const pose = $('#pose')
let standing = false
const clips = [...document.querySelectorAll('.windows video')]
const tabs = [...document.querySelectorAll('[role=tab]')]
const monitor = $('.monitor')
const info = $('#install')
const stage = $('.hero__stage')
const saveData = navigator.connection?.saveData
let stopped = quiet.matches || !!saveData
let manualPause = false, manualPlay = false, current = 0
let onStage = false, onScreen = false
const icon = (button, name, text) => {
  button.querySelector('use').setAttribute('href', '#' + name)
  button.setAttribute('aria-label', text)
  button.title = text
}

function load(video) {
  if (!video.hasAttribute('src')) video.src = video.dataset.src
}
function play(video) {
  load(video)
  video.play().catch(() => {
    if (video === clips[current]) updatePlayer()
  })
}
// Check that the browser decodes the transparent track before replacing the still.
for (const actor of actors) {
  actor.addEventListener('loadeddata', () => {
    try {
      const canvas = document.createElement('canvas')
      canvas.width = canvas.height = 1
      const ctx = canvas.getContext('2d')
      ctx.drawImage(actor, 0, 0, 1, 1, 0, 0, 1, 1)
      if (ctx.getImageData(0, 0, 1, 1).data[3] !== 0) throw Error('No alpha')
      actor.parentElement.classList.add('running')
    } catch {
      actor.dataset.unavailable = 'true'
      actor.pause()
    }
  }, {once:true})
  actor.addEventListener('error', () => {
    actor.dataset.unavailable = 'true'
    actor.parentElement.classList.remove('running')
  })
}
function sync() {
  const idle = document.hidden || info.open
  if (idle || !onStage) stopVoice()
  root.toggleAttribute('data-away', idle || !onStage)
  actors.forEach((actor, i) => {
    const selected = i === Number(standing)
    if (selected && !stopped && !idle && onStage && !actor.dataset.unavailable && actor.canPlayType('video/webm; codecs="vp9"')) {
      if (actor.paused) play(actor)
    } else actor.pause()
  })
  const clip = clips[current]
  if (!idle && onScreen && !manualPause && (!stopped || manualPlay)) {
    if (clip.paused && !clip.ended) play(clip)
  } else clip.pause()
}
function motion() {
  root.toggleAttribute('data-paused', stopped)
  icon($('#motion'), stopped ? 'play' : 'pause', stopped ? '播放页面动画' : '暂停页面动画')
  manualPlay = manualPause = false
  sync()
}
$('#motion').onclick = () => { stopped = !stopped; motion() }
quiet.addEventListener('change', () => { stopped = quiet.matches; motion() })
document.addEventListener('visibilitychange', sync)
document.addEventListener('focusin', ({target}) => {
  if (!target.matches(':focus-visible') || target.closest('header,dialog,:fullscreen,.big')) return
  const rect = target.getBoundingClientRect()
  if (rect.top < $('.nav').offsetHeight || rect.bottom > innerHeight) {
    target.scrollIntoView({block:'center',behavior:'instant'})
  }
})
const stopVoice = setupVoice()
const observer = new IntersectionObserver(entries => {
  for (const item of entries) {
    if (item.target === monitor) onScreen = item.intersectionRatio >= .28
    else onStage = item.isIntersecting
  }
  sync()
}, {threshold:[0, .28]})
observer.observe(stage)
observer.observe(monitor)
motion()

const theme = $('#theme')
let changing
function paintTheme(night) {
  root.toggleAttribute('data-night', night)
  icon(theme, night ? 'sun' : 'moon', night ? '切换到日间' : '切换到夜间')
  $('meta[name=theme-color]').content = night ? '#1b2d44' : '#fffaf3'
}
try { paintTheme(localStorage.getItem('devkit-night') === '1') } catch {}
theme.addEventListener('click', event => {
  if (changing) return
  const night = !root.hasAttribute('data-night')
  try { localStorage.setItem('devkit-night', night ? '1':'0') } catch {}
  if (!document.startViewTransition || !event.detail || stopped || quiet.matches) return paintTheme(night)
  const {left,top,width,height} = theme.getBoundingClientRect()
  const x = left+width/2, y = top+height/2
  const radius = Math.ceil(Math.hypot(Math.max(x,innerWidth-x),Math.max(y,innerHeight-y)))
  changing = document.startViewTransition(() => paintTheme(night))
  changing.ready.then(() => {
    const point = ' at '+x+'px '+y+'px)'
    root.animate({clipPath:['circle(16px'+point,'circle('+radius+'px'+point]}, {
      duration:560,easing:'cubic-bezier(.22,.68,.21,1)',pseudoElement:'::view-transition-new(root)'
    })
  }).catch(()=>{})
  changing.finished.finally(()=>{changing = null})
})

// Both views use the same stage coordinates. The two clips meet at a single stepped edge.
pose.onclick = event => {
  standing = !standing
  stage.classList.toggle('instant', !event.detail || stopped || quiet.matches)
  stage.classList.toggle('wide', standing)
  icon(pose, standing ? 'collapse' : 'expand', standing ? '切换到半身' : '切换到全身')
  $('.half').setAttribute('aria-hidden', String(standing))
  $('.full').setAttribute('aria-hidden', String(!standing))
  sync()
}

function setupVoice() {
  const button = $('#voice')
  const caption = $('#translation')
  const status = $('#spoken')
  const lines = [
    ['hello', '你好，我是莉莉娅丝。'],
    ['desktop', '桌面一角，能借我用一下吗？'],
    ['make', '今天一起做点什么呢？'],
    ['coffee', '咖啡泡好了，歇一会儿吧？'],
    ['cloud', '那朵云，要用多少个方块呢？']
  ]
  const mouths = actors.map(video => {
    const mouth = document.createElement('span')
    mouth.className = 'mouth'
    mouth.hidden = true
    mouth.setAttribute('aria-hidden','true')
    video.after(mouth)
    return mouth
  })
  let audio, data, loading, frame, retryTimer, next = 0
  function loadMouths() {
    if (data || loading || stopped) return
    // Optional animation data. Speech and captions also work with just the still.
    loading = fetch('art/voice/sync.json')
      .then(response => {
        if (!response.ok) throw Error('No animation track')
        return response.json()
      })
      .then(track => {
        track.frames.forEach(({width}, i) => { mouths[i].style.width = 100*76/width+'%' })
        data = track
      })
      .catch(() => { loading = null })
  }
  function animate() {
    if (!audio) return
    // Audio levels are sampled every 20 ms, rig positions at 30 Hz before video encoding.
    // Tie mouth opening to audio time and location to the visible character frame.
    const level = stopped ? 0 : Number(data?.levels[lines[next][0]][Math.floor(audio.currentTime*50)]) || 0
    mouths.forEach((mouth, i) => {
      const actor = actors[i]
      mouth.hidden = !level
      if (mouth.hidden) return
      const {coords} = data.frames[i]
      // Both WebP fallbacks show the first frame, including on browsers without VP9 alpha.
      const time = actor.parentElement.classList.contains('running') ? actor.currentTime : 0
      const offset = 2*(Math.floor(time*30) % (coords.length/2))
      // Coordinates are in quarter units of the original rig. Tiles are 76 x 48.
      const x = coords[offset]/(4*76)*100-50
      const y = coords[offset+1]/(4*48)*100-50
      mouth.style.transform = 'translate('+x+'%,'+y+'%)'
      mouth.style.backgroundPositionX = (level-1)*12.5+'%'
    })
    frame = requestAnimationFrame(animate)
  }
  function reset() {
    caption.textContent = '日语原声'
    status.textContent = ''
    button.setAttribute('aria-label','播放莉莉娅丝的日语原声')
    button.title = '听莉莉娅丝说日语'
  }
  function stop(failed = false) {
    if (!audio) return
    const active = audio
    audio = null
    cancelAnimationFrame(frame)
    active.pause()
    active.removeAttribute('src')
    active.load()
    mouths.forEach(mouth => { mouth.hidden = true })
    button.classList.remove('speaking','pending')
    reset()
    if (failed) {
      caption.textContent = '点击重试'
      status.textContent = '语音未能播放，请重试'
      button.setAttribute('aria-label',status.textContent)
      retryTimer = setTimeout(reset, 3500)
    } else {
      next = (next+1) % lines.length
    }
  }
  button.onclick = () => {
    if (audio) return stop()
    clearTimeout(retryTimer)
    const [id, text] = lines[next]
    const clip = audio = new Audio()
    button.setAttribute('aria-label','停止播放日语原声')
    button.title = '停止播放'
    button.classList.add('pending')
    caption.textContent = '载入中…'
    clip.onplaying = () => {
      if (audio !== clip) return
      caption.textContent = status.textContent = text
      button.classList.remove('pending')
      button.classList.add('speaking')
      cancelAnimationFrame(frame)
      animate()
    }
    clip.onended = () => { if (audio === clip) stop() }
    clip.onpause = () => { if (audio === clip && !clip.ended) stop() }
    clip.onerror = () => { if (audio === clip) stop(true) }
    // Start directly in the tap handler, including on mobile Safari.
    clip.src = 'art/voice/'+id+'.mp3'
    clip.play().catch(clip.onerror)
    loadMouths()
  }
  window.addEventListener('pagehide', () => stop())
  document.addEventListener('keydown', e => { if (e.key === 'Escape') stop() })
  button.hidden = false
  return stop
}

const notes = [
  '在画布和角色工作室之间按 <kbd>Ctrl</kbd> + <kbd>Enter</kbd>，就能把补好的图传回原来的骨架。',
  '选中手臂的骨骼，调整手腕和手肘的位置。按 <kbd>F5</kbd>，看看两只手怎样交叠在一起。',
  '把莉莉娅丝拖到桌面一角。右键点她，试试半身与全身切换。还能在角色问答里一起玩小游戏。'
]
const seek = $('#seek')
const clock = t => String(Math.floor(t/60)).padStart(2,'0')+':'+String(Math.floor(t%60)).padStart(2,'0')
function updatePlayer() {
  const clip = clips[current]
  const paused = clip.paused || clip.ended
  const part = clip.duration ? clip.currentTime / clip.duration : 0
  seek.value = part * 1000
  seek.style.setProperty('--at', (part*100)+'%')
  seek.setAttribute('aria-valuetext', clock(clip.currentTime) + ' / ' + clock(clip.duration || 0))
  $('#duration').textContent = clock(clip.currentTime)
  icon($('#playClip'), paused ? 'play':'pause', clip.ended ? '重播演示' : paused ? '播放演示':'暂停演示')
}
function toggleClip(){
  const clip = clips[current]
  manualPlay = clip.paused || clip.ended
  manualPause = !manualPlay
  if (manualPlay) play(clip)
  else clip.pause()
}
$('#playClip').onclick = toggleClip
for (const clip of clips) {
  for (const name of ['timeupdate','play','pause','loadedmetadata','ended']) {
    clip.addEventListener(name, () => { if (clip === clips[current]) updatePlayer() })
  }
  clip.onclick = toggleClip
  clip.addEventListener('error', () => {
    if (!clip.hasAttribute('src')) return
    clip.removeAttribute('src')
    clip.load()
    if (clip === clips[current]) $('#duration').textContent = '请重试'
  })
}
seek.oninput = () => {
  const clip = clips[current], ratio = Number(seek.value)/1000
  const setTime = () => { if (clip.duration) clip.currentTime = clip.duration*ratio }
  if (clip.readyState) setTime()
  else {
    clip.preload = 'metadata'
    clip.onloadedmetadata = () => { setTime(); clip.onloadedmetadata = null }
    load(clip)
  }
}
function expanded() {
  const big = monitor.classList.contains('big') || document.fullscreenElement === monitor
  icon($('#expandClip'),big?'collapse':'expand',big?'退出放大':'放大查看')
}
$('#expandClip').onclick = async () => {
  if (document.fullscreenElement) return document.exitFullscreen()
  if (monitor.classList.contains('big')) monitor.classList.remove('big')
  else {
    try { await monitor.requestFullscreen() }
    catch { monitor.classList.add('big') }
  }
  expanded()
}
document.addEventListener('fullscreenchange', expanded)
document.addEventListener('keydown', e => {
  if (e.key === 'Escape' && monitor.classList.contains('big')) {
    monitor.classList.remove('big')
    expanded()
  }
})
function choose(i, animate) {
  if (current === i) return
  clips[current].pause()
  current = i
  tabs.forEach((tab,n)=>{
    tab.setAttribute('aria-selected', String(n === i))
    tab.tabIndex = n===i ? 0:-1
    const pane = clips[n].parentElement
    pane.hidden = n!==i
    pane.classList.toggle('enter', n===i && animate)
  })
  $('.tools .intro').innerHTML = notes[i]
  if (clips[i].ended) clips[i].currentTime = 0
  manualPlay = false
  manualPause = false
  updatePlayer()
  sync()
}
tabs.forEach((tab,i)=>{
  tab.onclick = e => choose(i,!!e.detail)
  tab.onkeydown = e => {
    const n=({ArrowRight:i+1,ArrowDown:i+1,ArrowLeft:i-1,ArrowUp:i-1,Home:0,End:tabs.length-1})[e.key]
    if (n===undefined) return
    e.preventDefault()
    const target=(n+tabs.length)%tabs.length
    tabs[target].focus()
    choose(target,false)
  }
})
const direction = matchMedia('(max-width:920px)')
function updateDirection(){ $('.tabs').setAttribute('aria-orientation',direction.matches?'horizontal':'vertical') }
direction.addEventListener('change', updateDirection)
updateDirection()
updatePlayer()

$('#how').addEventListener('click',e => {
  if(info.showModal){e.preventDefault();info.showModal();sync()}
})
$('#close').onclick = () => info.close()
info.addEventListener('close', sync)
info.addEventListener('click',e=>{
  if(e.target!==info)return
  const r=info.getBoundingClientRect()
  if(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom)info.close()
})

const entry=$('#entry'),note=$('#note'),stamp=$('.stamp')
const value=id=>$(id).value.trim()
function compose(){
  stamp.classList.remove('sealed')
  const project=value('#company'), role=value('#role')
  entry.textContent=project && role ? ['莉莉娅丝',project,role].join(' · ') : ''
  $('#copyButton').disabled=!entry.textContent
  note.textContent='只在浏览器中生成'
}
for(const input of document.querySelectorAll('.draft input'))input.addEventListener('input',compose)
compose()
$('#copyButton').addEventListener('click',async()=>{
  const text = entry.textContent
  try{
    await navigator.clipboard.writeText(text)
    if(entry.textContent!==text)return
    note.textContent='已复制到剪贴板'
    stamp.textContent='已入职'
    stamp.classList.add('sealed')
  } catch {
    const range=document.createRange()
    range.selectNodeContents(entry)
    const selection=window.getSelection()
    selection.removeAllRanges()
    selection.addRange(range)
    note.textContent='已选中，请手动复制'
  }
})
stamp.addEventListener('animationend',()=>stamp.classList.remove('sealed'))

const sections=[...document.querySelectorAll('main > section')]
const navLinks=[...document.querySelectorAll('nav a')]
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
  const pos=stopped||quiet.matches?1:Math.min(1,(innerHeight*.92-quote.getBoundingClientRect().top)/(innerHeight*.38))
  letters.forEach((el,n)=>el.classList.toggle('lit',n<pos*letters.length))
}
function update(){if(!queued){queued=true;requestAnimationFrame(scrollUI)}}
window.addEventListener('scroll',update,{passive:true})
window.addEventListener('resize',update)
quiet.addEventListener('change',update)
scrollUI()
