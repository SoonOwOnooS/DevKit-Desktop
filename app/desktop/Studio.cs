using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Reflection;
using System.Runtime.InteropServices;
using Path=System.IO.Path;

internal sealed partial class Handles:FrameworkElement {
 internal int focusJoint=-1;
 // The part owner is visual feedback only. The active chain still receives
 // checkbox edits and wins hit tests at overlapping joints.
 internal int owner=-1;
 internal bool OwnsPart(int index){return owner==-2?index<2:owner==index;}
 internal int[] branches;
 internal int revealed=-1;
 internal bool Suppressed(int i){
   return branches!=null&&i>=0&&i<branches.Length&&branches[i]==1&&i!=revealed;
 }
 public RenderReply frame; public double[] box;
 public readonly List<Handle> pts=new List<Handle>();
 public Point Map(Handle p){return new Point((p.x-box[0])*ActualWidth/box[2],(p.y-box[1])*ActualHeight/box[3]);}
 public Handle Near(Point q){
   if(frame==null||box==null)return null;
   Handle best=null;double d=15;
   foreach(var p in pts){
    if(p.id==-1&&Suppressed(p.i))continue;
    double v=(Map(p)-q).Length;
    if(p.id==-1&&p.i==chain&&v<=5&&best!=null&&best.i!=chain){d=v;best=p;continue;}
    if(v<d||best!=null&&v<=d+.1&&p.id<0&&p.i==chain){d=v;best=p;}
   }
   return best;
 }
 static Dictionary<int,double> Axis(int[] ticks,double pitch){
   var result=new Dictionary<int,double>();
   for(int i=0;i<ticks.Length;i++){
     int n=ticks.Length-1,step=1;
     while(step*2<=n&&i%(step*2)==0)step*=2;
     double t=Math.Min(1,Math.Max(0,(pitch*step-10)/7));
     result[ticks[i]]=i==0||i==n||i==n/2?1:t*t*(3-2*t);
   }
   return result;
 }


