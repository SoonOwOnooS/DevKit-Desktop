using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Win32;

internal sealed partial class GameLibrary:Grid {
 readonly HomeArt backdrop=HomeArt.LibraryArt();
 readonly WrapPanel shelf=new WrapPanel{Orientation=Orientation.Horizontal,ItemHeight=191};
 readonly ScrollViewer scroll=new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 readonly TextBox search=new TextBox();
 readonly TextBlock status=Theme.Text("",13,"#83636A");
 readonly StackPanel tabs=new StackPanel{Orientation=Orientation.Horizontal};
 readonly Button refresh,add;
 readonly TextBlock empty=Theme.Text("",16,"#80545E");
 readonly Dictionary<Game,Button> tiles=new Dictionary<Game,Button>();
 List<Game> all=new List<Game>();
 string filter="全部";
 bool scanning;
 internal GameLibrary(){
   Background=Theme.Fade("#FFFBF6","#F5E9EA",67);Children.Add(backdrop);
   var page=new DockPanel{Margin=new Thickness(24,14,20,9)};Children.Add(page);
   var bar=new DockPanel{Height=46,Margin=new Thickness(2,0,8,9)};
   DockPanel.SetDock(bar,Dock.Top);page.Children.Add(bar);
   add=Theme.Small("plus","添加游戏",Pick,true);add.Background=Theme.Fade("#673C50","#914F5A",18);add.BorderBrush=Theme.Ink("#713C4D");
   DockPanel.SetDock(add,Dock.Right);bar.Children.Add(add);
   refresh=Theme.Small("rescan","刷新",()=>Refresh());refresh.BorderBrush=Theme.Ink("#E5D4CE");
   refresh.Margin=new Thickness(10,0,8,0);DockPanel.SetDock(refresh,Dock.Right);bar.Children.Add(refresh);
   var box=new Grid{Height=36,Width=208};DockPanel.SetDock(box,Dock.Right);bar.Children.Add(box);
   box.Children.Add(new Border{Background=Brushes.White,BorderBrush=Theme.Ink("#DFCFCB"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(9)});
   var icon=Theme.Icon("search",16,"#875865");icon.HorizontalAlignment=HorizontalAlignment.Left;icon.Margin=new Thickness(11,0,0,0);box.Children.Add(icon);
   var placeholder=Theme.Text("搜索游戏",14,"#9C8787");placeholder.Margin=new Thickness(34,0,0,0);box.Children.Add(placeholder);
   search.Margin=new Thickness(32,2,30,2);search.VerticalContentAlignment=VerticalAlignment.Center;search.FontSize=14;
   search.BorderThickness=new Thickness(0);search.Foreground=Theme.Ink("#4D3640");search.Background=Brushes.Transparent;
   System.Windows.Automation.AutomationProperties.SetName(search,"搜索游戏");box.Children.Add(search);
   var clear=Theme.Button(Theme.Icon("close",14,"#875865"),"清除搜索",Brushes.Transparent,6,()=>{search.Clear();search.Focus();});
   clear.Width=27;clear.Height=28;clear.HorizontalAlignment=HorizontalAlignment.Right;clear.Margin=new Thickness(0,0,4,0);box.Children.Add(clear);
   clear.Visibility=Visibility.Collapsed;
   search.TextChanged+=(s,e)=>{
      bool any=search.Text.Length>0;
      placeholder.Visibility=any?Visibility.Collapsed:Visibility.Visible;clear.Visibility=any?Visibility.Visible:Visibility.Collapsed;
      Filter();
   };
   var title=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
   var mark=new Grid{Width=38,Height=38};
   var plate=Rule("#754453",27,27);plate.RenderTransformOrigin=new Point(.5,.5);plate.RenderTransform=new RotateTransform(45);plate.CornerRadius=new CornerRadius(3);
   mark.Children.Add(plate);mark.Children.Add(Theme.Icon("games",21,"#FFE2B8"));title.Children.Add(mark);
   var text=Theme.Text("游戏库",24,"#543843",true);text.Margin=new Thickness(12,0,0,0);title.Children.Add(text);bar.Children.Add(title);SetupWatch(title);
   DockPanel.SetDock(feature,Dock.Top);Cut(feature,16);feature.Background=Theme.Ink("#462D40");page.Children.Add(feature);
   var strip=new DockPanel{Margin=new Thickness(4,0,8,8),Height=37};
   DockPanel.SetDock(strip,Dock.Top);page.Children.Add(strip);
   layout=Theme.Button(Theme.Icon("list",17,"#754454"),"列表视图",Theme.Ink("#ABFFFDFC"),7,LayoutMode);
   layout.Width=34;layout.Height=31;layout.BorderBrush=Theme.Ink("#E6D4CA");DockPanel.SetDock(layout,Dock.Right);strip.Children.Add(layout);
   strip.Children.Add(tabs);
   SizeChanged+=(s,e)=>{
     if(e.HeightChanged&&((e.NewSize.Height>=560)!=(e.PreviousSize.Height>=560)))ShowFeature();
     else if(feature.IsVisible)feature.Height=Math.Min(205,Math.Max(148,Math.Round(ActualHeight*.246)));
   };
   var footer=new DockPanel{Margin=new Thickness(4,5,8,0),Height=25};
   DockPanel.SetDock(footer,Dock.Bottom);page.Children.Add(footer);
   var shortcuts=Theme.Text("Ctrl + K  搜索     /     F5  刷新",12,"#8A6466");
   DockPanel.SetDock(shortcuts,Dock.Right);footer.Children.Add(shortcuts);
   status.TextTrimming=TextTrimming.CharacterEllipsis;status.Margin=new Thickness(0,0,12,0);footer.Children.Add(status);
   var body=new Grid();page.Children.Add(body);
   empty.HorizontalAlignment=HorizontalAlignment.Center;body.Children.Add(empty);
   ConnectRotation();Theme.StyleRail(scroll);scroll.Content=shelf;scroll.PanningMode=PanningMode.VerticalOnly;body.Children.Add(scroll);
   scroll.ScrollChanged+=(s,e)=>{if(e.ViewportWidthChange!=0)UpdateView();};
 }
 static BitmapSource Art(Game game){
   try{
     if(File.Exists(game.Cover))return Picture(game.Cover,560);
     var source=game.Uri==null&&File.Exists(game.Client)?game.Client:game.Exe;
     if(!File.Exists(source))return null;
     using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(source)){
       if(icon==null)return null;
       var b=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());b.Freeze();return b;
     }
   }catch(Exception){return null;}
 }
 Button Tile(Game game,BitmapSource art){
   bool compact=prefs.Compact,hidden=Hidden(game);
   var content=new DockPanel();
   var info=new DockPanel{Margin=new Thickness(12,0,7,0),Height=54};
   var play=Theme.Icon(hidden?"restore":"play",17,"#884656");play.Margin=new Thickness(6,0,5,0);DockPanel.SetDock(play,Dock.Right);info.Children.Add(play);
   if(!hidden){
     var star=Star(game,false);DockPanel.SetDock(star,Dock.Right);info.Children.Add(star);
   }
   var lines=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,4,0)};
   var title=Theme.Text(game.Name,compact?15:14,"#442D38",true);title.TextTrimming=TextTrimming.CharacterEllipsis;lines.Children.Add(title);
   var via=Theme.Text(game.Via,12,"#936973");via.Margin=new Thickness(0,2,0,0);lines.Children.Add(via);
   if(compact&&!hidden){via.Text+="     ·     "+game.Folder;via.TextTrimming=TextTrimming.CharacterEllipsis;}
   info.Children.Add(lines);
   var cover=new Grid{ClipToBounds=true};
   if(compact){cover.Width=142;DockPanel.SetDock(cover,Dock.Left);content.Children.Add(cover);content.Children.Add(info);}
   else{DockPanel.SetDock(info,Dock.Bottom);content.Children.Add(info);content.Children.Add(cover);}
   var artLayer=new Grid{IsHitTestVisible=false,RenderTransformOrigin=new Point(.5,.5)};
   var zoom=new ScaleTransform();artLayer.RenderTransform=zoom;cover.Children.Add(artLayer);
   if(art!=null&&art.PixelWidth>art.PixelHeight*1.3){
     var image=new Image{Source=art,Stretch=Stretch.UniformToFill};
     RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);artLayer.Children.Add(image);
   }else{
     var palette=new[]{"#8F5558","#466F74","#71618B","#51657B","#9A6744","#764357"};
     int index=game.Name.Aggregate(0,(n,c)=>(n*31+c)%palette.Length);
     artLayer.Background=Theme.Fade("#32283F",palette[index],26);
     var rail=Rule("#43EDCEAC",double.NaN,1);rail.Margin=new Thickness(12,0,12,0);artLayer.Children.Add(rail);
     foreach(int size in new[]{compact?38:58,compact?52:76,compact?74:110}){
       var ring=new Border{Width=size,Height=size,RenderTransformOrigin=new Point(.5,.5),RenderTransform=new RotateTransform(45),
         BorderBrush=Theme.Ink("#70EDD4B0"),BorderThickness=new Thickness(1),Background=Theme.Ink("#0CF9DFC8")};
       artLayer.Children.Add(ring);
     }
     var badge=new Border{Width=compact?38:51,Height=compact?38:51,CornerRadius=new CornerRadius(11),Background=Theme.Ink("#DE352538"),BorderThickness=new Thickness(1),BorderBrush=Theme.Ink("#7EFFE1AE")};
     if(art==null)badge.Child=Theme.Icon("games",28,"#FFF2DD");
     else badge.Child=new Image{Source=art,Width=32,Height=32,Stretch=Stretch.Uniform};
     artLayer.Children.Add(badge);
   }
   Cut(cover,compact?6:9);
   var card=Theme.Button(content,"启动 "+game.Name,Theme.Ink("#FDFFFCF8"),8,()=>Launch(game));
   card.Margin=new Thickness(4,4,8,8);card.BorderBrush=Theme.Ink("#E4D2C7");card.Uid="entry";
   Action<double> scale=value=>{Atmosphere.Tween(zoom,ScaleTransform.ScaleXProperty,value,220);Atmosphere.Tween(zoom,ScaleTransform.ScaleYProperty,value,220);};
   card.MouseEnter+=(s,e)=>scale(1.045);card.MouseLeave+=(s,e)=>scale(1);
   card.ToolTip=game.Name+"   ·   "+(game.Via=="直接运行"?"直接运行":"通过 "+game.Via+" 启动")+"\n"+game.Folder;
   artwork[game]=art;
   Actions(game,cover,card,via,play);
   if(Hidden(game)){
     via.Text="点击恢复";card.ToolTip="恢复 "+game.Name;
     System.Windows.Automation.AutomationProperties.SetName(card,"恢复 "+game.Name);
     play.Opacity=.88;
   }
   return card;
 }
 static string Group(Game game){return game.Store=="Steam"||game.Store=="Epic Games"?game.Store:"其他";}
 void BuildTabs(){
   tabs.Children.Clear();
   if(filter!=Favorites&&!all.Any(g=>Matches(g,filter)))filter="全部";
   UpdatePlayingFilter();
   foreach(string key in new[]{"全部",Favorites,History,"Steam","Epic Games","其他",Bin}){
     int count=all.Count(g=>Matches(g,key));
     if(key!="全部"&&key!=Favorites&&count==0)continue;
     bool on=key==filter;
     var row=Line();row.HorizontalAlignment=HorizontalAlignment.Center;row.Margin=new Thickness(9,0,9,0);
     if(key==Favorites||key==History){
       var icon=Theme.Icon(key==Favorites?"star":"recent",14,on?"#FFF5DE":"#865665");icon.Margin=new Thickness(0,0,5,0);row.Children.Add(icon);
     }
     row.Children.Add(Theme.Text(key,13,on?"#FFF9EE":"#714856",on));
     if(key!="已移除"&&key!=History){
       var total=Theme.Text(count.ToString(),11.5,on?"#FFE2B6":"#916E73");total.Margin=new Thickness(6,1,0,0);row.Children.Add(total);
     }
     var button=Theme.Button(row,key,on?(Brush)Theme.Fade("#64394D","#934D59",5):Brushes.Transparent,7,()=>{filter=key;BuildTabs();Filter();});
     button.Height=32;button.Margin=new Thickness(0,0,4,0);tabs.Children.Add(button);
     if(key==History){
       var menu=new ContextMenu();button.ContextMenu=menu;
       menu.Items.Add(Item("清空最近启动记录",()=>{prefs.Recent.Clear();StorePrefs();BuildTabs();Filter();}));
       button.ToolTip="只记录从这里发出的启动请求，右键清空记录";
     }
   }
 }
 void Filter(bool reset=true){
   double previous=scroll.VerticalOffset;
   string q=search.Text.Trim();shelf.Children.Clear();
   IEnumerable<Game> subset=all.Where(g=>Matches(g,filter));
   if(filter==History)subset=subset.OrderBy(g=>prefs.Rank(g));
   foreach(var g in subset){
     if((g.Name+" "+g.Store+" "+Path.GetFileName(g.Folder)).IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)continue;
     shelf.Children.Add(tiles[g]);
   }
   ShowFeature();
   if(reset)scroll.ScrollToTop();else scroll.ScrollToVerticalOffset(previous);
   bool none=shelf.Children.Count==0;
   empty.Text=all.Count==0?"还没找到游戏，点「添加游戏」选择本机程序。":filter==Favorites&&q==""?"点游戏旁的星标，即可加入收藏。":"没有匹配的游戏";
   empty.Visibility=none?Visibility.Visible:Visibility.Collapsed;
   status.Text=filter==Bin?"点击卡片恢复游戏，移除不会删除本机文件。":
     shelf.Children.Count+" 款游戏     ·     "+(filter==Playing?"点击回到游戏":"单击启动")+"     ·     右键管理";
 }
 void Pick(){
   var dialog=new OpenFileDialog{Title="添加本机游戏",Filter="游戏程序 (*.exe)|*.exe",CheckFileExists=true,Multiselect=true};
   if(dialog.ShowDialog(Window.GetWindow(this))==true)Save(dialog.FileNames);
 }
 void Save(string[] paths){
   if(scanning||pending.Count>0){status.Text="请等待当前操作完成。";return;}
   try{
     var file=GameIndex.UserList;
     var kept=File.Exists(file)?File.ReadAllLines(file).ToList():new List<string>();
     var picks=paths.Where(GameIndex.CanAdd).Where(p=>!GameIndex.Known(all,p)).ToList();
     if(picks.Count==0){status.Text="已收录此游戏，或所选文件不是本机游戏程序。";return;}
     kept.AddRange(picks);
     filter="全部";search.Clear();
     File.WriteAllLines(file,kept.Distinct(StringComparer.OrdinalIgnoreCase));
     Refresh();
   }catch(Exception ex){status.Text="无法保存游戏列表，"+ex.GetBaseException().Message;}
 }
 internal bool Handle(KeyEventArgs e){
   if(e.Key==Key.K&&Keyboard.Modifiers==ModifierKeys.Control){search.Focus();search.SelectAll();return true;}
   if(Keyboard.Modifiers!=ModifierKeys.None)return false;
   if(e.Key==Key.F5){if(!e.IsRepeat)Refresh();return true;}
   if(e.Key==Key.Escape&&search.Text.Length>0){search.Clear();return true;}
   if(search.IsKeyboardFocusWithin&&(e.Key==Key.Down||e.Key==Key.Enter)&&shelf.Children.Count>0){
      var first=(Button)shelf.Children[0];first.Focus();
      if(!e.IsRepeat&&e.Key==Key.Enter&&shelf.Children.Count==1)first.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      return true;
   }
   if(e.Key==Key.Enter&&e.IsRepeat)return true;
   return false;
 }
}

