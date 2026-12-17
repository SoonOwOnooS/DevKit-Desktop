using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Win32;
using Path=System.IO.Path;

internal sealed partial class PaintPage:Grid {
 readonly Window owner;
 readonly DockPanel desk=new DockPanel();
 readonly Grid view=new Grid{Background=Theme.Ink("#2B2831"),ClipToBounds=true,Focusable=true};
 readonly Canvas paper=new Canvas{ClipToBounds=true},planes=new Canvas();
 readonly MatrixTransform camera=new MatrixTransform();
 readonly TextBlock notice=Label("",12),scaleLabel=Label("",12),fileLabel=Label("未命名",13,true);
 readonly ListBox layers=new ListBox{BorderThickness=new Thickness(0),Background=Brushes.Transparent,FontSize=12.5,Padding=new Thickness(0)};
 readonly List<Button> tools=new List<Button>();
 readonly List<Image> images=new List<Image>(),thumbs=new List<Image>();
 readonly List<byte[]> planesShown=new List<byte[]>();
 readonly List<System.Windows.Shapes.Path> symbols=new List<System.Windows.Shapes.Path>();
 readonly List<TextBlock> toolNames=new List<TextBlock>();
 readonly Slider size=Range(1,300,26),flow=Range(1,100,85),hard=Range(0,100,68),opacity=Range(0,100,100);
 readonly CheckBox pressure=new CheckBox{Content="笔压",IsChecked=true,ToolTip="笔压控制笔径和浓度"},alphaLock=new CheckBox{Content="锁透明",ToolTip="只给已有像素上色"};
 readonly TextBlock hex=Label("",12,true);
 readonly Image swatch=new Image{Width=28,Height=20,Stretch=Stretch.Fill};
 readonly List<Snapshot> past=new List<Snapshot>(),future=new List<Snapshot>();
 sealed class Snapshot {internal PaintFile doc;internal int layer;internal PaintPatch patch;internal bool editingMask;}
 PaintFile doc=PaintFile.Blank(1600,1200),saved;
 PaintLayer Layer{get{return doc.layers[index];}}
 int index;
 string source;
 bool sync,fit=true;
 internal bool Busy{get;private set;}
 internal bool Dirty{get{return doc!=saved;}}
 Button undo,redo;
 Color ink=Color.FromRgb(128,57,78);
 Grid sheet;
 const string wine="#783D52";
 static TextBlock Label(string text,double n=13,bool bold=false){
   var t=Theme.Text(text,n,"#553A47",bold);t.TextTrimming=TextTrimming.CharacterEllipsis;return t;
 }
 static Slider Range(double min,double max,double v){
   return new Slider{Minimum=min,Maximum=max,Value=v,IsMoveToPointEnabled=true,IsSnapToTickEnabled=true,TickFrequency=1,Height=23,VerticalAlignment=VerticalAlignment.Center};
 }
 static Button Cmd(string name,Action action,string tip=null,bool primary=false){
   var t=Theme.Text(name,12.5,primary?"#FFF8EF":"#64404A",true);t.HorizontalAlignment=HorizontalAlignment.Center;
   t.Margin=new Thickness(8,0,8,0);
   var b=Theme.Button(t,tip??name,Theme.Ink(primary?wine:"#F7EDE8"),4,action);
   b.Height=30;b.Margin=new Thickness(2,0,2,0);return b;
 }
 static StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};}
 static void Add(DockPanel host,UIElement child,Dock dock){DockPanel.SetDock(child,dock);host.Children.Add(child);}
 static Grid Field(string title,Slider s,string suffix){
   var g=new Grid{Margin=new Thickness(0,1,0,1)};
   g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(42)});
   g.ColumnDefinitions.Add(new ColumnDefinition());g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(47)});
   var t=Label("",12);t.HorizontalAlignment=HorizontalAlignment.Right;
   g.Children.Add(Label(title,12));SetColumn(s,1);g.Children.Add(s);SetColumn(t,2);g.Children.Add(t);
   Action update=()=>t.Text=s.Value.ToString("0")+suffix;update();s.ValueChanged+=(o,e)=>update();
   System.Windows.Automation.AutomationProperties.SetName(s,title);
   return g;
 }
 internal PaintPage(Window top){
   using(var stream=typeof(PaintPage).Assembly.GetManifestResourceStream("Paint.xaml"))
     Resources=(ResourceDictionary)System.Windows.Markup.XamlReader.Load(stream);
   owner=top;Background=Theme.Ink("#FFFDF9");Children.Add(desk);saved=doc;
   UseLayoutRounding=true;SnapsToDevicePixels=true;
   TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
   TextOptions.SetTextRenderingMode(this,TextRenderingMode.ClearType);
   RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
   Toolbar();
   var status=new DockPanel{Height=38,Margin=new Thickness(10,1,10,1)};
   var zoom=Row();
   zoom.Children.Add(Cmd("适应",Fit,"适应画布  Ctrl + 0"));zoom.Children.Add(Cmd("1:1",()=>Center(1),"原始大小  Ctrl + 1"));
   scaleLabel.Margin=new Thickness(7,0,4,0);scaleLabel.Width=55;zoom.Children.Add(scaleLabel);
   sampling=Cmd("平滑",TogglePixels,"平滑 / 像素预览   F4");zoom.Children.Add(sampling);
   Add(status,zoom,Dock.Left);
   var sel=Row();sel.Children.Add(Cmd("清除像素",()=>ColorArea(true),"Delete  ·  删除选区内像素"));
   sel.Children.Add(Cmd("取消选区",Deselect,"Ctrl + D"));Add(status,sel,Dock.Right);
   status.Children.Add(notice);Add(desk,new Border{Child=status,BorderThickness=new Thickness(0,1,0,0),BorderBrush=Theme.Ink("#E4CEBF"),Background=Theme.Ink("#FEF9F5")},Dock.Bottom);
   var paths=new[]{
     "M8,14 L18,3 Q20,1 22,3 L21,6 11,16 M11,16 C11,21 6,21 2,21 Q4,20 4,17 Q4,13 8,14Z",
     "M3,15 L14,3 22,10 12,21 H9 Z M8,10 L16,17 M12,21 H22",
     "M4,20 H20 M2,17 V14 L9,12 Q10,10 8,7 A4,4 0 1 1 16,7 Q14,10 15,12 L22,14 V17Z",
     "M13,7 L17,3 A3,3 0 0 1 21,7 L17,11 M11,5 L19,13 M13,7 L4,16 3,21 8,20 17,11",
     "M3,8 V4 H7 M10,4 H14 M17,4 H21 V8 M3,11 V13 M21,11 V13 M3,16 V20 H7 M10,20 H14 M17,20 H21 V16",
     "M8,17 C-3,13 4,1 15,4 C24,6 23,16 13,17 M12,17 A2,2 0 1 1 8,17 A2,2 0 1 1 12,17 M11,19 Q13,22 9,22",
     "M3,13 L12,4 20,12 11,21Z M6,2 L13,9 M4,13 H18 M20,16 Q16,22 20,22 Q24,22 20,16",
     "M12,2 V22 M9,5 L12,2 15,5 M9,19 L12,22 15,19 M2,12 H22 M5,9 L2,12 5,15 M19,9 L22,12 19,15",
     "M7,13 V5 Q8.5,2 10,5 V11 3 Q12,1 13,3 V11 5 Q15,3 16,5 V12 8 Q18,6 19,8 V15 L16,21 H9 L3,13 Q3,10 5,11Z",
     "M2,19 L14,7 17,10 5,22Z M10,11 L13,14 M6,3 V9 M3,6 H9 M19,12 V18 M16,15 H22 M19,2 V6 M17,4 H21",
     "M6,2 V18 H22 M2,6 H18 V22 M9,15 L21,3",
     "M16,16 L22,22 M18,10 A8,8 0 1 1 2,10 A8,8 0 1 1 18,10 M6,10 H14 M10,6 V14",
     "M4,15 L16,3 21,8 9,20 3,21 Z M13,6 L18,11 M4,15 L9,20",
     "M3,6 H12 M9,3 L12,6 9,9 M21,18 H12 M15,15 L12,18 15,21 M4,17 L16,5 19,8 7,20 H4Z",
     "M4,16 Q9,13 10,16 Q10,21 2,21Z M7,14 L18,3 Q22,1 21,6 L10,16 M18,13 Q11,22 18,22 Q25,22 18,13Z",
     "M12,2 Q4,12 4,15 A8,7 0 0 0 20,15 Q20,12 12,2 Z M8,15 Q8,18 11,18",
     "M7,20 L3,14 Q2,11 5,12 L8,14 13,4 Q16,2 16,5 L13,12 20,9 Q23,10 21,13 L15,20Z M3,21 H21"
   };
   var captions=new[]{"画笔","橡皮","仿制","吸色","选框","套索","油漆桶","移动","平移","魔棒","裁剪","缩放","铅笔","替色","混色","模糊","涂抹"};
   var hints=new[]{"B  ·  画笔，Alt 吸色，Ctrl 点击选层","E  ·  橡皮擦","S  ·  Alt 取样本层，Shift + Alt 取样可见画面","I  ·  从可见图层取色","M  ·  矩形选区","L  ·  手绘套索","G  ·  连续填色，Shift 点击填满选区或本层","V  ·  移动当前层或选区像素","H  ·  空格或中键拖动","W  ·  选择相连的相似颜色","C  ·  拖框，回车裁剪","Z  ·  点击放大，Alt 缩小","P  ·  无柔边铅笔","R  ·  替换起笔处相近颜色，保留明暗","N  ·  将笔色和画面混合","U  ·  局部柔化","F  ·  沿笔划推抹颜色"};
   for(int i=0;i<captions.Length;i++){
     int k=i;var line=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
     var glyph=new System.Windows.Shapes.Path{Data=Geometry.Parse(paths[k]),StrokeThickness=1.7,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
     symbols.Add(glyph);var tile=new Canvas{Width=24,Height=24};tile.Children.Add(glyph);
     line.Children.Add(new Viewbox{Width=21,Height=21,Child=tile});
     var name=Label(captions[i],12,true);name.HorizontalAlignment=HorizontalAlignment.Center;name.Margin=new Thickness(0,1,0,0);toolNames.Add(name);line.Children.Add(name);
     var b=Theme.Button(line,hints[i],Brushes.Transparent,4,()=>Choose((Tool)k));
     tools.Add(b);b.Height=43;b.Margin=new Thickness(1,1,1,1);
   }
   PaletteTools();
   var right=new DockPanel{Width=220,Margin=new Thickness(11,7,11,6)};
   rightStrip=right;
   var settings=new StackPanel();
   DockColors(settings);
   InitLibrary(settings);
   var colorRow=Row();
   pressure.ToolTip="笔压控制笔径和浓度   Shift + P";alphaLock.ToolTip="锁定透明像素   Shift + L";
   pressure.VerticalAlignment=alphaLock.VerticalAlignment=VerticalAlignment.Center;
   pressure.FontSize=alphaLock.FontSize=12;alphaLock.Margin=new Thickness(6,0,0,0);
   colorRow.Children.Add(pressure);colorRow.Children.Add(alphaLock);
   var keys=Cmd("快捷键",ShowKeys,"快捷键一览   Shift + /");keys.Height=24;keys.Margin=new Thickness(15,0,0,0);colorRow.Children.Add(keys);
   settings.Children.Add(colorRow);
   settings.Children.Add(Field("笔径",size," px"));settings.Children.Add(Field("浓度",flow,"%"));settings.Children.Add(Field("硬度",hard,"%"));
   settings.Children.Add(Rule());
   settings.Children.Add(LayerHeading());settings.Children.Add(Field("透明度",opacity,"%"));
   MaskBar(settings);
   PaintFile opacityGesture=null;
   opacity.LostMouseCapture+=(s,e)=>opacityGesture=null;
   opacity.ValueChanged+=(s,e)=>{
     if(sync)return;
     if(!opacity.IsMouseCaptureWithin||doc!=opacityGesture)BeginEdit();
     opacityGesture=opacity.IsMouseCaptureWithin?doc:null;
     Layer.opacity=opacity.Value/100;images[index].Opacity=Layer.opacity;RefreshState();
   };
   Add(right,settings,Dock.Top);
   var ops=Row();ops.Margin=new Thickness(0,5,0,0);
   ops.Children.Add(Cmd("显隐",Toggle,"显示或隐藏当前层   Shift + H"));ops.Children.Add(Cmd("改名",Rename,"图层改名   F2"));
   ops.Children.Add(Cmd("合并",Merge,"向下合并可见图层   Ctrl + E"));ops.Children.Add(Cmd("删层",Remove,"移除当前图层   Shift + Delete"));
   Add(right,ops,Dock.Bottom);
   ScrollViewer.SetHorizontalScrollBarVisibility(layers,ScrollBarVisibility.Disabled);
   layers.SelectionChanged+=(s,e)=>{if(!sync&&layers.SelectedIndex>=0)SelectLayer(doc.layers.Count-1-layers.SelectedIndex);};
   layers.PreviewMouseDoubleClick+=(s,e)=>{if(e.OriginalSource is TextBlock){Toggle();e.Handled=true;}};right.Children.Add(layers);Add(desk,right,Dock.Right);
   desk.Children.Add(view);
   InitCanvas();EditOverlays(settings);Rebuild();Choose(Tool.Brush);SetInk(ink);
   AllowDrop=true;PreviewDragOver+=(s,e)=>{e.Effects=DragDropEffects.Copy;e.Handled=true;};
   Drop+=(s,e)=>{e.Handled=true;var filesIn=e.Data.GetData(DataFormats.FileDrop) as string[];if(filesIn!=null&&filesIn.Length>0&&!Busy&&sheet==null){
     if(Path.GetExtension(filesIn[0]).Equals(".abr",StringComparison.OrdinalIgnoreCase))ImportTips(filesIn[0]);
     else if(MayDiscard())LoadFile(filesIn[0]);
   }};
 }
 void Say(string s){notice.Text=s;notice.ToolTip=s;}
 void SetInk(Color c){
   ink=Color.FromRgb(c.R,c.G,c.B);hex.Text=ink.ToString().Substring(3);
   UpdateWheel();
   swatch.Source=BitmapSource.Create(1,1,96,96,PixelFormats.Bgra32,null,new byte[]{c.B,c.G,c.R,255},4);
 }
 void RefreshState(){
   undo.IsEnabled=past.Count>0;redo.IsEnabled=future.Count>0;
   string file=source==null?(link==null?"未命名":link.name):Path.GetFileName(source);
   string sizeText=doc.width+" × "+doc.height;
   fileLabel.ToolTip=file+"    "+sizeText;
   fileLabel.Text=ActualWidth<850?(Dirty?"未保存":link!=null?"已关联":source!=null?"已打开":"新画布"):
      (Dirty?"•  ":"")+(ActualWidth<940?(source==null?sizeText:file):file+"    "+sizeText);
   string action=link==null?"送入工作室":"回传补图";
   ((TextBlock)((StackPanel)transfer.Content).Children[1]).Text=action;
   System.Windows.Automation.AutomationProperties.SetName(transfer,action);
 }
 Snapshot Current(){return new Snapshot{doc=doc,layer=index,editingMask=maskMode};}
 void BeginEdit(){
   past.Add(Current());future.Clear();doc=doc.Clone();
   var seen=new HashSet<byte[]>();long bytes=0;
   foreach(var l in doc.layers){seen.Add(l.pixels);if(l.mask!=null)seen.Add(l.mask);}
   for(int j=past.Count-1;j>=0;j--){
     if(past[j].patch!=null)bytes+=past[j].patch.bytes;
     foreach(var l in past[j].doc.layers){
       if(seen.Add(l.pixels))bytes+=l.pixels.Length;
       if(l.mask!=null&&seen.Add(l.mask))bytes+=l.mask.Length;
     }
     if(j<past.Count-1&&(bytes>128*1024*1024||past.Count-j>45)){past.RemoveRange(0,j+1);break;}
   }
   RefreshState();
 }
 void History(bool forward){
   var a=forward?future:past;var b=forward?past:future;
   if(a.Count==0)return;
   var entry=a[a.Count-1];var reverse=Current();
   if(doc.width!=entry.doc.width||doc.height!=entry.doc.height){Deselect();fit=true;}
   reverse.patch=entry.patch;
   if(entry.patch!=null)entry.patch.Restore(entry.doc.layers[entry.patch.layerIndex],true);
   b.Add(reverse);a.RemoveAt(a.Count-1);doc=entry.doc;index=entry.layer;maskMode=entry.editingMask;
   if(entry.patch!=null){ShowLayer(entry.patch.layerIndex);UpdateMaskThumb(entry.patch.layerIndex);SelectLayer(index);RefreshState();}
   else{Rebuild();if(fit)Fit();}
 }
 void SelectLayer(int id){
   if(id!=index||!doc.layers[id].hasMask)maskMode=false;
   index=id;sync=true;layers.SelectedIndex=doc.layers.Count-1-index;layers.ScrollIntoView(layers.SelectedItem);
   opacity.Value=Layer.opacity*100;sync=false;
   Say(Layer.name+(Layer.visible?"":"  ·  已隐藏"));MaskStatus();
 }
 void Rebuild(){
   var cached=new Dictionary<byte[],ImageSource>();masks.Clear();maskFrames.Clear();
   for(int i=0;i<images.Count;i++)if(planesShown[i]!=null&&!(images[i].Source is WriteableBitmap))cached[planesShown[i]]=images[i].Source;
   sync=true;layers.Items.Clear();planes.Children.Clear();images.Clear();thumbs.Clear();planesShown.Clear();
   paper.Width=planes.Width=doc.width;paper.Height=planes.Height=doc.height;
   foreach(var l in doc.layers){
     var i=new Image{Stretch=Stretch.Fill,IsHitTestVisible=false,UseLayoutRounding=false,SnapsToDevicePixels=false};RenderOptions.SetBitmapScalingMode(i,pixels?BitmapScalingMode.NearestNeighbor:BitmapScalingMode.HighQuality);images.Add(i);planes.Children.Add(i);
     masks.Add(null);maskFrames.Add(null);planesShown.Add(l.pixels);
     thumbs.Add(new Image{Width=27,Height=27,Stretch=Stretch.Uniform});
     ImageSource bitmap;cached.TryGetValue(l.pixels,out bitmap);ShowLayer(images.Count-1,l.hasMask?null:bitmap);
   }
   for(int j=doc.layers.Count-1;j>=0;j--){
     int id=j;var l=doc.layers[j];var line=Label(l.name,12.5);
     var row=new DockPanel{Height=34};
     var eye=new System.Windows.Shapes.Path{Stroke=Theme.Ink("#845163"),StrokeThickness=1.65,
       Data=Geometry.Parse("M2,12 Q12,-2 22,12 Q12,26 2,12Z M15,12 A3,3 0 1 1 9,12 A3,3 0 1 1 15,12"+(l.visible?"":" M3,3 L21,21"))};
     var c=new Canvas{Width=24,Height=24};c.Children.Add(eye);
     var toggle=Theme.Button(new Viewbox{Width=17,Height=17,Child=c},(l.visible?"隐藏":"显示")+l.name,Brushes.Transparent,3,()=>{SelectLayer(id);Toggle();});
     toggle.Width=25;toggle.Opacity=l.visible?1:.55;
     Add(row,toggle,Dock.Right);
     var preview=new Border{Background=Theme.Ink("#14A28286"),Margin=new Thickness(0,2,7,2),Child=thumbs[j],Width=30};
     Add(row,preview,Dock.Left);MaskPreview(row,j,preview);row.Children.Add(line);
     line.Opacity=l.visible?1:.5;line.ToolTip=String.Join("  /  ",(l.groups??new string[0]).Concat(new[]{l.name}))+"  ·  双击切换显隐";
     layers.Items.Add(row);
   }
   layerCount.Text=doc.layers.Count.ToString("00");sync=false;SelectLayer(index);RefreshState();
 }
 void ShowLayer(int n,ImageSource bitmap=null){
   var l=doc.layers[n];var image=images[n];image.Visibility=l.visible?Visibility.Visible:Visibility.Hidden;
   image.Opacity=l.opacity;image.Width=l.w;image.Height=l.h;
   Canvas.SetLeft(image,l.x);Canvas.SetTop(image,l.y);planesShown[n]=l.hasMask?null:l.pixels;var bmp=bitmap??l.Image();
   if(n==index&&l.w*l.h>=512*512&&!(bmp is WriteableBitmap))bmp=new WriteableBitmap((BitmapSource)bmp);
   thumbs[n].Source=image.Source=bmp;
 }
 void Toggle(){BeginEdit();Layer.visible=!Layer.visible;Rebuild();}
 void Remove(){
   if(doc.layers.Count==1){Say("至少保留一个图层");return;}
   BeginEdit();maskMode=false;doc.layers.RemoveAt(index);index=Math.Min(index,doc.layers.Count-1);Rebuild();
 }
 void NewLayer(bool copy){
   BeginEdit();maskMode=false;var item=copy?Layer.Copy():new PaintLayer("补图 "+(doc.layers.Count+1)){groups=Layer.groups};
   if(copy){
     item.name+=" 副本";
     item.pixels=(byte[])item.pixels.Clone();
     if(item.mask!=null)item.mask=(byte[])item.mask.Clone();
     if(selection!=null){

       for(int y=0;y<item.h;y++)for(int x=0;x<item.w;x++)if(!Allowed(x+item.x,y+item.y))item.pixels[(y*item.w+x)*4+3]=0;
     }
   }
   item.identity=new object();item.ownerId=-1;item.visible=true;doc.layers.Insert(++index,item);Rebuild();
 }
 void ShiftLayer(int n){
   if(index+n<0||index+n>=doc.layers.Count)return;
   BeginEdit();var l=Layer;doc.layers.RemoveAt(index);index+=n;doc.layers.Insert(index,l);Rebuild();
 }
 void Merge(){
   if(index<1||!Layer.visible||!doc.layers[index-1].visible){Say("请选择两个相邻可见层中的上层");return;}
   var below=doc.layers[index-1];
   var pair=new PaintFile{width=doc.width,height=doc.height,layers=new List<PaintLayer>{below,Layer}};
   var result=new PaintLayer(below.name,doc.width,doc.height){groups=below.groups,identity=below.identity,ownerId=below.ownerId};
   new FormatConvertedBitmap(pair.Composite(),PixelFormats.Bgra32,null,0).CopyPixels(result.pixels,doc.width*4,0);
   BeginEdit();doc.layers.RemoveAt(index--);doc.layers[index]=result;Rebuild();
 }
 Action cancelSheet;
 void CloseSheet(){
   if(sheet!=null)Children.Remove(sheet);sheet=null;cancelSheet=null;view.Focus();
 }
 void Prompt(string title,FrameworkElement body,Func<bool> apply,Action reset=null,bool side=false){
   if(sheet!=null)return;
   sheet=new Grid{Background=Theme.Ink(side?"#01000000":"#660F0913")};Children.Add(sheet);
   var panel=new StackPanel{Width=side?221:270};
   panel.Children.Add(Label(title,16,true));body.Margin=new Thickness(0,15,0,16);panel.Children.Add(body);
   var row=Row();row.HorizontalAlignment=HorizontalAlignment.Right;panel.Children.Add(row);
   cancelSheet=()=>{if(reset!=null)reset();CloseSheet();};
   row.Children.Add(Cmd("取消",cancelSheet));row.Children.Add(Cmd("应用",()=>{if(apply())CloseSheet();},null,true));
   sheet.Children.Add(new Border{Child=panel,Padding=new Thickness(14),CornerRadius=new CornerRadius(7),BorderBrush=Theme.Ink("#AF887A"),BorderThickness=new Thickness(1),Background=Theme.Ink("#FFFDF9"),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=side?HorizontalAlignment.Right:HorizontalAlignment.Center});
 }
 void Rename(){
   var name=new TextBox{Text=Layer.name,MaxLength=90,Padding=new Thickness(5)};
   Prompt("图层名称",name,()=>{if(String.IsNullOrWhiteSpace(name.Text))return false;BeginEdit();Layer.name=name.Text.Trim();Rebuild();return true;});
   name.Focus();name.SelectAll();
 }
 void New(){
   if(!MayDiscard())return;
   var p=new StackPanel();var w=new TextBox{Text="2048",Padding=new Thickness(4)};var h=new TextBox{Text="3072",Padding=new Thickness(4)};
   p.Children.Add(Label("宽度  px"));p.Children.Add(w);p.Children.Add(Label("高度  px"));p.Children.Add(h);
   var hint=Label("透明背景  ·  单边上限 12000 px",12);p.Children.Add(hint);
   Prompt("新建画布",p,()=>{
     int a,b;
     if(!Int32.TryParse(w.Text,out a)||!Int32.TryParse(h.Text,out b)||a<1||b<1||a>12000||b>12000||(long)a*b>24000000){hint.Text="尺寸无效，最多 2400 万像素";return false;}
     Reset(PaintFile.Blank(a,b),null);return true;
   });
 }
 void Reset(PaintFile d,string path){
   link=null;maskMode=false;Deselect();doc=saved=d;source=path;past.Clear();future.Clear();sample=null;sampleImage=null;
   index=Math.Max(0,doc.layers.FindLastIndex(l=>l.visible));Rebuild();Fit();
   Say(doc.layers.Count+" 层"+(d.complex?"  ·  已按像素层读取，特效或混合可能有差异":d.masked?"  ·  组蒙版已合入透明度，图层蒙版可单独编辑":"  ·  Ctrl 点击选层，空格拖动画布"));
 }
 internal bool MayDiscard(){
   if(Busy)return false;
   if(!Dirty)return true;
   return MessageBox.Show(owner,"绘画区仍有未另存的修改。要放弃这些修改吗？","保留画稿",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
 }
 void Open(){
   var picker=new OpenFileDialog{Filter="图像与工程|*.psd;*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff"};
   if(picker.ShowDialog(owner)==true&&MayDiscard())LoadFile(picker.FileName);
 }
 void Wait(bool on,string msg){
   Busy=on;desk.IsEnabled=!on;Say(msg);Cursor=on?Cursors.Wait:null;
 }
 async void LoadFile(string path){
   try{Wait(true,"正在读取图层…");var opened=await Task.Run(()=>PaintFile.Read(path));Reset(opened,path);}
   catch(Exception ex){Warn(ex);}
   finally{Wait(false,notice.Text);}
 }
 void Warn(Exception ex){
   Say("操作未完成");MessageBox.Show(owner,ex.GetBaseException().Message,"绘画",MessageBoxButton.OK,MessageBoxImage.Warning);
 }
 async void Save(bool psd){
   var picker=new SaveFileDialog{Filter=psd?"分层 PSD|*.psd":"透明 PNG|*.png",AddExtension=true,OverwritePrompt=true,
     FileName=(source==null?"画稿":Path.GetFileNameWithoutExtension(source))+(psd?"-补图.psd":"-合成.png")};
   if(picker.ShowDialog(owner)!=true)return;
   string dest=picker.FileName;
   if(String.Equals(source,dest,StringComparison.OrdinalIgnoreCase)){Say("请另存为不同文件，保留原稿");return;}
   if(!String.Equals(Path.GetExtension(dest),psd?".psd":".png",StringComparison.OrdinalIgnoreCase)){Say("请使用所选格式的扩展名");return;}
   if(psd&&(doc.masked||doc.complex)&&MessageBox.Show(owner,"将保存新的分层像素稿。组蒙版已并入透明度，文字、图层特效和特殊混合模式不会单独保留。继续另存吗？","另存 PSD",MessageBoxButton.OKCancel,MessageBoxImage.Information)!=MessageBoxResult.OK)return;
   try{
     Wait(true,"正在写入副本…");
     await Task.Run(()=>doc.Write(dest));
     if(psd)saved=doc;
     RefreshState();Say("已"+(psd?"另存":"导出")+"  "+Path.GetFileName(dest));
   }catch(Exception ex){Warn(ex);}finally{Wait(false,notice.Text);}
 }
 // Convert only covered pixels and preserve their original straight alpha.
 static void Hsl(byte[] data,int k,double angle,double sat,double light,int channel=0,bool tint=false){
   double r=data[k+2]/255.0,g=data[k+1]/255.0,b=data[k]/255.0;
   double hi=Math.Max(r,Math.Max(g,b)),lo=Math.Min(r,Math.Min(g,b)),d=hi-lo,l=(hi+lo)*.5;
   double h=d==0?0:hi==r?(g-b)/d:hi==g?2+(b-r)/d:4+(r-g)/d;
   if(channel!=0){
     if(d==0)return;
     double offset=Math.Abs((h-channel+1+15)%6-3);
     if(offset>=1)return;
     double weight=Math.Min(1,(1-offset)*1.5);angle*=weight;sat*=weight;light*=weight;
   }
   h=tint?angle/60%6:(h+angle/60+12)%6;
   double s=d==0?0:d/(1-Math.Abs(2*l-1));
   s=tint?sat/100:Math.Min(1,s*(1+sat/100));l+=light*.01*(light>=0?1-l:l);
   double c=(1-Math.Abs(2*l-1))*s,x=c*(1-Math.Abs(h%2-1)),m=l-c/2;
   data[k+2]=Byte(255*(m+(h<1||h>=5?c:h<2||h>=4?x:0)));
   data[k+1]=Byte(255*(m+(h>=1&&h<3?c:h<1||h<4?x:0)));
   data[k]=Byte(255*(m+(h>=3&&h<5?c:h>=2&&h<6?x:0)));
 }

}
