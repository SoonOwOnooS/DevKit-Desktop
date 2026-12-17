using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Path=System.IO.Path;

internal sealed partial class PaintPage {
 readonly Dictionary<BrushTip,Button> quickTips=new Dictionary<BrushTip,Button>();
 readonly List<BrushTip> shortcuts=new List<BrushTip>();
 static Geometry TipOutline(BrushTip tip,double width){
   Geometry g;
   switch(tip.kind){
     case "flat":g=new RectangleGeometry(new Rect(-.806,-1,1.612,2));break;
     case "square":g=new RectangleGeometry(new Rect(-1,-1,2,2));break;
     case "diamond":g=Geometry.Parse("M0,-1 L1,0 0,1 -1,0 Z");break;
     case "leaf":g=Geometry.Parse("M-1,0 Q0,-2 1,0 Q0,2 -1,0Z");break;
     case "spark":g=Geometry.Parse("M0,-1 Q0,0 1,0 Q0,0 0,1 Q0,0 -1,0 Q0,0 0,-1Z");break;
     case "rake":
       var lines=new GeometryGroup();
       for(int j=-2;j<=2;j++)lines.Children.Add(new RectangleGeometry(new Rect(-1,j*.375-.10,2,.20)));
       g=lines;break;
     default:g=new EllipseGeometry(new Point(),1,1);break;
   }
   var m=Matrix.Identity;m.Scale(width*.5,width*.5*tip.aspect);m.Rotate(-tip.angle);
   if(g.IsFrozen)g=g.Clone();
   g.Transform=new MatrixTransform(m);g.Freeze();return g;
 }
 bool DockKey(Key key,bool repeat,ModifierKeys mods){
   bool shift=mods==ModifierKeys.Shift,ctrl=mods==ModifierKeys.Control,both=mods==(ModifierKeys.Control|ModifierKeys.Shift);
   bool plain=mods==ModifierKeys.None;
   int n=key>=Key.D0&&key<=Key.D9?(int)key-(int)Key.D0:key>=Key.NumPad0&&key<=Key.NumPad9?(int)key-(int)Key.NumPad0:-1;
   if(plain&&n>0&&n<=shortcuts.Count)UseShape(shortcuts[n-1]);
   else if(shift&&n>=0)SetInk(ParseRgb(shownColors[(n+9)%10]));
   else if(shift&&key==Key.OemQuestion){if(!repeat)ShowKeys();}
   else if(shift&&key==Key.K){if(!repeat)StoreColor(hex.Text,false);}
   else if(both&&key==Key.K){if(!repeat&&savedColors.Contains(hex.Text))StoreColor(hex.Text,true);}
   else if(plain&&key==Key.F4){if(!repeat)TogglePixels();}
   else if(plain&&key==Key.F2){if(!repeat)Rename();}
   else if(shift&&key==Key.H){if(!repeat)Toggle();}
   else if(shift&&key==Key.P){if(!repeat)pressure.IsChecked=pressure.IsChecked!=true;}
   else if(shift&&key==Key.L){if(!repeat)alphaLock.IsChecked=alphaLock.IsChecked!=true;}
   else if(shift&&key==Key.M){if(!repeat)ToggleMask();}
   else if(ctrl&&key==Key.I){if(!repeat&&Layer.hasMask)InvertMask();}
   else if(shift&&key==Key.I){if(!repeat&&Layer.hasMask)maskPause.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
   else if(both&&key==Key.Delete){if(!repeat&&Layer.hasMask)maskDrop.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
   else if(shift&&key==Key.Delete){if(!repeat)Remove();}
   else if(ctrl&&key==Key.E){if(!repeat)Merge();}
   else if(ctrl&&key==Key.Enter){if(!repeat)SendToStudio();}
   else if(both&&key==Key.B){if(!repeat)ChoosePack();}
   else if(plain&&(key==Key.OemComma||key==Key.OemPeriod))PickTip(tips[(tips.IndexOf(brush)+tips.Count+(key==Key.OemComma?-1:1))%tips.Count]);
   else if((shift||ctrl)&&(key==Key.OemOpenBrackets||key==Key.OemCloseBrackets)){
     int direction=key==Key.OemOpenBrackets?-1:1;
     if(ctrl)ShiftLayer(direction);else hard.Value+=direction*5;
   }else if((plain||shift)&&(key==Key.OemPlus||key==Key.OemMinus)){
     var slider=plain?flow:opacity;slider.Value+=key==Key.OemPlus?5:-5;
   }else return false;
   return true;
 }
 void ShowKeys(){
   var panel=new DockPanel{Width=Math.Min(594,ActualWidth-46)};
   var head=new DockPanel{Margin=new Thickness(4,0,0,9)};
   Add(head,Cmd("关闭",CloseSheet,"Esc"),Dock.Right);head.Children.Add(Label("绘画快捷键",17,true));Add(panel,head,Dock.Top);
   var grid=new UniformGrid{Columns=2};
   foreach(var group in new[]{
     new[]{"笔刷与颜色","1 – 8|切换笔尖形状","， / 。|上一支 / 下一支","[  ]|调整笔径","Shift + [  ]|调整硬度","− / +|调整浓度","Shift + P / L|笔压 / 锁透明","Shift + 1 … 0|选取首行色板","Shift + K|保存当前颜色","Ctrl+Shift+K|移除当前自存色","X / D|交换颜色 / 黑白","F6 / F7|笔刷库 / 色轮","Ctrl+Shift+B|导入 ABR","Ctrl + U|色相与饱和度"},
     new[]{"图层与工作区","Ctrl + Enter|送入工作室 / 回传补图","Ctrl+Shift+P|切换绘画区","F4 / F8|像素显示 / 收放侧栏","F2 / Shift + H|改名 / 显隐","Ctrl+Shift+N|新建图层","Ctrl + J / E|复制 / 向下合并","Ctrl + [  ]|下移 / 上移图层","Shift + − / +|图层透明度","Shift + Delete|删除图层","Shift + M|添加或编辑蒙版","Ctrl + I|反相蒙版","Shift + I|停用或启用蒙版","Ctrl+Shift+Del|移除蒙版"},
     new[]{"绘画与选区","B / P / E|画笔 / 铅笔 / 橡皮","M / L / W|选框 / 套索 / 魔棒","V / C / G|移动 / 裁剪 / 填色","I / Alt|吸色 / 临时取色","N / R|混色 / 替色","U / F|模糊 / 涂抹","S · Alt 取样|仿制 · 加 Shift 取合成","Ctrl + A / D|全选 / 取消选区","Delete|清除选区像素","右键拖动|笔径和硬度"},
     new[]{"文件与视图","Ctrl + N / O|新建 / 打开","Ctrl + S|另存分层 PSD","Ctrl+Shift+S|导出 PNG","Ctrl + Z / Y|撤销 / 重做","Ctrl + 0 / 1|适应 / 原大","Z / H|缩放 / 平移","空格拖动|临时平移","Esc|取消或返回","Shift + /|快捷键一览"}
   }){
     var col=new StackPanel{Margin=new Thickness(6,0,6,10)};
     var title=Label(group[0],14,true);title.Margin=new Thickness(0,4,0,5);col.Children.Add(title);
     foreach(string entry in group.Skip(1)){
       var pair=entry.Split('|');var line=new DockPanel{Height=24};
       var a=Label(pair[0],12,true);a.Width=114;a.Foreground=Theme.Ink("#884553");Add(line,a,Dock.Left);line.Children.Add(Label(pair[1],12));col.Children.Add(line);
     }
     grid.Children.Add(col);
   }
   var scroller=new ScrollViewer{MaxHeight=Math.Max(170,ActualHeight-132),Content=grid,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
   Theme.StyleRail(scroller);panel.Children.Add(scroller);Flyout(panel,null);scroller.Focus();
 }
 void ShapeBar(StackPanel host){
   var row=new UniformGrid{Rows=1,Margin=new Thickness(0,1,0,4)};
   foreach(string kind in new[]{"round","oval","square","diamond","flat","leaf","rake","spark"}){
     var tip=tips.First(t=>t.kind==kind);shortcuts.Add(tip);
     var icon=new System.Windows.Shapes.Path{Data=TipOutline(tip,16),Fill=Theme.Ink("#864258"),RenderTransform=new TranslateTransform(10,10)};
     var tile=new Canvas{Width=20,Height=20,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
     tile.Children.Add(icon);
     var button=Theme.Button(tile,tip.name+"  ·  "+shortcuts.Count,Brushes.Transparent,3,()=>UseShape(tip));
     button.Height=26;button.Margin=new Thickness(1,0,1,0);row.Children.Add(button);quickTips.Add(tip,button);
   }
   host.Children.Add(row);
 }
 void UseShape(BrushTip tip){
   double d=size.Value,f=flow.Value,h=hard.Value;
   PickTip(tip);size.Value=d;flow.Value=f;hard.Value=h;view.Focus();
   Say(tip.name+"   ·   [ ] 调笔径，右键打开笔刷库");
 }
 BrushTip cursorTip;
 double cursorWidth;
 readonly TranslateTransform cursorPosition=new TranslateTransform();
 void ShowCursor(Point center){
   var tip=tool==Tool.Pencil?crisp:brush;
   double width=Math.Max(3,size.Value*camera.Matrix.M11);
   if(cursorTip!=tip||cursorWidth!=width){
     cursorWidth=width;cursorTip=tip;
     var shape=TipOutline(tip,width);
     foreach(var path in new[]{ring,rim}){
       path.HorizontalAlignment=HorizontalAlignment.Left;path.VerticalAlignment=VerticalAlignment.Top;
       path.Data=shape;path.StrokeLineJoin=PenLineJoin.Round;path.RenderTransform=cursorPosition;
     }
   }
   cursorPosition.X=center.X;cursorPosition.Y=center.Y;
   rim.Visibility=ring.Visibility=Visibility.Visible;
 }
 bool pixels;
 Button sampling;
 void RefreshSampling(){
   var quality=pixels?BitmapScalingMode.NearestNeighbor:BitmapScalingMode.HighQuality;
   RenderOptions.SetBitmapScalingMode(planes,quality);
   foreach(var image in images)RenderOptions.SetBitmapScalingMode(image,quality);
 }
 void TogglePixels(){
   pixels=!pixels;RefreshSampling();
   ((TextBlock)sampling.Content).Text=pixels?"像素":"平滑";
   Say(pixels?"像素预览  ·  F4 恢复平滑":"平滑预览  ·  F4 切换像素显示");
 }
 readonly List<string> savedColors=new List<string>();
 static readonly string[] defaults={"24202B","594150","8B4057","BD736B","F4CFBC","FFF8E8","E9AE68","85BEB4","59739E","FFFFFF",
   "000000","594238","876080","C488AA","E2CCDD","F5EACD","A8BB85","40756D","394D61","87B5D8"};
 readonly UniformGrid chips=new UniformGrid{Columns=10,Margin=new Thickness(0,2,0,5)};
 readonly List<string> shownColors=new List<string>();
 static string SwatchFile{get{return Path.Combine(PaintFolder,"palette.txt");}}
 void StoreColor(string value,bool remove){
   var old=savedColors.ToArray();
   savedColors.Remove(value);if(!remove)savedColors.Insert(0,value);
   try{
     Directory.CreateDirectory(PaintFolder);File.WriteAllLines(SwatchFile,savedColors);
   }catch(Exception ex){savedColors.Clear();savedColors.AddRange(old);Warn(ex);}
   FillChips();
 }
 void FillChips(){
   chips.Children.Clear();shownColors.Clear();
   foreach(string code in savedColors.Concat(defaults).Distinct().Take(view.ActualHeight>=510?20:10)){
     var c=ParseRgb(code);int i=shownColors.Count;shownColors.Add(code);
     var item=Theme.Button(Stripe(new SolidColorBrush(c),18,17),"#"+code+(i<10?"   Shift + "+((i+1)%10):"")+(savedColors.Contains(code)?"   右键移除":""),Brushes.Transparent,1,()=>{SetInk(c);view.Focus();});
     item.BorderBrush=Theme.Ink("#55B3968C");item.Height=20;item.Margin=new Thickness(1);
     item.PreviewMouseRightButtonDown+=(s,e)=>{if(savedColors.Contains(code)){e.Handled=true;StoreColor(code,true);}};
     chips.Children.Add(item);
   }
 }
 readonly Canvas dockWheel=new Canvas{Width=210,Height=210,Background=Brushes.Transparent};
 readonly Image wheelFace=new Image{Width=210,Height=210};
 System.Windows.Shapes.Ellipse huePoint,valuePoint;
 double dockHue,drawnHue=-1;
 bool choosingHue;
 void UpdateWheel(){
   if(huePoint==null||dockWheel.Visibility!=Visibility.Visible)return;
   int high=Math.Max(ink.R,Math.Max(ink.G,ink.B)),low=Math.Min(ink.R,Math.Min(ink.G,ink.B));
   if(high!=low&&!choosingHue)dockHue=Math.Round(System.Drawing.Color.FromArgb(ink.R,ink.G,ink.B).GetHue())%360;
   if(drawnHue!=dockHue){drawnHue=dockHue;wheelFace.Source=WheelPixels(dockHue);}
   double a=dockHue*Math.PI/180,p=(high-low)/255.0;
   DotAt(huePoint,105+97*Math.Cos(a),105+97*Math.Sin(a));
   DotAt(valuePoint,62+129*p,105+74.48*(1+p-2*high/255.0));
 }
 void MoveWheel(Point pos){
   double x=pos.X-105,y=pos.Y-105;
   if(choosingHue){
     dockHue=Math.Round((Math.Atan2(y,x)*180/Math.PI+360)%360)%360;
     int hi=Math.Max(ink.R,Math.Max(ink.G,ink.B)),lo=Math.Min(ink.R,Math.Min(ink.G,ink.B));
     SetInk(Hsv(dockHue,hi==0?0:1-lo/(double)hi,hi/255.0));
   }else{
     double p=Clamp((x+43)/129,0,1),white=Clamp((1-p-y/74.48)*.5,0,1-p);
     SetInk(Hsv(dockHue,p+white==0?0:p/(p+white),p+white));
   }
 }
 void DockColors(StackPanel settings){
   try{if(File.Exists(SwatchFile))savedColors.AddRange(File.ReadAllLines(SwatchFile).Where(t=>t.Length==6&&t.All(Uri.IsHexDigit)).Select(t=>t.ToUpperInvariant()).Distinct());}
   catch(IOException){}catch(UnauthorizedAccessException){}
   var head=new DockPanel{Height=26};
   Add(head,Theme.Button(swatch,"前景色  ·  F7",Brushes.Transparent,2,PickColor),Dock.Left);
   hex.Margin=new Thickness(5,0,2,0);Add(head,Theme.Button(hex,"色值与色轮  ·  F7",Brushes.Transparent,3,PickColor),Dock.Left);
   var save=Theme.Button(Theme.Icon("plus",16,wine),"存入色板  ·  Shift + K",Theme.Ink("#F6EAE6"),3,()=>StoreColor(hex.Text,false));
   save.Width=25;Add(head,save,Dock.Right);
   var label=Label("色板  F7",12,true);label.HorizontalAlignment=HorizontalAlignment.Center;
   head.Children.Add(Theme.Button(label,"打开色轮与全部色板  F7",Brushes.Transparent,4,PickColor));
   settings.Children.Add(head);settings.Children.Add(chips);
   dockWheel.Children.Add(wheelFace);huePoint=CursorDot(dockWheel);valuePoint=CursorDot(dockWheel);
   RenderOptions.SetBitmapScalingMode(wheelFace,BitmapScalingMode.HighQuality);
   var holder=new Viewbox{Child=dockWheel,Margin=new Thickness(0,1,0,5)};
   settings.Children.Add(holder);
   dockWheel.MouseLeftButtonDown+=(s,e)=>{var p=e.GetPosition(dockWheel);choosingHue=(p-new Point(105,105)).Length>=89;dockWheel.CaptureMouse();MoveWheel(p);};
   dockWheel.MouseMove+=(s,e)=>{if(dockWheel.IsMouseCaptured)MoveWheel(e.GetPosition(dockWheel));};
   dockWheel.MouseLeftButtonUp+=(s,e)=>dockWheel.ReleaseMouseCapture();
   dockWheel.LostMouseCapture+=(s,e)=>choosingHue=false;
   Action fitDock=()=>{
     int rows=view.ActualHeight>=510?20:10;if(shownColors.Count!=rows)FillChips();
     holder.Visibility=dockWheel.Visibility=view.ActualHeight>=610?Visibility.Visible:Visibility.Collapsed;
     holder.Height=Clamp(view.ActualHeight-510,100,184);UpdateWheel();
   };
   view.SizeChanged+=(s,e)=>fitDock();fitDock();
 }
}
