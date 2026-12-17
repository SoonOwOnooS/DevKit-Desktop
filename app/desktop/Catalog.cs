using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Collections.Generic;

internal sealed class Catalog:Grid {
 readonly TextBox search=new TextBox();
 sealed class Shelf:Grid {
   internal readonly List<Button> Entries=new List<Button>();
   internal Shelf(){Margin=new Thickness(20,0,20,0);Grid.SetRow(this,1);}
 }
 readonly Shelf apps=new Shelf(),commands=new Shelf();
 readonly Dictionary<Button,string> keywords=new Dictionary<Button,string>();
 readonly Button appTab,agentTab;
 readonly TranslateTransform tabMarker=new TranslateTransform();
 const int TabWidth=81;
 bool agent,loading;
 Shelf Active{get{return agent?commands:apps;}}
 List<Button> buttons{get{return Active.Entries;}}
 readonly TextBlock state=Theme.Text("",13,"#816675");
 readonly Action<string,string> go;
 static readonly string[][] groups={
  new[]{"日常与文件","ai","games","browse","backup"},
  new[]{"创作与素材","studio","paint","assets","media"},
  new[]{"开发与动效","project","web","motion"}
 };
 static readonly string[][] agentGroups={
  new[]{"文字与素材","ai","assets","media"},
  new[]{"角色与动效","character","mesh","bones","motion"},
  new[]{"项目与网页","project","web","backup"}
 };
 readonly Dictionary<string,string> tools=new Dictionary<string,string>{
  {"paint","绘画|补图、选区与调色|画笔 画布 调色 选区 透明度 photoshop psd paint"},
  {"games","游戏库|启动已安装的游戏|Steam Epic 游戏库 games game 启动器 终末地 异环"},
  {"ai","本地 AI|回消息、润色与翻译|AI 模型 Qwen 摘要 重点 问答"},
  {"assets","图片与图层|检查尺寸和 PSD 图层|图片 素材 image"},
  {"media","视频抽帧|提取视频中的画面|视频 ffmpeg video"},
  {"motion","动效曲线|调整速度与缓动节奏|曲线 动画 easing css"},
  {"studio","角色工作室|网格、骨骼与动作预览|人物 PSD 工程 导入 rig 网格编辑 变形 mesh 骨骼绑定 关节 bones 绑定 手臂 双手交叠 案例 动画 播放 animate 动作预览 布料"},
  {"project","新建项目|从模板开始开发|工程 web node python"},
  {"web","网页检查|查看桌面与手机布局|网页 html web"},
  {"backup","项目备份|创建可恢复的副本|备份 快照 backup"},
  {"browse","打开文件|按文件类型匹配工具|导入 打开 open"}
 };
 readonly List<Action> updatePins=new List<Action>();
 bool editing;
 Button choice;
 internal bool InSearch{get{return search.IsKeyboardFocusWithin;}}
 static Brush Surface(Button b){return Theme.Ink(b.IsMouseOver?"#FFF8F0":"#E3FFFFFF");}
 void Highlight(Button next){
    if(choice==next)return;
    if(choice!=null)choice.Background=Surface(choice);
    choice=next;
    if(choice!=null)choice.Background=Theme.Ink("#FBE5D9");
 }
 internal bool Confirm(bool repeat){
    if(choice==null||!choice.IsEnabled||!choice.IsKeyboardFocusWithin)return false;
    if(!repeat)choice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    return true;
 }
 // Columns can have three or four cards. Aim for the nearest centre
 // even before layout, excluding the fixed header from both columns.
 static double RowCenter(Button b){
    return (Grid.GetRow(b)-.5)/(((Grid)b.Parent).RowDefinitions.Count-1);
 }
 internal bool MoveChoice(int step,int side){
    var enabled=buttons.Where(b=>b.IsEnabled).ToList();
    if(enabled.Count==0)return false;
    int dir=step!=0?step:side;
    Button next=null;
    int index=enabled.IndexOf(choice);
    if(index<0)next=dir>0?enabled.First():enabled.Last();
    else if(side==0)next=enabled[(index+dir+enabled.Count)%enabled.Count];
    else{
       int here=Grid.GetColumn((Grid)choice.Parent),total=Active.Children.Count;
       for(int col=1;col<total;col++){
          int n=(here+side*col+total)%total;
          next=enabled.Where(b=>Grid.GetColumn((Grid)b.Parent)==n).OrderBy(b=>Math.Abs(RowCenter(b)-RowCenter(choice))).FirstOrDefault();
          if(next!=null)break;
       }
       if(next==null)next=enabled[(index+dir+enabled.Count)%enabled.Count];
    }
    if(next!=choice)Atmosphere.Selection();
    next.Focus();Highlight(next);return true;
 }
 Button manage;
 internal void SetPicking(bool enable){
    if(editing!=enable||!IsVisible)Highlight(null);
    bool changed=editing!=enable;
    editing=enable;
    string label=agent?"复制清单命令":editing?"✓  完成":"管理快捷方式";
    manage.Content=Theme.Text(label,13,editing?"#FFFFFF":"#7E3E44",true);
    ((TextBlock)manage.Content).TextAlignment=TextAlignment.Center;
    manage.Background=Theme.Ink(editing?"#884755":"#F9ECE4");
    manage.ToolTip=agent?Desk.QueryCommand(null):label;
    System.Windows.Automation.AutomationProperties.SetName(manage,label);
    if(changed&&IsVisible&&!agent)Atmosphere.Shift(state,0,4,150);
    if(!agent)foreach(var update in updatePins)update();
    Filter();
 }
 void Pin(string key){
    if(!agent&&Pins.Toggle(key))SetPicking(editing);
 }
 void Use(string key,Tool tool){
    if(tool!=null)CopyQuery(tool);
    else if(editing)Pin(key);
    else go(key,null);
 }
 void CopyQuery(Tool tool){
    try{
       string command=Desk.QueryCommand(tool);
#if TEST
       testCommand=command;
#else
       Clipboard.SetText(command);
#endif
       state.Text=tool==null?"已复制工具清单查询命令，可粘贴到 PowerShell":"已复制 "+tool.id+" 的参数查询命令，可粘贴到 PowerShell";
    }catch(System.Runtime.InteropServices.COMException){state.Text="剪贴板被占用，请重试。";}
    Atmosphere.Shift(state,0,4,140);
 }
 internal void Arrive(bool back){
   int i=0;
   foreach(Grid column in Active.Children){
     Atmosphere.Shift(column,back?-13:0,back?0:14,190+i*32,.42);
     i++;
   }
 }
 static void MarkTab(Button tab,bool selected){
   tab.Background=selected?Theme.Ink("#FFF8F1"):Brushes.Transparent;
   var label=(TextBlock)tab.Content;
   label.Foreground=Theme.Ink(selected?"#7F4052":"#FFF3EB");
   label.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
 }
 internal void Prepare(bool fresh){
   if(fresh)ClearFilter();
   if(fresh&&agent)SwitchMode(false);
   else SetPicking(false);
 }
 internal void ToggleMode(){SwitchMode(!agent);Atmosphere.Selection();}
 void SwitchMode(bool showAgent){
   if(agent==showAgent)return;
   Highlight(null);agent=showAgent;
   MarkTab(appTab,!agent);MarkTab(agentTab,agent);
   Atmosphere.Tween(tabMarker,TranslateTransform.XProperty,agent?TabWidth:0,195);
   apps.Visibility=agent?Visibility.Collapsed:Visibility.Visible;
   commands.Visibility=agent?Visibility.Visible:Visibility.Collapsed;
   SetPicking(false);
   if(agent&&commands.Children.Count==0){LoadCommands();return;}
   if(IsVisible)Atmosphere.Shift(Active,agent?18:-18,0,210);
 }
 async void LoadCommands(){
   if(loading)return;
   loading=true;
   try{
     var items=await Desk.ToolList;
     Build(commands,agentGroups,items);
     if(agent&&IsVisible)Atmosphere.Shift(commands,18,0,210);
   }catch(Exception ex){
     commands.ToolTip=ex.GetBaseException().Message;
   }finally{loading=false;if(agent)Filter();}
 }


