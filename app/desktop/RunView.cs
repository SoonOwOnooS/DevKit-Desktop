using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

internal sealed partial class Studio {
 // Playback has its own clock and canvas view. Only render requests see the runtime pose.
 bool running,paused,finished;
 double editorZoom,editorX,editorY,runFrom,runPosition,runElapsed,runTime,lastFrame,rate=1;
 int goal=-1,direction=1,revision;
 bool Animating{get{return running&&!paused&&(!finished||Bloom||state.effects.Values.Any(o=>o["enabled"]!=0));}}
 int liveInstance,hairTaps,blinks;
 double hitX=1010,hitY=520,lastTouch;
 internal bool InRun{get{return running;}}
 void SetupRun(){
   B("Run").Click+=(s,e)=>ToggleRun();
   B("Loop").Click+=(s,e)=>RunTo(-1);
   B("Rate").Click+=(s,e)=>{
     rate=rate==1?1.5:rate==1.5?2:rate==2?.5:1;
     B("Rate").Content=rate.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture)+"×";
   };
 }
 internal void ToggleRun(){
   if(info==null||busy)return;
   if(running){ExitRun();return;}
   CommitEffect();
   if(picked!=null||pan||Drawing||temporary!=null){Note("请先完成当前操作，或右键取消后再运行。");return;}
   Stop();if(zooming)FreezeCamera();
   if(EffectsMode)C("Idle").IsChecked=true;
   editorZoom=zoom;editorX=centerX;editorY=centerY;
   runPosition=Slider("Pose").Value;running=true;runTime=0;liveInstance++;hairTaps=blinks=0;
   SetRunLayout(true);RunTo(-1);
   Fit(Bloom);
   Note(Bloom?"移动鼠标引导视线  ·  点击角色摆动头发  ·  B 眨眼  ·  空格暂停  ·  Esc 返回编辑":"运行中   ·   空格暂停或继续   ·   滚轮缩放   ·   Esc 返回编辑");
 }
 void SetRunLayout(bool on){
   bool old=sync;sync=true;
   foreach(var k in new[]{"Left","Right","EditFiles","Export","Save","Focus","Isolate"})
     G<FrameworkElement>(k).Visibility=Show(!on&&(k!="Isolate"||mode=="bones")&&(k!="Focus"||mode!="character"));
   G<StackPanel>("RunBar").Visibility=Show(on);
   B("Run").Content=on?"■  停止运行":"▶  运行";
   B("Run").ToolTip=on?"返回编辑  ·  Esc / F5":"运行当前工程  ·  F5";
   var surface=G<Grid>("WorkSurface");
   Grid.SetColumn(surface,on?0:1);Grid.SetColumnSpan(surface,on?3:1);
   var zoomBar=G<StackPanel>("ZoomBar");zoomBar.HorizontalAlignment=on?HorizontalAlignment.Right:HorizontalAlignment.Center;
   zoomBar.Margin=new Thickness(0,0,on?16:0,12);B("Upper").Content=on&&Bloom?"半身":"默认";
   marks.Visibility=Show(!on);TimelineTools();SyncClips();
   ui.UpdateLayout();sync=old;
 }
 internal void ExitRun(){
   if(!running)return;
   if(pan)ReleasePan();
   running=zooming=false;revision++;
   if(EffectsMode){liveInstance++;hairTaps=blinks=0;tryUntil=0;previewStart=clock.Elapsed.TotalSeconds;}
   SetRunLayout(false);
   zoom=editorZoom;centerX=editorX;centerY=editorY;
   Stop();Update(state);Note("已返回编辑  ·  "+L("Tip").Text);Redraw();
 }
 void RunTo(int target,bool instant=false){
   if(!running)return;
   revision++;goal=target;runElapsed=0;runFrom=instant?target:runPosition;
   direction=target==0||runFrom>=100?-1:1;
   finished=instant||runFrom==goal;
   paused=false;lastFrame=clock.Elapsed.TotalSeconds;
   if(instant)runPosition=target;
   RunCaption();Redraw();
 }
 void RunCaption(){
   B("Play").Content=paused?"▶  继续":finished?"▶  播放":"Ⅱ  暂停";
   B("Loop").Background=Theme.Ink(goal<0?"#FFDFAC":"#61434D");
   B("Loop").Foreground=goal<0?Theme.Ink("#583032"):System.Windows.Media.Brushes.White;
 }
