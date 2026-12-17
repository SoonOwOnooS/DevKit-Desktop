using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Animation;

internal sealed class Companion:Border {
 readonly TextBox input;
 readonly ScrollViewer scroll;
 readonly StackPanel messages=new StackPanel();
 readonly TextBlock status;
 readonly Button send,clear,listen,voice,all;
 readonly Button play;
 readonly DockPanel dock=new DockPanel();
 readonly Grid host=new Grid();
 CompanionGames games;
 SpokenText activeText;
 string lastReply;
 readonly TextBlock profile;
 readonly LocalRequest request=new LocalRequest();
 readonly List<object> history=new List<object>();
 bool busy;
 static Button Button(string title,string icon,Action action){
    var b=Theme.Button(Theme.Icon(icon,16,"#74464B"),title,Brushes.Transparent,7,action);
    b.Width=29;b.Height=30;return b;
 }
 internal Companion(Action close){
    CornerRadius=new CornerRadius(16);Background=Theme.Ink("#F7FFFDF9");BorderBrush=Theme.Ink("#DABFAF");BorderThickness=new Thickness(1);
    Padding=new Thickness(15,13,15,14);MaxWidth=455;MaxHeight=542;
    Child=host;host.Children.Add(dock);
    var bar=new DockPanel{Margin=new Thickness(0,0,0,9)};
    var x=Button("收起对话","close",close);x.Uid="silent";DockPanel.SetDock(x,Dock.Right);bar.Children.Add(x);
    clear=Button("新对话","plus",Reset);DockPanel.SetDock(clear,Dock.Right);bar.Children.Add(clear);
    voice=Button("朗读语言","audio",VoiceMenu);DockPanel.SetDock(voice,Dock.Right);bar.Children.Add(voice);
    listen=Button("重播","play",()=>{
       if(VoiceOutput.Playing){VoiceOutput.Stop();status.Text="已停止";}
       else if(history.Count==0&&lastReply==null){if(!VoiceOutput.Greet(true)&&Atmosphere.Quiet)SetVoiceStatus("当前已静音");}
       else VoiceOutput.Speak(lastReply,SetVoiceStatus,true);
    });DockPanel.SetDock(listen,Dock.Right);bar.Children.Add(listen);
    VoiceOutput.Change+=UpdateVoice;UpdateVoice();
    // Let WPF present the conversation before any model scan or process startup.
    // A quick close or a switch to the profile cancels the pending warmup.
    var warmup=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(210)};
    warmup.Tick+=(s,e)=>{
       warmup.Stop();
       if(!IsVisible)return;
       Profile();
       if(!busy&&(!VoiceOutput.Playing||VoiceOutput.Greeting))VoiceOutput.Warm();
    };
    IsVisibleChanged+=(s,e)=>{
       if(IsVisible)warmup.Start();
       else{warmup.Stop();VoiceOutput.Stop();}
    };
    var icon=Theme.Image("mark",24);icon.Margin=new Thickness(0,0,8,0);bar.Children.Add(icon);
    bar.Children.Add(Theme.Text("莉莉娅丝",17,"#683B45",true));DockPanel.SetDock(bar,Dock.Top);dock.Children.Add(bar);
    var select=new DockPanel{Margin=new Thickness(1,0,1,6)};
    status=Theme.Text("本地运行",12,"#837067");status.Margin=new Thickness(8,0,1,0);DockPanel.SetDock(status,Dock.Right);select.Children.Add(status);
    all=Theme.Button(Theme.Text("看全文",12,"#804451",true),"立即显示完整回复，继续播放语音",Theme.Ink("#F7E9E0"),6,()=>{
       if(activeText!=null)activeText.All();all.Visibility=Visibility.Collapsed;
    });
    all.Height=24;all.Width=56;all.Visibility=Visibility.Collapsed;DockPanel.SetDock(all,Dock.Right);select.Children.Add(all);
    profile=Theme.Text("Gemma 3  4B",12.5,"#77434E",true);profile.TextTrimming=TextTrimming.CharacterEllipsis;profile.Margin=new Thickness(3,1,0,1);select.Children.Add(profile);DockPanel.SetDock(select,Dock.Top);dock.Children.Add(select);
    var editor=new Border{CornerRadius=new CornerRadius(10),Background=Brushes.White,BorderBrush=Theme.Ink("#DBBFB3"),BorderThickness=new Thickness(1),Padding=new Thickness(8,6,6,6),Margin=new Thickness(0,6,0,0)};
    var row=new DockPanel();editor.Child=row;
    input=new TextBox{MaxLength=3500,MinHeight=31,MaxHeight=74,Padding=new Thickness(2),TextWrapping=TextWrapping.Wrap,BorderThickness=new Thickness(0),Background=Brushes.Transparent,AcceptsReturn=true,VerticalContentAlignment=VerticalAlignment.Center,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,FontSize=14,Foreground=Theme.Ink("#4B3035"),ToolTip="回车发送，Shift + 回车换行"};
    System.Windows.Automation.AutomationProperties.SetName(input,"输入问题");
    send=Theme.Button(Theme.Icon("arrow",18,"#FFFCF8"),"发送",Theme.Fade("#88404A","#B36460",35),9,()=>{if(busy)request.Cancel();else Ask();});
    send.Width=send.Height=34;DockPanel.SetDock(send,Dock.Right);row.Children.Add(send);
    var label=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
    label.Children.Add(Theme.Icon("games",18,"#854956"));
    var name=Theme.Text("小游戏",13,"#854956",true);name.Margin=new Thickness(5,0,0,0);label.Children.Add(name);
    play=Theme.Button(label,"和莉莉娅丝玩小游戏",Theme.Ink("#F6E9E1"),7,OpenGame);
    play.Width=81;play.Height=34;play.Margin=new Thickness(-2,0,7,0);row.Children.Add(play);
    var prompt=new Grid();
    var hint=Theme.Text("想问点什么？",14,"#9A817B");hint.IsHitTestVisible=false;hint.Margin=new Thickness(5,0,0,0);
    prompt.Children.Add(input);prompt.Children.Add(hint);row.Children.Add(prompt);
    input.TextChanged+=(s,e)=>{if(input.Text.Length>0)VoiceOutput.StopGreeting();hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;send.IsEnabled=busy||!String.IsNullOrWhiteSpace(input.Text);};
    input.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;if(!busy&&!e.IsRepeat)Ask();}};
    DockPanel.SetDock(editor,Dock.Bottom);dock.Children.Add(editor);
    scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=messages,Padding=new Thickness(0,3,4,4)};
    dock.Children.Add(scroll);
    Reset();send.IsEnabled=false;
 }
 internal Func<Grid> GameLayer;
 internal Action<Action> LayerPicker;
 internal bool ChoosingGame{get{return games!=null&&games.Choosing;}}
 internal bool PlayingGame{get{return games!=null&&(games.Choosing||games.Visibility==Visibility.Visible);}}
 internal bool GameKey(KeyEventArgs e){return ChoosingGame&&games.PickerKey(e);}
 internal void OpenGame(){
    if(busy||!IsVisible)return;
    VoiceOutput.Stop();
    if(games==null){
      games=new CompanionGames(()=>EndGame(),()=>GameLayer()??host,()=>{
         dock.Visibility=Visibility.Collapsed;games.Visibility=Visibility.Visible;
      }){Visibility=Visibility.Collapsed,LayerPicker=LayerPicker};
      host.Children.Add(games);
    }
    games.ShowPicker();
 }
 internal bool BackGame(){
    if(!PlayingGame)return false;
    if(games.Choosing)return EndGame();
    games.ShowPicker();Atmosphere.Returned();return true;
 }
 internal bool EndGame(){
    if(!PlayingGame)return false;
    games.HidePicker();
    games.Visibility=Visibility.Collapsed;dock.Visibility=Visibility.Visible;
    Atmosphere.Reveal(dock);Atmosphere.Returned();FocusInput();return true;
 }
 void Profile(){
    bool installed=LocalModels.CompanionModel!=null;
    profile.Text=installed?"Gemma 3  4B":"请在本地 AI 添加 Gemma 3 4B IT";
    profile.ToolTip="角色问答使用独立模型。本地 AI 的选择不会影响这里。";
 }
 static TextBox Bubble(bool mine){
    return new TextBox{TextWrapping=TextWrapping.Wrap,IsReadOnly=true,IsReadOnlyCaretVisible=false,Background=Theme.Ink(mine?"#F1E3DE":"#FBF3E9"),Foreground=Theme.Ink(mine?"#783E4F":"#493436"),FontSize=14,BorderThickness=new Thickness(0),Padding=new Thickness(1),HorizontalAlignment=HorizontalAlignment.Stretch};
 }
 void AddBubble(TextBox text,bool mine){
    var frame=new Border{CornerRadius=new CornerRadius(mine?12:3,12,mine?3:12,12),Background=text.Background,Margin=new Thickness(mine?22:0,4,mine?0:14,4),Padding=new Thickness(10,8,10,8),Child=text};
    messages.Children.Add(frame);
 }
 void SetVoiceStatus(string value){if(!busy){status.ToolTip=value;status.Text=value.Length>10?"语音未完成":value;}}
 void VoiceMenu(){BuildVoiceMenu().IsOpen=true;}
 ContextMenu BuildVoiceMenu(){
    var menu=new ContextMenu{PlacementTarget=voice,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
    Action<string,bool,bool> option=(text,english,on)=>{
      var item=new MenuItem{Header=text,IsChecked=VoiceOutput.Auto==on&&(!on||VoiceOutput.English==english),IsEnabled=!english||EnglishSpeech.Ready};
      item.Click+=(s,e)=>{VoiceOutput.Choose(english,on);SetVoiceStatus(on?(english?VoiceOutput.StyleName:"日语已开启"):"自动朗读已关闭");};
      menu.Items.Add(item);
    };
    option("日语  ·  原声",false,true);
    option("英语  ·  "+VoiceOutput.StyleName,true,true);
    option("关闭自动朗读",VoiceOutput.English,false);
    menu.Items.Add(new Separator());
    var preview=new MenuItem{Header="试听"+(VoiceOutput.English?VoiceOutput.StyleName:"日语原声"),IsEnabled=!busy};
    preview.Click+=(s,e)=>VoiceOutput.Speak(VoiceOutput.English?"Oh, you're back. Your coffee's still warm.":"おかえりなさい。さっきの続きから始めましょうか？",SetVoiceStatus,true);
    menu.Items.Add(preview);return menu;
 }
 void UpdateVoice(){
    voice.ToolTip="朗读语言 · "+VoiceOutput.Description+(VoiceOutput.Auto?"":" · 自动朗读已关闭");
    voice.Width=58;voice.Content=Theme.Text(VoiceOutput.Auto?VoiceOutput.Language+" ▾":"关闭 ▾",12,VoiceOutput.Auto?"#823F4B":"#937C7C",true);((TextBlock)voice.Content).HorizontalAlignment=HorizontalAlignment.Center;voice.Background=Theme.Ink(VoiceOutput.Auto?"#F5E1D6":"#F2EEEC");System.Windows.Automation.AutomationProperties.SetName(voice,(string)voice.ToolTip);
    listen.ToolTip=VoiceOutput.Playing?"停止朗读":"重播 · "+VoiceOutput.Description;
    System.Windows.Automation.AutomationProperties.SetName(listen,(string)listen.ToolTip);
    listen.Content=Theme.Icon(VoiceOutput.Playing?"close":"play",15,"#74464B");
    listen.IsEnabled=VoiceOutput.Playing||(!busy&&(history.Count==0||!String.IsNullOrEmpty(lastReply)));listen.Opacity=listen.IsEnabled?1:.45;
 }
 void Reset(){
   if(busy)return;
   VoiceOutput.Stop();activeText=null;all.Visibility=Visibility.Collapsed;lastReply=null;messages.Children.Clear();history.Clear();input.Clear();UpdateVoice();
   var greeting=Theme.Text("我在。想聊点什么？",16,"#855059",true);greeting.Margin=new Thickness(3,13,0,0);messages.Children.Add(greeting);
   var hint=Theme.Text("可以直接提问，也可以接着上文聊。",12.5,"#876C67");hint.Margin=new Thickness(3,7,1,0);hint.TextWrapping=TextWrapping.Wrap;messages.Children.Add(hint);
   status.Text="本地运行";
 }
 // The launcher and the pet share this conversation for the lifetime of the app.
 bool welcomed;
 internal void OpenChat(){
   FocusInput();
   if(welcomed)return;
   Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
      if(welcomed||!IsVisible)return;
      welcomed=true;
      if(!PlayingGame&&!busy&&history.Count==0&&input.Text.Length==0)VoiceOutput.Greet();
   }));
 }
 internal void FocusInput(){Dispatcher.BeginInvoke(new Action(()=>{
    if(!IsVisible)return;
    if(PlayingGame)games.FocusBoard();else input.Focus();
 }),DispatcherPriority.Input);}
 internal void Shutdown(){VoiceOutput.Stop();request.Cancel();}
 async void Ask(){await AskNow();}
 async Task AskNow(){
   string q=input.Text.Trim();if(busy||q.Length==0)return;
   if(history.Count==0)messages.Children.Clear();
   VoiceOutput.Stop();lastReply=null;busy=true;UpdateVoice();play.IsEnabled=clear.IsEnabled=false;input.Clear();send.IsEnabled=true;
   var mine=Bubble(true);mine.Text=q;AddBubble(mine,true);
   var reply=Bubble(false);reply.Text="正在思考…";AddBubble(reply,false);scroll.ScrollToEnd();
   send.Content=Theme.Icon("close",16,"#FFFFFF");send.ToolTip="停止";status.Text="生成中";
   bool speak=IsVisible&&VoiceOutput.Auto&&!Atmosphere.Quiet;
#if TEST
   speak=exerciseVoice;
#endif
   var follow=new SpokenText(reply,()=>{
      if(activeText!=null&&!activeText.Active)all.Visibility=Visibility.Collapsed;
      if(scroll.ScrollableHeight-scroll.VerticalOffset<60)scroll.ScrollToEnd();
   },s=>{status.Text=s.Length>10?"语音未完成":s;status.ToolTip=s;});
   activeText=follow;
   if(!speak)follow.All();
   try{
     var result=await request.Send(q,"ask",v=>{
        follow.Write(v);all.Visibility=follow.Active?Visibility.Visible:Visibility.Collapsed;
     },null,null,history.ToArray(),true,speak?(Action<LocalRequest.Reply>)(cue=>{
        follow.Cue(cue);if(!follow.Active)all.Visibility=Visibility.Collapsed;
     }):null);
#if TEST
     responseModel=result.model;
#endif
     lastReply=result.answer;follow.Write(lastReply);history.Add(new{question=q,answer=result.answer});if(history.Count>8)history.RemoveAt(0);
     if(!speak||!VoiceOutput.Playing)status.Text=result.limited?"达到上限":"本地运行";
   }catch(Exception e){follow.All();all.Visibility=Visibility.Collapsed;reply.Text=e.Message;status.Text="已停止";if(input.Text=="")input.Text=q;}
   finally{
     busy=false;play.IsEnabled=clear.IsEnabled=true;
     send.IsEnabled=!String.IsNullOrWhiteSpace(input.Text);send.ToolTip="发送";send.Content=Theme.Icon("arrow",18,"#FFFFFF");scroll.ScrollToEnd();
     UpdateVoice();
     if(IsVisible)FocusInput();
   }
 }
