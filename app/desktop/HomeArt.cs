using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Collections.Generic;

// All moving layers use retained transforms. Layout and the geometry are
// rebuilt only on resize. Pausing a clock preserves the exact frame.
internal sealed partial class HomeArt:FrameworkElement {
 readonly bool header,dial;
 readonly RotateTransform outer=new RotateTransform(),inner=new RotateTransform();
 readonly RotateTransform orbitOuter=new RotateTransform(),orbitInner=new RotateTransform();
 readonly DrawingGroup[] orbitLights=new DrawingGroup[6];
 double orbitPhase;
 internal void FrameOrbit(double phase){
   if(phase==orbitPhase)return;
   orbitPhase=phase;
   double u=phase*phase*(3-2*phase);
   orbitOuter.Angle=-64*u;orbitInner.Angle=47*u;
   for(int i=0;i<orbitLights.Length;i++)if(orbitLights[i]!=null)SetLight(i);
 }
 void SetLight(int i){
   double k=Math.Max(0,Math.Min(1,(orbitPhase-.076*i)/.62));
   var light=orbitLights[i];
   light.Opacity=k<=0||k>=1?0:Math.Pow(Math.Sin(k*Math.PI),2);
   ((RotateTransform)light.Transform).Angle=32*k;
 }
 void OrbitLights(DrawingContext g,double r){
   var glow=Ink(Night.On?"#E1EEFAFF":"#F8FFE7A6");
   var edge=Ink(Night.On?"#ACC9EAFF":"#B4AA5966");
   var pen=Stroke(Night.On?"#C2B8DCFF":"#C7BD7466",1.3);
   for(int i=0;i<orbitLights.Length;i++){
     var group=orbitLights[i]=new DrawingGroup{Transform=new RotateTransform()};
     using(var d=group.Open()){
       double a=i*60+8;
       Arc(d,pen,r-6,a-16,14);
       for(int j=0;j<4;j++)d.DrawLine(pen,Polar(r-10,a-j*3),Polar(r-21+j*2,a-j*3));
       Point p=Polar(r-6,a);
       Spark(d,p.X,p.Y,7,edge);Spark(d,p.X,p.Y,4.8,glow);
       p=Polar(r-29,a-6);Spark(d,p.X,p.Y,3.3,edge);
     }
     SetLight(i);g.DrawDrawing(group);
   }
 }
 readonly TranslateTransform shine=new TranslateTransform(),drift=new TranslateTransform();
 readonly ScaleTransform pulse=new ScaleTransform(1,1);
 readonly List<ClockController> clocks=new List<ClockController>();
 Window owner;
 bool started,active;
 internal HomeArt(bool header,bool dial=false){
   this.header=header;this.dial=dial;IsHitTestVisible=false;ClipToBounds=true;Focusable=false;
   Loaded+=(s,e)=>{
     owner=Window.GetWindow(this);
     if(owner!=null)owner.StateChanged+=WindowChanged;
     Atmosphere.Changed+=Motion;Motion();
   };
   Unloaded+=(s,e)=>{
     Atmosphere.Changed-=Motion;
     if(owner!=null)owner.StateChanged-=WindowChanged;
     owner=null;Motion();
   };
   IsVisibleChanged+=(s,e)=>Motion();IsEnabledChanged+=(s,e)=>Motion();
 }
 void WindowChanged(object sender,EventArgs e){Motion();}
 void Animate(Animatable item,DependencyProperty property,double from,double to,double seconds,bool reverse=false){
   var tween=new DoubleAnimation(from,to,TimeSpan.FromSeconds(seconds)){
      RepeatBehavior=RepeatBehavior.Forever,AutoReverse=reverse
   };
   if(reverse)tween.EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut};
   var clock=tween.CreateClock();
   item.ApplyAnimationClock(property,clock);
   clocks.Add(clock.Controller);
 }
 bool strip;
 internal static HomeArt Sweep(){return new HomeArt(false){strip=true};}
 readonly TranslateTransform sweep=new TranslateTransform(-.45,0);
 void StartSweep(){
   // A pair of diagonal masks crosses the field, coasts and stays outside
   // the clip until the next pass. All layers share the app's pause clock.
   var pass=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromSeconds(10.8),RepeatBehavior=RepeatBehavior.Forever};
   pass.KeyFrames.Add(new LinearDoubleKeyFrame(-.45,KeyTime.FromTimeSpan(TimeSpan.Zero)));
   pass.KeyFrames.Add(new SplineDoubleKeyFrame(.43,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(.91)),new KeySpline(.32,.06,.22,1)));
   pass.KeyFrames.Add(new LinearDoubleKeyFrame(.445,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.21))));
   pass.KeyFrames.Add(new SplineDoubleKeyFrame(1.62,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.68)),new KeySpline(.58,0,.19,.96)));
   var clock=pass.CreateClock();sweep.ApplyAnimationClock(TranslateTransform.XProperty,clock);clocks.Add(clock.Controller);
 }
 void Cross(DrawingContext g,double w,double h,bool dark){
   g.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
   g.PushTransform(new ScaleTransform(w,h));g.PushTransform(sweep);
   double d=.78*h/w;
   Trace(g,Ink(dark?"#298EF5E3":"#19B85A64"),null,-.055,0,-.047,0,-.047-d,1,-.055-d,1);
   Trace(g,Ink(dark?(header?"#429E5468":Night.On?"#503A78AB":"#559E5468"):"#1EE39A78"),null,-.042,0,.035,0,.035-d,1,-.042-d,1);
   Trace(g,Ink(dark?(Night.On?"#75BAE1FF":"#75FFDAA2"):"#46A76977"),null,.038,0,.04,0,.04-d,1,.038-d,1);
   Trace(g,Ink(dark?(Night.On?"#2AD2E9FF":"#30FFF2DB"):Night.On?"#12FAD0C6":"#75FFFFFF"),null,.042,0,.062,0,.062-d,1,.042-d,1);
   for(int i=0;i<3;i++){
      double x=.079+i*.012;
      Trace(g,Ink(dark?"#9BE7E4D8":"#7286BBB1"),null,x-.13*d,.13,x+.006-.13*d,.13,x+.006-.28*d,.28,x-.28*d,.28);
   }
   g.Pop();g.Pop();g.Pop();
 }
 internal void Motion(){
   bool run=owner!=null&&IsVisible&&IsEnabled&&owner.WindowState!=WindowState.Minimized&&!Atmosphere.Still&&(!vinyl||playing);
   if(run==active)return;
   active=run;
   if(!started){
     started=true;
     if(!dial&&!vinyl&&!library)StartSweep();
     if(strip)return;
     if(petConsole){
       Animate(outer,RotateTransform.AngleProperty,0,360,23);
       Animate(inner,RotateTransform.AngleProperty,0,-360,15);
       Animate(pulse,ScaleTransform.ScaleXProperty,1,1.055,2.35,true);
       Animate(pulse,ScaleTransform.ScaleYProperty,1,1.055,2.35,true);return;
     }
     if(vinyl){
       Animate(outer,RotateTransform.AngleProperty,0,360,4.4);return;
     }
     if(library){
       Animate(outer,RotateTransform.AngleProperty,0,360,48);
       Animate(inner,RotateTransform.AngleProperty,0,-360,28);
       Animate(drift,TranslateTransform.XProperty,-14,38,5.4,true);
       Animate(shine,TranslateTransform.XProperty,-.08,1.08,6.6);
       return;
     }
     if(header){
       Animate(shine,TranslateTransform.XProperty,-.32,1.32,7.5);
     }else{
       Animate(outer,RotateTransform.AngleProperty,0,360,dial?32:68);
       Animate(inner,RotateTransform.AngleProperty,0,-360,dial?16:28);
       if(dial)return;
       Animate(drift,TranslateTransform.YProperty,0,-21,4.8,true);
     }
     Animate(pulse,ScaleTransform.ScaleXProperty,1,.56,header?1.8:2.4,true);
     Animate(pulse,ScaleTransform.ScaleYProperty,1,.56,header?1.8:2.4,true);
     return;
   }
   foreach(var clock in clocks){if(run)clock.Resume();else clock.Pause();}
 }
