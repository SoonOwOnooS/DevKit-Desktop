using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Input;
using System.Diagnostics;

internal sealed class PointerFx : Canvas {
 static readonly Geometry spark=Geometry.Parse("M0,-6 Q.7,-.8 5,0 Q.7,.75 0,6 Q-.7,.75 -5,0 Q-.7,-.8 0,-6 Z");
 static readonly Geometry gem=Geometry.Parse("M0,-3 L2,0 0,3 -2,0 Z");
 static readonly Brush[] shades={Theme.Ink("#C27A69"),Theme.Ink("#D49149"),Theme.Ink("#8D4861")};
 readonly Stopwatch watch=Stopwatch.StartNew();
 long previous=-200;int turn;
 Point last;
 internal static bool Enabled=true;
 internal PointerFx(Grid root,LivePortrait actor){
   ClipToBounds=true;IsHitTestVisible=false;Focusable=false;Panel.SetZIndex(this,110);root.Children.Add(this);
   root.PreviewMouseMove+=(s,e)=>{
     if(!Enabled||Atmosphere.Still||e.LeftButton==MouseButtonState.Pressed||watch.ElapsedMilliseconds-previous<27)return;
     var p=e.GetPosition(this);
     if((p-last).Length<10)return;
     previous=watch.ElapsedMilliseconds;last=p;
     if(actor.SparkAt(this,p,false))return;
     Emit(p,turn%2==0?4:-3,13,turn++%3,305,false);
   };
   root.AddHandler(UIElement.PreviewMouseLeftButtonDownEvent,new MouseButtonEventHandler((s,e)=>{
     if(!Enabled||Atmosphere.Still)return;
     var p=e.GetPosition(this);
     if(actor.SparkAt(this,p,true))return;
     for(int i=0;i<7;i++){
        double a=(i+.2)*2*Math.PI/7,r=i%2==0?25:18;
        Emit(p,Math.Cos(a)*r,Math.Sin(a)*r,i,350,true);
     }
   }),true);
 }
 void Emit(Point p,double x,double y,int i,int ms,bool click){
   if(Children.Count>=30)return;
   var move=new TranslateTransform();
   var shape=new System.Windows.Shapes.Path{Data=i%2==0?spark:gem,Fill=shades[i%3],Stroke=Brushes.White,StrokeThickness=.68,RenderTransform=move,IsHitTestVisible=false};
   SetLeft(shape,p.X);SetTop(shape,p.Y);Children.Add(shape);
   var time=new Duration(TimeSpan.FromMilliseconds(ms));var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
   move.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(0,x,time){EasingFunction=ease});
   move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,y,time){EasingFunction=ease});
   var fade=new DoubleAnimation(click?1:.78,0,time){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseIn}};
   fade.Completed+=(s,e)=>Children.Remove(shape);shape.BeginAnimation(OpacityProperty,fade);
 }
}
