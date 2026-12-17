using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Threading;

internal static partial class Atmosphere {
 static readonly string dir=Path.Combine(Engine.Root,@"app\desktop\design");
 static readonly string config=Path.Combine(Engine.Root,"preferences.ini");
 internal static volatile bool Quiet;
 internal static bool Still=!SystemParameters.ClientAreaAnimation,Subtle;
 internal static volatile int Level=42;
 internal static event Action Changed;
 static bool installed,held;
 static object hovering;
 internal static void Returned(){
    Play("back");
 }
 internal static void Selection(){
   if(installed)Play("hover");
 }
 internal static void Hover(object item){
   if(!installed||item==hovering)return;
   hovering=item;
   if(pressed==null&&Mouse.LeftButton==MouseButtonState.Released)Selection();
 }
 internal static void Leave(object item){if(hovering==item)hovering=null;}
 static bool Audible(ButtonBase b){return b!=null&&b.IsEnabled&&b.Uid!="silent"&&!(b is RepeatButton);}
 static UIElement pressed;
 static readonly DispatcherTimer hold=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(410)};
 static readonly string[] sounds={"hover","touch","open","tap","done","hold","fabric","back"};
 static IntPtr bus;
 static readonly Dictionary<string,System.Media.SoundPlayer> fallback=new Dictionary<string,System.Media.SoundPlayer>();
 const string mixer="DevKitFeedback2.dll";
 [DllImport(mixer)] static extern IntPtr OpenFeedback(int silent);
 [DllImport(mixer)] static extern int LoadFeedback(IntPtr engine,int key,byte[] data,int size);
 [DllImport(mixer)] static extern int PlayFeedback(IntPtr engine,int key,int gain);
 [DllImport(mixer)] static extern void SilenceFeedback(IntPtr engine);
 [DllImport(mixer)] static extern void CloseFeedback(IntPtr engine);
 static Atmosphere(){
   try{if(File.Exists(config))foreach(string line in File.ReadAllLines(config)){
      int value;
      if(line=="sound=off"||line=="sound=on")Quiet=line.EndsWith("off");
      if(line=="motion=off"||line=="motion=on")Still=line.EndsWith("off");
      if(line=="music=off")MusicOn=false;
      if(line=="playlist=rain")Rain=true;
      if(line.StartsWith("track=")&&int.TryParse(line.Substring(6),out value)&&value>=0&&value<Songs.Length)preferred=index=value;
      if(line.StartsWith("bgm=")&&int.TryParse(line.Substring(4),out value)&&value>=1&&value<=100)MusicLevel=value;
      if(line=="feedback=minimal")Subtle=true;
      if(line.StartsWith("level=")&&int.TryParse(line.Substring(6),out value)&&value>=1&&value<=100)Level=value;
   }}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 static void Save(){
#if !TEST
   try{File.WriteAllLines(config,new[]{Quiet?"sound=off":"sound=on",Still?"motion=off":"motion=on","level="+Level,MusicOn?"music=on":"music=off","bgm="+MusicLevel,Rain?"playlist=rain":"playlist=clear","track="+preferred,Subtle?"feedback=minimal":"feedback=normal"});}catch(IOException){}catch(UnauthorizedAccessException){}
#endif
   if(Changed!=null)Changed();
 }
 internal static void Volume(int value){
   Quiet=value<1;
   if(!Quiet){Level=Math.Min(value,100);if(fallback.Count>0)LoadFallback();}
   Save();
   if(Quiet)Cancel();else Play("done",true);
 }
 internal static void Minimal(bool value){Subtle=value;Save();}
 internal static void Toggle(bool audio){
   if(audio){Quiet=!Quiet;if(Quiet)Cancel();else Play("done",true);}
   else{Still=!Still;Play("tap");}
   Save();
 }
 static string Cue(ButtonBase b){return b.Uid=="entry"?"open":b.Name=="Go"||b.Name=="Run"||b.Name=="Save"?"done":"touch";}
 internal static void Touch(UIElement target){
   if(pressed==target)return;
   pressed=target;held=false;
   hold.Stop();hold.Start();
   // Character clicks wait for an alpha hit. Buttons speak on contact only.
   var b=target as ButtonBase;if(b!=null)Play(Cue(b));
 }
 internal static bool EndTouch(UIElement target){
   if(pressed!=target)return false;
   hold.Stop();pressed=null;return held;
 }
 internal static void Init(){
   if(installed)return;installed=true;
   PrepareFeedback(false);
   EventManager.RegisterClassHandler(typeof(ButtonBase),UIElement.MouseEnterEvent,new MouseEventHandler((s,e)=>{
     var b=(ButtonBase)s;if(!Audible(b)||e.StylusDevice!=null)return;
     var win=Window.GetWindow(b);
     if(win!=null&&win.IsActive)Hover(b);
   }),true);
   EventManager.RegisterClassHandler(typeof(ButtonBase),UIElement.MouseLeaveEvent,new MouseEventHandler((s,e)=>Leave(s)),true);
   EventManager.RegisterClassHandler(typeof(ButtonBase),UIElement.PreviewTouchDownEvent,new EventHandler<TouchEventArgs>((s,e)=>{
     var b=(ButtonBase)s;if(Audible(b))Touch(b);
   }),true);
   EventManager.RegisterClassHandler(typeof(ButtonBase),UIElement.PreviewTouchUpEvent,new EventHandler<TouchEventArgs>((s,e)=>{
     var b=(ButtonBase)s;if(pressed==b)b.Dispatcher.BeginInvoke(new Action(()=>EndTouch(b)),DispatcherPriority.Background);
   }),true);
   hold.Tick+=(s,e)=>{
     hold.Stop();
     if(pressed!=null&&pressed.IsVisible&&(pressed.AreAnyTouchesOver||pressed.IsMouseOver&&Mouse.LeftButton==MouseButtonState.Pressed)){held=true;Play("hold");}
     else pressed=null;
   };
   EventManager.RegisterClassHandler(typeof(ButtonBase),UIElement.PreviewMouseLeftButtonDownEvent,new MouseButtonEventHandler((s,e)=>{
     var b=(ButtonBase)s;if(Audible(b))Touch(b);
   }),true);
   EventManager.RegisterClassHandler(typeof(ButtonBase),UIElement.PreviewMouseLeftButtonUpEvent,new MouseButtonEventHandler((s,e)=>{
     var b=(ButtonBase)s;
     if(pressed==b)b.Dispatcher.BeginInvoke(new Action(()=>EndTouch(b)),DispatcherPriority.Input);
   }),true);
   EventManager.RegisterClassHandler(typeof(ButtonBase),Button.ClickEvent,new RoutedEventHandler((s,e)=>{
     var b=s as ButtonBase;if(!Audible(b))return;
     if(pressed==b){EndTouch(b);return;}
     Play(Cue(b));
   }),true);
   Application.Current.Exit+=(s,e)=>{hold.Stop();pressed=null;ReleaseFeedback();};
 }
 static void LoadFallback(){
   foreach(var player in fallback.Values)player.Dispose();
   fallback.Clear();
   foreach(var key in sounds){
     try{
       var raw=Scale(File.ReadAllBytes(Path.Combine(dir,key+".wav")),Level);
       var player=new System.Media.SoundPlayer(new MemoryStream(raw,false));
       player.Load();fallback.Add(key,player);
     }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidOperationException){}
   }
 }
 static void PrepareFeedback(bool silent){
   try{
     bus=OpenFeedback(silent?1:0);
     if(bus!=IntPtr.Zero)for(int i=0;i<sounds.Length;i++){
       var raw=File.ReadAllBytes(Path.Combine(dir,sounds[i]+".wav"));
       if(LoadFeedback(bus,i,raw,raw.Length)==0)throw new IOException("Invalid feedback sample");
     }
   }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}catch(BadImageFormatException){}
    catch(IOException){ReleaseFeedback();}catch(UnauthorizedAccessException){ReleaseFeedback();}
   if(bus==IntPtr.Zero&&!silent)LoadFallback();
 }
 static void ReleaseFeedback(){
   if(bus!=IntPtr.Zero){CloseFeedback(bus);bus=IntPtr.Zero;}
   foreach(var player in fallback.Values)player.Dispose();
   fallback.Clear();
 }
 static void Cancel(){
   if(bus!=IntPtr.Zero)SilenceFeedback(bus);
   else foreach(var player in fallback.Values)player.Stop();
 }
 internal static void Play(string id,bool preview=false){
   if(Quiet||(!preview&&Subtle&&id!="hold"&&id!="fabric"))return;
   if(bus!=IntPtr.Zero){PlayFeedback(bus,Array.IndexOf(sounds,id),Level);return;}
   System.Media.SoundPlayer player;
   if(fallback.TryGetValue(id,out player))try{player.Play();}catch(InvalidOperationException){}catch(IOException){}
 }
