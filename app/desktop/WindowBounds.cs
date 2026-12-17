using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls.Primitives;
using System.Runtime.InteropServices;

internal partial class Quick {
 const int WM_GETMINMAXINFO=0x24;
 [StructLayout(LayoutKind.Sequential)] struct XY {public int x,y;}
 [StructLayout(LayoutKind.Sequential)] struct Bounds {public int left,top,right,bottom;}
 [StructLayout(LayoutKind.Sequential)] struct Info {public int size;public Bounds monitor,work;public int flags;}
 [StructLayout(LayoutKind.Sequential)] struct Limits {public XY reserved,maxSize,position,minTrack,maxTrack;}
 [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd,int flags);
 [DllImport("user32.dll",EntryPoint="GetMonitorInfoW")] static extern bool QueryMonitor(IntPtr display,ref Info info);
 bool full,returnMax;
 internal bool FullScreen{get{return full;}}
 // Windows requests monitor-relative positions in physical pixels here. In
 // particular, the taskbar need not be at the bottom of the primary display.
 IntPtr WindowMessage(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled){
   if(msg==WM_GETMINMAXINFO){
     var screen=new Info{size=Marshal.SizeOf(typeof(Info))};
     if(QueryMonitor(MonitorFromWindow(hwnd,2),ref screen)){
       var rect=full?screen.monitor:screen.work;
       var data=(Limits)Marshal.PtrToStructure(lParam,typeof(Limits));
       data.position.x=rect.left-screen.monitor.left;
       data.position.y=rect.top-screen.monitor.top;
       data.maxSize.x=rect.right-rect.left;
       data.maxSize.y=rect.bottom-rect.top;
       data.maxTrack=data.maxSize;
       Marshal.StructureToPtr(data,lParam,false);handled=true;
     }
   }
   return IntPtr.Zero;
 }
 // Move only while the title bar holds capture. A release never queues
 // another cursor sample or starts an OS move/settle animation.
 [DllImport("user32.dll")]static extern bool GetCursorPos(out XY point);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr handle,IntPtr order,int x,int y,int w,int h,uint flags);
 void MoveClient(int x,int y){
   SetWindowPos(new WindowInteropHelper(this).Handle,IntPtr.Zero,x,y,0,0,0x0001|0x0004|0x0010);
 }
 internal void TitleGrip(FrameworkElement header){
   XY origin=new XY();Point corner=new Point();bool moving=false,started=false;
   header.MouseLeftButtonDown+=(s,e)=>{
     if(e.ClickCount==2){Expand();e.Handled=true;return;}
     if(full||e.ButtonState!=System.Windows.Input.MouseButtonState.Pressed||!GetCursorPos(out origin))return;
     corner=PointToScreen(new Point(0,0));started=false;
     moving=header.CaptureMouse();e.Handled=moving;
   };
   header.MouseMove+=(s,e)=>{
     if(!moving||!header.IsMouseCaptured||e.LeftButton!=System.Windows.Input.MouseButtonState.Pressed)return;
     XY point;if(!GetCursorPos(out point))return;
     int dx=point.x-origin.x,dy=point.y-origin.y;
     if(!started&&Math.Abs(dx)+Math.Abs(dy)<4)return;
     if(!started&&WindowState==WindowState.Maximized){
       double scale=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
       double ratio=(origin.x-corner.X)/(ActualWidth*scale);
       double restored=RestoreBounds.Width;WindowState=WindowState.Normal;
       corner.X=origin.x-restored*scale*ratio;
     }
     started=true;
     MoveClient((int)Math.Round(corner.X+dx),(int)Math.Round(corner.Y+dy));
     e.Handled=true;
   };
   header.MouseLeftButtonUp+=(s,e)=>{
     if(!moving)return;
     moving=false;header.ReleaseMouseCapture();e.Handled=true;
   };
   header.LostMouseCapture+=(s,e)=>{if(!header.IsMouseCaptured)moving=false;};
 }
 void SetupBounds(){
   SourceInitialized+=(s,e)=>HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(WindowMessage);
   StateChanged+=(s,e)=>{
     if(WindowState==WindowState.Minimized)return;
     if(WindowState==WindowState.Normal)full=false;
     foreach(var child in pad.Root.Children)if(child is Thumb)((Thumb)child).Visibility=WindowState==WindowState.Normal?Visibility.Visible:Visibility.Collapsed;
   };
 }
 internal void Expand(){
   full=false;
   WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
 }
 internal void ToggleFull(){
   bool enter=!full;
   if(enter)returnMax=WindowState==WindowState.Maximized;
   if(WindowState==WindowState.Maximized)WindowState=WindowState.Normal;
   full=enter;
   if(enter||returnMax)WindowState=WindowState.Maximized;
 }
}