 internal Catalog(Action<string,string> open){
  go=open;Background=Theme.Ink("#FBF7F3");ClipToBounds=true;
  var band=new Grid{Height=70,VerticalAlignment=VerticalAlignment.Top,ClipToBounds=true,Background=Theme.Fade("#412C40","#894758",8)};
  band.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M100,70 L170,0 H194 L124,70 Z M325,70 L395,0 H401 L331,70 Z M351,70 L421,0 H480 L410,70 Z"),Fill=Theme.Ink("#18FFD9C5")});
  band.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M0,0 H7 V70 H0 Z M332,49 H383 L412,20 H470 V21 H413 L384,50 H332 Z"),Fill=Theme.Ink("#FFD998")});
  band.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M467,21 L471,17 475,21 471,25 Z"),Fill=Theme.Ink("#FFD998")});
  band.Children.Add(HomeArt.Sweep());Children.Add(band);
  RowDefinitions.Add(new RowDefinition{Height=new GridLength(90)});
  RowDefinitions.Add(new RowDefinition());
  RowDefinitions.Add(new RowDefinition{Height=new GridLength(51)});
  var heading=Theme.Text("全部工具",24,"#FFFCF9",true);heading.Margin=new Thickness(28,0,0,20);Children.Add(heading);
  var tabs=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(3)};
  appTab=Theme.Button(Theme.Text("应用",14,"#7F4052"),"应用",Brushes.Transparent,3,()=>SwitchMode(false));
  agentTab=Theme.Button(Theme.Text("AI 调用",14,"#FFF3EB"),"AI 调用",Brushes.Transparent,3,()=>SwitchMode(true));
  foreach(var tab in new[]{appTab,agentTab}){
    ((TextBlock)tab.Content).TextAlignment=TextAlignment.Center;
    tab.Width=TabWidth;tab.ToolTip=System.Windows.Automation.AutomationProperties.GetName(tab)+"  ·  Ctrl + Tab";
    tabs.Children.Add(tab);
  }
  MarkTab(appTab,true);MarkTab(agentTab,false);
  Children.Add(new Border{Background=Theme.Ink("#60402A3D"),BorderBrush=Theme.Ink("#66FFE7D8"),BorderThickness=new Thickness(1),
     CornerRadius=new CornerRadius(5),Margin=new Thickness(150,0,0,20),Height=40,HorizontalAlignment=HorizontalAlignment.Left,Child=tabs});
  Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M0,3 L3,0 H33 L30,3 Z M36,3 L39,0 H44 L41,3 Z"),
    Fill=Theme.Ink("#FFD998"),IsHitTestVisible=false,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
    Margin=new Thickness(172,58,0,0),RenderTransform=tabMarker});
  manage=Theme.Button(Theme.Text("",13,"#7E3E44"),"管理快捷方式",Theme.Ink("#F9ECE4"),4,()=>{if(agent)CopyQuery(null);else SetPicking(!editing);});
  manage.Height=33;manage.Width=122;manage.HorizontalAlignment=HorizontalAlignment.Right;manage.Margin=new Thickness(0,0,29,9);Grid.SetRow(manage,2);Children.Add(manage);
  var wrap=new Grid{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right,Width=244,Height=38,Margin=new Thickness(0,0,29,20)};
  wrap.Children.Add(new Border{Background=Theme.Ink("#FFFEFC"),CornerRadius=new CornerRadius(3),BorderBrush=Theme.Ink("#DDCFD4"),BorderThickness=new Thickness(1)});
  var glass=Theme.Icon("search",18,"#795761");glass.HorizontalAlignment=HorizontalAlignment.Left;glass.Margin=new Thickness(12,0,0,0);wrap.Children.Add(glass);
  var prompt=Theme.Text("搜索工具",14,"#897981");prompt.Margin=new Thickness(39,0,0,0);wrap.Children.Add(prompt);
  search.Margin=new Thickness(36,3,36,3);search.VerticalContentAlignment=VerticalAlignment.Center;search.FontSize=14;search.Background=Brushes.Transparent;search.BorderThickness=new Thickness(0);search.Foreground=Theme.Ink("#4D3640");
  System.Windows.Automation.AutomationProperties.SetName(search,"搜索工具");wrap.Children.Add(search);
  var clear=Theme.Button(Theme.Icon("close",15,"#70545D"),"清除搜索",Brushes.Transparent,6,()=>{search.Clear();search.Focus();});
  clear.Margin=new Thickness(0,5,5,5);clear.Width=28;clear.HorizontalAlignment=HorizontalAlignment.Right;wrap.Children.Add(clear);Children.Add(wrap);
  Children.Add(apps);Children.Add(commands);commands.Visibility=Visibility.Collapsed;
  Build(apps,groups,null);
  state.Margin=new Thickness(29,0,163,9);state.TextTrimming=TextTrimming.CharacterEllipsis;Grid.SetRow(state,2);Children.Add(state);
  search.TextChanged+=(s,e)=>{
    bool empty=String.IsNullOrEmpty(search.Text);
    prompt.Visibility=empty?Visibility.Visible:Visibility.Collapsed;clear.Visibility=empty?Visibility.Collapsed:Visibility.Visible;
    Filter();
  };
  clear.Visibility=Visibility.Collapsed;
  search.PreviewKeyDown+=(s,e)=>{
    if(e.Key==Key.Enter){var found=buttons.FirstOrDefault(b=>b.IsEnabled);if(found!=null&&!e.IsRepeat)found.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;}
  };
  SetPicking(false);
 }
 void Build(Shelf columns,string[][] groups,Dictionary<string,Tool> cli){
  for(int i=0;i<groups.Length;i++){
   columns.ColumnDefinitions.Add(new ColumnDefinition());
   var column=new Grid{Margin=new Thickness(8,0,8,0)};Grid.SetColumn(column,i);columns.Children.Add(column);
   var color=new[]{"#904452","#6A516B","#457271"}[i];var tint=new[]{"#F7E9ED","#ECECF7","#E4F1EF"}[i];
   var title=Theme.Text(groups[i][0],15,color,true);title.Margin=new Thickness(37,0,0,11);column.Children.Add(title);
   var number=Theme.Text("0"+(i+1),13,color,true);number.FontFamily=new FontFamily("Consolas");number.Margin=new Thickness(1,0,0,9);column.Children.Add(number);
   column.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M0,14 L7,0 H9 L2,14 Z"),Fill=Theme.Ink(color),Margin=new Thickness(20,0,0,11),VerticalAlignment=VerticalAlignment.Center});
   column.RowDefinitions.Add(new RowDefinition{Height=new GridLength(36)});
   foreach(string key in groups[i].Skip(1)){
    Tool tool=null;
    if(cli!=null&&!cli.TryGetValue(key,out tool))continue;
    column.RowDefinitions.Add(new RowDefinition());
    var data=tool==null?tools[key].Split('|'):new[]{tool.title,"dk "+key+(tool.available==false?" · 暂不可用":"")};
    var card=new Grid{Margin=new Thickness(10,0,30,0)};
    var mark=new Grid{Width=37,Height=37,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
    mark.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M0,9 L9,0 H37 V28 L28,37 H0 Z"),Fill=Theme.Ink(tint)});
    mark.Children.Add(Theme.Icon(key=="browse"?"folder":key=="character"?"studio":key,21,color));card.Children.Add(mark);
    var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(44,0,0,0)};
    text.Children.Add(Theme.Text(data[0],16,"#352C34",true));var sub=Theme.Text(data[1],12.5,"#756972");sub.TextTrimming=TextTrimming.CharacterEllipsis;sub.Margin=new Thickness(0,3,0,0);if(tool!=null)sub.FontFamily=new FontFamily("Consolas");text.Children.Add(sub);card.Children.Add(text);
    var b=Theme.Button(card,data[0],Theme.Ink("#E3FFFFFF"),3,()=>Use(key,tool));b.Uid="entry";b.Name=key;b.BorderBrush=Theme.Ink("#EBDDCB");b.Margin=new Thickness(0,0,0,10);
    Grid.SetRow(b,column.RowDefinitions.Count-1);column.Children.Add(b);columns.Entries.Add(b);
    keywords[b]=groups[i][0]+" "+key+" "+(tool==null?tools[key]:tool.title+" "+tool.intro+" "+tool.usage);
    b.MouseEnter+=(s,e)=>{if(choice!=b)b.Background=Surface(b);};
    b.MouseLeave+=(s,e)=>{if(choice!=b)b.Background=Surface(b);};
    b.GotKeyboardFocus+=(s,e)=>Highlight(b);
    b.LostKeyboardFocus+=(s,e)=>{if(choice==b)Highlight(null);};
    if(tool!=null){
       var copy=Theme.Icon("restore",16,color);copy.HorizontalAlignment=HorizontalAlignment.Right;copy.Margin=new Thickness(0,0,-16,0);card.Children.Add(copy);
       b.ToolTip=tool.intro+"\n点击复制  "+Desk.QueryCommand(tool);
       System.Windows.Automation.AutomationProperties.SetName(b,tool.title+" · 复制参数查询命令");
       continue;
    }
    var pin=Theme.Button(Theme.Icon("plus",16,color),"添加快捷方式",Brushes.Transparent,12,()=>Pin(key));
    pin.Width=pin.Height=27;pin.HorizontalAlignment=HorizontalAlignment.Right;pin.VerticalAlignment=VerticalAlignment.Center;pin.Margin=new Thickness(0,0,7,10);
    Grid.SetRow(pin,Grid.GetRow(b));column.Children.Add(pin);
    updatePins.Add(()=>{
       bool on=Pins.Has(key);
       pin.Background=on?Theme.Ink("#8C4653"):Theme.Ink("#F5EBE6");
       pin.Content=Theme.Icon(on?"check":"plus",15,on?"#FFFFFF":"#83565B");
       pin.ToolTip=on?"从首页移除":"添加到首页";
       System.Windows.Automation.AutomationProperties.SetName(pin,data[0]+" · "+pin.ToolTip);
       b.BorderBrush=Theme.Ink(on?"#C79581":"#DFCFC4");
    });
    pin.SetBinding(IsEnabledProperty,new System.Windows.Data.Binding("IsEnabled"){Source=b});
    pin.SetBinding(OpacityProperty,new System.Windows.Data.Binding("Opacity"){Source=b});
   }
  }
 }
 void Filter(){
   if(agent&&commands.Children.Count==0){
     state.Text=commands.ToolTip==null?"正在读取本机工具清单…":"读取失败，点右侧复制清单命令检查本机工具。";
     return;
   }
   int count=0;string q=search.Text.Trim();
   foreach(var b in buttons){
     b.IsEnabled=keywords[b].IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;
     b.Opacity=b.IsEnabled?1:.28;if(b.IsEnabled)count++;
   }
   if(choice!=null&&!choice.IsEnabled)Highlight(null);
   if(count==0)state.Text="没有匹配的工具，试试其他关键词。";
   else if(q!="")state.Text="找到 "+count+" 项    ·    回车"+(agent?"复制首项的查询命令":editing?"切换首项的固定状态":"打开第一项");
   else if(agent)state.Text="点击工具复制参数查询命令    ·    PowerShell";
   else if(editing)state.Text="已固定 "+Pins.Keys.Length+" 项    ·    点击卡片添加或移除，自动保存";
   else state.Text="＋ 固定到首页    ·    方向键选择，回车打开    ·    Ctrl + K 搜索";
 }
 internal bool ClearFilter(){if(search.Text.Length==0)return false;search.Clear();return true;}
 internal void FocusFilter(){search.Focus();search.SelectAll();}
