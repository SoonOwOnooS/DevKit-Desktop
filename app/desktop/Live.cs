using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Collections.Generic;

internal static partial class Atmosphere {
 internal static void Tween(Animatable target,DependencyProperty prop,double end,int ms,double? start=null){
   if(Still){target.BeginAnimation(prop,null);target.SetValue(prop,end);return;}
   var a=new DoubleAnimation{From=start,To=end,Duration=TimeSpan.FromMilliseconds(ms),EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
   target.BeginAnimation(prop,a,HandoffBehavior.SnapshotAndReplace);
 }
 // Only animate the incoming content. The parent, focus and hit targets
 // remain live, and a second navigation replaces the previous clock.
 internal static void Shift(FrameworkElement item,double x,double y,int duration=200,double start=.62){
   item.BeginAnimation(UIElement.OpacityProperty,null);
   var p=new TranslateTransform();item.RenderTransform=p;
   if(Still)return;
   var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
   var time=TimeSpan.FromMilliseconds(duration);
   if(x!=0)p.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(x,0,time){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
   if(y!=0)p.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(y,0,time){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
   item.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(start,item.Opacity,TimeSpan.FromMilliseconds(duration*.80)){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
 }
 internal static void Reveal(FrameworkElement item){
   if(Still)return;
   item.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.72,1,TimeSpan.FromMilliseconds(128)){FillBehavior=FillBehavior.Stop});
 }
 internal static void Enter(FrameworkElement item,int delay=0){
   if(Still)return;
   var p=new TranslateTransform();item.RenderTransform=p;
   var easing=new CubicEase{EasingMode=EasingMode.EaseOut};
   p.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(10,0,TimeSpan.FromMilliseconds(325+delay)){EasingFunction=easing});
   item.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0.24,1,TimeSpan.FromMilliseconds(245+delay)){EasingFunction=easing});
 }
}
internal sealed class LivePortrait {
 internal event Action Asked;
 internal Func<bool> ChatVisible,ProfileVisible;
 internal HomeArt FrameArt;
 double framing,lastCameraTime;
 double[] shownBox;
 internal FrameworkElement DialFace,DialButton;
 int askTurn=-1;
 bool bridgePending;
 bool pickerOpen,nativeRequested;
 Action pickerReady;
 // DirectComposition sits above the entire WPF window. Hand the same
 // animated pose back to WPF before displaying a modal over the portrait.
 internal void LayerPicker(Action reveal){
   pickerOpen=reveal!=null;
   pickerReady=reveal;
   if(!listening||!nativeRequested&&!direct&&!bridgePending)RevealPicker();
   nextTick=0;
 }
 void RevealPicker(){
   var show=pickerReady;pickerReady=null;
   if(show!=null)show();
 }
 void Ask(){if(Asked!=null&&area.IsEnabled&&area.IsVisible)Asked();}
 readonly Grid area;
 readonly Image picture,poster;
 bool listening,pressedHere,direct;
 // Once the GPU owns presentation there is no reason to force WPF to
 // recompose the entire window just to collect the next pointer sample.
 readonly DispatcherTimer pulse=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(16)};
 void FeedMode(bool active,bool native){
    CompositionTarget.Rendering-=Render;
    pulse.Stop();
    if(!active)return;
    if(native)pulse.Start();else CompositionTarget.Rendering+=Render;
 }
 readonly bool composited;
 void Listen(bool on){
    if(on==listening)return;
    FeedMode(on,direct);
    if(!on){
      if(live!=null)live.Pause(direct?(Action<LiveFeed.Frame>)HoldFrame:null);
      nextTick=0;played=turn;direct=bridgePending=nativeRequested=false;
      RevealPicker();
    }
    listening=on;
 }
 // A paused sheet retains the last rig pose. Do not swap in the differently
 // framed launch image when the direct composition surface goes away.
 void HoldFrame(LiveFeed.Frame f){
    if(area.Dispatcher.HasShutdownStarted)return;
    area.Dispatcher.Invoke(new Action(()=>{
      if(done||listening||staticView||f==null)return;
      picture.BeginAnimation(UIElement.OpacityProperty,null);
      poster.BeginAnimation(UIElement.OpacityProperty,null);
      Present(f.result,f.view,true);resting=true;
    }),DispatcherPriority.Send);
 }
#if TEST
 internal bool HasCover{get{return !listening&&bitmap!=null&&picture.Opacity==1&&poster.Opacity==0;}}
