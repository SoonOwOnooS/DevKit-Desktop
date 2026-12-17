using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Automation;
using System.Windows.Shapes;
using Path=System.IO.Path;

// Only requests successfully handed off by this launcher are considered recent.
internal sealed class LibraryPrefs {
 static readonly string file=Path.Combine(Engine.Root,"game-library.json");
 public List<string> Stars{get;set;}
 public List<string> Recent{get;set;}
 public bool Compact{get;set;}
 public LibraryPrefs(){Stars=new List<string>();Recent=new List<string>();}
 internal static LibraryPrefs Load(){
#if !TEST
   try{
     if(File.Exists(file)){
       var data=new JavaScriptSerializer().Deserialize<LibraryPrefs>(File.ReadAllText(file));
       if(data!=null&&data.Stars!=null&&data.Recent!=null)return data;
     }
   }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(InvalidOperationException){}
#endif
   return new LibraryPrefs();
 }
 internal bool Save(){
#if !TEST
   string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
     File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(this));
     if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
   }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
   finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
#endif
   return true;
 }
 internal bool Favorite(Game g){return Stars.Contains(g.Key,StringComparer.OrdinalIgnoreCase);}
 internal int Rank(Game g){return Recent.FindIndex(k=>String.Equals(k,g.Key,StringComparison.OrdinalIgnoreCase));}
 internal void Record(Game g){
   Recent.RemoveAll(k=>String.Equals(k,g.Key,StringComparison.OrdinalIgnoreCase));
   Recent.Insert(0,g.Key);
   if(Recent.Count>12)Recent.RemoveRange(12,Recent.Count-12);
 }
}