#if TEST
 string testCommand;
 internal async System.Threading.Tasks.Task CheckCommands(string dir,Grid root){
    var original=Pins.Keys;
    EditPins();
    agentTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    for(int i=0;i<100&&loading;i++)await System.Threading.Tasks.Task.Delay(40);
    root.UpdateLayout();
    var items=await Desk.ToolList;
    if(!agent||editing||apps.IsVisible||buttons.Count!=items.Count||buttons.Any(b=>!items.ContainsKey(b.Name)||!b.IsVisible||b.ActualHeight<55))
       throw new Exception("Command shelf mismatch");
    foreach(var b in buttons){
       ClickCard(b.Name);
       if(testCommand!=Desk.QueryCommand(items[b.Name]))throw new Exception("Wrong tool query");
    }
    manage.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    if(testCommand!=Desk.QueryCommand(null))throw new Exception("Wrong list query");
    search.Text="bones";
    if(buttons.Single(b=>b.IsEnabled).Name!="bones")throw new Exception("Agent search");
    ClearFilter();
    await System.Threading.Tasks.Task.Delay(265);Desk.Snapshot(root,dir,"agent-tools");
    for(int i=0;i<5;i++){ToggleMode();ToggleMode();}
    appTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
    if(agent||editing||!original.SequenceEqual(Pins.Keys)||commands.IsVisible)throw new Exception("Command mode affected home");
    Verify();
    Highlight(buttons.Single(b=>b.Name=="assets"));
    if(!MoveChoice(0,1)||choice.Name!="web")throw new Exception("Nearest card in shorter column");
    Highlight(null);
    Console.WriteLine("PASS "+items.Count+" CLI tools, query commands, search, fast tab changes and isolated pins");
 }
 internal void EditPins(){manage.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
 internal void ClickCard(string name){
   var b=buttons.Single(x=>x.Name==name);
   if(!b.IsVisible||!b.IsEnabled)throw new Exception("Unavailable catalog entry "+name);
   b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
 }
 internal void Verify(){
   if(!buttons.Select(b=>b.Name).OrderBy(k=>k).SequenceEqual(Pins.Allowed.OrderBy(k=>k))||buttons.Any(b=>b.ActualHeight<55||b.ActualWidth<192))throw new Exception("catalog dimensions");
   foreach(string q in new[]{"网格","骨骼","动作预览"}){search.Text=q;if(buttons.Single(b=>b.IsEnabled).Name!="studio")throw new Exception("filter");}ClearFilter();
   search.Text="steam";if(buttons.Single(b=>b.IsEnabled).Name!="games")throw new Exception("game search");ClearFilter();
   if(buttons.Any(b=>!b.IsEnabled))throw new Exception("clear filter");
 }
#endif
}