#if TEST
 internal double OrbitPhase{get{return orbitPhase;}}
 internal double Phase{get{return vinyl?outer.Angle:header?shine.X:inner.Angle;}}
#endif
 void Twinkle(DrawingContext g,double x,double y,double radius,Brush ink){
   g.PushTransform(new TranslateTransform(x,y));g.PushTransform(pulse);
   Spark(g,0,0,radius,ink);g.Pop();g.Pop();
 }
 static Brush Ink(string c){return Theme.Ink(c);}
 static Pen Stroke(string c,double w=1){return new Pen(Ink(c),w);}
 static void Trace(DrawingContext g,Brush fill,Pen outline,params double[] xy){
   var path=new StreamGeometry();
   using(var p=path.Open()){
     p.BeginFigure(new Point(xy[0],xy[1]),fill!=null,fill!=null);
     for(int j=2;j<xy.Length;j+=2)p.LineTo(new Point(xy[j],xy[j+1]),true,false);
   }
   path.Freeze();g.DrawGeometry(fill,outline,path);
 }
 static void Spark(DrawingContext g,double x,double y,double r,Brush tone){
   Trace(g,tone,null,x-r,y,x-r*.25,y-r*.25,x,y-1.25*r,x+r*.25,y-r*.25,x+r,y,x+r*.25,y+r*.25,x,y+1.25*r,x-r*.25,y+r*.25);
 }
 static Point Polar(double r,double degrees){
   double angle=degrees*Math.PI/180;
   return new Point(r*Math.Cos(angle),r*Math.Sin(angle));
 }
 static void Arc(DrawingContext g,Pen pen,double r,double a,double length){
   var path=new StreamGeometry();
   using(var p=path.Open()){
     p.BeginFigure(Polar(r,a),false,false);
     p.ArcTo(Polar(r,a+length),new Size(r,r),0,length>180,SweepDirection.Clockwise,true,false);
   }
   path.Freeze();g.DrawGeometry(null,pen,path);
 }
 // Shared geometry keeps the title key and the larger dial in the same
 // phase. Moving a real cut-out across a disc preserves a sharp concave edge.
 internal sealed class PhaseDisc {
   readonly EllipseGeometry disc=new EllipseGeometry(new Point(),6.4,6.4);
   readonly EllipseGeometry cut=new EllipseGeometry(new Point(3.6,-3.2),7.1,7.1);
   readonly TranslateTransform slide=new TranslateTransform();
   internal readonly ScaleTransform rays=new ScaleTransform(),stars=new ScaleTransform();
   internal readonly CombinedGeometry Body;
   internal PhaseDisc(){
     cut.Transform=slide;
     Body=new CombinedGeometry(GeometryCombineMode.Exclude,disc,cut);
     Change(false);
   }
   internal double Amount{get{return 1-slide.X/8.8;}}
   internal void Change(bool animate){
     bool moon=Night.On;
     Action<Animatable,DependencyProperty,double> move=(obj,prop,target)=>{
       double start=(double)obj.GetValue(prop);
       obj.BeginAnimation(prop,null);obj.SetValue(prop,target);
       if(animate&&Math.Abs(start-target)>.001){
         obj.BeginAnimation(prop,new DoubleAnimation(start,target,TimeSpan.FromMilliseconds(660)){
           EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop
         });
       }
     };
     move(slide,TranslateTransform.XProperty,moon?0:8.8);
     move(slide,TranslateTransform.YProperty,moon?0:-6.3);
     move(disc,EllipseGeometry.RadiusXProperty,moon?8.65:6.4);
     move(disc,EllipseGeometry.RadiusYProperty,moon?8.65:6.4);
     foreach(var axis in new[]{ScaleTransform.ScaleXProperty,ScaleTransform.ScaleYProperty}){
       move(rays,axis,moon?0:1);move(stars,axis,moon?1:0);
     }
   }
 }
 // The background emblem and the wipe share one position, independent
 // of the toolbar button. Leave room for the menu in narrow windows.
 static double DialRadius(double w,double h){return Math.Min(w*.271,(h-32)*.48);}
 internal static Rect SkyBounds(double w,double h){
   double r=DialRadius(w,h),d=Math.Max(72,Math.Min(194,r*.548));
   double x=Math.Min(w*.505,Math.Max(w*.484,w*.722-r*.986));
   double y=h*.537-r*.17;
   return new Rect(x-d/2,y-d/2,d,d);
 }
 internal PhaseDisc skyPhase;
 internal sealed class SkyMark:FrameworkElement {
   internal readonly PhaseDisc phase=new PhaseDisc();
   internal SkyMark(){Width=Height=24;IsHitTestVisible=false;}
   internal void Change(){
     phase.Change(IsLoaded&&!Atmosphere.Still);
     InvalidateVisual();
   }
   protected override void OnRender(DrawingContext g){
     g.PushTransform(new TranslateTransform(12,12));
     Emblem(g,false,phase);g.Pop();
   }
 }
 static void Emblem(DrawingContext g,bool large,PhaseDisc phase){
   bool moon=Night.On;
   string bright=moon?"#D7E7FF":"#9B4C52",low=moon?"#7DABF3":"#D48652";
   if(large){bright=moon?"#B8CFE9":"#AC6B69";low=moon?"#84A8D3":"#C78B68";}
   double line=large?.39:1.18;
   var body=phase.Body;
   // Two independently cut planes leave an open diagonal seam at all DPIs.
   for(int part=0;part<2;part++){
      double offset=part==0?-.4:.4;
      g.PushTransform(new TranslateTransform(offset,offset*.55));
      g.PushTransform(new RotateTransform(34));
      g.PushClip(new RectangleGeometry(new Rect(part==0?-12.55:.55,-12,12,24)));
      g.PushTransform(new RotateTransform(-34));
      g.DrawGeometry(Ink(part==0?bright:low),null,body);
      g.Pop();g.Pop();g.Pop();g.Pop();
   }
   g.PushTransform(phase.stars);
      Spark(g,5.5,-4.7,2.25,Ink(bright));
      Arc(g,Stroke(low,line),10.9,83,79);
      Arc(g,Stroke(bright,line*.82),10.9,175,58);
      Trace(g,Ink(low),null,8,1,9.3,2.3,8,3.6,6.7,2.3);
   g.Pop();g.PushTransform(phase.rays);
      for(int i=0;i<8;i++){
        var a=45*i+12;g.DrawLine(Stroke(i%2==0?bright:low,line*1.24),Polar(8.1,a),Polar(i%2==0?11.5:10,a));
      }
      if(large){Arc(g,Stroke(bright,line),11.3,112,70);Arc(g,Stroke(low,line),11.3,-68,70);}
   g.Pop();
 }
 void Sky(DrawingContext g,Rect slot){
   // The new page owns a complete stationary face. The previous drawing
   // is kept by the aperture until its orbit and split planes clear.
   skyPhase=new PhaseDisc();
   skyArt=new DrawingGroup();
   using(var local=skyArt.Open())DrawEmblem(local);
   double unit=slot.Width/36;
   g.PushTransform(new TranslateTransform(slot.X+slot.Width/2,slot.Y+slot.Height/2));
   g.PushTransform(new ScaleTransform(unit,unit));
   g.DrawDrawing(skyArt);
   g.Pop();g.Pop();
 }
 internal DrawingGroup skyArt;
 void DrawEmblem(DrawingContext g){
   g.PushTransform(outer);
   string key=Night.On?"#669FC3EF":"#74AC6B69",trim=Night.On?"#558ACBD7":"#71CD926F";
   Arc(g,Stroke(key,.27),15.6,20,117);
   Arc(g,Stroke(trim,.27),15.6,200,117);
   Arc(g,Stroke(key,.47),16.6,151,28);
   Arc(g,Stroke(trim,.47),16.6,331,28);
   Trace(g,Ink(key),null,-16.7,0,-15.6,-1.1,-14.5,0,-15.6,1.1);
   Trace(g,Ink(trim),null,16.7,0,15.6,-1.1,14.5,0,15.6,1.1);
   g.Pop();
   g.PushOpacity(Night.On?.53:.54);Emblem(g,true,skyPhase);g.Pop();
 }
 void ProfileDial(DrawingContext g,double w,double h){
   double scale=Math.Min(w,h)/80;
   g.PushTransform(new TranslateTransform(w/2,h/2));
   g.PushTransform(new ScaleTransform(scale,scale));
   g.DrawEllipse(Ink(Night.On?"#F8112340":"#F8FFF9F1"),Stroke("#D3A18D",.8),new Point(),36,36);
   g.DrawEllipse(Night.On?Theme.Fade("#31568A","#263B64",48):Theme.Fade("#684D61","#90515A",48),Stroke("#F4CFAC",.8),new Point(),26,26);
   g.PushTransform(outer);
   for(int i=0;i<12;i++)g.DrawLine(Stroke("#BD8A7A",.85),Polar(31,i*30),Polar(33,i*30));
   foreach(double a in new[]{-55.0,125}){
     Arc(g,Stroke("#965360",1.15),35,a,74);
     Arc(g,Stroke("#6FB2AF",1.6),35,a+81,16);
     g.PushTransform(new RotateTransform(a));
     Trace(g,Ink("#984A57"),Stroke("#FFF7E8",.8),32,0,35,-2.7,38,0,35,2.7);
     g.Pop();
   }
   g.Pop();
   g.PushTransform(inner);
   for(int i=0;i<2;i++)Arc(g,Stroke("#D69C80",.85),29,i*180+15,102);
   g.Pop();g.Pop();g.Pop();
 }
 // Shallow, folded planes frame the shortcuts. The centre stays quiet so
 // switching to the list or adding more tools never changes text contrast.
 internal sealed class Facets:FrameworkElement {
   internal Facets(){IsHitTestVisible=false;ClipToBounds=true;}
   protected override void OnRender(DrawingContext g){
     double w=ActualWidth,h=ActualHeight;
     if(w<120||h<120)return;
     double s=Math.Min(w/425,h/515);
     g.PushTransform(new ScaleTransform(s,s));
     var fine=Stroke("#68B87975",.8);
     var seam=Stroke(Night.On?"#5A0D203C":"#DDFFFDF7",1.1);
     // The cut at the top left starts flush with the header edge.
     Trace(g,Ink("#25985C6B"),seam,-6,-6,106,-6,46,53,-6,98);
     Trace(g,Ink("#3CCD8D70"),seam,-6,-6,46,53,-6,34);
     Trace(g,Ink("#2D854763"),seam,-6,34,46,53,-6,98);
     Trace(g,Ink("#25E89E72"),seam,46,53,106,-6,169,-6,129,32);
     Trace(g,Ink("#239F6B82"),seam,46,53,129,32,94,65);
     Trace(g,Ink("#3896C6BF"),null,133,38,172,-1,221,-1);
     Trace(g,null,fine,-4,107,45,58,95,70,121,45,149,45,197,-3);
     Trace(g,null,Stroke("#6C7EADAC",1.4),-4,113,40,69);
     Trace(g,Ink("#56BE7B64"),null,90,70,95,65,100,70,95,75);
     Trace(g,Ink("#32B87572"),null,157,51,177,31,192,31);
     for(int i=0;i<3;i++){
       double x=209+8*i;
       Trace(g,Ink(i==2?"#7697C6BE":"#55AD7077"),null,x,18,x+4,18,x+12,10,x+8,10);
     }
     // A narrow folded spine in the gaps behind the diamond badges.
     Trace(g,Ink("#128D586F"),null,-2,119,41,167,-2,239);
     Trace(g,Ink("#2296C4BD"),null,-2,239,41,167,56,195);
     Trace(g,Ink("#22CC8B7A"),null,-2,239,56,195,32,250);
     Trace(g,null,Stroke("#52C18781",.8),-2,235,54,191,62,191,19,276);
     g.Pop();
     // The lower group ends before the clock, even on narrow windows.
     g.PushTransform(new TranslateTransform(w,h));
     g.PushTransform(new ScaleTransform(s*.93,s*.82));
     Trace(g,Ink("#278A5672"),seam,-258,4,-175,-56,-103,4);
     Trace(g,Ink("#209C6A7D"),seam,-175,-56,-91,-36,-103,4);
     Trace(g,Ink("#359DCBC6"),seam,-175,-56,-72,-88,-91,-36);
     Trace(g,Ink("#3AD9997A"),seam,-72,-88,-38,-40,-91,-36);
     Trace(g,Ink("#26AC6271"),seam,-103,4,-91,-36,-38,-40,-3,4);
     Trace(g,Ink("#23875468"),seam,-103,4,-38,-40,-3,4);
     Trace(g,Ink("#2C7FABB1"),null,-273,1,-218,-42,-193,-42,-252,1);
     Trace(g,null,fine,-281,2,-218,-49,-195,-49,-176,-62,-70,-94,-14,-15);
     Trace(g,null,Stroke("#87B47469",1.15),-128,-72,-72,-89,-60,-72);
     Trace(g,Ink("#7DC1866C"),null,-181,-62,-176,-67,-171,-62,-176,-57);
     Trace(g,Ink("#499C6273"),null,-224,-63,-205,-79,-198,-63);
     Trace(g,Ink("#689DC7C0"),null,-198,-63,-205,-79,-184,-79);
     g.Pop();g.Pop();
   }
 }
 protected override void OnRender(DrawingContext g){PaintSurface(g,true);}
 void PaintSurface(DrawingContext g,bool includeSky){
   double w=ActualWidth,h=ActualHeight;
   if(w<2||h<2)return;
   if(strip){Cross(g,w,h,true);return;}
   if(petConsole){OrbitFace(g);return;}
   if(vinyl){Record(g,w,h);return;}
   if(library){Library(g,w,h);return;}
   if(dial){ProfileDial(g,w,h);return;}
   if(header){Band(g,w,h);return;}
   g.DrawRectangle(Night.On?Theme.Fade("#263954","#1B304C",22):Theme.Fade("#FFFCF7","#F4E6E6",22),null,new Rect(0,0,w,h));
   const double pitch=24;
   var dot=new DrawingBrush(new GeometryDrawing(Ink("#1A9A7494"),null,new EllipseGeometry(new Point(14,16),.82,.82))){
     ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,pitch,pitch),
     ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,pitch,pitch),TileMode=TileMode.Tile
   };
   dot.Freeze();g.DrawRectangle(dot,null,new Rect(0,0,w,h));
   Trace(g,Ink(Night.On?"#07FFFFFF":"#49FFFFFF"),null,0,0,w*.52,0,w*.52-h*.67,h,0,h);
   Trace(g,Ink(Night.On?"#1299DBD7":"#2899DBD7"),null,w*.55,0,w*.62,0,w*.62-h*.67,h,w*.55-h*.67,h);
   var light=Stroke("#509D7C91",.8);
   for(int i=0;i<3;i++){
     double x=w*.5+9*i;
     Trace(g,null,light,x,0,x,109,x-39,148,x-h*.67,h);
   }
   // Fixed edge registrations follow the same angle as the header cuts.
   var guide=Stroke("#33986569",.65);
   for(int y=130;y<h-69;y+=48)for(int x=17;x<w*.46;x+=96){
     g.DrawLine(guide,new Point(x-3,y),new Point(x+3,y));
     g.DrawLine(guide,new Point(x,y-3),new Point(x,y+3));
   }
   for(int i=0;i<12;i++){
     double y=148+(h-259)*i/11;
     Trace(g,Ink(i==5||i==6?"#C3885360":i==4?"#B991BFB9":"#47956771"),null,0,y,i%3==0?9:5,y,i%3==0?9:5,y+3,0,y+3);
   }
   var apricot=Ink("#AECC7659");
   Twinkle(g,w*.08,122,4,apricot);Twinkle(g,w*.405,h-92,4,apricot);
   g.PushTransform(drift);
   for(int i=0;i<9;i++){
     double x=w*(.045+.386*((i*43)%97)/97.0),y=143+(h-205)*((i*37+14)%89)/89.0;
     double n=2.5+i%3;
     if(i%3==1)Spark(g,x,y,n,Ink("#A0BD7B81"));
     else Trace(g,Ink(i%2==0?"#6998BFB8":"#68DAA077"),null,x-n,y,x,y-n,x+n,y,x,y+n);
   }
   g.Pop();
   g.PushTransform(new TranslateTransform(0,97));
   Cross(g,w*.56,Math.Max(1,h-158),false);g.Pop();
   double radius=DialRadius(w,h);
   if(radius<70)return;
   var slot=SkyBounds(w,h);
   slot.Offset(-w*.722,-h*.537);
   g.PushTransform(new TranslateTransform(w*.722,h*.537));
   g.DrawEllipse(Night.On?Theme.Fade("#294365","#1F3353",74):Theme.Fade("#FFFDF7","#FCF0E6",74),null,new Point(),radius,radius);
   // Only interrupt the rotating tracks, ticks and markers. The page and
   // clock fills remain continuous instead of painting a separate button.
   var track=new GeometryGroup{FillRule=FillRule.EvenOdd};
   track.Children.Add(new RectangleGeometry(new Rect(-w,-h,w*2,h*2)));
   track.Children.Add(new EllipseGeometry(slot));
   track.Freeze();g.PushClip(track);
   g.DrawEllipse(null,Stroke(Night.On?"#44668EB5":"#BCFFFFFF",2),new Point(),radius,radius);
   foreach(double r in new[]{radius-23,radius-6,radius+5,radius+13})g.DrawEllipse(null,Stroke(Night.On?"#477FA5D2":"#69BC8B84",.85),new Point(),r,r);
   var major=Stroke(Night.On?"#AE96B9E9":"#BEBC7D72",2.4);var minor=Stroke(Night.On?"#7489AEE1":"#85B77D73",1);
   for(int j=0;j<120;j++){
     double a=j*3;bool tick=j%10==0;
     g.DrawLine(tick?major:minor,Polar(radius-10,a),Polar(radius-(tick?21:j%5==0?17:13),a));
     if(tick){
       var pt=Polar(radius-35,a);
       Spark(g,pt.X,pt.Y,4.8,Ink("#A0C78672"));
     }
   }
   g.PushTransform(orbitOuter);g.PushTransform(outer);
   for(int j=0;j<4;j++){
      double a=90*j+4;
      Arc(g,Stroke(Night.On?"#A690B4E5":"#CFAD696E",2.2),radius+4,a,17);
      Arc(g,Stroke("#BE62AFAF",3),radius+4,a+19,5);
      Arc(g,Stroke(Night.On?"#817FA4CE":"#85C28D7D",1.5),radius+4,a+26,44);
      var end=Polar(radius+13,a+62);g.DrawEllipse(Ink("#E9FFFCF4"),Stroke("#AE946F89",1.2),end,3,3);
   }
   g.Pop();g.Pop();
   // Small counter-rotating markers and short fading tails in the inner track.
   g.PushTransform(orbitInner);g.PushTransform(inner);
   var halo=new RadialGradientBrush(Color.FromArgb(178,255,219,158),Color.FromArgb(0,255,219,158));
   for(int j=0;j<5;j++){
      double a=j*72+25;
      for(int k=0;k<5;k++)Arc(g,new Pen(new SolidColorBrush(Color.FromArgb((byte)(180-35*k),209,132,105)),1.6),radius-23,a+2.3*k,2.35);
      Point tip=Polar(radius-23,a);
      g.DrawEllipse(halo,null,tip,12,12);
      g.DrawEllipse(Ink("#FFFFF9"),Stroke("#E2BC7774",1.1),tip,3.8,3.8);
      Spark(g,tip.X,tip.Y,2.35,Ink("#B4616B"));
   }
   g.Pop();g.Pop();
   OrbitLights(g,radius);
   g.Pop();
   if(includeSky)Sky(g,slot);
   g.Pop();
 }
 void Band(DrawingContext g,double w,double h){
   bool night=Night.On;
   g.DrawRectangle(Night.Selection(night),null,new Rect(0,0,w,h));
   // The planes meet at the edge of the title, clear of the portrait.
   double cut=w*.416;
   Trace(g,Ink("#0DFFDDD0"),null,0,0,cut+14,0,cut-48,h,0,h);
   Trace(g,Ink("#2CEAA581"),null,cut+6,0,cut+38,0,cut+38-h*.7,h,cut+6-h*.7,h);
   Trace(g,Ink(night?"#ACEAC6AD":"#BFF4B17F"),null,cut+39,0,cut+44,0,cut+44-h*.7,h,cut+39-h*.7,h);
   Trace(g,Ink(night?"#D980D7DB":"#DFA2CFC7"),null,cut+48,0,cut+53,0,cut+36,24,cut+31,24);
   for(int j=0;j<17;j++){
     double x=15+j*4;
     double y=h-12-(j%5==0?9:j%3==1?5:3);
     g.DrawLine(Stroke(j%5==0?night?"#D5E8FF":"#FFE4BD":night?"#94A8C9E8":"#9ADFBDAB",1),new Point(x,y),new Point(x,h-12));
   }
   Cross(g,w,h,true);
   var white=Stroke(night?"#2CAED4FF":"#27FFF0DD",.85);
   for(int k=-1;k<4;k++){
     double x=w*.417+k*58;
     Trace(g,Ink(k%2==0?"#0FFFFFFF":"#068DE8E6"),null,x,0,x+79,0,x-11,h,x-85,h);
     Trace(g,null,white,x+70,0,x-20,h);
   }
   g.PushTransform(new ScaleTransform(w,h));
   g.PushTransform(shine);
   var clear=night?"#00B2DBFF":"#00FFECD5";
   var gleam=Theme.Fade(clear,clear,0);
   gleam.GradientStops.Add(new GradientStop(night?Color.FromArgb(38,178,219,255):Color.FromArgb(49,255,234,211),.53));
   Trace(g,gleam,null,-.105,0,.102,0,.012,1,-.195,1);
   Trace(g,Ink(night?"#4CC8E6FF":"#56FFE9C3"),null,.038,0,.040,0,-.050,1,-.052,1);
   g.Pop();g.Pop();
   for(int k=0;k<2;k++){
     if(k==1)g.PushTransform(new MatrixTransform(-1,0,0,-1,w,h));
     Trace(g,Ink("#5644435B"),null,0,0,85,0,53,32,15,32,0,47);
     Trace(g,null,Stroke(night?"#D2B6D9F6":"#E3FFD4AE"),0,53,16,37,55,37,83,9,122,9);
     Trace(g,null,Stroke(night?"#9F89DFDC":"#96ADE4DE",2),0,59,18,41,36,41);
     for(int i=0;i<4;i++){
       double x=24+8*i;Trace(g,Ink(i==3?(night?"#B18CE4DF":"#B0BCFAED"):(night?"#A2C6E1FF":"#99FFE5CE")),null,x,16,x+4,16,x-5,25,x-9,25);
     }
     if(k==1)for(int i=0;i<7;i++)for(int j=0;j<3;j++)
       g.DrawEllipse(Ink("#50FFFFFF"),null,new Point(13+i*7,h-28+j*7),.95,.95);
     if(k==1)g.Pop();
   }
   Twinkle(g,w*.562,h*.46,5,Ink(night?"#EBDEEEFF":"#F6FFE6CB"));
   Trace(g,null,Stroke("#A1F4D2B5"),0,h-5,w*.29,h-5,w*.29+9,h-14,w*.385,h-14,w*.385+9,h-5,w,h-5);
   Trace(g,Ink(night?"#B5E5B292":"#CAE5B292"),null,w*.3,h,w*.3+10,h-10,w*.374,h-10,w*.374+10,h);
   Trace(g,null,Stroke(night?"#A9ABD5F8":"#CCF2D2B6"),0,2,w,2);
 }
}