#if TEST
 [DllImport(mixer)] static extern uint FeedbackStarted(IntPtr engine);
 internal static void CheckFeedback(Action homeTap=null,Action back=null){
   foreach(var key in sounds){
     var data=File.ReadAllBytes(Path.Combine(dir,key+".wav"));
     var soft=Scale(data,42);int peak=0;
     for(int i=44;i<soft.Length;i+=2)peak=Math.Max(peak,Math.Abs((int)BitConverter.ToInt16(soft,i)));
     if(peak<155||peak>1050||BitConverter.ToInt16(soft,44)!=0||BitConverter.ToInt16(soft,soft.Length-2)!=0)throw new Exception("Audio envelope");
   }
   var muted=Quiet;var minimal=Subtle;var wasInstalled=installed;
   try{
     PrepareFeedback(true);
     if(bus==IntPtr.Zero)throw new Exception("XAudio2 did not start");
     installed=true;Quiet=false;Subtle=false;
     // The mixer is muted at the master. Count actual source callbacks, not API returns.
     var sw=Stopwatch.StartNew();
     var target=new Button();
     Hover(target);Hover(target);
     Touch(target);Touch(target);EndTouch(target);
     Play("open");Play("touch");Play("open");Play("touch");
     while(FeedbackStarted(bus)<6&&sw.ElapsedMilliseconds<150)Thread.Sleep(1);
     var t=sw.ElapsedMilliseconds;
     if(FeedbackStarted(bus)!=6||t>=76)throw new Exception("Six feedback starts "+FeedbackStarted(bus)+" at "+t+" ms");
     Leave(target);
     Console.WriteLine("PASS six overlapping feedback starts in "+t+" ms including hover and press");
     Subtle=true;Play("touch");Play("done");Play("hold");Play("fabric");Thread.Sleep(60);
     if(FeedbackStarted(bus)!=8)throw new Exception("Minimal mode");
     Quiet=true;Cancel();Play("fabric");Thread.Sleep(24);
     if(FeedbackStarted(bus)!=8)throw new Exception("Mute");
     if(homeTap!=null){
       Quiet=false;Subtle=false;homeTap();Thread.Sleep(55);
       if(FeedbackStarted(bus)!=9)throw new Exception("Missing or repeated home tap");
       Subtle=true;homeTap();Quiet=true;Subtle=false;homeTap();Thread.Sleep(55);
       if(FeedbackStarted(bus)!=9)throw new Exception("Home tap ignored audio settings");
       Console.WriteLine("PASS home background press and muted/minimal modes");
     }
     if(back!=null){
       Quiet=false;Subtle=false;
       uint before=FeedbackStarted(bus);
       back();Thread.Sleep(60);
       if(FeedbackStarted(bus)!=before+1)throw new Exception("Missing or repeated return sound");
       Subtle=true;Returned();Subtle=false;Quiet=true;Returned();Thread.Sleep(55);
       if(FeedbackStarted(bus)!=before+1)throw new Exception("Return ignored sound preferences");
       Console.WriteLine("PASS one return sound, silent in muted and minimal modes");
     }
     Console.WriteLine("PASS eight PCM envelopes, hover deduplication, minimal mode, mute");
   }finally{ReleaseFeedback();installed=wasInstalled;Quiet=muted;Subtle=minimal;}
 }
#endif
 internal static byte[] Scale(byte[] original,int level){
   // Generated mono PCM16 with a 44 byte WAV header. Never change system volume.
   byte[] data=(byte[])original.Clone();
   for(int i=44;i+1<data.Length;i+=2){
     int sample=BitConverter.ToInt16(data,i)*level/100;
     data[i]=(byte)sample;data[i+1]=(byte)(sample>>8);
   }
   return data;
 }
}
