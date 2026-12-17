using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

internal sealed partial class HomeArt {
 bool petConsole;
 internal static HomeArt PetOrbit(){return new HomeArt(false){petConsole=true,Width=332,Height=244};}
 double ratio;
 internal void ZoomMark(double amount){
   amount=Math.Round(Math.Min(1,Math.Max(0,amount)),2);
   if(ratio!=amount){ratio=amount;InvalidateVisual();}
 }
 void OrbitFace(DrawingContext g){
   var wire=Stroke("#D1936A70",1);
   var rim=Stroke("#EFFFFBF0",2.7);
   foreach(var line in new[]{rim,wire}){
     Trace(g,null,line,74,15,188,15,236,63,252,63);
     Trace(g,null,line,96,223,168,223,200,191,238,191);
     Trace(g,null,line,164,116,212,116);
   }
   Trace(g,Ink("#DCAD89"),null,103,12,152,12,158,18,109,18);
   for(int i=0;i<4;i++){
     double x=80+6*i;
     Trace(g,Ink(i==3?"#7AB6B2":"#8D495B"),null,x,12,x+3,12,x+9,18,x+6,18);
   }
   // Light travels along the exposed wire, not over the button labels.
   var lane=Geometry.Parse("M74,12 H188 L236,60 H249 V65 H234 L186,18 H74 Z M97,220 H166 L198,188 H224 V194 H201 L169,226 H97 Z M170,112 H209 V120 H170 Z");
   g.PushClip(lane);
   g.PushTransform(new ScaleTransform(332,1));g.PushTransform(sweep);
   g.DrawRectangle(Theme.Fade("#00ABF2DA","#BAA9F1DB",0),null,new Rect(-.14,0,.14,244));
   g.DrawRectangle(Ink("#FFBC7B"),null,new Rect(0,0,.019,244));
   g.Pop();g.Pop();g.Pop();
   g.PushTransform(new TranslateTransform(258,116));
   g.DrawEllipse(Theme.Fade("#462C42","#723B52",60),Stroke("#FFF9EC",1.6),new Point(),48,48);
   // The progress arc follows the actual zoom, independently of the moving dial.
   Arc(g,Stroke("#B3E0ADB1",1.4),41,135,270);
   Arc(g,Stroke("#F9BB83",2.6),41,135,Math.Max(.02,270*ratio));
   g.DrawEllipse(Ink("#A4E4DA"),null,Polar(41,135+270*ratio),2.5,2.5);
   for(int i=0;i<=36;i++){
     double a=135+7.5*i;
     g.DrawLine(Stroke(i%6==0?"#FFE0B6":"#87F6E0DE",i%6==0?1.3:.7),Polar(38,a),Polar(i%6==0?33:36,a));
   }
   g.PushTransform(pulse);
   g.PushTransform(outer);
   foreach(int a in new[]{0,180}){
     Arc(g,rim,52,a+2,132);Arc(g,wire,52,a+2,132);
     Arc(g,Stroke("#E281BDBA",2.4),52,a+136,18);
     var p=Polar(52,a+160);
     Trace(g,Ink("#A9535B"),Stroke("#FFF8EC",1),p.X-4,p.Y,p.X,p.Y-4,p.X+4,p.Y,p.X,p.Y+4);
   }
   g.Pop();g.Pop();
   g.PushTransform(inner);
   Arc(g,Stroke("#CCFFF4DF",1.7),46,0,42);
   Arc(g,Stroke("#FF9CD3C7",1.7),46,180,42);
   g.Pop();
   Spark(g,0,27,3.4,Ink("#FFD69C"));
   g.Pop();
 }
}

