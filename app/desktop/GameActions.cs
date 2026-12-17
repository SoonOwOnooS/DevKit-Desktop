using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;

internal sealed partial class GameLibrary {
 readonly HashSet<string> removed=GameIndex.ReadRemoved();
 readonly Dictionary<Game,BitmapSource> artwork=new Dictionary<Game,BitmapSource>();
 readonly HashSet<string> pending=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 const string Bin="已移除";
 bool Hidden(Game game){return removed.Contains(game.Key);}
 bool Matches(Game game,string key){
   if(key==Bin)return Hidden(game);
   if(Hidden(game))return false;
   if(key==Playing)return Running(game);
   if(key==Favorites)return prefs.Favorite(game);
   if(key==History)return prefs.Rank(game)>=0;
   return key=="全部"||Group(game)==key;
 }
 void SetHidden(Game game,bool hide){
   if(scanning||pending.Contains(game.Key))return;
   try{
     var next=new HashSet<string>(removed,StringComparer.OrdinalIgnoreCase);
     if(hide)next.Add(game.Key);else next.Remove(game.Key);
#if !TEST
     File.WriteAllLines(GameIndex.RemovedList,next);
#endif
     removed.Clear();removed.UnionWith(next);
     if(!hide)filter="全部";
     tiles[game]=Tile(game,artwork[game]);
     BuildTabs();Filter();
     status.Text=game.Name+(hide?" 已从列表移除，可在「已移除」中恢复。游戏文件未变动。":" 已恢复。");
   }catch(Exception ex){status.Text="保存失败，"+ex.GetBaseException().Message;}
 }
 static MenuItem Item(string name,Action action){
   var item=new MenuItem{Header=name};item.Click+=(s,e)=>action();return item;
 }
 void Actions(Game game,Grid cover,Button card,TextBlock via,Viewbox play){
   var menu=new ContextMenu();
   card.ContextMenu=menu;
   menu.Opened+=(s,e)=>{
     menu.Items.Clear();
     if(Hidden(game)){
        menu.Items.Add(Item("恢复到游戏库",()=>SetHidden(game,false)));
        return;
     }
     menu.Items.Add(Item(prefs.Favorite(game)?"取消收藏":"加入收藏",()=>ToggleStar(game)));
     menu.Items.Add(Item("打开安装目录",()=>{
       try{
         if(!Directory.Exists(game.Folder))throw new DirectoryNotFoundException();
         using(var folder=Process.Start(new ProcessStartInfo(game.Folder){UseShellExecute=true})){}
       }catch(Exception){status.Text="无法打开安装目录，请刷新游戏库。";}
     }));
     menu.Items.Add(new Separator());
     menu.Items.Add(Item("从游戏库移除",()=>SetHidden(game,true)));
     menu.Items.Add(new Separator());
     var item=Item("卸载游戏…",()=>OpenGame(game,true));
     item.ToolTip=game.UninstallHint();menu.Items.Add(item);
   };
   var dots=Theme.Text("···",16,"#FFFAF2",true);dots.HorizontalAlignment=HorizontalAlignment.Center;
   var more=Theme.Button(dots,"管理 "+game.Name,Theme.Ink("#BB49343F"),7,()=>{
      menu.PlacementTarget=card;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;
   });
   more.Click+=(s,e)=>e.Handled=true;
   more.Width=29;more.Height=23;more.Margin=new Thickness(0,6,6,0);
   more.VerticalAlignment=VerticalAlignment.Top;more.HorizontalAlignment=HorizontalAlignment.Right;
   cover.Children.Add(more);
   var live=Line();
   live.Children.Add(new Border{Background=Theme.Ink("#8CE6BE"),Width=6,Height=6,CornerRadius=new CornerRadius(3),Margin=new Thickness(0,1,6,0)});
   live.Children.Add(Theme.Text("运行中",12,"#F2FFF6",true));
   var flag=new Border{Child=live,Padding=new Thickness(9,3,10,3),CornerRadius=new CornerRadius(6),
     Background=Theme.Ink("#ED224840"),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
     Margin=new Thickness(8,6,0,0),IsHitTestVisible=false,Visibility=Visibility.Collapsed};
   cover.Children.Add(flag);
   var label=Theme.Text("",14,"#FFF8EE",true);label.HorizontalAlignment=HorizontalAlignment.Center;
   label.TextTrimming=TextTrimming.CharacterEllipsis;label.Margin=new Thickness(8,0,8,0);
   var shade=new Border{Child=label,Visibility=Visibility.Collapsed,IsHitTestVisible=false};
   cover.Children.Add(shade);
   Action<string,bool> show=(message,error)=>{
      label.Text=message??"";
      shade.Background=Theme.Ink(error?"#E19B4048":"#DC58414F");
      shade.Visibility=message==null?Visibility.Collapsed:Visibility.Visible;
      card.BorderBrush=Theme.Ink(message==null?"#E4D2C7":error?"#B04753":"#B88063");
      AutomationProperties.SetItemStatus(card,message??(Running(game)?Playing:""));
   };
   card.Resources["GameStatus"]=show;
   card.ToolTip+="\n右键管理游戏";
   var normal=card.ToolTip;
   string platform=via.Text;
   var icon=play.Child;
   Action<bool> mark=active=>{
      via.Text=active?"回到游戏  ·  "+game.Via:platform;
      via.Foreground=Theme.Ink(active?"#306D63":"#936973");
      if(active){
        var switcher=Theme.Icon("restore",17,"#377B70");var glyph=switcher.Child;
        switcher.Child=null;play.Child=glyph;
      }else play.Child=icon;
      flag.Visibility=active?Visibility.Visible:Visibility.Collapsed;
      card.ToolTip=active?game.Name+"   ·   运行中，点击回到游戏":normal;
      AutomationProperties.SetName(card,(active?"回到游戏 ":"启动 ")+game.Name);
      if(active&&pending.Contains(game.Key))show(null,false);
      if(shade.Visibility!=Visibility.Visible)AutomationProperties.SetItemStatus(card,active?Playing:"");
   };
   card.Resources["LiveGame"]=mark;mark(Running(game));
 }
 void ShowState(Game game,string line,bool error=false){
    if(!error&&Running(game))line=null;
    if(featureState!=null&&game==displayed)featureState.Text=line??"";
    Button card;
    if(tiles.TryGetValue(game,out card))((Action<string,bool>)card.Resources["GameStatus"])(line,error);
 }
 void Launch(Game game){
   if(Hidden(game)){SetHidden(game,false);return;}
#if !TEST
   int id;
   if(running.TryGetValue(game.Key,out id)){
     status.Text=game.Name+"   ·   "+(RunningGames.Activate(game,id)?"已切回游戏":"暂时无法切换窗口，请检查游戏是否仍在启动。");
     TrackGames();return;
   }
   OpenGame(game,false);
#else
   throw new Exception("A test action tried to launch a game");
#endif
 }
 async void OpenGame(Game game,bool uninstall){
   if(scanning){status.Text="正在刷新游戏库，请稍后再试。";return;}
   if(!pending.Add(game.Key)){status.Text=game.Name+"   ·   已收到请求，请稍候。";return;}
   string progress=uninstall?"正在打开卸载入口…":"正在启动…";
   rotation.Stop();ShowState(game,progress);status.Text=game.Name+"   ·   "+progress;
   bool failed=false;
   try{
     var wait=Task.Delay(650);
     // A game can start between two samples, including while the library
     // is hidden. Verify before sending a second request to the launcher.
     if(!uninstall){
       int id;
       var current=await Task.Run(()=>RunningGames.Read(new[]{game}));
       if(current.TryGetValue(game.Key,out id)){
         pending.Remove(game.Key);
         var copy=new Dictionary<string,int>(running,StringComparer.OrdinalIgnoreCase);copy[game.Key]=id;
         ApplyRunning(copy);RestartRotation();
         Launch(game);return;
       }
     }
     string text=await Task.Run(()=>{
       var command=uninstall?game.Uninstall():game.Resolve();
       if(command==null)throw new FileNotFoundException("找不到游戏程序，请刷新游戏库。");
       using(var child=Process.Start(command)){
         if(uninstall)return game.UninstallHint();
         if(!command.UseShellExecute&&child==null)throw new InvalidOperationException("未能打开程序。");
         return game.Via=="直接运行"?"已启动游戏进程":"已交给 "+game.Via;
       }
     });
     await wait;
     if(!uninstall){RecordStart(game);TrackGames();}
     ShowState(game,uninstall?"请在客户端或系统中确认":text);
     status.Text=game.Name+"   ·   "+text;
   }catch(Exception ex){
     failed=true;ShowState(game,uninstall?"无法打开卸载入口":"启动失败，请重试",true);
     status.Text=game.Name+"   ·   "+ex.GetBaseException().Message;
   }
   await Task.Delay(failed?2600:4200);
   pending.Remove(game.Key);ShowState(game,null);RestartRotation();
 }
}
