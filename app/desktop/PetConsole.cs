using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Path=System.Windows.Shapes.Path;

internal sealed partial class DesktopPet {
 TextBlock sizeReadout;
 Button smaller,larger;
 HomeArt petArt;
 static void Put(Canvas panel,FrameworkElement item,double x,double y){
   Canvas.SetLeft(item,x);Canvas.SetTop(item,y);panel.Children.Add(item);
 }
 void UpdateSizeLabel(){
   if(!MenuOpen||details||sizeReadout==null)return;
   SetDial();
 }
 Button Facet(string title,string icon,Action click,double w,double h,string geometry,bool dark=false,bool stacked=false,bool symbol=false){
   string ink=dark?"#FFF9EB":"#6E3E50";
   var face=new Grid{Width=w,Height=h};
   var cut=Geometry.Parse(geometry);cut.Freeze();
   var bg=new Path{Data=cut,Fill=dark?Theme.Fade("#65394E","#9F5360",24):Theme.Fade("#FFFDF8","#F9EFE8",74),
      Stroke=Theme.Ink(dark?"#834557":"#CC9E92"),StrokeThickness=1.1};
   face.Children.Add(bg);
   var glow=Theme.Ink(dark?"#55F6BE88":"#50F1B790").Clone();glow.Opacity=0;
   var veil=new Path{Data=cut,Fill=glow};
   face.Children.Add(veil);
   var line=new StackPanel{Orientation=stacked?Orientation.Vertical:Orientation.Horizontal,
     HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
   var mark=Theme.Icon(icon,stacked?19:16,dark?"#FFE0AD":"#8D4656");
   var lift=new TranslateTransform();mark.RenderTransform=lift;line.Children.Add(mark);
   if(!symbol){
     var text=Theme.Text(title,stacked?12.5:13,ink,true);
     text.Margin=stacked?new Thickness(0,4,0,0):new Thickness(6,0,0,0);
     line.Children.Add(text);
   }
   face.Children.Add(line);
   var b=Theme.Button(face,title,Brushes.Transparent,0,click);b.Width=w;b.Height=h;
   b.Template=flatFace;b.Clip=cut;
   Action<bool> hover=on=>{
     Atmosphere.Tween(glow,Brush.OpacityProperty,on?1:0,125);
     Atmosphere.Tween(lift,TranslateTransform.YProperty,on?-1.8:0,145);
   };
   b.MouseEnter+=(s,e)=>hover(true);b.MouseLeave+=(s,e)=>hover(false);
   return b;
 }
 static readonly ControlTemplate flatFace=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate TargetType='Button' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
  <ContentPresenter Name='Surface'/>
  <ControlTemplate.Triggers>
    <Trigger Property='IsPressed' Value='True'><Setter TargetName='Surface' Property='Opacity' Value='.7'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Surface' Property='Opacity' Value='.38'/></Trigger>
  </ControlTemplate.Triggers>
 </ControlTemplate>");
 Button Gem(string hint,string icon,Action click,bool dark=false){
   return Facet(hint,icon,click,32,32,"M16,0 L32,16 16,32 0,16 Z",dark,false,true);
 }
 const double SettingsWidth=320,SettingsHeight=412;
 Button OptionRow(string name,string icon,Action act,bool? enabled=null,string suffix=null){
   var row=new DockPanel{LastChildFill=true,Margin=new Thickness(7,0,8,0)};
   var symbol=Theme.Icon(icon,16,"#906671");symbol.Margin=new Thickness(0,0,12,0);
   row.Children.Add(symbol);
   if(enabled.HasValue){
     var dot=new Border{Width=10,Height=10,CornerRadius=new CornerRadius(6),Background=Brushes.White,
       HorizontalAlignment=enabled.Value?HorizontalAlignment.Right:HorizontalAlignment.Left};
     var track=new Border{Width=29,Height=16,Child=dot,Padding=new Thickness(3),
       CornerRadius=new CornerRadius(9),Background=Theme.Ink(enabled.Value?"#8D4D5C":"#CABDBA")};
     DockPanel.SetDock(track,Dock.Right);row.Children.Add(track);
   }else{
     var arrow=Theme.Icon("next",13,"#A5807B");DockPanel.SetDock(arrow,Dock.Right);row.Children.Add(arrow);
     if(suffix!=null){
       var text=Theme.Text(suffix,12,"#916F6D");text.Margin=new Thickness(0,0,5,0);
       DockPanel.SetDock(text,Dock.Right);row.Children.Add(text);
     }
   }
   row.Children.Add(Theme.Text(name,13,"#523941"));
   var b=Theme.Button(row,name+(enabled.HasValue?(enabled.Value?"，已开启":"，已关闭"):""),Brushes.Transparent,7,act);
   b.Height=39;return b;
 }
 FrameworkElement MenuCard(){
   var sheet=new StackPanel{Margin=new Thickness(18,10,18,12)};
   var card=new Border{Width=SettingsWidth,Height=SettingsHeight,Child=sheet,
     Background=Theme.Ink("#FFFFFCF9"),BorderBrush=Theme.Ink("#D9BFB6"),BorderThickness=new Thickness(.85),CornerRadius=new CornerRadius(5)};
   var header=new DockPanel{Height=35,Margin=new Thickness(1,0,0,4)};
   var back=Theme.Button(Theme.Icon("back",17,"#824454"),"返回悬浮菜单",Brushes.Transparent,8,ToggleDetails);
   back.Height=back.Width=28;header.Children.Add(back);
   var title=Theme.Text("桌宠设定",15,"#5D3646",true);title.Margin=new Thickness(5,0,0,0);
   header.Children.Add(title);
   var close=Theme.Button(Theme.Icon("close",15,"#785C64"),"收起设定",Brushes.Transparent,7,Dismiss);
   close.Width=close.Height=28;close.HorizontalAlignment=HorizontalAlignment.Right;header.Children.Add(close);sheet.Children.Add(header);
   Action line=()=>sheet.Children.Add(new Border{Height=1,Margin=new Thickness(9,4,9,4),Background=Theme.Ink("#EDE0D9")});
   line();
   sheet.Children.Add(OptionRow("全屏时自动隐藏","max",()=>{
     prefs.HideInFullScreen=!prefs.HideInFullScreen;prefs.Save();MonitorScreen();if(!concealed)Menu();
   },prefs.HideInFullScreen));
   sheet.Children.Add(OptionRow("窗口置顶","pin",()=>{Topmost=!Topmost;pane.Topmost=Topmost;SavePosition();Menu();},Topmost));
   sheet.Children.Add(OptionRow("角色动作","motion",()=>{paused=!paused;Menu();},!paused));
   sheet.Children.Add(OptionRow("声音","audio",()=>{Atmosphere.Toggle(true);Menu();},!Atmosphere.Quiet));
   var pass=OptionRow("鼠标穿透","drop",()=>PassThrough(true),passing);pass.IsEnabled=tray!=null;
   pass.ToolTip="开启后点系统托盘图标恢复交互";sheet.Children.Add(pass);
   line();
   var framing=OptionRow("显示范围","pet",()=>{ChangeBody();pane.Content=MenuCard();},null,prefs.Full?"全身":"半身");
   framing.IsEnabled=prefs.Full||allowFull;
   if(!framing.IsEnabled)framing.ToolTip="当前显示区域放不下 85% 的全身。";
   sheet.Children.Add(framing);
   sheet.Children.Add(OptionRow("重置大小和位置","restore",()=>{ResetLocation();Menu();}));
   var bottom=new DockPanel{Margin=new Thickness(0,4,0,0),Height=34};
   var tools=OptionRow("全部工具","all",()=>shell.ActivateRoute("--all",null,true));tools.Width=127;
   bottom.Children.Add(tools);
   var exit=Theme.Button(Theme.Text("退出客户端",12.5,"#8B495A"),"退出客户端",Brushes.Transparent,7,()=>{shell.LeavePet();shell.Close();});
   exit.HorizontalAlignment=HorizontalAlignment.Right;exit.Margin=new Thickness(0,0,8,0);
   bottom.Children.Add(exit);line();sheet.Children.Add(bottom);
   return new Viewbox{Child=card,Stretch=Stretch.Uniform};
 }
}
