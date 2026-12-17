using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Globalization;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Shapes;
using System.Windows.Input;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Path = System.IO.Path;
using Forms = System.Windows.Forms;
using Elements = System.Windows.Shapes;
using Brush = System.Windows.Media.Brush;
public class Tool {
 public string id, title, kind, examples, sample, label, intro, usage;
 public bool? available;
 public string[][] choices;
 public Dictionary<string,double[]> presets;
}
public class Reply {
 public bool ok;
 public string dir, message, error;
 public Tool[] tools;
 public Dictionary<string,string> versions;
}
internal class Desk {
 readonly Grid view;
 readonly Pad home;
 readonly Dictionary<string,Button> nav=new Dictionary<string,Button>();
 readonly Dictionary<string,Tool> tools;
 readonly DispatcherTimer animation=new DispatcherTimer();
 readonly Stopwatch watch=new Stopwatch();
 readonly Dictionary<string,string> destinations=new Dictionary<string,string>();
 bool Verifying{get{return id=="backup"&&Options.SelectedIndex==1;}}
 readonly Dictionary<string,Reply> recent=new Dictionary<string,Reply>();
 readonly Dictionary<string,string> inputs=new Dictionary<string,string>();
 readonly Dictionary<string,int> options=new Dictionary<string,int>();
 static readonly string[] names={"assets","web","media","motion","project","backup"};
 static readonly string[] presetIds={"settle","smooth","linear","rebound"};
 readonly string[] icons={"\uEB9F","\uE774","\uE714","\uE9D9","\uE8B7","\uE74E"};
 string id="",result;
 bool switching=false,busy=false;
 double[] coords;
 int dragging=-1;
 Tool Current { get{return tools[id];} }
 T Get<T>(string name) where T:FrameworkElement {return (T)view.FindName(name);}
 Button B(string name){return Get<Button>(name);}
 TextBlock T(string name){return Get<TextBlock>(name);}
 TextBox Input {get{return Get<TextBox>("Source");}}
 ComboBox Options {get{return Get<ComboBox>("Choice");}}
 ComboBox Preset {get{return Get<ComboBox>("Preset");}}
 Slider Duration {get{return Get<Slider>("Duration");}}
 Canvas Chart {get{return Get<Canvas>("Chart");}}
 static Brush Color(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
 static Visibility Show(bool yes){return yes?Visibility.Visible:Visibility.Collapsed;}
 static string Quote(string s){return "'"+s.Replace("'","''")+"'";}
 static string Num(double x){return x.ToString("0.###", CultureInfo.InvariantCulture);}
 static Reply Run(params string[] args){
   using(var p=Process.Start(Engine.StartInfo(args,true))){
     var err=p.StandardError.ReadToEndAsync();
     string output=p.StandardOutput.ReadToEnd();
     p.WaitForExit();
     if(String.IsNullOrWhiteSpace(output))throw new Exception(err.Result.Length>0?err.Result:"未收到本机工具返回的数据。");
     var r=new JavaScriptSerializer().Deserialize<Reply>(output);
     if(!r.ok||p.ExitCode!=0)throw new Exception(r.error??err.Result);
     return r;
   }
 }
 static readonly Lazy<Task<Dictionary<string,Tool>>> toolList=new Lazy<Task<Dictionary<string,Tool>>>(()=>Task.Run(()=>Run("list","--json").tools.ToDictionary(x=>x.id)));
 internal static Task<Dictionary<string,Tool>> ToolList{get{return toolList.Value;}}
 internal static string QueryCommand(Tool tool){
   var exe="& "+Quote(Path.Combine(Engine.Root,"dk.exe"));
   if(tool==null)return exe+" list --json";
   if(tool.available==true)return exe+" help "+Quote(tool.id)+" --json";
   // Older installations only support list. It also reports missing modules.
   return "("+exe+" list --json | ConvertFrom-Json).tools | Where-Object id -eq "+Quote(tool.id)+" | ConvertTo-Json -Depth 8";
 }
 readonly Action<string,string> navigate;
 internal Grid Root {get{return view;}}
 internal bool Busy {get{return busy;}}
#if TEST
 internal void ClickTab(string id){
    var b=nav[id];if(!b.IsEnabled||!b.IsVisible)throw new Exception("Tab unavailable: "+id);
    b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
 }
#endif
 internal bool MoveTab(int step){
    if(busy)return false;
    string key=names[(Array.IndexOf(names,id)+step+names.Length)%names.Length];
    var b=nav[key];if(!b.IsEnabled||!b.IsVisible)return false;
    b.Focus();Route(key,null);Atmosphere.Selection();return true;
 }
 internal string Active {get{return id;}}
 internal void Suspend(){animation.Stop();watch.Stop();}
 internal Desk(Action<string,string> navigateTo=null){
   navigate=navigateTo??Route;
   using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("View.xaml"))
    view=(Grid)System.Windows.Markup.XamlReader.Load(stream);
   Get<Border>("SideHead").Background=new ImageBrush(Theme.Art("bar"));Get<StackPanel>("SideLogo").Children.Add(Theme.Text("实用工具",19,"#FFFFFF",true));
   tools=ToolList.GetAwaiter().GetResult();
   for(int i=0;i<names.Length;i++){
     string k=names[i]; var item=new StackPanel{Orientation=Orientation.Horizontal};
     item.Children.Add(new Border{Child=Theme.Icon(k,17,"#8E5348"),Width=27,Margin=new Thickness(-6,0,7,0)});
     item.Children.Add(new TextBlock{Text=tools[k].title});
     Button btn=new Button{Content=item,Height=44,Margin=new Thickness(0,2,0,2),HorizontalContentAlignment=HorizontalAlignment.Left};
     btn.Click+=(o,e)=>Route(k,null); // Tabs share one shell history entry.
     nav[k]=btn;Get<StackPanel>("Nav").Children.Add(btn);
   }
   B("Browse").Click+=(o,e)=>Browse();
   if(navigateTo==null){home=new Pad(false,Route);Get<Grid>("Welcome").Children.Add(home.Root);}
   B("AI").Click+=(o,e)=>navigate("ai",null);
   B("Studio").Click+=(o,e)=>navigate("studio",null);
   B("AssetStudio").Click+=(o,e)=>navigate("studio",Input.Text.Trim().Trim('"'));
   B("Home").Click+=(o,e)=>Open(Engine.Root);
   B("Examples").Click+=(o,e)=>Open(Current.examples);
   B("Open").Click+=(o,e)=>Open(result);
   B("Go").Click+=async(o,e)=>await Submit(false);
   B("Health").Click+=async(o,e)=>await Submit(true);
   B("Copy").Click+=(o,e)=>Copy(B("Copy"),Command());
   B("CopyCss").Click+=(o,e)=>Copy(B("CopyCss"),"transition: transform "+Num(Duration.Value)+"ms cubic-bezier("+String.Join(", ",coords.Select(Num))+");");
   B("Change").Click+=(o,e)=>{string d=ChooseDirectory("输出目录");if(d!=null){destinations[id]=d;Refresh();}};
   Options.SelectionChanged+=(o,e)=>Refresh();
   Input.TextChanged+=(o,e)=>Refresh();
   Input.PreviewDragOver+=(o,e)=>{e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)&&Current.kind!="name"?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
   Input.PreviewDrop+=(o,e)=>{var paths=e.Data.GetData(DataFormats.FileDrop) as string[];if(paths!=null&&paths.Length>0&&Current.kind!="name")Input.Text=paths[0];e.Handled=true;};
   ConfigureMotion();
   Select("assets");Route("home",null);
 }
 internal static string Adapter="";
 static async void CheckHealth(){try{var r=await Task.Run(()=>Run("doctor","--json"));MessageBox.Show((Adapter!=""?"角色渲染     "+Adapter+"\n":"")+String.Join("\n",r.versions.Select(pair=>pair.Key+"     "+pair.Value)),"本机环境");}catch(Exception ex){MessageBox.Show(ex.Message,"DevKit");}}
 internal static void Utility(string key){
   if(key=="folder"){Process.Start("explorer.exe",Engine.Quote(Engine.Root));return;}
   if(key=="guide"){try{Process.Start(new ProcessStartInfo("notepad.exe","\""+Path.Combine(Engine.Root,"README.md")+"\""){UseShellExecute=false});}catch(Exception e){MessageBox.Show(e.Message,"DevKit");}return;}
   if(key=="health")CheckHealth();
 }
 internal void Route(string key,string file){
   if(busy)return;
   bool showHome=key=="home";
   Get<Grid>("Welcome").Visibility=Show(showHome);
   Get<Grid>("Tools").Visibility=Show(!showHome);
   if(view.IsLoaded&&home!=null)Atmosphere.Reveal(Get<Grid>(showHome?"Welcome":"Tools"));
   if(showHome){animation.Stop();watch.Stop();return;}
   if(key!="motion")Suspend();
   Select(key);
   if(key=="motion"&&!watch.IsRunning){watch.Start();animation.Start();}
   if(!String.IsNullOrEmpty(file))Input.Text=file;
 }
 async void Copy(Button b,string text) {
   object original=b.Content;
   b.IsEnabled=false;
   try{Clipboard.SetText(text);b.Content="已复制";}catch{b.Content="重试";}
   await Task.Delay(1100);b.Content=original;b.IsEnabled=true;
 }
 void Open(string dir){
   try{if(!Directory.Exists(dir))throw new Exception("目录暂不可用。");Process.Start(new ProcessStartInfo(dir){UseShellExecute=true});}
   catch(Exception e){SetStatus("打开失败",e.Message,null);}
 }
 string ChooseDirectory(string caption){
   using(var d=new Forms.FolderBrowserDialog{Description=caption,ShowNewFolderButton=true}){
    return d.ShowDialog()==Forms.DialogResult.OK?d.SelectedPath:null;
   }
 }
 void Browse(){
   if(Current.kind=="folder"){string dir=ChooseDirectory(Verifying?"选择包含 manifest.json 的快照目录":"选择待备份的项目");if(dir!=null)Input.Text=dir;return;}
   var dialog=new Microsoft.Win32.OpenFileDialog{CheckFileExists=true,Filter=id=="web"?"HTML|*.html;*.htm":id=="assets"?"图片与 PSD|*.psd;*.jpg;*.jpeg;*.png;*.webp":"视频|*.mp4;*.webm;*.mkv;*.mov;*.m4v"};
   if(dialog.ShowDialog()==true)Input.Text=dialog.FileName;
 }
 void Select(string key){
   if(busy||id==key)return;
   switching=true;
   var previous=id;
   if(id!=""){inputs[id]=Input.Text;options[id]=Options.SelectedIndex;}
   id=key;
   foreach(var pair in nav){
    bool selected=pair.Key==key;var b=pair.Value;
    b.Background=Color(selected?"#FBEBDC":"#FFFEFC");b.BorderBrush=Color(selected?"#E5C9A9":"#FFFEFC");
    b.Foreground=Color(selected?"#8B4143":"#684B43");
   }
   T("Points").Visibility=Show(id=="motion");T("Heading").Text=Current.title;Get<Expander>("More").IsExpanded=false;B("CopyCss").Visibility=Show(id=="motion");
   T("Intro").Text=Current.intro;
   T("Prompt").Text=Current.label;
   T("OptionName").Text=id=="project"?"模板":id=="backup"?"操作":"提取数量";
   B("Browse").Visibility=Show(Current.kind!="name");
   Get<StackPanel>("Form").Visibility=Show(id!="motion");
   Get<Grid>("Motion").Visibility=Show(id=="motion");
   Get<DockPanel>("Options").Visibility=Show(Current.choices!=null);
   Options.Items.Clear();
   if(Current.choices!=null){
    foreach(var pair in Current.choices)Options.Items.Add(pair[1]);
    Options.SelectedIndex=options.ContainsKey(id)?options[id]:0;
   }
   Input.Text=inputs.ContainsKey(id)?inputs[id]:"";
   B("Go").Content=id=="motion"?"导出曲线":id=="project"?"创建项目":id=="backup"?"创建快照":id=="media"?"提取画面":"开始检查";
   SetStatus("等待运行",id=="motion"?"拖动两个控制点调整速度，点击暂停或继续预览。":id=="project"?"输入新项目名。已有同名文件夹时会停止。":id=="web"?"仅检查可信的本地页面。运行时会执行页面脚本，生成两种尺寸的截图。":"可直接拖入"+(id=="backup"?"文件夹":"文件")+"，结果会保存到独立目录。",null);
   switching=false;Refresh();
   if(view.IsVisible&&previous!=""){
     var scroll=Get<ScrollViewer>("ToolScroll");scroll.ScrollToTop();
     Atmosphere.Shift(Get<StackPanel>("ToolBody"),0,Array.IndexOf(names,key)>Array.IndexOf(names,previous)?10:-10);
   }
   if(id=="motion"){watch.Restart();B("Pause").Content="暂停";animation.Start();Draw();}
   else {animation.Stop();watch.Stop();}
 }
 string[] Args(){
   var args=new List<string>{id};
   if(id=="motion"){args.Add(String.Join(",",coords.Select(Num)));args.Add(Num(Duration.Value));}
   else{
     args.Add(Input.Text.Trim().Trim('"'));
     if(Current.choices!=null&&Options.SelectedIndex>=0)args.Add(Current.choices[Options.SelectedIndex][0]);
   }
   if(!Verifying&&destinations.ContainsKey(id)){args.Add("--out");args.Add(destinations[id]);}
   args.Add("--json");
   return args.ToArray();
 }
 string Command(){return "& "+Quote(Path.Combine(Engine.Root,"dk.exe"))+" "+String.Join(" ",Args().Select((a,i)=>i==0||a=="--out"||a=="--json"?a:Quote(a)));}
 void Refresh(){
   if(switching||id=="")return;
   var dir=destinations.ContainsKey(id)?destinations[id]:Path.Combine(Engine.Root,id=="backup"?"backups":id=="project"?"projects":"reports");
   T("Output").Text=destinations.ContainsKey(id)?new DirectoryInfo(dir).Name:(id=="backup"?"项目备份":id=="project"?"我的项目":"工具箱报告");T("Output").ToolTip=dir;B("AssetStudio").Visibility=Show(id=="assets"&&File.Exists(Input.Text.Trim().Trim('"')));
   if(id=="backup"){
     B("Go").Content=Verifying?"校验快照":"创建快照";T("Prompt").Text=Verifying?"快照目录（含 manifest.json）":Current.label;
     T("Intro").Text=Verifying?"读取清单并核对目录内的文件，不修改任何文件。":Current.intro;
   }
   B("Change").Visibility=Get<StackPanel>("TargetInfo").Visibility=Show(!Verifying);
   var command=Command();
   if(!busy&&T("CommandText").Text!=command){
     Reply previous;
     if(recent.TryGetValue(command,out previous))SetStatus("上次完成 · "+Current.title,previous.message,previous.dir);
     else if(result!=null||id=="backup")SetStatus("等待运行",Verifying?"选择包含 files 和 manifest.json 的快照目录。":Current.intro,null);
   }
   T("CommandText").Text=command;
   B("Go").IsEnabled=!busy&&(id=="motion"||!String.IsNullOrWhiteSpace(Input.Text));
 }
 void SetStatus(string label,string detail,string dir){
   T("Status").Text=label;T("Detail").Text=detail;
   T("Status").Foreground=Color(label.Contains("失败")?"#AF3F30":label.Contains("完成")?"#38735A":"#533632");
   result=dir;B("Open").IsEnabled=dir!=null;B("Open").ToolTip=dir;
 }
 async Task Submit(bool doctor){
   if(busy)return;
   var args=doctor?new[]{"doctor","--json"}:Args();
   busy=true;Get<StackPanel>("Nav").IsEnabled=Get<StackPanel>("Form").IsEnabled=Get<Grid>("Motion").IsEnabled=B("Change").IsEnabled=B("Health").IsEnabled=false;
   SetStatus("运行中",doctor?"正在读取本机组件版本…":"正在处理 "+Current.title+"…",null);
   Refresh();
   try{
    Reply r=await Task.Run(()=>Run(args));
    if(doctor)SetStatus("环境检查完成",String.Join("   ·   ",r.versions.Select(z=>z.Key+" "+z.Value)),null);
    else {recent[Command()]=r;SetStatus(Current.title+"已完成",r.message,r.dir);}
   }catch(Exception e){SetStatus("运行失败",e.Message,null);}
   finally{busy=false;Get<StackPanel>("Nav").IsEnabled=Get<StackPanel>("Form").IsEnabled=Get<Grid>("Motion").IsEnabled=B("Change").IsEnabled=B("Health").IsEnabled=true;Refresh();}
 }
 void ConfigureMotion(){
   foreach(string text in new[]{"先快后缓","平滑起止","线性","轻微回弹"})Preset.Items.Add(text);
   Preset.Items.Add(new ComboBoxItem{Content="自定义",IsEnabled=false});
   Preset.SelectionChanged+=(o,e)=>{
     int i=Preset.SelectedIndex;
     if(i<0||i>=presetIds.Length)return;
     coords=(double[])tools["motion"].presets[presetIds[i]].Clone();
     Draw();Refresh();
   };
   Preset.SelectedIndex=0;
   Duration.ValueChanged+=(o,e)=>{Draw();Refresh();};
   Chart.MouseLeftButtonDown+=(o,e)=>{
    var p=e.GetPosition(Chart);
    for(int j=0;j<4;j+=2)if((p-Coord(j)).Length<15){dragging=j;Chart.CaptureMouse();break;}
   };
   Chart.MouseMove+=(o,e)=>{if(dragging>=0)MoveHandle(dragging,e.GetPosition(Chart));};
   Chart.MouseLeftButtonUp+=(o,e)=>Chart.ReleaseMouseCapture();
   Chart.LostMouseCapture+=(o,e)=>dragging=-1;
   B("Pause").Click+=(o,e)=>{if(watch.IsRunning){watch.Stop();animation.Stop();B("Pause").Content="继续";}else{watch.Start();animation.Start();B("Pause").Content="暂停";}};
   animation.Interval=TimeSpan.FromMilliseconds(16);
   animation.Tick+=(o,e)=>{
    double ms=Duration.Value,cycle=ms+370,t=watch.Elapsed.TotalMilliseconds%(cycle*2),x=Math.Min(1,(t%cycle)/ms),y=Progress(x);
    double u=t>=cycle?1-y:y;
    Get<Ellipse>("Marker").RenderTransform=new TranslateTransform(u*Math.Max(0,Get<Grid>("Track").ActualWidth-14),0);
   };
 }
 void MoveHandle(int i,Point p){
   coords[i]=Math.Round(Math.Min(1,Math.Max(0,(p.X-18)/194)),3);
   coords[i+1]=Math.Round(Math.Min(1.33,Math.Max(-.24,(161-p.Y)/112)),3);
   Preset.SelectedIndex=4;Draw();Refresh();
 }
 static double Cubic(double t,double a,double b){return 3*(1-t)*(1-t)*t*a+3*(1-t)*t*t*b+t*t*t;}
 double Progress(double x){
   if(x<=0||x>=1)return x;
   double lo=0,hi=1;
   for(int i=0;i<35;i++){double m=(lo+hi)*.5;if(Cubic(m,coords[0],coords[2])<x)lo=m;else hi=m;}
   return Cubic((lo+hi)*.5,coords[1],coords[3]);
 }
 Point Coord(int i){return new Point(18+194*coords[i],161-112*coords[i+1]);}
 void Line(Point a,Point b,Brush c,double w){
   Chart.Children.Add(new Line{X1=a.X,Y1=a.Y,X2=b.X,Y2=b.Y,Stroke=c,StrokeThickness=w});
 }
 void Draw(){
   if(coords==null)return;
   T("Points").Visibility=Show(id=="motion");T("Points").Text=String.Join("   ",coords.Select(Num));
   T("Ms").Text=Num(Duration.Value)+" ms";
   var start=new Point(18,161);var end=new Point(212,49);var a=Coord(0);var b=Coord(2);
   var grid=Color("#E9D8C6");var handle=Color("#BB8153");var ink=Color("#803B46");
   Chart.Children.Clear();
   for(int i=0;i<=4;i++){
    double x=18+194*i/4d,y=161-112*i/4d;
    Line(new Point(x,49),new Point(x,161),grid,1);
    Line(new Point(18,y),new Point(212,y),grid,1);
   }
   Line(start,a,handle,1.8);Line(end,b,handle,1.8);
   var curve=new PathFigure(start,new PathSegment[]{new BezierSegment(a,b,end,true)},false);
   Chart.Children.Add(new Elements.Path{Data=new PathGeometry(new[]{curve}),Stroke=ink,StrokeThickness=3});
   foreach(Point p in new[]{a,b}){
    var circle=new Ellipse{Width=15,Height=15,Fill=ink,Stroke=Brushes.White,StrokeThickness=2,Cursor=Cursors.Hand};
    Canvas.SetLeft(circle,p.X-7.5);Canvas.SetTop(circle,p.Y-7.5);Chart.Children.Add(circle);
   }
 }
#if TEST
 void Render(string path){SaveView(view,850,580,path);}
 internal static void Snapshot(Grid view,string dir,string name){
   int w=(int)view.ActualWidth,h=(int)view.ActualHeight;
   var img=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
   img.Render(view);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(img));
   using(var f=File.Create(Path.Combine(dir,name+".png")))encoder.Save(f);
 }
 static void SaveView(Grid view,int w,int h,string path){
   var size=new Size(w,h);
   view.Measure(size);view.Arrange(new Rect(size));view.UpdateLayout();
   var img=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
   img.Render(view);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(img));
   using(var file=File.Create(path))encoder.Save(file);
 }
 async Task Film(string dir){
   Atmosphere.Still=false;
   var size=new Size(850,580);view.Measure(size);view.Arrange(new Rect(size));view.UpdateLayout();
   var pixels=new byte[850*580*4];int frames=270;
   var meta=new System.Diagnostics.Stopwatch();
   using(var f=File.Create(Path.Combine(dir,"panel.bgra"))){
    for(int i=0;i<frames;i++){
      double t=i/30.0;
      Func<double,double,double> blend=(start,duration)=>{double a=Math.Max(0,Math.Min(1,(t-start)/duration));return a*a*(3-2*a);};
      double a1=blend(1.23,.54),a2=blend(2.23,.7),a3=blend(3.09,.65),a4=blend(4.78,.89),a5=blend(6.53,.88);
      var cursor=new Point(226+293*a1+246*a2-520*a3+438*a4-470*a5,282-116*a1-64*a2+170*a3-175*a4+182*a5);
      home.portrait.PreviewPointer(cursor,i==56||i==186);
      Func<double,double> ease=a=>1-Math.Pow(1-Math.Min(1,Math.Max(0,a/.34)),3.3);
      home.wheel.TestPosition(1+ease(t-.68)+ease(t-1.3)+ease(t-3.3)+ease(t-4)+ease(t-4.5)-ease(t-6.8)+ease(t-7.76));
      meta.Start();await home.portrait.Refresh(i/30.0);meta.Stop();
      view.UpdateLayout();
      var shot=new RenderTargetBitmap(850,580,96,96,PixelFormats.Pbgra32);
      shot.Render(view);
      var overlay=new DrawingVisual();using(var g=overlay.RenderOpen()){
        g.PushTransform(new TranslateTransform(cursor.X,cursor.Y+58));
        int age=i<186?i-56:i-186;
        if(age>=0&&age<11)g.DrawEllipse(null,new Pen(new SolidColorBrush(System.Windows.Media.Color.FromArgb((byte)(230-20*age),255,250,233)),2),new Point(0,0),5+age*1.8,5+age*1.8);
        g.DrawGeometry(Theme.Ink("#49313F"),new Pen(Brushes.White,1.4),Geometry.Parse("M0,0 L1,19 6,14 10,22 14,20 10,12 17,12Z"));g.Pop();
      }
      shot.Render(overlay);shot.CopyPixels(pixels,850*4,0);f.Write(pixels,0,pixels.Length);shot.Clear();
      if(i%30==0)Console.WriteLine(i+" live frames");
    }
   }
   home.portrait.Release();
   Console.WriteLine("Render ms/frame "+meta.Elapsed.TotalMilliseconds/frames);
 }
 void Check(string output){
   Render(Path.Combine(output,"home.png"));
   SaveView(view,850,580,Path.Combine(output,"small.png"));SaveView(view,1450,800,Path.Combine(output,"wide.png"));
   home.wheel.Verify();
   for(int i=-28;i<=28;i++){home.wheel.TestPosition(i/5.0);view.UpdateLayout();home.wheel.Verify();}
   home.wheel.TestPosition(1);home.wheel.TestSettle();
   home.SwitchStyle();Render(Path.Combine(output,"flat.png"));home.wheel.Verify();home.SwitchStyle();

   var q=new Quick();
   SaveView(q.pad.Root,Quick.W,Quick.H,Path.Combine(output,"quick.png"));
   if(Pad.Resolve("demo.mov")!="media"||Pad.Resolve("demo.psd")!="assets"||Pad.Resolve("demo.log")!="ai")throw new Exception("routing");
   q.pad.wheel.Verify();q.CheckCatalog();SaveView(q.pad.Root,Quick.W,Quick.H,Path.Combine(output,"all.png"));q.CheckSwitch();q.Close();Route("assets",null);
   foreach(string k in names){Select(k);if(T("Heading").Text!=tools[k].title)throw new Exception(k);}
   Select("assets");Input.Text=Current.sample;destinations[id]=output;Refresh();
   var r=Run(Args());SetStatus("图像与 PSD 已完成",r.message,r.dir);
   Render(Path.Combine(output,"native-assets.png"));
   Select("motion");Duration.Value=480;MoveHandle(0,new Point(64.56,70.28));
   if(coords[0]!=.24||coords[1]!=.81)throw new Exception("Drag");
   destinations[id]=output;Refresh();var motion=Run(Args());
   var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(motion.dir,"curve.json")));
   var progress=(System.Collections.IList)data["progress"];
   if((int)data["durationMs"]!=480||progress.Count!=101)throw new Exception("Curve length");
   for(int i=0;i<=100;i++)if(Math.Abs(Convert.ToDouble(progress[i])-Progress(i/100.0))>1e-7)throw new Exception("Curve mismatch");
   Preset.SelectedIndex=1;Preset.SelectedIndex=0;destinations.Remove(id);Refresh();
   Get<Ellipse>("Marker").RenderTransform=new TranslateTransform(143,0);
   Render(Path.Combine(output,"native-motion.png"));animation.Stop();
   foreach(string tool in new[]{"media","web","project","backup"}){
     Select(tool);destinations[id]=output;
     Input.Text=tool=="project"?"Demo-"+Guid.NewGuid().ToString("N"):Current.sample;Refresh();
     var actual=Run(Args());if(!Directory.Exists(actual.dir))throw new Exception("Tool result "+tool);
     recent[Command()]=actual;
     if(tool=="backup"){
       Options.SelectedIndex=1;Input.Text=actual.dir;Refresh();
       if(!Verifying||Args().Contains("--out")||!Run(Args()).ok)throw new Exception("Audit snapshot");
     }
     Console.WriteLine("PASS native "+id+" "+actual.message);
   }
   Select("project");if(!B("Open").IsEnabled||result==null)throw new Exception("Result lost on navigation");

   Console.WriteLine("PASS desktop binding, native preview, input, output, control points and 101 samples");
 }
