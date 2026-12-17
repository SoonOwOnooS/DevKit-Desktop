using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;

// Only the visual style is shared with the old renderer. In the main panel
// input goes directly from Win32 to the native compositor with no per-frame
// dispatch, WPF layout, hit testing or paint. Keep ordinary buttons for
// keyboard access, automation, and the fallback when no device is available.
internal sealed partial class Wheel {
 const string lib="DevKitRender48.dll";
 [DllImport(lib)]static extern IntPtr NewWheel(IntPtr hwnd,int w,int h,byte[] pixels,int size);
 [DllImport(lib)]static extern void EndWheel(IntPtr view);
 [DllImport(lib)]static extern int PlaceWheel(IntPtr view,int active,int flat,int index,double x,double y,double w,double h,double dpi);
 [DllImport(lib)]static extern int RollWheel(IntPtr view,int steps,int instant);
 [DllImport(lib)]static extern int WheelInput(IntPtr view,int px,int py,int down,int still);
 [DllImport("user32.dll")]static extern IntPtr SetCapture(IntPtr hwnd);
 [DllImport("user32.dll")]static extern IntPtr GetCapture();
 [DllImport("user32.dll")]static extern bool ReleaseCapture();
 const int tw=900,th=160;
 const string artwork=@"app\desktop\design\launch.cards";
 HwndSource source;
 IntPtr native;
 int down=-1,hover=-1;
 bool inPlace;
 internal bool Composed{get{return native!=IntPtr.Zero&&inPlace;}}
 readonly DispatcherTimer pressTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(410)};
 void EnableNative(){
   pressTimer.Tick+=(s,e)=>{pressTimer.Stop();if(down>=0&&hover==down&&source!=null&&GetCapture()==source.Handle)Atmosphere.Play("hold");};
   host.Loaded+=(s,e)=>RefreshPalette();
   host.Unloaded+=(s,e)=>Disable();
   host.IsVisibleChanged+=(s,e)=>Place();host.IsEnabledChanged+=(s,e)=>Place();
   host.SizeChanged+=(s,e)=>Place();
 }
 internal void RefreshPalette(){
     // The native atlas contains the light cards. Night uses the same live
     // vector buttons as a customised home screen.
     if(Night.On){Disable();return;}
     if(native!=IntPtr.Zero||Environment.GetEnvironmentVariable("DEVKIT_COMPOSITOR")=="bitmap"||Environment.GetEnvironmentVariable("DEVKIT_SOFTWARE")=="1")return;
#if TEST
     if(!FrameReport.Active&&!CheckNative)return;
#endif
     try{
       source=PresentationSource.FromVisual(host) as HwndSource;
       if(source==null||!(Window.GetWindow(host) is Quick)||items.Count!=5||!Standard)return;
       var data=new byte[tw*th*40];
       using(var file=File.OpenRead(Path.Combine(Engine.Root,artwork)))
       using(var input=new DeflateStream(file,CompressionMode.Decompress)){
          for(int off=0;off<data.Length;){int read=input.Read(data,off,data.Length-off);if(read==0)return;off+=read;}
       }
       native=NewWheel(source.Handle,tw,th,data,data.Length);
       if(native==IntPtr.Zero)return;
       source.AddHook(Receive);
       host.Opacity=0;
       host.IsHitTestVisible=false;
       Place();
     }catch(Exception){Disable();}
 }
 void Disable(){
   if(native==IntPtr.Zero)return;
   pressTimer.Stop();down=hover=-1;
   if(source!=null&&!source.IsDisposed)source.RemoveHook(Receive);
   EndWheel(native);native=IntPtr.Zero;source=null;inPlace=false;
   host.Opacity=1;host.IsHitTestVisible=true;Paint();
 }
 void Place(){
   if(native==IntPtr.Zero||source==null||source.IsDisposed)return;
   var active=host.IsVisible&&host.IsEnabled&&host.ActualWidth>1&&host.ActualHeight>1;
   var p=active?host.TranslatePoint(new Point(0,0),Window.GetWindow(host)):new Point(0,0);
   double dpi=source.CompositionTarget.TransformToDevice.M11;
   inPlace=active;hover=down=-1;pressTimer.Stop();
   if(PlaceWheel(native,active?1:0,flat?1:0,Selected,p.X*dpi,p.Y*dpi,host.ActualWidth,host.ActualHeight,dpi)==0)Disable();
 }
 bool NativeTurn(int step){
   if(!Composed)return false;
   if(RollWheel(native,step,Atmosphere.Still?1:0)==0){Disable();return false;}
   target=Index(target+step);position=target;
   return true;
 }
 IntPtr Receive(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
   if(!Composed||!host.IsEnabled||win==null||!win.IsEnabled)return IntPtr.Zero;
   if(msg==0x20A&&!flat){
     delta+=unchecked((short)(wp.ToInt64()>>16));
     int step=delta/120;delta-=step*120;
     if(step!=0)Turn(-step);
     handled=true;
#if TEST
     FrameReport.NativeInput();
#endif
     return IntPtr.Zero;
   }
   if(msg==0x215||msg==0x1f||msg==0x2a3){
      if(msg!=0x2a3){down=-1;pressTimer.Stop();}
      if(hover>=0)Atmosphere.Leave(items[hover].Button);
      hover=-1;WheelInput(native,-1,-1,down,1);return IntPtr.Zero;
   }
   if(msg!=0x200&&msg!=0x201&&msg!=0x202&&msg!=0x203)return IntPtr.Zero;
   int x=unchecked((short)lp.ToInt64()),y=unchecked((short)(lp.ToInt64()>>16));
   int hit=WheelInput(native,x,y,down,Atmosphere.Still?1:0);
   if(hit< -1){Disable();return IntPtr.Zero;}
   if(msg==0x200&&flat&&down<0){
     var screen=win.PointToScreen(new Point(0,0));screen.Offset(x,y);
     PointerAt(hit,screen);
   }
   if((hit>=0)!=(hover>=0))host.Dispatcher.BeginInvoke(new Action(()=>Mouse.UpdateCursor()),DispatcherPriority.Input);
   if(hover!=hit){
     if(hover>=0)Atmosphere.Leave(items[hover].Button);
     if(msg==0x200&&hit>=0&&down<0&&win.IsActive)
       Atmosphere.Hover(items[hit].Button);
   }
   hover=hit;
   if((msg==0x201||msg==0x203)&&hit>=0){
     down=hit;pressTimer.Stop();pressTimer.Start();SetCapture(hwnd);
     WheelInput(native,x,y,down,Atmosphere.Still?1:0);
     Atmosphere.Play("open");handled=true;
   }else if(msg==0x202&&down>=0){
     int click=down;down=-1;pressTimer.Stop();
     if(GetCapture()==hwnd)ReleaseCapture();
     WheelInput(native,x,y,-1,Atmosphere.Still?1:0);
     if(click==hit)host.Dispatcher.BeginInvoke(items[click].Open,DispatcherPriority.Normal);
     handled=true;
   }
   return IntPtr.Zero;
 }
