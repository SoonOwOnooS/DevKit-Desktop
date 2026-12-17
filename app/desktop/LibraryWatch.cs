using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

internal sealed partial class GameLibrary {
 readonly DispatcherTimer watch=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(2)};
 Dictionary<string,int> running=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
 bool sampling,checkingLibrary,indexed;
 DateTime nextScan;
 const string Playing="运行中";
 Button playingFilter;
 readonly TextBlock playingLabel=Theme.Text("",12,"#386E65",true);
 Action<bool> updateBanner;
 bool Running(Game g){return !Hidden(g)&&running.ContainsKey(g.Key);}
 bool Watching{get{return hostWindow!=null&&IsVisible&&hostWindow.WindowState!=WindowState.Minimized;}}
 void SetupWatch(StackPanel title){
   playingFilter=Theme.Button(playingLabel,"只看运行中的游戏",Theme.Ink("#EDF0FAF6"),12,()=>{
     filter=filter==Playing?"全部":Playing;
     BuildTabs();Filter();
   });
   playingFilter.Visibility=Visibility.Collapsed;
   playingFilter.Height=26;playingFilter.MinWidth=84;playingFilter.Margin=new Thickness(14,0,0,0);
   playingLabel.HorizontalAlignment=HorizontalAlignment.Center;
   title.Children.Add(playingFilter);
   watch.Tick+=(s,e)=>Poll(false);
   IsVisibleChanged+=(s,e)=>WatchVisibility();
   Unloaded+=(s,e)=>watch.Stop();
 }
 void UpdatePlayingFilter(){
   int count=all.Count(Running);
   playingFilter.Visibility=count==0?Visibility.Collapsed:Visibility.Visible;
   playingFilter.BorderBrush=Theme.Ink(filter==Playing?"#387B70":"#9BC0B5");
   playingLabel.Text="运行中  "+count;
   var hint=filter==Playing?"显示全部游戏":"只看运行中的游戏";
   playingFilter.ToolTip=hint;AutomationProperties.SetName(playingFilter,hint+" · "+count);
 }
 void WatchVisibility(){
   watch.Stop();
   if(!Watching)return;
   watch.Start();
   if(!indexed)Refresh();else Poll(true);
 }
 void Poll(bool resume){
   if(!Watching||scanning)return;
   if(!checkingLibrary&&pending.Count==0&&(resume||DateTime.UtcNow>=nextScan)){
      Refresh(true);
   }
   TrackGames();
 }
 async void TrackGames(){
   if(sampling||scanning||!Watching||all.Count==0)return;
   var source=all;
   sampling=true;
   try{
     var state=await Task.Run(()=>RunningGames.Read(source));
     if(Watching&&source==all&&!scanning)ApplyRunning(state);
   }catch(System.ComponentModel.Win32Exception){/* Keep the previous sample and retry. */}
   catch(InvalidOperationException){/* Session is changing. */}
   finally{sampling=false;}
 }
 void ApplyRunning(Dictionary<string,int> state){
   var before=running;running=state;
   bool changed=false;
   foreach(var g in all){
     if(before.ContainsKey(g.Key)==state.ContainsKey(g.Key))continue;
     changed=true;
     Button card;
     if(tiles.TryGetValue(g,out card)&&!Hidden(g))UpdateCard(g,card);
     if(displayed==g&&updateBanner!=null)updateBanner(Running(g));
   }
   if(!changed)return;
   if(filter==Playing){BuildTabs();Filter(false);}
   else UpdatePlayingFilter();
 }
 void UpdateCard(Game g,Button card){
   bool active=Running(g);
   ((Action<bool>)card.Resources["LiveGame"])(active);
   if(active&&!pending.Contains(g.Key))ShowState(g,null);
 }
 static bool SameGame(Game a,Game b){
   return a.Key==b.Key&&a.Name==b.Name&&a.Folder==b.Folder&&a.Store==b.Store&&a.Exe==b.Exe&&
     a.Client==b.Client&&a.Cover==b.Cover&&a.Hero==b.Hero&&a.Manual==b.Manual;
 }
 // Keep the same cards, focus, scroll position and hero whenever the records
 // are unchanged. Only decode art for new or changed installations.
 async Task SyncLibrary(List<Game> source,List<Game> found){
   if(source.Count==found.Count&&source.Zip(found,SameGame).All(x=>x))return;
   var keep=new List<Game>();
   var added=new List<Game>();
   foreach(var g in found){
     var old=source.FirstOrDefault(x=>SameGame(x,g));
     if(old==null)added.Add(g);
     keep.Add(old??g);
   }
   var art=await Task.Run(()=>added.Select(Art).ToArray());
   if(!Watching||scanning||all!=source||pending.Count!=0||IsMouseCaptureWithin||
      tiles.Values.Any(b=>b.ContextMenu!=null&&b.ContextMenu.IsOpen))return;
   string hero=featured==null?null:featured.Key;
   foreach(var g in source.Except(keep)){artwork.Remove(g);tiles.Remove(g);}
   all=keep;
   for(int i=0;i<added.Count;i++)tiles[added[i]]=Tile(added[i],art[i]);
   featured=all.FirstOrDefault(g=>g.Key==hero);
   BuildTabs();UpdateView();Filter(false);
   TrackGames();
 }
