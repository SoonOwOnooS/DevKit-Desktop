using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Effects;
using System.Collections.Generic;
using System.Windows.Media.Imaging;
internal sealed partial class Pad {
 readonly bool quick,studio;
 internal readonly HomeArt scenery=new HomeArt(false),bandArt=new HomeArt(true);
 internal readonly Wheel wheel;
 readonly TextBlock hint;
 readonly Button style;
 internal readonly HomeArt record=HomeArt.Vinyl();
 readonly Grid content=new Grid(),homeView=new Grid();
 readonly Border shell;
 internal void ShowConfirmation(bool show){
   // The portrait owns the right-hand portion of the window. Keep it
   // enabled and attached, and replace just the shortcuts on the left.
   shell.IsHitTestVisible=!show;
   main.AllowDrop=!show;
   rows.Visibility=show?Visibility.Hidden:Visibility.Visible;
   if(show)customize.Visibility=Visibility.Collapsed;
   else SyncHome();
 }
 readonly StackPanel nav=Across(false);
#if TEST
 internal void ClickNav(string title){
   var button=nav.Children.OfType<Button>().Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)==title);
   if(!button.IsVisible||!button.IsEnabled)throw new Exception("Header unavailable");
   button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));
 }
#endif
 internal void SwitchPage(FrameworkElement page,string name,Action back){
   EndSky();
   bool leavingPage=content.Visibility==Visibility.Visible;
   bool changed=page==null?leavingPage:!content.Children.Contains(page)||page.Visibility!=Visibility.Visible;
   if(page!=null&&!content.Children.Contains(page))content.Children.Add(page);
   foreach(UIElement el in content.Children)el.Visibility=el==page?Visibility.Visible:Visibility.Collapsed;
   bool sheet=name=="all";
   if((Talking||ChoosingGame)&&page!=null)CloseChat();
   homeView.IsEnabled=page==null;
   homeView.IsHitTestVisible=page==null;
   homeView.Opacity=sheet?.78:1;
   foreach(UIElement item in homeView.Children){
     int z=Panel.GetZIndex(item);
     if(z==20||z==30||z==38||z==50)item.Visibility=sheet?Visibility.Hidden:Visibility.Visible;
   }
   homeView.Visibility=page==null||sheet?Visibility.Visible:Visibility.Collapsed;
   if(quick&&page==null)SyncHome();
   content.Visibility=page!=null?Visibility.Visible:Visibility.Collapsed;
   ExpandMusic(false);nav.Children.Clear();
   if(page==null){
     FitPlayer();
     if(changed&&main.IsVisible){
       RevealHome();
       Atmosphere.Shift(homeActions,0,7,180);
       Atmosphere.Shift(footRight,0,7,180);
     }
     return;
   }
   var previous=Foot("back","返回",back);previous.Uid="silent";nav.Children.Add(previous);
   if(name!="all")nav.Children.Add(Foot("all","全部工具",()=>route("all",null)));
   else if(((Quick)popup).NeedsHome)nav.Children.Add(Foot("quick","快捷面板",()=>route("home",null)));
   FitPlayer();
   if(main.IsVisible&&changed){
     if(sheet)((Catalog)page).Arrive(leavingPage);
     else if(name!="paint"&&name!="studio")Atmosphere.Reveal(page);
   }
 }
 readonly Action<string,string> route;
 readonly Window popup;
 readonly Grid main=new Grid(), rows=new Grid();
 readonly SolidColorBrush blank=Brushes.Transparent;
 readonly Dictionary<string,string> titles=new Dictionary<string,string>{{"paint","绘画"},{"games","游戏库"},{"assets","图片与图层"},{"media","视频抽帧"},{"motion","动效曲线"},{"web","网页检查"},{"project","新建项目"},{"backup","项目备份"},{"ai","本地 AI"},{"studio","角色工作室"}};
 readonly Dictionary<string,string> descriptions=new Dictionary<string,string>{{"paint","补图、选区与调色"},{"games","浏览和启动已安装的游戏"},{"assets","查看图片和 PSD 图层"},{"media","从视频中提取画面"},{"motion","调整动画的速度与节奏"},{"web","预览桌面和手机画面"},{"project","选择起始模板"},{"backup","创建可恢复的副本"},{"ai","回消息、润色与翻译"},{"studio","网格、骨骼与动画预览"}};
 readonly TextBlock caption,english;
 readonly StackPanel footRight;
 internal LivePortrait portrait;
 internal Grid Root{get{return main;}}
 static TextBlock Text(string t,double s,string c,bool b=false){return Theme.Text(t,s,c,b);}
 static Brush Ink(string c){return Theme.Ink(c);}
 static void Tip(Button b,string text){b.ToolTip=text;System.Windows.Automation.AutomationProperties.SetName(b,text);}

 static StackPanel Across(bool right){return new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=right?HorizontalAlignment.Right:HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};}
 static void Add(Grid g,FrameworkElement e,int r){Grid.SetRow(e,r);g.Children.Add(e);}
 static void Row(Grid g,double h=0){g.RowDefinitions.Add(new RowDefinition{Height=h==0?new GridLength(1,GridUnitType.Star):new GridLength(h)});}
 static Grid Left(double ratio,FrameworkElement item){
  var g=new Grid();
  g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(ratio,GridUnitType.Star)});
  g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1-ratio,GridUnitType.Star)});
  g.Children.Add(item);return g;
 }
 static System.Windows.Shapes.Path Shape(string data,Brush fill,string stroke=null){
  var p=new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Fill=fill,Stretch=Stretch.Fill,IsHitTestVisible=false};
  if(stroke!=null){p.Stroke=Ink(stroke);p.StrokeThickness=1;}
  return p;
 }
 Button ActionButton(string key,string label,Action action){
  Button b=Theme.Button(Theme.Icon(key,16,"#463850"),label,blank,7,action);
  b.Width=b.Height=32;b.Margin=new Thickness(4,0,0,0);return b;
 }
 Button Foot(string k,string name,Action action,bool accent=false){
  var g=new Grid{Height=39};
  if(accent)g.Children.Add(Shape("M12,0 H138 L150,20 138,40 H12 L0,20 Z",Theme.Fade("#77383D","#964F47",18)));
  var s=Across(false);s.HorizontalAlignment=HorizontalAlignment.Center;s.Margin=new Thickness(accent?23:10,0,accent?23:10,0);
  var c=accent?"#FFFFFF":"#5D3A32";s.Children.Add(Theme.Icon(k,17,c));
  var t=Text(name,14,c,true);t.Margin=new Thickness(8,0,0,0);s.Children.Add(t);g.Children.Add(s);
  var button=Theme.Button(g,name,blank,7,action);button.Resources["NavText"]=t;
  if(accent){
    var outline=Shape("M10,0 H126 L136,16 126,32 H10 L0,16 Z",blank,"#89FFD89F");
    outline.Margin=new Thickness(5,3,5,3);outline.IsHitTestVisible=false;g.Children.Insert(1,outline);
    button.Template=MenuTemplate();
    var offset=new TranslateTransform();s.RenderTransform=offset;
    button.MouseEnter+=(o,e)=>Atmosphere.Tween(offset,TranslateTransform.XProperty,3,135);
    button.MouseLeave+=(o,e)=>Atmosphere.Tween(offset,TranslateTransform.XProperty,0,160);
  }
  return button;
 }
 internal Pad(bool compact,Action<string,string> open,Window window=null,bool workspace=false){
  quick=compact;route=open;popup=window;studio=workspace;
  wheel=new Wheel(main,rows,studio);rows.Focusable=true;
  titles["mesh"]="网格编辑";descriptions["mesh"]="编辑控制点和双面布料";
  titles["bones"]="骨骼绑定";descriptions["bones"]="调整关节与图层绑定";
  titles["load"]="打开工程";descriptions["load"]="继续编辑已有的角色工程";
  titles["import"]="导入素材";descriptions["import"]="从分层 PSD 或图片开始";
  titles["animate"]="动作预览";descriptions["animate"]="预览关键帧和待机动作";

  TextElementHook();
  var frame=new Grid{Background=Ink("#FFFCFC"),ClipToBounds=true};Row(frame,58);Row(frame);Add(frame,homeView,1);Add(frame,content,1);content.Visibility=Visibility.Collapsed;Panel.SetZIndex(content,90);
  var body=homeView;body.Background=Ink("#FFF9F6");body.ClipToBounds=true;
  Grid.SetRowSpan(scenery,4);body.Children.Add(scenery);
  body.RowDefinitions.Add(new RowDefinition{Height=new GridLength(0)});Row(body,97);Row(body);Row(body,61);
  shell=new Border{Background=Brushes.White,BorderBrush=Ink("#DAC9CF"),BorderThickness=new Thickness(quick?1:0),Child=frame};
  main.Children.Add(shell);
  if(quick)popup.StateChanged+=(s,e)=>shell.BorderThickness=new Thickness(popup.WindowState==WindowState.Maximized?0:1);
  var header=new Grid{Background=Ink("#FFFEFA")};Add(frame,header,0);nav.Margin=new Thickness(183,0,0,0);header.Children.Add(nav);
  var logo=Theme.Brand(40);logo.HorizontalAlignment=HorizontalAlignment.Left;logo.Margin=new Thickness(26,0,0,0);header.Children.Add(logo);
  var actions=Across(true);actions.Margin=new Thickness(0,0,20,0);header.Children.Add(actions);
  var volume=ActionButton("audio","静音",()=>Atmosphere.Toggle(true));var motion=ActionButton("pause","暂停动效",()=>Atmosphere.Toggle(false));
  if(quick)InstallMusic(actions,logo);

  volumeButton=volume;volume.MouseRightButtonUp+=(s,e)=>{e.Handled=true;Menu(volumeButton,true);};
  volume.Uid=motion.Uid="silent";Action sync=()=>{if(Atmosphere.Still){EndSky();skyMark.Change();}SyncMusic();volume.Content=Theme.Icon(Atmosphere.Quiet?"off":"audio",18,"#6C4542");Tip(volume,(Atmosphere.Quiet?"开启音效":"静音")+"  ·  右键调节音量");motion.Content=Theme.Icon(Atmosphere.Still?"play":"pause",17,"#6C4542");Tip(motion,Atmosphere.Still?"恢复动效":"暂停动效");};sync();actions.Children.Add(volume);actions.Children.Add(motion);actions.Children.Add(new Border{Width=1,Height=16,Background=Ink("#DECBBD"),Margin=new Thickness(10,0,10,0)});
  main.Loaded+=(s,e)=>{Atmosphere.Changed-=sync;Atmosphere.Changed+=sync;sync();Atmosphere.Reveal(main);};main.Unloaded+=(s,e)=>Atmosphere.Changed-=sync;
  if(quick){
    homeView.PreviewMouseRightButtonDown+=(s,e)=>{if(DismissChat(e.OriginalSource as DependencyObject))e.Handled=true;};
    skyButton=Theme.Button(skyMark,"切换到深色模式",blank,7,()=>Night.Toggle((Quick)popup));
    popup.Closed+=(s,e)=>{if(SkyMoving)Night.Settle((Quick)popup);};
    skyButton.Width=skyButton.Height=32;skyButton.Margin=new Thickness(4,0,0,0);
    actions.Children.Add(skyButton);SyncSky();
    var guide=ActionButton("settings","帮助模式  ·  F1",()=>((Quick)popup).ToggleHelp());
    ((Quick)popup).AttachHelp(guide);actions.Children.Add(guide);
    Button pin=null;
    pin=ActionButton("pin","置顶",()=>{popup.Topmost=!popup.Topmost;pin.Background=popup.Topmost?Ink("#F6DAB9"):blank;Tip(pin,popup.Topmost?"取消置顶":"置顶");});
    Button opts=null;opts=ActionButton("settings","更多选项",()=>Menu(opts));actions.Children.Add(opts);actions.Children.Add(pin);
    actions.Children.Add(new Border{Width=1,Height=16,Margin=new Thickness(10,0,10,0),Background=Ink("#DECBBD")});
    actions.Children.Add(ActionButton("min","最小化",()=>popup.WindowState=WindowState.Minimized));
    var maximize=ActionButton("max","最大化  ·  F11 全屏",()=>((Quick)popup).Expand());actions.Children.Add(maximize);
    popup.StateChanged+=(s,e)=>{bool wide=popup.WindowState==WindowState.Maximized;maximize.Content=Theme.Icon(wide?"restore":"max",16,"#463850");Tip(maximize,wide?"还原  ·  F11 全屏":"最大化  ·  F11 全屏");};
    actions.Children.Add(ActionButton("close","关闭",()=>popup.Close()));
    ((Quick)popup).TitleGrip(header);
  }else if(studio){
    actions.Children.Add(Foot("studio","内置角色",()=>route("demo",null)));
  }else{
    Button settings=null;settings=ActionButton("settings","更多选项",()=>Menu(settings));actions.Children.Add(settings);
  }
  var band=new Grid();Add(body,band,1);band.Children.Add(bandArt);
  var head=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
  caption=Text("",31,"#FFFFFF");caption.FontWeight=FontWeights.SemiBold;caption.HorizontalAlignment=HorizontalAlignment.Center;
  english=Text("",11,"#FFDFB1",true);english.FontFamily=new FontFamily("Segoe UI");english.HorizontalAlignment=HorizontalAlignment.Center;
  english.Margin=new Thickness(0,4,0,0);caption.FontFamily=new FontFamily("Microsoft YaHei UI");head.Children.Add(caption);head.Children.Add(english);
  var group=Across(false);group.HorizontalAlignment=HorizontalAlignment.Center;
  for(int i=0;i<2;i++){
    var motif=new Grid{Width=65,Height=9,Margin=new Thickness(16,0,16,0)};
    motif.Children.Add(new Border{Height=1,Background=Theme.Fade("#00FFFFFF","#FFDD9E",i==0?0:180)});
    var gem=Shape("M0,4 L4,0 8,4 4,8 Z",Ink("#FFD998"));gem.Width=gem.Height=7;gem.HorizontalAlignment=i==0?HorizontalAlignment.Right:HorizontalAlignment.Left;motif.Children.Add(gem);
    if(i==1)group.Children.Add(head);group.Children.Add(motif);
  }
  double split=.43;
  var heading=Left(split,group);Panel.SetZIndex(heading,20);heading.IsHitTestVisible=false;Add(body,heading,1);
  if(quick){
    InstallProfile();
    var meter=new MusicMeter();
    band.Children.Add(meter);
    band.SizeChanged+=(o,e)=>meter.Margin=new Thickness(e.NewSize.Width*.5-34,0,0,0);
  }
  var canvas=new Grid{ClipToBounds=true,Background=Brushes.Transparent};Panel.SetZIndex(canvas,5);Panel.SetZIndex(header,50);Grid.SetRowSpan(canvas,2);Add(body,canvas,1);
  var art=new Image{Source=Theme.Art("portrait"),Stretch=Stretch.Fill,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
  RenderOptions.SetBitmapScalingMode(art,BitmapScalingMode.HighQuality);canvas.Children.Add(art);portrait=new LivePortrait(canvas,art,quick);
  if(quick)portrait.FrameArt=scenery;
  rows.Margin=new Thickness(20,2,20,2);
  var foreground=Left(split,rows);Panel.SetZIndex(foreground,30);Add(body,foreground,2);
  if(quick){
    var facets=new HomeArt.Facets();
    facets.SetBinding(UIElement.VisibilityProperty,new System.Windows.Data.Binding("Visibility"){Source=rows});
    foreground.Children.Insert(0,facets);
  }
  var footer=new Grid{Background=Ink("#F4FFFAF1")};Panel.SetZIndex(footer,50);Add(body,footer,3);
  footer.Children.Add(new Border{BorderBrush=Ink("#DAC1AC"),BorderThickness=new Thickness(0,1,0,0)});
  var footLeft=Across(false);footLeft.Margin=new Thickness(17,0,0,0);footer.Children.Add(footLeft);if(quick)InstallHome(body,footLeft);else footLeft.Children.Add(Foot("folder","打开文件",()=>{if(studio)route("open",null);else Browse();}));
  {
    hint=Text("",12,"#795C52");hint.Margin=new Thickness(18,0,0,0);footLeft.Children.Add(hint);
  }
  footRight=Across(true);footRight.Margin=new Thickness(0,0,25,0);footer.Children.Add(footRight);
  style=Foot("list","列表模式",SwitchStyle);
  Category();
  SwitchLabel();SyncHome();
  if(studio)return;

  main.AllowDrop=true;
  main.DragOver+=(s,e)=>{e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
  main.Drop+=(s,e)=>{if(e.Handled)return;var files=e.Data.GetData(DataFormats.FileDrop) as string[];if(files!=null&&files.Length>0)FileRoute(files[0]);e.Handled=true;};
 }
 void TextElementHook(){main.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,new FontFamily("Microsoft YaHei UI"));main.UseLayoutRounding=true;}
 Popup options;
 Button Option(string title,string hint,Action click){
   var line=new Grid{Margin=new Thickness(5,0,5,0)};
   line.Children.Add(Text(title,14,"#573841",true));
   var tag=Text(hint,12,"#936E6B");tag.HorizontalAlignment=HorizontalAlignment.Right;line.Children.Add(tag);
   var item=Theme.Button(line,title,blank,6,()=>{options.IsOpen=false;click();});
   item.Height=36;item.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   item.MouseEnter+=(s,e)=>item.Background=Ink("#F8EBE5");item.MouseLeave+=(s,e)=>item.Background=blank;
   return item;
 }
 void Menu(Button source,bool audioOnly=false){
  if(options!=null)options.IsOpen=false;
  var panel=new StackPanel{Width=216};
  var card=new Border{Background=Ink("#FFFDF9"),CornerRadius=new CornerRadius(12),Padding=new Thickness(18,15,18,14),BorderThickness=new Thickness(1),BorderBrush=Ink("#DDC3BA"),Child=panel,UseLayoutRounding=true};
  card.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,new FontFamily("Microsoft YaHei UI"));
  var panelPopup=new Popup{PlacementTarget=source,Placement=PlacementMode.Bottom,HorizontalOffset=source.ActualWidth-254,VerticalOffset=8,StaysOpen=false,AllowsTransparency=true,Child=card};
  Night.Initialize(card);
  options=panelPopup;
  var label=new Grid{Margin=new Thickness(3,0,4,0)};
  label.Children.Add(Text("音效音量",14,"#553840",true));
  int current=Atmosphere.Quiet?0:Atmosphere.Level;
  var value=Text(current==0?"静音":current+"%",13,"#98545D",true);value.HorizontalAlignment=HorizontalAlignment.Right;
  label.Children.Add(value);panel.Children.Add(label);
  var slider=new Slider{Minimum=0,Maximum=100,Value=current,SmallChange=2,LargeChange=10,IsMoveToPointEnabled=true,Height=30,Margin=new Thickness(1,5,1,5),Focusable=true};
  System.Windows.Automation.AutomationProperties.SetName(slider,"音效音量");
  slider.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate TargetType='Slider' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
   <Grid Background='Transparent'>
    <Border Height='4' Background='#EEDFD9' CornerRadius='2' Margin='6,0'/>
    <Track Name='PART_Track'>
     <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Grid Background='Transparent'><Border Height='4' Background='#975563' CornerRadius='2' Margin='5,0,-6,0'/></Grid></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
     <Track.Thumb><Thumb Width='18' Height='24' Cursor='Hand'><Thumb.Template><ControlTemplate TargetType='Thumb'><Grid Background='Transparent'><Ellipse Width='16' Height='16' Stroke='#904859' StrokeThickness='2' Fill='#FFF8F0'/><Rectangle Width='6' Height='6' Fill='#A55C58' RenderTransformOrigin='.5,.5'><Rectangle.RenderTransform><RotateTransform Angle='45'/></Rectangle.RenderTransform></Rectangle></Grid></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
     <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
    </Track>
   </Grid></ControlTemplate>");
  panel.Children.Add(slider);
  Action apply=()=>{int next=(int)Math.Round(slider.Value);if(next!=current){current=next;Atmosphere.Volume(current);}};
  slider.ValueChanged+=(s,e)=>{int next=(int)Math.Round(slider.Value);value.Text=next==0?"静音":next+"%";};
  slider.AddHandler(UIElement.PreviewMouseLeftButtonUpEvent,new MouseButtonEventHandler((s,e)=>apply()),true);
  slider.KeyUp+=(s,e)=>apply();panelPopup.Closed+=(s,e)=>{apply();if(options==panelPopup)options=null;};
  card.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;panelPopup.IsOpen=false;source.Focus();}};
  var minimal=new CheckBox{Content="只听长按和角色",IsChecked=Atmosphere.Subtle,FontSize=13,Foreground=Ink("#634349"),VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(4,1,0,5),Padding=new Thickness(6,0,0,0)};
  minimal.Click+=(s,e)=>Atmosphere.Minimal(minimal.IsChecked==true);panel.Children.Add(minimal);
  var musicLabel=new Grid{Margin=new Thickness(3,10,4,0)};
  musicLabel.Children.Add(Text("背景音乐",14,"#553840",true));
  int startMusic=Atmosphere.MusicOn?Atmosphere.MusicLevel:0;
  var percent=Text(startMusic==0?"关闭":startMusic+"%",13,"#98545D",true);percent.HorizontalAlignment=HorizontalAlignment.Right;
  musicLabel.Children.Add(percent);panel.Children.Add(musicLabel);
  var bgm=new Slider{Template=slider.Template,Minimum=0,Maximum=100,Value=startMusic,SmallChange=2,LargeChange=10,IsMoveToPointEnabled=true,Height=30,Margin=new Thickness(1,4,1,4)};
  System.Windows.Automation.AutomationProperties.SetName(bgm,"背景音乐音量");
  bgm.ValueChanged+=(s,e)=>{int n=(int)Math.Round(bgm.Value);percent.Text=n==0?"关闭":n+"%";};
  Action setMusic=()=>{int n=(int)Math.Round(bgm.Value);if(n!=startMusic){startMusic=n;Atmosphere.SetMusic(n);}};
  bgm.AddHandler(UIElement.PreviewMouseLeftButtonUpEvent,new MouseButtonEventHandler((s,e)=>setMusic()),true);
  bgm.KeyUp+=(s,e)=>setMusic();panelPopup.Closed+=(s,e)=>setMusic();panel.Children.Add(bgm);
  var sets=new UniformGrid{Columns=2,Margin=new Thickness(0,1,0,4)};
  Func<string,bool,Button> playlist=(labelText,rain)=>{
    var t=Text(labelText,12,"#744454",true);t.HorizontalAlignment=HorizontalAlignment.Center;
    var pick=Theme.Button(t,labelText,rain?blank:Ink("#F6E5DF"),6,()=>{setMusic();Atmosphere.ChooseSet(rain);});
    pick.Height=28;pick.Uid="silent";sets.Children.Add(pick);return pick;
  };
  var clearSet=playlist("晴日",false);var rainSet=playlist("雨夜",true);
  clearSet.ToolTip=rainSet.ToolTip="Kevin MacLeod   ·   CC BY 4.0";
  panel.Children.Add(sets);
  var names=new List<TextBlock>();var lengths=new List<TextBlock>();
  var songs=new List<Button>();
  var indicators=new List<FrameworkElement>();
  for(int i=0;i<Atmosphere.Songs.Length;i++){
     int id=i;
     var line=new Grid{Margin=new Thickness(7,0,7,0)};
     var mark=Shape("M0,5 L5,0 10,5 5,10 Z",Ink("#985263"));
     mark.Width=mark.Height=8;mark.HorizontalAlignment=HorizontalAlignment.Left;
     line.Children.Add(mark);indicators.Add(mark);
     var title=Text(Atmosphere.Songs[i],12.5,"#573744");
     title.VerticalAlignment=VerticalAlignment.Center;title.Margin=new Thickness(17,0,0,0);line.Children.Add(title);
     var duration=Text("",11,"#835960");names.Add(title);lengths.Add(duration);
     duration.VerticalAlignment=VerticalAlignment.Center;duration.HorizontalAlignment=HorizontalAlignment.Right;line.Children.Add(duration);
     var row=Theme.Button(line,Atmosphere.Songs[i]+"  ·  "+Atmosphere.Artist,blank,4,()=>{
       setMusic();Atmosphere.ChooseSong(id);
       startMusic=Atmosphere.MusicLevel;bgm.Value=startMusic;
     });
     row.Height=30;row.Uid="silent";songs.Add(row);panel.Children.Add(row);
  }
  Action follow=()=>{
    clearSet.Background=Atmosphere.Rain?blank:Ink("#F5E1DA");
    rainSet.Background=Atmosphere.Rain?Ink("#F5E1DA"):blank;
    for(int i=0;i<songs.Count;i++){
       names[i].Text=Atmosphere.Songs[i];lengths[i].Text=Atmosphere.TimeLabel(i);
       Tip(songs[i],names[i].Text+"  ·  "+Atmosphere.Artist);
       bool currentSong=i==Atmosphere.Song;
       songs[i].Background=currentSong?Ink("#F6E5DF"):blank;
       indicators[i].Opacity=currentSong?1:.24;
    }
  };
  follow();Atmosphere.Changed+=follow;panelPopup.Closed+=(s,e)=>Atmosphere.Changed-=follow;

  if(!audioOnly){
   if(quick){
     var cursor=new CheckBox{Content="鼠标星光动效",IsChecked=PointerFx.Enabled,FontSize=13,Foreground=Ink("#634349"),VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(4,6,0,4),Padding=new Thickness(6,0,0,0)};
     cursor.Click+=(s,e)=>Pins.Effects(cursor.IsChecked==true);panel.Children.Add(cursor);
   }
   panel.Children.Add(new Border{Background=Ink("#EBDACF"),Height=1,Margin=new Thickness(3,9,3,6)});
   if(quick)panel.Children.Add(Option(Night.On?"切换到浅色模式":"切换到深色模式","",()=>Night.Toggle((Quick)popup)));
   if(quick)panel.Children.Add(Option(((Quick)popup).FullScreen?"退出全屏":"全屏","F11",()=>((Quick)popup).ToggleFull()));
   panel.Children.Add(Option("使用说明","›",()=>route("guide",null)));
   var tools=new StackPanel();
   tools.Children.Add(Option("工具箱目录","›",()=>route("folder",null)));
   tools.Children.Add(Option("环境检查","›",()=>route("health",null)));
   var advanced=new Expander{Header="维护",Foreground=Ink("#86686B"),FontSize=13,Margin=new Thickness(2,5,0,1),Content=tools};
   panel.Children.Add(advanced);
  }
  panelPopup.Opened+=(s,e)=>{Atmosphere.Shift(panel,0,-6,160);slider.Focus();};
