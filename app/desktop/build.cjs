'use strict'
// No network or NuGet restore. The .NET Framework compiler ships with this Windows installation.
const fs=require('node:fs'),path=require('node:path'),cp=require('node:child_process')
const root=path.resolve(__dirname,'../..')
for(const name of ['projects','reports','backups','logs','runtime'])fs.mkdirSync(path.join(root,name),{recursive:true})
const framework=path.join(process.env.SystemRoot,'Microsoft.NET','Framework64','v4.0.30319')
const csc=path.join(framework,'csc.exe')
const test=process.argv.includes('--test')
function nativeShell(){
  return cp.spawnSync('pwsh.exe',['-Version'],{windowsHide:true}).status===0?'pwsh.exe':'powershell.exe'
}
const renderer=path.join(root,'DevKitRender48.dll')
if(!fs.existsSync(renderer)||['Render.cpp','Spark.h','NativeWheel.h'].some(f=>fs.statSync(path.join(__dirname,f)).mtimeMs>fs.statSync(renderer).mtimeMs)){
  const shell=nativeShell()
  cp.execFileSync(shell,['-NoProfile','-File',path.join(__dirname,'compile-render.ps1'),'-Target',renderer],{windowsHide:true,stdio:'inherit'})
}
const mixer=path.join(root,'DevKitFeedback2.dll')
if(!fs.existsSync(mixer)||fs.statSync(path.join(__dirname,'Feedback.cpp')).mtimeMs>fs.statSync(mixer).mtimeMs){
  const build=cp.spawnSync(nativeShell(),['-NoProfile','-File',path.join(__dirname,'compile-render.ps1'),'-Feedback'],{windowsHide:true,stdio:'inherit'})
  if(build.status!==0)console.warn('XAudio2 mixer unavailable. Using preloaded WAV fallback.')
}
function compile(name,kind,src){
 const file=path.join(root,name+(process.argv.includes('--stage')?'.new':'')+'.exe')
 const args=['/nologo','/optimize+','/codepage:65001','/platform:x64','/target:'+kind,'/out:'+file,
  '/win32icon:DevKit.ico','/r:System.Web.Extensions.dll',...src]
 cp.execFileSync(csc,args,{cwd:__dirname,windowsHide:true,stdio:'inherit'})
}
const desktop=['WindowsBase','PresentationCore','PresentationFramework'].map(name=>'/r:'+path.join(framework,'WPF',name+'.dll'))
desktop.push('/r:System.Xaml.dll','/r:System.Windows.Forms.dll','/resource:View.xaml,View.xaml','Engine.cs','Theme.cs','Night.cs','Eclipse.cs','Pipe.cs','Live.cs','Pad.cs','HomeArt.cs','DeckArt.cs','Wheel.cs','Desk.cs')
require('./rig-build.cjs')
for(const id of ['lobby-time','george-street-shuffle','easy-lemon','night-in-venice','just-as-soon','cool-vibes']){
 const file=path.join(__dirname,'design','music',id+'.mp3')
 if(!fs.existsSync(file)||fs.statSync(file).size<1000000)throw Error('Missing BGM: '+id)
}
for(const lang of ['ja','en']){
 const base=path.join(__dirname,'design','greeting-'+lang)
 const samples=fs.readFileSync(base+'.wav'),mouth=fs.readFileSync(base+'.lip')
 const rate=samples.readUInt32LE(28)
 if(!rate||mouth.length<10||Math.abs((samples.length-44)/rate*50-mouth.length)>1||!mouth.some(x=>x>10))throw Error('Invalid greeting: '+lang)
}
const main=[...desktop,'Perf.cs','Launcher.cs','Binding.cs','RigTools.cs','BoneParts.cs','BoneTree.cs','RunView.cs','Effects.cs','LayerMotion.cs','StudioPrompt.cs','/resource:StudioPrompt.xaml,StudioPrompt.xaml','Audio.cs','Music.cs','MusicMeter.cs','WindowBounds.cs','LiveFeed.cs','Ai.cs','LocalClock.cs','LocalModel.cs','EnglishSpeech.cs','SpokenText.cs','Companion.cs','CompanionGames.cs','GameCards.cs','PaintFile.cs','PaintCanvas.cs','PaintInput.cs','PaintPage.cs','PaintDock.cs','PaintLink.cs','PaintCheck.cs','BrushCheck.cs','BrushEngine.cs','PaintMasks.cs','BrushLibrary.cs','PaintTools.cs','PaintColor.cs','WorkspaceBar.cs','/resource:Paint.xaml,Paint.xaml','PointerFx.cs','Personal.cs','Quick.cs','ExitPrompt.cs','HelpMode.cs','Catalog.cs','GameIndex.cs','RunningGames.cs','LibraryWatch.cs','GameLibrary.cs','GameShelf.cs','GameActions.cs','SingleSession.cs','DesktopPet.cs','PetDisplay.cs','PetConsole.cs','PetOrbit.cs','MusicStrip.cs','PetMenu.cs','PetCheck.cs','/r:System.Drawing.dll','Studio.cs','/resource:Ai.xaml,Ai.xaml','/resource:Studio.xaml,Studio.xaml']
if(test){
 compile('DevKit.Test','exe',[...main,'/define:TEST','/main:Desk'])
 compile('RigStudio.Test','exe',[...main,'/define:TEST','/main:Studio'])
}else{
 compile('dk','exe',['/define:CLI','Engine.cs'])
 compile('DevKit','winexe',main)
 // Legacy shortcuts and file associations enter the same application.
 compile('RigStudio','winexe',['/define:STUDIO_LINK','Engine.cs'])
 fs.writeFileSync(path.join(__dirname,'node-path.txt'),process.execPath+'\n')
}