#if TEST
 internal async System.Threading.Tasks.Task CheckRunCanvas(){
   await Load(System.IO.Path.Combine(Engine.Root,@"tools\bones\examples\layers.psd"));await Flush();
   if(Bloom||info==null||info.layers.Length!=3)throw new Exception("Missing test layers");
   double prevZoom=zoom,px=centerX,py=centerY;
   ToggleRun();ui.UpdateLayout();
   double full=zoom;
   if(ui.FindName("Detail")!=null||!B("Fit").IsVisible||!B("Plus").IsVisible||!B("Loop").IsVisible||!B("Rate").IsVisible)
     throw new Exception("Unexpected playback controls");
   B("Plus").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   AdvanceZoom(lastZoom+.1);
   if(zoom<=full)throw new Exception("Playback zoom");
   B("Fit").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   if(zoom!=full||zooming)throw new Exception("Playback fit");
   BeginPan(Center,MouseButton.Right);EndPan(Center+new Vector(30,20));
   if(centerX==info.width*.5||centerY==info.height*.5)throw new Exception("Playback pan");
   ExitRun();
   if(zoom!=prevZoom||centerX!=px||centerY!=py||dirty)throw new Exception("Playback changed editor");
   Console.WriteLine("PASS 2D playback controls, zoom, full canvas, right drag and editor restore");
 }
#endif
 void PauseRun(){
   if(finished){RunTo(-1);return;}
   paused=!paused;lastFrame=clock.Elapsed.TotalSeconds;RunCaption();Redraw();
 }
 internal void BlinkNow(){
   if((!running&&!LiveEdit)||!Bloom||(running&&paused))return;
   blinks++;Redraw();
 }
 // Use the actual presented box rather than a zoom target that is still changing.
 bool RunPoint(Point p,out Point art,out int x,out int y){
   x=y=-1;art=new Point();
   if(bitmap==null||stage.ActualWidth<1||stage.ActualHeight<1||marks.box==null)return false;
   double w=bitmap.PixelWidth,h=bitmap.PixelHeight;
   double scale=Math.Min(stage.ActualWidth/w,stage.ActualHeight/h);
   double u=((p.X-stage.ActualWidth*.5)/scale+w*.5)/w,v=((p.Y-stage.ActualHeight*.5)/scale+h*.5)/h;
   art=new Point(marks.box[0]+u*marks.box[2],marks.box[1]+v*marks.box[3]);
   x=(int)Math.Floor(u*w);y=(int)Math.Floor(v*h);
   return x>=0&&y>=0&&x<w&&y<h;
 }
 double[] PointerAim(){
   if(!Bloom&&!state.effects.Values.Any(o=>o["mode"]==4&&o["enabled"]!=0))return null;
   Point p;
#if TEST
   if(recordPointer.HasValue)p=recordPointer.Value;
   else
#endif
   {if(!window.IsMouseOver)return null;p=Mouse.GetPosition(stage);}
   Point world;int x,y;RunPoint(p,out world,out x,out y);
   return new[]{world.X,world.Y};
 }
#if TEST
 internal Point? recordPointer;
#endif
 void TouchHair(Point p){
   if((running&&paused)||(!Bloom&&!state.effects.Values.Any(o=>(o["mode"]==5||o["mode"]==6)&&o["enabled"]!=0)))return;
   Point world;int x,y;
   if(!RunPoint(p,out world,out x,out y))return;
   var pixel=new byte[4];bitmap.CopyPixels(new Int32Rect(x,y,1,1),pixel,4,0);
   if(pixel[3]<45)return;
   TapAt(world);
 }
 void TapAt(Point world){
   lastTouch=running?runTime:clock.Elapsed.TotalSeconds-previewStart;
   hitX=world.X;hitY=world.Y;hairTaps++;Atmosphere.Play("fabric");Redraw();
 }

 object RuntimeFrame(double now){
   if(!running)return null;
   double dt=paused?0:Math.Min(.12,Math.Max(0,now-lastFrame));lastFrame=now;
   runElapsed+=rate*dt;runTime+=dt*(Bloom?1:rate);
   return new{elapsed=runElapsed,origin=runFrom,goal,direction,dt=dt*rate,time=runTime,tapTime=hairTaps>0?(double?)(runTime-lastTouch):null,instance=liveInstance,aim=PointerAim(),tap=hairTaps,hitX,hitY,blink=blinks};
 }
 void UpdateRun(RenderReply r){
   // The worker keeps the authored pose separate from the run playhead.
   state=r.state;
   runPosition=r.runPose;
   if(r.finished!=finished){finished=r.finished;RunCaption();}
   bool old=sync;sync=true;Slider("Pose").Value=Math.Round(runPosition);
   L("Progress").Text=Math.Round(runPosition)+"%";sync=old;
 }
}
