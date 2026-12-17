using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Automation;
using P=System.Windows.Shapes.Path;

internal static class WorkspaceBar {
 static readonly ControlTemplate action=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate TargetType='Button' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
  <Grid Background='Transparent'>
   <Path Data='M0,0 H9.25 L10,2 V10 H.75 L0,8 Z' Stretch='Fill' Fill='{TemplateBinding Background}' Stroke='{TemplateBinding BorderBrush}' StrokeThickness='1'/>
   <Path Name='hover' Data='M0,0 H9.25 L10,2 V10 H.75 L0,8 Z' Stretch='Fill' Fill='#33FFD6B6' Opacity='0'/>
   <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center'/>
  </Grid>
  <ControlTemplate.Triggers>
   <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='hover' Property='Opacity' Value='1'/></Trigger>
   <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='hover' Property='Opacity' Value='.8'/></Trigger>
   <Trigger Property='IsPressed' Value='True'><Setter Property='Opacity' Value='.72'/></Trigger>
   <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.53'/></Trigger>
  </ControlTemplate.Triggers>
 </ControlTemplate>");
 static readonly ControlTemplate choice=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate TargetType='MenuItem' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
   <Border Name='bg' CornerRadius='3' Padding='12,8' Background='Transparent' Margin='0,1'>
    <ContentPresenter ContentSource='Header'/>
   </Border>
   <ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='bg' Property='Background' Value='#32CB8974'/></Trigger></ControlTemplate.Triggers>
 </ControlTemplate>");
 internal static Brush Back(){
   var b=new LinearGradientBrush{StartPoint=new Point(),EndPoint=new Point(1,.3)};
   b.GradientStops.Add(new GradientStop(Color.FromRgb(82,48,68),0));
   b.GradientStops.Add(new GradientStop(Color.FromRgb(134,65,85),.55));
   b.GradientStops.Add(new GradientStop(Color.FromRgb(103,55,76),1));
   return b;
 }
 static StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};}
 internal static UIElement Mark(string title,bool compact,Action toggle){
   var row=Row();row.Margin=new Thickness(13,0,compact?10:12,0);
   var emblem=new Grid{Width=26,Height=26,Margin=new Thickness(0,0,8,0)};
   emblem.Children.Add(new P{Data=Geometry.Parse("M1,13 L13,1 25,13 13,25Z M5,13 L13,5 21,13 13,21Z"),Stroke=Theme.Ink("#D9EEBC96"),StrokeThickness=.85});
   emblem.Children.Add(new P{Data=Geometry.Parse("M7,13 L12,11 13,6 15,11 20,13 15,15 13,20 11,15Z"),Fill=Theme.Ink("#FFDFB1")});
   row.Children.Add(emblem);row.Children.Add(Theme.Text(title,compact?16.5:18,"#FFFBF4",true));
   var icon=new P{Data=Geometry.Parse("M1,2 H19 V17 H1Z M6,2 V17 M14,2 V17"),Stroke=Theme.Ink("#FFE3C2"),StrokeLineJoin=PenLineJoin.Round,StrokeThickness=1.35,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
   var button=Theme.Button(icon,"收起或展开两侧工具栏  F8",Brushes.Transparent,4,toggle);
   button.Height=31;button.Width=32;button.Margin=new Thickness(6,0,0,0);row.Children.Add(button);
   return row;
 }
 static UIElement Symbol(string name,string color){
   if(name=="export"||name=="save"||name=="undo"||name=="redo"){
     var d=name=="save"?"M4,3 H16 L20,7 V21 H4Z M8,3 V10 H16 V3 M8,21 V15 H16 V21":
       name=="export"?"M4,13 V20 H20 V13 M12,3 V15 M7,8 L12,3 17,8":
       name=="undo"?"M8,5 L3,10 8,15 M3,10 H14 Q21,10 21,18":"M16,5 L21,10 16,15 M21,10 H10 Q3,10 3,18";
     var tile=new Canvas{Width=24,Height=24};
     tile.Children.Add(new P{Data=Geometry.Parse(d),Stroke=Theme.Ink(color),StrokeThickness=1.8,StrokeLineJoin=PenLineJoin.Round});
     return new Viewbox{Width=17,Height=17,Child=tile,VerticalAlignment=VerticalAlignment.Center};
   }
   return Theme.Icon(name,16,color);
 }
 static void StyleAction(Button b,string icon,string text,bool main,bool border){
   b.Template=action;b.MinHeight=30;b.Height=32;b.Padding=new Thickness(8,0,8,0);
   b.Background=main?Theme.Fade("#FFDFB1","#EAAF85",65):Theme.Ink(border?"#22502031":"#01000000");
   b.BorderBrush=Theme.Ink(main?"#FFEDD1":border?"#57FFD9BB":"#00FFFFFF");
   b.Foreground=Theme.Ink(main?"#59303D":"#FFFBF6");
   if(text==null)return;
   var row=Row();
   if(icon!=null)row.Children.Add(Symbol(icon,main?"#793C45":"#FFDFB1"));
   var label=Theme.Text(text,12.5,main?"#5D3040":"#FFFAF5",true);
   label.Margin=new Thickness(icon==null?0:5,0,0,0);row.Children.Add(label);
   AutomationProperties.SetName(b,text);b.Content=row;
 }
 internal static Button ActionButton(string icon,string label,string hint,Action apply,bool main=false,bool edge=false){
   var b=Theme.Button(new Grid(),hint,Brushes.Transparent,2,apply);
   StyleAction(b,icon,label,main,edge);b.Margin=new Thickness(1,0,1,0);
   return b;
 }
 internal static ContextMenu Studio(DockPanel bar,Func<string,Button> button,Action toggle){
   bar.Background=Back();var holder=(StackPanel)bar.Children[0];holder.Margin=new Thickness(0);
   holder.Children.Clear();holder.Children.Add(Mark("角色工作室",false,toggle));
   StyleAction(button("Open"),"folder","打开文件",false,false);
   StyleAction(button("Example"),"studio","案例 ▾",false,true);
   StyleAction(button("Save"),"save","另存工程",false,true);
   StyleAction(button("Export"),"export","导出 PNG",false,false);
   StyleAction(button("Run"),null,null,true,true);
   StyleAction(button("ClipOptions"),null,"管理",false,true);
   button("ClipOptions").Width=51;
   foreach(var key in new[]{"Open","Save","Export"}){
     var b=button(key);b.ToolTip=AutomationProperties.GetName(b);
     var caption=((StackPanel)b.Content).Children[1];
     Action<double> resize=width=>{
       bool compact=width<920;
       caption.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
       b.Width=compact?37:double.NaN;
     };
     bar.SizeChanged+=(o,e)=>resize(e.NewSize.Width);resize(bar.ActualWidth);
   }
   foreach(string name in new[]{"Loop","Rate"})StyleAction(button(name),null,null,false,true);
   var menu=new ContextMenu{PlacementTarget=button("Example"),Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,VerticalOffset=6,
     Background=Theme.Ink("#FFFDF9"),BorderBrush=Theme.Ink("#D9ABA0"),MinWidth=228};
   menu.Template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ContextMenu'>
     <Border CornerRadius='5' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' Padding='5'>
       <StackPanel><Border Background='#975164' Width='38' Height='2' HorizontalAlignment='Left' Margin='6,0,0,4'/><ItemsPresenter/></StackPanel>
     </Border>
   </ControlTemplate>");
   return menu;
 }
 internal static MenuItem Example(string title,bool image){
   var row=Row();row.Children.Add(Theme.Icon(image?"assets":"motion",18,"#965264"));
   var text=Theme.Text(title,13,"#563945",true);text.Margin=new Thickness(10,0,7,0);row.Children.Add(text);
   var item=new MenuItem{Header=row,Template=choice,Cursor=System.Windows.Input.Cursors.Hand};
   AutomationProperties.SetName(item,title);return item;
 }
}

