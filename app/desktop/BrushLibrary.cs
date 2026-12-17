using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Data;
using Microsoft.Win32;

internal sealed partial class PaintPage {
 static string PaintFolder{
   get{
#if TEST
     return Path.Combine(Environment.GetCommandLineArgs()[1],"test-ink");
#else
     return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DevKit","Paint");
#endif
   }
 }
 readonly List<BrushTip> tips=new List<BrushTip>(),recentTips=new List<BrushTip>();
 readonly HashSet<string> folded=new HashSet<string>();
 readonly Image brushExample=new Image{Width=83,Height=24,Stretch=Stretch.Fill};
 readonly TextBlock tipName=Label("圆头",12,true);
 readonly Dictionary<BrushTip,BitmapSource> previews=new Dictionary<BrushTip,BitmapSource>();
 readonly TextBlock adjustHint=Label("",12,true);
 bool sizing,resized;
 Point sizeStart;
 double size0,hard0;
 void AddTip(string group,string name,string kind,int diameter,int hardness,int density,double aspect=1,double angle=0){
   tips.Add(new BrushTip{name=name,group=group,kind=kind,diameter=diameter,hardness=hardness,density=density,aspect=aspect,angle=angle});
 }
 void InitLibrary(StackPanel host){
   AddTip("基础","标准圆头","round",26,68,85);
   AddTip("基础","硬边圆头","round",18,100,100);
   AddTip("基础","柔边圆头","round",74,0,75);
   AddTip("基础","喷枪","mist",125,2,32);
   AddTip("勾线","压感细线","round",5,100,100);
   AddTip("勾线","倾斜扁锋","flat",26,96,96,.35,38);
   AddTip("勾线","石墨铅笔","pencil",9,75,95);
   AddTip("质感","干刷","bristle",42,72,97,.7,14);
   AddTip("质感","粉彩","chalk",37,62,94);
   AddTip("质感","漫画网点","dots",63,100,100);
   brush=tips[0];recentTips.Add(brush);
   AddTip("形状","方头","square",32,100,100);
   AddTip("形状","菱形","diamond",36,100,100);
   AddTip("形状","椭圆","oval",38,85,95,.48,0);
   AddTip("形状","叶锋","leaf",42,94,92,.42,32);
   AddTip("形状","排线","rake",42,100,88);
   AddTip("形状","星芒","spark",46,98,100);tips.Last().spacing=1.14;
   ShapeBar(host);
   var row=new DockPanel{Margin=new Thickness(7,0,5,0)};
   Add(row,Theme.Icon("paint",16,"#874A58"),Dock.Left);
   Add(row,Theme.Icon("next",14,"#87505C"),Dock.Right);
   Add(row,brushExample,Dock.Right);tipName.Margin=new Thickness(6,0,4,0);row.Children.Add(tipName);
   var pick=Theme.Button(row,"笔刷库  F6  ·  右键拖动调整笔径和硬度",Theme.Ink("#F6EAE6"),4,()=>BrushPanel(null));
   pick.Height=35;pick.Margin=new Thickness(0,0,0,5);host.Children.Add(pick);
   RenderOptions.SetBitmapScalingMode(brushExample,BitmapScalingMode.HighQuality);
   ShowTip();
   var guide=new Border{Child=adjustHint,Padding=new Thickness(10,5,10,5),CornerRadius=new CornerRadius(4),Background=Theme.Ink("#FCFFF9F4"),
     HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,17),Visibility=Visibility.Hidden,IsHitTestVisible=false};
   view.Children.Add(guide);sizingGuide=guide;
   string folder=Path.Combine(PaintFolder,"Brushes");
   if(Directory.Exists(folder))foreach(var dir in Directory.GetDirectories(folder,"pack-*")){
     try{if(File.Exists(Path.Combine(dir,"tips.json")))tips.InsertRange(0,ReadTips(dir));}
     catch(Exception){Say("有笔刷包无法读取，请重新导入");}
   }
   string favorites=Path.Combine(PaintFolder,"first-group.txt");
   if(File.Exists(favorites)){
     var first=File.ReadAllText(favorites).Trim();
     var pinned=tips.Where(t=>t.group.IndexOf(first,StringComparison.OrdinalIgnoreCase)>=0).ToList();
     tips.RemoveAll(t=>pinned.Contains(t));tips.InsertRange(0,pinned);
     foreach(var group in pinned.Select(t=>t.group).Distinct().Skip(1))folded.Add(group);
   }
 }
 static BrushTip[] ReadTips(string dir){
   var items=new JavaScriptSerializer().Deserialize<BrushTip[]>(File.ReadAllText(Path.Combine(dir,"tips.json")));
   for(int i=0;i<items.Length;i++){
     var tip=items[i];tip.key=Path.GetFileName(dir);
     if(tip.tw>0){
       tip.grain=File.ReadAllBytes(Path.Combine(dir,i+".grain"));
       if(tip.grain.Length!=tip.tw*tip.th)throw new InvalidDataException("纹理文件不完整");
     }
     if(tip.w>0){
       if(tip.h<1||tip.h>1024||tip.w>1024)throw new InvalidDataException("笔尖尺寸无效");
       tip.sample=File.ReadAllBytes(Path.Combine(dir,i+".tip"));
       if(tip.sample.Length!=tip.w*tip.h)throw new InvalidDataException("笔尖文件不完整");
     }
   }
   return items;
 }
 static BrushTip[] ReadPack(string path){
   string hash;
   using(var input=File.OpenRead(path))using(var alg=System.Security.Cryptography.SHA256.Create())hash=BitConverter.ToString(alg.ComputeHash(input)).Replace("-","");
   var dir=Path.Combine(PaintFolder,"Brushes","pack-"+hash);
   if(!File.Exists(Path.Combine(dir,"tips.json"))){
     Directory.CreateDirectory(dir);
     PaintFile.Bridge("abr",dir,path);
   }
   return ReadTips(dir);
 }
 async void ImportTips(string path){
   if(Busy)return;
   CloseSheet();
   try{
     Wait(true,"正在读取笔刷包…");
     var imported=await Task.Run(()=>ReadPack(path));
     tips.RemoveAll(t=>t.key==imported[0].key);tips.InsertRange(0,imported);
     PickTip(imported[0]);Say("已读取 "+imported.Length+" 个笔尖，复杂动态未导入");
     if(IsVisible)BrushPanel(null);
   }catch(Exception ex){Warn(ex);}finally{Wait(false,notice.Text);}
 }
 BitmapSource Preview(BrushTip tip){
   BitmapSource cached;if(previews.TryGetValue(tip,out cached))return cached;
   const int w=360,h=68;
   byte[] a=new byte[w*h*4];var stamps=new Dictionary<int,byte[]>();
   int count=(int)Math.Min(120,Math.Max(2,150/(Math.Max(.075,tip.spacing)*21)));
   for(int j=0;j<=count;j++){
     double t=(double)j/count;
     int n=Math.Max(1,(int)(2*Math.Min(24,Math.Max(7,tip.diameter))*(.19+.81*Math.Sin(Math.PI*Math.Pow(t,.83)))));
     byte[] stamp;if(!stamps.TryGetValue(n,out stamp))stamps[n]=stamp=tip.Stamp(n,tip.hardness);
     int x0=12+(int)(332*t)-n/2,y0=34-(int)(Math.Sin(t*Math.PI*2)*8)-n/2;
     for(int y=0;y<n;y++)for(int x=0;x<n;x++){
       int u=x0+x,v=y0+y;if(u<0||v<0||u>=w||v>=h)continue;
       int k=(v*w+u)*4;byte strength=(byte)(stamp[y*n+x]*tip.Texture(u>>1,v>>1)*tip.density/25500);
       if(strength<=a[k+3])continue;
       a[k]=112;a[k+1]=87;a[k+2]=170;a[k+3]=strength;
     }
   }
   var image=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,a,w*4);image.Freeze();return previews[tip]=image;
 }
 void ShowTip(){
   foreach(var item in quickTips)item.Value.Background=Theme.Ink(item.Key==brush?"#F2D5C7":"#00FFFFFF");
   tipName.Text=brush.name;tipName.ToolTip=brush.name;brushExample.Source=Preview(brush);
 }
 void PickTip(BrushTip tip){
   brush=tip;size.Value=tip.diameter;hard.Value=tip.hardness;flow.Value=tip.density;
   recentTips.Remove(tip);recentTips.Insert(0,tip);if(recentTips.Count>5)recentTips.RemoveAt(5);
   if(tool!=Tool.Erase&&tool!=Tool.Clone)Choose(Tool.Brush);
   ShowTip();
 }
 Slider Linked(Slider source){
   var s=Range(source.Minimum,source.Maximum,source.Value);
   s.SetBinding(Slider.ValueProperty,new Binding("Value"){Source=source,Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged});return s;
 }
 void Flyout(FrameworkElement content,Point? at,Action close=null){
   if(sheet!=null||drag)return;
   ring.Visibility=rim.Visibility=Visibility.Hidden;
   var box=new Border{Background=Theme.Ink("#FFFDF9"),BorderBrush=Theme.Ink("#AC847F"),BorderThickness=new Thickness(1),Padding=new Thickness(12),CornerRadius=new CornerRadius(6),Child=content,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
   sheet=new Grid{Background=Brushes.Transparent};Children.Add(sheet);sheet.Children.Add(box);
   cancelSheet=()=>{if(close!=null)close();CloseSheet();};
   sheet.MouseDown+=(s,e)=>{if(e.OriginalSource==sheet){e.Handled=true;cancelSheet();}};
   sheet.MouseRightButtonDown+=(s,e)=>{e.Handled=true;cancelSheet();};
   Action fitBox=()=>{
     box.Margin=new Thickness(0);box.Measure(new Size(ActualWidth,ActualHeight));
     double x=at.HasValue?at.Value.X+9:ActualWidth-box.DesiredSize.Width-10;
     double y=at.HasValue?at.Value.Y-50:52;
     if(at.HasValue&&x+box.DesiredSize.Width>ActualWidth)x=at.Value.X-box.DesiredSize.Width-9;
     box.Margin=new Thickness(Clamp(x,4,Math.Max(4,ActualWidth-box.DesiredSize.Width-6)),Clamp(y,4,Math.Max(4,ActualHeight-box.DesiredSize.Height-6)),0,0);
   };
   fitBox();sheet.SizeChanged+=(s,e)=>{if(sheet==s)fitBox();};
 }
 void ChoosePack(){
   var picker=new OpenFileDialog{Filter="Photoshop 笔刷包|*.abr"};
   if(picker.ShowDialog(owner)==true)ImportTips(picker.FileName);
 }
 void BrushPanel(Point? at){
   var panel=new DockPanel{Width=284,Height=Math.Min(520,Math.Max(350,ActualHeight-52))};
   var settings=new StackPanel();
   var title=new DockPanel{Margin=new Thickness(0,0,0,6)};
   var load=Cmd("导入 ABR",ChoosePack,"导入 ABR   Ctrl + Shift + B");
   Add(title,Cmd("×",CloseSheet,"关闭笔刷库"),Dock.Right);Add(title,load,Dock.Right);
   title.Children.Add(Label("笔刷库",16,true));settings.Children.Add(title);
   settings.Children.Add(Field("笔径",Linked(size)," px"));settings.Children.Add(Field("硬度",Linked(hard),"%"));settings.Children.Add(Field("浓度",Linked(flow),"%"));
   var search=new TextBox{Padding=new Thickness(6,3,6,3),FontSize=13,BorderThickness=new Thickness(1),BorderBrush=Theme.Ink("#C8ABA3"),Background=Theme.Ink("#FFF9F3"),Foreground=Theme.Ink("#573745")};
   var filter=new DockPanel{Margin=new Thickness(0,7,0,7)};
   Add(filter,Label("搜索   ",12,true),Dock.Left);filter.Children.Add(search);settings.Children.Add(filter);
   var recent=Row();recent.Margin=new Thickness(0,0,0,5);recent.Children.Add(Label("最近   ",12));
   foreach(var item in recentTips){
     var t=item;var chip=Theme.Button(new Image{Source=Preview(t),Width=43,Height=18,Stretch=Stretch.Fill},t.name,Theme.Ink("#F7ECE7"),3,()=>{PickTip(t);CloseSheet();});
     chip.Margin=new Thickness(1,0,1,0);chip.Height=23;recent.Children.Add(chip);
   }
   settings.Children.Add(recent);Add(panel,settings,Dock.Top);
   var rows=new StackPanel();
   var scroller=new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   Theme.StyleRail(scroller);panel.Children.Add(scroller);
   Action refresh=null;
   refresh=()=>{
     rows.Children.Clear();string query=search.Text.Trim();
     foreach(var g in tips.Where(t=>(t.group+" "+t.name).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).GroupBy(t=>t.group)){
       string key=g.Key;bool closed=query.Length==0&&folded.Contains(key);
       var name=Label((closed?"▸  ":"▾  ")+key+"    "+g.Count(),12,true);name.Margin=new Thickness(7,0,4,0);
       var heading=Theme.Button(name,key,Theme.Ink("#F1E7E3"),2,()=>{if(!folded.Add(key))folded.Remove(key);refresh();});
       heading.Height=26;heading.Margin=new Thickness(0,3,0,2);rows.Children.Add(heading);
       if(closed)continue;
       foreach(var item in g){
         var t=item;var stack=new StackPanel();
         var line=new DockPanel{Margin=new Thickness(8,1,9,0)};
         Add(line,Label(t.diameter+" px",11),Dock.Right);line.Children.Add(Label((brush==t?"◆   ":"")+t.name,12.5,brush==t));stack.Children.Add(line);
         var image=new Image{Height=32,Stretch=Stretch.Fill,Margin=new Thickness(9,0,10,2)};
         RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
         image.Loaded+=(s,e)=>{if(image.Source==null&&image.IsVisible)image.Source=Preview(t);};
         stack.Children.Add(image);
         var card=Theme.Button(stack,t.name,brush==t?Theme.Ink("#F9E4DB"):Brushes.Transparent,3,()=>{PickTip(t);CloseSheet();});
         card.Height=55;rows.Children.Add(card);
       }
     }
     if(rows.Children.Count==0)rows.Children.Add(Label("没有匹配的笔刷"));
   };
   search.TextChanged+=(s,e)=>{refresh();scroller.ScrollToTop();};
   refresh();Flyout(panel,at);
 }
 Border sizingGuide;
 void StartBrushSize(Point p){
   if(drag||sheet!=null){CancelGesture();return;}
   if(selection!=null&&(tool==Tool.Rect||tool==Tool.Lasso||tool==Tool.Wand||tool==Tool.Crop)){Deselect();return;}
   sizeStart=p;size0=size.Value;hard0=hard.Value;sizing=true;resized=false;if(Mouse.RightButton==MouseButtonState.Pressed)view.CaptureMouse();
 }
 void DragBrushSize(Point p){
   var delta=p-sizeStart;
   if(!resized&&delta.Length<4)return;
   resized=true;
   size.Value=Clamp(size0+delta.X*(size0>100?1:.6),1,300);
   hard.Value=Clamp(hard0-delta.Y*.55,0,100);
   ShowCursor(sizeStart);
   sizingGuide.Visibility=Visibility.Visible;adjustHint.Text="笔径  "+size.Value+" px      硬度  "+hard.Value+"%";
 }
 void EndBrushSize(bool cancel){
   if(!sizing)return;
   sizing=false;view.ReleaseMouseCapture();sizingGuide.Visibility=ring.Visibility=rim.Visibility=Visibility.Hidden;
   if(cancel){size.Value=size0;hard.Value=hard0;}
   else if(!resized)BrushPanel(view.TranslatePoint(sizeStart,this));
 }
}
