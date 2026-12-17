using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

internal sealed partial class PaintPage {
 // One contact owns a stroke until release. In particular a promoted
 // mouse capture change must never end a pen stroke, or vice versa.
 enum InputRoute { None, Mouse, Stylus, Ink }
 InputRoute contact;
 int contactId;
 int lastMeter;
 bool sideButton;
 HwndSource inkSource;
 static bool IsTouch(StylusDevice d){return d!=null&&d.TabletDevice!=null&&d.TabletDevice.Type==TabletDeviceType.Touch;}
 bool OnCanvas(Point pos){
   if(!view.IsVisible||!view.IsEnabled||Busy||sheet!=null||!new Rect(view.RenderSize).Contains(pos))return false;
   // Leave overlays (crop controls, menus, dialogs) to WPF.
   var hit=owner.InputHitTest(view.TranslatePoint(pos,owner)) as DependencyObject;
   return hit==view||hit==paper||hit==planes||hit is Visual&&paper.IsAncestorOf(hit);
 }
 void BeginContact(InputRoute from,int id,Point pos,double force,bool erase,bool side,bool pan=false){
   if(contact!=InputRoute.None||drag||sizing||Busy||sheet!=null)return;
   contact=from;contactId=id;sideButton=side;
   if(side)StartBrushSize(pos);
   else BeginStroke(pos,force,pan,erase);
   lastMeter=Environment.TickCount-100;
   Meter(force);
 }
 void Meter(double value){
   if(!drag||active==Tool.Pan||active==Tool.Move||active==Tool.Rect||active==Tool.Lasso||active==Tool.Crop)return;
   int now=Environment.TickCount;
   if(unchecked(now-lastMeter)<55)return;
   lastMeter=now;
   if(alphaLock.IsChecked==true&&!maskMode&&Layer.w==1&&Layer.h==1&&Layer.pixels[3]==0){Say("空白层已锁透明，按 Shift + L 解锁");return;}
   if(contact==InputRoute.Mouse){Say("鼠标输入  ·  固定笔径");return;}
   Say((contact==InputRoute.Ink?"Windows Ink":"数位笔")+(pressure.IsChecked==true?"  ·  笔压 "+Math.Round(value*100)+"%":"  ·  笔压已关"));
 }
 void ContinueContact(InputRoute from,int id,Point pos,double force){
   if(contact!=from||contactId!=id)return;
   if(sideButton){if(sizing)DragBrushSize(pos);return;}
   if(drag){Travel(pos,force);Meter(force);}
 }
 void EndContact(InputRoute from,int id,bool cancelSize=false){
   if(contact!=from||contactId!=id)return;
   contact=InputRoute.None;sideButton=false;
   if(sizing)EndBrushSize(cancelSize);else FinishStroke();
   if(view.IsMouseCaptured)view.ReleaseMouseCapture();
   if(view.IsStylusCaptured)view.ReleaseStylusCapture();
 }
 void EndInput(){
   if(contact!=InputRoute.None)EndContact(contact,contactId,true);
   else if(drag)FinishStroke();
 }
 void WireInput(){
   Stylus.SetIsPressAndHoldEnabled(view,false);Stylus.SetIsFlicksEnabled(view,false);
   Stylus.SetIsTapFeedbackEnabled(view,false);Stylus.SetIsTouchFeedbackEnabled(view,false);
   view.Loaded+=(s,e)=>{
     var next=PresentationSource.FromVisual(view) as HwndSource;
     if(inkSource!=next&&next!=null){inkSource=next;next.AddHook(PenMessage);}
   };
   view.Unloaded+=(s,e)=>{
     if(inkSource!=null&&!inkSource.IsDisposed)inkSource.RemoveHook(PenMessage);
     inkSource=null;EndInput();
   };
   IsVisibleChanged+=(s,e)=>{if(!IsVisible)EndInput();};
   owner.Deactivated+=(s,e)=>EndInput();
   view.MouseLeave+=(s,e)=>ring.Visibility=rim.Visibility=Visibility.Hidden;
   view.MouseDown+=(s,e)=>{
     if(IsTouch(e.StylusDevice))return;
     if(contact!=InputRoute.None){e.Handled=true;return;}
     if(e.ChangedButton!=MouseButton.Left&&e.ChangedButton!=MouseButton.Middle&&e.ChangedButton!=MouseButton.Right)return;
     // Some drivers deliver only promoted mouse events, with a non-null StylusDevice.
     BeginContact(InputRoute.Mouse,(int)e.ChangedButton,e.GetPosition(view),1,false,e.ChangedButton==MouseButton.Right,e.ChangedButton==MouseButton.Middle);
     if(drag||sizing)view.CaptureMouse();else EndContact(InputRoute.Mouse,(int)e.ChangedButton);
     e.Handled=true;
   };
   view.MouseMove+=(s,e)=>{
     if(contact==InputRoute.Mouse)ContinueContact(InputRoute.Mouse,contactId,e.GetPosition(view),1);
     else if(contact==InputRoute.None&&!drag)Travel(e.GetPosition(view),1);
   };
   view.MouseUp+=(s,e)=>{
     if(contact==InputRoute.Mouse){EndContact(InputRoute.Mouse,(int)e.ChangedButton);e.Handled=true;}
   };
   view.LostMouseCapture+=(s,e)=>{if(!view.IsMouseCaptured)EndContact(InputRoute.Mouse,contactId,true);};
   view.PreviewStylusDown+=(s,e)=>{
     if(IsTouch(e.StylusDevice)||!OnCanvas(e.GetPosition(view)))return;
     if(contact!=InputRoute.None){e.Handled=true;return;}
     var pts=e.GetStylusPoints(view);
     if(pts.Count==0)return; // allow WPF to promote to a mouse event
     int id=e.StylusDevice.Id;
     bool barrel=false;
     foreach(StylusButton button in e.StylusDevice.StylusButtons)
       if(button.Guid==StylusPointProperties.BarrelButton.Id&&button.StylusButtonState==StylusButtonState.Down)barrel=true;
     BeginContact(InputRoute.Stylus,id,pts[0].ToPoint(),Force(pts[0]),e.StylusDevice.Inverted,barrel);
     for(int i=1;i<pts.Count;i++)ContinueContact(InputRoute.Stylus,id,pts[i].ToPoint(),Force(pts[i]));
     if(drag||sizing)e.StylusDevice.Capture(view);else EndContact(InputRoute.Stylus,id);
     e.Handled=true;
   };
   view.PreviewStylusMove+=(s,e)=>{
     if(contact!=InputRoute.Stylus)return;
     foreach(var p in e.GetStylusPoints(view))ContinueContact(InputRoute.Stylus,e.StylusDevice.Id,p.ToPoint(),Force(p));
     e.Handled=true;
   };
   view.PreviewStylusUp+=(s,e)=>{
     if(contact!=InputRoute.Stylus)return;
     EndContact(InputRoute.Stylus,e.StylusDevice.Id);e.Handled=true;
   };
   view.LostStylusCapture+=(s,e)=>{if(!view.IsStylusCaptured)EndContact(InputRoute.Stylus,e.StylusDevice.Id,true);};
 }
 // Read WM_POINTER before promotion. Screen pixels are mapped into the
 // same WPF view coordinates as the mouse, including DPI and window origin.
 const int PenDown=0x246,PenUpdate=0x245,PenUp=0x247,CaptureChanged=0x24c;
 [StructLayout(LayoutKind.Sequential)]
 struct PointerInfo {
   public uint type,id,frame,flags;
   public IntPtr device,window;
   public int x,y,hx,hy,rx,ry,rhx,rhy;
   public uint time,history;
   public int input;
   public uint keys;
   public ulong counter;
   public uint change;
 }
 [StructLayout(LayoutKind.Sequential)]
 struct PenPacket {
   public PointerInfo pointer;
   public uint penFlags,mask,pressure,rotation;
   public int tiltX,tiltY;
 }
 [DllImport("user32.dll")] static extern bool GetPointerPenInfo(uint id,out PenPacket packet);
 [DllImport("user32.dll")] static extern bool GetPointerPenInfoHistory(uint id,ref uint count,[Out] PenPacket[] history);
 readonly PenPacket[] packets=new PenPacket[64];
 double PenWeight(PenPacket p){
   if(pressure.IsChecked!=true||(p.mask&1)==0)return 1;
   return Clamp(p.pressure/1024.0,.025,1);
 }
 void InkPoint(int id,PenPacket p,bool first){
   var pos=view.PointFromScreen(new Point(p.pointer.x,p.pointer.y));
   if(first)BeginContact(InputRoute.Ink,id,pos,PenWeight(p),(p.penFlags&6)!=0,(p.penFlags&1)!=0);
   else if((p.pointer.flags&4)!=0)ContinueContact(InputRoute.Ink,id,pos,PenWeight(p));
 }
 IntPtr PenMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr lp,ref bool handled){
   if(msg!=PenDown&&msg!=PenUpdate&&msg!=PenUp&&msg!=CaptureChanged)return IntPtr.Zero;
   int id=(int)(w.ToInt64()&65535);
   if(msg==CaptureChanged){EndContact(InputRoute.Ink,id,true);return IntPtr.Zero;}
   if(msg!=PenDown&&(contact!=InputRoute.Ink||contactId!=id))return IntPtr.Zero;
   PenPacket p;
   if(!GetPointerPenInfo((uint)id,out p)){
     if(msg==PenUp)EndContact(InputRoute.Ink,id);
     return IntPtr.Zero;
   }
   if(msg==PenDown){
     if(contact!=InputRoute.None||!OnCanvas(view.PointFromScreen(new Point(p.pointer.x,p.pointer.y))))return IntPtr.Zero;
     InkPoint(id,p,true);
   }else if((p.pointer.flags&0x8000)==0){
     uint count=(uint)packets.Length;
     if(p.pointer.history>1&&GetPointerPenInfoHistory((uint)id,ref count,packets)){
       // The API gives the most recent sample first.
       for(int i=(int)Math.Min(count,(uint)packets.Length)-1;i>=0;i--)InkPoint(id,packets[i],false);
     }else InkPoint(id,p,false);
   }
   if(msg==PenUp||(p.pointer.flags&0x8000)!=0||msg==PenUpdate&&(p.pointer.flags&4)==0)EndContact(InputRoute.Ink,id,msg!=PenUp);
   handled=true;return IntPtr.Zero;
 }
}
