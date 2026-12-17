using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

internal static class Pins {
 static readonly string file=Path.Combine(Engine.Root,"home-tools.txt");
 static readonly List<string> list=new List<string>();
 internal static readonly string[] Defaults={"ai","studio","assets","media","motion"};
 internal static readonly string[] Allowed={"ai","assets","media","motion","studio","project","web","backup","browse","games","paint"};
 internal static string[] Normalize(IEnumerable<string> items){return items.Select(k=>k=="mesh"||k=="bones"||k=="animate"?"studio":k).Where(k=>Allowed.Contains(k)).Distinct().ToArray();}
 static Pins(){
#if TEST
   if(FrameReport.Active||Wheel.CheckNative||Environment.GetCommandLineArgs().Contains("--atlas"))list.AddRange(Defaults);
#else
   try{
     if(File.Exists(file))list.AddRange(Normalize(File.ReadAllLines(file)));
     PointerFx.Enabled=!File.Exists(Path.Combine(Engine.Root,"pointer-off.txt"));
   }catch(IOException){}catch(UnauthorizedAccessException){}
#endif
 }
 internal static string[] Keys{get{return list.ToArray();}}
 internal static bool Has(string key){return list.Contains(key);}
 internal static bool Toggle(string key){
    if(!Allowed.Contains(key))return false;
    var copy=new List<string>(list);if(!copy.Remove(key))copy.Add(key);
#if !TEST
    try{File.WriteAllLines(file,copy);}catch(Exception ex){MessageBox.Show(ex.Message,"保存快捷方式");return false;}
#endif
    list.Clear();list.AddRange(copy);return true;
 }
 internal static void Effects(bool on){
   PointerFx.Enabled=on;
#if !TEST
   var path=Path.Combine(Engine.Root,"pointer-off.txt");
   try{if(on){if(File.Exists(path))File.Delete(path);}else File.WriteAllText(path,"off");}
   catch(IOException){}catch(UnauthorizedAccessException){}
#endif
 }
}
internal sealed partial class Pad {
 Companion chat;
 Grid chatHost;
 Border profileCard;
 Button profileButton,profileBack,storyLink,storyBack;
 HomeArt profileDial;
 TextBlock profileLabel;

