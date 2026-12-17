using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

internal sealed partial class Studio {
 bool EffectsMode{get{return mode=="effects";}}
 bool LiveEdit{get{return EffectsMode&&!running;}}
 EffectTrack effect,preset;
 bool LayerTrack{get{return effect!=null&&effect.box!=null;}}
 void TrackSet(bool layers){
   if(!LiveEdit||busy||LayerTrack==layers)return;
   CommitEffect();CancelAction();
   effect=layers?info.tracks.First(t=>t.box!=null&&t.layer==LayerId):preset;
   C("EffectSolo").IsChecked=false;
   slot=slotSignature=requestedSlot=null;
   BeginEffects();Redraw();
 }
 readonly Dictionary<string,Slider> fxSliders=new Dictionary<string,Slider>();
 readonly Dictionary<string,CheckBox> fxChecks=new Dictionary<string,CheckBox>();
 readonly DispatcherTimer settle=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(220)};
 Dictionary<string,double> effectDraft;
 bool syncingEffects;
 double previewStart,tryUntil;
 ListBox FxList{get{return G<ListBox>("EffectParts");}}
 void SetupEffects(){
   SetupMotion();
   B("FxLayers").Click+=(s,e)=>TrackSet(true);
   B("FxPresets").Click+=(s,e)=>TrackSet(false);
   B("Effects").Click+=(s,e)=>Mode("effects");
   FxList.SelectionChanged+=(s,e)=>{
     if(sync||!LiveEdit||FxList.SelectedIndex<0)return;
     CommitEffect();effect=info.tracks[FxList.SelectedIndex];if(!LayerTrack)preset=effect;SelectMotionLayer();BuildInspector();Redraw();
   };
   settle.Tick+=(s,e)=>{if(Mouse.LeftButton!=MouseButtonState.Pressed)CommitEffect();};
   C("EffectEnabled").Click+=(s,e)=>SetEffect("enabled",On("EffectEnabled")?1:0,true);
   C("EffectSolo").Click+=CGuide;
   C("EffectGuide").Click+=CGuide;
   B("TryGravity").Click+=(s,e)=>{
     if(!LiveEdit||!LayerTrack||MotionType!=6||!On("EffectEnabled"))return;
     CommitEffect();
     var guide=marks.frame==null?null:marks.frame.guide;
     var o=state.effects[TrackId];var box=effect.box;
     var tip=guide!=null&&guide.Length>=2?guide[1]:new[]{box[0]+box[2]*o["bx"]/100,box[1]+box[3]*o["by"]/100};
     TapAt(new Point(tip[0],tip[1]));
   };
   B("ResetEffect").Click+=(s,e)=>{DiscardEffect();Edit(new{kind="effect",track=TrackId,reset=true});};
   B("TriggerEffect").Click+=(s,e)=>{
     if(LayerTrack){UsePreset(3,true);return;}
     if(effect.id=="blink")BlinkNow();
     else if(effect.id=="gaze"){tryUntil=clock.Elapsed.TotalSeconds+1.6;Redraw();}
     else{
       var o=state.effects[effect.id];
       hitX=o.ContainsKey("cx")?o["cx"]:1200;
       hitY=o.ContainsKey("top")?(o["top"]+o["end"])*.5:340;
       hairTaps++;Redraw();
     }
   };
 }
 void CGuide(object sender,RoutedEventArgs e){Redraw();}
 void LoadEffects(){
   settle.Stop();effectDraft=null;effect=null;motionLabels.Clear();FxList.Items.Clear();
   slotSignature=requestedSlot=slot=null;
   G<UniformGrid>("Modes").Columns=4;
   B("Effects").Visibility=Visibility.Visible;
   L("FxSection").Text=Bloom?"按画面左右区分":"选择图层添加动作";
   B("StartMotion").Visibility=Visibility.Visible;
   G<UniformGrid>("FxSets").Visibility=Show(Bloom);
   C("EffectGuide").Content=Bloom?"发束轨迹":"控制点";
   C("EffectEnabled").Visibility=B("ResetEffect").Visibility=Visibility.Visible;
   B("ResetEffect").Content=Bloom?"恢复默认":"移除动作";
   Slots.Visibility=Visibility.Collapsed;
   C("EffectSolo").IsChecked=false;
   preset=info.tracks[0];effect=Bloom?preset:info.tracks.First(t=>t.layer==state.layer);
 }
 void EnsureEffectRows(){
   if(FxList.Items.Count!=0)return;
   foreach(var t in info.tracks){
     var row=new DockPanel{Margin=new Thickness(2,1,0,1)};
     var img=new Image{Stretch=Stretch.Uniform,Margin=new Thickness(2)};
     if(t.box!=null)img.Source=info.layers[t.layer].Thumbnail();else{
     var file=Path.Combine(Engine.Root,@"tools\character\companion\assets",t.file);
     var thumb=new BitmapImage();
     thumb.BeginInit();thumb.CacheOption=BitmapCacheOption.OnLoad;thumb.DecodePixelWidth=80;
     thumb.UriSource=new Uri(file);thumb.EndInit();thumb.Freeze();img.Source=thumb;}
     row.Children.Add(new Border{Width=32,Height=32,CornerRadius=new CornerRadius(6),Background=Theme.Ink("#F6EEEA"),Child=img,Margin=new Thickness(0,0,7,0)});
     var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
     var name=Theme.Text(t.title,13,"#663838",true);name.TextTrimming=TextTrimming.CharacterEllipsis;words.Children.Add(name);
     var label=Theme.Text(t.section,10.5,"#987466");label.TextTrimming=TextTrimming.CharacterEllipsis;
     if(t.box!=null)motionLabels[t.id]=label;
     words.Children.Add(label);row.Children.Add(words);
     FxList.Items.Add(new ListBoxItem{Content=row,ToolTip=t.title+" · "+t.section});
   }
   bool old=sync;sync=true;FxList.SelectedIndex=Array.IndexOf(info.tracks,effect);sync=old;
 }
 void BeginEffects(){
   EnsureEffectRows();
   bool old=sync;sync=true;
   bool layers=LayerTrack;
   for(int i=0;i<info.tracks.Length;i++)((ListBoxItem)FxList.Items[i]).Visibility=Show((info.tracks[i].box!=null)==layers);
   foreach(string name in new[]{"FxPresets","FxLayers"}){
     var b=B(name);bool on=(name=="FxLayers")==layers;
     b.Background=Theme.Ink(on?"#80404B":"#FFF9F3");b.Foreground=on?Brushes.White:Theme.Ink("#703E47");
   }
   L("FxSection").Text=layers?"选择图层添加动作":"按画面左右区分";
   if(layers){
     var id=LayerId;
     if(effect.layer!=id){effect=info.tracks.First(t=>t.box!=null&&t.layer==id);slot=slotSignature=requestedSlot=null;}
   }
   FxList.SelectedIndex=Array.IndexOf(info.tracks,effect);FxList.ScrollIntoView(FxList.SelectedItem);sync=old;
   liveInstance++;hairTaps=blinks=0;tryUntil=0;previewStart=clock.Elapsed.TotalSeconds;
   BuildInspector();ui.UpdateLayout();Fit(true);
 }
 void FocusEffect(){
   if(effect==null)return;
   if(LayerTrack){FitBox(effect.box);return;}
   if(effect.section=="眼睛"||effect.section=="刘海")FitBox(new[]{660.0,100,710,626});
   else if(effect.id=="bow")FitBox(new[]{975.0,80,550,550});
   else if(effect.id=="badge")FitBox(new[]{725.0,545,620,595});
   else if(effect.id=="idle")Fit(false);
   else{
     var o=state.effects[effect.id];
     FitBox(new[]{o["cx"]-325,Math.Max(0,o["top"]-160),650,o["end"]-o["top"]+310});
   }
 }
 void BuildInspector(){
   if(!EffectsMode||effect==null)return;
   var stack=G<StackPanel>("EffectRows");stack.Children.Clear();fxSliders.Clear();fxChecks.Clear();
   G<UniformGrid>("MotionKinds").Visibility=Show(LayerTrack);
   if(!LayerTrack){
     Slots.Visibility=Visibility.Collapsed;
     C("EffectEnabled").Visibility=B("ResetEffect").Visibility=Visibility.Visible;
     C("EffectGuide").Content="发束轨迹";B("ResetEffect").Content="恢复默认";
   }
   var strand=!LayerTrack&&state.effects[effect.id].ContainsKey("cx");
   C("EffectGuide").Visibility=Show(strand);
   C("EffectSolo").Visibility=Show(effect.id!="idle");
   L("EffectTitle").Text=effect.title;
   L("EffectOwner").Text=effect.id=="idle"?"躯干 · 肩部 · 手臂":effect.parent+"  /  "+effect.section+(effect.keys.Length>1?"  ·  "+effect.keys.Length+" 层联动":"");
   L("EffectOwner").ToolTip=String.Join(" · ",effect.keys);
   var trigger=B("TriggerEffect");
   trigger.Visibility=Show(effect.id!="idle"&&effect.id!="badge");
   trigger.Content=effect.id=="blink"?"眨眼 · B":effect.id=="gaze"?"试跟随":"试摆";
   if(LayerTrack)BuildMotionPanel(stack);
   B("TryGravity").Visibility=Show(LayerTrack&&inspectorMode==6);
   foreach(var field in effect.parameters){
     var f=field;if(!UseField(f.key))continue;
     if(f.key=="enabled")continue;
     if(f.max==1){
        var check=new CheckBox{Content=f.name,FontSize=12,Margin=new Thickness(0,6,0,5)};
        check.Click+=(s,e)=>SetEffect(f.key,check.IsChecked==true?1:0,true);
        fxChecks.Add(f.key,check);stack.Children.Add(check);continue;
     }
     if(f.key=="cx"){
       var hint=Theme.Text("拖动金色发根和青色发梢，也可用下方滑块微调。",11.5,"#926E63");
       hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new Thickness(0,9,0,3);stack.Children.Add(hint);
     }
     var row=new DockPanel{Margin=new Thickness(0,6,0,1)};
     var text=Theme.Text("",12,"#974851",true);
     var fieldName=MotionFieldName(f);
     DockPanel.SetDock(text,Dock.Right);row.Children.Add(text);row.Children.Add(Theme.Text(fieldName,12,"#633B3E"));
     var bar=new Slider{Minimum=f.min,Maximum=f.max,TickFrequency=f.step,SmallChange=f.step,LargeChange=f.step*5,
       IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Height=21};
     System.Windows.Automation.AutomationProperties.SetName(bar,fieldName);
     Action label=()=>text.Text=bar.Value.ToString("0.#")+f.unit;
     bar.ValueChanged+=(s,e)=>{label();if(!syncingEffects&&!sync)SetEffect(f.key,bar.Value,false);};
     bar.AddHandler(UIElement.PreviewMouseLeftButtonUpEvent,new MouseButtonEventHandler((s,e)=>CommitEffect()),true);
     fxSliders.Add(f.key,bar);stack.Children.Add(row);stack.Children.Add(bar);label();
   }
   G<ScrollViewer>("EffectScroll").ScrollToTop();SyncEffects();Help();Note(L("Tip").Text);
 }
 void SyncEffects(){
   if(!EffectsMode||effect==null||effectDraft!=null||picked!=null)return;
   if(LayerTrack){
     DescribeLayers();
     var oldSlot=slot;
     SyncSlots();
     if(slot!=oldSlot||MotionType!=inspectorMode){BuildInspector();return;}
     if(inspectorMode<0)return;
   }
   var o=state.effects[TrackId];
   syncingEffects=true;
   C("EffectEnabled").IsChecked=o["enabled"]!=0;
   B("TriggerEffect").IsEnabled=LayerTrack||On("EffectEnabled");
   B("TryGravity").IsEnabled=On("EffectEnabled");
   foreach(var f in fxSliders)f.Value.Value=o[f.Key];
   foreach(var f in fxChecks)f.Value.IsChecked=o[f.Key]!=0;
   syncingEffects=false;
 }
 void SetEffect(string key,double value,bool commit){
   if(!LiveEdit||effect==null||syncingEffects||sync||busy)return;
   if(effectDraft==null)effectDraft=new Dictionary<string,double>();
   effectDraft[key]=value;temporary=new{kind="effect",track=TrackId,values=new Dictionary<string,double>(effectDraft)};
   settle.Stop();
   if(commit)CommitEffect();else{settle.Start();Redraw();}
 }
 void CommitEffect(){
   if(effectDraft==null)return;
   settle.Stop();
   var values=effectDraft;temporary=null;effectDraft=null;
   if(values.Any(v=>state.effects[TrackId][v.Key]!=v.Value))Edit(new{kind="effect",track=TrackId,values});
   else Redraw();
 }
 void DiscardEffect(){
   if(effectDraft==null)return;
   settle.Stop();effectDraft=null;temporary=null;SyncEffects();Redraw();
 }
 object EditAnchor(Vector delta){
   if(LayerTrack)return new{kind="effect",track=TrackId,move=new{tip=picked.j>0,dx=delta.X,dy=delta.Y}};
   var o=state.effects[effect.id];
   var values=new Dictionary<string,double>();
   foreach(var field in effect.parameters){
     if(!(picked.j==0?(field.key=="cx"||field.key=="top"):field.key=="end"))continue;
     var value=o[field.key]+(field.key=="cx"?delta.X:delta.Y);
     values[field.key]=Math.Max(field.min,Math.Min(field.max,Math.Round(value)));
   }
   return new{kind="effect",track=TrackId,values};
 }
 object EffectFrame(double now){
   if(!LiveEdit||effect==null)return null;
   double t=now-previewStart;
   var aim=now<tryUntil?new[]{1015+780*Math.Sin((tryUntil-now)*4),470+240*Math.Cos((tryUntil-now)*4)}:PointerAim();
   return new{time=t,tapTime=hairTaps>0?(double?)(t-lastTouch):null,instance=liveInstance,aim,tap=hairTaps,hitX,hitY,blink=blinks,track=TrackId,single=On("EffectSolo")&&effect.id!="idle",guide=!playing&&On("EffectGuide")};
 }
}