 // Every unfrozen Freezable adds a change listener per drawing command.
 // Dense meshes can otherwise spend more time unwiring the last frame
 // than solving and displaying the next one.
 static T Frozen<T>(T value) where T:Freezable {value.Freeze();return value;}
 static readonly Pen ownerRim=Frozen(new Pen(Theme.Ink("#823749"),8));
 static readonly Pen ownerLine=Frozen(new Pen(Theme.Ink("#FFD8B7"),3));
 static readonly Pen edge=Frozen(new Pen(new SolidColorBrush(Color.FromArgb(190,0,102,84)),1.25));
 static readonly Pen white=Frozen(new Pen(Brushes.White,1.3));
 static readonly Brush green=Frozen(new SolidColorBrush(Color.FromRgb(3,117,98)));
 protected override void OnRender(DrawingContext g){
  pts.Clear();
  if(box==null||frame==null)return;
  if(frame.guide!=null){DrawStrand(g);return;}
  // The source grid stays intact. Retain a stable subset of rows and columns
  // based on their spacing in the viewport. Intervening vertices still bend
  // each visible curve, but only a visible crossing can be grabbed.
  var all=frame.points;
  if(all.Length>0){
    var xs=all.Select(p=>p.i).Distinct().OrderBy(n=>n).ToArray();
    var ys=all.Select(p=>p.j).Distinct().OrderBy(n=>n).ToArray();
    double dx=(all.Max(p=>p.sx)-all.Min(p=>p.sx))*ActualWidth/box[2]/Math.Max(1,xs.Length-1);
    double dy=(all.Max(p=>p.sy)-all.Min(p=>p.sy))*ActualHeight/box[3]/Math.Max(1,ys.Length-1);
    var cols=Axis(xs,dx);var rows=Axis(ys,dy);
    var lastX=new Dictionary<int,Point>();var lastY=new Dictionary<int,Point>();
    foreach(var p in all){
      Point u=Map(p),a;
      double col=cols[p.i],row=rows[p.j];
      if(col>.02&&lastX.TryGetValue(p.i,out a)){if(col<1)g.PushOpacity(col);g.DrawLine(edge,a,u);if(col<1)g.Pop();}
      if(row>.02&&lastY.TryGetValue(p.j,out a)){if(row<1)g.PushOpacity(row);g.DrawLine(edge,a,u);if(row<1)g.Pop();}
      lastX[p.i]=lastY[p.j]=u;
      if(Math.Min(col,row)>.45&&u.X>=-4&&u.Y>=-4&&u.X<=ActualWidth+4&&u.Y<=ActualHeight+4)pts.Add(p);
    }
    foreach(var p in pts){
      double alpha=Math.Min(cols[p.i],rows[p.j]);
      double radius=Math.Max(2.25,Math.Min(3.9,Math.Min(dx,dy)*.24));
      if(alpha<1)g.PushOpacity(alpha);g.DrawEllipse(green,white,Map(p),radius,radius);if(alpha<1)g.Pop();
    }
  }

  if(frame.bounds!=null&&frame.bounds.Length==4){
    var b=frame.bounds;
    Point a=Map(new Handle{x=b[0],y=b[1]}),z=Map(new Handle{x=b[2],y=b[3]});
    var rect=new Rect(a,z);rect.Inflate(3,3);
    g.DrawRoundedRectangle(Theme.Ink("#107F354D"),new Pen(Theme.Ink("#BCFFFFFF"),3),rect,4,4);
    g.DrawRoundedRectangle(null,new Pen(Theme.Ink("#923F56"),1.5),rect,4,4);
  }

  var rim=new Pen(new SolidColorBrush(Color.FromRgb(17,55,62)),8);
  var bone=new Pen(new SolidColorBrush(Color.FromRgb(95,245,194)),3);
  foreach(var row in frame.bones.OrderBy(r=>r.index==chain?2:OwnsPart(r.index)?1:0)){
   if(Suppressed(row.index))continue;
   bool ownerRow=OwnsPart(row.index);
   g.PushOpacity(row.index==chain||ownerRow?1:owner==-1?.62:.42);
   var joints=row.to.Select((v,i)=>new Handle{x=v[0],y=v[1],id=-1,i=row.index,j=i}).ToArray();
   DrawRange(g,row,joints);
   for(int j=1;j<joints.Length;j++){Point a=Map(joints[j-1]),b=Map(joints[j]);g.DrawLine(ownerRow?ownerRim:rim,a,b);g.DrawLine(ownerRow?ownerLine:bone,a,b);}
   foreach(var h in joints){
     var p=Map(h);
     if(sweepArrows&&row.range!=null&&h.j==2){
        var gold=new SolidColorBrush(Color.FromRgb(166,78,58));
        g.DrawEllipse(gold,white,p,10,10);
        var cue=new Pen(Brushes.White,1.7);
        g.DrawLine(cue,new Point(p.X-6,p.Y),new Point(p.X+6,p.Y));
        foreach(var d in new[]{-1,1})foreach(var s in new[]{-1,1})g.DrawLine(cue,new Point(p.X+d*6,p.Y),new Point(p.X+d*3,p.Y+s*3));
     }else g.DrawEllipse(ownerRow?ownerRim.Brush:green,white,p,7,7);
     if(row.index==chain&&focusJoint==h.j)g.DrawEllipse(null,new Pen(Theme.Ink("#B25531"),2),p,12,12);
     pts.Add(h);
   }
   g.Pop();
  }
  DrawDraft(g);
 }
}
internal sealed partial class Studio {
 readonly Grid ui,stage;
 readonly Handles marks=new Handles{IsHitTestVisible=false};
 readonly StudioPipe pipe;
 readonly Window window;
 readonly Stopwatch clock=Stopwatch.StartNew();
 long frameTime=-1;
 bool ticking;
 void Subscribe(bool enable){
   if(!enable)zooming=false;
   if(ticking==enable)return;
   ticking=enable;frameTime=-1;
   if(enable)CompositionTarget.Rendering+=OnFrame;
   else CompositionTarget.Rendering-=OnFrame;
 }
 void OnFrame(object sender,EventArgs args){
   long ticks=((RenderingEventArgs)args).RenderingTime.Ticks;
   if(LiveEdit&&!Bloom&&!playing&&!zooming&&state!=null&&!state.effects.Values.Any(o=>o["enabled"]!=0))return;
   if(working||busy||ticks==frameTime||window.WindowState==WindowState.Minimized||!stage.IsVisible||info==null||(!playing&&!Animating&&!LiveEdit&&!(Idle&&!running)&&!zooming))return;
   frameTime=ticks;AdvanceZoom(clock.Elapsed.TotalSeconds);Redraw(!running&&!playing&&!Idle&&!LiveEdit);
 }
 WriteableBitmap bitmap;
 readonly List<object> changes=new List<object>();
 Info info; ProjectState state; string mode="mesh",loaded;
 bool sync,working,busy,dirty,playing,begin,need,pan,closing;
 double centerX,centerY,zoom,baseX,baseY;
 Point start;
 Handle picked;
 object temporary;
 int selectedChain=0;
 readonly List<int> layerIds=new List<int>();
 T G<T>(string key) where T:FrameworkElement{return (T)ui.FindName(key);}
 Button B(string name){return G<Button>(name);}
 TextBlock L(string name){return G<TextBlock>(name);}
 Slider Slider(string name){return G<Slider>(name);}
 CheckBox C(string name){return G<CheckBox>(name);}
 bool On(string name){return C(name).IsChecked==true;}
 bool Bloom {get{return info!=null&&info.profile=="bloom";}}
 ListBox Layers {get{return G<ListBox>("Layers");}}
 ComboBox Chain {get{return G<ComboBox>("Chain");}}
 ComboBox Pair {get{return G<ComboBox>("Pair");}}
 bool Idle {get{return Bloom&&(LiveEdit||(running||mode=="character")&&On("Idle"));}}
 bool Rest {get{return CanCalibrate&&(mode=="bind"&&On("Rest")||mode=="bones"&&On("EditRest"));}}
 int LayerId {get{return Layers.SelectedIndex<0?state.layer:layerIds[Layers.SelectedIndex];}}
 static Visibility Show(bool on){return on?Visibility.Visible:Visibility.Collapsed;}
 void Note(string msg){L("Note").Text=msg;L("Note").ToolTip=msg;}
 internal Grid Root{get{return ui;}}
 internal bool Busy{get{return busy;}}
 internal bool Ready{get{return info!=null&&bitmap!=null;}}
 internal async void OpenPage(string key,string file){
   if(busy)return;
   if(!String.IsNullOrEmpty(file)){await Load(file);return;}
   if(info==null)await Load("arm-fold");
   if(info==null)return;
   if(key=="studio"){Redraw();return;}
   if(key!="animate")Mode(key=="bones"?"bones":"mesh");
   if(key=="animate")ToggleRun();
 }
 void Loading(bool pending,string error=null){
   var grid=G<Grid>("Empty");
   if(pending)L("File").Text="加载中…";else L("File").Text=info==null?"未打开工程":info.name;
   var stroke=G<Border>("LoadStroke");
   var move=stroke.RenderTransform as TranslateTransform;
   if(move==null)stroke.RenderTransform=move=new TranslateTransform();
   move.BeginAnimation(TranslateTransform.XProperty,null);
   bool failed=error!=null&&info==null;
   grid.Visibility=Show(pending||failed);
   if(!pending&&!failed)return;
   L("LoadMessage").Text=failed?"无法打开工程":"正在打开角色工程";
   L("LoadDetail").Text=failed?error+"  可以重新打开文件或载入案例。":"读取图层、网格与骨骼";
   G<Border>("LoadTrack").Visibility=Show(pending);
   if(pending&&!Atmosphere.Still)move.BeginAnimation(TranslateTransform.XProperty,new System.Windows.Media.Animation.DoubleAnimation(0,96,TimeSpan.FromMilliseconds(690)){AutoReverse=true,RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever,EasingFunction=new System.Windows.Media.Animation.SineEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseInOut}});
 }

 internal Studio(Window parent=null){
   using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Studio.xaml"))ui=(Grid)XamlReader.Load(stream);
   G<DockPanel>("StudioBar").Background=new ImageBrush(Theme.Art("bar"));G<Grid>("WorkSurface").Background=new ImageBrush(Theme.Art("frost"));foreach(string key in new[]{"Left","Right","SaveBar","Timeline"})G<FrameworkElement>(key).Visibility=Visibility.Collapsed;Grid.SetRowSpan(G<Grid>("Body"),2);window=parent??new Window{Title="莉莉娅丝 · DevKit · 角色工作室",Width=Math.Min(1120,SystemParameters.WorkArea.Width),Height=Math.Min(806,SystemParameters.WorkArea.Height),MinWidth=930,MinHeight=625,WindowStartupLocation=WindowStartupLocation.CenterScreen,Content=ui,AllowDrop=true};
   G<Border>("LoadMark").Child=Theme.Image("mark",40);
   stage=G<Grid>("Stage");stage.Children.Add(marks);
   pipe=new StudioPipe();
   G<DockPanel>("StudioBar").Visibility=Visibility.Visible;
   window.Closing+=(o,e)=>{if(e.Cancel)return;if(busy){e.Cancel=true;StudioPrompt.Busy(window);return;}if(!CanLeave()){e.Cancel=true;return;}closing=true;Subscribe(false);};
   window.Closed+=async(o,e)=>{Subscribe(false);await Flush();pipe.Dispose();};
   ui.AllowDrop=true;ui.Drop+=async(o,e)=>{e.Handled=true;string[] f=e.Data.GetData(DataFormats.FileDrop) as string[];if(f!=null&&f.Length>0)await Load(f[0]);};
   B("Open").Click+=async(o,e)=>{
     var d=new Microsoft.Win32.OpenFileDialog{CheckFileExists=true,Filter="角色工程与素材|*.json;*.psd;*.png;*.jpg;*.jpeg;*.webp|工程 JSON|*.json|分层 PSD|*.psd|图像|*.png;*.jpg;*.jpeg;*.webp"};
     if(d.ShowDialog(window)==true)await Load(d.FileName);
   };
   SetupClips();
   B("Save").Click+=async(o,e)=>await Save("project");
   B("Export").Click+=async(o,e)=>await Save("png");
   B("Preset").Click+=async(o,e)=>await Save("preset");
   SetupBinding();SetupTools();SetupRun();SetupEffects();
   B("Mesh").Click+=(o,e)=>Mode("mesh");B("Bones").Click+=(o,e)=>Mode("bones");
   B("Undo").Click+=(o,e)=>Edit(new{kind="undo"});B("Redo").Click+=(o,e)=>Edit(new{kind="redo"});
   B("Add").Click+=(o,e)=>Edit(new{kind="addChain",layer=LayerId});
   B("Clear").Click+=(o,e)=>{
    if(mode=="bones")Edit(new{kind="clearBones",chain=selectedChain});
    else Edit(new{kind="clearMesh",layer=LayerId});
   };
   Layers.SelectionChanged+=(o,e)=>{
    if(sync||info==null||Layers.SelectedIndex<0)return;
    Stop();changes.Add(new{kind="select",layer=LayerId});Redraw();
   };
   Chain.SelectionChanged+=(o,e)=>{
     if(sync||info==null||Chain.SelectedIndex<0)return;
     C("Rest").IsChecked=false;
     Edit(new{kind="bind",layer=LayerId,chain=Cape&&Chain.SelectedIndex==state.chains.Length+1?-2:Chain.SelectedIndex-1});
   };
   Pair.SelectionChanged+=(o,e)=>{
     if(sync||info==null||Pair.SelectedIndex<0||Bloom)return;
     Edit(new{kind="pair",layer=LayerId,other=Pair.SelectedIndex-1});
   };
   C("Visible").Click+=(o,e)=>Edit(new{kind="hide",layer=LayerId,hidden=!On("Visible")});
   C("Solo").Click+=(o,e)=>Redraw();C("Idle").Click+=(o,e)=>Redraw();
   C("Rest").Click+=(o,e)=>{Stop();Help();Redraw();};
   Slider("Radius").ValueChanged+=(o,e)=>L("RadiusValue").Text=Slider("Radius").Value.ToString("0")+" px";
   Slider("Pose").ValueChanged+=(o,e)=>{if(!sync&&info!=null){int p=(int)Slider("Pose").Value;if(running)RunTo(p,true);else Seek(p);}};
   B("Down").Click+=(o,e)=>{if(running)RunTo(0);else Seek(0);};B("Fold").Click+=(o,e)=>{if(running)RunTo(100);else Seek(100);};B("Play").Click+=(o,e)=>Play();
   B("Fit").Click+=(o,e)=>Fit(false);B("Focus").Click+=(o,e)=>FocusLayer();B("Upper").Click+=(o,e)=>Fit(true);
   B("Plus").Click+=(o,e)=>Zoom(1.25,Center);B("Minus").Click+=(o,e)=>Zoom(.8,Center);
   stage.SizeChanged+=(o,e)=>{if(info!=null)Redraw();};
   stage.MouseWheel+=(o,e)=>{Zoom(Math.Pow(1.135,e.Delta/120.0),e.GetPosition(stage));e.Handled=true;};
   stage.MouseDown+=(o,e)=>{
     if(e.ChangedButton==MouseButton.Right){
       if(picked!=null||pan)CancelAction();
       else BeginPan(e.GetPosition(stage),MouseButton.Right);
       e.Handled=true;
     }else if(e.ChangedButton==MouseButton.Left||e.ChangedButton==MouseButton.Middle){
       Down(e.GetPosition(stage),e.ChangedButton==MouseButton.Middle);e.Handled=true;
     }
   };

   stage.MouseMove+=(o,e)=>Move(e.GetPosition(stage));
   stage.MouseUp+=(o,e)=>{if(e.ChangedButton==(pan?panButton:MouseButton.Left)){Up(e.GetPosition(stage));e.Handled=true;}};
   stage.LostMouseCapture+=(o,e)=>{if(picked!=null||pan)CancelAction();};
   ui.PreviewKeyDown+=async(o,e)=>{
    if(info==null||busy||G<Grid>("Empty").IsVisible||e.OriginalSource is TextBox)return;
    if(e.Key==Key.B&&Keyboard.Modifiers==ModifierKeys.None&&(running||LiveEdit)&&Bloom){if(!e.IsRepeat)BlinkNow();e.Handled=true;return;}
    if(e.Key==Key.F5){if(!e.IsRepeat)ToggleRun();e.Handled=true;return;}
    if(Keyboard.Modifiers==ModifierKeys.Control){
      if(running)return;
      if(e.Key==Key.S)await Save("project");
      else if(e.Key==Key.Z)Edit(new{kind="undo"});
      else if(e.Key==Key.Y)Edit(new{kind="redo"});
      else return;
    }else if(e.Key==Key.Space&&!Chain.IsDropDownOpen&&!(e.OriginalSource is CheckBox))Play();
    else if(e.Key!=Key.Escape||!CancelAction())return;
    e.Handled=true;
   };
   if(parent==null)Subscribe(true);else ui.IsVisibleChanged+=(s,e)=>{if(ui.IsVisible){lastFrame=clock.Elapsed.TotalSeconds;Subscribe(true);Redraw();}else{Subscribe(false);if(!running)Stop();}};
 }
 void Lock(bool v){busy=v;ui.IsEnabled=!v;window.Cursor=v?Cursors.Wait:null;}
 async Task Flush(){while(working)await Task.Delay(8);}
 async Task Load(string file){
   CommitEffect();ExitRun();if(busy||!CanLeave(file))return;
   FinishDrawing();Isolate(false);
   zooming=false;Stop();Lock(true);Note("正在读取图层和绑定…");
   Loading(true);
   try{
    await Flush();
    var r=await Task.Run(()=>pipe.Ask(new{open=file,gpu=Environment.GetEnvironmentVariable("DEVKIT_SOFTWARE")!="1"}));
    sync=true;changes.Clear();temporary=null;dirty=false;loaded=file;info=r.info;state=r.state;selectedChain=0;shown=listed=null;lastChain=editChain=-1;Layers.SelectedIndex=-1;
    L("File").Text=info.name;L("Count").Text=info.layers.Length+" 层";
    Grid.SetRowSpan(G<Grid>("Body"),1);var surface=G<Grid>("WorkSurface");Grid.SetColumn(surface,1);Grid.SetColumnSpan(surface,1);surface.Background=Theme.Ink("#F5EFE9");foreach(string key in new[]{"Left","Right","SaveBar","Timeline"})G<FrameworkElement>(key).Visibility=Visibility.Visible;G<StackPanel>("ZoomBar").Visibility=Visibility.Visible;ui.UpdateLayout();
    foreach(string k in new[]{"Left","Right","SaveBar","Timeline"})G<FrameworkElement>(k).IsEnabled=true;
    LoadEffects();SyncClips();Layers.Items.Clear();layerIds.Clear();
    foreach(var l in info.layers.Reverse()){Layers.Items.Add(new ListBoxItem{Content=Illustrated(l,new TextBlock{Text=l.name,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center},28),ToolTip=l.name});layerIds.Add(l.id);}
    C("Solo").IsChecked=C("Rest").IsChecked=false;C("Idle").IsChecked=Bloom;
    C("Idle").Visibility=G<Expander>("MeshExport").Visibility=Show(Bloom);
    G<FrameworkElement>("ArmChoice").Visibility=Show(FoldCase);
    G<StackPanel>("CustomPair").Visibility=Show(!Bloom&&info.layers.Length>1);
    Pair.Items.Clear();Pair.Items.Add("独立图层");
    if(!Bloom)foreach(var layer in info.layers)Pair.Items.Add(new ComboBoxItem{Content=layer.name,ToolTip=layer.name});
    B("Down").Content=Bloom?"垂放":"0%";B("Fold").Content=Bloom?"交叠":"100%";
    var radius=Slider("Radius");radius.Minimum=info.minR;radius.Maximum=info.maxR;radius.Value=info.radius;
    L("RadiusValue").Text=info.radius+" px";
    if(file=="atlas"&&state.bindings[state.layer]>=0)selectedChain=state.bindings[state.layer];
    Fit(true);Mode(FoldCase?"bind":file=="atlas"?"bones":"mesh");Update(state);if(FoldCase)FitArms();
    Layers.ScrollIntoView(Layers.SelectedItem);
    if(file=="atlas")Note("拖动相机上的圆点移动机身，双手跟随，手肘留在袖口。F5 运行动作。");
    else if(FoldCase)Note("双手交叠  ·  横拖腕部圆点试动作。选择左臂或右臂，分别调整活动范围。");else Note(String.IsNullOrEmpty(info.notice)?"已载入  ·  "+info.width+" × "+info.height+" px  ·  "+info.layers.Length+" 层    "+(Bloom?"Ctrl + S 保存完整工程。":"选「动效」添加动作，或直接拖动网格记录关键帧。"):info.notice);
   }catch(Exception ex){Note("打开失败 · "+ex.Message);Loading(false,ex.Message);}
   finally{sync=false;Lock(false);Redraw();}
 }
 async Task Save(string kind){
   if(info==null||busy)return;
   CommitEffect();Stop();Lock(true);
   try{
    await Flush();
    var d=new Microsoft.Win32.SaveFileDialog{AddExtension=true,OverwritePrompt=true,Filter=kind=="png"?"PNG|*.png":"JSON|*.json",FileName=kind=="png"?"pose.png":kind=="preset"?"mesh.devkit.json":"project.rig.json"};
    if(!PickSave(d))return;
    if(String.Equals(d.FileName,loaded,StringComparison.OrdinalIgnoreCase)&&kind!="project")throw new Exception("请另选文件名以保留输入素材。");
    await Task.Run(()=>pipe.Ask(new{save=new{kind,target=d.FileName}}));
    if(kind=="project"){dirty=false;loaded=d.FileName;}
    Note((kind=="preset"?"已导出网格参数，骨骼调整需另存工程 · ":"已保存 · ")+d.FileName);
   }catch(Exception e){Note("保存失败 · "+e.Message);}
   finally{Lock(false);}
 }

 void FitArms(){FitBox(new double[]{467,636,1132,1162});}
 void Mode(string m,bool followPart=true){
   if(info==null)return;
   CommitEffect();FinishDrawing();if(picked!=null||pan)CancelAction();
   Stop();
   // Studio parts can represent two faces. Keep the current face if it
   // already belongs to the pair. The limits shortcut targets a chain.
   if(!sync&&mode=="bones"&&m!="bones"&&followPart&&selectedPart>=0){
     int id=selectedPart;
     if(PartFor(LayerId)!=PartFor(id))Layers.SelectedIndex=layerIds.IndexOf(id);
     if(m=="bind"&&state.bindings[id]>=0)selectedChain=state.bindings[id];
   }
   bool fromLayer=!sync&&m=="bones"&&(mode=="bind"||mode=="mesh"||EffectsMode&&LayerTrack);
   mode=m;marks.sweepArrows=m=="bind";C("Rest").IsChecked=C("EditRest").IsChecked=false;
   if(m!="mesh")C("Solo").IsChecked=false;
   FilterBranches(true);Panels();
   if(fromLayer){
     var row=PartFor(LayerId);
     SelectPart(row);
     if(row!=null&&row.card.Visibility==Visibility.Visible)row.card.BringIntoView();
   }
   if(m=="bind"&&Targets.SelectedItem!=null)Targets.ScrollIntoView(Targets.SelectedItem);
   if(m=="mesh"&&Layers.SelectedItem!=null)Layers.ScrollIntoView(Layers.SelectedItem);
   foreach(var key in new[]{"Mesh","Bind","Bones","Effects"}){
    bool active=key.ToLowerInvariant()==m;
    B(key).Background=active?new SolidColorBrush(Color.FromRgb(125,62,65)):Brushes.White;
    B(key).Foreground=active?Brushes.White:Theme.Ink("#5C403D");B(key).BorderBrush=active?Theme.Ink("#793F45"):Theme.Ink("#E7D3C3");
   }
   G<StackPanel>("MeshPanel").Visibility=Show(m=="mesh");
   G<StackPanel>("BonePanel").Visibility=Show(m=="bind");
   if(m=="bind")ReadRange();else Guide();
   G<ScrollViewer>("RightScroll").ScrollToTop();

   if(EffectsMode)BeginEffects();
   B("Clear").Visibility=Show(m!="character"&&m!="bind"&&!EffectsMode);
   B("Clear").ToolTip=m=="bones"?"移除当前骨链此帧":"移除本组当前帧";
   Help();if(!busy)Note(L("Tip").Text);Redraw();
 }
 void Help(){
   if(info==null)return;
   var m=info.layers[LayerId];
   L("Tip").Text=EffectsMode?(!LayerTrack?"左侧选部件，右侧调动效。点击角色试摆，B 眨眼，F5 运行。":"先选图层，再选动作。金点固定，青点控制范围。F5 运行全部动作。"):mode=="mesh"?"拖动圆点调整当前层，松开即记录当前位置的关键帧。":
    Rest?"拖动关节校准绑定点。右键退出校准。":
    mode=="bind"?(FoldCase&&selectedChain<2?"横拖手腕试交叠。左侧选部件和骨链，右侧调活动范围。":"左侧为部件指定骨链。确定范围后应用并试动作。"):
    mode=="bones"?(Drawing?"按左侧提示选点。右键或 Esc 取消。":"点部件查看所属骨链，勾选方框绑定到当前骨链。"):
    "拖动进度条查看姿势，播放时自动往返。";
   if(mode=="bones"&&!Drawing&&RigidGrip(selectedChain))L("Tip").Text="拖动这条骨链上的任意关节可整体平移，子链末端固定。";
   if(mode=="bind"&&!Rest&&state.bindings[m.id]<0&&!(state.sharedCape&&IsCape(m)))L("Tip").Text="此部件未绑定。左下方选择骨链，右侧设置当前骨链的活动范围。";
   if((mode=="mesh"||mode=="bind")&&state.hidden.Contains(m.id))L("Tip").Text="本动作隐藏了这一层。可在「网格」中勾选「显示」。";
   L("Pairing").Text=Bloom&&new[]{"cape","upper","frill","cuff"}.Contains(m.group)?"同组正反面联动 · 分层独立":!Bloom&&info.layers.Length>1?"共享新笔刷和骨链，错开区域按相对位置联动。":"";
   B("Clear").IsEnabled=mode=="mesh"||selectedChain>=0;
   TimelineTools();
 }
 void FilterBranches(bool reset){
   if(reset||marks.revealed!=selectedChain)marks.revealed=-1;
   marks.branches=null;
   if(Bloom||mode!="bones"||isolating||state.hidden.Length==0)return;
   // Parents precede children. A branch is empty (0), hidden only (1),
   // or contains visible art (2). Empty chains remain available for binding.
   var status=marks.branches=new int[state.chains.Length];
   var hidden=new HashSet<int>(state.hidden);
   for(int id=0;id<state.bindings.Length;id++){
     int i=state.bindings[id];
     if(i>=0)status[i]=Math.Max(status[i],hidden.Contains(id)?1:2);
   }
   for(int i=status.Length-1;i>=0;i--){
     int parent=state.parents[i];
     if(parent>=0)status[parent]=Math.Max(status[parent],status[i]);
   }
   if(!marks.Suppressed(selectedChain))return;
   int next=Array.IndexOf(status,2);
   if(next<0)next=Array.IndexOf(status,0);
   if(next>=0){
     selectedChain=next;selectedPart=-1;
     C("EditRest").IsChecked=false;
   }
 }
 void Update(ProjectState s){
   bool prev=sync;sync=true;state=s;
   Layers.SelectedIndex=layerIds.IndexOf(s.layer);
   for(int j=0;j<layerIds.Count;j++)((ListBoxItem)Layers.Items[j]).Opacity=s.hidden.Contains(layerIds[j])?.43:1;
   C("Visible").IsChecked=!s.hidden.Contains(s.layer);
   C("Visible").ToolTip=state.clips==null?"切换图层可见性":"仅修改「"+s.clips[s.clipIndex]+"」中的图层可见性";
   if(!Bloom&&Pair.SelectedIndex!=s.pairs[s.layer]+1||!Bloom&&Pair.Tag as string!=s.layer.ToString()){
     for(int i=0;i<s.pairs.Length;i++)((ComboBoxItem)Pair.Items[i+1]).IsEnabled=i!=s.layer&&(s.pairs[i]<0||s.pairs[i]==s.layer);
     Pair.SelectedIndex=s.pairs[s.layer]+1;Pair.Tag=s.layer.ToString();
   }
   if(!Bloom&&(shown==null||shown.layer!=s.layer)){
     var layer=info.tracks.First(t=>t.layer==s.layer);
     Slider("Radius").Value=Math.Max(info.minR,Math.Round(Math.Max(layer.box[2],layer.box[3])*.15));
   }
   if(shown!=null&&s.chains.Length>shown.chains.Length)selectedChain=s.chains.Length-1;
   else if(mode!="bones"&&s.bindings[s.layer]>=0&&(shown==null||s.layer!=shown.layer||s.bindings[s.layer]!=shown.bindings[s.layer]))selectedChain=s.bindings[s.layer];
   if(selectedChain>=s.chains.Length)selectedChain=0;
   FilterBranches(shown==null||shown.clipIndex!=s.clipIndex||!shown.hidden.SequenceEqual(s.hidden));
   Slider("Pose").Value=s.pose;L("Progress").Text=s.pose+"%";
   L("Keys").Text=s.keys.Length==0?"当前轨道尚未调整":String.Join("   ",s.keys.Select(k=>k+"%"));
   if(mode=="bones")B("Clear").ToolTip="移除当前骨链此帧\n关键帧  "+L("Keys").Text;
   B("Undo").IsEnabled=s.undo;B("Redo").IsEnabled=s.redo;
   if(mode=="bind"&&(editChain!=selectedChain||shown==null||shown.layer!=s.layer||shown.undo!=s.undo||shown.redo!=s.redo||!SameRange(shown,s)))ReadRange();
   SyncClips();
   if(LayerTrack&&EffectsMode&&effect!=null&&shown!=null&&s.hidden.Contains(effect.layer)!=shown.hidden.Contains(effect.layer))BuildInspector();
   else SyncEffects();
   SyncTools();
   if(!Bloom&&mode=="bones")for(int i=0;i<roots.Count;i++)
     ((FrameworkElement)roots[i].Header).Opacity=marks.Suppressed(i)?.52:1;
   shown=s;Guide();Help();sync=prev;
 }
 void Stop(){playing=false;B("Play").Content="▶  播放";if(info!=null)TimelineTools();}
 void Play(){
   if(running){PauseRun();return;}
   if(info==null)return;
   if(playing){Stop();Redraw();return;}
   FinishDrawing();C("EditRest").IsChecked=C("Rest").IsChecked=false;playing=begin=true;Help();B("Play").Content="Ⅱ  暂停";Redraw();
 }
 void Seek(int p){
  Stop();C("EditRest").IsChecked=C("Rest").IsChecked=false;
  if(changes.Count>0&&changes[changes.Count-1] is SeekTo)changes.RemoveAt(changes.Count-1);
  changes.Add(new SeekTo{pose=p});L("Progress").Text=p+"%";Redraw();
 }
 public class SeekTo {public string kind="select";public int pose;}
 void Edit(object edit){CommitEffect();Stop();changes.Add(edit);dirty=true;Redraw();}
 Point Center{get{return new Point(stage.ActualWidth/2,stage.ActualHeight/2);}}
 double Scale{get{return zoom*Math.Min(Math.Max(1,stage.ActualWidth)/info.width,Math.Max(1,stage.ActualHeight)/info.height);}}
 double[] Box{
   get{double w=Math.Max(1,stage.ActualWidth)/Scale,h=Math.Max(1,stage.ActualHeight)/Scale;return new[]{centerX-w*.5,centerY-h*.5,w,h};}
 }
 void Fit(bool focus){
   if(info==null)return;
   double[] b=focus?info.home:new double[]{0,0,info.width,info.height};
   FitBox(b);
 }
 void FocusLayer(){
   if(info==null||marks.frame==null)return;
   if(EffectsMode){FocusEffect();return;}
   var points=marks.frame.points;
   if(mode=="bones"||mode=="bind")points=marks.frame.bones.Where(row=>row.index==selectedChain).SelectMany(row=>row.to.Select(v=>new Handle{x=v[0],y=v[1]})).ToArray();
   if(points.Length<2){Fit(true);return;}
   double left=points.Min(p=>p.x),right=points.Max(p=>p.x),top=points.Min(p=>p.y),bottom=points.Max(p=>p.y);
   double padding=Math.Max(4,Math.Max(right-left,bottom-top)*.27);
   FitBox(new[]{left-padding,top-padding,right-left+padding*2,bottom-top+padding*2});
 }
 const double fitMargin=.92,minZoom=.36,maxZoom=32;
 static double ClampZoom(double value){return Math.Max(minZoom,Math.Min(maxZoom,value));}
 double shownZoom=-1;
 void ShowZoom(){
   if(shownZoom==zoom)return;
   shownZoom=zoom;
   L("ZoomValue").Text=Math.Round(100*zoom/fitMargin)+"%";
   B("Minus").IsEnabled=zoom>minZoom;B("Plus").IsEnabled=zoom<maxZoom;
 }
 void FitBox(double[] b){
   centerX=b[0]+b[2]*.5;centerY=b[1]+b[3]*.5;
   zooming=false;zoom=1;
   zoom=ClampZoom(Math.Min(Math.Max(1,stage.ActualWidth)/b[2],Math.Max(1,stage.ActualHeight)/b[3])/Scale*fitMargin);
   Redraw();
 }
 bool zooming,pendingModel;
 double wanted,lastZoom;
 Point anchor;
 void Zoom(double factor,Point p){
   if(info==null||busy||pan||picked!=null||stage.Visibility!=Visibility.Visible)return;
   double now=clock.Elapsed.TotalSeconds;
   if(!zooming){wanted=zoom;lastZoom=now-1.0/120;}
   wanted=ClampZoom(wanted*factor);anchor=p;zooming=true;
   if(!working){AdvanceZoom(now);Redraw(true);}
 }
 void AdvanceZoom(double now){
   if(!zooming)return;
   double t=Math.Max(0,now-lastZoom);lastZoom=now;
   double step=(1-Math.Exp(-t*24)),old=Scale;
   double diff=Math.Log(wanted/zoom);
   if(Atmosphere.Still||Math.Abs(diff)<.00065){zoom=wanted;zooming=false;}
   else zoom*=Math.Exp(diff*step);
   centerX+=(anchor.X-Center.X)*(1/old-1/Scale);
   centerY+=(anchor.Y-Center.Y)*(1/old-1/Scale);
 }
 void FreezeCamera(){
   zooming=false;
   if(marks.box==null||info==null||stage.ActualWidth<=0)return;
   var box=marks.box;centerX=box[0]+box[2]*.5;centerY=box[1]+box[3]*.5;
   zoom=1;zoom=stage.ActualWidth/box[2]/Scale;
 }


 MouseButton panButton;
 bool panned;
 void BeginPan(Point p,MouseButton button){
   if(info==null||busy||pan||picked!=null)return;
   if(zooming)FreezeCamera();
   start=p;baseX=centerX;baseY=centerY;
   panButton=button;pan=true;panned=false;
   stage.Cursor=Cursors.Hand;
   if(stage.IsVisible&&!stage.CaptureMouse()){pan=false;stage.Cursor=Cursors.Arrow;}
 }
 void MovePan(Point p){
   var d=p-start;
   if(!panned&&Math.Abs(d.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(d.Y)<SystemParameters.MinimumVerticalDragDistance)return;
   panned=true;centerX=baseX-d.X/Scale;centerY=baseY-d.Y/Scale;
   Redraw(true);
 }
 void ReleasePan(){
   pan=false;stage.ReleaseMouseCapture();stage.Cursor=Drawing?Cursors.Cross:Cursors.SizeAll;
 }
 void EndPan(Point p){
   MovePan(p);
   bool tap=(running||LiveEdit)&&panButton==MouseButton.Left&&!panned;
   bool cancel=panButton==MouseButton.Right&&!panned;
   ReleasePan();
   if(cancel)CancelAction();else if(tap)TouchHair(p);
 }
 void AbortPan(){
   centerX=baseX;centerY=baseY;ReleasePan();Redraw(true);
 }

 void Down(Point p,bool middle){
   if(info==null||busy)return;
   if(zooming){FreezeCamera();Redraw(true);}
   if(pan||picked!=null)return;
   CommitEffect();start=p;temporary=null;
   if(running&&!middle){BeginPan(p,MouseButton.Left);return;}
   if(middle){BeginPan(p,MouseButton.Middle);return;}
   if(playing){Stop();Redraw();return;}
   if(Drawing){AddPoint(p);return;}
   picked=marks.Near(p);if(picked==null){BeginPan(p,MouseButton.Left);return;}
   if(LiveEdit){if(picked.id==-2)stage.CaptureMouse();else picked=null;return;}
   if(picked.id==-1&&mode=="bones"&&!isolating&&G<ComboBox>("Clips").SelectedIndex!=marks.frame.state.clipIndex){picked=null;return;}
   if(picked.id>=0&&marks.frame.state.layer!=LayerId){picked=null;Redraw();return;}
   if(picked.id<0&&mode!="bind"&&mode!="bones"||picked.id>=0&&mode!="mesh"){picked=null;return;}
   if(picked.id<0){
      bool changed=selectedChain!=picked.i;
      if(changed)C("Rest").IsChecked=C("EditRest").IsChecked=false;
      selectedChain=picked.i;SyncTools();Guide();Help();
      if(mode=="bones"){
        var item=anchors[selectedChain][picked.j];roots[selectedChain].IsExpanded=true;
        if(selectedPart>=0){selectedPart=-1;foreach(var row in partRows)Shade(row);Redraw();}
        item.IsSelected=true;item.BringIntoView();marks.focusJoint=picked.j;marks.InvalidateVisual();
      }
      if(mode=="bind"){
        if(FoldCase&&picked.i<2){
          if(changed)Arm(picked.i);
          sweepPose=state.pose;
          if(picked.j==0){picked=null;return;}
        }else if(changed)ReadRange();
      }
   }
   stage.CaptureMouse();
 }
 bool RigidGrip(int index){
   if(Rest||index<0||index>=state.ranges.Length)return false;
   var r=state.ranges[index];
   return r!=null&&r.pinChildTips&&r.enabled&&r.radius>0&&r.min1==0&&r.max1==0&&r.min2==0&&r.max2==0;
 }
 object ActionAt(Point p){
   var delta=(p-start)/Scale;
   if(picked.id==-2)return EditAnchor(delta);
   if(picked.id<0)return new{kind=Rest?"rest":"joint",chain=picked.i,joint=RigidGrip(picked.i)?0:picked.j,dx=delta.X,dy=delta.Y};
   return new{kind="pull",layer=LayerId,x=picked.sx,y=picked.sy,dx=delta.X,dy=delta.Y,radius=Slider("Radius").Value};
 }
 void Move(Point p){
   if(info==null)return;
   if(pan)MovePan(p);
   else if(Drawing){marks.pointer=ArtPoint(p);marks.InvalidateVisual();}
   else if(Scrubbing)Sweep(p);
   else if(picked!=null){temporary=ActionAt(p);Redraw();}
   else stage.Cursor=marks.Near(p)!=null?Cursors.Hand:Cursors.SizeAll;
 }
 void Up(Point p){
   if(pan){EndPan(p);return;}
   if(!stage.IsMouseCaptured)return;
   if(Scrubbing)Sweep(p);
   object op=!Scrubbing&&picked!=null&&(p-start).Length>.6?ActionAt(p):null;
   picked=null;temporary=null;pan=false;stage.ReleaseMouseCapture();
   if(op!=null)Edit(op);else Redraw();
 }
 void Present(RenderReply r,double[] box,bool changed,bool preview){
   if(bitmap==null||bitmap.PixelWidth!=r.W||bitmap.PixelHeight!=r.H){
    bitmap=new WriteableBitmap(r.W,r.H,96,96,PixelFormats.Pbgra32,null);
    G<Image>("Frame").Source=bitmap;
   }
   bitmap.WritePixels(new Int32Rect(0,0,r.W,r.H),r.buffer,r.W*4,0);
   var badge=(r.samples>0?"Direct3D":"CPU")+"   "+r.W+" × "+r.H+(r.samples==2?"   ·   2×":"");
   if(L("Quality").Text!=badge){L("Quality").Text=badge;L("Progress").ToolTip=badge;}
   if(!busy&&G<Grid>("Empty").Visibility==Visibility.Visible)Loading(false);
   marks.frame=r;marks.box=box;marks.InvalidateVisual();
   if(running){UpdateRun(r);return;}
   if(preview)return;
   if(changes.Count==0){
    if(!changed&&(playing||Idle||LiveEdit)&&state!=null&&state.layer==r.state.layer&&state.clipIndex==r.state.clipIndex&&state.hidden.SequenceEqual(r.state.hidden)&&state.undo==r.state.undo&&state.redo==r.state.redo){
     sync=true;state=r.state;Slider("Pose").Value=state.pose;L("Progress").Text=state.pose+"%";sync=false;
    }else Update(r.state);
   }
   if(r.limit<.999)Note("已限制变形幅度以避免翻折 · "+(r.limit*100).ToString("0")+"%");
 }
 async void Redraw(bool camera=false){
   if(sync||info==null||busy||closing)return;
   ShowZoom();
   if(!camera)pendingModel=true;
   need=true;if(working)return;working=true;
   try{
    while(need&&!closing){
     need=false;var box=Box;
     double w=Math.Max(1,stage.ActualWidth),h=Math.Max(1,stage.ActualHeight);
     var surface=PresentationSource.FromVisual(stage);
     var dpi=surface==null?Matrix.Identity:surface.CompositionTarget.TransformToDevice;
     w*=dpi.M11;h*=dpi.M22;
     double scale=Math.Min(1,Math.Min(8192/Math.Max(w,h),Math.Sqrt(36000000/(w*h))));
     double now=clock.Elapsed.TotalSeconds;
     var runtime=RuntimeFrame(now);int version=revision;
     var view=new{effects=EffectFrame(now),aim=playing?PointerAim():null,highlight=!running&&!playing?(mode=="bind"?LayerId:mode=="bones"?selectedPart:-1):-1,box,geometry=pipe.Accelerated,width=Math.Max(1,(int)Math.Floor(w*scale+.001)),height=Math.Max(1,(int)Math.Floor(h*scale+.001)),solo=!running&&On("Solo"),isolate=!running&&isolating?selectedChain:-1,mode=running||playing?"character":mode=="bind"?"bones":mode,rest=!running&&Rest,restChain=selectedChain,idle=Idle?(double?)(running?runTime:LiveEdit?now-previewStart:now):null};
     var prev=marks.frame;
     bool cached=!running&&!LiveEdit&&!pendingModel&&changes.Count==0&&temporary==null&&!playing&&!Idle&&prev!=null&&prev.W==view.width&&prev.H==view.height&&view.geometry;
     pendingModel=false;
     var q=new{runtime,edits=changes.ToArray(),edit=temporary,preview=temporary!=null,view,tick=playing?(double?)now:null,begin,packedHandles=true};
     changes.Clear();begin=false;
     try{var r=await Task.Run(()=>(cached?pipe.Reframe(prev,box):null)??pipe.Ask(q));
      if(!closing&&version==revision){
       if(cached&&r==prev){bitmap.WritePixels(new Int32Rect(0,0,r.W,r.H),r.buffer,r.W*4,0);marks.box=box;marks.InvalidateVisual();}
       else{
         ShowPart(r,view.highlight,view.isolate>=0);
         Present(r,box,q.edits.Length!=0,q.preview);
       }
      }
     }
     catch(Exception e){if(view.geometry&&!pipe.Accelerated){Note(e.Message);need=true;continue;}Stop();if(running)ExitRun();C("Idle").IsChecked=false;Loading(false,e.Message);if(mode=="bones")SyncParts(false);Note("操作未完成 · "+e.Message);if(temporary==null&&q.edits.Length>0)need=true;}
    }
   }finally{working=false;}
 }

#if TEST
 async Task ProfileMesh(string dir){
   Subscribe(false);Layout();
   string examples=Path.Combine(Engine.Root,@"tools\character\examples\atlas");
   if(File.Exists(Path.Combine(dir,"atlas.rig.json")))examples=dir;
   foreach(string sample in new[]{Path.Combine(examples,"atlas.png"),Path.Combine(examples,"atlas.rig.json"),"devkit"}){
     dirty=false;await Load(sample);await Flush();Layout();
     Mode("mesh");Fit(true);await Flush();Layout();
     if(!pipe.Accelerated||marks.pts.Count==0)throw new Exception(sample+" "+L("Note").Text);
     var point=marks.pts.OrderBy(h=>(marks.Map(h)-Center).Length).First();
     var box=Box;int width=marks.frame.W,height=marks.frame.H;
     Console.WriteLine("{0} {1}x{2}, {3}x sampling, {4}, layer {5} · {6} source · {7} visible",Path.GetFileName(sample),width,height,marks.frame.samples,pipe.Adapter,LayerId,marks.frame.points.Length,marks.pts.Count);
     // Protect the full editable grid, including hidden-at-this-zoom points.
     var view=new{mode="mesh",geometry=true,width,height,box};
     var original=await Task.Run(()=>pipe.Ask(new{view}));
     var picture=original.buffer.ToArray();
     var packed=await Task.Run(()=>pipe.Ask(new{view,packedHandles=true}));
     if(!packed.buffer.SequenceEqual(picture)||original.points.Length!=packed.points.Length||
        original.points.Where((a,i)=>{var b=packed.points[i];return a.id!=b.id||a.i!=b.i||a.j!=b.j||a.sx!=b.sx||a.sy!=b.sy||a.x!=b.x||a.y!=b.y;}).Any())throw new Exception("Packed mesh mismatch");
     foreach(string kind in new[]{"character","mesh"}){
       var samples=new List<double[]>();
       for(int n=-8;n<40;n++){
         var op=new{kind="pull",layer=LayerId,x=point.sx,y=point.sy,dx=Math.Sin(n*.24)*18,dy=Math.Cos(n*.24)*9,radius=Slider("Radius").Value};
         var request=new{view=new{mode=kind,geometry=true,width,height,box},edit=op,preview=true,packedHandles=true};
         var timer=Stopwatch.StartNew();
         var reply=await Task.Run(()=>pipe.Ask(request));var ask=timer.Elapsed.TotalMilliseconds;
         Present(reply,box,false,true);var copied=timer.Elapsed.TotalMilliseconds;
         Layout();var total=timer.Elapsed.TotalMilliseconds;
         if(n>=0)samples.Add(new[]{total,pipe.lastReadMs,pipe.lastJsonMs,pipe.lastInputMs-pipe.lastReadMs-pipe.lastJsonMs,pipe.lastGpuMs,copied-ask,total-copied,(double)pipe.lastMeta});
       }
       Func<int,double> median=i=>samples.Select(t=>t[i]).OrderBy(t=>t).ElementAt(samples.Count/2);
       Console.WriteLine("{0} median/p95 ms {1:F2}/{2:F2}, worker+pipe {3:F2}, decode {4:F2}, vertices {5:F2}, D3D+readback {6:F2}, bitmap {7:F2}, WPF layout+draw {8:F2}, meta {9:F0}B",kind,median(0),samples.Select(t=>t[0]).OrderBy(t=>t).ElementAt(37),median(1),median(2),median(3),median(4),median(5),median(6),median(7));
       if(kind=="mesh"&&!marks.pts.Any(h=>h.id==point.id))throw new Exception("Lost active point");
     }
   }
 }
 void Layout(){
    var size=new Size(1100,745);
    ui.Measure(size);ui.Arrange(new Rect(size));ui.UpdateLayout();
 }
 void Capture(string file){
    Layout();
    var image=new RenderTargetBitmap(1100,745,96,96,PixelFormats.Pbgra32);image.Render(ui);
    var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
    using(var f=File.Create(file))encoder.Save(f);
 }
 async Task Check(string dir){
    Subscribe(false);Layout();var loading=Load("devkit");Capture(Path.Combine(dir,"studio-start.png"));
    if(G<Grid>("Empty").Visibility!=Visibility.Visible||ui.FindName("StartPage")!=null)throw new Exception("Studio loading");
    await loading;await Flush();Layout();if(G<Grid>("Empty").Visibility!=Visibility.Collapsed)throw new Exception("Loading mask stuck");
    if(info==null||state.layer!=17||marks.frame.points.Length<8)throw new Exception(L("Note").Text);
    Capture(Path.Combine(dir,"studio-mesh.png"));
    foreach(var mouse in new[]{MouseButton.Right,MouseButton.Middle,MouseButton.Left}){
      var origin=Center;var delta=new Vector(36,-24);double originX=centerX,originY=centerY;
      if(mouse==MouseButton.Left)Down(new Point(2,2),false);else BeginPan(origin,mouse);
      if(!pan)throw new Exception("Pan did not start "+mouse);
      Move(start+delta);Up(start+delta);await Flush();
      if(pan||dirty||state.undo||Math.Abs((originX-centerX)*Scale-delta.X)>.001||Math.Abs((originY-centerY)*Scale-delta.Y)>.001)throw new Exception("Pan distance "+mouse);
      BeginPan(origin,mouse);Move(origin-delta);if(!CancelAction()||pan||Math.Abs((originX-centerX)*Scale-delta.X)>.001)throw new Exception("Cancel pan");
      Fit(true);await Flush();Layout();
    }
    Console.WriteLine("PASS right drag, middle drag, empty left drag and Esc rollback");

    int baseline=marks.pts.Count,source=marks.frame.points.Length;
    var pointer=new Point(Center.X+27,Center.Y-32);
    var beforePoint=new Point(centerX+(pointer.X-Center.X)/Scale,centerY+(pointer.Y-Center.Y)/Scale);
    Atmosphere.Still=false;Zoom(.38,pointer);
    int frames=0;
    while(zooming&&frames++<70){
      await Flush();AdvanceZoom(lastZoom+.016);Redraw(true);
    }
    await Flush();Layout();Capture(Path.Combine(dir,"studio-out.png"));
    int far=marks.pts.Count;
    var afterPoint=new Point(centerX+(pointer.X-Center.X)/Scale,centerY+(pointer.Y-Center.Y)/Scale);
    if((afterPoint-beforePoint).Length>.00001||frames<4||far>=baseline||marks.frame.points.Length!=source)throw new Exception("Zoom density "+baseline+" vs "+far+" frames "+frames);
    Console.WriteLine("PASS anchored zoom, {0} steps, {1} to {2} handles, source {3}",frames,baseline,far,source);
    Fit(false);await Flush();Layout();
    if(L("ZoomValue").Text!="100%")throw new Exception("Full image scale");
    FitBox(new[]{0.0,0,1,1});await Flush();
    if(B("Plus").IsEnabled||zoom!=maxZoom)throw new Exception("Focus exceeds zoom limit");
    Fit(true);await Flush();Mode("bind");await Flush();Layout();
    if(marks.frame.bounds==null||!marks.OwnsPart(selectedChain))throw new Exception("Binding highlight");
    C("Restrict").IsChecked=true;Guide();
    Capture(Path.Combine(dir,"studio-binding.png"));CommitRange();await Flush();Layout();
    if(!state.ranges[selectedChain].enabled||mode!="bones")throw new Exception("Binding failed");
    Capture(Path.Combine(dir,"studio-limited.png"));Edit(new{kind="undo"});await Flush();dirty=false;
    Console.WriteLine("PASS binding, commit, constrained mode and undo");

    C("Idle").IsChecked=false;Mode("character");Seek(0);await Flush();Layout();
    var initial=marks.frame;
    int width=initial.W,height=initial.H;
    var saved=(byte[])initial.buffer.Clone();
    if(width<650||height<560||saved.All(v=>v==0))throw new Exception("empty or undersized render");
    Play();await Flush();Layout();
    if(marks.frame.W!=width||marks.frame.H!=height||!saved.SequenceEqual(marks.frame.buffer))throw new Exception("Playback resolution or first frame mismatch");
    Console.WriteLine("Paused/play pixel match {0} x {1}, sampling {2}",width,height,marks.frame.samples);
    Capture(Path.Combine(dir,"studio-play.png"));
    var sw=Stopwatch.StartNew();
    for(int i=0;i<25;i++){Redraw();while(working)await Task.Delay(1);}
    Console.WriteLine("25 redraws {0}ms, pose {1}",sw.ElapsedMilliseconds,state.pose);
    Stop();Mode("mesh");Seek(100);await Flush();Layout();
    FocusLayer();await Flush();Capture(Path.Combine(dir,"studio-focus.png"));
    Fit(true);await Flush();Layout();
    var h=marks.frame.points.First();
    Edit(new{kind="pull",layer=17,x=h.sx,y=h.sy,radius=90,dx=4,dy=5});await Flush();
    if(!state.undo)throw new Exception(L("Note").Text);
    Edit(new{kind="undo"});await Flush();
    if(!state.redo)throw new Exception("undo");
    Mode("bones");Seek(45);await Flush();Layout();
    if(marks.frame.bones.Length!=2||state.pose!=45)throw new Exception("bones");
    Capture(Path.Combine(dir,"studio-bones.png"));
    Edit(new{kind="joint",chain=0,joint=2,dx=-10,dy=8});await Flush();
    var file=Path.Combine(dir,"roundtrip.rig.json");pipe.Ask(new{save=new{kind="project",target=file}});
    double x=marks.frame.bones[0].to[2][0];dirty=false;
    await Load(file);await Flush();Mode("bones");await Flush();
    if(Math.Abs(x-marks.frame.bones[0].to[2][0])>.001)throw new Exception("saved wrist");
    Mode("character");C("Idle").IsChecked=true;Play();await Flush();await Task.Delay(90);Redraw();await Flush();Stop();
    if(marks.frame.bones.Length!=0||state.pose<=45)throw new Exception("play");
    await Load(Path.Combine(Engine.Root,@"tools\bones\examples\layers.psd"));await Flush();Mode("bones");await Flush();
    if(Bloom||info.layers.Length!=3)throw new Exception("psd");
    Edit(new{kind="addChain",layer=1});await Flush();
    if(state.chains.Length!=2||state.bindings[1]!=1)throw new Exception("bind");
    Pair.SelectedIndex=3;await Flush();
    if(state.pairs[1]!=2||state.pairs[2]!=1||state.bindings[2]!=1)throw new Exception("paired layers");
    var psdPart=partRows.Single(z=>z.layer.id==2||z.layer.id==1);
    if(partRows.Count!=2||psdPart.check.IsChecked!=true)throw new Exception("Paired PSD checkbox");
    SetPart(psdPart,0);await Flush();Layout();
    if(state.bindings[1]!=0||state.bindings[2]!=0||selectedChain!=1||psdPart.check.IsChecked!=false)throw new Exception("PSD rebind");
    var other=partRows.Single(z=>z.layer.id==0);
    HighlightPart(other);await Flush();Layout();
    Mode("effects");await Flush();Layout();
    if(effect.layer!=0||state.layer!=0||info.tracks[FxList.SelectedIndex].layer!=0)throw new Exception("Lost part entering effects");
    Mode("bind");await Flush();Layout();
    if(Targets.SelectedIndex!=layerIds.IndexOf(0)||marks.frame.bounds==null)throw new Exception("Lost part entering binding");
    Mode("bones");await Flush();Layout();
    if(selectedPart!=0||marks.frame.bounds==null)throw new Exception("Lost part entering bones");
    Mode("effects");await Flush();
    FxList.SelectedIndex=Array.FindIndex(info.tracks,t=>t.layer==1);
    Mode("bones");await Flush();Layout();
    if(state.layer!=1||PartFor(1).layer.id!=selectedPart)throw new Exception("Quick effect switch lost layer");
    Console.WriteLine("PASS PSD bone association editor and selected layer across effects, binding and bones");
    Edit(new{kind="addChain",layer=0,parent=1,anchor=2,rest=new[]{new[]{393,72},new[]{393,127},new[]{393,180}}});await Flush();Layout();
    Edit(new{kind="clipNew",copy=true});await Flush();
    Edit(new{kind="hide",layer=0,hidden=true});await Flush();Layout();
    Func<int,bool> onCanvas=i=>marks.pts.Any(p=>p.id==-1&&p.i==i);
    if(selectedChain!=0||!onCanvas(0)||onCanvas(1)||onCanvas(2)||marks.Near(marks.Map(new Handle{x=393,y=127}))!=null)
      throw new Exception("Inactive branch remained pickable");
    HighlightPart(PartFor(0));await Flush();Layout();
    if(marks.frame.bounds!=null||marks.owner!=-1)throw new Exception("Hidden part has visible selection");
    roots[1].IsSelected=true;await Flush();Layout();
    if(!onCanvas(1)||onCanvas(2))throw new Exception("Explicit hidden selection");
    Isolate(true);Redraw();await Flush();Layout();
    if(!onCanvas(1)||!onCanvas(2)||onCanvas(0))throw new Exception("Inactive branch isolation");
    Isolate(false);Redraw();await Flush();
    Edit(new{kind="clipSelect",index=0});await Flush();Layout();
    if(!onCanvas(1)||!onCanvas(2))throw new Exception("Visible descendant");
    Edit(new{kind="clipSelect",index=1});await Flush();Layout();
    if(selectedChain!=0||onCanvas(1)||onCanvas(2))throw new Exception("Inactive branch on clip switch");
    Edit(new{kind="addChain",unbound=true});await Flush();Layout();
    if(!onCanvas(3))throw new Exception("Unbound chain hidden");
    Console.WriteLine("PASS per-clip branch draw, hit test, tree selection, isolation and unbound chain");
    await CheckImports(dir);

    dirty=false;await Load("arm-fold");await Flush();Layout();
    if(!FoldCase||mode!="bind"||state.pose!=100||state.ranges.Any(r=>r==null||!r.enabled))throw new Exception("Unbound example");
    var wrist=marks.pts.First(h0=>h0.id<0&&h0.i==0&&h0.j==2);
    start=marks.Map(wrist);picked=wrist;sweepPose=100;
    Sweep(new Point(start.X-200*Scale,start.Y));picked=null;await Flush();Layout();
    if(state.pose!=0||state.undo)throw new Exception("Wrist sweep did not reach rest");
    Arm(1);Seek(100);await Flush();Layout();
    if(selectedChain!=1||Math.Abs(marks.frame.bones[1].to[2][0]-1125)>.01)throw new Exception("Case side");
    G<TextBox>("End1").Text="0";CommitRange();await Flush();Layout();
    if(Math.Abs(marks.frame.bones[1].to[2][0]-1314)>.05)throw new Exception("Range not applied to playback");
    Edit(new{kind="undo"});await Flush();Layout();dirty=false;
    if(Math.Abs(marks.frame.bones[1].to[2][0]-1125)>.01)throw new Exception("Undo example");
    Capture(Path.Combine(dir,"arm-example.png"));Console.WriteLine("PASS wrist, sweep, sides and live limits");
    Mode("bones");await Flush();Layout();
    if(!G<DockPanel>("ChainsPane").IsEnabled||G<DockPanel>("LayersPane").Visibility!=Visibility.Collapsed)throw new Exception("Wrong panel");
    StartDrawing();Down(new Point(145,130),false);Down(new Point(155,174),false);
    BeginPan(Center,MouseButton.Right);EndPan(Center+new Vector(18,10));if(!Drawing||marks.draft.Count!=2)throw new Exception("Panning discarded draft");
    BeginPan(Center,MouseButton.Right);EndPan(Center+new Vector(1,0));if(Drawing||pan)throw new Exception("Right click did not cancel");
    StartDrawing();Down(new Point(145,130),false);Down(new Point(155,174),false);
    if(!CancelAction()||Drawing||state.chains.Length!=2||dirty)throw new Exception("Cancel chain");
    StartDrawing();Down(new Point(146,151),false);Down(new Point(165,230),false);Down(new Point(193,307),false);
    await Flush();Layout();
    if(state.chains.Length!=3||selectedChain!=2||state.bindings.Contains(2))throw new Exception("Draw chain "+L("Note").Text);
    Capture(Path.Combine(dir,"custom-bones.png"));
    Func<int,PartRow> part=id=>partRows.Single(z=>z.layer.id==id);
    Action<int,bool> checkPart=(id,on)=>{
      var control=part(id).check;
      if(!control.IsEnabled||control.IsChecked==on)throw new Exception("Unavailable checkbox "+id);
      control.IsChecked=on;control.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,control));
    };
    if(partRows.Count!=16||part(17).paired==""||part(15).paired=="")throw new Exception("Wrong linked groups "+partRows.Count);
    C("EditRest").IsChecked=true;anchors[2][1].IsSelected=true;
    if(!Rest||marks.focusJoint!=1)throw new Exception("Selecting joint exited calibration");
    C("EditRest").IsChecked=false;await Flush();
    var prior=state.bindings[17];part(17).pick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Flush();Layout();
    if(selectedPart!=17||marks.frame.bounds==null||state.bindings[17]!=prior)throw new Exception("Part highlight mutated bindings");
    if(selectedChain!=2||!marks.OwnsPart(prior)||marks.OwnsPart(2)||marks.focusJoint!=-1||!roots[2].IsSelected)throw new Exception("Part owner and target overlap");
    Capture(Path.Combine(dir,"selection.png"));
    var compact=new Size(776,519);ui.Measure(compact);ui.Arrange(new Rect(compact));ui.UpdateLayout();await Flush();
    if(G<StackPanel>("ZoomBar").DesiredSize.Width>stage.ActualWidth)throw new Exception("Clipped zoom controls");
    Layout();await Flush();
    anchors[2][1].IsSelected=true;await Flush();
    if(marks.focusJoint!=1||selectedPart!=-1)throw new Exception("Cannot reselect joint");
    part(17).pick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Flush();Layout();
    Filter.Text="荷叶边";Layout();
    if(partRows.Count(z=>z.card.Visibility==Visibility.Visible)!=2)throw new Exception("Part search");
    checkPart(17,true);await Flush();Layout();
    if(state.bindings[7]!=2||state.bindings[17]!=2||state.bindings[5]!=0||selectedChain!=2||mode!="bones")throw new Exception("Bone checklist bind");
    Filter.Clear();checkPart(15,true);await Flush();Layout();
    if(state.bindings[5]!=2||state.bindings[15]!=2)throw new Exception("Independent cuff");
    C("OnlyLinked").IsChecked=true;FilterParts(true);Layout();
    if(partRows.Count(z=>z.card.Visibility==Visibility.Visible)!=2)throw new Exception("Checked filter");
    Capture(Path.Combine(dir,"parts-filter.png"));
    var originalHidden=(int[])state.hidden.Clone();
    B("Isolate").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Flush();Layout();
    if(!isolating||marks.frame.bones.Length!=1||marks.frame.bones[0].index!=2)throw new Exception("Isolate chain");
    HighlightPart(part(21));await Flush();Layout();
    if(marks.frame.bounds!=null||marks.owner!=-1)throw new Exception("Isolated out part has visible selection");
    HighlightPart(part(17));await Flush();Layout();
    if(marks.frame.bounds==null||marks.owner!=2)throw new Exception("Missing isolated selection");
    Capture(Path.Combine(dir,"parts-isolate.png"));
    if(!CancelAction())throw new Exception("Cancel isolation");
    await Flush();if(isolating||marks.frame.bones.Length!=3||!state.hidden.SequenceEqual(originalHidden))throw new Exception("Isolation changed visibility");
    Console.WriteLine("PASS temporary isolated skeleton and restoring full canvas");

    checkPart(15,false);await Flush();Layout();
    if(state.bindings[5]!=-1||state.bindings[15]!=-1||state.bindings[17]!=2||part(15).check.IsChecked!=false)throw new Exception("Detach");
    Edit(new{kind="undo"});await Flush();
    if(state.bindings[5]!=2||part(15).check.IsChecked!=true)throw new Exception("Detach undo");
    Edit(new{kind="redo"});await Flush();
    if(state.bindings[5]!=-1||part(15).check.IsChecked!=false)throw new Exception("Detach redo");
    if(!CancelAction()||On("OnlyLinked"))throw new Exception("Cancel filter");
    SetPart(part(15),0);await Flush();SetPart(part(17),0);await Flush();
    if(selectedChain!=2||state.bindings[7]!=0||state.bindings[5]!=0)throw new Exception("Lost selected chain");
    roots[0].IsSelected=true;roots[0].IsExpanded=true;await Flush();Layout();Capture(Path.Combine(dir,"parts-arm.png"));

    anchors[0][1].IsSelected=true;await Flush();Layout();
    if(!anchors[0][1].IsExpanded||!L("LinkCount").Text.Contains("肘部")||!AtJoint(part(17).layer,0,1)||AtJoint(part(15).layer,0,1))throw new Exception("Elbow assignments");
    Capture(Path.Combine(dir,"joint-elbow.png"));
    anchors[0][2].IsSelected=true;await Flush();Layout();
    if(!AtJoint(part(15).layer,0,2)||!AtJoint(part(17).layer,0,2)||!AtJoint(part(21).layer,0,0)||AtJoint(part(21).layer,0,2))throw new Exception("Wrist assignments");
    ((TreeViewItem)anchors[0][2].Items[0]).IsSelected=true;await Flush();Layout();
    if(selectedPart<0||marks.focusJoint!=2)throw new Exception("Wrist part");
    roots[0].IsSelected=true;await Flush();Layout();
    Console.WriteLine("PASS shoulder, elbow, wrist part selection");
    if(!state.sharedCape||part(21).check.IsChecked!=true)throw new Exception("Shared cape missing");
    HighlightPart(part(21));await Flush();
    if(!marks.OwnsPart(0)||!marks.OwnsPart(1)||marks.OwnsPart(2))throw new Exception("Shared part owners");
    checkPart(21,false);await Flush();
    if(state.sharedCape||state.bindings[21]!=1||state.bindings[1]!=1||selectedChain!=0)throw new Exception("Opposite arm lost");
    checkPart(21,true);await Flush();
    if(!state.sharedCape||state.bindings[21]!=-1||state.bindings[1]!=-1)throw new Exception("Shared cape restore");
    roots[2].IsSelected=true;await Flush();Layout();
    Console.WriteLine("PASS bone checkboxes, search, paired layers, rebind, detach, undo, redo, shared cape");

    Mode("bind");await Flush();Layout();Targets.SelectedIndex=layerIds.IndexOf(17);await Flush();
    Chain.SelectedIndex=3;await Flush();Layout();
    if(state.bindings[7]!=2||state.bindings[17]!=2||state.bindings[15]!=0||selectedChain!=2)throw new Exception("New binding "+L("Note").Text);
    Capture(Path.Combine(dir,"custom-binding.png"));
    var elbow=marks.pts.First(q=>q.id<0&&q.i==2&&q.j==1);
    picked=elbow;start=marks.Map(elbow);Move(new Point(start.X+5,start.Y));await Flush();
    if(!CancelAction())throw new Exception("Cancel edit");
    await Flush();if(Math.Abs(elbow.x-marks.frame.bones[2].to[1][0])>.001)throw new Exception("Cancelled movement persisted");
    B("Add").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Flush();
    if(state.chains.Length!=4||state.bindings[17]!=3||selectedChain!=3)throw new Exception("Auto bind "+L("Note").Text);
    Edit(new{kind="undo"});await Flush();
    if(state.chains.Length!=3||state.bindings[17]!=2||selectedChain!=2)throw new Exception("Undo chain");
    Mode("bones");await Flush();Layout();
    if(roots.Count!=3||partRows.Any(row=>row.layer.Thumbnail()==null))throw new Exception("Missing tree or thumbnails");
    BeginChild(2,2);Down(new Point(256,150),false);Down(new Point(289,220),false);await Flush();Layout();
    if(roots.Count!=4||state.parents[3]!=2||state.joints[3]!=2||!anchors[2][2].Items.Contains(roots[3]))throw new Exception("Missing child "+L("Note").Text);
    Capture(Path.Combine(dir,"child-tree.png"));
    Edit(new{kind="undo"});await Flush();Layout();
    if(state.chains.Length!=3)throw new Exception("Child undo");
    Console.WriteLine("PASS nested child joint, thumbnails and undo");
    B("Effects").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Flush();Layout();
    Capture(Path.Combine(dir,"studio-effects.png"));
    if(!LiveEdit||FxList.Items.Count!=15+info.layers.Length||marks.frame.guide==null||marks.pts.Count!=2)
      throw new Exception("Strand handles and tracks "+L("Note").Text);
    fxSliders["amount"].Value=0;CommitEffect();await Flush();Layout();
    if(state.effects["flowL"]["amount"]!=0||state.effects["flowR"]["amount"]!=100)throw new Exception("Independent strands");
    Edit(new{kind="undo"});await Flush();Layout();
    if(fxSliders["amount"].Value!=100)throw new Exception("Effect undo");
    picked=marks.pts.First(pt=>pt.id==-2&&pt.j==0);start=marks.Map(picked);
    var adjust=ActionAt(start+new Vector(7,5));picked=null;
    Edit(adjust);await Flush();Layout();
    if(state.effects["flowL"]["cx"]<=775)throw new Exception("Anchor not moved");
    Edit(new{kind="undo"});await Flush();
    FxList.SelectedIndex=3;C("EffectSolo").IsChecked=true;FocusEffect();await Flush();Layout();
    Capture(Path.Combine(dir,"studio-braid.png"));
    pipe.Ask(new{save=new{kind="png",target=Path.Combine(dir,"live-braid-export.png")}});
    C("EffectSolo").IsChecked=false;
    FxList.SelectedIndex=11;await Flush();Layout();
    fxSliders["depth"].Value=55;
    ToggleRun();Layout();await Flush();BlinkNow();await Flush();
    if(!running||marks.frame.guide!=null||marks.frame.state.effects["blink"]["depth"]!=55)throw new Exception("Run did not receive effects");
    ExitRun();await Flush();Layout();
    if(!LiveEdit||fxSliders["depth"].Value!=55)throw new Exception("Restore live editor");
    Edit(new{kind="undo"});await Flush();Layout();
    Console.WriteLine("PASS live effects, per-strand handles, solo, change, undo, F5 and return");
    var originalBindings=(int[])state.bindings.Clone();
    B("FxLayers").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Flush();Layout();
    if(!LayerTrack||effect.layer!=LayerId||G<FrameworkElement>("MotionKinds").Visibility!=Visibility.Visible)throw new Exception("Missing companion layers "+mode+" "+effect.id+" "+LayerId+" "+L("Note").Text);
    UsePreset(6,false);await Flush();Layout();
    if(MotionType!=6||marks.frame.guide==null||marks.pts.Count!=2)throw new Exception("Companion gravity "+L("Note").Text);
    UsePreset(3,true);await Flush();Layout();
    if(MotionType!=3||Slots.Items.Count!=2)throw new Exception("Companion stack");
    Capture(Path.Combine(dir,"companion-stack.png"));
    Edit(new{kind="clipNew",copy=true});await Flush();Layout();
    if(state.clipIndex!=1||state.clips.Length!=2)throw new Exception("Companion clip");
    B("ResetEffect").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Flush();Layout();
    if(MotionType!=6||Slots.Items.Count!=1)throw new Exception("Companion remove effect");
    ToggleRun();await Flush();Layout();ExitRun();await Flush();Layout();
    for(int k=0;k<4;k++){Edit(new{kind="undo"});await Flush();}
    if(!originalBindings.SequenceEqual(state.bindings)||state.clips.Length!=1||MotionType>=0)throw new Exception("Companion undo changed original");
    B("FxPresets").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Flush();Layout();
    if(LayerTrack||!fxSliders.ContainsKey("depth"))throw new Exception("Return to preset");
    Console.WriteLine("PASS companion layers, gravity, stack, copy, removal, run, undo, preset and bindings");
    Mode("bind");await Flush();Layout();

    var atPose=state.pose;var atZoom=zoom;var atX=centerX;var atY=centerY;bool atDirty=dirty;
    ToggleRun();Layout();await Flush();RunTo(100,true);await Flush();Layout();
    if(!running||runPosition!=100||G<Grid>("Left").Visibility==Visibility.Visible||marks.frame.bones.Length!=0)throw new Exception("Runtime frame");
    Capture(Path.Combine(dir,"runtime-fold.png"));
    recordPointer=new Point(8,12);
    TouchHair(new Point(2,2));
    if(hairTaps!=0)throw new Exception("Blank tap");
    var box=marks.box;
    var face=new Point((1015-box[0])*stage.ActualWidth/box[2],(460-box[1])*stage.ActualHeight/box[3]);
    TouchHair(face);await Flush();
    if(hairTaps!=1||PointerAim()==null)throw new Exception("Portrait tap or gaze");
    BlinkNow();await Flush();double peak=marks.frame.blink;
    for(int t=0;t<6&&peak<.85;t++){await Task.Delay(23);Redraw();await Flush();peak=Math.Max(peak,marks.frame.blink);}
    if(peak<.55)throw new Exception("Runtime blink "+peak);
    Capture(Path.Combine(dir,"runtime-blink.png"));
    recordPointer=null;Console.WriteLine("PASS run view tap, alpha, mouse and blink");
    RunTo(0);runElapsed=1.1;Redraw();await Flush();if(runPosition>.01)throw new Exception("Down pose");
    RunTo(-1);PauseRun();if(!paused)throw new Exception("Run pause");
    CancelAction();await Flush();Layout();
    if(running||zoom!=atZoom||centerX!=atX||centerY!=atY||state.pose!=atPose||dirty!=atDirty||mode!="bind")throw new Exception("Runtime restore");
    Console.WriteLine("PASS run, down, fold, loop, pause, exit and editor restore");

    bool pickedSave=false;
    testChoice=opening=>StudioPrompt.Choice.Save;
    testPick=d=>{pickedSave=true;return false;};
    if(CanLeave())throw new Exception("Did not cancel initial close");
    for(int j=0;j<50&&!pickedSave;j++)await Task.Delay(10);
    if(!pickedSave||!dirty||busy||closing||state.chains.Length!=3)throw new Exception("Save picker cancellation");
    testPick=null;testChoice=null;
    Console.WriteLine("PASS direct studio loading, cancelling save on exit keeps the working copy");

    var prompt=new StudioPrompt(null,info.name,false,false);
    var view=prompt.View;view.Measure(new Size(500,400));view.Arrange(new Rect(view.DesiredSize));view.UpdateLayout();
    var image=new RenderTargetBitmap((int)view.ActualWidth,(int)view.ActualHeight,96,96,PixelFormats.Pbgra32);
    image.Render(view);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
    using(var f=File.Create(Path.Combine(dir,"prompt.png")))encoder.Save(f);
    Console.WriteLine("PASS contextual panels, drawing, cancellation, binding, linked faces, undo and prompt layout");

    Console.WriteLine("PASS native frame, motion, partial edits, undo, JSON reopen, new PSD and binding");
 }
#endif
 #if TEST
 [STAThread] static int Main(string[] args){
   try{
    var app=new Application();
#if !TEST
    Atmosphere.Init();
#endif
    var s=new Studio();
#if TEST
    int result=0;
    app.Dispatcher.InvokeAsync(async delegate {
       try{if(args.Length>1&&args[1]=="--mesh-perf")await s.ProfileMesh(args[0]);else await s.Check(args[0]);}
       catch(Exception e){Console.Error.WriteLine(e);result=1;}
       finally{s.dirty=false;s.pipe.Dispose();app.Shutdown();}
    });
    app.Run();return result;
#else
    if(args.Length>0)s.window.Loaded+=async(o,e)=>await s.Load(args[0]);
    app.Run(s.window);return 0;
#endif
   }catch(Exception e){
#if TEST
    Console.Error.WriteLine(e);
#else
    MessageBox.Show(e.GetBaseException().Message,"角色工作室",MessageBoxButton.OK,MessageBoxImage.Error);
#endif
    return 1;
   }
 }
#endif
}
