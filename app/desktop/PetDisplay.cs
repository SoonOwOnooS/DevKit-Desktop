using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

internal sealed partial class DesktopPet {
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
 [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr window,out BoundsPx rect);
 [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr window,ref Drawing.Point point);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr window);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr window,StringBuilder name,int length);
 [StructLayout(LayoutKind.Sequential)]struct BoundsPx{internal int left,top,right,bottom;}
 readonly DispatcherTimer monitor=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(240)};
 bool concealed,displayChanged;
 int clearSamples;
 static bool Covers(Drawing.Rectangle client,Drawing.Rectangle screen){
   return client.Left<=screen.Left+2&&client.Top<=screen.Top+2&&
     client.Right>=screen.Right-2&&client.Bottom>=screen.Bottom-2;
 }
 // Compare the application content, not the outer frame of a maximized window.
 // Physical screen coordinates also work for monitors left of the primary one.
 static bool CoversMonitor(IntPtr window,Drawing.Rectangle screen){
   if(window==GetShellWindow()||IsIconic(window))return false;
   var name=new StringBuilder(64);
   GetClassName(window,name,name.Capacity);
   switch(name.ToString()){
     case "Progman":case "WorkerW":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":return false;
   }
   BoundsPx rect;var origin=new Drawing.Point();
   if(!GetClientRect(window,out rect)||!ClientToScreen(window,ref origin))return false;
   return Covers(new Drawing.Rectangle(origin.X,origin.Y,rect.right-rect.left,rect.bottom-rect.top),screen);
 }
 void ObserveScreen(object sender,EventArgs e){
   if(!ready||dead||!prefs.HideInFullScreen||pressed)return;
   var active=GetForegroundWindow();
   if(active==IntPtr.Zero)return;
   var self=new WindowInteropHelper(this).Handle;
   bool outside=active!=self&&(pane==null||active!=new WindowInteropHelper(pane).Handle);
   ObserveCover(outside&&CoversMonitor(active,Forms.Screen.FromHandle(self).Bounds));
 }
 void ObserveCover(bool covered){
   if(covered){
     clearSamples=0;
     if(concealed)return;
     concealed=true;
     ResetSway();
     SettleZoom();
     tick.Stop();feed.Pause();elapsed.Stop();
     if(MenuOpen)Dismiss();
     if(ChatOpen)pane.Hide();
     Hide();
   }else if(concealed&&++clearSamples>=3)RestorePet();
 }
 void RestorePet(){
   if(!concealed||dead)return;
   concealed=false;clearSamples=0;
   Show();
   if(displayChanged){displayChanged=false;ScaleForScreen();Place();}
   if(ChatOpen){
     bool activate=pane.ShowActivated;pane.ShowActivated=false;PlacePane();pane.Show();pane.ShowActivated=activate;
   }
   elapsed.Start();tick.Start();
 }
 void MonitorScreen(){
   monitor.Stop();
   if(!prefs.HideInFullScreen){RestorePet();return;}
#if TEST
   if(testHidden)return;
#endif
   ObserveScreen(null,null);monitor.Start();
 }

 // The transparent window keeps its allocation while the visible portrait
 // moves and scales independently inside it. No half-resized window frames.
 Rect body,surface,zoomBounds;
 Point BodyCenter{get{return new Point(body.Left+body.Width*.5,body.Top+body.Height*.5);}}
 bool zooming;
 double zoomStart,zoomGoal,zoomTime,zoomCenter,zoomFeet,zoomHeight;
 readonly MatrixTransform zoomTransform=new MatrixTransform();
 // The two crops share one coordinate system. Keep the last half-body
 // texture on screen until the first full-size pose has actually arrived.
 bool changing;
 double viewPhase,extent,frameTime,baseSize;
 double ViewWidth{get{return 1130+110*extent;}}
 double ViewHeight{get{return 1830+1280*extent;}}
 double ViewX{get{return 448-56*extent;}}
 double ViewY{get{return -10-20*extent;}}
 double PetRatio{get{return ViewWidth/ViewHeight;}}
 double TargetSize{get{return changing?Limit(baseSize*ViewRatio,MinimumHeight,ceiling):body.Height;}}
 readonly Canvas portraitLayer=new Canvas();
 readonly PrintMask print=new PrintMask();
 void ClearPrint(){
   portraitLayer.OpacityMask=null;print.Visibility=Visibility.Collapsed;
 }
 void UpdatePrint(){
   double reveal=viewPhase<.36?1-viewPhase/.36:Math.Max(0,(viewPhase-.45)/.55);
   print.Move(reveal,body,surface,baseSize);
   portraitLayer.OpacityMask=print.Mask;
 }
 readonly LinearGradientBrush edge=new LinearGradientBrush(Colors.White,Colors.Transparent,90);
 readonly RectangleGeometry viewport=new RectangleGeometry();
 Rect crop;
 void Anchor(){
   zoomCenter=BodyCenter.X;zoomFeet=body.Bottom;
   zoomBounds=Work(new Point(zoomCenter,zoomFeet-18));
 }
 void AdvanceView(double now){
   double step=Limit(now-frameTime,0,.055)/.92;frameTime=now;
   if(pressed||box==null||box[3]!=3110)return;
   if(Atmosphere.Still||paused)step=1;
   viewPhase=Limit(viewPhase+(prefs.Full?step:-step),0,1);
   // Only exchange the crop while every slice is closed. Both sides of
   // the transition are stationary, live portraits anchored at the feet.
   extent=LivePortrait.CameraCurve((viewPhase-.36)/.09);
   bool finished=viewPhase==(prefs.Full?1:0);
   double h=finished?TargetSize:Math.Min(ceiling,baseSize*ViewHeight/1830);
   changing=!finished;DrawBody(ZoomRect(h));
   if(finished){ClearPrint();SavePosition();}
   else UpdatePrint();
 }
 Rect ZoomRect(double height){
   double w=height*PetRatio;
   return new Rect(Limit(zoomCenter-w*.5,zoomBounds.Left,zoomBounds.Right-w),
     Limit(zoomFeet-height,zoomBounds.Top,zoomBounds.Bottom-height),w,height);
 }
 void PositionSurface(Rect bounds){
   // Align the transparent surface once. At 125% DPI WPF otherwise rounds
   // 815 DIP to 815.2 on creation, then every drag requests a resize.
   double w=Math.Min(bounds.Width,Math.Ceiling(ceiling*1130/1830*dx)/dx);
   double h=Math.Min(bounds.Height,Math.Ceiling(ceiling*dy)/dy);
   double x=Limit(body.Left+(body.Width-w)*.5,bounds.Left,bounds.Right-w);
   double y=Limit(body.Bottom-h,bounds.Top,bounds.Bottom-h);
   surface=new Rect(x,y,w,h);
   if(Width!=w)Width=w;if(Height!=h)Height=h;
#if TEST
   if(testHidden){x=-5200;y=-2800;}
#endif
   if(Left!=x)Left=x;if(Top!=y)Top=y;
 }
 void DrawBody(Rect rect){
   body=rect;zoomHeight=rect.Height;
   double w=box==null?ViewWidth:box[2],h=box==null?ViewHeight:box[3];
   if(image.Width!=w)image.Width=w;
   if(image.Height!=h)image.Height=h;
   crop=new Rect(box==null?0:ViewX-box[0],box==null?0:ViewY-box[1],ViewWidth,ViewHeight);
   viewport.Rect=crop;image.Clip=extent==1?null:viewport;
   if(extent!=1){
     edge.GradientStops[0].Offset=(crop.Bottom-165*(1-extent))/h;
     edge.GradientStops[1].Offset=crop.Bottom/h;
   }
   image.OpacityMask=extent==1?null:edge;
   double scale=rect.Height/ViewHeight;
   zoomTransform.Matrix=new Matrix(scale,0,0,scale,rect.Left-surface.Left-crop.X*scale,rect.Top-surface.Top-crop.Y*scale);
   UpdateSizeLabel();
 }
 Point BodyPoint(System.Windows.Input.MouseEventArgs e){
   var p=e.GetPosition(art);return new Point(p.X+surface.Left-body.X,p.Y+surface.Top-body.Y);
 }
 void ResizePet(double factor){
   double target=Limit((zooming?zoomGoal:TargetSize)*factor,MinimumHeight,ceiling);
   if(Math.Abs(target-(zooming?zoomGoal:TargetSize))<.01)return;
   if(!zooming){
     if(!changing)Anchor();
     zooming=true;
     if(!Atmosphere.Still)CompositionTarget.Rendering+=ZoomFrame;
   }
   zoomStart=changing?baseSize*ViewRatio:body.Height;zoomGoal=target;zoomTime=elapsed.Elapsed.TotalSeconds;
   if(Atmosphere.Still)SettleZoom();
 }
 void ApplyZoom(double height){
   if(changing)baseSize=height/ViewRatio;
   else DrawBody(ZoomRect(height));
 }
 void ZoomFrame(object sender,EventArgs e){
   if(!zooming)return;
   double t=(elapsed.Elapsed.TotalSeconds-zoomTime)/.22;
   if(t>=1){SettleZoom();return;}
   ApplyZoom(zoomStart+(zoomGoal-zoomStart)*(1-Math.Pow(1-t,3)));
 }
 void SettleZoom(bool atCurrentSize=false){
   if(!zooming)return;
   CompositionTarget.Rendering-=ZoomFrame;zooming=false;
   if(!atCurrentSize)ApplyZoom(zoomGoal);
   SavePosition();UpdateSizeLabel();
 }

 // The live image keeps its own alpha and soft lower edge. A second mask
 // opens in slanted ribbons, with the same cuts used for hit testing.
 sealed class PrintMask:FrameworkElement {
   const double Tilt=.26,Lean=.16;
   static readonly double[] cuts={-1,-.55,-.44,-.4,-.24,-.18,-.145,-.04,.1,.145,.19,.35,.395,.51,.66,1};
   static readonly double[] offset={0,.11,.03,.07,.01,.125,.04,.085,0,.055,.12,.035,.08,.02,.06};
   readonly double[] top=new double[offset.Length],bottom=new double[offset.Length];
   readonly DrawingGroup ink=new DrawingGroup(),foil=new DrawingGroup();
   internal readonly DrawingBrush Mask;
   readonly LinearGradientBrush soft=new LinearGradientBrush();
   readonly Brush paper=Theme.Ink(Night.On?"#EBE1F2FF":"#EDFFFAEF");
   readonly Brush rose=Theme.Ink(Night.On?"#B690B9E2":"#C5945066");
   readonly Brush gold=Theme.Ink(Night.On?"#FFB2EFEA":"#FFFFDA94");
   readonly Pen line=new Pen(Theme.Ink(Night.On?"#CDB2CCEF":"#D19E6172"),.8);
   double axis;
   internal PrintMask(){
     IsHitTestVisible=false;Visibility=Visibility.Collapsed;
     Mask=new DrawingBrush(ink){ViewportUnits=BrushMappingMode.Absolute,ViewboxUnits=BrushMappingMode.Absolute};
     soft.StartPoint=new Point(.5,0);soft.EndPoint=new Point(.5,1);
     soft.GradientStops.Add(new GradientStop(Colors.Transparent,0));
     soft.GradientStops.Add(new GradientStop(Colors.White,.125));
     soft.GradientStops.Add(new GradientStop(Colors.White,.9));
     soft.GradientStops.Add(new GradientStop(Colors.Transparent,1));
     soft.Freeze();
   }
   internal bool Contains(Point p,Rect body){
     double x=p.X-body.Width*.5,y=p.Y-body.Height+axis;
     double u=(x+Lean*y)/(1-Lean*Tilt)/body.Width,v=(y+Tilt*x)/(1-Lean*Tilt);
     int i=0;while(i<offset.Length&&u>cuts[i+1])i++;
     return i<offset.Length&&v>top[i]&&v<bottom[i];
   }
   internal void Move(double reveal,Rect r,Rect surface,double size){
     double w=r.Width,h=r.Height;
     axis=Math.Min(size*.33,h*.48);
     var matrix=new MatrixTransform(1,-Tilt,-Lean,1,r.X-surface.X+w*.5,r.Bottom-surface.Y-axis);
     Mask.Viewbox=Mask.Viewport=new Rect(0,0,surface.Width,surface.Height);
     using(var mask=ink.Open())
     using(var marks=foil.Open()){
       mask.PushTransform(matrix);marks.PushTransform(matrix);
       double flare=Math.Min(1,(1-reveal)*4);
       marks.PushOpacity(flare);
       for(int i=0;i<offset.Length;i++){
         double a=Limit((reveal-offset[i])/(1-offset[i]),0,1);
         double b=Limit((reveal-offset[offset.Length-1-i])/(1-offset[offset.Length-1-i]),0,1);
         double left=w*cuts[i],width=w*(cuts[i+1]-cuts[i]);
         top[i]=-a*(h-axis+w*.43);
         bottom[i]=b*(axis+w*.32);
         double span=bottom[i]-top[i];
         if(span<=0)continue;
         // Overlap the opaque edges by one DIP to avoid hairline seams.
         mask.DrawRectangle(soft,null,new Rect(left-.55,top[i],width+1.1,span));
         if(Math.Abs(cuts[i])>.48)continue;
         double f=Math.Min(1,span/52);
         marks.PushOpacity(f);
         for(int end=0;end<2;end++){
           double y=end==0?top[i]:bottom[i];
           if(y<axis-h+Tilt*left||y>axis+Tilt*left)continue;
           double dir=end==0?-1:1;
           marks.DrawRectangle((i+end)%3==0?rose:paper,null,new Rect(left+1,y-1,width-2,2));
           if((i+end)%2==0){
             marks.DrawRectangle((i+end)%4==0?gold:paper,null,new Rect(left+2,y+dir*(5+i%5),width*.46,3));
             marks.DrawLine(line,new Point(left+1,y),new Point(left+1,y-dir*(8+i%4*4)));
           }
         }
         marks.Pop();
       }
       // A small registration diamond stays in place during the crop exchange.
       marks.PushOpacity(Math.Max(0,1-reveal*3.6));
       double len=Math.Min(105,size*.21);
       marks.DrawLine(line,new Point(-len,0),new Point(len,0));
       marks.DrawRectangle(paper,null,new Rect(-len*.74,-2,len*.47,3));
       marks.DrawRectangle(rose,null,new Rect(len*.17,-1,len*.6,3));
       marks.DrawRectangle(gold,null,new Rect(len*.78,-1,len*.14,3));
       marks.PushTransform(new RotateTransform(45));
       marks.DrawRectangle(paper,line,new Rect(-6,-6,12,12));
       marks.DrawRectangle(gold,null,new Rect(-3,-3,6,6));
       marks.Pop();marks.Pop();marks.Pop();marks.Pop();mask.Pop();
     }
     Visibility=Visibility.Visible;InvalidateVisual();
   }
   protected override void OnRender(DrawingContext d){d.DrawDrawing(foil);}
 }
}