internal sealed partial class Handles {
 void DrawStrand(DrawingContext g){
   var path=frame.guide;
   if(path==null||path.Length<2)return;
   var outline=new Pen(Brushes.White,3);
   var stroke=new Pen(Theme.Ink("#8B4354"),1.45);
   var rim=new Pen(Brushes.White,1.4);
   if(path[1].Length==3){
     var center=Map(new Handle{x=path[1][0],y=path[1][1]});
     double r=path[1][2]*ActualWidth/box[2];
     g.DrawEllipse(Theme.Ink("#1014867D"),new Pen(Theme.Ink("#AA14867D"),1.4){DashStyle=DashStyles.Dash},center,r,r);
   }
   Point prev=new Point();
   for(int i=0;i<path.Length;i++){
      var h=new Handle{id=-2,j=i,x=path[i][0],y=path[i][1]};
      var p=Map(h);
      if(i>0){g.DrawLine(outline,prev,p);g.DrawLine(stroke,prev,p);}
      prev=p;
   }
   for(int i=0;i<path.Length;i++){
      var h=new Handle{id=-2,j=i,x=path[i][0],y=path[i][1]};
      var p=Map(h);
      if(i==0||i==path.Length-1){
        pts.Add(h);g.DrawEllipse(Theme.Ink(i==0?"#C27B2A":"#14867D"),rim,p,6,6);
      }else g.DrawEllipse(Brushes.White,stroke,p,2.6,2.6);
   }
 }
}
