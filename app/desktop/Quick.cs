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
internal partial class Quick:Window {
 internal static int StepKey(Key key){
    if(key==Key.W||key==Key.Up)return -1;
    if(key==Key.S||key==Key.Down)return 1;
    return 0;
 }
 internal static bool Editing(IInputElement focus){
    var c=focus as FrameworkElement;
    if(c!=null&&!c.IsVisible)return false;
    for(;c!=null;c=VisualTreeHelper.GetParent(c) as FrameworkElement)
       if(c is TextBoxBase||c is PasswordBox||c is ComboBox||c is Slider||c is ListBox||c is ScrollBar||c is TreeView)return true;
    return false;
 }
 bool MenuKey(KeyEventArgs e){
    if(Keyboard.Modifiers!=ModifierKeys.None||pad.OptionsOpen||pad.Talking)return false;
    var key=e.Key;
    int step=StepKey(key);
    bool enter=key==Key.Enter;
    int side=(key==Key.Left||key==Key.A)?-1:(key==Key.Right||key==Key.D)?1:0;
    if(step==0&&!enter&&side==0)return false;
    var focus=Keyboard.FocusedElement;
    if(Editing(focus)){
       if(page=="all"&&catalog.InSearch&&(key==Key.Down||key==Key.Up))
          return catalog.MoveChoice(step,0);
       return false;
    }
    if(page=="all"){
       if(enter)return catalog.Confirm(e.IsRepeat);
       return catalog.MoveChoice(step,side);
    }
    if(page=="home"&&side==0&&pad.EmptyKeys(step,enter,e.IsRepeat))return true;
    if(page=="tools"&&step!=0)return tools.MoveTab(step);
    if(page=="ai"&&!enter)return ai.MoveTab(step!=0?step:side);
    return false;
 }
 internal bool NeedsHome{get{return history.Count>0&&history.Peek()!="home";}}
 internal readonly Pad pad;
 internal const int W=1024,H=672;
 const string Caption="莉莉娅丝 · DevKit";
 Catalog catalog;
 GameLibrary games;
 PaintPage paint;
 void TogglePaint(){
   if(page=="paint"&&!paint.CanTransfer)return;
   if(page=="paint")Back();else Navigate("paint",null);
 }
 AiPage ai;
 Desk tools;
 Studio studio;
 string page="home";
 readonly Stack<string> history=new Stack<string>();
 internal void ActivateRoute(string key,string file,bool restore){
   if(exitLayer!=null&&key!=null)DismissExit(false);
   if(key=="--pet"){EnterPet();return;}
   if(pet!=null)LeavePet();
   if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
   if(restore){Activate();}
   if(key=="--ai")Navigate("ai",null);
   else if(key=="--studio")Navigate("studio",file);
   else if(key=="--games")Navigate("games",null);
   else if(key=="--all")Navigate("all",null);
 }
 void Back(){
   if(receivingPaint||paint!=null&&paint.Busy)return;
   if(page=="studio"&&studio!=null&&studio.InRun){studio.ExitRun();Atmosphere.Returned();return;}
   if(studio!=null&&studio.Busy)return;
   string old=page;
   ShowPage(history.Count==0?"home":history.Pop(),null,false);
   if(old!=page)Atmosphere.Returned();
 }
 void Navigate(string key,string file){
   if(key=="back"){Back();return;}
   ShowPage(key,file,true);
 }
 void ShowPage(string key,string file,bool push,bool artwork=false){
   if(!artwork&&(receivingPaint||paint!=null&&paint.Busy))return;
   try{
     if(studio!=null&&studio.Busy)return;

     if(key=="pet"){EnterPet();return;}
     if(key=="browse"){pad.Browse();return;}
     if(key=="health"||key=="guide"||key=="folder"){Desk.Utility(key);return;}
     FrameworkElement next=null;
     bool rig=key=="studio"||key=="mesh"||key=="bones"||key=="animate";
     string target=rig?"studio":key;
     if(key=="all"){
       if(catalog==null)catalog=new Catalog(Navigate);
       if(page!="all")catalog.Prepare(push);
       next=catalog;
     }
     else if(key=="paint"){if(paint==null)paint=new PaintPage(this);next=paint;}
     else if(key=="games"){if(games==null)games=new GameLibrary();next=games;}
     else if(key=="ai"){if(ai==null)ai=new AiPage();next=ai;}
     else if(rig){EnsureStudio();next=studio.Root;}
     else if(key!="home"){
       if(tools==null)tools=new Desk(Navigate);
       if(key=="tools")key=tools.Active;
       if(tools.Busy&&tools.Active!=key){MessageBox.Show(this,"当前工具还在处理任务，请稍后再切换。","DevKit");return;}
       // A tool id selects content inside Desk. Only the enclosing page
       // belongs in the navigation history, including when opening files.
       target="tools";
       if(page==target){tools.Route(key,file);return;}
       next=tools.Root;
     }
     if(tools!=null&&next!=tools.Root)tools.Suspend();
     if(target=="home")history.Clear();
     else if(push&&page!=target){
        // Re-entering the tools through the catalog makes it the new
        // parent. Discard the stale tools -> catalog edge to avoid a loop.
        if(target=="tools"&&page=="all"&&history.Count>0&&history.Peek()=="tools")history.Pop();
        if(history.Count>0&&history.Peek()==target)history.Pop();
        else history.Push(page);
     }
     // Pages share the current viewport. Only explicit user resizing changes it.
     page=target;
     pad.SwitchPage(next,page,Back);
     if(next!=null)pad.Root.UpdateLayout();
     if(rig&&!receivingPaint)studio.OpenPage(key,file);
     else if(key=="ai"&&!String.IsNullOrEmpty(file))ai.ImportFile(file);
     else if(tools!=null&&next==tools.Root)tools.Route(key,file);
     Explain(null);
     Title=key=="home"?Caption+" 快捷面板":Caption+" · "+(key=="all"?"全部工具":key=="paint"?"绘画":key=="games"?"游戏库":key=="ai"?"本地 AI":rig?"角色工作室":"工具");
   }catch(Exception ex){
#if TEST
     throw new InvalidOperationException("Unable to open "+key,ex);
#else
     MessageBox.Show(this,ex.GetBaseException().Message,Caption);
#endif
   }
 }
 void InstallGrips(){
   for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++){
    if(i==0&&j==0)continue;
    int dx=i,dy=j;
    var t=new Thumb{Focusable=false,Width=i==0?double.NaN:6,Height=j==0?double.NaN:6,HorizontalAlignment=i<0?HorizontalAlignment.Left:i>0?HorizontalAlignment.Right:HorizontalAlignment.Stretch,VerticalAlignment=j<0?VerticalAlignment.Top:j>0?VerticalAlignment.Bottom:VerticalAlignment.Stretch,Cursor=i==0?Cursors.SizeNS:j==0?Cursors.SizeWE:i==j?Cursors.SizeNWSE:Cursors.SizeNESW,Margin=new Thickness(i==0?7:0,j==0?7:0,i==0?7:0,j==0?7:0)};
    t.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate TargetType='Thumb' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><Border Background='Transparent'/></ControlTemplate>");
    t.DragDelta+=(sender,e)=>{
      if(WindowState!=WindowState.Normal)return;
      double oldW=ActualWidth,oldH=ActualHeight;
      double w=Math.Max(MinWidth,Math.Min(MaxWidth,oldW+dx*e.HorizontalChange)),h=Math.Max(MinHeight,Math.Min(MaxHeight,oldH+dy*e.VerticalChange));
      if(dx<0)Left+=oldW-w;if(dy<0)Top+=oldH-h;
      if(dx!=0)Width=w;if(dy!=0)Height=h;
    };
    t.DragCompleted+=(sender,e)=>{if(WindowState!=WindowState.Normal||e.Canceled)return;try{File.WriteAllLines(Path.Combine(Engine.Root,"quick-size.txt"),new[]{((int)ActualWidth).ToString(),((int)ActualHeight).ToString()});}catch(IOException){}catch(UnauthorizedAccessException){}};
    Panel.SetZIndex(t,105);pad.Root.Children.Add(t);
   }
 }
 internal Quick(){
    Night.Initialize(this);
    Resources[SystemParameters.FocusVisualStyleKey]=Theme.FocusTint;
    Title=Caption+" 快捷面板";
    var wa=SystemParameters.WorkArea;
    MinWidth=Math.Min(776,wa.Width);MinHeight=Math.Min(585,wa.Height);
    Width=Math.Min(W,wa.Width);Height=Math.Min(H,wa.Height);
    try{
      var file=Path.Combine(Engine.Root,"quick-size.txt");
      if(File.Exists(file)){
        var dims=File.ReadAllLines(file);int w,h;
        if(dims.Length==2&&int.TryParse(dims[0],out w)&&int.TryParse(dims[1],out h)&&w>=MinWidth&&h>=MinHeight){
          Width=Math.Min(wa.Width,w);Height=Math.Min(wa.Height,h);
        }
      }
    }catch(IOException){}catch(UnauthorizedAccessException){}
    WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=false;Background=Brushes.White;
    SizeToContent=SizeToContent.Manual;
    WindowStartupLocation=WindowStartupLocation.CenterScreen;
    pad=new Pad(true,Navigate,this);Content=pad.Root;InstallGrips();SetupBounds();
    Closed+=(s,e)=>DisposePet();
    PreviewKeyDown+=(s,e)=>{
      if(e.Handled)return;
      if(exitLayer!=null){ExitKey(e);return;}
      if(pad.ChoosingGame){e.Handled=pad.GameKey(e);return;}
      if(pad.MusicKey(e)){e.Handled=true;return;}
      if(e.Key==Key.Escape&&e.IsRepeat){e.Handled=true;return;}
      if(!pad.OptionsOpen&&petWait==null&&pet==null){
        if(page=="studio"&&e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control&&!(e.OriginalSource is TextBoxBase)){
          if(!e.IsRepeat)EditArtwork();e.Handled=true;return;
        }
        if(page=="all"&&e.Key==Key.Tab&&Keyboard.Modifiers==ModifierKeys.Control){
          if(!e.IsRepeat)catalog.ToggleMode();e.Handled=true;return;
        }
        if(e.Key==Key.P&&Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)){
          if(!e.IsRepeat)TogglePaint();e.Handled=true;return;
        }
        if(e.Key==Key.F8&&(page=="studio"||page=="paint")){
          if(!e.IsRepeat){if(page=="studio")studio.ToggleStudioDock();else paint.TogglePaintDock();}
          e.Handled=true;return;
        }
        if(page=="paint"&&paint.KeyDownForCanvas(e)){e.Handled=true;return;}
      }
      if(petWait!=null&&e.Key==Key.Escape){LeavePet();e.Handled=true;return;}
      if(Keyboard.Modifiers==ModifierKeys.None&&!pad.OptionsOpen){
        if(e.Key==Key.Tab&&(page=="all"||page=="home"&&!pad.ProfileOpen&&!pad.PlayingGame&&!Editing(Keyboard.FocusedElement))&&!(Keyboard.FocusedElement is ComboBox&&((ComboBox)Keyboard.FocusedElement).IsDropDownOpen)){
          if(!e.IsRepeat){if(page=="all")Back();else Navigate("all",null);}e.Handled=true;return;
        }
        if(e.Key==Key.B&&page=="studio"&&studio!=null&&studio.InRun){if(!e.IsRepeat)studio.BlinkNow();e.Handled=true;return;}
      }
      if(e.Key==Key.F1||e.Key==Key.Escape&&guiding){if(!e.IsRepeat)ToggleHelp();e.Handled=true;return;}
      if(e.Key==Key.Escape&&page=="home"&&pad.Talking&&(e.IsRepeat||pad.ChatBack())){e.Handled=true;return;}
      if(e.Key==Key.F5&&page=="studio"&&studio!=null){if(!e.IsRepeat)studio.ToggleRun();e.Handled=true;return;}
      if(e.Key==Key.Escape&&page=="studio"&&studio!=null&&studio.CancelAction()){Atmosphere.Returned();e.Handled=true;return;}
      if(page=="games"&&games.Handle(e)){e.Handled=true;return;}
      if(MenuKey(e)){e.Handled=true;return;}
      if(e.Key==Key.F11||e.Key==Key.Escape&&FullScreen){if(!e.IsRepeat)ToggleFull();e.Handled=true;return;}
      if(e.Key==Key.K&&Keyboard.Modifiers==ModifierKeys.Control){
        Navigate("all",null);if(page=="all")catalog.FocusFilter();e.Handled=true;
      }else if(e.Key==Key.Escape||e.Key==Key.System&&e.SystemKey==Key.Left&&Keyboard.Modifiers==ModifierKeys.Alt){
        if(Keyboard.FocusedElement is ComboBox&&((ComboBox)Keyboard.FocusedElement).IsDropDownOpen)return;
        if(page=="home"&&pad.Talking){
          if(!pad.ChatBack()){pad.CloseChat();Atmosphere.Returned();}
          e.Handled=true;return;
        }
        if(page=="all"&&e.Key==Key.Escape&&catalog.ClearFilter()){e.Handled=true;return;}
        if(page!="home")Back();else if(e.Key==Key.Escape)AskExit();e.Handled=true;
      }
    };
    Closing+=(s,e)=>{if(tools!=null&&tools.Busy){e.Cancel=true;StudioPrompt.Busy(this);}};
    Closing+=(s,e)=>{if(!e.Cancel&&paint!=null&&!paint.MayDiscard())e.Cancel=true;};
    Closed+=(s,e)=>{if(ai!=null)ai.Shutdown();};
 }