#endif

 readonly Stopwatch clock=new Stopwatch();

 Window window;

 WriteableBitmap bitmap;
 double eyeX,eyeY,hitX=1010,hitY=520;
 bool done,failed,resting;
 bool staticView;
 void LayoutPoster(){
   double w=area.ActualWidth,h=area.ActualHeight;
   bool full=staticView&&framing==1;
   double scale=Math.Min(w*.54/1020,h/(full?3140:1240));
   poster.Width=2048*scale;poster.Height=3072*scale;
   poster.Margin=new Thickness(w*.722-1010*scale,full?52*scale:Math.Max(1,(h-1240*scale)*.37),0,0);
 }
 internal void StaticView(bool full){
   if(!Atmosphere.Still&&!failed)return;
   // Switching while paused must not wake the rendering thread or leave
   // the last frozen crop on screen.
   staticView=true;framing=full?1:0;
   if(FrameArt!=null)FrameArt.FrameOrbit(framing);
   LayoutPoster();
   poster.BeginAnimation(UIElement.OpacityProperty,null);picture.BeginAnimation(UIElement.OpacityProperty,null);
   poster.Opacity=1;picture.Opacity=0;
 }
 int turn,audibleTurn,played;
 public LivePortrait(Grid canvas,Image still,bool small){
   area=canvas;poster=still;composited=small;
   area.SizeChanged+=(s,e)=>LayoutPoster();
   pulse.Tick+=(s,e)=>Pump();
   picture=new Image{Stretch=Stretch.Fill,Opacity=0,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false};
   RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.NearestNeighbor);
   area.Children.Add(picture);
   // Only opaque character pixels accept the hair gesture. Menu controls have
   // their own higher layer and never send clicks to this sibling panel.
   area.MouseLeftButtonDown+=(s,e)=>{
     pressedHere=Hit(e.GetPosition(area),false);
     if(pressedHere){Atmosphere.Touch(area);e.Handled=true;}
   };
   area.MouseLeftButtonUp+=(s,e)=>{
     if(!pressedHere)return;
     pressedHere=false;bool held=Atmosphere.EndTouch(area);
     if(Tap(e.GetPosition(area),held))e.Handled=true;
   };
   area.MouseLeave+=(s,e)=>{pressedHere=false;Atmosphere.EndTouch(area);};
   area.Loaded+=(s,e)=>{if(done||window!=null)return;window=Window.GetWindow(area);if(window==null)return;
     window.PreviewMouseMove+=PointerMoved;window.Closed+=Close;window.StateChanged+=State;window.Activated+=State;window.Deactivated+=State;
     Atmosphere.Changed+=Settings;Settings();};
   area.IsEnabledChanged+=(s,e)=>State(s,e);
   area.IsVisibleChanged+=(s,e)=>State(s,e);
 }
 bool Tap(Point pt,bool held){
    if(!Hit(pt,true))return false;
    if(held)return true;
    // Every character tap moves the rig. Only the first one opens chat.
    bool open=ChatVisible==null||!ChatVisible();
    if(direct){audibleTurn=turn;if(open)askTurn=turn;}
    else{Atmosphere.Play("fabric");if(open)Ask();}
    return true;
 }
 internal bool SparkAt(UIElement relative,Point p,bool tap){
    if(!direct||!listening||live==null||area.ActualWidth<=1)return false;
    var q=relative.TranslatePoint(p,area);
    if(q.X<area.ActualWidth*.45||q.Y<0||q.Y>=area.ActualHeight)return false;
    double w=area.ActualWidth,h=area.ActualHeight,cw=Math.Min(w*.548,Math.Max(h*.974,w*.39)),l=Math.Max(w*.45,w*.722-cw/2);
    if(q.X<l||q.X>=l+cw)return false;
    double scale=PresentationSource.FromVisual(area).CompositionTarget.TransformToDevice.M11;
    live.SparkAt((int)((q.X-l)*scale),(int)(q.Y*scale),tap);return true;
 }
#if TEST
 internal void TestTap(bool inside){
   var pt=inside?new Point(area.ActualWidth*.722,area.ActualHeight*.37):new Point(area.ActualWidth*.46,3);
   var target=window.InputHitTest(area.TranslatePoint(pt,window)) as DependencyObject;
   if(inside&&(target==null||target!=area&&!area.IsAncestorOf(target)))throw new Exception("Character covered by "+target);
   SparkAt(area,pt,true);Tap(pt,false);
 }
 internal void SnapshotFreeze(bool paused){if(paused){Listen(false);clock.Stop();}else State(null,null);}