#endif
 [STAThread] static int Main(string[] args){
   try{
#if TEST
    if(args.Length==1&&args[0]=="--game-fixture"){Console.ReadLine();return 0;}
#endif
    if(args.Length==1&&args[0]=="--games-list")return GameIndex.Report();
    AppContext.SetSwitch("Switch.System.Windows.Input.Stylus.EnablePointerSupport",true);
    var app=new Application();
#if TEST
    app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
    if(args.Length>1&&args[1]=="--perf"){int rc=0;app.Dispatcher.InvokeAsync(async delegate {try{await FrameReport.Run(args.Length>2?args[2]:"default");}catch(Exception ex){Console.Error.WriteLine(ex);rc=1;}finally{app.Shutdown();}});app.Run();return rc;}
    if(args.Length>1&&args[1]=="--brush-perf"){int rc=0;app.Dispatcher.InvokeAsync(async delegate {try{Wheel.CheckNative=true;await new Quick().CheckBrushPerformance(args[0]);}catch(Exception ex){Console.Error.WriteLine(ex);rc=1;}finally{app.Shutdown();}});app.Run();return rc;}
    if(args.Length>1&&args[1]=="--paint"){int rc=0;app.Dispatcher.InvokeAsync(async delegate {try{await new Quick().CheckPaint(args[0]);}catch(Exception ex){Console.Error.WriteLine(ex);rc=1;}finally{app.Shutdown();}});app.Run();return rc;}
    if(args.Length>1&&args[1]=="--pet"){int rc=0;app.Dispatcher.InvokeAsync(async delegate {try{await new Quick().CheckPet(args[0]);}catch(Exception ex){Console.Error.WriteLine(ex);rc=1;}finally{app.Shutdown();}});app.Run();return rc;}
    var desk=new Desk();
    if(args.Length>1&&args[1]=="--cadence"){int rc=0;app.Dispatcher.InvokeAsync(async delegate {try{await EnglishSpeech.CheckCadence();}catch(Exception ex){Console.Error.WriteLine(ex);rc=1;}finally{app.Shutdown();}});app.Run();return rc;}
    if(args.Length>1&&args[1]=="--game-check"){GameLibrary.CheckIndex(args[0]);return 0;}
    if(args.Length>1&&args[1]=="--feedback"){Atmosphere.CheckFeedback();return 0;}
    if(args.Length>1&&args[1]=="--alignment"){
       Pins.Toggle("studio");Pins.Toggle("ai");Pins.Toggle("games");Pins.Toggle("paint");
       var q=new Quick();q.pad.wheel.TestPosition(2);q.pad.wheel.TestSettle();
       SaveView(q.pad.Root,982,735,Path.Combine(args[0],"home-alignment.png"));
       q.pad.wheel.Verify();
       SaveView(q.pad.Root,850,580,Path.Combine(args[0],"home-compact.png"));
       q.pad.wheel.Verify();
       q.pad.wheel.TestPosition(0);q.pad.wheel.TestSettle();
       foreach(var size in new[]{new Size(1044,752),new Size(776,585),new Size(1536,864)}){
         SaveView(q.pad.Root,(int)size.Width,(int)size.Height,Path.Combine(args[0],"launch-"+size.Width+".png"));
         q.pad.wheel.Verify();
       }
       q.Close();return 0;
    }
    if(args.Length>1&&args[1]=="--atlas"){
       var q=new Quick();SaveView(q.pad.Root,880,610,Path.Combine(args[0],"atlas-preview.png"));
       q.pad.wheel.Bake(Path.Combine(args[0],"launch.cards"));q.Close();return 0;
    }
    if(args.Length>1&&args[1]=="--layout"){int rc=0;app.Dispatcher.InvokeAsync(async delegate {try{await new Quick().VerifyLayout(args[0]);}catch(Exception ex){Console.Error.WriteLine(ex);rc=1;}finally{app.Shutdown();}});app.Run();return rc;}
    if(args.Length>1&&args[1]=="--probe"){int rc=0;app.Dispatcher.InvokeAsync(async delegate {try{await new Quick().Probe(args[0]);}catch(Exception ex){Console.Error.WriteLine(ex);rc=1;}finally{app.Shutdown();}});app.Run();return rc;}
    if(args.Length>1&&args[1]=="--film"){int result=0;app.Dispatcher.InvokeAsync(async delegate {try{await desk.Film(args[0]);}catch(Exception ex){Console.Error.WriteLine(ex);result=1;}finally{app.Shutdown();}});app.Run();return result;}
    desk.Check(args[0]);
    if(args.Length>1&&args[1]=="--ai"){
      int status=0;
      app.Dispatcher.InvokeAsync(async delegate{
        try{await new AiPage().Check(Path.Combine(args[0],"local-ai.png"));}
        catch(Exception ex){Console.Error.WriteLine(ex);status=1;}
        finally{app.Shutdown();}
      });
      app.Run();return status;
    }
#else
    Atmosphere.Init();
    using(var session=new SingleSession())return session.Run(app,args);
#endif
#if TEST
    return 0;
#endif
   }catch(Exception e){
#if TEST
    Console.Error.WriteLine(e);
#else
    MessageBox.Show(e.GetBaseException().Message,"DevKit",MessageBoxButton.OK,MessageBoxImage.Error);
#endif
    return 1;
   }
 }
}
