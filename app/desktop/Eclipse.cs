using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

internal sealed partial class HomeArt {
 // One still of the previous WPF palette, above the live page but below
 // DirectComposition. The sun and crescent are the actual apertures in this still.
 internal sealed class Eclipse:FrameworkElement {
   // Copy retained drawing instructions, never read back a rendered image.
   // The compositor can keep these as a single cached visual during the sweep.
   static void Record(Visual node,DrawingContext dc,HomeArt lifted){
     var element=node as UIElement;
     if(element!=null&&!element.IsVisible)return;
     double opacity=VisualTreeHelper.GetOpacity(node);
     if(opacity<=0)return;
     var offset=VisualTreeHelper.GetOffset(node);
     var transform=VisualTreeHelper.GetTransform(node);
     var clip=VisualTreeHelper.GetClip(node);
     int pushes=0;
     if(offset.X!=0||offset.Y!=0){dc.PushTransform(new TranslateTransform(offset.X,offset.Y));pushes++;}
     if(transform!=null&&!transform.Value.IsIdentity){dc.PushTransform(new MatrixTransform(transform.Value));pushes++;}
     if(clip!=null){dc.PushClip(clip);pushes++;}
     if(opacity<1){dc.PushOpacity(opacity);pushes++;}
     var artwork=node as HomeArt;
     if(artwork!=null)artwork.PaintSurface(dc,artwork!=lifted);
     else{
       var drawing=VisualTreeHelper.GetDrawing(node);
       if(drawing!=null)dc.DrawDrawing(drawing);
     }
     int n=VisualTreeHelper.GetChildrenCount(node);
     for(int i=0;i<n;i++){
       var child=VisualTreeHelper.GetChild(node,i) as Visual;
       if(child!=null)Record(child,dc,lifted);
     }
     while(pushes-->0)dc.Pop();
   }
   internal static Brush Remember(Visual page,HomeArt lifted){
     var v=new DrawingVisual();
     using(var dc=v.RenderOpen())Record(page,dc,lifted);
     return new BitmapCacheBrush(v){BitmapCache=new BitmapCache(1.0)};
   }
   readonly Brush previous;
   readonly Point origin;
   readonly bool moon;
   internal readonly bool ToNight;
   readonly DrawingGroup symbol;
   readonly DrawingGroup cover=new DrawingGroup();
   readonly ScaleTransform grow=new ScaleTransform();
   readonly double startRadius;
   readonly Point target;
   readonly double full,mid;
   static readonly DependencyProperty ProgressProperty=DependencyProperty.Register(
     "Progress",typeof(double),typeof(Eclipse),new PropertyMetadata(0.0,(d,e)=>((Eclipse)d).MoveFront((double)e.NewValue)));
   internal Eclipse(Brush previous,Point origin,double w,double h,bool toNight,HomeArt home,double unit){
     this.previous=previous;this.origin=origin;ToNight=toNight;
     bool anchored=home!=null;
     moon=anchored?!toNight:toNight;
     startRadius=anchored?unit*(moon?8.65:6.4):11;
     if(anchored){
       symbol=new DrawingGroup{Transform=grow};
       symbol.Children.Add(home.skyArt);
     }
     IsHitTestVisible=false;Focusable=false;ClipToBounds=true;
     target=anchored?origin:new Point(w*.445,h*.505);
     mid=Math.Min(w,h)*(moon?.395:.307);
     outside.Children.Add(new RectangleGeometry(new Rect(0,0,w,h)));
     outside.Children.Add(contour);
     full=new Vector(Math.Max(target.X,w-target.X),Math.Max(target.Y,h-target.Y)).Length+16;
     if(anchored){
       // A second clip along the same antialiased edge leaves a fine seam
       // on frame zero. Cover the entire launch area until the ink clears.
       double reach=Radius(.195)*1.85+2;
       cover.ClipGeometry=new RectangleGeometry(new Rect(origin.X-reach,origin.Y-reach,reach*2,reach*2));
       using(var dc=cover.Open())dc.DrawRectangle(previous,null,new Rect(0,0,w,h));
     }
     MoveFront(0);
   }
   int revision;
   internal void Play(bool forward,Action done){
     double start=(double)GetValue(ProgressProperty),end=forward?1:0;
     int current=++revision;
     var travel=new DoubleAnimation(start,end,TimeSpan.FromMilliseconds(Math.Max(130,Math.Abs(end-start)*940)));
     travel.Completed+=(s,e)=>{if(current==revision)done();};
     BeginAnimation(ProgressProperty,travel,HandoffBehavior.SnapshotAndReplace);
   }
   static double Ease(double start,double end,double p){
     double u=Math.Min(1,Math.Max(0,(p-start)/(end-start)));
     return u*u*(3-2*u);
   }
   // The second disc bites through the first. It exits over the far edge
   // as the outer arc reaches the corners, leaving no patch of the old page.
   static Geometry Moon(Point c,double r,double p){
     double open=Ease(.44,.97,p);
     double hole=r*(7.1/8.65-.32*open);
     Point shade=c+new Vector(3.6/8.65+1.17*open,-3.2/8.65-.94*open)*r;
     var cut=new EllipseGeometry(shade,hole,hole);
     return new CombinedGeometry(GeometryCombineMode.Exclude,new EllipseGeometry(c,r,r),cut);
   }
   static Geometry Sun(Point c,double r,double p){
     var sun=new GeometryGroup{FillRule=FillRule.Nonzero};
     sun.Children.Add(new EllipseGeometry(c,r,r));
     var rays=new StreamGeometry();
     using(var path=rays.Open()){
       double widen=Ease(.15,.415,p);
       for(int i=0;i<8;i++){
         double a=45*i+12;
         var dir=Polar(1,a);var axis=new Vector(dir.X,dir.Y);
         var tangent=new Vector(-axis.Y,axis.X);
         double len=r*(i%2==0?11.5/6.4-.327*widen:10/6.4-.2375*widen);
         double baseR=r*(8.1/6.4-.194*widen),half=r*(.038+.028*widen);
         path.BeginFigure(c+axis*baseR-tangent*half,true,true);
         path.LineTo(c+axis*len-tangent*(r*.032),true,false);
         path.LineTo(c+axis*(len-r*.045)+tangent*(r*.032),true,false);
         path.LineTo(c+axis*baseR+tangent*half,true,false);
       }
     }
     sun.Children.Add(rays);return sun;
   }
   double Radius(double p){
     return startRadius+(mid-startRadius)*Ease(0,.455,p)+(full-mid)*Ease(.43,.985,p);
   }
   Geometry Aperture(double p){
     Point center=origin+(target-origin)*Ease(0,.39,p);
     double radius=Radius(p);
     return moon?Moon(center,radius,p):Sun(center,radius,p);
   }
   // Keep the cached old page attached. Only the contour changes per frame.
   readonly GeometryGroup outside=new GeometryGroup{FillRule=FillRule.EvenOdd};
   readonly GeometryGroup contour=new GeometryGroup{FillRule=FillRule.EvenOdd};
   readonly DrawingGroup glow=new DrawingGroup();
   void MoveFront(double p){
     var shape=Aperture(p);
     if(contour.Children.Count==0)contour.Children.Add(shape);else contour.Children[0]=shape;
     if(symbol!=null){
       // Only the departing emblem scales. The destination is already
       // painted at the same pivot and becomes visible through the cut.
       grow.ScaleX=grow.ScaleY=Radius(p)/(moon?8.65:6.4);
       cover.Opacity=1-Ease(.035,.195,p);
       symbol.Opacity=1-Ease(.05,.215,p);
     }
     glow.Opacity=Ease(symbol==null?0:.05,.185,p)*(1-Ease(.76,.98,p));
   }
   protected override void OnRender(DrawingContext g){
     g.PushClip(outside);
     g.DrawRectangle(previous,null,new Rect(RenderSize));
     g.Pop();
     if(symbol!=null){
       g.DrawDrawing(cover);
       g.PushTransform(new TranslateTransform(origin.X,origin.Y));
       g.DrawDrawing(symbol);g.Pop();
     }
     using(var edges=glow.Open()){
       edges.DrawGeometry(null,Stroke(moon?"#236899FF":"#28FF9B4D",13),contour);
       edges.DrawGeometry(null,Stroke(moon?"#6096C4FF":"#79FFD18A",5),contour);
       edges.DrawGeometry(null,Stroke(moon?"#D1E6FF":"#FFF0C3",1.5),contour);
     }
     g.DrawDrawing(glow);
   }
#if TEST
   internal void VerifyShape(Point anchor,HomeArt home){
     if((origin-anchor).Length>.5||(target-anchor).Length>.5)throw new Exception("Mask drifted away from day/night dial");
     var middle=Aperture(.41);
     if(symbol==null||moon==Night.On||home.skyArt==symbol.Children[0]||symbol.Opacity>0||cover.Opacity>0)
       throw new Exception("The background emblem stayed in the mask");
     var tip=Polar(mid*1.22,12);
     bool inside=middle.FillContains(target);
     bool ray=middle.FillContains(target+new Vector(tip.X,tip.Y));
     if(inside==moon||ray==moon||!middle.FillContains(target-new Vector(mid*.7,0)))throw new Exception("Wrong sky silhouette");
     var end=Aperture(1);
     foreach(var corner in new[]{new Point(),new Point(ActualWidth,0),new Point(0,ActualHeight),new Point(ActualWidth,ActualHeight)})
       if(!end.FillContains(corner))throw new Exception("Uncovered theme corner");
   }
#endif
 }
}