#if TEST
 internal static bool CheckNative;
 internal void Bake(string file){
   using(var stream=File.Create(file))
   using(var compress=new DeflateStream(stream,CompressionLevel.Optimal)){
     foreach(var item in items){
       var panel=(Grid)item.Button.Content;
       foreach(Grid face in System.Linq.Enumerable.OfType<Grid>(panel.Children)){
          double old=face.Opacity;face.Opacity=1;
          var visual=new DrawingVisual();
          using(var ctx=visual.RenderOpen()){
             var brush=new VisualBrush(face){Stretch=Stretch.Fill,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,face.ActualWidth,face.ActualHeight)};
             ctx.DrawRectangle(brush,null,new Rect(0,0,tw,th));
          }
          var img=new RenderTargetBitmap(tw,th,96,96,PixelFormats.Pbgra32);img.Render(visual);
          var data=new byte[tw*th*4];img.CopyPixels(data,tw*4,0);
          if(data[(th/2*tw+tw/2)*4+3]<180)throw new Exception("Empty menu art");
          compress.Write(data,0,data.Length);face.Opacity=old;
       }
     }
   }
 }
 internal void NativeCheck(){
    if(!Composed)return;
    var pt=host.TranslatePoint(new Point(host.ActualWidth*.5,host.ActualHeight*.5),win);
    double dpi=source.CompositionTarget.TransformToDevice.M11;
    int index=WheelInput(native,(int)(pt.X*dpi),(int)(pt.Y*dpi),-1,1);
    if(!flat&&index!=Selected)throw new Exception("Native wheel hit "+index+" expected "+Selected);
    WheelInput(native,-1,-1,-1,1);
    Console.WriteLine("PASS native wheel hit "+index);
 }
#endif
}