#if TEST
 internal async System.Threading.Tasks.Task VerifyLayout(string dir){
   // Keep the real WPF window invisible during startup and resize tests.
   ShowInTaskbar=false;ShowActivated=false;Opacity=0;Atmosphere.Still=true;Show();
   await System.Threading.Tasks.Task.Delay(150);
   var monitor=System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle);
   var screen=monitor.WorkingArea;
   var midpoint=PointToScreen(new Point(ActualWidth/2,ActualHeight/2));
   double err=Math.Max(Math.Abs(midpoint.X-(screen.Left+screen.Width*.5)),Math.Abs(midpoint.Y-(screen.Top+screen.Height*.5)));
   Console.WriteLine("Startup centre "+midpoint+" work area "+screen+" error px "+err);
   if(err>1.5)throw new Exception("Window is not centred");
   Rect restore=Rect.Empty;
   foreach(var mode in new[]{"saved","small","max","restored","full","exit"}){
     if(mode=="saved"||mode=="small"){
       pad.CheckSky();
       if(pad.SkyMoving||Night.On!=(mode=="saved"))throw new Exception("Night mode toggle");
     }
     if(mode=="small"){Width=MinWidth;Height=MinHeight;Left+=27;Top+=19;}
     if(mode=="max"||mode=="restored")Expand();
     if(mode=="full"||mode=="exit")ToggleFull();
     await System.Threading.Tasks.Task.Delay(75);UpdateLayout();
     pad.CheckDial();
     var before=new Rect(Left,Top,ActualWidth,ActualHeight);
     if(mode=="small")restore=before;
     if((mode=="restored"||mode=="exit")&&before!=restore)throw new Exception("Restore mismatch "+before+" expected "+restore);
     if(mode=="max"||mode=="full"){
       var bounds=mode=="max"?screen:monitor.Bounds;
       Point first=pad.Root.PointToScreen(new Point(0,0)),last=pad.Root.PointToScreen(new Point(pad.Root.ActualWidth,pad.Root.ActualHeight));
       Console.WriteLine(mode+" actual pixels "+first+" to "+last+" expected "+bounds);
       if(WindowState!=WindowState.Maximized||Math.Abs(first.X-bounds.Left)>.55||Math.Abs(first.Y-bounds.Top)>.55||Math.Abs(last.X-bounds.Right)>.55||Math.Abs(last.Y-bounds.Bottom)>.55)throw new Exception("Viewport does not cover screen");
       Desk.Snapshot(pad.Root,dir,mode+"-home");
     }

     if(mode=="saved"||mode=="small"||mode=="max"||mode=="full")pad.CheckProfile(dir,mode,()=>SendKey(Key.Escape));
     pad.CheckPlayerBounds(dir,mode,false);
     var min=new Size(MinWidth,MinHeight);
     var header=pad.Root.PointToScreen(new Point(27,24));
     int routes=0;
     foreach(string key in new[]{"all","games","back","ai","back","assets","motion","project","media","backup","web","bones","mesh","all","studio","home"}){
       bool first=key=="bones"&&studio==null;
       var watch=System.Diagnostics.Stopwatch.StartNew();
       Navigate(key,null);
       // Opening the project and presenting its first GPU frame are separate tasks.
       while(studio!=null&&(studio.Busy||key=="bones"&&!studio.Ready)&&watch.ElapsedMilliseconds<12000)
          await System.Threading.Tasks.Task.Delay(30);
       if(key=="games")pad.CheckPlayerBounds(dir,mode,true);
       if(first)Console.WriteLine("Studio first frame "+watch.ElapsedMilliseconds+" ms");
       if(studio!=null&&studio.Busy)throw new Exception("Studio still loading after "+watch.ElapsedMilliseconds+" ms");
       await System.Threading.Tasks.Task.Delay(40);UpdateLayout();
       if(new Rect(Left,Top,ActualWidth,ActualHeight)!=before||new Size(MinWidth,MinHeight)!=min||pad.Root.PointToScreen(new Point(27,24))!=header)
          throw new Exception("Window moved during "+key);
       if(key=="all")catalog.Verify();
       if(key=="games")await games.CheckLayout(dir,mode);
       if(key=="bones"&&!studio.Ready)throw new Exception("Missing editor");
       if(mode=="small"||mode=="saved"){
          if(new[]{"ai","motion","bones","all","home","assets"}.Contains(key))Desk.Snapshot(pad.Root,dir,mode+"-"+key);
       }
       routes++;
     }
     Console.WriteLine("PASS "+mode+" "+before+" unchanged across "+routes+" routes");
   }
   Expand();ToggleFull();ToggleFull();
   await System.Threading.Tasks.Task.Delay(90);
   if(WindowState!=WindowState.Maximized||FullScreen||Math.Abs(pad.Root.PointToScreen(new Point(0,pad.Root.ActualHeight)).Y-screen.Bottom)>.55)throw new Exception("Max after full");
   Expand();
   Close();
 }

 internal async System.Threading.Tasks.Task Probe(string dir){
   bool priorStill=Atmosphere.Still;Atmosphere.Still=false;
   Wheel.CheckNative=true;ShowInTaskbar=false;ShowActivated=false;WindowStartupLocation=WindowStartupLocation.Manual;Left=-4600;Top=-2600;Show();
   for(int i=0;i<80&&pad.portrait.Frames==0;i++)await System.Threading.Tasks.Task.Delay(100);
   if(pad.portrait.Frames==0)throw new Exception("portrait failed");
   Console.WriteLine("Device "+pad.portrait.Device);
   var background=Background;
   int priorFrames=pad.portrait.Frames,priorBridges=pad.portrait.Bridges;
   pad.CheckSky();await System.Threading.Tasks.Task.Delay(350);
   if(!pad.SkyMoving||pad.scenery.skyPhase.Amount!=1)throw new Exception("Missing moon transition");
   pad.CheckAperture();Desk.Snapshot(pad.Root,dir,"to-night-sun");
   await System.Threading.Tasks.Task.Delay(700);
   if(pad.SkyMoving||pad.scenery.skyArt==null||pad.portrait.Frames==priorFrames||pad.portrait.Bridges!=priorBridges)throw new Exception("Sky interrupted portrait");
   if(Background==background||pad.wheel.Composed)throw new Exception("Dark theme not applied");
   Desk.Snapshot(pad.Root,dir,"night-home");
   pad.CheckSky();await System.Threading.Tasks.Task.Delay(350);
   if(pad.scenery.skyPhase.Amount!=0)throw new Exception("Missing sun transition");
   pad.CheckAperture();Desk.Snapshot(pad.Root,dir,"to-day-moon");
   var active=pad.SkyInstance;
   double worst=0;
   for(int i=0;i<10;i++){
     var watch=System.Diagnostics.Stopwatch.StartNew();
     pad.CheckSky();
     worst=Math.Max(worst,watch.Elapsed.TotalMilliseconds);
     if(pad.SkyInstance!=active)throw new Exception("Rebuilt sky on rapid clicks");
     await System.Threading.Tasks.Task.Delay(39);
   }
   Console.WriteLine("PASS ten reversals reused one transition, slowest handler "+worst.ToString("0.0")+" ms");
   await System.Threading.Tasks.Task.Delay(1110);
   if(pad.SkyMoving||pad.scenery.skyArt==null||pad.scenery.skyPhase.Amount>.001)throw new Exception("Stale sky after reversal");
   Console.WriteLine("PASS sun rays, crescent aperture, four corners, live portrait and rapid reversal");
   if(Background!=background)throw new Exception("Theme did not restore original brush");
   Console.WriteLine("PASS night theme and light restoration");
   pad.CheckPopup(dir);Atmosphere.CheckFeedback(pad.TestBackground,()=>{Navigate("all",null);SendKey(Key.Escape);});
   await CheckExit(dir);
   pad.record.Playing(true);
   double spinning=pad.record.Phase;
   await System.Threading.Tasks.Task.Delay(250);
   if(pad.record.Phase==spinning)throw new Exception("Record not rotating");
   pad.record.Playing(false);
   await System.Threading.Tasks.Task.Delay(100);spinning=pad.record.Phase;
   await System.Threading.Tasks.Task.Delay(150);
   if(pad.record.Phase!=spinning)throw new Exception("Record still moving when paused");
   pad.record.Playing(Atmosphere.MusicOn&&!Atmosphere.Quiet&&Atmosphere.MusicError==null);
   Console.WriteLine("PASS record spins with playback and stops on pause");
   Atmosphere.Still=false;pad.scenery.Motion();pad.bandArt.Motion();
   double dial=pad.scenery.Phase,light=pad.bandArt.Phase;
   Desk.Snapshot(pad.Root,dir,"moving-a");
   await System.Threading.Tasks.Task.Delay(650);
   if(dial==pad.scenery.Phase||light==pad.bandArt.Phase)throw new Exception("Home dial or sheen stopped");
   Desk.Snapshot(pad.Root,dir,"moving-b");
   Atmosphere.Still=true;pad.scenery.Motion();pad.bandArt.Motion();
   await System.Threading.Tasks.Task.Delay(100);dial=pad.scenery.Phase;light=pad.bandArt.Phase;
   await System.Threading.Tasks.Task.Delay(170);
   if(dial!=pad.scenery.Phase||light!=pad.bandArt.Phase)throw new Exception("Pause ignored by home artwork");
   Atmosphere.Still=false;pad.scenery.Motion();pad.bandArt.Motion();
   Console.WriteLine("PASS home dial rotation, header sweep, pause and resume");
   var timer=System.Diagnostics.Stopwatch.StartNew();
   for(int i=0;i<4;i++){pad.wheel.Turn(1);await System.Threading.Tasks.Task.Delay(380);pad.wheel.Verify();}
   Console.WriteLine("inactive animation delivered "+pad.portrait.Frames+" frames in "+timer.ElapsedMilliseconds+"ms");
   if(pad.portrait.Frames<10)throw new Exception("frame timer");
   SendKey(Key.Tab);await System.Threading.Tasks.Task.Delay(320);catalog.Verify();
   await catalog.CheckCommands(dir,pad.Root);
   if(!pad.portrait.HasCover)throw new Exception("Menu reverted to poster");
   SendKey(Key.Tab);await System.Threading.Tasks.Task.Delay(200);if(page!="home")throw new Exception("Tab return");
   SendKey(Key.Tab);await System.Threading.Tasks.Task.Delay(230);Console.WriteLine("PASS Tab, frozen live frame and restore");
   int at=pad.portrait.Frames;
   Navigate("ai",null);await System.Threading.Tasks.Task.Delay(400);Desk.Snapshot(pad.Root,dir,"page-ai");
   Back();Navigate("assets",null);await System.Threading.Tasks.Task.Delay(450);Desk.Snapshot(pad.Root,dir,"page-assets");
   Back();Navigate("bones",null);await System.Threading.Tasks.Task.Delay(150);
   for(int i=0;i<100&&studio.Busy;i++)await System.Threading.Tasks.Task.Delay(100);
   await System.Threading.Tasks.Task.Delay(600);Desk.Snapshot(pad.Root,dir,"page-rig");
   if(studio.Busy||!studio.Ready||at!=pad.portrait.Frames)throw new Exception("page visibility");
   SendKey(Key.F1);
   foreach(var name in new[]{"Plus","Minus","ZoomValue","Focus","PartScroll","Targets"}){
     Explain(studio.Root.FindName(name) as DependencyObject);
     if(guideText.Text!=tips[name=="Plus"||name=="Minus"||name=="ZoomValue"?"ZoomBar":name])throw new Exception("Missing studio help for "+name);
   }
   SendKey(Key.Escape);
   if(guiding||page!="studio")throw new Exception("Help closed editor");
   Console.WriteLine("PASS contextual zoom, part and binding help");
   SendKey(Key.F5);await System.Threading.Tasks.Task.Delay(500);
   if(!studio.InRun||page!="studio")throw new Exception("F5 did not open run");
   SendKey(Key.Escape);if(studio.InRun||page!="studio")throw new Exception("Esc did not restore editor");
   await studio.CheckRunCanvas();
   Back();if(page!="all")throw new Exception("back from editor");Navigate("studio",null);
   if(!studio.Ready||Application.Current.Windows.Count!=1)throw new Exception("studio window");
   Back();Back();await System.Threading.Tasks.Task.Delay(650);
   if(page!="home"||pad.portrait.Frames==at)throw new Exception("return to launcher");
   await Atmosphere.CheckMusic();
   await pad.CheckPlayer(dir,()=>SendKey(Key.Escape));
   await pad.CheckLivePicker(dir,()=>SendKey(Key.Escape));
   Night.Toggle(this);
   await pad.CheckLiveProfile(dir);
   Night.Toggle(this);
   CheckHelp();
   Navigate("all",null);catalog.EditPins();catalog.ClickCard("games");
   if(!Pins.Has("games"))throw new Exception("Cannot pin games");
   catalog.EditPins();catalog.ClickCard("games");
   if(page!="games"||!games.IsVisible)throw new Exception("Games route");
   SendKey(Key.Tab,false); // Allow normal WPF focus traversal.
   if(page!="games")throw new Exception("Tab escaped game library");
   Console.WriteLine("PASS Tab stays in game library");
   await games.CheckLayout(dir,"probe");
   await games.CheckWatch(dir);
   SendKey(Key.F5);await games.CheckLayout(dir,"refresh");
   SendKey(Key.Escape);if(page!="all")throw new Exception("Games back");
   catalog.EditPins();catalog.ClickCard("games");Navigate("home",null);
   VerifyUtilityNavigation();
   VerifyKeyInput();
   Navigate("home",null);
   if(Environment.GetCommandLineArgs().Contains("--conversation"))await CheckPersonal(dir);
   Console.WriteLine("PASS single window, suspended portrait, editor and utility navigation");Close();
   Atmosphere.Still=priorStill;
 }
 internal async System.Threading.Tasks.Task CheckPersonal(string dir){
    foreach(string k in Pins.Keys)Pins.Toggle(k);
    Navigate("home",null);await System.Threading.Tasks.Task.Delay(180);pad.Root.UpdateLayout();
    if(!pad.EmptyHome)throw new Exception("Expected clean launcher");
    SendKey(Key.Tab);await System.Threading.Tasks.Task.Delay(360);catalog.EditPins();
    foreach(var k in new[]{"studio","ai","media"})catalog.ClickCard(k);
    pad.ClickNav("返回");await System.Threading.Tasks.Task.Delay(240);pad.Root.UpdateLayout();pad.wheel.Verify();
    if(Pins.Keys.Length!=3||pad.EmptyHome)throw new Exception("Adding shortcuts");
    Night.Toggle(this);await System.Threading.Tasks.Task.Delay(990);
    Desk.Snapshot(pad.Root,dir,"night-pins");Night.Toggle(this);
    Navigate("all",null);await System.Threading.Tasks.Task.Delay(360);pad.Root.UpdateLayout();Desk.Snapshot(pad.Root,dir,"sheet");
    catalog.EditPins();foreach(var k in Pins.Keys)catalog.ClickCard(k);
    pad.ClickNav("返回");await System.Threading.Tasks.Task.Delay(350);pad.Root.UpdateLayout();
    if(Pins.Keys.Length!=0||!pad.EmptyHome)throw new Exception("Removing shortcuts");
    Console.WriteLine("PASS empty home, pick three, remove all and return");
    await pad.CheckChat(dir);
 }


 void SendKey(Key key,bool handled=true){
    var e=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this),Environment.TickCount,key){RoutedEvent=Keyboard.PreviewKeyDownEvent};
    RaiseEvent(e);UpdateLayout();
    if(handled!=e.Handled)throw new Exception("Key "+key+" on "+page);
 }
 void VerifyKeyInput(){
    var original=Pins.Keys;
    foreach(var k in original)Pins.Toggle(k);
    Pins.Toggle("studio");Pins.Toggle("ai");Navigate("home",null);UpdateLayout();
    SendKey(Key.S);if(pad.wheel.Selected!=1)throw new Exception("S in two-item list");
    SendKey(Key.W);SendKey(Key.Down);SendKey(Key.Up);
    if(pad.wheel.Selected!=0)throw new Exception("Up in two-item list");
    SendKey(Key.S);SendKey(Key.Enter);
    if(page!="ai")throw new Exception("Wrong keyboard selection");
    Back();Navigate("all",null);UpdateLayout();
    catalog.FocusFilter();
    if(catalog.InSearch){SendKey(Key.W,false);SendKey(Key.S,false);}
    SendKey(Key.Down);SendKey(Key.D);SendKey(Key.S);SendKey(Key.Left);SendKey(Key.S);SendKey(Key.Right);SendKey(Key.Enter);
    if(page!="tools"||tools.Active!="assets")throw new Exception("Catalog keyboard");
    SendKey(Key.S);if(tools.Active!="web")throw new Exception("Sidebar next");
    SendKey(Key.W);if(tools.Active!="assets")throw new Exception("Sidebar previous");
    Back();if(page!="all")throw new Exception("Sidebar added history");
    foreach(var k in Pins.Keys)Pins.Toggle(k);
    foreach(var k in original)Pins.Toggle(k);
    Navigate("home",null);
    Console.WriteLine("PASS 2 pins, W/S, direction keys, search, Enter and sidebar Back");
 }
 internal void VerifyUtilityNavigation(){
   foreach(var origin in new[]{"home","all","via-tools"}){
     if(origin=="home")Navigate("assets",null);
     else{
       if(origin=="via-tools"){Navigate("media",null);pad.ClickNav("全部工具");}
       else Navigate("all",null);
       catalog.ClickCard("assets");
     }
     string previous=origin=="home"?"home":"all";
     foreach(var tab in new[]{"web","media","motion","backup","assets","project"}){
       tools.ClickTab(tab);
       if(page!="tools"||tools.Active!=tab||history.Peek()!=previous||history.Count!=(previous=="home"?1:2))
          throw new Exception("Utility history changed at "+tab+" from "+origin);
     }
     pad.ClickNav("返回");
     if(page!=previous||tools.Root.IsVisible||previous=="all"&&!catalog.IsVisible)throw new Exception("Unexpected parent "+page);
     Console.WriteLine("PASS "+origin+" -> six sidebar clicks -> project -> header Back -> "+page);
     if(previous=="all")pad.ClickNav("返回");
     if(page!="home"||history.Count!=0)throw new Exception("Stale utility history");
   }
 }
 internal void CheckCatalog(){
   Navigate("all",null);pad.Root.UpdateLayout();catalog.Verify();
   if(page!="all"||Application.Current.Windows.Count!=1)throw new Exception("catalog in separate window");
 }
 internal void CheckSwitch(){
   Navigate("ai",null);var first=ai;Back();
   if(page!="all")throw new Exception("missing catalog");
   Navigate("motion",null);Back();Navigate("ai",null);
   if(!Object.ReferenceEquals(first,ai)||Application.Current.Windows.Count!=1)throw new Exception("reused page");
   Back();Back();if(page!="home")throw new Exception("missing home");
 }
#endif
}