#if TEST
  var canvas=new Grid();panelPopup.Child=null;canvas.Children.Add(card);
  canvas.Measure(new Size(254,500));canvas.Arrange(new Rect(0,0,254,Math.Ceiling(canvas.DesiredSize.Height)));canvas.UpdateLayout();
  if(slider.ActualWidth<180||slider.Template.FindName("PART_Track",slider)==null)throw new Exception("Volume slider");
  settingsPreview=canvas;
#else
  panelPopup.IsOpen=true;
#endif
 }
#if TEST
 Grid settingsPreview;
 internal void CheckDial(){
   main.UpdateLayout();
   var hit=main.InputHitTest(CenterOf(skyButton)) as DependencyObject;
   if(!skyButton.IsVisible||hit==null||hit!=skyButton&&!skyButton.IsAncestorOf(hit))
     throw new Exception("Toolbar day/night button blocked");
   var p=SkyOrigin();
   if(p.X/main.ActualWidth<.465||p.X/main.ActualWidth>.51||Math.Abs(p.Y/main.ActualHeight-.5)>.045)
     throw new Exception("Misplaced day/night artwork "+p);
 }
 internal void CheckSky(){
   CheckDial();
   bool before=Night.On;
   skyButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   if(before==Night.On||((string)skyButton.ToolTip)!=(Night.On?"切换到浅色模式":"切换到深色模式"))
     throw new Exception("Day/night switch");
 }
 internal void CheckPopup(string dir){
   Menu(volumeButton);Desk.Snapshot(settingsPreview,dir,"settings");
   Menu(volumeButton,true);Desk.Snapshot(settingsPreview,dir,"sound");
 }
