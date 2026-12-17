using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Input;
using P = System.Windows.Shapes.Path;
using System.Collections.Generic;

internal static class Theme{
 internal static Brush Ink(string value){return (Brush)new BrushConverter().ConvertFromString(value);}
 internal static LinearGradientBrush Fade(string a,string b,double deg=30){return new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a),(Color)ColorConverter.ConvertFromString(b),deg);}
 static readonly Dictionary<string,BitmapSource> assets=new Dictionary<string,BitmapSource>();
 internal static BitmapSource Art(string key){
   if(!assets.ContainsKey(key)){
    var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;
    b.UriSource=new Uri(Path.Combine(Engine.Root,@"app\desktop\design",key+".png"));b.EndInit();b.Freeze();assets[key]=b;
   }
   return assets[key];
 }
 internal static Image Image(string key,double size){
   var i=new Image{Width=size,Height=size,Source=Art(key),Stretch=Stretch.Uniform};
   RenderOptions.SetBitmapScalingMode(i,BitmapScalingMode.HighQuality);return i;
 }
 internal static TextBlock Text(string value,double size,string color,bool bold=false){
   return new TextBlock{Text=value,Foreground=Ink(color),FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center};
 }
 internal static StackPanel Brand(double size){
   var st=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
   st.Children.Add(Image("mark",size));var txt=Text("莉莉娅丝",size*.54,"#513235",true);txt.FontFamily=new FontFamily("Microsoft YaHei UI");txt.FontWeight=FontWeights.SemiBold;txt.Margin=new Thickness(10,-1,0,0);st.Children.Add(txt);return st;
 }
 static readonly Dictionary<string,string> paths=new Dictionary<string,string>{
  {"music","M8,17.7 V5.3 L20,3 V15.5 M8,9 L20,6.7 M8,17.7 A3,2.5 0 1 1 2,17.7 A3,2.5 0 1 1 8,17.7 M20,15.5 A3,2.5 0 1 1 14,15.5 A3,2.5 0 1 1 20,15.5"},
  {"question","M8,8 C8,2 17,2 17,8 C17,12 12,11 12,15 M12,19 V20"},
  {"list","M3,5 L4,5 M8,5 H21 M3,12 H4 M8,12 H21 M3,19 H4 M8,19 H21"},
{"wheel","M3,10 Q3,8 5,8 H19 Q21,8 21,10 V14 Q21,16 19,16 H5 Q3,16 3,14 Z M7,4 H17 M7,20 H17"},
{"bones","M6,6 L17,10 L9,19 M8,6 A2.6,2.6 0 1 1 2.8,6 A2.6,2.6 0 1 1 8,6 M20,10 A2.6,2.6 0 1 1 14.8,10 A2.6,2.6 0 1 1 20,10 M11,19 A2.6,2.6 0 1 1 5.8,19 A2.6,2.6 0 1 1 11,19"},
{"mesh","M4,4 H20 V20 H4 Z M12,4 V20 M4,12 H20 M4,4 L12,12 L20,4 M4,20 L12,12 L20,20"},
{"audio","M3,9 H7 L12,5 V19 L7,15 H3 Z M15,8 Q19,12 15,16 M18,5 Q24,12 18,19"},
{"off","M3,9 H7 L12,5 V19 L7,15 H3 Z M16,9 L22,15 M16,15 L22,9"},
{"pause","M8,5 V19 M16,5 V19"},
  {"star","M12,2 L15,8.5 22,9.3 16.8,14 18.1,21 12,17.5 5.9,21 7.2,14 2,9.3 9,8.5 Z"},
  {"recent","M4,10 A8.5,8.5 0 1 1 5,17 M1.5,7 L4,11 8,8 M12,7 V12 L15,14"},
  {"prev","M15.5,5 L8,12 15.5,19"},
  {"next","M8.5,5 L16,12 8.5,19"},
  {"play","M7,4 L20,12 L7,20 Z"},
{"pop","M5,19 L19,5 M7,5 H19 V17"},
  {"chat","M4,4 H20 V17 H11 L6,21 V17 H4 Z M8,9 H16 M8,12 H13"},
  {"plus","M4,12 H20 M12,4 V20"},
  {"check","M4,12 L10,18 20,6"},
  {"arrow","M3,12 H21 M14,5 L21,12 14,19"},
  {"close","M5,5 L19,19 M19,5 L5,19"},
  {"restore","M4,8 H16 V20 H4 Z M8,6 V4 H20 V16 H18"},
  {"max","M4,4 H20 V20 H4 Z"},
  {"min","M4,12 H20"},
  {"pin","M6,3 H18 M8,3 V9 L4,14 V15 H20 V14 L16,9 V3 M12,15 V22"},
  {"folder","M2,18 V6 Q2,4 4,4 H9 L12,7 H20 Q22,7 22,9 V18 Q22,20 20,20 H4 Q2,20 2,18 Z M2,10 H22"},
  {"settings","M3,6 H14 M18,6 H21 M3,17 H6 M10,17 H21 M19,6 A3,3 0 1 1 13,6 A3,3 0 1 1 19,6 M11,17 A3,3 0 1 1 5,17 A3,3 0 1 1 11,17"},
  {"all","M3,4 Q3,3 4,3 H9 Q10,3 10,4 V9 Q10,10 9,10 H4 Q3,10 3,9 Z M14,4 Q14,3 15,3 H20 Q21,3 21,4 V9 Q21,10 20,10 H15 Q14,10 14,9 Z M3,15 Q3,14 4,14 H9 Q10,14 10,15 V20 Q10,21 9,21 H4 Q3,21 3,20 Z M14,15 Q14,14 15,14 H20 Q21,14 21,15 V20 Q21,21 20,21 H15 Q14,21 14,20 Z"},
  {"assets","M3,6 Q3,3 6,3 H18 Q21,3 21,6 V18 Q21,21 18,21 H6 Q3,21 3,18 Z M3,17 L8,12 13,17 16,14 21,19 M17,8 A1.6,1.6 0 1 1 13.8,8 A1.6,1.6 0 1 1 17,8"},
  {"media","M2,7 Q2,4 5,4 H19 Q22,4 22,7 V17 Q22,20 19,20 H5 Q2,20 2,17 Z M10,9 L15,12 10,15 Z"},
  {"motion","M4,17 C4,5 20,19 20,7 M6,19 A2,2 0 1 1 2,19 A2,2 0 1 1 6,19 M22,5 A2,2 0 1 1 18,5 A2,2 0 1 1 22,5 M3,5 H11 M13,19 H21"},
  {"web","M2,7 Q2,4 5,4 H19 Q22,4 22,7 V17 Q22,20 19,20 H5 Q2,20 2,17 Z M2,9 H22 M6,6.5 H6.1 M9,6.5 H9.1 M10,13 L8,15 10,17 M14,13 L16,15 14,17"},
  {"backup","M4,10 V20 H20 V10 M2,4 H22 V9 H2 Z M9,13 H15"},
  {"project","M2,18 V6 Q2,4 4,4 H9 L12,7 H20 Q22,7 22,9 V18 Q22,20 20,20 H4 Q2,20 2,18 Z M9,14 H15 M12,11 V17"},
  {"quick","M14,2 L4,14 H11 L10,22 20,10 H13 Z"},
  {"ai","M10,3 Q11,11 19,12 Q11,13 10,21 Q9,13 1,12 Q9,11 10,3 Z M19,1 V7 M16,4 H22"},
  {"rescan","M20,10 A8,8 0 1 0 19,16 M20,4 V10 H14"},
  {"paint","M4,16 L16,4 Q18,2 20,4 Q22,6 20,8 L8,20 3,21 Z M13,7 L17,11 M4,16 L8,20"},
  {"games","M8,6 H16 Q20,6 21,11 L22,17 Q22,21 19,20 L15,16 H9 L5,20 Q2,21 2,17 L3,11 Q4,6 8,6 Z M6,11 H10 M8,9 V13 M15,12 H15.5 M18,10 H18.5"},
  {"pet","M4,13 C2,10 3,4 4,3 Q7,3 9,6 Q12,5 15,6 Q17,3 20,3 Q22,7 20,13 C22,23 2,23 4,13 Z M8,12 V13 M16,12 V13 M11,15 Q12,17 13,15"},
  {"studio","M2,8 L12,3 22,8 12,13 Z M2,12 L12,17 22,12 M2,16 L12,21 22,16"},
  {"search","M17,10 A7,7 0 1 1 3,10 A7,7 0 1 1 17,10 M15,15 L21,21"},
  {"health","M2,12 H6 L9,5 L14,19 L17,12 H22"},
  {"drop","M3,15 V18 Q3,21 6,21 H18 Q21,21 21,18 V15 M12,3 V16 M7,11 L12,16 17,11"},
  {"back","M21,12 H3 M10,5 L3,12 10,19"}
 };
 internal static Viewbox Icon(string name,double size,string color){
    var grid=new Grid{Width=24,Height=24};
    var p=new P{Data=Geometry.Parse(paths[name]),Stroke=Ink(color),StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeThickness=1.85};grid.Children.Add(p);
    return new Viewbox{Width=size,Height=size,Child=grid,VerticalAlignment=VerticalAlignment.Center};
 }
 // Keyboard navigation gets a quiet tint without a system outline.
 internal static readonly Style FocusTint=(Style)XamlReader.Parse(@"<Style TargetType='Control' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
   <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Control'>
     <Border Background='#28C99062' CornerRadius='6' Margin='1' IsHitTestVisible='False'/>
   </ControlTemplate></Setter.Value></Setter>
 </Style>");
 static ControlTemplate surface;
 internal static Button Button(UIElement content,string title,Brush bg,double radius,Action action){
   if(surface==null)surface=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate TargetType='Button' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
    <Border Name='Card' Background='{TemplateBinding Background}' BorderThickness='1' BorderBrush='{TemplateBinding BorderBrush}' CornerRadius='{Binding RelativeSource={RelativeSource TemplatedParent},Path=Tag}'>
    <Grid><Border Name='Hover' Background='#1EC58B65' CornerRadius='{Binding RelativeSource={RelativeSource TemplatedParent},Path=Tag}' Opacity='0' IsHitTestVisible='False'/>
    <ContentPresenter HorizontalAlignment='Stretch' VerticalAlignment='Stretch'/></Grid></Border>
    <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Hover' Property='Opacity' Value='1'/></Trigger>
    <Trigger Property='IsPressed' Value='True'><Setter TargetName='Card' Property='Opacity' Value='.75'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Card' Property='Opacity' Value='.45'/></Trigger>
    </ControlTemplate.Triggers></ControlTemplate>");
   var b=new Button{FocusVisualStyle=FocusTint,FontFamily=new FontFamily("Microsoft YaHei UI"),Background=bg,BorderBrush=Brushes.Transparent,Content=content,Tag=new CornerRadius(radius),Cursor=Cursors.Hand,Template=surface,ToolTip=title};
   System.Windows.Automation.AutomationProperties.SetName(b,title);
   b.Click+=(s,e)=>action();return b;
 }
 // A narrow rail leaves more space for the content, with the whole track draggable.
 internal static void StyleRail(ScrollViewer scroll){
   scroll.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=(Style)System.Windows.Markup.XamlReader.Parse(@"<Style TargetType='ScrollBar' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
    <Setter Property='Width' Value='10'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
      <Grid Background='Transparent' Margin='0,3,0,7'>
        <Border Background='#18A27975' CornerRadius='2' Width='3'/>
        <Track Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
          <Track.DecreaseRepeatButton><RepeatButton Focusable='False' Opacity='0' Command='ScrollBar.PageUpCommand'/></Track.DecreaseRepeatButton>
          <Track.Thumb><Thumb MinHeight='30'><Thumb.Template><ControlTemplate TargetType='Thumb'>
            <Grid Background='Transparent'><Border Name='Grip' Width='4' Background='#BA8585' CornerRadius='3'/></Grid>
            <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Grip' Property='Background' Value='#87475B'/><Setter TargetName='Grip' Property='Width' Value='6'/></Trigger></ControlTemplate.Triggers>
          </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
          <Track.IncreaseRepeatButton><RepeatButton Focusable='False' Opacity='0' Command='ScrollBar.PageDownCommand'/></Track.IncreaseRepeatButton>
        </Track>
      </Grid>
    </ControlTemplate></Setter.Value></Setter>
   </Style>");
 }
 internal static Button Small(string icon,string text,Action click,bool dark=false){
   var row=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(12,0,12,0)};
   string color=dark?"#FFFFFF":"#40415C";
   row.Children.Add(Icon(icon,17,color));
   if(text!=""){var t=Text(text,13,color,true);t.Margin=new Thickness(7,0,0,0);row.Children.Add(t);}
   var btn=Button(row,text,dark?Ink("#6753D9"):Brushes.White,10,click);
   btn.BorderBrush=dark?Ink("#6753D9"):Ink("#E0E0EC");btn.Height=36;return btn;
 }
}
