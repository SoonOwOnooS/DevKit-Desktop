using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Web.Script.Serialization;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

// The workspace keeps its undo stack, file paths and current tab while on the desktop.
internal partial class Quick {
 DesktopPet pet;
 bool returnChat;
 Border petWait;
 void LoadingPet(bool on){
    if(petWait!=null){pad.Root.Children.Remove(petWait);petWait=null;}
    if(!on||!IsVisible)return;
    var row=new StackPanel{Orientation=Orientation.Horizontal};
    row.Children.Add(Theme.Icon("pet",17,"#874851"));
    var text=Theme.Text("正在打开桌宠…",13,"#643843",true);text.Margin=new Thickness(9,0,12,0);row.Children.Add(text);
    var cancel=Theme.Button(Theme.Icon("close",15,"#744451"),"取消进入桌宠",Theme.Ink("#F7E7E1"),7,LeavePet);
    cancel.Width=cancel.Height=26;row.Children.Add(cancel);
    petWait=new Border{Background=Theme.Ink("#FFFFFBF5"),BorderBrush=Theme.Ink("#D6AB96"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(12),Padding=new Thickness(13,8,9,8),Margin=new Thickness(0,0,0,68),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Child=row};
    Panel.SetZIndex(petWait,240);pad.Root.Children.Add(petWait);Atmosphere.Reveal(petWait);
 }
 internal void EnterPet(){
    if(pet!=null){pet.Recover();return;}
    if((studio!=null&&studio.Busy)||(tools!=null&&tools.Busy))return;
    returnChat=pad.Talking;
    try{
      pet=new DesktopPet(this);
      LoadingPet(true);pet.Start();
    }catch(Exception e){PetError(e);}
 }
 internal void PetReady(DesktopPet sender){
    if(sender!=pet)return;
    LoadingPet(false);
    if(returnChat)pad.CloseChat();
    Hide();
    pad.portrait.Release();
    // A direct --pet launch never loads the shell. Reuse its player if running.
    Atmosphere.StartMusic();
    if(returnChat)pet.Ask();
 }
 internal void LeavePet(){
    var old=pet;
    if(old==null)return;
    LoadingPet(false);
    pet=null;
    bool showChat=old.ChatOpen;
    if(!IsVisible)Show();
    old.Detach();
    if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
    if(ShowActivated)Activate();
    if((showChat||!old.WasReady&&returnChat)&&page=="home")pad.Ask();
 }
 internal void PetError(Exception error){
    LeavePet();
    if(!IsVisible)Show();
#if TEST
    testPetError=error;
#else
    MessageBox.Show(this,"桌宠启动失败，已返回工作台。\n"+error.GetBaseException().Message,Caption);
#endif
 }
 void DisposePet(){if(pet!=null){var old=pet;pet=null;old.Detach();}}
}

internal sealed class PetPrefs {
 public double Height{get;set;}
 public double Center{get;set;}
 public double Feet{get;set;}
 public bool Full{get;set;}
 public bool Pinned{get;set;}
 public bool HideInFullScreen{get;set;}
 public int Framing{get;set;}
 internal const double BaseHeight=420;
 public PetPrefs(){Height=BaseHeight;Full=false;Pinned=true;HideInFullScreen=true;}
 // 5.0 wrote Full=true even if the user had never selected a framing.
 internal static PetPrefs Decode(string json){
   var p=new JavaScriptSerializer().Deserialize<PetPrefs>(json)??new PetPrefs();
   if(p.Framing==0)p.Full=false;
   return p;
 }
 static readonly string file=System.IO.Path.Combine(Engine.Root,"pet-settings.json");
 internal static PetPrefs Load(){
#if !TEST
    try{if(File.Exists(file))return Decode(File.ReadAllText(file));}
    catch(Exception){}
#endif
    return new PetPrefs();
 }
 internal void Save(){
#if !TEST
    try{Framing=1;File.WriteAllText(file,new JavaScriptSerializer().Serialize(this));}
    catch(IOException){}catch(UnauthorizedAccessException){}
#endif
 }
}

internal sealed partial class DesktopPet:Window {
 readonly Quick shell;
 readonly PetPrefs prefs=PetPrefs.Load();
 readonly Grid art=new Grid{ClipToBounds=true};
 readonly Image image=new Image{Stretch=Stretch.Uniform,RenderTransformOrigin=new Point(0,0)};
 readonly DispatcherTimer tick=new DispatcherTimer(DispatcherPriority.Render);
 readonly Stopwatch elapsed=Stopwatch.StartNew();
 LiveFeed feed;
 WriteableBitmap bitmap;
 double[] box;
 int turn;
 double hitX=1010,hitY=470,dx=1,dy=1,activeUntil;
 bool ready,dead,pressed,dragged,paused;
 Point dragOrigin,startCorner,lastPointer;
 // The scale readout is always relative to the half-body portrait. A full
 // view shows more of the same rig, without making the face smaller at 85%.
 const double MinSize=PetPrefs.BaseHeight*.85,MaxSize=815,FullRatio=3110.0/1830;
 double ViewRatio{get{return prefs.Full?FullRatio:1;}}
 // WPF writes the pixel-aligned size back to Height at fractional DPI.
 // Round upwards once so the last wheel tick cannot slip below the limit.
 double MinimumHeight{get{return Math.Ceiling(MinSize*ViewRatio*dy-.00001)/dy;}}
 double Percent{get{double size=TargetSize;return size<=MinimumHeight+.01?85:size/ViewRatio*100/PetPrefs.BaseHeight;}}
 double ceiling;
 bool allowFull;
 bool CanShrink{get{return (zooming?zoomGoal:TargetSize)>MinimumHeight+.01;}}
 bool CanGrow{get{return (zooming?zoomGoal:TargetSize)<ceiling-.01;}}
 [DllImport("user32.dll")]static extern bool GetCursorPos(out Drawing.Point pt);
 static double Limit(double v,double low,double high){return Math.Max(low,Math.Min(v,high));}
 static bool Finite(double v){return !Double.IsNaN(v)&&!Double.IsInfinity(v);}
 Point Pointer(){
   Drawing.Point pt;
   return GetCursorPos(out pt)?new Point(pt.X/dx,pt.Y/dy):new Point(Left+Width*.5,Top+Height*.5);
 }
 Rect Work(Point p){
   var screen=Forms.Screen.FromPoint(new Drawing.Point((int)Math.Round(p.X*dx),(int)Math.Round(p.Y*dy)));
   var r=screen.WorkingArea;return new Rect(r.Left/dx,r.Top/dy,r.Width/dx,r.Height/dy);
 }
 internal DesktopPet(Quick parent){
   Night.Initialize(this);
   shell=parent;
   Title="莉莉娅丝 · 桌宠";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
   WindowStartupLocation=WindowStartupLocation.Manual;AllowsTransparency=true;Background=Brushes.Transparent;
   ShowActivated=false;ShowInTaskbar=false;Topmost=prefs.Pinned;Opacity=0;
   Content=art;
   art.Children.Add(portraitLayer);portraitLayer.Children.Add(image);
   art.Children.Add(print);
   image.RenderTransform=zoomTransform;Cursor=Cursors.Hand;
   RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
   SourceInitialized+=(s,e)=>{ScaleForScreen();Place();};
   Loaded+=(s,e)=>{if(!dead&&feed==null){feed=new LiveFeed(true);tick.Start();}};
   monitor.Tick+=ObserveScreen;
   tick.Interval=TimeSpan.FromMilliseconds(16);tick.Tick+=Step;
   PreviewMouseLeftButtonDown+=(s,e)=>{
     if(!ready||!Solid(BodyPoint(e)))return;
     SettleZoom(true);if(MenuOpen)Dismiss();
     pressed=CaptureMouse();dragged=false;dragOrigin=Pointer();startCorner=body.TopLeft;
     Atmosphere.Touch(art);e.Handled=true;
   };
   MouseMove+=(s,e)=>{if(pressed&&e.LeftButton==MouseButtonState.Pressed)Drag(Pointer());};
   PreviewMouseLeftButtonUp+=(s,e)=>{
     if(!pressed)return;
     var p=BodyPoint(e);bool click=!dragged&&Solid(p);
     pressed=false;ReleaseMouseCapture();bool held=Atmosphere.EndTouch(art);
     if(click)Tap(p,!held);else SavePosition();
     e.Handled=true;
   };
   LostMouseCapture+=(s,e)=>{pressed=false;Atmosphere.EndTouch(art);};
   PreviewMouseRightButtonDown+=(s,e)=>{if(!pressed&&Solid(BodyPoint(e))){if(Floating)Dismiss();else Menu();e.Handled=true;}};
   MouseWheel+=(s,e)=>{if(!pressed&&Solid(BodyPoint(e))){ResizePet(e.Delta>0?1.09:1/1.09);e.Handled=true;}};
   PreviewKeyDown+=(s,e)=>{
      if(e.Key==Key.Escape){if(Floating)Dismiss();else shell.LeavePet();e.Handled=true;}
      else if(e.Key==Key.Enter){Ask();e.Handled=true;}
      else if(e.Key==Key.Tab){shell.ActivateRoute("--all",null,true);e.Handled=true;}
   };
   Closing+=(s,e)=>{if(!dead){e.Cancel=true;Dispatcher.BeginInvoke(new Action(shell.LeavePet));}};
 }
 internal bool WasReady{get{return ready;}}
 internal void Start(){
   Show();
   Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=OnDisplay;
 }
 void ScaleForScreen(){
   var ps=PresentationSource.FromVisual(this);
   if(ps!=null){var m=ps.CompositionTarget.TransformToDevice;dx=m.M11;dy=m.M22;}
 }
 void OnDisplay(object sender,EventArgs e){
   Dispatcher.BeginInvoke(new Action(()=>{
     if(dead)return;
     ObserveScreen(null,null);
     if(concealed){displayChanged=true;return;}
     SettleZoom();ScaleForScreen();Place();
   }));
 }
 void SavePosition(){
   if(zooming){prefs.Pinned=Topmost;prefs.Save();return;}
   prefs.Center=body.Left+body.Width*.5;prefs.Feet=body.Bottom;prefs.Height=TargetSize;
   prefs.Pinned=Topmost;prefs.Save();
 }
 void Place(){
   ResetSway();
   if(!Finite(prefs.Height)||prefs.Height<1)prefs.Height=PetPrefs.BaseHeight*ViewRatio;
   if(!Finite(prefs.Center)||!Finite(prefs.Feet)||Math.Abs(prefs.Center)>150000||Math.Abs(prefs.Feet)>150000)prefs.Center=prefs.Feet=0;
   if(prefs.Center==0&&prefs.Feet==0){
     var r=Work(Pointer());prefs.Center=r.Right-26-prefs.Height*(prefs.Full?.2:.31);prefs.Feet=r.Bottom-10;
   }
   var area=Work(new Point(prefs.Center,prefs.Feet-18));
   ceiling=Math.Max(MinSize,Math.Min(area.Height,MaxSize));
   allowFull=ceiling>=MinSize*FullRatio;
   if(!allowFull&&prefs.Full){prefs.Full=false;prefs.Height/=FullRatio;}
   double size=Limit(prefs.Height,MinimumHeight,ceiling);
   changing=false;viewPhase=extent=prefs.Full?1:0;ClearPrint();
   body=new Rect(0,0,size*PetRatio,size);
   SetPosition(prefs.Center-body.Width*.5,prefs.Feet-size,area);
   SavePosition();activeUntil=elapsed.Elapsed.TotalSeconds+1;
 }
 void SetPosition(double x,double y,Rect bounds){
   body=new Rect(Limit(x,bounds.Left,bounds.Right-body.Width),Limit(y,bounds.Top,bounds.Bottom-body.Height),body.Width,body.Height);
   PositionSurface(bounds);DrawBody(body);
   PlacePane();
 }
 void Drag(Point p){
   if(!pressed)return;
   var delta=p-dragOrigin;
   if(!dragged&&delta.Length<4)return;
   var before=body.TopLeft;
   dragged=true;SetPosition(startCorner.X+delta.X,startCorner.Y+delta.Y,Work(p));
   // Accumulate only accepted drag motion. Zoom, framing and a pointer
   // pushing against a screen edge must never drive the pendulum.
   if(!paused&&!Atmosphere.Still)travel+=body.TopLeft-before;
   if(changing){Anchor();if(print.IsVisible)UpdatePrint();}
 }
 Vector travel,lean,velocity;
 double lastSway,trail,trailSpeed;
 bool showingSway;
 void ResetSway(){
   travel=lean=velocity=new Vector();trail=trailSpeed=0;
 }
 double[] AdvanceSway(double now){
   double dt=Limit(now-lastSway,1.0/240,.096);lastSway=now;
   if(paused||Atmosphere.Still){ResetSway();return null;}
   if(travel.LengthSquared==0&&lean.LengthSquared<.000004&&velocity.LengthSquared<.001&&
      Math.Abs(trail)<.002&&Math.Abs(trailSpeed)<.03){ResetSway();return null;}
   // Damped springs in screen space. Follow the same curve on the slower
   // software renderer, independently of mouse event coalescing.
   var target=new Vector(Math.Tanh(travel.X/(720*dt)),Math.Tanh(travel.Y/(850*dt)));
   travel=new Vector();
   int n=(int)Math.Ceiling(dt*180);
   double h=dt/n;
   for(int i=0;i<n;i++){
     velocity+=((target-lean)*400-velocity*23)*h;
     lean+=velocity*h;
     trailSpeed+=((lean.X-trail)*225-trailSpeed*16)*h;
     trail+=trailSpeed*h;
   }
   return new[]{Limit(lean.X,-1,1),Limit(lean.Y,-1,1),Limit(trail,-1,1)};
 }
 void ChangeBody(){
   if(!prefs.Full&&!allowFull)return;
   SettleZoom(true);
   if(!changing){Anchor();baseSize=CanShrink?body.Height/ViewRatio:MinSize;}
   prefs.Full=!prefs.Full;
   changing=true;frameTime=elapsed.Elapsed.TotalSeconds;activeUntil=frameTime+1;
   tick.Interval=TimeSpan.FromMilliseconds(16);
   SavePosition();
 }
 void ResetLocation(){
    SettleZoom();
    prefs.Height=PetPrefs.BaseHeight;prefs.Full=false;prefs.Center=prefs.Feet=0;Place();
 }
 bool Solid(Point p){
   if(bitmap==null||p.X<0||p.Y<0||p.X>=body.Width||p.Y>=body.Height)return false;
   if(print.IsVisible&&!print.Contains(p,body))return false;
   int x=(int)((crop.X+p.X/zoomTransform.Matrix.M11)*bitmap.PixelWidth/box[2]);
   int y=(int)((crop.Y+p.Y/zoomTransform.Matrix.M22)*bitmap.PixelHeight/box[3]);
   if(x<0||x>=bitmap.PixelWidth||y<0||y>=bitmap.PixelHeight)return false;
   var a=new byte[4];bitmap.CopyPixels(new Int32Rect(x,y,1,1),a,4,0);return a[3]>32;
 }
 void Tap(Point p,bool talk){
   hitX=box[0]+crop.X+p.X/zoomTransform.Matrix.M11;hitY=box[1]+crop.Y+p.Y/zoomTransform.Matrix.M22;
   turn++;Atmosphere.Play("fabric");activeUntil=elapsed.Elapsed.TotalSeconds+2;
   if(talk&&!ChatOpen)Ask();
 }
 void Step(object sender,EventArgs e){
   if(dead||concealed||feed==null)return;
   try{
     var f=feed.Take();
     bool wide=changing||prefs.Full;
     if(f!=null&&f.error==null&&(f.view.box[3]==3110)!=wide){feed.Recycle(f);f=null;}
     if(f!=null){
       try{
         if(f.error!=null)throw f.error;
         var r=f.result;
         if(bitmap==null||bitmap.PixelWidth!=r.W||bitmap.PixelHeight!=r.H){
           bitmap=new WriteableBitmap(r.W,r.H,96*dx,96*dy,PixelFormats.Pbgra32,null);
           image.Source=bitmap;
         }
         bitmap.WritePixels(new Int32Rect(0,0,r.W,r.H),r.buffer,r.W*4,0);
         showingSway=f.view.sway!=null;
         bool newView=box==null||box[3]!=f.view.box[3];
         box=f.view.box;
         if(newView)DrawBody(body);
#if TEST
         rendered++;lastAim=f.view.aim;lastBlink=r.blink;device=f.adapter;
#endif
         if(!ready){
           ready=true;InstallTray();shell.PetReady(this);MonitorScreen();Opacity=1;
           Atmosphere.Reveal(art);
         }
       }finally{if(feed!=null)feed.Recycle(f);}
     }
     if(dead||concealed)return;
     var now=elapsed.Elapsed.TotalSeconds;
     if(!ready&&now>24)throw new TimeoutException("未收到桌宠画面。");
     Point p=Pointer();
     if(changing)AdvanceView(now);
     wide=changing||prefs.Full;
     double[] region=wide?new[]{392.0,-30,1240,3110}:new[]{448.0,-10,1130,1830};
     var area=body;
     var eye=new Point(area.X+(1015-ViewX)*area.Width/ViewWidth,area.Y+(470-ViewY)*area.Height/ViewHeight);
     var diff=p-eye;
     if((p-lastPointer).Length>1&&diff.Length<620)activeUntil=now+.48;
     lastPointer=p;
     var sway=AdvanceSway(now);
     bool moving=sway!=null||changing||VoiceOutput.Playing||pressed||now<activeUntil;
     double interval=!ready?30:paused?150:feed.software?(moving?48:92):moving?16:48;
     if(tick.Interval.TotalMilliseconds!=interval)tick.Interval=TimeSpan.FromMilliseconds(interval);
     // Keep a single render target during the reveal. Half-body idle frames
     // return to the smaller texture once the lower part is fully clipped.
     double renderHeight=changing?baseSize*FullRatio:body.Height;
     var scale=Math.Min(1,1300/(renderHeight*dy));
     bool hold=(zooming||changing)&&bitmap!=null&&box[3]==region[3];
     int width=hold?bitmap.PixelWidth:Math.Max(1,(int)Math.Round(renderHeight*region[2]/region[3]*dx*scale));
     int height=hold?bitmap.PixelHeight:Math.Max(1,(int)Math.Round(renderHeight*dy*scale));
     if(paused&&!showingSway&&ready&&box[3]==region[3]&&bitmap.PixelWidth==width&&bitmap.PixelHeight==height)return;
     feed.Submit(new LiveFeed.Input{t=now,sway=sway,stamp=Stopwatch.GetTimestamp(),
       w=width,h=height,
       box=region,wide=paused?(bool?)null:prefs.Full,scale=dx*scale,turn=turn,aim=new[]{Math.Tanh(diff.X/265),Math.Tanh(diff.Y/205),hitX,hitY}});
   }catch(Exception ex){tick.Stop();Dispatcher.BeginInvoke(new Action(()=>{if(!dead)shell.PetError(ex);}));}
 }
 internal void Recover(){
   if(dead||!ready)return;
   RestorePet();PassThrough(false);if(!Floating)Menu();else pane.Activate();
 }
 internal void Detach(){
   if(dead)return;
   SettleZoom();dead=true;monitor.Stop();monitor.Tick-=ObserveScreen;tick.Stop();tick.Tick-=Step;Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=OnDisplay;
   Dismiss();DisposeTray();
   if(feed!=null){feed.Dispose();feed=null;}
   Close();
 }
}