#endif
 internal bool Hit(Point pt,bool flick){
    if((Atmosphere.Still||failed||(!direct&&bitmap==null))&&poster.Source is BitmapSource&&poster.ActualWidth>0&&poster.ActualHeight>0){
      var at=area.TranslatePoint(pt,poster);var img=(BitmapSource)poster.Source;
      int px=(int)Math.Floor(at.X*img.PixelWidth/poster.ActualWidth),py=(int)Math.Floor(at.Y*img.PixelHeight/poster.ActualHeight);
      if(px<0||py<0||px>=img.PixelWidth||py>=img.PixelHeight)return false;
      byte[] rgba=new byte[8];img.CopyPixels(new Int32Rect(px,py,1,1),rgba,8,0);
      return rgba[3]>45;
    }
    if(direct&&area.ActualWidth>0&&area.ActualHeight>0){
      if(pt.X<area.ActualWidth*.45||pt.X>=area.ActualWidth)return false;
      var view=Sample(clock.Elapsed.TotalSeconds,false);
      double hitU=view.box[0]+(pt.X-view.left)*view.scale*view.box[2]/view.w,hitV=view.box[1]+pt.Y*view.scale*view.box[3]/view.h;
      if(flick)Flick(hitU,hitV);return true;
    }
    if(failed||Atmosphere.Still||bitmap==null||picture.ActualWidth<1||picture.ActualHeight<1)return false;
    var p=area.TranslatePoint(pt,picture);
    int x=(int)Math.Floor(p.X*bitmap.PixelWidth/picture.ActualWidth),y=(int)Math.Floor(p.Y*bitmap.PixelHeight/picture.ActualHeight);
    if(x<0||x>=bitmap.PixelWidth||y<0||y>=bitmap.PixelHeight)return false;
    byte[] pixel=new byte[4];bitmap.CopyPixels(new Int32Rect(x,y,1,1),pixel,4,0);
    if(pixel[3]<45)return false;
    if(flick&&shownBox!=null)Flick(shownBox[0]+p.X*shownBox[2]/picture.ActualWidth,shownBox[1]+p.Y*shownBox[3]/picture.ActualHeight);
    return true;
 }
 void Settings(){
   if(Atmosphere.Still){Listen(false);clock.Stop();}
   else State(null,null);
 }
 void State(object sender,object e){
   if(window==null||done||failed||Atmosphere.Still)return;
   if(area.IsVisible&&area.IsEnabled&&window.WindowState!=WindowState.Minimized){staticView=false;clock.Start();Listen(true);}
   else {clock.Stop();Listen(false);}
 }
 void Close(object sender,EventArgs e){
   window.PreviewMouseMove-=PointerMoved;done=true;Listen(false);clock.Stop();Atmosphere.Changed-=Settings;
   window.StateChanged-=State;window.Activated-=State;window.Deactivated-=State;window.Closed-=Close;
   Release();
 }
 internal void Release(){
   if(live!=null){live.Dispose();live=null;}
#if TEST
   if(channel!=null){channel.Dispose();channel=null;}
#endif
 }
 internal void Flick(double x,double y){hitX=x;hitY=y;turn++;}
#if TEST
 internal int Frames,Impulses,Bridges;
 internal bool Direct{get{return direct;}}
 internal bool DialVisible;
 internal double Framing{get{return framing;}}
 internal bool InWindow{get{return direct?DialVisible:picture.Opacity==1&&bitmap!=null;}}
 internal string Device{get{return Desk.Adapter??"idle";}}
 internal void PreviewPointer(Point p,bool tap){
    double x=area.ActualWidth*.722,h=area.ActualHeight;
    double unit=Math.Max(1240/h,1060/Math.Max(1,picture.ActualWidth));
    Look(Math.Tanh((p.X-x)/Math.Max(1,area.ActualWidth*.28)*1.42),Math.Tanh((p.Y-1-461/unit)/Math.Max(1,h*.46)*1.26));
    if(tap&&(!Hit(p,true)||Hit(new Point(65,155),true)))throw new InvalidOperationException("Character alpha hit test");
 }
