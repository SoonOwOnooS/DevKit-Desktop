using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

internal sealed partial class Studio {
 static readonly string[] motionNames={"呼吸","摆动","漂浮","局部","跟随","轻触","重力"};
 static readonly string[] motionIds={"breath","sway","float","local","follow","touch","gravity"};
 string slot,requestedSlot,slotSignature;
 readonly Dictionary<string,TextBlock> motionLabels=new Dictionary<string,TextBlock>();
 void DescribeLayers(){
   var lookup=state.effects.ToLookup(k=>k.Key.Split('.')[0],k=>k.Value);
   foreach(var t in info.tracks.Where(t=>t.box!=null)){
     var active=lookup[t.id].Where(o=>o["enabled"]>0).Select(o=>motionNames[(int)o["mode"]]).ToList();
     var text=state.hidden.Contains(t.layer)?"已隐藏":active.Count==0?(lookup.Contains(t.id)?"已停用":"未添加动作"):String.Join(" · ",active.Take(2))+(active.Count>2?"  +"+(active.Count-2):"");
     motionLabels[t.id].Text=text;motionLabels[t.id].ToolTip=text;
   }
 }
 int inspectorMode=-2;
 string TrackId{get{return !LayerTrack?effect.id:slot??effect.id;}}
 ComboBox Slots{get{return G<ComboBox>("MotionSlots");}}
 int MotionType{
   get{
     Dictionary<string,double> settings;
     return state.effects.TryGetValue(TrackId,out settings)?(int)settings["mode"]:-1;
   }
 }
#if TEST
 async System.Threading.Tasks.Task CheckImports(string dir){
   Action<string> click=key=>B(key).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Action<int> preset=i=>((Button)G<UniformGrid>("MotionKinds").Children[i]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   string atlas=System.IO.Path.Combine(Engine.Root,@"tools\character\examples\atlas");
   dirty=false;await Load(System.IO.Path.Combine(atlas,"atlas.png"));await Flush();Layout();
   if(Bloom||state.clips.Length!=1||marks.pts.Count<8)throw new Exception("PNG import "+L("Note").Text);
   click("StartMotion");await Flush();Layout();
   if(!LiveEdit||FxList.Items.Count!=1||inspectorMode!=-1)throw new Exception("Blank inspector "+L("Note").Text);
   preset(6);await Flush();Layout();
   if(MotionType!=6||marks.pts.Count!=2||!On("EffectGuide")||marks.frame.guide[1].Length!=3||
      !new[]{"amount","period","radius","ax","ay","bx","by"}.All(key=>fxSliders.ContainsKey(key))||
      fxSliders.ContainsKey("angle")||fxSliders.ContainsKey("phase")||
      B("TryGravity").Visibility!=Visibility.Visible||!B("TryGravity").IsEnabled)
     throw new Exception("Gravity inspector "+L("Note").Text);
   fxSliders["period"].Value=1.3;click("TryGravity");await Flush();Layout();
   if(hairTaps!=1||Math.Abs(state.effects["layer0"]["period"]-1.3)>.001)
     throw new Exception("Gravity preview");
   Console.WriteLine("PASS gravity preset, anchors, controls and tap preview");
   preset(0);await Flush();Layout();
   if(B("TryGravity").Visibility!=Visibility.Collapsed)throw new Exception("Gravity preview leaked into breath");
   if(!state.effects.ContainsKey("layer0")||marks.pts.Count!=2)throw new Exception("Breath "+L("Note").Text);
   click("TriggerEffect");await Flush();Layout();
   if(TrackId!="layer0.1"||MotionType!=3||Slots.Items.Count!=2)throw new Exception("Stack "+TrackId+" "+L("Note").Text);
   picked=marks.pts.Last();start=marks.Map(picked);
   var move=ActionAt(start+new Vector(32,-15));picked=null;Edit(move);await Flush();Layout();
   if(state.effects["layer0.1"]["bx"]<=50)throw new Exception("Layer motion handle");
   fxSliders["radius"].Value=32;CommitEffect();await Flush();Layout();
   Capture(System.IO.Path.Combine(dir,"import-layer.png"));
   foreach(var size in new[]{new Size(776,519),new Size(1500,900)}){
     ui.Measure(size);ui.Arrange(new Rect(size));ui.UpdateLayout();await Flush();
     var scroller=G<ScrollViewer>("EffectScroll");
     if(scroller.ViewportHeight<150||G<ComboBox>("Clips").ActualWidth<90||stage.ActualWidth<320)
       throw new Exception("Studio layout "+size+" "+scroller.ViewportHeight+" "+G<ComboBox>("Clips").ActualWidth+" "+stage.ActualWidth);
     scroller.ScrollToBottom();ui.UpdateLayout();scroller.ScrollToTop();
   }
   Layout();await Flush();
   Console.WriteLine("PASS layer controls at minimum and large client size");
   click("ResetEffect");await Flush();Layout();
   if(state.effects.Count!=1||MotionType!=0)throw new Exception("Remove layer motion");
   click("Undo");await Flush();Layout();
   if(state.effects.Count!=2||state.effects["layer0.1"]["radius"]!=32)throw new Exception("Restore layer motion");
   ToggleRun();await Flush();Layout();var a=marks.frame.buffer.ToArray();
   runTime=.95;Redraw();await Flush();
   if(a.SequenceEqual(marks.frame.buffer))throw new Exception("PNG did not animate");
   ExitRun();await Flush();Layout();
   click("Mesh");await Flush();Layout();Seek(24);await Flush();
   click("PinKey");await Flush();Layout();
   Seek(71);await Flush();Layout();
   picked=marks.pts.OrderBy(h=>(marks.Map(h)-Center).Length).First();start=marks.Map(picked);
   var brush=ActionAt(start+new Vector(6,2));picked=null;Edit(brush);await Flush();Layout();
   if(!state.meshKeys.SequenceEqual(new[]{24,71}))throw new Exception("Key edit");
   click("Earlier");await Flush();if(state.pose!=24)throw new Exception("Key seek");
   click("Later");await Flush();if(state.pose!=71)throw new Exception("Key next");
   string rig=System.IO.Path.Combine(dir,"user-layer.rig.json");
   pipe.Ask(new{save=new{kind="project",target=rig}});dirty=false;
   await Load(rig);await Flush();Layout();
   if(state.meshKeys.Length!=2||state.effects.Count!=2)throw new Exception("PNG reload");
   Console.WriteLine("PASS blank PNG, stacked effects, anchor, slider, live pixels, undo, keyed mesh reload");
   await Load(System.IO.Path.Combine(atlas,"atlas.psd"));await Flush();Layout();
   click("Bind");await Flush();Layout();
   Targets.SelectedIndex=layerIds.IndexOf(1);await Flush();Layout();
   click("Add");await Flush();Layout();
   if(state.bindings[1]!=1||selectedChain!=1)throw new Exception("New PSD binding");
   Slider("JointBlend").Value=51;C("Restrict").IsChecked=true;click("TryPose");await Flush();Layout();
   if(state.ranges[1].softness!=51||mode!="bones")throw new Exception("Joint softness");
   Seek(65);await Flush();Layout();click("PinKey");await Flush();Layout();
   if(!state.boneKeys[1].Contains(65)||state.boneKeys[0].Length!=0)throw new Exception("Wrong joint keys");
   click("Clear");await Flush();if(state.boneKeys[1].Length!=0)throw new Exception("Clear active track");
   dirty=false;await Load("atlas");await Flush();Layout();
   if(state.clips.Length!=4||state.chains.Length!=14||mode!="bones"||state.clipIndex!=2||state.hidden.Length!=4)throw new Exception("Atlas import "+L("Note").Text);
   if(selectedChain!=6)throw new Exception("Camera is not the starting selection");
   var grip=marks.pts.First(h=>h.i==6&&h.j==1);
   var elbow=marks.frame.bones.First(r=>r.index==9).to[2];
   start=marks.Map(grip);picked=marks.Near(start);
   if(picked==null||picked.i!=6)throw new Exception("Missed camera center");
   var dragGrip=ActionAt(start+new Vector(-12,2));picked=null;Edit(dragGrip);await Flush();Layout();
   var shifted=marks.frame.bones.First(r=>r.index==6).to[1];
   var fixedTip=marks.frame.bones.First(r=>r.index==9).to[2];
   if(shifted[0]>=grip.x-10||Math.Abs(elbow[0]-fixedTip[0])+Math.Abs(elbow[1]-fixedTip[1])>.01)throw new Exception("Grip drag");
   click("Undo");await Flush();Layout();
   Console.WriteLine("PASS camera center drag, fixed elbow and undo");
   var clips=G<ComboBox>("Clips");clips.SelectedIndex=1;await Flush();Layout();
   if(!state.hidden.Contains(19)||state.hidden.Contains(9)||state.hidden.Contains(18)||state.hidden.Contains(6))throw new Exception("Missing hanging camera or relaxed hand");
   clips.SelectedIndex=2;await Flush();Layout();
   Seek(100);await Flush();Layout();Capture(System.IO.Path.Combine(dir,"atlas-bones.png"));
   if(state.clipIndex!=2||state.seconds!=1||state.hidden.Contains(18)||state.hidden.Contains(19)||!state.hidden.Contains(9))throw new Exception("Switch clips");
   click("Bind");await Flush();Layout();
   selectedChain=12;ReadRange();Layout();
   if(!On("Ribbon")||!C("Ribbon").IsEnabled)throw new Exception("Missing strap control");
   selectedChain=6;ReadRange();Layout();
   if(!On("PinChildTips")||C("PinChildTips").Visibility!=Visibility.Visible)throw new Exception("Missing camera elbow control");
   C("PinChildTips").IsChecked=false;click("TryPose");await Flush();
   if(state.ranges[6].pinChildTips)throw new Exception("Cannot release child endpoints");
   click("Undo");await Flush();
   if(!state.ranges[6].pinChildTips)throw new Exception("Restore child endpoints");
   click("ClipOptions");await Flush();Layout();
   click("CopyClip");await Flush();Layout();
   if(state.clips.Length!=5||state.clipIndex!=4||state.effects.Count!=6)throw new Exception("Copy clip");
   click("ClipOptions");G<TextBox>("ClipName").Text="新动作";Slider("ClipDuration").Value=2.7;
   click("ApplyClip");await Flush();Layout();
   if(state.clips[4]!="新动作"||state.seconds!=2.7)throw new Exception("Clip rename");
   click("RemoveClip");await Flush();click("AddClip");await Flush();
   if(state.effects.Count!=0||state.keys.Length!=0)throw new Exception("Empty clip");
   click("Undo");await Flush();Layout();
   ToggleRun();await Flush();Layout();
   for(int i=0;i<4;i++){
     clips.SelectedIndex=i;await Flush();Layout();RunTo(100,true);await Flush();Layout();
     if(!running||state.clipIndex!=i||runPosition!=100)throw new Exception("Live clip "+i+" "+L("Note").Text);
     Capture(System.IO.Path.Combine(dir,"atlas-run-"+i+".png"));
   }
   ExitRun();await Flush();Layout();
   Console.WriteLine("PASS PSD auto-bind, limits, bone keys, four clips, copy, rename, duration, undo and runtime switch");
 }
#endif
 void SetupClips(){
   var menu=WorkspaceBar.Studio(G<DockPanel>("StudioBar"),B,ToggleStudioDock);
   var star=System.IO.Path.Combine(Engine.Root,@"tools\character\examples\xinglan-ai\星澜纯ai.psd");
   foreach(var item in new[]{
     new[]{"莉莉娅丝   ·   双手交叠","arm-fold"},
     new[]{"星澜纯ai",star}}){
     string file=item[1];
     if(file==star&&!System.IO.File.Exists(star))continue;
     var row=WorkspaceBar.Example(item[0],file==star);
     row.Click+=async(s,e)=>await Load(file);menu.Items.Add(row);
   }
   B("Example").Click+=(s,e)=>{Night.Initialize(menu);menu.IsOpen=true;};
   var list=G<ComboBox>("Clips");
   list.SelectionChanged+=(s,e)=>{
     if(sync||busy||state==null||list.SelectedIndex<0||state.clipIndex==list.SelectedIndex)return;
     int index=list.SelectedIndex;
     CommitEffect();FinishDrawing();if(picked!=null)CancelAction();
     if(running){
       changes.Add(new{kind="clipSelect",index});dirty=true;
       runTime=runPosition=0;RunTo(-1);
     }else Edit(new{kind="clipSelect",index});
   };
   var popup=G<Popup>("ClipEditor");
   var text=G<TextBox>("ClipName");
   var speed=Slider("ClipDuration");
   Action display=()=>L("ClipSeconds").Text=speed.Value.ToString("0.0")+" 秒";
   speed.ValueChanged+=(s,e)=>display();
   B("ClipOptions").Click+=(s,e)=>{
     text.Text=state.clips[state.clipIndex];speed.Value=state.seconds;display();
     B("RemoveClip").IsEnabled=state.clips.Length>1;
     popup.IsOpen=true;text.Focus();text.SelectAll();
   };
   Action apply=()=>{
     string name=text.Text.Trim();
     if(name==""||state.clips.Where((n,i)=>i!=state.clipIndex).Contains(name)){
       text.BorderBrush=Theme.Ink("#BE3748");text.SelectAll();Note("请填写一个未使用的动作名称。");return;
     }
     text.ClearValue(Control.BorderBrushProperty);popup.IsOpen=false;
     if(name!=state.clips[state.clipIndex]||Math.Abs(speed.Value-state.seconds)>.001)
       Edit(new{kind="clipRename",name,seconds=Math.Round(speed.Value,1)});
   };
   text.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter){apply();e.Handled=true;}};
   popup.PreviewMouseRightButtonDown+=(s,e)=>{popup.IsOpen=false;e.Handled=true;};
   B("ApplyClip").Click+=(s,e)=>apply();
   B("AddClip").Click+=(s,e)=>{popup.IsOpen=false;Edit(new{kind="clipNew"});};
   B("CopyClip").Click+=(s,e)=>{popup.IsOpen=false;Edit(new{kind="clipNew",copy=true});};
   B("RemoveClip").Click+=(s,e)=>{popup.IsOpen=false;Edit(new{kind="clipDelete"});};
 }
 void SyncClips(){
   bool old=sync;sync=true;
   G<DockPanel>("ClipBar").Visibility=Show(state.clips!=null);
   L("File").Visibility=Show(state.clips==null);B("ClipOptions").Visibility=Show(!running);
   if(state.clips!=null){
     var list=G<ComboBox>("Clips");
     if(!list.Items.Cast<string>().SequenceEqual(state.clips))list.ItemsSource=state.clips;
     list.SelectedIndex=state.clipIndex;
   }
   sync=old;
 }
 void SetupMotion(){
   B("StartMotion").Click+=(s,e)=>{Mode("effects");TrackSet(true);};
   B("AttachCurrent").Click+=(s,e)=>Edit(new{kind="bind",layer=LayerId,chain=selectedChain});
   for(int i=0;i<motionIds.Length;i++){
     int k=i;
     var b=new Button{Content=motionNames[k],Margin=new Thickness(2),Padding=new Thickness(1,5,1,5),FontSize=12};
     if(k==6)b.ToolTip="固定发根，让发梢随动作回摆。角色静止后会慢慢停下。";
     b.Click+=(s,e)=>UsePreset(k,false);
     G<UniformGrid>("MotionKinds").Children.Add(b);
   }
   Slots.SelectionChanged+=(s,e)=>{
     if(sync||syncingEffects||!LiveEdit||!LayerTrack||Slots.SelectedItem==null)return;
     CommitEffect();slot=(string)((ComboBoxItem)Slots.SelectedItem).Tag;
     BuildInspector();Redraw();
   };
   B("PinKey").Click+=(s,e)=>{
     if(mode=="mesh")Edit(new{kind="keyMesh",layer=LayerId});
     else if(mode=="bones")Edit(new{kind="keyBones",chain=selectedChain});
   };
   B("Earlier").Click+=(s,e)=>JumpKey(false);
   B("Later").Click+=(s,e)=>JumpKey(true);
 }
 void UsePreset(int kind,bool append){
   if(!LiveEdit||!LayerTrack||busy)return;
   CommitEffect();
   string key=append?Enumerable.Range(0,16).Select(i=>i==0?effect.id:effect.id+"."+i).FirstOrDefault(id=>!state.effects.ContainsKey(id)):TrackId;
   if(key==null){Note("一层最多可叠加 16 个动效。");return;}
   requestedSlot=key;
   Edit(new{kind="effect",track=key,preset=motionIds[kind]});
 }
 void SelectMotionLayer(){
   requestedSlot=slot=slotSignature=null;
   if(LayerTrack&&LayerId!=effect.layer){
     // Keep the layer picker current even if the next mode is opened
     // before the worker returns the first frame of this track.
     bool old=sync;sync=true;Layers.SelectedIndex=layerIds.IndexOf(effect.layer);sync=old;
     changes.Add(new{kind="select",layer=effect.layer});
   }
 }
 void SyncSlots(){
   var ids=Enumerable.Range(0,16).Select(i=>i==0?effect.id:effect.id+"."+i).Where(id=>state.effects.ContainsKey(id)).ToList();
   if(requestedSlot!=null&&ids.Contains(requestedSlot)){slot=requestedSlot;requestedSlot=null;}
   if(!ids.Contains(slot))slot=ids.FirstOrDefault()??effect.id;
   string signature=slot+"|"+String.Join("|",ids.Select(id=>id+"="+state.effects[id]["mode"]));
   if(signature==slotSignature)return;
   slotSignature=signature;
   bool old=syncingEffects;syncingEffects=true;
   Slots.Items.Clear();
   for(int i=0;i<ids.Count;i++)Slots.Items.Add(new ComboBoxItem{Content="动作 "+(i+1)+"   ·   "+motionNames[(int)state.effects[ids[i]]["mode"]],Tag=ids[i]});
   Slots.SelectedIndex=ids.IndexOf(slot);Slots.Visibility=Show(ids.Count>1);
   syncingEffects=old;
 }
 void BuildMotionPanel(StackPanel stack){
   SyncSlots();inspectorMode=MotionType;
   bool active=inspectorMode>=0;
   C("EffectEnabled").Visibility=Show(active);
   B("TriggerEffect").Content="＋ 叠加动作";
   B("TriggerEffect").Visibility=Show(active);
   B("ResetEffect").Content="移除动作";
   B("ResetEffect").Visibility=Show(active);
   C("EffectGuide").Visibility=Show(active&&inspectorMode!=2);
   C("EffectGuide").Content=inspectorMode==6?"发根与发梢":"控制点";
   L("EffectOwner").Text=state.hidden.Contains(effect.layer)?"此层已隐藏，请在网格中勾选「显示」。":active?"选择动作可替换当前轨道":"选择动作，立即在画布上预览";
   var items=G<UniformGrid>("MotionKinds").Children;
   for(int i=0;i<items.Count;i++){
     var b=(Button)items[i];b.Background=Theme.Ink(i==inspectorMode?"#80404B":"#FFF9F3");b.Foreground=i==inspectorMode?Brushes.White:Theme.Ink("#703E47");
   }
   string msg=!active?"整张图可以先试呼吸。选择头发图层后，试试重力回摆。":
     inspectorMode==2?"调整整层的移动方向，向上为 −90°。":
     inspectorMode==6?"金点固定发根，青点放在发梢。轻触角色或点「试摆」看回摆，静止后会逐渐停下。":
     inspectorMode>=3?"把青点移到目标区域，圆内随距离衰减。金点一侧固定。"+(inspectorMode==4?"移动鼠标试跟随。":inspectorMode==5?"单击角色试摆。":""):
     inspectorMode==1?"金点固定，朝青点一端逐渐摆动。":"金点固定，沿青点方向起伏。";
   var hint=Theme.Text(msg,11.5,"#825C53");hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new Thickness(0,3,0,5);stack.Children.Add(hint);
 }
 string MotionFieldName(EffectParam field){
   if(!LayerTrack||inspectorMode!=6)return field.name;
   switch(field.key){
     case "amount":return "摆动灵敏度";
     case "period":return "自由回摆周期";
     case "ax":return "发根 X";
     case "ay":return "发根 Y";
     case "bx":return "发梢 X";
     case "by":return "发梢 Y";
     default:return field.name;
   }
 }
 bool UseField(string key){
   if(!LayerTrack)return true;
   if(inspectorMode<0||key=="mode")return false;
   if(key=="phase")return inspectorMode<4;
   if(key=="period")return inspectorMode!=4;
   if(key=="angle")return inspectorMode==2||inspectorMode==3||inspectorMode==5;
   if(key=="radius")return inspectorMode>=3;
   return inspectorMode!=2||key=="amount";
 }
 int[] TrackKeys(){
   return mode=="bones"?state.boneKeys[selectedChain]:state.meshKeys;
 }
 void JumpKey(bool ahead){
   int p=state.pose;
   Seek(ahead?TrackKeys().Where(x=>x>p).DefaultIfEmpty(100).Min():TrackKeys().Where(x=>x<p).DefaultIfEmpty(0).Max());
 }
 void TimelineTools(){
   bool can=!running&&(mode=="mesh"||mode=="bones");
   G<StackPanel>("FrameTools").Visibility=Show(can);
   if(!can||state==null||selectedChain>=state.chains.Length)return;
   var keys=TrackKeys();
   bool keyed=keys.Contains(state.pose);
   B("PinKey").Content=keyed?"◆ 帧":"＋ 帧";
   B("PinKey").IsEnabled=!keyed&&!Rest&&!Drawing&&!playing;
   B("Clear").IsEnabled=keyed&&!Rest&&!Drawing&&!playing;
   B("Earlier").IsEnabled=state.pose>0;
   B("Later").IsEnabled=state.pose<100;
   L("Keys").Text=keys.Length==0?"当前轨道尚未调整":String.Join("   ",keys.Select(k=>k+"%"));
   B("PinKey").ToolTip=(mode=="mesh"?"本层网格":state.chains[selectedChain])+"  ·  "+L("Keys").Text;
   B("Clear").ToolTip="仅清除本轨道当前位置的关键帧";
 }
}