internal sealed partial class GameLibrary {
 const string Favorites="收藏",History="最近启动";
 readonly LibraryPrefs prefs=LibraryPrefs.Load();
 readonly Grid feature=new Grid{ClipToBounds=true,Margin=new Thickness(4,1,8,10),Visibility=Visibility.Collapsed};
 readonly Button layout;
 Game featured;
 TextBlock featureState;
 int artVersion;
 BitmapSource lastBanner;
 string lastBannerPath;
 void StorePrefs(){
   if(!prefs.Save())status.Text="暂时无法保存游戏库偏好，本次使用仍有效。";
 }
 void ToggleStar(Game g){
   if(scanning||pending.Contains(g.Key)||Hidden(g))return;
   bool prior=prefs.Favorite(g);
   if(prior)prefs.Stars.RemoveAll(k=>String.Equals(k,g.Key,StringComparison.OrdinalIgnoreCase));
   else prefs.Stars.Add(g.Key);
   tiles[g]=Tile(g,artwork[g]);
   BuildTabs();Filter(false);
   status.Text=g.Name+(prior?" 已取消收藏。":" 已加入收藏。");
   StorePrefs();
 }
 Button Star(Game g,bool dark){
   bool selected=prefs.Favorite(g);
   string color=selected?(dark?"#FFD7A3":"#B36A32"):(dark?"#FFF6EC":"#926F78");
   var icon=Theme.Icon("star",dark?19:17,color);
   if(selected)((System.Windows.Shapes.Path)((Grid)icon.Child).Children[0]).Fill=Theme.Ink(color);
   var b=Theme.Button(icon,(selected?"取消收藏 ":"收藏 ")+g.Name,dark?Theme.Ink("#54402B3B"):Brushes.Transparent,7,()=>ToggleStar(g));
   b.Width=b.Height=dark?34:28;b.VerticalAlignment=VerticalAlignment.Center;
   if(dark)b.BorderBrush=Theme.Ink("#6FFFF4E6");
   b.Click+=(s,e)=>e.Handled=true;return b;
 }
 void RecordStart(Game g){
   prefs.Record(g);StorePrefs();BuildTabs();
   if(filter==History)Filter(false);
 }
 void LayoutMode(){
   if(pending.Count>0||scanning){status.Text="操作完成后可切换视图。";return;}
   prefs.Compact=!prefs.Compact;
   foreach(var g in all)tiles[g]=Tile(g,artwork[g]);
   UpdateView();Filter();StorePrefs();
 }
 void UpdateView(){
   bool compact=prefs.Compact;
   layout.Content=Theme.Icon(compact?"all":"list",17,"#744654");
   layout.ToolTip=compact?"封面视图":"列表视图";
   AutomationProperties.SetName(layout,(string)layout.ToolTip);
   double w=scroll.ViewportWidth;
   if(w<=1)return;
   int columns=compact?1:Math.Max(1,(int)(w/219));
   shelf.ItemWidth=Math.Floor(w/columns);
   shelf.ItemHeight=compact?76:Math.Round(Math.Min(145,(shelf.ItemWidth-12)*.48))+68;
 }
 static BitmapSource Picture(string path,int width){
   if(!File.Exists(path))return null;
   using(var stream=File.OpenRead(path)){
     var b=new BitmapImage();b.BeginInit();b.StreamSource=stream;b.CacheOption=BitmapCacheOption.OnLoad;
     b.DecodePixelWidth=width;b.EndInit();b.Freeze();return b;
   }
 }
 static Border Rule(string color,double w,double h){
   return new Border{Width=w,Height=h,Background=Theme.Ink(color),VerticalAlignment=VerticalAlignment.Center};
 }
 static void Cut(FrameworkElement view,double amount){
   view.SizeChanged+=(s,e)=>{
     double x=e.NewSize.Width,y=e.NewSize.Height;
     if(x<2*amount||y<2*amount)return;
     var geom=new StreamGeometry();
     using(var ctx=geom.Open()){
       ctx.BeginFigure(new Point(amount,0),true,true);
       foreach(var p in new[]{new Point(x,0),new Point(x,y-amount),new Point(x-amount,y),new Point(0,y),new Point(0,amount)})ctx.LineTo(p,true,false);
     }
     geom.Freeze();view.Clip=geom;
   };
 }
 static StackPanel Line(){return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};}
 static Button Arrow(bool next,Action click){
   var b=Theme.Button(Theme.Icon(next?"next":"prev",16,"#FFF6EF"),next?"下一款":"上一款",Theme.Ink("#8F302030"),6,click);
   b.Width=b.Height=30;b.Margin=new Thickness(6,0,0,0);b.BorderBrush=Theme.Ink("#71FFE5CB");return b;
 }
 static void Corners(Grid panel){
   panel.Children.Add(new Border{Width=45,Height=9,Margin=new Thickness(16,9,0,0),BorderThickness=new Thickness(1,1,0,0),
     BorderBrush=Theme.Ink("#9AECD1AF"),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left,IsHitTestVisible=false});
   var bars=Line();bars.IsHitTestVisible=false;bars.Margin=new Thickness(0,12,20,0);bars.VerticalAlignment=VerticalAlignment.Top;bars.HorizontalAlignment=HorizontalAlignment.Right;
   for(int i=0;i<4;i++){
     var stripe=Rule(i==3?"#DF84D1CD":"#BDFFE6CC",4,8);stripe.Margin=new Thickness(2,0,2,0);stripe.RenderTransform=new SkewTransform(-30,0);bars.Children.Add(stripe);
   }
   panel.Children.Add(bars);
 }
 Game[] Picks(){
   return all.Where(g=>!Hidden(g)&&g.Hero!=null).OrderBy(g=>prefs.Rank(g)<0?100:prefs.Rank(g)).ThenBy(g=>prefs.Favorite(g)?0:1).ToArray();
 }
 readonly DispatcherTimer rotation=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(7)};
 Window hostWindow;
 Game displayed;
 bool rotating;
#if TEST
 bool simulateActive;