#endif
 internal void Look(double x,double y){eyeX=x;eyeY=y;}
 LiveFeed live;
 long renderStamp=-1;
 double nextTick;
 string adapter;
 void Render(object sender,EventArgs e){
   var stamp=((RenderingEventArgs)e).RenderingTime.Ticks;
   if(renderStamp==stamp||done||failed||!listening||area.ActualWidth<50||area.ActualHeight<50)return;
   renderStamp=stamp;
   // Rendering runs before WPF commits this frame. Give the copied pose one
   // full pass before acknowledging it to the native compositor.
   if(bridgePending){bridgePending=false;return;}
   Pump();
 }
 void PointerMoved(object sender,MouseEventArgs e){
   if(direct&&listening&&clock.Elapsed.TotalSeconds>=nextTick)Pump();
 }
 void Pump(){
   if(done||failed||!listening||area.ActualWidth<50||area.ActualHeight<50)return;
   try{
     if(live==null)live=new LiveFeed();
     var now=clock.Elapsed.TotalSeconds;
     bool active=window.IsActive||window.IsMouseOver;
#if TEST
     if(FrameReport.Active)active=true;
#endif
     double interval=live.software?1.0/16:active&&!pickerOpen?1.0/144:1.0/30;
     if(now+.0008>=nextTick){
       nextTick=Math.Max(now,nextTick)+interval;
       var v=Sample(now,false);v.interactive=active;nativeRequested=v.hwnd!=IntPtr.Zero;live.Submit(v);
     }
     var f=live.Take();
     if(f==null)return;
     if(f.error!=null)throw f.error;
     try{
       if(direct!=f.direct)FeedMode(true,f.direct);
       if(adapter!=f.adapter||direct!=f.direct){adapter=f.adapter;Desk.Adapter=adapter+(f.direct?" · DirectComposition":"");}
#if TEST
       DialVisible=f.direct&&f.view.dial!=null;
       Impulses=f.impulses;
       if(f.bridge)Bridges++;
       long start=Stopwatch.GetTimestamp();
#endif
       if(f.chime>played){
         played=f.chime;
         if(f.chime==audibleTurn&&turn==played){
           if(f.background)Atmosphere.Play("tap");
           else{Atmosphere.Play("fabric");if(played==askTurn&&(ChatVisible==null||!ChatVisible()))Ask();}
         }
       }
       if(f.direct){
         if(!direct){direct=true;resting=false;poster.BeginAnimation(UIElement.OpacityProperty,null);picture.BeginAnimation(UIElement.OpacityProperty,null);poster.Opacity=picture.Opacity=0;}
       }else{
         if(direct){resting=true;poster.Opacity=0;picture.Opacity=1;}
         if(f.bridge){bridgePending=true;resting=true;}
         direct=false;if(!Present(f.result,f.view,f.bridge))return;
         // A bridge frame still has its native counterpart on screen.
         // Only a regular bitmap frame confirms the surface was detached.
         if(!f.bridge&&f.view.hwnd==IntPtr.Zero)RevealPicker();
       }
#if TEST
       Frames++;FrameReport.Finished(f.inputMs,f.gpuMs,(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency);
#endif
     }finally{live.Recycle(f);}
   }catch(Exception ex){
     failed=true;Listen(false);Release();
     picture.BeginAnimation(UIElement.OpacityProperty,null);poster.BeginAnimation(UIElement.OpacityProperty,null);
     picture.Opacity=0;poster.Opacity=1;
     area.ToolTip="角色预览已暂停 · "+ex.GetBaseException().Message;
     try{Directory.CreateDirectory(Path.Combine(Engine.Root,"logs"));File.AppendAllText(Path.Combine(Engine.Root,@"logs\portrait.log"),DateTime.Now.ToString("s")+" "+ex.GetBaseException().Message+Environment.NewLine);}catch(Exception){}
   }
 }
 LiveFeed.Input Sample(double now,bool offline){
   double w=area.ActualWidth,h=area.ActualHeight,x=w*(.722);
   double cw=Math.Min(w*.548,Math.Max(h*.974,w*.39)),l=Math.Max(w*.45,x-cw/2);
   cw=Math.Min(cw,w-l);
   bool profile=ProfileVisible!=null&&ProfileVisible();
   // Run the same curve in reverse, even when the user switches mid-motion.
   double step=Math.Min(.096,Math.Max(0,now-lastCameraTime))/.65;
   lastCameraTime=now;
   framing=Math.Max(0,Math.Min(1,framing+(profile?step:-step)));
   if(FrameArt!=null)FrameArt.FrameOrbit(framing);
   double ease=CameraCurve(framing);
   double normal=Math.Max(1240,h*1060/cw);
   // Ease the magnification, keeping the same centre and the full rig alive.
   double worldHeight=normal*Math.Pow(Math.Max(1,3140/normal),ease),sw=worldHeight*cw/h;
   var box=new[]{1010-(x-l)*worldHeight/h,-worldHeight/h-52*ease,sw,worldHeight};
   var matrix=offline?Matrix.Identity:PresentationSource.FromVisual(area).CompositionTarget.TransformToDevice;
   double scale=Math.Min(matrix.M11,Math.Min(1450/cw,1610/h));
   int width=Math.Max(1,(int)Math.Round(cw*scale)),height=Math.Max(1,(int)Math.Round(h*scale));
   if(!offline){
     var p=Mouse.GetPosition(area);
     if(window.IsMouseOver)Look(Math.Tanh((p.X-x)/Math.Max(1,w*.28)*1.42),Math.Tanh((p.Y-h*(461-box[1])/worldHeight)/Math.Max(1,h*.46)*1.26));
     else Look(0,0);
   }
   IntPtr hwnd=IntPtr.Zero;int px=0,py=0;
   float[] dial=null;
   if(composited&&!offline&&!pickerOpen&&Math.Abs(matrix.M11-scale)<.001){
     hwnd=new System.Windows.Interop.WindowInteropHelper(window).Handle;
     var origin=area.TranslatePoint(new Point(l,0),window);
     px=(int)Math.Round(origin.X*scale);py=(int)Math.Round(origin.Y*scale);
     // Follow both the entrance translation and the hover scale in device pixels.
     if(DialFace!=null&&DialFace.IsVisible&&DialFace.ActualWidth>0){
       double half=DialFace.ActualWidth*.5;
       var center=DialFace.TranslatePoint(new Point(half,DialFace.ActualHeight*.5),window);
       var edge=DialFace.TranslatePoint(new Point(half*2,DialFace.ActualHeight*.5),window);
       double radius=(edge-center).Length*scale*.96;
       dial=new[]{(float)DialButton.Opacity,(float)(center.X*scale-px),(float)(center.Y*scale-py),(float)radius};
     }
   }
   return new LiveFeed.Input{hwnd=hwnd,dial=dial,folded=profile,x=px,y=py,t=now,aim=new double[]{eyeX,eyeY,hitX,hitY},turn=turn,audibleTurn=audibleTurn,covered=!direct&&!bridgePending&&picture.Opacity==1&&poster.Opacity==0,box=box,w=width,h=height,scale=scale,left=l,stamp=Stopwatch.GetTimestamp()};
 }
 internal static double CameraCurve(double phase){
   double t=Math.Max(0,Math.Min(1,(phase-.055)/.89));
   return t*t*t*(10+t*(6*t-15));
 }
 bool Present(RenderReply r,LiveFeed.Input v,bool offline){
    if(bitmap==null||bitmap.PixelWidth!=r.W||bitmap.PixelHeight!=r.H){
      bitmap=new WriteableBitmap(r.W,r.H,96,96,PixelFormats.Pbgra32,null);picture.Source=bitmap;
      picture.SnapsToDevicePixels=true;
    }
    if(offline)bitmap.Lock();else if(!bitmap.TryLock(new Duration(TimeSpan.Zero)))return false;
    try{
      if(bitmap.BackBufferStride!=r.W*4)throw new InvalidOperationException("Invalid bitmap stride");
      Marshal.Copy(r.buffer,0,bitmap.BackBuffer,r.W*r.H*4);
      bitmap.AddDirtyRect(new Int32Rect(0,0,r.W,r.H));
    }finally{bitmap.Unlock();}
    shownBox=v.box;
    double left=Math.Round(v.left*v.scale)/v.scale;
    if(picture.Width!=r.W/v.scale||picture.Height!=r.H/v.scale||picture.Margin.Left!=left){
      picture.Width=r.W/v.scale;picture.Height=r.H/v.scale;picture.Margin=new Thickness(left,0,0,0);
    }
    if(offline){picture.Opacity=1;poster.Opacity=0;return true;}
    if(!resting){
      resting=true;picture.Opacity=1;poster.Opacity=0;
      picture.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(130)){FillBehavior=FillBehavior.Stop});
      poster.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(130)){FillBehavior=FillBehavior.Stop});
    }
    return true;
 }
#if TEST
 StudioPipe channel;
 internal async Task Refresh(double frameTime){
   if(channel==null){
     bool gpu=Environment.GetEnvironmentVariable("DEVKIT_SOFTWARE")!="1";
     await Task.Run(()=>{channel=new StudioPipe(@"app\desktop\scene.cjs");channel.Ask(new{open=true,gpu,includeLegs=true});});
   }
   var v=Sample(frameTime,true);
   var r=await Task.Run(()=>channel.Ask(v.Request(channel.Accelerated,false)));
   Present(r,v,true);
 }
#endif
}