internal sealed partial class Pad {
 HomeArt.Eclipse eclipse;
 Point CenterOf(FrameworkElement el){return el.TranslatePoint(new Point(el.ActualWidth*.5,el.ActualHeight*.5),main);}
 Point SkyOrigin(){
   var slot=HomeArt.SkyBounds(scenery.ActualWidth,scenery.ActualHeight);
   return scenery.TranslatePoint(new Point(slot.X+slot.Width*.5,slot.Y+slot.Height*.5),main);
 }
 internal HomeArt.Eclipse PrepareSky(){
   double w=main.ActualWidth,h=main.ActualHeight;
   if(Atmosphere.Still||!main.IsVisible||w<2||h<2)return null;
   // The pre-rendered light atlas otherwise sits over the wipe. Keep
   // interactive vector buttons until the transition has completed.
   wheel.UseVectorCards();
   main.UpdateLayout();
   bool anchored=scenery.IsVisible&&scenery.IsEnabled&&scenery.skyArt!=null;
   var origin=anchored?SkyOrigin():skyButton.IsVisible?CenterOf(skyButton):new Point(w-150,29);
   double unit=anchored?HomeArt.SkyBounds(scenery.ActualWidth,scenery.ActualHeight).Width/36:0;
   var lifted=anchored?scenery:null;
   var frame=HomeArt.Eclipse.Remember(main,lifted);
   return new HomeArt.Eclipse(frame,origin,w,h,!Night.On,lifted,unit);
 }
 internal void ShowSky(HomeArt.Eclipse transition){
   if(eclipse!=null)main.Children.Remove(eclipse);
   eclipse=transition;
   if(eclipse==null){Night.Settle((Quick)popup);wheel.RefreshPalette();return;}
   Panel.SetZIndex(eclipse,500);main.Children.Add(eclipse);
   eclipse.SizeChanged+=(s,e)=>{if(e.PreviousSize.Width>0&&s==eclipse)EndSky();};
   PlaySky();
 }
 internal bool SkyMoving{get{return eclipse!=null;}}
 internal void PlaySky(){
   var active=eclipse;
   active.Play(active.ToNight==Night.On,()=>{if(active==eclipse)EndSky();});
 }
 void EndSky(){
   if(eclipse==null)return;
   main.Children.Remove(eclipse);eclipse=null;
   Night.Settle((Quick)popup);
   wheel.RefreshPalette();
 }
#if TEST
 internal object SkyInstance{get{return eclipse;}}
 internal void CheckAperture(){
   if(scenery.skyPhase.Amount!=(Night.On?1:0))throw new Exception("Destination emblem not ready");
   eclipse.VerifyShape(SkyOrigin(),scenery);
 }
#endif
}

internal sealed partial class Wheel {
 internal void UseVectorCards(){Disable();}
}
