using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

// The picker is part of the same window. Its transparent charcoal surface
// and light lettering are shared by both palettes and the floating pet.
internal sealed partial class CompanionGames {
 const string Ivory="#FFF7ED",Silver="#D6CED1",Champagne="#FFDFB1";
 const double CardW=196,CardH=262;
 readonly List<Button> cards=new List<Button>();
 readonly List<string> names=new List<string>();
 readonly List<TextBlock> flags=new List<TextBlock>();
 readonly List<Grid> trim=new List<Grid>();
 readonly System.Windows.Controls.Primitives.UniformGrid shelf=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};
 readonly Grid picker=new Grid{Visibility=Visibility.Collapsed,Focusable=true};
 readonly Grid gameHeader=new Grid();
 readonly DockPanel foot=new DockPanel{LastChildFill=false};
 readonly TextBlock title=Theme.Text("",16,Ink,true),indexText=Theme.Text("",13,Silver);
 readonly FrameworkElement hint=Theme.Text("A / D   或   ← / →   切换",13,Silver);
 readonly TextBlock launchText=Theme.Text("开始游戏",14,Ivory,true);
 readonly Grid dialog=new Grid();
 readonly Viewbox pickerScale=new Viewbox{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
 readonly Func<Grid> pickerLayer;
 readonly Action startGame,exitPicker;
 internal Action<Action> LayerPicker;
 Button prev,next,launch;
 int chosen,first,slots;
 bool layered;
 internal bool Choosing{get{return picker.Visibility==Visibility.Visible;}}
 static Button PickerButton(string icon,string tip,Action action){
   var b=Theme.Button(Theme.Icon(icon,18,Ivory),tip,Brushes.Transparent,5,action);
   b.Width=36;b.Height=36;return b;
 }
 void BuildPicker(Action back){
   Panel.SetZIndex(picker,360);
   KeyboardNavigation.SetTabNavigation(picker,KeyboardNavigationMode.Cycle);
   picker.PreviewMouseRightButtonDown+=(s,e)=>{e.Handled=true;back();};
   picker.MouseLeftButtonDown+=(s,e)=>{if(!dialog.IsMouseOver){e.Handled=true;back();}};
   picker.Background=Backdrop(false);
   tide.Background=Backdrop(true);picker.Children.Add(tide);
   var facets=new Canvas{IsHitTestVisible=false,ClipToBounds=true};
   picker.Children.Add(facets);
   var stroke=Art("M0,600 L465,0 M15,600 L480,0 M850,600 L1315,0","#21F7D7BA",1);
   var slash=Art("M0,0 H272 L0,362 Z M1330,242 L1058,600 H1330 Z",null,0,"#0FEBCEC4");
   facets.Children.Add(stroke);facets.Children.Add(slash);
   facets.SizeChanged+=(s,e)=>{
     stroke.RenderTransform=slash.RenderTransform=new ScaleTransform(e.NewSize.Width/1330,e.NewSize.Height/600);
   };
   picker.Children.Add(pickerScale);pickerScale.Child=dialog;
   var panel=new StackPanel{Margin=new Thickness(12,15,12,20)};dialog.Children.Add(panel);
   var head=new DockPanel{Margin=new Thickness(13,0,7,12),LastChildFill=false};panel.Children.Add(head);
   var x=PickerButton("close","关闭小游戏选择  ·  Esc",back);
   x.Uid="silent";DockPanel.SetDock(x,Dock.Right);head.Children.Add(x);
   head.Children.Add(Theme.Icon("games",22,Champagne));
   var name=Theme.Text("小游戏",18,Ivory,true);name.Margin=new Thickness(9,0,16,0);head.Children.Add(name);
   indexText.FontFamily=new FontFamily("Consolas");head.Children.Add(indexText);
   var row=new DockPanel{Height=CardH+4};panel.Children.Add(row);
   prev=PickerButton("prev","上一个游戏 · A / ←",()=>Shift(-1));
   next=PickerButton("next","下一个游戏 · D / →",()=>Shift(1));
   foreach(var b in new[]{prev,next}){
     b.Height=58;
     DockPanel.SetDock(b,b==prev?Dock.Left:Dock.Right);row.Children.Add(b);
   }
   row.Children.Add(shelf);
   progress.ClipToBounds=true;progressFill.RenderTransform=cursor;progress.Children.Add(progressFill);panel.Children.Add(progress);
   progress.SizeChanged+=(s,e)=>MoveProgress(false);
   var bottom=new DockPanel{LastChildFill=false,Margin=new Thickness(15,20,14,0)};panel.Children.Add(bottom);
   var action=Across();action.HorizontalAlignment=HorizontalAlignment.Center;
   action.Children.Add(launchText);
   var arrow=Theme.Icon("next",14,Champagne);arrow.Margin=new Thickness(10,0,0,0);action.Children.Add(arrow);
   launch=Theme.Button(action,"开始所选游戏 · Enter",Theme.Fade("#79384F","#994E5C",20),4,()=>Select(chosen));
   launch.BorderBrush=Theme.Ink("#62F6B690");
   launch.Width=138;launch.Height=38;DockPanel.SetDock(launch,Dock.Right);bottom.Children.Add(launch);bottom.Children.Add(hint);
   AddCard("三连棋","抢先连成一线",BoardEmblem());
   AddCard("方块云","拿到最后一块",CloudEmblem());
   picker.SizeChanged+=(s,e)=>LayoutCards(e.NewSize.Width);
   Children.Add(gameHeader);gameHeader.Margin=new Thickness(-5,0,5,0);
   var choose=Link("back","选游戏",()=>{ShowPicker();Atmosphere.Returned();});
   choose.ToolTip="返回游戏选择  ·  Esc";choose.Width=82;choose.HorizontalAlignment=HorizontalAlignment.Left;choose.Uid="silent";
   gameHeader.Children.Add(choose);title.HorizontalAlignment=HorizontalAlignment.Right;gameHeader.Children.Add(title);
 }
 readonly Border tide=new Border{IsHitTestVisible=false};
 readonly Grid progress=new Grid{Height=3,Margin=new Thickness(60,19,60,0),Background=Theme.Ink("#39FFF2E2")};
 readonly Border progressFill=new Border{HorizontalAlignment=HorizontalAlignment.Left,Background=Theme.Ink(Champagne)};
 readonly TranslateTransform cursor=new TranslateTransform();
 static LinearGradientBrush Backdrop(bool blue){
   var bg=new LinearGradientBrush{StartPoint=new Point(0,.1),EndPoint=new Point(1,.85)};
   var colors=blue?new[]{"#E804101B","#E80F1720","#DF163038","#EB247577"}:new[]{"#E1843454","#E138172B","#DF100D16","#E8000207"};
   for(int i=0;i<colors.Length;i++)bg.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(colors[i]),new[]{0,.32,.68,1}[i]));
   bg.Freeze();return bg;
 }
 void MoveProgress(bool animate){
   double width=progress.ActualWidth;
   if(width<=0||cards.Count==0)return;
   double x=width*(chosen+1)/cards.Count;
   progressFill.Width=width;
   if(animate)Atmosphere.Tween(cursor,TranslateTransform.XProperty,x-width,245);
   else{cursor.BeginAnimation(TranslateTransform.XProperty,null);cursor.X=x-width;}
 }
 internal void ShowPicker(){
   reply.Stop();StopRemark();chosen=mode;
   var layer=pickerLayer();
   if(picker.Parent!=layer){HidePicker();layer.Children.Add(picker);}
   layered=layer!=Parent;

   picker.Opacity=0;picker.Visibility=Visibility.Visible;
   for(int i=0;i<cards.Count;i++){
     bool started=i==0?Array.Exists(marks,x=>x!=0):left<blocks.Length;
     flags[i].Text=started?(finished[i]?"再玩":"继续"):"";
   }
   LayoutCards(layer.ActualWidth);picker.UpdateLayout();picker.Focus();
   if(layered)LayerPicker(RevealPicker);else RevealPicker();
 }
 void RevealPicker(){
   if(!Choosing)return;
   picker.Opacity=1;
   RevealCards();Atmosphere.Enter(dialog);
 }
 internal void HidePicker(){
   picker.Visibility=Visibility.Collapsed;
   if(layered){layered=false;LayerPicker(null);}
   var layer=picker.Parent as Grid;if(layer!=null)layer.Children.Remove(picker);
 }
 void LayoutCards(double width){
   bool compact=width<540;
   slots=Math.Min(cards.Count,compact?1:2);
   first=(chosen/slots)*slots;
   shelf.Columns=slots;
   pickerScale.Margin=new Thickness(compact?0:26);
   pickerScale.MaxWidth=compact?360:832;
   progress.Margin=new Thickness(compact?38:60,compact?10:19,compact?38:60,0);
   dialog.Width=compact?342:570;
   prev.Width=next.Width=compact?32:42;
   hint.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
   launch.HorizontalAlignment=compact?HorizontalAlignment.Center:HorizontalAlignment.Right;
   DockPanel.SetDock(launch,compact?Dock.Top:Dock.Right);
   UpdateChoice(false);
 }
 void UpdateChoice(bool animate){
   for(int i=0;i<cards.Count;i++){
     var b=cards[i];b.Visibility=i>=first&&i<first+slots?Visibility.Visible:Visibility.Collapsed;
     bool selected=i==chosen;
     b.Opacity=selected?1:.84;
     trim[i].Visibility=selected?Visibility.Visible:Visibility.Hidden;
     var scale=(ScaleTransform)b.RenderTransform;
     double target=selected?1:.94;
     Atmosphere.Tween(scale,ScaleTransform.ScaleXProperty,target,animate?175:1);
     Atmosphere.Tween(scale,ScaleTransform.ScaleYProperty,target,animate?175:1);
   }
   MoveProgress(animate);
   double opacity=chosen%2;
   if(animate&&!Atmosphere.Still)tide.BeginAnimation(OpacityProperty,new DoubleAnimation(opacity,TimeSpan.FromMilliseconds(350)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
   else{tide.BeginAnimation(OpacityProperty,null);tide.Opacity=opacity;}
   indexText.Text=(chosen+1).ToString("00")+" / "+cards.Count.ToString("00");
   launchText.Text=finished[chosen]?"再来一局":flags[chosen].Text=="继续"?"继续游戏":"开始游戏";
 }
 void Shift(int direction){
   chosen=(chosen+direction+cards.Count)%cards.Count;
   int page=chosen/slots*slots;bool change=page!=first;first=page;
   UpdateChoice(true);
   if(change)Atmosphere.Enter(shelf);
   Atmosphere.Selection();
 }
 internal bool PickerKey(KeyEventArgs e){
   if(!Choosing)return false;
   if(e.Key==Key.Escape){if(!e.IsRepeat)exitPicker();return true;}
   if(Keyboard.Modifiers!=ModifierKeys.None)return false;
   if(e.Key==Key.Left||e.Key==Key.A){if(!e.IsRepeat)Shift(-1);return true;}
   if(e.Key==Key.Right||e.Key==Key.D){if(!e.IsRepeat)Shift(1);return true;}
   if(e.Key==Key.Enter){if(!e.IsRepeat)Select(chosen);return true;}
   return false;
 }
 static Grid BoardEmblem(){
   var art=new Grid{Width=100,Height=100};
   art.Children.Add(Art("M17,12 H30 M9,21 V32 M84,76 V87 H71 M15,37 H84 M15,62 H84 M37,14 V86 M62,14 V86","#8BFDE0C9",1));
   art.Children.Add(Art("M25,17 L33,25 25,33 17,25 Z M49,41 L58,50 49,59 40,50 Z M74,66 L82,74 74,82 66,74 Z","#FFE1B6",2.1,"#46FFD697"));
   art.Children.Add(Art("M81,25 A7,7 0 1 0 67,25 A7,7 0 1 0 81,25 M32,74 A7,7 0 1 0 18,74 A7,7 0 1 0 32,74","#99E0D7",2.4));
   return art;
 }
 static Grid CloudEmblem(){
   var art=new Grid{Width=100,Height=100};
   art.Children.Add(Art("M10,73 H31 L39,81 H73 M63,21 L68,16 H85 M20,22 V32 M15,27 H25","#ABD6E4DF",1.1));
   art.Children.Add(Art("M77,23 L79,30 86,32 79,34 77,41 75,34 68,32 75,30 Z",null,0,"#FFD998"));
   foreach(var p in new[]{new Point(49,36),new Point(30,47),new Point(68,47),new Point(49,58),new Point(49,16)}){
     var block=new Canvas{RenderTransform=new TranslateTransform(p.X,p.Y)};
     block.Children.Add(Art("M0,0 L17,9 0,18 -17,9 Z","#326066",1,"#FFDD9E"));
     block.Children.Add(Art("M-17,9 L0,18 V36 L-17,27 Z","#326066",1,"#CC8B73"));
     block.Children.Add(Art("M17,9 L0,18 V36 L17,27 Z","#326066",1,"#80B8B4"));
     art.Children.Add(block);
   }
   return art;
 }
 void AddCard(string name,string description,Grid emblem){
   int i=cards.Count;names.Add(name);
   bool berry=i%2==0;
   var panel=new Grid{Width=CardW,Height=CardH,ClipToBounds=true};
   const string outline="M1,21 L21,1 H195 V241 L175,261 H1 Z";
   var paper=Art(outline,null,0);
   paper.Fill=Theme.Fade(berry?"#F75F3147":"#F11D414C",berry?"#ED211D2A":"#ED161F29",83);
   panel.Children.Add(paper);
   var band=Art("M1,21 L21,1 H195 V125 L1,170 Z",null,0);
   band.Fill=berry?Theme.Fade("#994B62","#633348",40):Theme.Fade("#407978","#27495A",40);
   panel.Children.Add(band);
   panel.Children.Add(Art("M1,103 L106,1 H126 L1,124 Z M132,139 L195,49 V125 Z M1,21 L21,1 H68 L1,69 Z",null,0,"#18FFE5CE"));
   panel.Children.Add(Art("M20,165 L178,1 M162,30 H181 V47 M14,142 V127 M1,170 L195,125","#42FFEDDE",1));
   panel.Children.Add(Art("M1,170 L92,149 84,156 1,175 Z M151,135 L195,125 V128 L148,139 Z",null,0,berry?"#BBE9A889":"#B679C7BE"));
   panel.Children.Add(Art("M149,39 L151,45 157,47 151,49 149,55 147,49 141,47 147,45 Z M34,99 L37,102 34,105 31,102 Z",null,0,"#FFDD9E"));
   var icon=new Viewbox{Width=119,Height=119,Child=emblem,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,20,0,0)};
   var tilt=new RotateTransform();icon.RenderTransform=tilt;icon.RenderTransformOrigin=new Point(.5,.5);
   panel.Children.Add(icon);
   var number=Theme.Text((i+1).ToString("00"),13,Champagne,true);
   number.FontFamily=new FontFamily("Consolas");number.Margin=new Thickness(20,15,0,0);number.VerticalAlignment=VerticalAlignment.Top;
   panel.Children.Add(number);
   var flag=Theme.Text("",12.5,Ivory,true);flags.Add(flag);
   flag.HorizontalAlignment=HorizontalAlignment.Right;flag.VerticalAlignment=VerticalAlignment.Top;flag.Margin=new Thickness(0,13,15,0);panel.Children.Add(flag);
   var text=new StackPanel{Margin=new Thickness(19,176,10,0),VerticalAlignment=VerticalAlignment.Top};
   text.Children.Add(Theme.Text(name,21,Ivory,true));
   var desc=Theme.Text(description,14,Silver);desc.Margin=new Thickness(0,6,0,0);text.Children.Add(desc);panel.Children.Add(text);
   panel.Children.Add(Art(outline,"#6FF1E7DE",1));
   var selected=new Grid{IsHitTestVisible=false};
   selected.Children.Add(Art(outline,Champagne,1.6));
   selected.Children.Add(Art("M2,22 L22,2 H65 L60,6 H24 L2,28 Z M194,240 L174,260 H133 L139,256 H172 L194,234 Z",null,0,"#FFDD9E"));
   selected.Children.Add(Art("M164,191 L170,197 164,203 158,197 Z",Champagne,1.4,"#4AFFDD9E"));
   trim.Add(selected);panel.Children.Add(selected);
   var scale=new Viewbox{Child=panel,Stretch=Stretch.Uniform};
   var button=Theme.Button(scale,name+"  ·  "+description,Brushes.Transparent,0,()=>Select(i));
   button.Width=CardW+2;button.Height=CardH+2;
   button.RenderTransformOrigin=new Point(.5,.5);button.RenderTransform=new ScaleTransform();
   button.MouseEnter+=(s,e)=>Atmosphere.Tween(tilt,RotateTransform.AngleProperty,berry?-6:5,185);
   button.MouseLeave+=(s,e)=>Atmosphere.Tween(tilt,RotateTransform.AngleProperty,0,210);
   button.Clip=Geometry.Parse(outline).Clone();button.Clip.Transform=new TranslateTransform(1,1);
   cards.Add(button);shelf.Children.Add(button);
 }
 // Open the angled mask on the artwork. The lettering itself never scales.
 void RevealCards(){
   int order=0;
   foreach(var card in cards){
     var panel=(Grid)((Viewbox)card.Content).Child;
     panel.Clip=null;
     if(Atmosphere.Still)continue;
     var edge=new TranslateTransform(-300,0);
     var transform=new TransformGroup();transform.Children.Add(new SkewTransform(-19,0));transform.Children.Add(edge);
     var mask=new RectangleGeometry(new Rect(0,0,299,CardH)){Transform=transform};panel.Clip=mask;
     var wipe=new DoubleAnimation(-300,0,TimeSpan.FromMilliseconds(345)){
       BeginTime=TimeSpan.FromMilliseconds(45+Math.Min(order++,4)*85),EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}
     };
     wipe.Completed+=(s,e)=>{if(panel.Clip==mask)panel.Clip=null;};
     edge.BeginAnimation(TranslateTransform.XProperty,wipe);
     Atmosphere.Enter(panel,Math.Min(4,order)*30);
   }
 }
}