#if TEST
 Func<List<Game>> testCatalog;
 async Task Until(Func<bool> ok,string operation){
   for(int i=0;i<200&&!ok();i++)await Task.Delay(50);
   if(!ok())throw new Exception(operation);
 }
 internal async Task CheckWatch(string dir){
   await Until(()=>!scanning&&!sampling&&!checkingLibrary,"initial catalog");
   if(!watch.IsEnabled)throw new Exception("No library timer");
   var interval=watch.Interval;
   var baseline=all;
   var root=System.IO.Path.Combine(dir,"game-watch-"+Guid.NewGuid().ToString("N"));
   System.IO.Directory.CreateDirectory(root);
   var exe=System.IO.Path.Combine(root,"GameProbe.exe");
   System.IO.File.Copy(System.Reflection.Assembly.GetExecutingAssembly().Location,exe);
   var index=new GameIndex();index.Manual(exe);
   var test=index.Entries.Single();
   var other=baseline.FirstOrDefault();
   var card=other==null?null:tiles[other];
   var clock=System.Diagnostics.Stopwatch.StartNew();
   try{
     // Accelerate the real timer, using an isolated local inventory.
     testCatalog=()=>new List<Game>{test}.Concat(baseline).ToList();
     watch.Stop();watch.Interval=TimeSpan.FromMilliseconds(160);
     nextScan=DateTime.MinValue;watch.Start();
     await Until(()=>tiles.ContainsKey(test),"install not reflected");
     if(other!=null&&tiles[other]!=card)throw new Exception("Existing game card rebuilt");
     var info=new System.Diagnostics.ProcessStartInfo(exe,"--game-fixture"){
       UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,WorkingDirectory=root
     };
     using(var fixture=System.Diagnostics.Process.Start(info)){
       try{
         await Until(()=>Running(test),"running process not detected");
         if(running[test.Key]!=fixture.Id||AutomationProperties.GetItemStatus(tiles[test])!=Playing||
            !playingFilter.IsVisible)throw new Exception("Missing running badge");
         playingFilter.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,playingFilter));
         if(filter!=Playing||!shelf.Children.Contains(tiles[test])||shelf.Children.Count!=all.Count(Running))throw new Exception("Running filter");
         await Task.Delay(420);
         if(!Running(test))throw new Exception("Lost game on second poll");
         UpdateLayout();Desk.Snapshot(this,dir,"game-running");
       }finally{fixture.StandardInput.Close();}
       await Until(()=>fixture.HasExited,"test player did not exit");
       await Until(()=>!Running(test),"closed game still marked running");
       if(AutomationProperties.GetItemStatus(tiles[test])==Playing)throw new Exception("Running label not cleared");
     }
     filter="全部";BuildTabs();search.Text="GameProbe";
     testCatalog=()=>baseline;
     nextScan=DateTime.MinValue;
     await Until(()=>!tiles.ContainsKey(test),"removed installation still present");
     if(search.Text!="GameProbe"||other!=null&&tiles[other]!=card)throw new Exception("Library update reset search or cards");
     search.Clear();
     Console.WriteLine("PASS installation, external process, persistent running badge/filter, exit, removal and preserved search in "+clock.ElapsedMilliseconds+" ms");
   }finally{
     testCatalog=null;watch.Stop();watch.Interval=interval;
     nextScan=DateTime.UtcNow.AddSeconds(15);if(Watching)watch.Start();
   }
 }
#endif
 async void Refresh(bool automatic=false){
   if(scanning||automatic&&checkingLibrary)return;
   if(pending.Count!=0){if(!automatic)status.Text="操作完成后可刷新游戏库。";return;}
   var source=all;
   if(automatic)checkingLibrary=true;
   else{
     rotation.Stop();scanning=true;refresh.IsEnabled=add.IsEnabled=false;
     status.Text="正在查找本机游戏…";
   }
   try{
     Func<List<Game>> scan=GameIndex.Scan;
#if TEST
     if(testCatalog!=null)scan=testCatalog;
#endif
     var found=await Task.Run(scan);
     if(automatic){
       if(Watching&&!scanning&&source==all)await SyncLibrary(source,found);
       return;
     }
     var art=await Task.Run(()=>found.Select(Art).ToArray());
     shelf.Children.Clear();tiles.Clear();artwork.Clear();all=found;
     for(int i=0;i<all.Count;i++)tiles[all[i]]=Tile(all[i],art[i]);
     indexed=true;featured=null;BuildTabs();UpdateView();Filter();
   }catch(Exception ex){
     if(!automatic)status.Text="读取游戏库失败，"+ex.GetBaseException().Message;
   }finally{
     nextScan=DateTime.UtcNow.AddSeconds(15);
     if(automatic)checkingLibrary=false;
     else{refresh.IsEnabled=add.IsEnabled=true;scanning=false;RestartRotation();TrackGames();}
   }
 }
}