#if TEST
 bool exerciseVoice;
 internal void CheckGameLayer(Grid root){games.CheckLayer(root);}
 internal void CheckGames(string dir,string mode,Action escape,Grid surface=null){
    string original=input.Text;int n=history.Count;
    input.Text="还没写完的草稿";
    Action open=()=>{play.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));UpdateLayout();};
    open();
    if(!PlayingGame||!games.Choosing)throw new Exception("Game entry");
    games.CheckRound(host,dir,mode,surface);
    escape();UpdateLayout();
    if(!PlayingGame||!games.Choosing)throw new Exception("Escape skipped game cards");
    escape();UpdateLayout();
    if(!IsVisible||PlayingGame||!input.IsVisible||input.Text!="还没写完的草稿"||n!=history.Count)throw new Exception("Game lost draft or chat");
    open();games.CheckResume();
    var right=new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right){RoutedEvent=Mouse.PreviewMouseDownEvent};
    RaiseEvent(right);
    if(!right.Handled||!PlayingGame||!games.Choosing)throw new Exception("Right click skipped game cards");
    right=new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right){RoutedEvent=Mouse.PreviewMouseDownEvent};
    RaiseEvent(right);
    if(!right.Handled||PlayingGame||!IsVisible||!input.IsVisible)throw new Exception("Game right click return");
    input.Text=original;UpdateLayout();
    Console.WriteLine("PASS game entry, moves, tabs, win, legal replies, reset, resume, draft and return at "+mode);
 }
 internal async Task CheckTimer(){
    bool still=Atmosphere.Still;Atmosphere.Still=false;
    OpenGame();await games.CheckEntrance();games.StartTimerTest();EndGame();
    await Task.Delay(570);
    if(!games.WaitingForReply)throw new Exception("Hidden pet played a move");
    OpenGame();games.ContinueTimerTest();
    for(int i=0;i<40&&games.WaitingForReply;i++)await Task.Delay(35);
    games.CheckReply();await games.CheckRemarks();EndGame();Atmosphere.Still=still;
    Console.WriteLine("PASS hidden game suspended, resumed a single timed AI move");
 }
 string responseModel;
 internal TextBox Draft{get{return input;}}
 internal async Task CheckOpening(){
   bool muted=Atmosphere.Quiet,automatic=VoiceOutput.Auto,english=VoiceOutput.English;
   try{
     Atmosphere.Quiet=false;
     VoiceOutput.Choose(false,true);
     welcomed=false;OpenChat();
     var watch=System.Diagnostics.Stopwatch.StartNew();
     for(int i=0;i<100&&LipTrack.Value<.1;i++)await Task.Delay(20);
     if(!VoiceOutput.Greeting||LipTrack.Value<.1||history.Count!=0)throw new Exception("Japanese opening or mouth");
     Console.WriteLine("PASS Japanese opening first lip "+watch.ElapsedMilliseconds+" ms");
     input.Text="尚未发送";
     if(VoiceOutput.Playing||LipTrack.Value!=0)throw new Exception("Typing did not stop greeting");
     welcomed=false;OpenChat();await Task.Delay(90);
     if(VoiceOutput.Playing||input.Text!="尚未发送")throw new Exception("Opening interrupted a draft");
     input.Clear();VoiceOutput.Choose(false,false);welcomed=false;OpenChat();await Task.Delay(90);
     if(VoiceOutput.Playing)throw new Exception("Disabled auto voice greeted");
     VoiceOutput.Choose(true,true);Atmosphere.Quiet=true;welcomed=false;OpenChat();await Task.Delay(90);
     if(VoiceOutput.Playing)throw new Exception("Muted welcome");
     Atmosphere.Quiet=false;OpenChat();await Task.Delay(90);
     if(VoiceOutput.Playing)throw new Exception("Muted first visit deferred the greeting");
     welcomed=false;OpenChat();
     bool moving=false;
     for(int i=0;i<200;i++){
       await Task.Delay(20);moving|=LipTrack.Value>.1;
       if(moving&&!VoiceOutput.Playing)break;
     }
     if(!moving||VoiceOutput.Playing||LipTrack.Value!=0||history.Count!=0)throw new Exception("Opening end or history");
     OpenChat();await Task.Delay(100);
     if(VoiceOutput.Playing)throw new Exception("Double greeting on rapid reopen");
     await Task.Delay(1350);OpenChat();await Task.Delay(95);
     if(VoiceOutput.Playing)throw new Exception("Welcome repeated after reopening");
     Console.WriteLine("PASS one automatic welcome per session, including delayed reopen");
     listen.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
     if(!VoiceOutput.Greeting)throw new Exception("Opening replay");
     listen.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
     if(VoiceOutput.Playing||LipTrack.Value!=0)throw new Exception("Opening stop");
     Console.WriteLine("PASS "+VoiceOutput.Language+" welcome, muted, auto-off, typing, draft, replay and stop");
   }finally{
     VoiceOutput.Choose(english,automatic);Atmosphere.Quiet=muted;
   }
 }
 internal async Task Check(){
   var preferred=LocalModels.Selected;
   var tiny=Path.Combine(Engine.Root,"runtime","models","Qwen3-0.6B-Q8_0.gguf");
   if(!File.Exists(tiny))throw new FileNotFoundException("Cross-model test needs Qwen3 0.6B",tiny);
   LocalModels.Choose(tiny,false);
   try{
     if(LocalModels.Selected!=tiny)throw new Exception("Test model not selected");
     if(LocalModels.CompanionReady(tiny)||LocalModels.CompanionModel==null)throw new Exception("Character model eligibility");
     input.Text="在角色工作室里，按什么键进入运行？只写键名。";await AskNow();
     if(responseModel==null||!responseModel.Contains("Gemma")||responseModel==Path.GetFileNameWithoutExtension(tiny))throw new Exception("Wrong model "+responseModel);
     if(lastReply==null||!lastReply.Contains("F5"))throw new Exception("Run shortcut "+lastReply);
     input.Text="那退出运行回到编辑呢？只写键名。";await AskNow();
     if(lastReply==null||lastReply.IndexOf("Esc",StringComparison.OrdinalIgnoreCase)<0)throw new Exception("Studio shortcut "+lastReply);
     if(LocalModels.Selected!=tiny||responseModel.Replace(" ","")!="Gemma34B")throw new Exception("Role preference leaked "+responseModel);
     Console.WriteLine("PASS selected "+Path.GetFileName(LocalModels.Selected)+", replied "+responseModel+" with F5 and Esc");
   }finally{LocalModels.Choose(preferred,false);}
   if(history.Count!=2)throw new Exception("Chat failed: "+status.Text);
   input.Text="莉莉娅丝，现在几点了？";var begin=DateTime.Now;await AskNow();
   if(responseModel!="本机时钟"||(!lastReply.Contains(begin.ToString("HH:mm"))&&!lastReply.Contains(DateTime.Now.ToString("HH:mm"))))throw new Exception("Stale clock "+lastReply);
   Console.WriteLine("PASS character live clock and independent model "+LocalModels.CompanionModel);
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--speech")>=0)await CheckSpeech();
 }
 async Task CheckSpeech(){
   VoiceOutput.Choose(false,true);Reset();exerciseVoice=true;
   input.Text="请只回复以下日文原句，不要翻译：おかえり。今日もお疲れさまでした。";
   await AskNow();
   var track=activeText;
   if(lastReply==null||!lastReply.Contains("おかえり"))throw new Exception("Speech reply: "+lastReply);
   bool moving=false,partial=false;
   for(int i=0;i<900&&VoiceOutput.Playing;i++){
     moving|=LipTrack.Value>.1;
     partial|=track.Started&&track.VisibleText.Length>0&&track.VisibleText.Length<lastReply.Length;
     await Task.Delay(24);
   }
   if(!moving||!partial||VoiceOutput.Playing||track.VisibleText!=lastReply||all.IsVisible)
      throw new Exception("Caption mismatch: "+moving+" / "+partial+" / "+status.Text+" / "+track.VisibleText);
   Console.WriteLine("PASS playback clock, mouth, progressive text and final answer");
   input.Text="请用两句中文告诉我如何打开桌宠模式和返回工作台。";await AskNow();
   if(lastReply==null||!VoiceOutput.Playing)throw new Exception("No audio in progress");
   all.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   if(!VoiceOutput.Playing||activeText.VisibleText!=lastReply)throw new Exception("Full text");
   VoiceOutput.Stop();
   if(VoiceOutput.Playing||LipTrack.Value!=0||activeText.VisibleText!=lastReply)throw new Exception("Cancel speech");
   exerciseVoice=false;input.Text="在角色工作室按什么键进入运行？只写键名。";await AskNow();
   if(lastReply==null||!lastReply.Contains("F5"))throw new Exception("Next question failed: "+lastReply);
   Console.WriteLine("PASS read all, interrupt and ask again");
   if(EnglishSpeech.Ready){
     Reset();
     Action<int> choose=i=>((MenuItem)BuildVoiceMenu().Items[i]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
     choose(1);exerciseVoice=true;
     if(!VoiceOutput.English||!VoiceOutput.Auto||BuildVoiceMenu().Items.Count!=5||
        !((MenuItem)BuildVoiceMenu().Items[1]).IsChecked)throw new Exception("English voice");
     EnglishSpeech.CheckGreeting();
     input.Text="Hello";await AskNow();
     bool greetingLip=false;
     for(int i=0;i<1100&&VoiceOutput.Playing;i++){
       greetingLip|=LipTrack.Value>.1;await Task.Delay(25);
     }
     if(!greetingLip||VoiceOutput.Playing||String.IsNullOrWhiteSpace(lastReply)||activeText.VisibleText!=lastReply)
        throw new Exception("Hello reply or narration missing");
     Console.WriteLine("PASS Hello -> spoken English with matching visible caption");
     Reset();
     input.Text="请原样回复这句中文，不要翻译：欢迎回来，我们继续上次的工作吧。";await AskNow();
     bool englishLip=false;
     for(int i=0;i<1200&&VoiceOutput.Playing;i++){
       englishLip|=LipTrack.Value>.1;await Task.Delay(25);
     }
     if(!englishLip||VoiceOutput.Playing||activeText.VisibleText!=lastReply||!lastReply.Contains("欢迎"))throw new Exception("English caption "+status.Text+" / "+lastReply);
     choose(4);
     for(int i=0;i<1250&&LipTrack.Value<.1&&VoiceOutput.Playing;i++)await Task.Delay(24);
     if(LipTrack.Value<.1)throw new Exception("English replay");
     choose(0);
     if(VoiceOutput.Playing||VoiceOutput.English||LipTrack.Value!=0)throw new Exception("English stop");
     Console.WriteLine("PASS single English voice, original captions, preview, lip sync and switch to Japanese");
     exerciseVoice=false;
   }
 }
#endif
}
