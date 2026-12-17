using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path=System.IO.Path;

internal sealed partial class PaintPage {
 Color secondary=Colors.White;
 static Color Hsv(double h,double s,double v){
   h=(h+720)%360/60;double c=v*s,x=c*(1-Math.Abs(h%2-1)),m=v-c;
   return Color.FromRgb(Byte(255*(m+(h<1||h>=5?c:h<2||h>=4?x:0))),
     Byte(255*(m+(h>=1&&h<3?c:h<4?x:0))),Byte(255*(m+(h>=3&&h<5?c:h>=2?x:0))));
 }
 static LinearGradientBrush Spectrum(double offset=0,double s=1,double v=1){
   var b=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
   for(int i=0;i<=24;i++)b.GradientStops.Add(new GradientStop(Hsv(offset+15*i,s,v),i/24.0));
   return b;
 }
 static Image Stripe(Brush colors,double width,double height){
   var draw=new DrawingImage(new GeometryDrawing(colors,null,new RectangleGeometry(new Rect(0,0,width,height))));
   return new Image{Width=width,Height=height,Source=draw,Stretch=Stretch.Fill};
 }
 Grid ColorField(string text,Slider slider,string unit){
   var g=new Grid{Margin=new Thickness(0,3,0,3)};
   foreach(int width in new[]{52,0,49,14})g.ColumnDefinitions.Add(new ColumnDefinition{Width=width==0?new GridLength(1,GridUnitType.Star):new GridLength(width)});
   g.Children.Add(Label(text,12.5));slider.Template=(ControlTemplate)Resources["ColorTrack"];
   SetColumn(slider,1);g.Children.Add(slider);
   var edit=new TextBox{Text=slider.Value.ToString("0"),TextAlignment=TextAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,
     Background=Theme.Ink("#FAF1EB"),Foreground=Theme.Ink("#553847"),FontSize=13,Margin=new Thickness(4,0,0,0),BorderThickness=new Thickness(0),Height=25};
   SetColumn(edit,2);g.Children.Add(edit);
   var suffix=Label(unit,11);suffix.HorizontalAlignment=HorizontalAlignment.Right;SetColumn(suffix,3);g.Children.Add(suffix);
   bool syncValue=false;
   slider.ValueChanged+=(o,e)=>{if(!syncValue)edit.Text=slider.Value.ToString("0");};
   edit.TextChanged+=(o,e)=>{int n;if(int.TryParse(edit.Text,out n)){syncValue=true;slider.Value=Clamp(n,slider.Minimum,slider.Maximum);syncValue=false;}};
   edit.LostFocus+=(o,e)=>edit.Text=slider.Value.ToString("0");
   edit.GotKeyboardFocus+=(o,e)=>edit.SelectAll();
   edit.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Up||e.Key==Key.Down){slider.Value+=e.Key==Key.Up?1:-1;e.Handled=true;}};
   return g;
 }
 static BitmapSource WheelPixels(double hue){
   const int w=210;
   var data=new byte[w*w*4];
   for(int y=0;y<w;y++)for(int x=0;x<w;x++){
     int k=(y*w+x)*4;double dx=x-105,dy=y-105,rad=Math.Sqrt(dx*dx+dy*dy);
     Color c;double coverage;
     if(rad>=90.5&&rad<=104.5){
       coverage=Math.Min(1,Math.Min(rad-90.5,104.5-rad));
       c=Hsv(Math.Atan2(dy,dx)*180/Math.PI,1,1);
     }else{
       double p=(dx+43)/129,white=(1-p-dy/74.48)/2;
       coverage=Clamp(.5+129*Math.Min(p,Math.Min(white,1-p-white)),0,1);
       if(coverage==0)continue;
       p=Clamp(p,0,1);white=Clamp(white,0,1-p);double v=white+p;
       c=Hsv(hue,v==0?0:p/v,v);
     }
     data[k]=c.B;data[k+1]=c.G;data[k+2]=c.R;data[k+3]=Byte(255*coverage);
   }
   var img=BitmapSource.Create(w,w,96,96,PixelFormats.Bgra32,null,data,w*4);img.Freeze();return img;
 }
 static Ellipse CursorDot(Canvas host){
   var ring=new Ellipse{Width=12,Height=12,Stroke=Brushes.White,StrokeThickness=2,IsHitTestVisible=false,
     Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Colors.Black,ShadowDepth=0,BlurRadius=3,Opacity=1}};
   host.Children.Add(ring);return ring;
 }
 static void DotAt(Ellipse dot,double x,double y){Canvas.SetLeft(dot,x-6);Canvas.SetTop(dot,y-6);}
 static Color ParseRgb(string s){return (Color)ColorConverter.ConvertFromString("#"+s.Trim().TrimStart('#'));}
 void PickColor(){
   var initial=ink;var originalBack=secondary;
   var panel=new StackPanel{Width=286};
   var header=new DockPanel{LastChildFill=false};
   var h=Range(0,359,0);var s=Range(0,100,0);var b=Range(0,100,0);
   var area=new Grid{Height=214,Margin=new Thickness(0,6,0,5)};
   var wheel=new Canvas{Width=210,Height=210,Background=Brushes.Transparent};
   var image=new Image{Width=210,Height=210};wheel.Children.Add(image);area.Children.Add(wheel);
   var hDot=CursorDot(wheel);var sbDot=CursorDot(wheel);
   var palette=new WrapPanel();
   var colors=new ScrollViewer{Content=palette,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Visibility=Visibility.Collapsed};
   Theme.StyleRail(colors);area.Children.Add(colors);
   var current=new Image{Width=25,Height=23};var back=new Image{Width=25,Height=23};
   var code=new TextBox{Width=74,MaxLength=7,Height=26,VerticalContentAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Center,
     Foreground=Theme.Ink("#653545"),Background=Theme.Ink("#F8EFE9"),BorderThickness=new Thickness(0),FontSize=13};
   bool syncColor=false;
   double shown=-1;
   Action render=()=>{
     if(shown!=h.Value){shown=h.Value;image.Source=WheelPixels(shown);}
     var pure=Hsv(h.Value,1,1);
     s.Tag=Stripe(new LinearGradientBrush(Colors.White,pure,0),200,6).Source;
     b.Tag=Stripe(new LinearGradientBrush(Colors.Black,Hsv(h.Value,s.Value/100,1),0),200,6).Source;
     var a=h.Value*Math.PI/180;DotAt(hDot,105+97*Math.Cos(a),105+97*Math.Sin(a));
     double v=b.Value*.01,p=v*s.Value*.01;
     DotAt(sbDot,62+129*p,105+74.48*(1+p-2*v));
     current.Source=swatch.Source;back.Source=Stripe(new SolidColorBrush(secondary),25,23).Source;
     code.Text=ink.ToString().Substring(3);
   };
   Action<Color> load=c=>{
     syncColor=true;
     var rgb=System.Drawing.Color.FromArgb(c.R,c.G,c.B);
     int high=Math.Max(c.R,Math.Max(c.G,c.B)),low=Math.Min(c.R,Math.Min(c.G,c.B));
     if(high!=low)h.Value=Math.Round(rgb.GetHue())%360;
     s.Value=high==0?0:Math.Round(100.0*(high-low)/high);b.Value=Math.Round(high*100.0/255);
     SetInk(c);syncColor=false;render();
   };
   h.Tag=Stripe(Spectrum(),200,6).Source;
   foreach(var field in new[]{h,s,b})field.ValueChanged+=(o,e)=>{if(syncColor)return;SetInk(Hsv(h.Value,s.Value/100,b.Value/100));render();};
   bool outer=false;
   Action<Point> move=pos=>{
     double x=pos.X-105,y=pos.Y-105;
     if(outer){h.Value=Math.Round((Math.Atan2(y,x)*180/Math.PI+360)%360)%360;return;}
     double p=Clamp((x+43)/129,0,1),white=Clamp((1-p-y/74.48)/2,0,1-p);
     double v=p+white;syncColor=true;s.Value=v==0?0:Math.Round(p/v*100);b.Value=Math.Round(v*100);syncColor=false;
     SetInk(Hsv(h.Value,s.Value/100,b.Value/100));render();
   };
   wheel.MouseLeftButtonDown+=(o,e)=>{var point=e.GetPosition(wheel);outer=(point-new Point(105,105)).Length>=89;wheel.CaptureMouse();move(point);};
   wheel.MouseMove+=(o,e)=>{if(wheel.IsMouseCaptured)move(e.GetPosition(wheel));};
   wheel.MouseLeftButtonUp+=(o,e)=>wheel.ReleaseMouseCapture();
   Action refresh=null;
   refresh=()=>{
     palette.Children.Clear();
     foreach(var item in savedColors.Concat(defaults).Distinct()){
       string value=item;var color=ParseRgb(value);
       var tile=Theme.Button(Stripe(new SolidColorBrush(color),36,31),"#"+value+"  ·  右键移除自存颜色",Brushes.Transparent,2,()=>load(color));
       tile.Margin=new Thickness(3);
       tile.PreviewMouseRightButtonDown+=(o,e)=>{e.Handled=true;if(savedColors.Contains(value)){StoreColor(value,true);refresh();}};
       palette.Children.Add(tile);
     }
   };
   Action<bool> tabs=show=>{wheel.Visibility=show?Visibility.Collapsed:Visibility.Visible;colors.Visibility=show?Visibility.Visible:Visibility.Collapsed;};
   Add(header,Cmd("色轮",()=>tabs(false)),Dock.Left);Add(header,Cmd("色板",()=>tabs(true)),Dock.Left);
   Add(header,Cmd("＋ 存色",()=>{var value=ink.ToString().Substring(3);StoreColor(value,false);refresh();tabs(true);}),Dock.Right);
   panel.Children.Add(header);
   panel.Children.Add(ColorField("色相 H",h,"°"));panel.Children.Add(ColorField("饱和 S",s,"%"));panel.Children.Add(ColorField("亮度 B",b,"%"));panel.Children.Add(area);
   var footer=Row();footer.Children.Add(current);footer.Children.Add(Theme.Button(back,"交换前景色与背景色  X",Brushes.Transparent,0,()=>{var fg=ink;load(secondary);secondary=fg;render();}));
   footer.Children.Add(Label("   # ",12));footer.Children.Add(code);
   Action read=()=>{var str=code.Text.Trim().TrimStart('#');if(str.Length==6&&str.All(Uri.IsHexDigit))load(ParseRgb(str));else render();};
   code.LostKeyboardFocus+=(o,e)=>read();code.KeyDown+=(o,e)=>{if(e.Key==Key.Enter){read();e.Handled=true;}};
   footer.Children.Add(Cmd("取消",()=>cancelSheet()));footer.Children.Add(Cmd("确定",()=>{read();CloseSheet();},null,true));
   panel.Children.Add(footer);load(initial);refresh();
   Flyout(panel,null,()=>{secondary=originalBack;SetInk(initial);});
 }
 void Adjust(){
   if(!CanPaint())return;
   if(maskMode){Say("点图层缩略图，再调整颜色");return;}
   var panel=new StackPanel{Width=352};
   var title=new DockPanel();title.Children.Add(Label("色相 / 饱和度",16,true));
   var scope=Label(selection==null?"当前图层":"仅限选区",12);scope.HorizontalAlignment=HorizontalAlignment.Right;title.Children.Add(scope);panel.Children.Add(title);
   var row=Row();row.Margin=new Thickness(0,12,0,8);row.Children.Add(Label("颜色范围    ",12));
   var channel=new ComboBox{Width=90,Height=27,ItemsSource=new[]{"全图","红色","黄色","绿色","青色","蓝色","洋红"},SelectedIndex=0};
   var preset=new ComboBox{Width=118,Height=27,ItemsSource=new[]{"默认","提高饱和度","褪色","黑白","暖棕着色","冷蓝着色","自定"},SelectedIndex=0};
   row.Children.Add(channel);row.Children.Add(Label("      预设    ",12));row.Children.Add(preset);panel.Children.Add(row);
   var hue=Range(-180,180,0);var sat=Range(-100,100,0);var light=Range(-100,100,0);
   panel.Children.Add(ColorField("色相",hue,"°"));panel.Children.Add(ColorField("饱和度",sat,"%"));panel.Children.Add(ColorField("明度",light,"%"));
   var reference=Stripe(Spectrum(),352,9);var adjusted=new Image{Width=352,Height=9,Margin=new Thickness(0,2,0,12)};
   reference.Margin=new Thickness(0,12,0,0);panel.Children.Add(reference);panel.Children.Add(adjusted);
   var flags=Row();
   var colorize=new CheckBox{Content="着色",Width=65};var preview=new CheckBox{Content="预览",IsChecked=true,Width=65};
   flags.Children.Add(colorize);flags.Children.Add(preview);flags.Children.Add(Label("按住原图可临时对照",12));panel.Children.Add(flags);
   var bar=Row();bar.Margin=new Thickness(0,14,0,0);panel.Children.Add(bar);
   var original=Layer;var image=images[index];var before=image.Source;
   bool sync=false,hold=false,closed=false;int generation=0;
   PaintLayer result=null;
   var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(64)};
   Action paint=()=>{image.Source=hold||preview.IsChecked!=true||result==null?before:result.Image();};
   var src=original.pixels;var selected=selection;int width=doc.width,height=doc.height;
   Func<Task<PaintLayer>> compute=async ()=>{
     int version=generation,range=channel.SelectedIndex;
     double degrees=hue.Value,strength=sat.Value,value=light.Value;bool tint=colorize.IsChecked==true;
     return await Task.Run(()=>{
       var l=original.Copy();l.pixels=(byte[])src.Clone();
       for(int j=0;j<l.h;j++){
         if(Volatile.Read(ref generation)!=version)return null;
         int y=l.y+j;if(y<0||y>=height)continue;
         for(int i=Math.Max(0,-l.x);i<l.w&&l.x+i<width;i++){
           int k=(j*l.w+i)*4;
           if(src[k+3]>0&&(selected==null||selected[y*width+i+l.x]!=0))Hsl(l.pixels,k,degrees,strength,value,range,tint);
         }
       }
       return l;
     });
   };
   timer.Tick+=async(o,e)=>{
     timer.Stop();var res=await compute();
     if(res!=null&&!closed){result=res;paint();}
   };
   Action schedule=()=>{
     if(sync)return;
     timer.Stop();Interlocked.Increment(ref generation);result=null;
     bool tint=colorize.IsChecked==true;
     double color=hue.Value+(channel.SelectedIndex>0?(channel.SelectedIndex-1)*60:0);
     var pure=Hsv(color,1,1);
     hue.Tag=Stripe(Spectrum(tint?0:180),200,6).Source;
     sat.Tag=Stripe(new LinearGradientBrush(Colors.Gray,pure,0),200,6).Source;
     var gradient=new LinearGradientBrush(Colors.Black,Colors.White,0);gradient.GradientStops.Add(new GradientStop(pure,.5));light.Tag=Stripe(gradient,200,6).Source;
     var scale=new LinearGradientBrush{StartPoint=new Point(),EndPoint=new Point(1,0)};
     for(int i=0;i<=48;i++){
       var rgb=Hsv(i*7.5,1,1);var bytes=new byte[]{rgb.B,rgb.G,rgb.R,255};
       Hsl(bytes,0,hue.Value,sat.Value,light.Value,channel.SelectedIndex,tint);
       scale.GradientStops.Add(new GradientStop(Color.FromRgb(bytes[2],bytes[1],bytes[0]),i/48.0));
     }
     adjusted.Source=Stripe(scale,352,9).Source;
     if(preview.IsChecked==true)timer.Start();else paint();
   };
   Action<bool> limits=on=>{
     hue.Minimum=on?0:-180;hue.Maximum=on?359:180;sat.Minimum=on?0:-100;channel.IsEnabled=!on;
     if(on)channel.SelectedIndex=0;
   };
   Action<int> set=p=>{
     sync=true;bool tint=p==4||p==5;limits(tint);colorize.IsChecked=tint;channel.SelectedIndex=0;
     hue.Value=p==4?27:p==5?213:0;sat.Value=tint?35:p==1?25:p==2?-38:p==3?-100:0;light.Value=p==2?8:0;
     preset.SelectedIndex=p;sync=false;schedule();
   };
   preset.SelectionChanged+=(o,e)=>{if(!sync&&preset.SelectedIndex<6)set(preset.SelectedIndex);};
   colorize.Click+=(o,e)=>{sync=true;limits(colorize.IsChecked==true);sat.Value=colorize.IsChecked==true?35:0;sync=false;preset.SelectedIndex=6;schedule();};
   channel.SelectionChanged+=(o,e)=>{if(!sync){preset.SelectedIndex=6;schedule();}};
   foreach(var slider in new[]{hue,sat,light})slider.ValueChanged+=(o,e)=>{if(!sync){preset.SelectedIndex=6;schedule();}};
   preview.Click+=(o,e)=>schedule();
   var compare=Cmd("原图",()=>{});compare.PreviewMouseLeftButtonDown+=(o,e)=>{hold=true;paint();};compare.LostMouseCapture+=(o,e)=>{hold=false;paint();};
   bar.Children.Add(compare);bar.Children.Add(Cmd("重置",()=>set(0)));
   bar.Children.Add(new Border{Width=85});bar.Children.Add(Cmd("取消",()=>cancelSheet()));
   bar.Children.Add(Cmd("确定",async ()=>{
     if(closed)return;
     timer.Stop();Interlocked.Increment(ref generation);
     if(hue.Value==0&&sat.Value==0&&light.Value==0&&colorize.IsChecked!=true){cancelSheet();return;}
     panel.IsEnabled=false;int check=generation;
     var final=result??await compute();
     if(closed||check!=generation||final==null)return;
     closed=true;BeginEdit();doc.layers[index]=final;ShowLayer(index);CloseSheet();
   },null,true));
   Flyout(panel,null,()=>{timer.Stop();Interlocked.Increment(ref generation);closed=true;image.Source=before;});
   schedule();
 }
}