#endif
 bool CanRotate(){
   if(hostWindow==null||!feature.IsVisible||Atmosphere.Still||scanning||pending.Count!=0||
      hostWindow.WindowState==WindowState.Minimized||feature.IsMouseOver||feature.IsKeyboardFocusWithin||
      search.IsKeyboardFocusWithin||feature.IsMouseCaptureWithin)return false;
#if TEST
   if(simulateActive)return true;
#endif
   return hostWindow.IsActive;
 }
 void RestartRotation(){
   rotation.Stop();
   if(!rotating&&CanRotate()&&Picks().Length>1)rotation.Start();
 }
 void WindowActivity(object sender,EventArgs args){
   RestartRotation();
   if(!Watching)watch.Stop();
   else if(!watch.IsEnabled)WatchVisibility();
   else if(hostWindow.IsActive)TrackGames();
 }
 void ConnectRotation(){
   rotation.Tick+=(s,e)=>{
     rotation.Stop();
     if(CanRotate())PageFeature(1,true);
   };
   Loaded+=(s,e)=>{
     hostWindow=Window.GetWindow(this);
     if(hostWindow==null)return;
     hostWindow.Activated+=WindowActivity;hostWindow.Deactivated+=WindowActivity;
     hostWindow.StateChanged+=WindowActivity;Atmosphere.Changed+=RestartRotation;
     WatchVisibility();
     RestartRotation();
   };
   Unloaded+=(s,e)=>{
     rotation.Stop();
     if(hostWindow==null)return;
     hostWindow.Activated-=WindowActivity;hostWindow.Deactivated-=WindowActivity;
     hostWindow.StateChanged-=WindowActivity;Atmosphere.Changed-=RestartRotation;hostWindow=null;
   };
   feature.IsVisibleChanged+=(s,e)=>RestartRotation();
   feature.MouseEnter+=(s,e)=>rotation.Stop();
   feature.MouseLeave+=(s,e)=>RestartRotation();
   feature.IsKeyboardFocusWithinChanged+=(s,e)=>RestartRotation();
   search.IsKeyboardFocusWithinChanged+=(s,e)=>RestartRotation();
 }
 void PageFeature(int step,bool automatic=false){
   var options=Picks();
   if(options.Length<2)return;
   int index=Array.IndexOf(options,featured);
   featured=options[(index+step+options.Length)%options.Length];ShowFeature(automatic);
 }
 async void ShowFeature(bool automatic=false){
   rotation.Stop();
   int token=++artVersion;
   bool enabled=!prefs.Compact&&filter=="全部"&&search.Text.Trim().Length==0&&ActualHeight>=560;
   var picks=enabled?Picks():new Game[0];
   feature.Visibility=picks.Length>0?Visibility.Visible:Visibility.Collapsed;
   if(picks.Length==0){
     feature.Children.Clear();displayed=null;featureState=null;updateBanner=null;rotating=false;return;
   }
   if(!picks.Contains(featured))featured=picks[0];
   var g=featured;
   feature.Height=Math.Min(205,Math.Max(148,Math.Round(ActualHeight*.246)));
   // Keep the old art and its own actions live until the next file is decoded.
   rotating=true;
   BitmapSource art=lastBannerPath==g.Hero?lastBanner:null;
   if(art==null){
     try{art=await Task.Run(()=>Picture(g.Hero,1600));}
     catch(Exception){/* A stale cache entry falls back to the small cover. */}
     if(token!=artVersion)return;
     lastBannerPath=g.Hero;lastBanner=art=art??artwork[g];
   }
   if(automatic&&!CanRotate()){
     featured=displayed;rotating=false;RestartRotation();return;
   }
   var next=new Grid{Background=Theme.Ink("#462D40"),ClipToBounds=true};
   var image=new Image{Source=art,HorizontalAlignment=HorizontalAlignment.Stretch,Stretch=Stretch.UniformToFill};
   RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
   next.Children.Add(image);
   var fade=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,.07)};
   foreach(var stop in new[]{new GradientStop(Color.FromRgb(55,36,55),0),new GradientStop(Color.FromArgb(239,73,41,62),.29),new GradientStop(Color.FromArgb(36,65,40,62),.72),new GradientStop(Color.FromArgb(15,50,28,40),1)})fade.GradientStops.Add(stop);
   next.Children.Add(new Border{Background=fade});
   next.Children.Add(new Border{Background=Theme.Fade("#00311A27","#56311A27",90)});
   Corners(next);
   var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(30,4,0,0),MaxWidth=Math.Max(340,ActualWidth*.55)};
   next.Children.Add(stack);
   var tag=Line();stack.Children.Add(tag);
   var point=Rule("#96D5CC",6,6);point.RenderTransformOrigin=new Point(.5,.5);point.RenderTransform=new RotateTransform(45);tag.Children.Add(point);
   var kicker=Theme.Text(prefs.Rank(g)>=0?"最近启动":prefs.Favorite(g)?"我的收藏":"已安装",12,"#F6D8B7",true);kicker.Margin=new Thickness(10,0,12,0);tag.Children.Add(kicker);
   tag.Children.Add(Rule("#69E9C4B1",20,1));
   var platform=Theme.Text(g.Via,12,"#FFEFE1");platform.Margin=new Thickness(12,0,0,0);tag.Children.Add(platform);
   var title=Theme.Text(g.Name,g.Name.Length>24?23:29,"#FFFFFA",true);
   title.Margin=new Thickness(-1,5,0,15);title.TextTrimming=TextTrimming.CharacterEllipsis;title.ToolTip=g.Name;
   stack.Children.Add(title);
   var commands=Line();stack.Children.Add(commands);
   var run=Theme.Small("play","启动游戏",()=>Launch(g));run.Background=Theme.Fade("#FFF0CD","#FFD3A2",15);run.BorderBrush=Theme.Ink("#F6D8AB");run.Height=34;run.Margin=new Thickness(0,0,9,0);run.Uid="entry";
   commands.Children.Add(run);commands.Children.Add(Star(g,true));
   featureState=Theme.Text(pending.Contains(g.Key)?"处理中…":"",12,"#FFF4DD",true);featureState.Margin=new Thickness(12,0,0,0);commands.Children.Add(featureState);
   string label=kicker.Text;
   var runLabel=(TextBlock)((StackPanel)run.Content).Children[1];
   var normal=run.Background;
   updateBanner=active=>{
     kicker.Text=active?"运行中":label;
     runLabel.Text=active?"回到游戏":"启动游戏";
     run.ToolTip=runLabel.Text;
     AutomationProperties.SetName(run,runLabel.Text+" "+g.Name);
     run.Background=active?Theme.Fade("#E0FAED","#9ED8CB",15):normal;
     if(active)featureState.Text="";
   };
   updateBanner(Running(g));
   if(picks.Length>1){
     var controls=Line();controls.HorizontalAlignment=HorizontalAlignment.Right;controls.VerticalAlignment=VerticalAlignment.Bottom;controls.Margin=new Thickness(0,0,18,14);
     var number=Theme.Text((Array.IndexOf(picks,g)+1).ToString("00")+"  /  "+picks.Length.ToString("00"),12,"#FFF9EF",true);number.Margin=new Thickness(9,3,9,3);
     controls.Children.Add(new Border{Background=Theme.Ink("#9C352534"),Child=number,CornerRadius=new CornerRadius(5),VerticalAlignment=VerticalAlignment.Center});
     controls.Children.Add(Arrow(false,()=>PageFeature(-1)));controls.Children.Add(Arrow(true,()=>PageFeature(1)));next.Children.Add(controls);
   }
   // Keep at most two complete slides. The old image stays fully opaque
   // underneath the fade, so neither the panel nor its background flashes.
   while(feature.Children.Count>1)feature.Children.RemoveAt(0);
   var previous=feature.Children.Count==0?null:feature.Children[0];
   bool animate=previous!=null&&displayed!=g&&!Atmosphere.Still&&feature.IsVisible;
   displayed=g;
   if(!animate)feature.Children.Clear();
   feature.Children.Add(next);
   rotating=false;
   if(animate){
     previous.BeginAnimation(OpacityProperty,null);
     previous.IsHitTestVisible=false;
     commands.IsHitTestVisible=false;
     var fadeIn=new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(automatic?580:340)){
       EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop
     };
     fadeIn.Completed+=(s,e)=>{
       if(feature.Children.Contains(previous))feature.Children.Remove(previous);
       commands.IsHitTestVisible=true;
     };
     next.BeginAnimation(OpacityProperty,fadeIn);
   }
   RestartRotation();
 }
}