#if TEST
internal sealed partial class GameLibrary {
 async Task CheckRotation(){
   if(!feature.IsVisible||Picks().Length<2){Console.WriteLine("SKIP banner rotation: need two banners and a tall window");return;}
   var still=Atmosphere.Still;var interval=rotation.Interval;
   try{
     for(int i=0;i<100&&rotating;i++)await Task.Delay(20);
     var start=displayed;
     double phase=backdrop.Phase;
     if(start==null)throw new Exception("First game banner missing");
     Atmosphere.Still=false;simulateActive=true;rotation.Interval=TimeSpan.FromMilliseconds(180);
     RestartRotation();
     if(!rotation.IsEnabled)throw new Exception("Banner timer disabled");
     feature.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,Environment.TickCount){RoutedEvent=Mouse.MouseEnterEvent});
     if(rotation.IsEnabled)throw new Exception("Banner did not pause on hover");
     RestartRotation();
     for(int i=0;i<100&&displayed==start;i++)await Task.Delay(20);
     if(displayed==start||displayed!=featured||feature.Children.Count!=2||feature.Children[0].IsHitTestVisible)
       throw new Exception("Banner did not crossfade safely");
     simulateActive=false;RestartRotation();
     if(!hostWindow.IsActive&&rotation.IsEnabled)throw new Exception("Background banner timer");
     rotation.Stop();
     var slide=feature.Children[1];
     await Task.Delay(220);
     if(backdrop.Phase==phase)throw new Exception("Frozen library backdrop");
     if(slide.Opacity<=0||slide.Opacity>=1)throw new Exception("Banner transition skipped");
     await Task.Delay(500);
     if(feature.Children.Count!=1||slide.Opacity!=1)throw new Exception("Banner transition incomplete");
     simulateActive=true;Atmosphere.Still=true;RestartRotation();
     if(rotation.IsEnabled)throw new Exception("Motion off ignored");
     Atmosphere.Still=false;search.Text="__DevKit_pause__";
     if(rotation.IsEnabled||feature.IsVisible)throw new Exception("Banner rotating during search");
     search.Clear();
     Console.WriteLine("PASS automatic banner crossfade, hover, focus, motion and search pause");
   }finally{simulateActive=false;rotation.Stop();rotation.Interval=interval;Atmosphere.Still=still;RestartRotation();}
 }
 internal async Task CheckLayout(string dir,string mode){
   await Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle);
   for(int i=0;i<150&&scanning;i++)await Task.Delay(80);
   if(scanning||tabs.Children.Count==0||status.Text.Contains("失败"))throw new Exception("Game scan: "+status.Text);
   UpdateLayout();await Task.Delay(80);UpdateLayout();
   if(!IsVisible||!refresh.IsVisible||!add.IsVisible||tabs.ActualWidth<300||search.ActualWidth<140)throw new Exception("Game toolbar");
   if(shelf.Children.Count!=all.Count(g=>!Hidden(g)))throw new Exception("Game library count");
   if(shelf.Children.Count>0){
     var visible=all.First(g=>!Hidden(g));var first=tiles[visible];
     if(first.ActualWidth<188||first.ActualWidth>440||first.ActualHeight<155||!first.IsEnabled)throw new Exception("Game card bounds "+first.RenderSize);
     if(all.Any(g=>g.Resolve()==null))throw new Exception("Invalid launch");
     if(first.FocusVisualStyle!=Theme.FocusTint||add.FocusVisualStyle!=Theme.FocusTint)throw new Exception("Default WPF focus");
     if(tabs.Children.Count>2){
       ((Button)tabs.Children[2]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
       if(shelf.Children.Count!=all.Count(g=>Matches(g,filter)))throw new Exception("Store filter");
       ((Button)tabs.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     }
     search.Text="__DevKit_missing_9824__";if(shelf.Children.Count!=0||!empty.IsVisible)throw new Exception("Empty search");
     search.Text=visible.Name;if(!shelf.Children.Contains(first))throw new Exception("Game search");
     search.Clear();UpdateLayout();
     if(mode=="saved"||mode=="small"||mode=="probe"){
       var top=featured;
       if(feature.IsVisible&&Picks().Length>1){
         PageFeature(1);if(featured==top)throw new Exception("Spotlight paging");
         PageFeature(-1);if(featured!=top)throw new Exception("Spotlight return");
       }
       var card=(DockPanel)first.Content;
       var star=((DockPanel)card.Children[0]).Children.OfType<Button>().Single();
       var click=new RoutedEventArgs(Button.ClickEvent);
       star.RaiseEvent(click);
       if(!click.Handled||pending.Count>0)throw new Exception("Favorite click propagated");
       filter=Favorites;BuildTabs();Filter();
       if(!prefs.Favorite(visible)||shelf.Children.Count!=1)throw new Exception("Game favorite");
       RecordStart(visible);RecordStart(visible);filter=History;BuildTabs();Filter();
       if(prefs.Recent.Count!=1||shelf.Children.Count!=1||prefs.Rank(visible)!=0)throw new Exception("Recent order");
       filter="全部";ToggleStar(visible);LayoutMode();UpdateLayout();await Task.Delay(130);UpdateLayout();
       if(!prefs.Compact||feature.IsVisible||tiles[visible].ActualWidth<580||tiles[visible].ActualHeight>70)
         throw new Exception("Compact layout "+tiles[visible].RenderSize);
       if(mode!="probe")Desk.Snapshot(this,dir,mode+"-compact-games");
       prefs.Recent.Clear();BuildTabs();LayoutMode();UpdateLayout();await Task.Delay(150);UpdateLayout();
       if(prefs.Favorite(visible)||prefs.Compact||tiles[visible].ActualWidth>440)throw new Exception("Back to covers");
       Console.WriteLine("PASS game favorites, launch history, banner controls and compact mode");
     }
     if(mode=="probe"){
       await CheckRotation();
       var count=shelf.Children.Count;
       SetHidden(visible,true);
       if(shelf.Children.Count!=count-1||!Hidden(visible))throw new Exception("Remove game");
       filter=Bin;BuildTabs();Filter();
       if(!shelf.Children.Contains(tiles[visible]))throw new Exception("Removed list");
       tiles[visible].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
       if(Hidden(visible)||shelf.Children.Count!=count||!shelf.Children.Contains(tiles[visible]))throw new Exception("Restore game");
       Console.WriteLine("PASS remove and restore without launching or uninstalling");
     }
   }
   if(feature.IsVisible)await Task.Delay(280);
   if(mode=="small"||mode=="saved"||mode=="max")Desk.Snapshot(this,dir,mode+"-games");
   Console.WriteLine("PASS game library "+mode+" count "+all.Count+" tile "+shelf.ItemWidth+" search, platforms and launch paths");
 }
 internal static void CheckIndex(string dir){
   var root=Path.GetFullPath(Path.Combine(dir,"game-test-"+Guid.NewGuid().ToString("N")));
   var library=Path.Combine(root,"库 A");
   var apps=Path.Combine(library,"steamapps");
   var installed=Path.Combine(apps,"common","Demo");
   Directory.CreateDirectory(installed);
   var client=Path.Combine(root,"Client.exe");var exe=Path.Combine(installed,"Demo.exe");
   File.WriteAllText(client,"");File.WriteAllText(exe,"");
   File.WriteAllText(Path.Combine(apps,"libraryfolders.vdf"),"\"path\" \""+library.Replace(@"\",@"\\")+"\"");
   File.WriteAllText(Path.Combine(apps,"appmanifest_23.acf"),"\"appid\" \"23\" \"name\" \"Demo\" \"StateFlags\" \"6\" \"installdir\" \"Demo\"");
   File.WriteAllText(Path.Combine(apps,"appmanifest_24.acf"),"\"appid\" \"24\" \"name\" \"Incomplete\" \"StateFlags\" \"2\" \"installdir\" \"Demo\"");
   string art=Path.Combine(library,@"appcache\librarycache\23\abcdef1234");
   Directory.CreateDirectory(art);
   File.WriteAllText(Path.Combine(art,"library_header.jpg"),"");
   File.WriteAllText(Path.Combine(art,"library_hero.jpg"),"");
   var index=new GameIndex();
   index.Steam(library,client,new[]{library});index.Manual(exe);
   var game=index.Entries.Single();
   if(!RunningGames.Matches(game,exe)||!RunningGames.Matches(game,Path.Combine(installed,@"Binaries\Win64\Demo-Win64-Shipping.exe"))||
      RunningGames.Matches(game,client)||RunningGames.Matches(game,Path.Combine(installed,"Launcher.exe"))||
      RunningGames.Matches(game,Path.Combine(installed,"CrashReportClient.exe"))||
      RunningGames.Matches(game,Path.Combine(installed+"-old","Demo.exe")))
     throw new Exception("Game process match or helper exclusion");
   if(!File.Exists(game.Hero)||!File.Exists(game.Cover))throw new Exception("Steam artwork lookup");
   if(game.Resolve().FileName!="steam://rungameid/23"||!game.Resolve().UseShellExecute)throw new Exception("Steam protocol");
   if(game.Uninstall().FileName!="steam://uninstall/23")throw new Exception("Steam uninstall");
   game.Client=null;
   if(game.Uninstall().FileName!="ms-settings:appsfeatures")throw new Exception("Missing platform uninstall");
   if(game.Resolve().FileName!=exe||game.Resolve().WorkingDirectory!=installed||game.Resolve().UseShellExecute)throw new Exception("Client fallback");
   var epic=new GameIndex();
   var json=new System.Web.Script.Serialization.JavaScriptSerializer();
   File.WriteAllText(Path.Combine(root,"valid.item"),json.Serialize(new {bIsApplication=true,InstallLocation=installed,LaunchExecutable="Demo.exe",CatalogNamespace="A",CatalogItemId="B",AppName="C",DisplayName="Demo"}));
   File.WriteAllText(Path.Combine(root,"malformed.item"),"{bad");
   File.WriteAllText(Path.Combine(root,"escape.item"),json.Serialize(new {bIsApplication=true,InstallLocation=library,LaunchExecutable=@"..\Client.exe",DisplayName="Other"}));
   epic.Epic(root,client);
   if(epic.Entries.Single().Resolve().FileName!="com.epicgames.launcher://apps/A%3AB%3AC?action=launch&silent=true")throw new Exception("Epic protocol");
   if(epic.Entries.Single().Uninstall().FileName!="com.epicgames.launcher://store/library")throw new Exception("Epic library management");
   var offline=new GameIndex();offline.Standalone(installed);
   if(offline.Entries.Count!=0)throw new Exception("Utility listed as game");
   Directory.CreateDirectory(Path.Combine(installed,"Demo_Data"));offline.Standalone(installed);
   if(offline.Entries.Single().Resolve().FileName!=exe)throw new Exception("Standalone detection");
   var manual=new GameIndex();manual.Manual(exe);manual.Manual(exe);
   if(!manual.Entries.Single().Manual)throw new Exception("Manual deduplication");
   Console.WriteLine("PASS Steam, Epic, missing client fallback, local EXE, manual deduplication and invalid manifests");
 }
}
#endif
