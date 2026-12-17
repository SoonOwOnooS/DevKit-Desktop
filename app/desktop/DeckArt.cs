using System;
using System.Windows;
using System.Windows.Media;

// These layers share the pause and visibility clocks with the home screen.
internal sealed partial class HomeArt {
 bool vinyl,playing,library;
 internal static HomeArt Vinyl(){return new HomeArt(false){vinyl=true,Width=28,Height=28};}
 internal static HomeArt LibraryArt(){return new HomeArt(false){library=true};}
 internal void Playing(bool on){
   if(playing==on)return;
   playing=on;Motion();InvalidateVisual();
 }
 void Record(DrawingContext g,double w,double h){
   g.PushTransform(new TranslateTransform(w*.49,h*.51));
   var center=new Point();
   g.DrawEllipse(Ink("#32A87969"),null,new Point(.25,.75),11.9,11.9);
   g.DrawEllipse(Theme.Fade(playing?"#83485D":"#AC9995",playing?"#39273B":"#756571",55),
     Stroke(playing?"#643747":"#958486",.7),center,11.55,11.55);
   g.PushTransform(outer);
   foreach(double radius in new[]{6.7,8.4,10.2}){
     g.DrawEllipse(null,Stroke("#48F8D4B6",.52),center,radius,radius);
     Arc(g,Stroke("#D5FFCDA3",.92),radius,214-radius,34+radius);
     Arc(g,Stroke("#95A8DBD0",.9),radius,33,24);
   }
   g.DrawEllipse(Ink(playing?"#EB9C75":"#DECDC3"),Stroke("#FFDBAD",.8),center,4.65,4.65);
   g.DrawEllipse(Ink("#6F334D"),null,new Point(0,-3),.86,.86);
   g.DrawEllipse(Ink("#FFF9EE"),Stroke("#743948",.67),center,1.22,1.22);
   g.Pop();
   // The fixed tonearm lifts clear of the grooves when paused.
   g.PushTransform(new RotateTransform(playing?0:-23,10,-10));
   var arm=Geometry.Parse("M10,-10 L10,-2 6.6,3.5");
   g.DrawGeometry(null,Stroke("#8B433E50",3.3),arm);
   g.DrawGeometry(null,Stroke("#FFE4AF",1.65),arm);
   g.DrawEllipse(Ink("#945160"),Stroke("#F9DEAF",1),new Point(10,-10),2.15,2.15);
   Trace(g,Ink("#FFF6D9"),null,7.2,.9,9,2,6.8,5.4,5,4.3);
   g.Pop();g.Pop();
 }
 void Library(DrawingContext g,double w,double h){
   var line=Stroke("#48986376",.8);
   const double pitch=22;
   var dot=new DrawingBrush(new GeometryDrawing(Ink("#26965567"),null,new EllipseGeometry(new Point(11,10),.76,.76))){
     ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,pitch,pitch),
     ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,pitch,pitch),TileMode=TileMode.Tile
   };
   dot.Freeze();g.DrawRectangle(dot,null,new Rect(0,0,w,h));
   double a=Math.Min(w-448,Math.Max(225,w*.345));
   var seam=Stroke(Night.On?"#6B102441":"#D8FFFAEF",1);
   Trace(g,Ink("#20995969"),seam,a-76,0,a+114,0,a-25,119,a-122,119);
   Trace(g,Ink("#2DEA9B6C"),seam,a-76,0,a-28,0,a-86,59,a-116,59);
   Trace(g,Ink("#22895771"),seam,a-28,0,a+109,0,a+40,43);
   Trace(g,Ink("#3082C7BD"),seam,a+116,0,a+168,0,a+168-h*.79,h,a+116-h*.79,h);
   Trace(g,Ink("#1AB57E75"),null,w,68,w,h,w-h*.78,h);
   Trace(g,Ink("#2398C5C1"),seam,w-143,h,w-41,h-91,w-17,h-53,w,h-66,w,h);
   Trace(g,Ink("#2FA15C69"),seam,w-143,h,w-41,h-91,w-72,h);
   for(int i=0;i<3;i++){
     double x=a+175+i*6;
     Trace(g,null,line,x,0,x-46,55,x-74,55,x-h*.8,h);
   }
   // An off-centre dial is visible in the header and between shelves.
   g.PushClip(new RectangleGeometry(new Rect(0,0,w,69)));
   g.PushTransform(new TranslateTransform(a,130));
   g.DrawEllipse(null,line,new Point(),115,115);
   g.DrawEllipse(null,Stroke("#39AE6C60",.65),new Point(),146,146);
   g.PushTransform(outer);
   for(int i=0;i<120;i++){
     double angle=i*3;
     g.DrawLine(line,Polar(i%5==0?126:130,angle),Polar(134,angle));
   }
   for(int i=0;i<4;i++){
     double u=i*90+7;
     Arc(g,Stroke("#92B67878",1.4),140,u,42);
     Arc(g,Stroke("#B563B8AD",2.5),140,u+43,8);
     g.DrawEllipse(Ink("#BA904862"),Stroke("#FFFFF5",1),Polar(140,u+63),3,3);
   }
   g.Pop();g.PushTransform(inner);
   for(int i=0;i<6;i++){
     Arc(g,Stroke("#A9D08F69",1.25),109,i*60+4,35);
     g.PushTransform(new RotateTransform(i*60));
     Trace(g,Ink("#BB9B5F71"),seam,109,0,115,-4.5,121,0,115,4.5);
     g.Pop();
   }
   g.Pop();g.Pop();g.Pop();
   g.PushTransform(drift);
   for(int i=0;i<9;i++){
     double x=146+(i*111.0)%(w-153),y=8+(i*37)%54;
     Spark(g,x,y,i%2==0?3.2:2,Ink(i%3==0?"#96935063":"#B7CB8268"));
   }
   for(int i=0;i<12;i++){
     double x=19+(i*173.0)%(w-32),y=136+(h-180)*((i*47+7)%101)/101.0;
     double d=2+(i%3);
     Trace(g,Ink(i%3==0?"#81AC6873":"#9397C9C3"),null,x-d,y,x,y-d,x+d,y,x,y+d);
     if(i%3==0)Trace(g,null,line,x-d-4,y,x,y-d-4,x+d+4,y,x,y+d+4,x-d-4,y);
   }
   g.Pop();
   // The thin light runs under the toolbar, outside the game artwork.
   g.PushTransform(new TranslateTransform(0,65));
   g.PushTransform(new ScaleTransform(w,1));
   g.PushTransform(shine);
   g.DrawRectangle(Theme.Fade("#00B87972","#BEBA7A70",0),null,new Rect(-.12,0,.12,1));
   g.DrawRectangle(Theme.Fade("#B286C9BA","#0086C9BA",0),null,new Rect(0,0,.035,1));
   g.Pop();g.Pop();g.Pop();
 }
}