 ScrollViewer profileScroll,storyScroll;
 DockPanel storyPage;
 bool ReadingStory{get{return storyPage!=null&&storyPage.Visibility==Visibility.Visible;}}
 internal bool ProfileOpen{get{return Talking&&profileCard.Visibility==Visibility.Visible;}}
 void InstallProfile(){
   const double diameter=108;
   var face=new Grid();
   profileDial=new HomeArt(false,true);
   face.Children.Add(profileDial);
   profileLabel=Text("信息",19,"#FFF8EB",true);
   profileLabel.HorizontalAlignment=HorizontalAlignment.Center;face.Children.Add(profileLabel);
   profileButton=Theme.Button(face,"查看莉莉娅丝的个人信息",blank,diameter/2,()=>{
     if(!Talking)return;
     if(!DismissProfile(true))SetProfile(true);
   });
   profileButton.Name="ProfileDial";
   profileButton.HorizontalAlignment=HorizontalAlignment.Right;profileButton.VerticalAlignment=VerticalAlignment.Bottom;
   profileButton.Width=profileButton.Height=diameter;profileButton.Margin=new Thickness(0,0,16,12);
   profileButton.Visibility=Visibility.Collapsed;
   var hover=new ScaleTransform(1,1);
   face.RenderTransform=hover;face.RenderTransformOrigin=new Point(.5,.5);
   Action<double> scale=v=>{Atmosphere.Tween(hover,ScaleTransform.ScaleXProperty,v,145);Atmosphere.Tween(hover,ScaleTransform.ScaleYProperty,v,145);};
   profileButton.MouseEnter+=(s,e)=>scale(1.055);profileButton.MouseLeave+=(s,e)=>scale(1);
   Panel.SetZIndex(profileButton,82);Add(homeView,profileButton,2);
 }
 static DockPanel ProfileLine(string key,string value){
   var row=new DockPanel();
   var label=Text(key,12.5,"#966F69");label.Width=82;row.Children.Add(label);
   var body=Text(value,13.5,"#523B40");body.TextWrapping=TextWrapping.Wrap;row.Children.Add(body);
   return row;
 }
 Button ProfileReturn(string label,Action back){
   var nav=Across(false);nav.HorizontalAlignment=HorizontalAlignment.Center;
   nav.Children.Add(Theme.Icon("back",15,"#8C5862"));nav.Children.Add(Text(" "+label,13,"#824555"));
   var button=Theme.Button(nav,label=="问答"?"返回角色问答":"返回个人信息",blank,6,back);
   button.Uid="silent";button.Width=60;button.Height=32;DockPanel.SetDock(button,Dock.Right);
   return button;
 }
 // A small block cloud, like the one above the cottage in the story.
 static Grid StoryCloud(){
   var cloud=new Grid{Width=32,Height=22,Margin=new Thickness(0,0,10,0),IsHitTestVisible=false};
   var outline=Shape("M2,17 V12 H6 V8 H11 V4 H19 V8 H23 V12 H28 V17 Z",Ink("#FFFEFD"),"#557C79");
   outline.Stretch=Stretch.None;outline.StrokeThickness=1.45;cloud.Children.Add(outline);
   var glint=Shape("M24,5 L27,4 28,1 29,4 32,5 29,6 28,9 27,6 Z M6,18 H16 V20 H6 Z",Ink("#C28A6C"));
   glint.Stretch=Stretch.None;cloud.Children.Add(glint);
   return cloud;
 }
 Button StoryEntry(){
   var face=new Grid();
   face.Children.Add(Shape("M0,8 L8,0 H268 V30 L260,38 H0 Z",Theme.Fade("#20A25C66","#10579291",5)));
   var label=Across(false);label.Margin=new Thickness(11,0,0,0);
   label.Children.Add(StoryCloud());label.Children.Add(Text("个人故事",14,"#814655",true));face.Children.Add(label);
   var arrow=Theme.Icon("arrow",18,"#814655");arrow.HorizontalAlignment=HorizontalAlignment.Right;
   arrow.Margin=new Thickness(0,0,15,0);face.Children.Add(arrow);
   var link=Theme.Button(face,"阅读莉莉娅丝的个人故事",blank,6,()=>SetStory(true));
   link.Name="PersonalStory";
   return link;
 }
 // The story uses full-width Chinese glyphs. When a sentence needs two
 // lines, prefer a break at the comma nearest its middle if both halves fit.
 static string WrapStoryLine(string line,int columns){
   if(line.Length<=columns||line.Length>2*columns)return line;
   int split=0;
   for(int i=line.Length-columns;i<=columns;i++)
     if(line[i-1]=='，'&&Math.Abs(2*i-line.Length)<Math.Abs(2*split-line.Length))split=i;
   return split==0?line:line.Insert(split,"\n");
 }
 DockPanel MakeStory(){
   var page=new DockPanel{Visibility=Visibility.Collapsed,Margin=new Thickness(0,14,0,13)};
   var header=new DockPanel{Margin=new Thickness(21,0,18,0)};
   storyBack=ProfileReturn("信息",()=>DismissProfile());header.Children.Add(storyBack);
   header.Children.Add(StoryCloud());header.Children.Add(Text("个人故事",16,"#583D46",true));
   DockPanel.SetDock(header,Dock.Top);page.Children.Add(header);
   var line=new Border{Height=1,Background=Theme.Fade("#DAB7A8","#14D6A596",0),Margin=new Thickness(22,9,22,3)};
   DockPanel.SetDock(line,Dock.Top);page.Children.Add(line);
   var body=new StackPanel{Margin=new Thickness(22,10,12,10)};
   var paragraphs=new[]{
     "我蛮喜欢发呆的。",
     "有时候盯着窗外，什么也不做，就这样坐上好一会儿。",
     "朋友总以为我又犯困了。\n虽然……偶尔确实是这样。\n有一次，我看着窗外的云，突然想到，要是能把喜欢的天空存档就好了。",
     "于是，我随手拍了张照片，发给了朋友。",
     "第二天晚上，朋友神神秘秘地叫我上线，说是有东西想给我看。",
     "在我们一起建的小屋上方，多了一朵用白色方块拼成的云。",
     "形状有些歪歪扭扭的，旁边还立着一块木牌。",
     "「莉莉娅丝的天空，已存档。」",
     "……真是个奇怪的人。",
     "不过，那朵云直到现在，我也没舍得拆掉。",
     "后来，我又多了一个发呆时的习惯。",
     "每当看到漂亮的云，都会下意识地想……",
     "这次，大概要用多少个方块呢？"
   };
   const double fontSize=14.5;
   for(int i=0;i<paragraphs.Length;i++){
     bool last=i==paragraphs.Length-1;
     var paragraph=Text(paragraphs[i],fontSize,last?"#814655":paragraphs[i][0]=='「'?"#376B67":"#523B40",last);
     paragraph.TextWrapping=TextWrapping.Wrap;paragraph.LineHeight=25;
     paragraph.Margin=new Thickness(0,0,0,last?0:12);body.Children.Add(paragraph);
   }
   int columns=0;
   body.SizeChanged+=(s,e)=>{
     int count=(int)(e.NewSize.Width/fontSize);
     if(count<=0||count==columns)return;
     columns=count;
     for(int i=0;i<paragraphs.Length;i++)
       ((TextBlock)body.Children[i]).Text=String.Join("\n",paragraphs[i].Split('\n').Select(lineText=>WrapStoryLine(lineText,columns)));
   };
   storyScroll=new ScrollViewer{Content=body,Margin=new Thickness(0,0,5,0),PanningMode=PanningMode.VerticalOnly,
     HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
   Theme.StyleRail(storyScroll);page.Children.Add(storyScroll);
   return page;
 }
 void SetStory(bool open){
   if(!ProfileOpen||open==ReadingStory)return;
   if(storyPage==null){
     storyPage=MakeStory();
     ((Grid)profileCard.Child).Children.Add(storyPage);
   }
   profileScroll.Visibility=open?Visibility.Collapsed:Visibility.Visible;
   storyPage.Visibility=open?Visibility.Visible:Visibility.Collapsed;
   if(open){storyScroll.ScrollToTop();storyScroll.Focus();Lift(storyPage,8,185);}
   else{storyLink.Focus();Lift(profileScroll,-6,165);}
 }
 Border MakeProfile(){
   var sheet=new Grid{ClipToBounds=true};
   KeyboardNavigation.SetTabNavigation(sheet,KeyboardNavigationMode.Cycle);
   var trim=Shape("M0,30 L30,0 H31 L1,30 Z M7,30 L37,0 H42 L12,30 Z M19,30 L49,0 H50 L20,30 Z",Ink("#43CBA899"));
   trim.Width=52;trim.Height=30;trim.HorizontalAlignment=HorizontalAlignment.Right;trim.VerticalAlignment=VerticalAlignment.Bottom;
   trim.Margin=new Thickness(0,0,12,0);sheet.Children.Add(trim);
   var bio=new StackPanel();
   var header=new DockPanel();
   profileBack=ProfileReturn("问答",()=>DismissProfile());header.Children.Add(profileBack);
   var name=Across(false);name.Children.Add(Text("莉莉娅丝",20,"#583D46",true));name.Children.Add(Text("   リリアス",12,"#9D756C"));
   header.Children.Add(name);bio.Children.Add(header);
   var role=Text("DevKit 桌面助手",13,"#865E60");role.Margin=new Thickness(1,3,0,0);bio.Children.Add(role);
   var facts=new StackPanel();
   facts.Children.Add(ProfileLine("喜欢的事物","喝咖啡、品茶、听旧唱片\n和朋友在网上聊天"));
   facts.Children.Add(ProfileLine("配饰","花饰贝雷帽、金色怀表"));
   facts.Children.Add(ProfileLine("口语",EnglishSpeech.Ready?"日语、英语":"日语"));
   bio.Children.Add(facts);
   var rule=new DockPanel();
   var gem=Shape("M0,4 L4,0 8,4 4,8 Z",Ink("#BF8773"));gem.Width=gem.Height=7;gem.Margin=new Thickness(0,0,9,0);rule.Children.Add(gem);
   rule.Children.Add(Text("工作经历",13,"#814655",true));
   rule.Children.Add(new Border{Height=1,Margin=new Thickness(14,1,0,0),Background=Theme.Fade("#DBBAA7","#14D6A596",0)});
   bio.Children.Add(rule);
   Func<string,string,bool,DockPanel> job=(company,post,current)=>{
      var row=new DockPanel{LastChildFill=false};
      var title=Text(company,14,"#523B40",true);title.VerticalAlignment=VerticalAlignment.Center;
      row.Children.Add(title);
      var line=Across(false);
      var work=Text(post,13,"#815C56");line.Children.Add(work);
      var point=new Border{Width=5,Height=5,CornerRadius=new CornerRadius(3),Margin=new Thickness(9,0,6,0),
        Background=Ink(current?"#59948B":"#C8A193")};
      line.Children.Add(point);line.Children.Add(Text(current?"在职":"兼职",13,current?"#37756F":"#815C56",current));
      DockPanel.SetDock(line,Dock.Right);row.Children.Add(line);bio.Children.Add(row);
      return row;
   };
   var devkit=job("DevKit","桌面助手",true);
   var cafe=job("某咖啡馆网站","网页助手",false);
   storyLink=StoryEntry();bio.Children.Add(storyLink);
   profileScroll=new ScrollViewer{Content=bio,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
   sheet.Children.Add(profileScroll);
   var card=new Border{Margin=chat.Margin,MaxWidth=chat.MaxWidth,MaxHeight=chat.MaxHeight,CornerRadius=new CornerRadius(16),BorderBrush=Ink("#DFC9BD"),BorderThickness=new Thickness(1),Background=Theme.Fade("#FAFFFDF9","#F7FBF3EA",72),Child=sheet,Visibility=Visibility.Collapsed};
   card.SizeChanged+=(s,e)=>{
     double extra=Math.Max(0,Math.Min(1,(e.NewSize.Height-340)/190));
     double side=21+extra*14;
     bio.Margin=new Thickness(side,16+extra*22,side,12);
     facts.Margin=new Thickness(0,13+extra*20,0,0);
     foreach(FrameworkElement row in facts.Children)row.MinHeight=32+extra*13;
     rule.Margin=new Thickness(0,11+extra*26,0,1);
     devkit.Margin=new Thickness(0,11+extra*13,0,0);
     cafe.Margin=new Thickness(0,10+extra*9,0,0);
     storyLink.Height=39+extra*7;
     storyLink.Margin=new Thickness(0,15+extra*19,0,0);
   };
   return card;
 }
 void SetProfile(bool open){
   if(profileCard==null||open==(profileCard.Visibility==Visibility.Visible))return;
   if(ReadingStory){storyPage.Visibility=Visibility.Collapsed;profileScroll.Visibility=Visibility.Visible;}
   profileCard.Visibility=open?Visibility.Visible:Visibility.Collapsed;
   portrait.StaticView(open);
   chat.Visibility=open?Visibility.Hidden:Visibility.Visible;
   profileButton.Uid=open?"silent":"";
   profileLabel.Text=open?"问答":"信息";
   Tip(profileButton,open?"返回角色问答":"查看莉莉娅丝的个人信息");
   if(!Talking)return;
   FrameworkElement incoming=open?profileCard:chat;
   if(open){profileScroll.ScrollToTop();profileBack.Focus();}else chat.FocusInput();
   var slide=new TranslateTransform();incoming.RenderTransform=slide;
   incoming.BeginAnimation(OpacityProperty,null);incoming.Opacity=1;
   if(Atmosphere.Still)return;
   Atmosphere.Tween(slide,TranslateTransform.XProperty,0,225,open?22:-22);
   incoming.BeginAnimation(OpacityProperty,new DoubleAnimation(.12,1,TimeSpan.FromMilliseconds(175)){FillBehavior=FillBehavior.Stop});
 }
 internal bool DismissProfile(bool toChat=false){
   if(!ProfileOpen)return false;
   if(ReadingStory&&!toChat)SetStory(false);else SetProfile(false);
   Atmosphere.Returned();return true;
 }
 Button customize;
 StackPanel homeActions;
 internal bool OptionsOpen{get{return options!=null&&options.IsOpen;}}
 internal bool EmptyKeys(int step,bool enter,bool repeating){
    if(customize==null||!customize.IsVisible||Talking)return false;
    var choices=new[]{customize}.Concat(homeActions.Children.OfType<Button>()).Concat(footRight.Children.OfType<Button>()).Where(b=>b.IsVisible&&b.IsEnabled).ToArray();
    int index=Array.FindIndex(choices,b=>b.IsKeyboardFocusWithin);
    if(enter){
       if(index<0&&Keyboard.FocusedElement is Button)return false;
       if(!repeating)choices[Math.Max(0,index)].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
       return true;
    }
    if(step==0)return false;
    int next=index<0?(step>0?0:choices.Length-1):(index+step+choices.Length)%choices.Length;
    choices[next].Focus();Atmosphere.Selection();return true;
 }
 string[] shown=new string[0];
 internal bool Talking{get{return chat!=null&&chatHost.Visibility==Visibility.Visible;}}
 internal bool PlayingGame{get{return Talking&&chat.PlayingGame;}}
 internal bool ChoosingGame{get{return chat!=null&&closeDetached==null&&chat.ChoosingGame;}}
 internal bool GameKey(KeyEventArgs e){return ChoosingGame&&chat.GameKey(e);}
 internal bool ChatBack(){return DismissProfile()||PlayingGame&&chat.BackGame();}
 Action closeDetached;
 void EnsureChat(){
   if(chat!=null)return;
   chat=new Companion(()=>{if(closeDetached!=null)closeDetached();else CloseChat();Atmosphere.Returned();});
   chat.GameLayer=()=>closeDetached==null?main:null;
   chat.LayerPicker=portrait.LayerPicker;
   chat.Margin=new Thickness(24,12,6,12);
   chatHost=Left(.437,chat);chatHost.Visibility=Visibility.Collapsed;Panel.SetZIndex(chatHost,70);Add(homeView,chatHost,2);
   profileCard=MakeProfile();chatHost.Children.Add(profileCard);
   popup.Closed+=(s,e)=>chat.Shutdown();
 }
 internal Companion TakeChat(Action close){
   EnsureChat();CloseChat();chatHost.Children.Remove(chat);closeDetached=close;
   chat.BeginAnimation(OpacityProperty,null);chat.RenderTransform=Transform.Identity;chat.Opacity=1;chat.Margin=new Thickness(0);return chat;
 }
 internal void PutChat(){
   if(closeDetached==null)return;
   closeDetached=null;chat.Margin=new Thickness(24,12,6,12);chatHost.Children.Add(chat);
 }
 internal void Ask(){
   if(DismissProfile(true))return;
   if(Talking||!quick||!shell.IsHitTestVisible||!homeView.IsEnabled||!homeView.IsVisible||closeDetached!=null)return;
   EnsureChat();
   chatHost.Visibility=Visibility.Visible;
   profileButton.Visibility=Visibility.Visible;Lift(profileButton,6,155);
   rows.Visibility=Visibility.Hidden;
   if(customize!=null)customize.Visibility=Visibility.Collapsed;
   style.Visibility=Visibility.Collapsed;
   Lift(chat,12,170,1);chat.OpenChat();
 }
 bool DismissChat(DependencyObject target){
    if(!Talking)return false;
    if(ChatBack())return true;
    for(var node=target;node!=null&&node!=homeView;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node)){
       var box=node as TextBox;
       if(box!=null&&(!box.IsReadOnly||box.SelectionLength>0))return false;
    }
    CloseChat();Atmosphere.Returned();return true;
 }
#if TEST
 internal void ClickHome(string name){
   var button=homeActions.Children.OfType<Button>().Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)==name);
   if(!button.IsVisible||!button.IsEnabled)throw new Exception("Home action unavailable "+name);
   button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));
 }
 internal void CheckProfile(string dir,string mode,Action escape){
   if(Talking||profileButton.IsVisible)throw new Exception("Profile escaped chat context");
   var actions=homeActions.Children.OfType<Button>().Select(item=>System.Windows.Automation.AutomationProperties.GetName(item));
   if(!actions.SequenceEqual(new[]{"角色问答","桌宠"})||ChoosingGame)throw new Exception("Home companion actions");
   ClickHome("角色问答");main.UpdateLayout();
   var same=chat;
   if(!Talking||!profileButton.IsVisible||ProfileOpen||!chat.IsVisible)throw new Exception("Missing profile shortcut");
   Func<FrameworkElement,Rect> bounds=e=>new Rect(e.TranslatePoint(new Point(),homeView),e.RenderSize);
   var b=bounds(profileButton);var slot=bounds(chat);
   double rightGap=homeView.ActualWidth-b.Right,bottomGap=homeView.ActualHeight-homeView.RowDefinitions[3].ActualHeight-b.Bottom;
   var hit=homeView.InputHitTest(new Point(b.X+b.Width/2,b.Y+b.Height/2)) as DependencyObject;
   if(profileLabel.Text!="信息"||Math.Abs(b.Width-108)>1||Math.Abs(b.Width-b.Height)>1||b.IntersectsWith(slot)||Math.Abs(rightGap-16)>1||Math.Abs(bottomGap-12)>1||
      hit==null||hit!=profileButton&&!profileButton.IsAncestorOf(hit))
      throw new Exception("Profile bounds "+b);
   Desk.Snapshot(main,dir,"chat-"+mode);
   chat.CheckGames(dir,mode,escape,main);
   Action click=()=>{profileButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));main.UpdateLayout();};
   click();
   if(Atmosphere.Still&&portrait.Framing!=1)throw new Exception("Paused full-body framing "+mode);
   if(!ProfileOpen||!profileCard.IsVisible||chat.IsVisible||bounds(profileButton)!=b||profileLabel.Text!="问答"||bounds(profileCard)!=slot||bounds(chat)!=slot||!profileBack.IsVisible)
      throw new Exception("Profile did not replace chat at "+mode);
   if(profileScroll.ScrollableHeight>1)throw new Exception("Profile overflow at "+mode);
   Desk.Snapshot(main,dir,"profile-"+mode);
   CheckStory(dir,mode,escape,click);
   escape();
   if(Atmosphere.Still&&portrait.Framing!=0)throw new Exception("Paused close-up framing "+mode);
   if(ProfileOpen||!Talking||!chat.IsVisible)throw new Exception("Esc failed to restore chat");
   click();
   var right=new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right){RoutedEvent=Mouse.PreviewMouseDownEvent};
   profileCard.RaiseEvent(right);
   if(!right.Handled||ProfileOpen||!Talking||same!=chat)throw new Exception("Right click closed the conversation");
   click();click();if(ProfileOpen||!Talking||profileLabel.Text!="信息"||bounds(profileButton)!=b||bounds(chat)!=slot)throw new Exception("Profile toggle");
   click();CloseChat();main.UpdateLayout();
   if(Talking||profileButton.IsVisible||ProfileOpen)throw new Exception("Stale profile");
   Console.WriteLine("PASS profile replaces chat, dial bounds, Esc, right click and close at "+mode);
 }
 void CheckStory(string dir,string mode,Action escape,Action dial){
   var same=chat;
   chat.Draft.Text="尚未发送";chat.Draft.CaretIndex=2;
   Action read=()=>{
     var target=storyLink.TranslatePoint(new Point(storyLink.ActualWidth*.5,storyLink.ActualHeight*.5),profileCard);
     var hit=profileCard.InputHitTest(target) as DependencyObject;
     if(!storyLink.IsVisible||target.Y+storyLink.ActualHeight*.5>profileCard.ActualHeight||hit==null||
        hit!=storyLink&&!storyLink.IsAncestorOf(hit))throw new Exception("Unreachable story "+mode);
     storyLink.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));main.UpdateLayout();
     if(!ReadingStory||!storyBack.IsVisible||profileScroll.IsVisible||chat.IsVisible||profileLabel.Text!="问答"||
         storyScroll.VerticalOffset>1||storyScroll.ScrollableHeight<1||storyScroll.ScrollableWidth>0)
       throw new Exception("Story layout "+mode);
   };
   read();Desk.Snapshot(main,dir,"story-"+mode);
   storyScroll.ScrollToBottom();main.UpdateLayout();
   var last=((StackPanel)storyScroll.Content).Children.OfType<TextBlock>().Last();
   if(last.FontWeight!=FontWeights.SemiBold||last.TranslatePoint(new Point(0,last.ActualHeight),storyScroll).Y>storyScroll.ActualHeight+1||
      storyScroll.VerticalOffset<1)throw new Exception("Unreachable ending "+mode);
   Desk.Snapshot(main,dir,"ending-"+mode);
   escape();main.UpdateLayout();
   if(!ProfileOpen||ReadingStory||!profileBack.IsVisible)throw new Exception("Esc skipped bio");
   read();
   var right=new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right){RoutedEvent=Mouse.PreviewMouseDownEvent};
   storyScroll.RaiseEvent(right);main.UpdateLayout();
   if(!right.Handled||ReadingStory||!ProfileOpen)throw new Exception("Right click skipped bio");
   read();storyBack.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));main.UpdateLayout();
   read();dial();
   if(ProfileOpen||ReadingStory||!chat.IsVisible||same!=chat||chat.Draft.Text!="尚未发送"||chat.Draft.CaretIndex!=2)
     throw new Exception("Story lost conversation or caret");
   chat.Draft.Clear();dial();
   if(!profileBack.IsVisible||ReadingStory)throw new Exception("Reopened to a stale story");
   Console.WriteLine("PASS personal story entry, scroll, ending, navigation and draft at "+mode);
 }
 internal async System.Threading.Tasks.Task CheckLivePicker(string dir,Action back){
   bool native=portrait.Direct;
   Ask();main.UpdateLayout();
   for(int i=0;i<2;i++){
     chat.OpenGame();
     for(int k=0;k<100&&(portrait.Direct||!portrait.InWindow);k++)await System.Threading.Tasks.Task.Delay(20);
     int frame=portrait.Frames;
     await System.Threading.Tasks.Task.Delay(660);main.UpdateLayout();
     if(portrait.Direct||!portrait.InWindow||portrait.Frames<=frame)throw new Exception("Live portrait above selector or frozen");
     chat.CheckGameLayer(main);
     await System.Threading.Tasks.Task.Delay(230);Desk.Snapshot(main,dir,"live-games-"+i);
     back();
     for(int k=0;k<100&&portrait.Direct!=native;k++)await System.Threading.Tasks.Task.Delay(20);
     if(ChoosingGame||portrait.Direct!=native)throw new Exception("Picker did not restore compositor");
   }
   CloseChat();Console.WriteLine("PASS animated portrait below portrait cards, controls, second card and restore, native="+native);
 }
 internal async System.Threading.Tasks.Task CheckLiveProfile(string dir){
   bool paused=Atmosphere.Still;
   Atmosphere.Still=false;
   bool native=portrait.Direct;int before=portrait.Bridges;
   Ask();profileDial.Motion();await System.Threading.Tasks.Task.Delay(450);main.UpdateLayout();
   if(portrait.Bridges!=before||native!=portrait.Direct)throw new Exception("Changed portrait surface on chat open");
   double a=profileDial.Phase;int f=portrait.Frames;
   profileButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   if(!ProfileOpen||!profileCard.HasAnimatedProperties)throw new Exception("Missing transition");
   await System.Threading.Tasks.Task.Delay(305);main.UpdateLayout();
   if(scenery.OrbitPhase<=0||scenery.OrbitPhase>=1||scenery.OrbitPhase!=portrait.Framing)throw new Exception("Orbit drift");
   Desk.Snapshot(main,dir,"profile-orbit");
   if(a==profileDial.Phase||!portrait.InWindow||portrait.Frames<=f||chat.IsVisible)throw new Exception("Live dial or composition");
   await System.Threading.Tasks.Task.Delay(600);
   if(portrait.Framing<.99)throw new Exception("Profile camera did not settle");
   Desk.Snapshot(main,dir,"profile-live");
   storyLink.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await System.Threading.Tasks.Task.Delay(285);
   if(!ReadingStory||portrait.Framing<.99||portrait.Bridges!=before||portrait.Direct!=native)throw new Exception("Story changed framing");
   Desk.Snapshot(main,dir,"story-live");
   storyBack.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await System.Threading.Tasks.Task.Delay(240);
   int taps=portrait.Impulses;
   portrait.TestTap(true);await System.Threading.Tasks.Task.Delay(260);
   if(!ProfileOpen||portrait.Impulses!=taps+1)throw new Exception("Profile tap did not move character in place");
   Atmosphere.Still=true;profileDial.Motion();await System.Threading.Tasks.Task.Delay(100);
   a=profileDial.Phase;await System.Threading.Tasks.Task.Delay(180);
   if(a!=profileDial.Phase)throw new Exception("Dial kept rotating while paused");
   Atmosphere.Still=false;profileDial.Motion();
   profileBack.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await System.Threading.Tasks.Task.Delay(320);
   if(!chat.IsVisible||ProfileOpen)throw new Exception("Profile back");
   if(portrait.Framing<=0||portrait.Framing>=1)throw new Exception("Camera snapped on return");
   double mid=portrait.Framing;
   SetProfile(true);
   if(portrait.Framing!=mid)throw new Exception("Profile camera restarted");
   await System.Threading.Tasks.Task.Delay(180);
   if(portrait.Framing<=mid)throw new Exception("Profile camera did not reverse");
   SetProfile(false);await System.Threading.Tasks.Task.Delay(950);
   if(portrait.Framing!=0)throw new Exception("Conversation framing");
   Desk.Snapshot(main,dir,"chat-live");CloseChat();Atmosphere.Still=paused;
   Console.WriteLine("PASS profile framing, mid-motion reversal and return");
   Console.WriteLine("PASS rotating dial over live portrait and animated chat replacement");
   if(paused)return;
   for(int i=0;i<6;i++){
     await System.Threading.Tasks.Task.Delay(110);
     int frame=portrait.Frames;
     portrait.TestTap(true);
     for(int j=0;!Talking&&j<60;j++)await System.Threading.Tasks.Task.Delay(20);
     if(!Talking||chat.Opacity!=1||!chat.IsVisible)throw new Exception("Chat opened blank");
     await System.Threading.Tasks.Task.Delay(i%2==0?105:325);
     if(portrait.Frames<=frame||portrait.Bridges!=before||native!=portrait.Direct||!portrait.InWindow)
        throw new Exception("Portrait dropped on repeated chat open "+i);
     CloseChat();
   }
   Console.WriteLine("PASS six chat opens and closes, same surface, opaque first chat frame");
 }
 internal void TestDismiss(){
   Ask();var same=chat;
   if(!Talking||DismissChat(new TextBox()))throw new Exception("Input context menu");
   var right=new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right){RoutedEvent=Mouse.PreviewMouseDownEvent};
   chat.RaiseEvent(right);if(!right.Handled||Talking)throw new Exception("Chat right click");
   Ask();if(same!=chat||!DismissChat(homeView))throw new Exception("Chat preserved");
 }