#endif
 Button volumeButton,skyButton;
 readonly HomeArt.SkyMark skyMark=new HomeArt.SkyMark();
 internal void SyncSky(){
   if(skyButton==null)return;
   Tip(skyButton,Night.On?"切换到浅色模式":"切换到深色模式");
   skyMark.Change();
 }

 internal void Browse(){
   var dialog=new Microsoft.Win32.OpenFileDialog{Title="打开文件",Filter="支持的文件|*.psd;*.png;*.webp;*.jpg;*.jpeg;*.json;*.mp4;*.mkv;*.mov;*.webm;*.m4v;*.htm;*.html;*.txt;*.md;*.log;*.py;*.js;*.ts;*.cjs;*.csv;*.xml;*.cs;*.css;*.yaml;*.cpp|全部文件|*.*"};
   if(dialog.ShowDialog(Window.GetWindow(main))==true)FileRoute(dialog.FileName);
 }
 internal static string Resolve(string f){
   string ext=Path.GetExtension(f).ToLowerInvariant();
   if(Directory.Exists(f))return "backup";
   if(new[]{".psd",".png",".webp",".jpg",".jpeg"}.Contains(ext))return "assets";
   if(new[]{".mp4",".mkv",".mov",".webm",".m4v"}.Contains(ext))return "media";
   if(ext==".htm"||ext==".html")return "web";
   if(ext==".json"){
    using(var stream=File.OpenRead(f)){
     var buf=new byte[4096];var prefix=System.Text.Encoding.UTF8.GetString(buf,0,stream.Read(buf,0,buf.Length));
     if(prefix.Contains("devkit-rig-1")||prefix.Contains("bloom-mesh-"))return "studio";
    }
   }
   return "ai";
 }
 void FileRoute(string f){try{route(Resolve(f),f);}catch(Exception ex){MessageBox.Show(ex.Message,"DevKit");}}
 void Category(){
   caption.Text=studio?"角色工作室":quick?"快捷面板":"常用工具";
   english.Text=studio?"R I G   S T U D I O":quick?"Q U I C K   L A U N C H":"W O R K S P A C E";
   wheel.Clear();footRight.Children.Clear();
   var keys=quick?Pins.Keys:studio?new[]{"import","mesh","load","bones","animate"}:new[]{"ai","studio","assets","media","motion"};
   shown=keys;wheel.Standard=keys.SequenceEqual(Pins.Defaults);
   var colors=new[]{"#834448","#49786B","#A66139","#9D4E5F","#636A77"};
   int index=0;
   foreach(var k in keys){
     int j=(index++)%colors.Length;
     string icon=k=="browse"||k=="load"?"folder":k=="import"?"assets":k=="animate"?"play":k;
     var grid=new Grid{Background=Brushes.Transparent};
     Grid selected=null;
     var glint=new TranslateTransform(-1,0);
     for(int state=0;state<2;state++){
       bool top=state==1;
       var art=new Grid{IsHitTestVisible=false};
#if !TEST
       art.CacheMode=new BitmapCache(1.6){SnapsToDevicePixels=true};
#else
       if(FrameReport.Active)art.CacheMode=new BitmapCache(1.6){SnapsToDevicePixels=true};
#endif
       grid.Children.Add(art);if(top)selected=art;
     string polygon="M34,0 H330 L358,32 330,64 H34 L0,32 Z";
     var shade=Shape(polygon,Ink("#27653627"));shade.Margin=new Thickness(0,2,0,-2);art.Children.Add(shade);
     var fill=Shape(polygon,top?Night.Selection():Theme.Fade("#FFFFFEFD","#FFFFF6F2",8),top?"#6A384C":"#CFA8A4");art.Children.Add(fill);
     var shine=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,.46),RelativeTransform=glint};
     shine.GradientStops.Add(new GradientStop(Colors.Transparent,.34));
     shine.GradientStops.Add(new GradientStop(Color.FromArgb(top?(byte)49:(byte)26,255,219,170),.50));
     shine.GradientStops.Add(new GradientStop(Colors.Transparent,.66));
     var light=Shape(polygon,shine);art.Children.Add(light);
     var rim=Shape(polygon,blank,top?"#94FFD8AB":"#70D6A9AC");rim.Margin=new Thickness(5,3,5,3);art.Children.Add(rim);
     var tag=Shape("M0,0 H33 L27,6 H-6 Z M36,0 H42 L36,6 H30 Z",Ink(top?"#F9B384":"#B1805464"));
     tag.Width=46;tag.Height=6;tag.Margin=new Thickness(0,0,7,0);
     tag.VerticalAlignment=VerticalAlignment.Top;tag.HorizontalAlignment=HorizontalAlignment.Right;art.Children.Add(tag);
     var badge=new Grid{Width=56,Height=56,Margin=new Thickness(12,0,0,0),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
     const string diamond="M32,0 L64,32 32,64 0,32 Z";
     badge.Children.Add(Shape(diamond,top?Theme.Fade("#FFF3D0","#EFA862",54):Theme.Fade(colors[j],"#5E3737",60)));
     var panel=Shape("M0,32 L32,0 64,32 32,22 Z",Ink(top?"#36FFFFFF":"#1BFFFFFF"));panel.VerticalAlignment=VerticalAlignment.Top;panel.Height=28;badge.Children.Add(panel);
     var cut=Shape(diamond,blank,top?"#B6936250":"#8DFFE7C2");cut.Margin=new Thickness(4);badge.Children.Add(cut);
     badge.Children.Add(Theme.Icon(icon,24,top?"#6C3428":"#FFFFFF"));art.Children.Add(badge);
     var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(82,0,0,0)};
     var label=Text(titles[k],18,top?"#FFFFFF":"#493031",true);words.Children.Add(label);
     {var d=Text(descriptions[k],12.5,top?"#FFE8C9":"#775C52");d.Margin=new Thickness(0,2,0,0);words.Children.Add(d);}
     art.Children.Add(words);
     // Keep the diamond centre and label on fixed guides. The bevel is
     // measured in DIPs instead of stretching with the width of the card.
     art.SizeChanged+=(s,e)=>{
       double w=e.NewSize.Width,h=e.NewSize.Height;
       if(w<120||h<10)return;
       double cap=Math.Min(38,h*.5);
       var geometry=new StreamGeometry();
       using(var c=geometry.Open()){
          c.BeginFigure(new Point(.75,h*.5),true,true);
          foreach(var v in new[]{new Point(cap,.75),new Point(w-.75,.75),new Point(w-.75,h-cap*.72),new Point(w-cap*.72,h-.75),new Point(cap,h-.75)})
             c.LineTo(v,true,false);
       }
       geometry.Freeze();
       shade.Stretch=fill.Stretch=light.Stretch=Stretch.None;shade.Data=fill.Data=light.Data=rim.Data=geometry;
       badge.Width=badge.Height=Math.Min(62,Math.Max(22,h-10));
       panel.Height=badge.Height*.5;badge.Margin=new Thickness(40-badge.Width*.5,0,0,0);
     };
     var slants=Text((index).ToString("00"),16,top?"#C9F8EA":"#AC7375",true);slants.FontFamily=new FontFamily("Consolas");
     art.SizeChanged+=(sender,args)=>slants.Visibility=args.NewSize.Width<319?Visibility.Hidden:Visibility.Visible;
     slants.Width=23;slants.Height=20;slants.Margin=new Thickness(0,0,61,0);slants.HorizontalAlignment=HorizontalAlignment.Right;slants.VerticalAlignment=VerticalAlignment.Center;art.Children.Add(slants);
     var rule=Shape("M0,0 L15,19 0,38 1.6,38 16.6,19 1.6,0 Z",Ink(top?"#54FFDAA1":"#61DFBD9D"));rule.Width=16;rule.Height=38;
     rule.HorizontalAlignment=HorizontalAlignment.Right;rule.VerticalAlignment=VerticalAlignment.Center;rule.Margin=new Thickness(0,0,39,0);art.Children.Add(rule);
     var next=Shape("M0,0 L6,6 L0,12 H3 L9,6 L3,0Z",Ink(top?"#FFEDCF":"#B98A6D"));next.Width=8;next.Height=12;
     next.HorizontalAlignment=HorizontalAlignment.Right;next.VerticalAlignment=VerticalAlignment.Center;next.Margin=new Thickness(0,0,23,0);art.Children.Add(next);
     }
     Action run=()=>route(k,null);
     var button=Theme.Button(grid,titles[k],blank,0,run);button.ToolTip=descriptions[k];
     button.Uid="entry";button.Template=MenuTemplate();
     // Accent the arrow without offsetting the card from its hit box.
     var hover=Shape("M0,0 L6,6 0,12 H3 L9,6 3,0Z",Ink("#D39B69"));
     hover.HorizontalAlignment=HorizontalAlignment.Right;hover.VerticalAlignment=VerticalAlignment.Center;
     hover.Width=8;hover.Height=12;hover.Margin=new Thickness(0,0,23,0);hover.Opacity=0;
     grid.Children.Add(hover);
     var drift=new TranslateTransform();hover.RenderTransform=drift;
     Action update=()=>{
       bool focused=button.IsMouseOver||button.IsKeyboardFocused;
       hover.Opacity=focused?1:0;
       Atmosphere.Tween(drift,TranslateTransform.XProperty,focused?6:0,165);
     };
     button.MouseEnter+=(o,e)=>{
       update();
       if(!Atmosphere.Still)Atmosphere.Tween(glint,TranslateTransform.XProperty,1,560,-1);
     };button.MouseLeave+=(o,e)=>update();button.GotKeyboardFocus+=(o,e)=>update();button.LostKeyboardFocus+=(o,e)=>update();
     wheel.Add(button,selected,run);
   }
   wheel.Start(studio?2:quick&&!wheel.Standard?0:1);
   footRight.Children.Add(style);
   if(studio)footRight.Children.Add(Foot("back","返回编辑",()=>route("resume",null)));
   else footRight.Children.Add(Foot("all","全部工具",()=>route("all",null),true));
   if(studio)footRight.Children[1].Visibility=Visibility.Collapsed;
 }
 internal void ProjectReady(){
   if(!studio)return;
   footRight.Children[1].Visibility=Visibility.Visible;
 }
 internal void SwitchStyle(){wheel.Toggle();SwitchLabel();}
 void SwitchLabel(){
   var next=wheel.IsList?"滚轮模式":"列表模式";
   var row=(StackPanel)((Grid)style.Content).Children[0];
   row.Children.RemoveAt(0);row.Children.Insert(0,Theme.Icon(wheel.IsList?"wheel":"list",17,"#5D3A32"));
   ((TextBlock)row.Children[1]).Text=next;Tip(style,next);
   if(quick){hint.Text="";return;}
   hint.Text=wheel.IsList?"也可以把文件拖到窗口中":"滚轮切换  ·  回车打开";
 }
 static ControlTemplate menuTemplate;
 static ControlTemplate MenuTemplate(){
    if(menuTemplate==null)menuTemplate=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate TargetType='Button' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><Border Background='Transparent' Name='Item'><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property='IsPressed' Value='True'><Setter TargetName='Item' Property='Opacity' Value='.72'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
    return menuTemplate;
 }
}