internal sealed partial class PaintPage {
 Button transfer;
 readonly TextBlock layerCount=Label("",11.5,true);
 void Toolbar(){
   var bar=new DockPanel{Height=50,Background=WorkspaceBar.Back()};
   Add(bar,WorkspaceBar.Mark("绘画",true,TogglePaintDock),Dock.Left);
   var files=Row();
   files.Children.Add(WorkspaceBar.ActionButton("plus","新建","新建画布  Ctrl + N",New));
   files.Children.Add(WorkspaceBar.ActionButton("folder","打开","打开 PSD 或图片  Ctrl + O",Open));
   files.Children.Add(WorkspaceBar.ActionButton("save","另存 PSD","另存分层副本  Ctrl + S",()=>Save(true),true));
   var export=WorkspaceBar.ActionButton("export","导出 PNG","导出可见图层合成图   Ctrl + Shift + S",()=>Save(false));
   files.Children.Add(export);
   transfer=WorkspaceBar.ActionButton("studio","送入工作室","将分层画稿送入角色工作室或回传到原工程   Ctrl + Enter",SendToStudio,false,true);
   files.Children.Add(transfer);
   Add(bar,files,Dock.Left);
   var hist=Row();hist.Margin=new Thickness(0,0,10,0);
   undo=WorkspaceBar.ActionButton("undo","撤销","Ctrl + Z",()=>History(false));
   redo=WorkspaceBar.ActionButton("redo","重做","Ctrl + Shift + Z",()=>History(true));
   hist.Children.Add(undo);hist.Children.Add(redo);
   hist.Children.Add(WorkspaceBar.ActionButton("settings","色相 / 饱和度","Ctrl + U",Adjust,false,true));
   Add(bar,hist,Dock.Right);
   fileLabel.Foreground=Theme.Ink("#F7E1D9");fileLabel.FontSize=12;fileLabel.FontWeight=FontWeights.Normal;
   fileLabel.Margin=new Thickness(13,0,7,0);bar.Children.Add(fileLabel);
   bar.SizeChanged+=(o,e)=>{
     RefreshState();bool compact=e.NewSize.Width<998;
     ((StackPanel)export.Content).Children[1].Visibility=e.NewSize.Width<925?Visibility.Collapsed:Visibility.Visible;
     foreach(var b in new[]{undo,redo}){
       var row=(StackPanel)b.Content;row.Children[1].Visibility=compact?Visibility.Collapsed:Visibility.Visible;
     }
   };
   Add(desk,bar,Dock.Top);
 }
 static UIElement Rule(){
   var grid=new Grid{Height=10,Margin=new Thickness(0,1,0,1)};
   grid.Children.Add(new Border{Height=1,Background=Theme.Ink("#5EB98180"),VerticalAlignment=VerticalAlignment.Center});
   grid.Children.Add(new P{Data=Geometry.Parse("M0,4 L4,0 8,4 4,8Z"),Fill=Theme.Ink("#AB7868"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
   return grid;
 }
 void PaletteTools(){
   var strip=new StackPanel{Width=96,Margin=new Thickness(3,3,3,3)};
   var all=tools.ToList();
   var content=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
   content.Children.Add(Theme.Icon("settings",19,"#9F5361"));content.Children.Add(Label("色板",12,true));
   var send=Theme.Button(content,"色轮与色板   F7",Brushes.Transparent,4,PickColor);
   send.Margin=new Thickness(1);all.Add(send);
   foreach(var group in new[]{new[]{7,4,5,9,10,3},new[]{0,12,13,14,2,1,6,17,15,16},new[]{8,11}}){
     if(strip.Children.Count>0)strip.Children.Add(Rule());
     var pair=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
     foreach(var i in group)pair.Children.Add(all[i]);
     strip.Children.Add(pair);
   }
   Action fitButtons=()=>{
     double h=Clamp(Math.Floor((view.ActualHeight-36)/9)-2,40,56);
     foreach(var t in all)t.Height=h;
   };
   view.SizeChanged+=(s,e)=>fitButtons();fitButtons();
   var scroll=new ScrollViewer{Content=strip,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   Theme.StyleRail(scroll);
   leftStrip=new Border{Background=Theme.Ink("#FCF6F1"),Child=scroll};Add(desk,leftStrip,Dock.Left);
 }
 FrameworkElement leftStrip,rightStrip;
 internal void TogglePaintDock(){
   if(sheet!=null||drag||sizing)return;
   var w=view.ActualWidth;
   leftStrip.Visibility=rightStrip.Visibility=leftStrip.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
   desk.UpdateLayout();
   if(!fit){var m=camera.Matrix;Position(m.M11,m.OffsetX+(view.ActualWidth-w)/2,m.OffsetY);}
   view.Focus();
 }
 UIElement LayerHeading(){
   var row=new DockPanel{Height=31};
   Add(row,Theme.Icon("studio",17,"#8D4959"),Dock.Left);
   var name=Label("图层",14,true);name.Margin=new Thickness(6,0,4,0);Add(row,name,Dock.Left);
   var actions=Row();
   foreach(var pair in new[]{Tuple.Create("plus","新建空白图层  Ctrl + Shift + N",(Action)(()=>NewLayer(false))),Tuple.Create("restore","复制本层或选区  Ctrl + J",(Action)(()=>NewLayer(true))),
       Tuple.Create("prev","上移图层   Ctrl + ]",(Action)(()=>ShiftLayer(1))),Tuple.Create("next","下移图层   Ctrl + [",(Action)(()=>ShiftLayer(-1)))}){
     var icon=Theme.Icon(pair.Item1,17,"#834858");
     if(pair.Item1=="prev"||pair.Item1=="next")icon.LayoutTransform=new RotateTransform(90);
     var b=Theme.Button(icon,pair.Item2,Theme.Ink("#F7EDE8"),4,pair.Item3);
     b.Width=27;b.Height=25;b.Margin=new Thickness(2,0,0,0);actions.Children.Add(b);
   }
   Add(row,actions,Dock.Right);layerCount.Foreground=Theme.Ink("#956E6A");row.Children.Add(layerCount);return row;
 }
}
internal sealed partial class Studio {
 internal void ToggleStudioDock(){
   if(running||busy||info==null)return;
   var left=G<FrameworkElement>("Left");var right=G<FrameworkElement>("Right");
   left.Visibility=right.Visibility=left.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
 }
}
