using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Automation;

// The view is tangent to a horizontal drum. The vertical angle sets both
// the projected centre and the foreshortening of every item.
internal sealed partial class Wheel {
 sealed class Item {
   public Button Button;
   public Grid Surface;
   public FrameworkElement Selected;
   public ScaleTransform Size=new ScaleTransform();
   public TranslateTransform Move=new TranslateTransform();
   public Action Open;
 }
 readonly Grid host,root;
 readonly List<Item> items=new List<Item>();
 readonly Stopwatch timer=new Stopwatch();
 double position,from,seconds;
 int target,delta;
 bool running,flat;
 Point? pointer;
 // Movement uses screen coordinates so a stationary pointer cannot steal
 // selection when keyboard navigation or an animation moves a card under it.
 void PointerAt(int hit,Point screen){
   screen=new Point(Math.Round(screen.X),Math.Round(screen.Y));
   if(pointer.HasValue&&pointer.Value==screen)return;
   pointer=screen;
   if(!Flat||hit<0||hit>=items.Count||hit==Selected)return;
   if(!NativeTurn(hit-Selected)){target=hit;Finish();}
   AutomationProperties.SetName(host,AutomationProperties.GetName(items[hit].Button));
 }
 Button last;
 Window win;
 readonly string config;
 internal bool Standard;
 bool Flat{get{return items.Count<=2||flat&&items.Count<=5;}}
 internal bool IsList{get{return Flat;}}
 internal int Selected{get{return Index(target);}}
 int Index(int i){return items.Count==0?0:(i%items.Count+items.Count)%items.Count;}
 internal Wheel(Grid main,Grid grid,bool studio){
   root=main;host=grid;config=Path.Combine(Engine.Root,studio?"studio-view.txt":"menu-view.txt");
#if !TEST
   try{flat=File.Exists(config)&&File.ReadAllText(config).Trim()=="list";}catch(IOException){}catch(UnauthorizedAccessException){}
#endif
   if(!studio){EnableNative();root.QueryCursor+=(s,e)=>{if(Composed&&hover>=0){e.Cursor=Cursors.Hand;e.Handled=true;}};}
   host.Background=Brushes.Transparent;host.Focusable=true;host.FocusVisualStyle=null;
   host.SizeChanged+=(s,e)=>Paint();
   root.PreviewMouseMove+=(s,e)=>{
     if(Composed||!Flat||!host.IsVisible||!host.IsEnabled||e.LeftButton!=MouseButtonState.Released)return;
     var p=root.PointToScreen(e.GetPosition(root));
     PointerAt(items.FindIndex(i=>i.Button.IsMouseOver),p);
   };
   root.PreviewMouseWheel+=(s,e)=>{if(!host.IsVisible||!host.IsEnabled||items.Count<2)return;
     if(Flat)return;
     delta+=e.Delta;
     int steps=delta/120;delta-=steps*120;
     if(steps!=0){if(Keyboard.FocusedElement is Button&&!host.IsKeyboardFocusWithin)host.Focus();Turn(-steps);}
     e.Handled=true;};
   root.Loaded+=(s,e)=>{win=Window.GetWindow(root);if(win!=null){win.PreviewKeyDown-=Keys;win.PreviewKeyDown+=Keys;}Paint();};
   root.Unloaded+=(s,e)=>{if(win!=null)win.PreviewKeyDown-=Keys;win=null;Finish();};
   host.IsVisibleChanged+=(s,e)=>{if(!host.IsVisible)Finish();};
 }
 void Keys(object sender,KeyEventArgs e){
   if(e.Handled||!host.IsVisible||!host.IsEnabled||Keyboard.Modifiers!=ModifierKeys.None||items.Count==0||Quick.Editing(Keyboard.FocusedElement))return;
   int step=Quick.StepKey(e.Key);
   if(e.Key==Key.Home||e.Key==Key.End)step=(e.Key==Key.Home?0:items.Count-1)-Selected;
   if(step!=0){
      if(win!=null&&win.IsVisible){var p=root.PointToScreen(Mouse.GetPosition(root));pointer=new Point(Math.Round(p.X),Math.Round(p.Y));}
      host.Focus();Turn(step);e.Handled=true;
   }else if(e.Key==Key.Enter&&(!(Keyboard.FocusedElement is Button)||host.IsKeyboardFocusWithin)){
     e.Handled=true;if(!e.IsRepeat){Atmosphere.Play("open");items[Selected].Open();}
   }
 }
 internal void Clear(){
   pointer=null;Disable();Finish();items.Clear();host.Children.Clear();host.RowDefinitions.Clear();last=null;delta=0;
 }
 internal void Add(Button b,FrameworkElement selected,Action run){
   var v=new Item{Button=b,Selected=selected,Open=run,Surface=new Grid{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,RenderTransformOrigin=new Point(.5,.5)}};
   var transform=new TransformGroup();transform.Children.Add(v.Size);transform.Children.Add(v.Move);v.Surface.RenderTransform=transform;
   v.Surface.Children.Add(b);host.Children.Add(v.Surface);items.Add(v);
   b.GotKeyboardFocus+=(s,e)=>{if(Keyboard.IsKeyDown(Key.Tab)){int diff=items.IndexOf(v)-Selected;if(diff!=0)Turn(diff);}};
 }
 internal void Start(int initial){target=Index(initial);position=target;Paint();}
 internal void Toggle(){
   Finish();flat=!flat;
#if !TEST
   try{File.WriteAllText(config,flat?"list":"wheel");}catch(IOException){}catch(UnauthorizedAccessException){}
#endif
   Paint();Place();if(!Composed&&root.IsLoaded)Atmosphere.Enter(host);
 }
 internal void Turn(int step){
   if(step==0||items.Count<2)return;
   Atmosphere.Selection();
   if(NativeTurn(step))return;
   if(Flat){target=Index(target+step);Finish();return;}
   if(running)Step(timer.Elapsed.TotalSeconds);
   target+=Math.Sign(step)*Math.Min(Math.Abs(step),items.Count-1);
   from=position;
   if(Math.Abs(target-from)>items.Count)from+=Math.Round((target-from)/items.Count)*items.Count;
   seconds=.26+Math.Min(.12,.04*Math.Abs(target-from));
   if(host.IsVisible&&(Keyboard.IsKeyDown(Key.Up)||Keyboard.IsKeyDown(Key.Down)||Keyboard.IsKeyDown(Key.Home)||Keyboard.IsKeyDown(Key.End)))host.Focus();
   if(Atmosphere.Still){Finish();return;}
   timer.Restart();
   if(!running){running=true;CompositionTarget.Rendering+=Render;}
 }
 void Render(object sender,EventArgs args){Step(timer.Elapsed.TotalSeconds);}
 void Step(double time){
   double u=Math.Min(1,time/seconds);
   position=from+(target-from)*(1-Math.Pow(1-u,3.3));
   if(u>=1||Atmosphere.Still)Finish();else Paint();
 }
 void Finish(){
   if(running)CompositionTarget.Rendering-=Render;
   running=false;timer.Reset();target=Index(target);position=target;Paint();
 }
#if TEST
 internal void CheckPointer(){
   if(items.Count<2||items.Count>5)throw new Exception("Pointer test needs 2 to 5 items");
   bool previous=flat;int old=Selected;
   flat=true;Finish();Place();
   var p=new Point(120,118);
   PointerAt(0,p);if(Selected!=0)throw new Exception("Pointer did not select");
   Turn(1);PointerAt(0,p);if(Selected!=1)throw new Exception("Stationary pointer stole navigation");
   PointerAt(0,new Point(121,118));if(Selected!=0)throw new Exception("Pointer could not resume");
   if(!Composed&&(items[0].Selected.Opacity!=1||items[1].Selected.Opacity!=0))throw new Exception("Wrong pointer highlight");
   Console.WriteLine("PASS pointer -> keyboard -> stationary -> movement, native="+Composed);
   flat=previous;target=old;pointer=null;Finish();Place();
 }
 internal void TestPosition(double v){position=v;target=(int)Math.Round(v);Paint();}
 internal void TestSettle(){Finish();}
 internal void Verify(){
   if(Composed){NativeCheck();return;}
   if(items.Count==0)return;
   foreach(var v in items){
     if(v.Surface.Opacity<.01)continue;
     var t=v.Surface.TransformToAncestor(root);
     var r=t.TransformBounds(new Rect(v.Surface.RenderSize));
     if(r.Top<0||r.Bottom>root.ActualHeight+1||r.Left<0||r.Right>root.ActualWidth+1)throw new Exception("menu outside viewport "+r);
     if(v.Surface.Opacity>.25&&v.Surface.IsHitTestVisible){
       var point=new Point(r.Left+r.Width*.52,r.Top+r.Height*.52);
       DependencyObject at=null;
       if(root.IsVisible)at=root.InputHitTest(point) as DependencyObject;
       else VisualTreeHelper.HitTest(root,node=>{
         var ui=node as UIElement;
         return ui!=null&&(!ui.IsHitTestVisible||ui.Visibility!=Visibility.Visible)?HitTestFilterBehavior.ContinueSkipSelfAndChildren:HitTestFilterBehavior.Continue;
       },result=>{at=result.VisualHit;return HitTestResultBehavior.Stop;},new PointHitTestParameters(point));
       if(at==null||(!v.Button.IsAncestorOf(at)&&at!=v.Button))throw new Exception("input blocked "+v.Button.ToolTip+" at "+point+" by "+at+" visible="+root.IsVisible);
     }
   }
 }
#endif
 void Paint(){
   int count=items.Count;
   double w=host.ActualWidth,h=host.ActualHeight;
   if(w<=0||h<=0||count==0)return;
   int nearest=Index((int)Math.Floor(position+.5));
   double span=Math.Min(h,Math.Min(w*1.35,540));
   double stepAngle=count==3?.63:.445;
   double radius=span*(count==3?.423:.479);
   double rowHeight=Math.Min(count==3?83:78,span*(count==3?.206:.177));
   double width=Math.Min(w,445);
   for(int i=0;i<count;i++){
     var a=items[i];double d=i-position;d-=count*Math.Floor(d/count+.5);
     double dist=Math.Abs(d),theta=d*stepAngle;
     double facing=Math.Cos(theta);
     double depth=1/(1+.51*(1-facing));
     double x=count==3?1:depth,y=depth*(.63+.37*facing);
     double shift=radius*Math.Sin(theta)*(1-.09*(1-facing));
     double opacity=Math.Max(.38,1-.207*dist);
     double edge=Math.Min(1,Math.Max(0,(Math.Min(count,5)*.5-dist)*2.75));
     opacity*=edge*edge*(3-2*edge);
     double focus=Math.Max(0,1-dist);focus=focus*focus*(3-2*focus);
     if(Flat){
       rowHeight=Math.Min(71,h/Math.Max(5,count)-8);width=Math.Min(w-18,425);
       x=y=1;shift=(i-(count-1)*.5)*Math.Min(85,rowHeight+8);opacity=1;focus=i==nearest?1:0;
     }
     if(rowHeight<1||width<1)return;
     if(a.Surface.Width!=Math.Round(width))a.Surface.Width=Math.Round(width);
     double height=Math.Round(rowHeight);
     if(a.Surface.Height!=height)a.Surface.Height=height;
     if(count==3)y=1-.34*(1-y);
     a.Size.ScaleX=x;a.Size.ScaleY=y;a.Move.Y=running||position!=target?shift:Math.Round(shift);
     a.Surface.Opacity=opacity;a.Selected.Opacity=focus;
     if(a.Surface.IsHitTestVisible!=(opacity>.22))a.Surface.IsHitTestVisible=opacity>.22;
     if(Panel.GetZIndex(a.Surface)!=(i==nearest?2:1))Panel.SetZIndex(a.Surface,i==nearest?2:1);
     if(a.Button.IsTabStop!=(Flat||i==nearest))a.Button.IsTabStop=Flat||i==nearest;
   }
   if(last!=items[nearest].Button){
      last=items[nearest].Button;
      AutomationProperties.SetName(host,AutomationProperties.GetName(last));
   }
 }
}