internal sealed partial class DesktopPet {
 bool details;
 Button detailEntry;
 const double OrbitWidth=332,OrbitHeight=244;
 void ToggleDetails(){
   if(!MenuOpen)return;
   details=!details;
   var bounds=Work(BodyCenter);
   pane.Width=Math.Min(details?SettingsWidth:OrbitWidth,bounds.Width-12);
   pane.Height=Math.Min(details?SettingsHeight:OrbitHeight,bounds.Height-12);
   pane.Content=details?MenuCard():PetActions();
   PlacePane();Atmosphere.Reveal((FrameworkElement)pane.Content);
 }
 FrameworkElement PetActions(){
   var panel=new Canvas{Width=OrbitWidth,Height=OrbitHeight};
   bool right=body.Left-OrbitWidth-10<Work(BodyCenter).Left;
   petArt=HomeArt.PetOrbit();Put(panel,petArt,0,0);
   if(!Atmosphere.Still)petArt.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(335)){FillBehavior=FillBehavior.Stop});
   if(right){petArt.RenderTransformOrigin=new Point(.5,.5);petArt.RenderTransform=new ScaleTransform(-1,1);}
   int index=0;
   Action<FrameworkElement,double,double> anchor=(item,x,y)=>{
     Put(panel,item,(right?OrbitWidth-x:x)-item.Width*.5,y-item.Height*.5);
     if(Atmosphere.Still)return;
     var shift=new TranslateTransform();var nudge=new TranslateTransform();
     var group=new TransformGroup();group.Children.Add(shift);group.Children.Add(nudge);
     item.RenderTransform=group;
     int order=index++;
     double side=right?-1:1;
     var duration=TimeSpan.FromMilliseconds(265+order*16);
     var delay=TimeSpan.FromMilliseconds(order*23);
     Action<DependencyProperty,double,double> sweep=(axis,offset,curve)=>{
        var slide=new DoubleAnimationUsingKeyFrames{BeginTime=delay,FillBehavior=FillBehavior.Stop};
        slide.KeyFrames.Add(new LinearDoubleKeyFrame(offset,KeyTime.FromTimeSpan(TimeSpan.Zero)));
        slide.KeyFrames.Add(new SplineDoubleKeyFrame(curve,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(duration.TotalMilliseconds*.56)),new KeySpline(.2,.7,.45,1)));
        slide.KeyFrames.Add(new SplineDoubleKeyFrame(0,KeyTime.FromTimeSpan(duration),new KeySpline(.24,.55,.38,1)));
        shift.BeginAnimation(axis,slide);
     };
     sweep(TranslateTransform.XProperty,side*(258-x)*.68,side*(y-116)*.05);
     sweep(TranslateTransform.YProperty,(116-y)*.66,order==0?0:(y-116)*.044);
     item.Opacity=0;
     item.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(135)){BeginTime=delay});
     if(item is Button){
        Action<bool> respond=on=>{
          Atmosphere.Tween(nudge,TranslateTransform.XProperty,on?side*(x-258)*.025:0,145);
          Atmosphere.Tween(nudge,TranslateTransform.YProperty,on?(y-116)*.025:0,155);
        };
        item.MouseEnter+=(s,e)=>respond(true);item.MouseLeave+=(s,e)=>respond(false);
     }
   };
   Func<string,string,Action,int,Button> plate=(title,icon,click,n)=>{
     bool primary=n==2;
     double w=primary?164:144,h=primary?52:42;
     string outline=primary?"M0,12 L12,0 H164 V39 L151,52 H0 Z":"M0,10 L10,0 H144 V32 L134,42 H0 Z";
     var b=Facet(title,icon,click,w,h,outline,primary);
     var face=(Grid)b.Content;
     var row=(StackPanel)face.Children[2];
     row.Margin=new Thickness(8,0,0,0);
     var text=(TextBlock)row.Children[1];
     text.FontSize=primary?17:15;text.Margin=new Thickness(8,0,0,0);
     var cap=new System.Windows.Shapes.Path{Data=Geometry.Parse(primary?"M0,12 L12,0 H22 L8,14 V52 H0 Z":"M0,10 L10,0 H16 L5,11 V42 H0 Z"),
       Fill=Theme.Ink(primary?"#F2AC7F":"#825065"),IsHitTestVisible=false};
     face.Children.Add(cap);
     var tick=Theme.Text("0"+n,10,primary?"#F4CEAD":"#AB766D",true);
     tick.FontFamily=new FontFamily("Consolas");tick.HorizontalAlignment=HorizontalAlignment.Left;
     tick.Margin=new Thickness(primary?19:15,0,0,0);face.Children.Add(tick);
     var edge=new System.Windows.Shapes.Path{Data=Geometry.Parse(primary?"M140,49 L160,29 H164 L144,49 Z M130,49 L138,41 H142 L134,49 Z":"M124,39 L142,21 V25 L128,39 Z"),
       Fill=Theme.Ink(primary?"#AFE4D9":"#C9967D"),IsHitTestVisible=false};
     face.Children.Add(edge);
     return b;
   };
   var value=new StackPanel{Width=72,Height=42,IsHitTestVisible=false};
   var scale=Theme.Text("Z O O M",9.5,"#FFDCB8",true);scale.HorizontalAlignment=HorizontalAlignment.Center;
   sizeReadout=Theme.Text("",19,"#FFFAF0",true);
   sizeReadout.FontFamily=new FontFamily("Consolas");sizeReadout.TextAlignment=TextAlignment.Center;
   sizeReadout.Margin=new Thickness(0,3,0,0);value.Children.Add(scale);value.Children.Add(sizeReadout);
   anchor(value,258,116);
   anchor(plate("聊天","chat",Ask,2),92,116);
   anchor(plate("工作台","back",shell.LeavePet,1),110,50);
   detailEntry=plate("设定","settings",ToggleDetails,3);
   anchor(detailEntry,110,182);
   larger=Facet("放大","plus",()=>ResizePet(1.12),41,34,"M0,0 H41 V24 L31,34 H0 Z",true,false,true);
   smaller=Facet("缩小（最低 85%）","min",()=>ResizePet(1/1.12),41,34,"M0,10 L10,0 H41 V34 H0 Z",false,false,true);
   anchor(smaller,232,207);anchor(larger,284,207);
   SetDial();
   return new Viewbox{Child=panel,Stretch=Stretch.Uniform};
 }
 void SetDial(){
   sizeReadout.Text=Math.Round(Percent)+"%";
   smaller.IsEnabled=CanShrink;larger.IsEnabled=CanGrow;
   petArt.ZoomMark((body.Height-MinimumHeight)/Math.Max(1,ceiling-MinimumHeight));
 }
}