#endif

 internal void CloseChat(){
    if(chat==null)return;
    bool wasTalking=Talking;
    if(ChoosingGame)chat.EndGame();
    chatHost.Visibility=Visibility.Collapsed;SetProfile(false);profileButton.Visibility=Visibility.Collapsed;
    rows.Visibility=Visibility.Visible;
    SyncHome();
    if(wasTalking&&homeView.IsVisible&&homeView.IsEnabled)RevealHome();
 }
 void RevealHome(){
   if(customize.IsVisible)Atmosphere.Shift(customize,-14,0);
   else if(!wheel.Composed)Atmosphere.Shift(rows,-16,0,230);
 }
 void SyncHome(){
   if(!quick)return;
   var keys=Pins.Keys;
   if(!keys.SequenceEqual(shown)){Category();SwitchLabel();}
   if(customize!=null)customize.Visibility=keys.Length==0&&!Talking?Visibility.Visible:Visibility.Collapsed;
   style.Visibility=keys.Length>=3&&keys.Length<=5&&!Talking?Visibility.Visible:Visibility.Collapsed;
   if(Talking)hint.Text="";
 }
 static void Lift(FrameworkElement el,double distance,int ms,double opacity=.22){
   var motion=new TranslateTransform();
   el.RenderTransform=motion;
   el.BeginAnimation(OpacityProperty,null);el.Opacity=1;
   if(Atmosphere.Still)return;
   var time=new Duration(TimeSpan.FromMilliseconds(ms));
   motion.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(distance,0,time){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
   if(opacity<1)el.BeginAnimation(OpacityProperty,new DoubleAnimation(opacity,1,TimeSpan.FromMilliseconds(ms*.78)){FillBehavior=FillBehavior.Stop});
 }
 static readonly DependencyProperty OpacityProperty=UIElement.OpacityProperty;
 void InstallHome(Grid body,StackPanel left){
    titles["browse"]="打开文件";descriptions["browse"]="自动匹配适合的工具";
    // Buttons and the portrait consume their own presses first. Only the
    // remaining background gets a soft tap, independently of motion settings.
    body.MouseLeftButtonDown+=(s,e)=>{
      if(!body.IsEnabled||e.Handled||chatHost!=null&&chatHost.IsMouseOver)return;
      Atmosphere.Play("tap");
    };
    portrait.ChatVisible=()=>Talking;portrait.ProfileVisible=()=>ProfileOpen;
    portrait.DialFace=profileDial;portrait.DialButton=profileButton;
    portrait.Asked+=Ask;
    var add=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    var badge=new Grid{Width=54,Height=54,Margin=new Thickness(0,1,0,10)};
    var path="M27,0 L54,27 27,54 0,27 Z";
    badge.Children.Add(Shape(path,Ink("#B5FFFCF2"),"#C8A37569"));
    var inside=Shape(path,blank,"#9CD2A077");inside.Margin=new Thickness(5);badge.Children.Add(inside);
    badge.Children.Add(Theme.Icon("plus",20,"#8B5154"));add.Children.Add(badge);
    add.Children.Add(Text("从全部工具添加",15,"#805153",true));
    customize=Theme.Button(add,"添加快捷方式",blank,10,()=>route("all",null));
    customize.Width=164;customize.Height=110;customize.Opacity=.87;
    customize.MouseEnter+=(s,e)=>customize.Opacity=1;customize.MouseLeave+=(s,e)=>customize.Opacity=.87;
    var placeholder=Left(.43,customize);Panel.SetZIndex(placeholder,38);Add(body,placeholder,2);
    homeActions=left;
    left.Children.Add(Foot("chat","角色问答",()=>{if(PlayingGame)chat.EndGame();Ask();}));
    var petMode=Foot("pet","桌宠",()=>route("pet",null));petMode.ToolTip="让莉莉娅丝留在桌面 · 右键可返回";left.Children.Add(petMode);
    new PointerFx(main,portrait);
 }
#if TEST
 internal void TestBackground(){
   rows.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){RoutedEvent=Mouse.MouseDownEvent});
 }
 internal bool EmptyHome{get{return customize.IsVisible&&rows.Children.Count==0;}}
 internal async System.Threading.Tasks.Task CheckChat(string dir){
   int taps=portrait.Impulses,bridges=portrait.Bridges;
   bool native=portrait.Direct;
   portrait.TestTap(false);
   await System.Threading.Tasks.Task.Delay(260);
   if(Talking||portrait.Impulses!=taps)throw new Exception("Transparent tap moved character or opened chat");
   portrait.TestTap(true);
   for(int i=0;!Talking&&i<60;i++)await System.Threading.Tasks.Task.Delay(35);
   main.UpdateLayout();
   if(!Talking||!chat.IsVisible)throw new Exception("Chat did not open");
   var dialog=chat;var position=chat.RenderTransform;
   chat.Draft.Text="尚未发送";chat.Draft.CaretIndex=2;
   for(int i=0;i<60&&(!portrait.InWindow||portrait.Impulses!=taps+1);i++)await System.Threading.Tasks.Task.Delay(20);
   if(!portrait.InWindow||portrait.Impulses!=taps+1||portrait.Bridges!=bridges||portrait.Direct!=native)throw new Exception("Lost rig pose while opening chat");
   for(int i=0;i<3;i++){
     portrait.TestTap(true);await System.Threading.Tasks.Task.Delay(220);
     if(!Talking||dialog!=chat||position!=chat.RenderTransform||chat.Draft.Text!="尚未发送"||chat.Draft.CaretIndex!=2)
       throw new Exception("Repeated tap moved chat or draft");
     if(portrait.Impulses!=taps+2+i||!portrait.InWindow)throw new Exception("Missing character impulse in chat");
   }
   portrait.TestTap(false);await System.Threading.Tasks.Task.Delay(170);
   if(portrait.Impulses!=taps+4)throw new Exception("Empty chat area moved character");
   chat.Draft.Clear();
   Console.WriteLine("PASS continuous portrait (pose copies: "+(portrait.Bridges-bridges)+"), three chat reactions, draft and caret preserved");
   await chat.CheckOpening();await chat.Check();
   portrait.SnapshotFreeze(true);await System.Threading.Tasks.Task.Delay(260);
   main.UpdateLayout();Desk.Snapshot(main,dir,"conversation");CloseChat();portrait.SnapshotFreeze(false);
   Console.WriteLine("PASS hit-tested character tap opens chat and blank area does not");
 }
#endif
}
