#if TEST
using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Threading.Tasks;

internal partial class Quick {
 Exception testPetError;
 internal async Task CheckPet(string folder){
    DesktopPet.testHidden=true;
    Atmosphere.Quiet=false;Atmosphere.MusicOn=true;
    ShowInTaskbar=false;ShowActivated=false;WindowStartupLocation=WindowStartupLocation.Manual;Left=-4500;Top=-3000;Width=776;Height=585;
    ActivateRoute("--pet",null,false);await WaitForPet();
    if(IsVisible)throw new Exception("Cold start flashed the workspace");
    pet.CheckPassThrough();
    await Task.Delay(550);
    await Atmosphere.CheckContinuity(true,async ()=>{ActivateRoute("--quick",null,false);await Task.Delay(390);});
    if(!IsVisible||pet!=null)throw new Exception("Desktop shortcut restore");
    Console.WriteLine("PASS direct pet launch and native click-through recovery");
    try{
      pad.Root.UpdateLayout();Desk.Snapshot(pad.Root,folder,"pet-launch");
      Navigate("all",null);await Task.Delay(360);catalog.Verify();Desk.Snapshot(pad.Root,folder,"pet-tools");
      Back();UpdateLayout();
      if(Pins.Has("pet")||Pins.Toggle("pet"))throw new Exception("Duplicate pet shortcut");
      await Atmosphere.CheckContinuity(true,async ()=>{pad.ClickHome("桌宠");await WaitForPet();});
      if(IsVisible||page!="home")throw new Exception("Pet did not replace menu");
      await pet.Exercise(folder);
      var shared=pet.Conversation;
      await Atmosphere.CheckContinuity(true,()=>{ActivateRoute("--quick",null,true);return Task.Delay(100);});
      Console.WriteLine("PASS BGM advances on direct pet launch, home, pet and return with the same player");
      if(pet!=null||!IsVisible||page!="home")throw new Exception("Lost home");
      await Task.Delay(210);pad.Ask();UpdateLayout();
      if(pad.DialogForTest!=shared||!pad.Talking)throw new Exception("Chat history not shared");
      Desk.Snapshot(pad.Root,folder,"pet-return");
      Atmosphere.SetMusic(0);await Task.Delay(150);
      await Atmosphere.CheckContinuity(false,async ()=>{EnterPet();await WaitForPet();});
      if(!pet.ChatOpen||pet.Conversation!=shared)throw new Exception("Chat on reentry");
      await Atmosphere.CheckContinuity(false,()=>{ActivateRoute("--all",null,true);return Task.Delay(100);});
      if(page!="all"||!IsVisible||pet!=null)throw new Exception("Route restore");
      Back();Navigate("studio",null);for(int i=0;i<250&&(studio.Busy||!studio.Ready);i++)await Task.Delay(50);
      var saved=studio;
      Atmosphere.Quiet=true;Atmosphere.SetMusic(Atmosphere.MusicLevel);
      Navigate("all",null);
      await Atmosphere.CheckContinuity(false,async ()=>{ActivateRoute("--pet",null,false);await WaitForPet();LeavePet();});
      Console.WriteLine("PASS manual pause and master mute persist across pet transitions");
      Back();await Task.Delay(300);
      if(!studio.Ready||studio!=saved||page!="studio"||Application.Current.Windows.Count!=1)throw new Exception("Workspace state");
      Console.WriteLine("PASS single client, chat identity, footer action, return to studio");
    }finally{if(pet!=null)LeavePet();Close();}
 }
 async Task WaitForPet(){
    for(int i=0;i<300&&pet!=null&&!pet.ReadyForTest;i++)await Task.Delay(50);
    if(testPetError!=null)throw testPetError;
    if(pet==null||!pet.ReadyForTest)throw new Exception("Pet timeout");
 }
}
internal sealed partial class Pad{
 internal Companion DialogForTest{get{return chat;}}
}
internal sealed partial class DesktopPet{
 internal static bool testHidden;
 internal int rendered;
 internal double[] lastAim;
 internal double lastBlink;
 internal string device;
 internal bool ReadyForTest{get{return ready;}}
 internal Companion Conversation{get{return pane==null?null:pane.Content as Companion;}}
 internal void CheckPassThrough(){
   tray=new System.Windows.Forms.NotifyIcon{Visible=false};
   PassThrough(true);if(!passing)throw new Exception("Transparency style missing");
   PassThrough(false);if(passing)throw new Exception("Interaction not restored");
 }
 async Task WaitZoom(){
   for(int i=0;i<50&&zooming;i++)await Task.Delay(20);
   if(zooming)throw new Exception("Pet resize timed out");
 }
 async Task CheckScreen(){
   if(!PetPrefs.Decode("{}").HideInFullScreen||PetPrefs.Decode("{\"HideInFullScreen\":false}").HideInFullScreen)throw new Exception("Fullscreen preference");
   var screen=new System.Drawing.Rectangle(0,0,1920,1080);
   if(!Covers(screen,screen)||Covers(new System.Drawing.Rectangle(0,0,1920,1040),screen)||
     Covers(new System.Drawing.Rectangle(-1920,0,1920,1080),screen)||
     !Covers(new System.Drawing.Rectangle(-1920,0,3840,1080),screen))throw new Exception("Monitor coverage");
   var actual=System.Windows.Forms.Screen.PrimaryScreen.Bounds;
   var dummy=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,ShowActivated=false,Opacity=0,
     Left=actual.Left/dx,Top=actual.Top/dy,Width=actual.Width/dx,Height=actual.Height/dy,WindowStartupLocation=WindowStartupLocation.Manual};
   try{
     dummy.Show();await Task.Delay(100);
     var hwnd=new System.Windows.Interop.WindowInteropHelper(dummy).Handle;
     if(!CoversMonitor(hwnd,actual))throw new Exception("Borderless full screen missed");
     dummy.Height-=80;await Task.Delay(100);
     if(CoversMonitor(hwnd,actual))throw new Exception("Windowed app covered monitor");
   }finally{dummy.Close();}
   var dialog=Conversation;var renderer=feed;var saved=new Rect(Left,Top,Width,Height);
   var pin=Topmost;var oldPause=paused;int count=rendered;
   ObserveCover(true);await Task.Delay(290);
   if(IsVisible||pane.IsVisible||tick.IsEnabled||rendered!=count||!concealed)throw new Exception("Pet still rendered over full screen");
   ObserveCover(false);ObserveCover(true);ObserveCover(false);ObserveCover(false);
   if(!concealed)throw new Exception("Premature restore");
   ObserveCover(false);await Task.Delay(320);
   if(concealed||!IsVisible||!pane.IsVisible||dialog!=Conversation||feed!=renderer||!tick.IsEnabled||rendered<=count||
     saved!=new Rect(Left,Top,Width,Height)||pin!=Topmost||paused!=oldPause)throw new Exception("Lost pet state");
   Console.WriteLine("PASS real borderless window, other monitor, taskbar, hide, suspend, debounce, chat and position recovery");
 }
 async Task CheckZoomShape(){
   var window=new Rect(Left,Top,Width,Height);
   var stable=surface;
   bool still=Atmosphere.Still;Atmosphere.Still=false;
   int frames=0;
   foreach(double amount in new[]{1.17,1.32,1.12,.85,.79,1.3,.82}){
     ResizePet(amount);
     for(int n=0;n<5;n++){
       await Task.Delay(16);frames++;
       var m=zoomTransform.Matrix;
       if(window!=new Rect(Left,Top,Width,Height)||stable!=surface||m.M11!=m.M22||
         Math.Abs(image.Width*m.M11-body.Width)>.01||Math.Abs(image.Height*m.M22-body.Height)>.01||
         Math.Abs(body.Width/body.Height-PetRatio)>.00001||
         body.X<surface.X-.01||body.Y<surface.Y-.01||body.Right>surface.Right+.01||body.Bottom>surface.Bottom+.01)
          throw new Exception("Changed surface, clipping or non-uniform zoom "+body+" on "+surface);
     }
   }
   SettleZoom(true);
   pressed=true;dragOrigin=BodyCenter;startCorner=body.TopLeft;
   Drag(dragOrigin+new Vector(-22,-16));pressed=false;var end=body;
   Drag(dragOrigin+new Vector(-150,-80));await Task.Delay(280);
   if(end!=body||zooming)throw new Exception("Pet moved after release");
   Console.WriteLine("PASS "+frames+" uniform zoom samples, fixed window and stop on release");
   Atmosphere.Still=still;
 }
 async Task WaitView(){
   for(int i=0;i<125&&(changing||box[3]!=(prefs.Full?3110:1830));i++)await Task.Delay(20);
   if(changing||print.IsVisible||portraitLayer.OpacityMask!=null||box[3]!=(prefs.Full?3110:1830))throw new Exception("Pet framing did not settle");
 }
 async Task CheckDragSway(string folder){
   bool still=Atmosphere.Still;Atmosphere.Still=false;
   var start=body;var size=new Size(Width,Height);
   int taps=turn;
   ResetSway();pressed=true;dragged=false;dragOrigin=BodyCenter;startCorner=start.TopLeft;
   Drag(dragOrigin+new Vector(-2,-1));
   if(body!=start||travel.LengthSquared!=0)throw new Exception("Pet click produced sway");
   double peak=0,follow=0;
   for(int i=1;i<=14;i++){
     Drag(dragOrigin+new Vector(-i*12,-i*3));await Task.Delay(16);
     peak=Math.Min(peak,lean.X);follow=Math.Min(follow,trail);
   }
   if(peak>-.18||follow>-.09||!showingSway||lean.Y>=0)throw new Exception("No drag response "+peak+" / "+follow);
   Desk.Snapshot(art,folder,prefs.Full?"sway-full":"sway-half");
   for(int i=13;i>=0;i--){
     Drag(dragOrigin+new Vector(-i*12,-i*3));await Task.Delay(16);
   }
   if(lean.X<=0)throw new Exception("Sway did not reverse");
   pressed=false;var end=body;var position=surface;
   for(int i=0;i<80&&(showingSway||lean.LengthSquared!=0||trail!=0);i++){
     await Task.Delay(20);
     if(body!=end||surface!=position||size!=new Size(Width,Height))
       throw new Exception("Drag bounds: "+end+" -> "+body+" surface "+position+" -> "+surface+" size "+size+" -> "+new Size(Width,Height));
   }
   if(lean.LengthSquared!=0||trail!=0||showingSway||turn!=taps||end!=start||!Solid(new Point(body.Width*.5,body.Height*.18)))
     throw new Exception("Sway did not settle or triggered a tap");
   paused=true;travel=new Vector(23,15);
   if(AdvanceSway(elapsed.Elapsed.TotalSeconds)!=null)throw new Exception("Paused sway");
   paused=false;Atmosphere.Still=true;travel=new Vector(-15,20);
   if(AdvanceSway(elapsed.Elapsed.TotalSeconds)!=null)throw new Exception("Reduced motion sway");
   Atmosphere.Still=still;
   Console.WriteLine("PASS "+(prefs.Full?"full":"half")+" drag, lag, reversal, stationary release and motion preferences "+peak+" / "+follow);
 }
 async Task CheckReveal(string folder){
   bool still=Atmosphere.Still;Atmosphere.Still=false;
   var start=body;var area=surface;var renderer=feed;
   ChangeBody();int frames=0,shot=0;
   var sample=new[]{.105,.23,.36,.56,.70,.78,.87};
   for(int i=0;i<120&&viewPhase<.87;i++){
     await Task.Delay(16);
     if(viewPhase==0)continue;
     var m=zoomTransform.Matrix;
     if(m.M11!=m.M22||Math.Abs(crop.Width*m.M11-body.Width)>.01||Math.Abs(crop.Height*m.M22-body.Height)>.01||
       Math.Abs(start.Bottom-body.Bottom)>.1||area!=surface||feed!=renderer||portraitLayer.OpacityMask!=print.Mask)
       throw new Exception("Pet reveal stretched, moved the anchor or lost hit testing "+viewPhase);
     if(viewPhase>=.36&&viewPhase<=.45&&Solid(new Point(body.Width*.5,body.Height*.19)))
       throw new Exception("Hidden face still responds");
     if(shot<sample.Length&&viewPhase>=sample[shot]){
       var background=art.Background;
       art.Background=Brushes.DarkSlateGray;
       UpdateLayout();Desk.Snapshot(art,folder,"pet-print-"+shot);shot++;
       art.Background=background;
     }
     frames++;
   }
   if(frames<8||viewPhase>=1||!print.IsVisible||shot<sample.Length)throw new Exception("Pet reveal skipped");
   var mid=body;double phase=viewPhase;ChangeBody();
   if(mid!=body)throw new Exception("Jump on body reversal");
   await Task.Delay(125);if(viewPhase>=phase||!print.IsVisible)throw new Exception("Pet print did not reverse");
   ChangeBody();await WaitView();
   if(!prefs.Full||body.Height<=start.Height||area!=surface)throw new Exception("Full framing not available");
   Console.WriteLine("PASS "+frames+" pet print samples, fixed feet, crop, mask, hit testing and reversal");
   ChangeBody();await Task.Delay(155);ResizePet(.96);await Task.Delay(130);
   SettleZoom(true);pressed=true;dragOrigin=BodyCenter;startCorner=body.TopLeft;
   Drag(dragOrigin+new Vector(-12,-9));var held=body;await Task.Delay(90);
   if(held!=body||print.Visibility!=Visibility.Visible)throw new Exception("View moved while dragging");
   pressed=false;await WaitView();
   if(Math.Abs(BodyCenter.X-held.X-held.Width*.5)>.5||Math.Abs(held.Bottom-body.Bottom)>.5||prefs.Full)
     throw new Exception("Frame anchor drift after drag");
   paused=true;ChangeBody();await WaitView();paused=false;
   if(!prefs.Full||print.IsVisible||viewPhase!=1)throw new Exception("Paused full view");
   Console.WriteLine("PASS wheel and drag during reveal, paused instant switch");
   Atmosphere.Still=still;
 }
 internal async Task Exercise(string folder){
   await Task.Delay(450);UpdateLayout();
   if(!AllowsTransparency||!Topmost||!ready||rendered<2||lastAim==null||bitmap==null)throw new Exception("Pet frame");
   if(Solid(new Point(0,0))||!Solid(new Point(body.Width*.5,body.Height*.15)))throw new Exception("alpha test");
   if(prefs.Full||PetPrefs.Decode("{\"Full\":true}").Full||!PetPrefs.Decode("{\"Framing\":1,\"Full\":true}").Full)throw new Exception("Pet default/migration");
   Desk.Snapshot(art,folder,"pet-default");
   await CheckDragSway(folder);
   await CheckReveal(folder);UpdateLayout();
   Desk.Snapshot(art,folder,"pet-full");
   await CheckDragSway(folder);
   Console.WriteLine("PASS "+device+" alpha, gaze and animation, frames "+rendered);
   CheckPassThrough();
   ResizePet(.01);await WaitZoom();
   Console.WriteLine("Full body at "+body.Height+" DIP, DPI scale "+dy+", floor "+MinimumHeight+", reads "+Percent);
   if(body.Height+.001<357*FullRatio||Math.Abs(body.Height-357*FullRatio)>1/dy||CanShrink||Percent!=85)throw new Exception("full-body scale floor");
   ChangeBody();await WaitView();UpdateLayout();Desk.Snapshot(art,folder,"pet-half");
   if(prefs.Full||body.Height<357||body.Height-357>1/dy)throw new Exception("half "+body.Height);
   prefs.Height=331.2;Place();
   for(int i=0;i<8;i++)ResizePet(1/1.09);
   await WaitZoom();
   if(body.Height<357||body.Height-357>1/dy||Percent!=85||CanShrink)throw new Exception("saved height and wheel limit");
   bool still=Atmosphere.Still;Atmosphere.Still=false;
   var low=body.Height;ResizePet(1.12);await Task.Delay(82);
   if(!zooming||zoomHeight<=low||zoomHeight>=low*1.12)throw new Exception("Zoom skipped intermediate sizes "+zoomHeight);
   double middle=zoomHeight;ResizePet(1/1.12);
   if(Math.Abs(zoomHeight-middle)>1/dy)throw new Exception("Jump on mid-zoom reversal");
   await WaitZoom();if(Math.Abs(body.Height-low)>1/dy)throw new Exception("Zoom reversal");
   ResizePet(1.12);await WaitZoom();if(Math.Abs(body.Height-low*1.12)>1/dy||!CanShrink)throw new Exception("resize");
   Console.WriteLine("PASS animated zoom "+low+" -> "+middle+" -> "+body.Height+" and mid-motion reversal");
   ResizePet(1/1.12);ResizePet(1/1.12);await WaitZoom();Atmosphere.Still=still;
   if(Math.Abs(Percent-85)>.001||CanShrink)throw new Exception("menu scale limit");
   Console.WriteLine("PASS 85% on restore, wheel, buttons and full-to-half, DIP "+body.Height);
   await CheckZoomShape();
   int count=turn;
   Tap(new Point(body.Width*.45,body.Height*.23),false);
   if(turn==count||ChatOpen)throw new Exception("hair");
   Menu();await Task.Delay(260);
   double angle=petArt.Phase;await Task.Delay(170);
   if(!Atmosphere.Still&&petArt.Phase==angle)throw new Exception("Pet dial stopped");
   if(details||!detailEntry.IsVisible||pane.Background!=null)throw new Exception("Pet actions are not floating");
   var a=new Grid();var orbit=pane.Content as FrameworkElement;
   pane.Content=null;a.Children.Add(orbit);pane.Content=a;pane.UpdateLayout();Desk.Snapshot(a,folder,"pet-orbit");
   detailEntry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,detailEntry));
   await Task.Delay(290);pane.UpdateLayout();
   if(!details||Math.Abs(pane.Width-SettingsWidth)>1/dx||!pane.IsVisible)throw new Exception("Pet settings did not expand "+pane.Width);
   var panel=(StackPanel)((Border)((Viewbox)pane.Content).Child).Child;
   var last=(FrameworkElement)panel.Children[panel.Children.Count-1];
   if(last.TranslatePoint(new Point(0,last.ActualHeight),pane).Y>pane.ActualHeight-6)throw new Exception("Settings footer clipped");
   var g=new Grid();var m=pane.Content as FrameworkElement;
   if(m==null)throw new Exception("menu");
   pane.Content=null;g.Children.Add(m);pane.Content=g;pane.UpdateLayout();Desk.Snapshot(g,folder,"pet-menu");
   ToggleDetails();await Task.Delay(350);pane.UpdateLayout();
   if(details||Math.Abs(pane.Width-OrbitWidth)>1/dx||!detailEntry.IsVisible)throw new Exception("Pet settings did not collapse");
   Console.WriteLine("PASS floating pet actions, rotating arc and detailed settings");
   Dismiss();Tap(new Point(body.Width*.46,body.Height*.23),true);await Task.Delay(230);
   if(!ChatOpen)throw new Exception("companion");
   var first=Conversation;var dialog=pane;
   Tap(new Point(body.Width*.46,body.Height*.23),true);
   if(!ChatOpen||dialog!=pane)throw new Exception("Repeated tap replaced conversation");
   Dismiss();Ask();
   if(first!=Conversation)throw new Exception("conversation discarded");
   first.CheckGames(folder,"pet",()=>{
     var key=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
       PresentationSource.FromVisual(pane),Environment.TickCount,System.Windows.Input.Key.Escape){RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent};
     pane.RaiseEvent(key);
   });
   await first.CheckTimer();
   await CheckScreen();
   Console.WriteLine("PASS body switch, zoom, hair, foldout and reusable chat");
 }
}
#endif

