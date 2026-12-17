using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

internal sealed partial class Studio {
 TreeView BonesList{get{return G<TreeView>("BonesList");}}
 ListBox Targets{get{return G<ListBox>("Targets");}}
 bool CanCalibrate{get{return !Bloom||selectedChain>=2;}}
 bool Drawing{get{return marks.draft!=null;}}
 bool Cape{get{return Bloom&&info.layers[LayerId].group=="cape";}}
 ProjectState listed;
 int lastChain=-1;
 void SetupTools(){
   SetupParts();
   Targets.SelectionChanged+=(o,e)=>{
     if(sync||info==null||Targets.SelectedIndex<0)return;
     C("Rest").IsChecked=false;
     Layers.SelectedIndex=Targets.SelectedIndex;
   };
   B("DrawChain").Click+=(o,e)=>{if(Drawing)CancelAction();else StartDrawing();};
   B("Remove").Click+=(o,e)=>{FinishDrawing();Edit(new{kind="removeChain",chain=selectedChain});};
   B("Rename").Click+=(o,e)=>RenameChain();
   G<TextBox>("ChainName").PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Enter){RenameChain();e.Handled=true;}};
   C("EditRest").Click+=(o,e)=>{FinishDrawing();Stop();Help();Redraw();};
   B("ToBind").Click+=(o,e)=>{
     int i=selectedChain;
     int target=Array.FindIndex(state.bindings,a=>a==i);
     if(target>=0)Layers.SelectedIndex=layerIds.IndexOf(target);
     Mode("bind",false);
     if(target<0)Note("先选部件，再在下方选择「"+state.chains[i]+"」完成绑定。");
   };
   ui.PreviewMouseRightButtonDown+=(o,e)=>{if(info!=null&&!busy&&!G<Grid>("Empty").IsVisible&&!stage.IsMouseOver&&!(e.OriginalSource is TextBox)){CancelAction();e.Handled=true;}};
 }
 bool SameRange(ProjectState before,ProjectState after){
   if(selectedChain>=before.ranges.Length)return false;
   return SameRange(before.ranges[selectedChain],after.ranges[selectedChain]);
 }
 static bool SameRange(JointRange a,JointRange b){
   return a==b||a!=null&&b!=null&&a.enabled==b.enabled&&a.pinChildTips==b.pinChildTips&&a.ribbon==b.ribbon&&a.softness==b.softness&&a.radius==b.radius&&a.min1==b.min1&&a.max1==b.max1&&a.min2==b.min2&&a.max2==b.max2;
 }
 void RenameChain(){
   string name=G<TextBox>("ChainName").Text.Trim();
   if(name==state.chains[selectedChain])return;
   if(name==""||state.chains.Contains(name)){Note("请输入一个未使用的名称。");return;}
   Edit(new{kind="renameChain",chain=selectedChain,name=name});
 }
 ListBoxItem Row(Layer l,string detail){
   string title=l.name;
   var panel=new StackPanel();
   panel.Children.Add(new TextBlock{Text=title,TextTrimming=TextTrimming.CharacterEllipsis});
   panel.Children.Add(new TextBlock{Text=detail,FontSize=11,Foreground=Theme.Ink("#866458"),Margin=new Thickness(0,3,0,0),TextTrimming=TextTrimming.CharacterEllipsis});
   return new ListBoxItem{Content=Illustrated(l,panel,32),ToolTip=title+"  ·  "+detail};
 }
 string Relation(int id){
   int index=state.bindings[id];
   if(state.sharedCape&&info.layers[id].group=="cape")return "双臂联动";
   return index<0?"未绑定":state.chains[index];
 }
 void Panels(){
   var cols=G<Grid>("Body").ColumnDefinitions;
   cols[0].MinWidth=mode=="bones"?146:166;cols[0].MaxWidth=mode=="bones"?166:206;
   cols[2].MaxWidth=EffectsMode?262:mode=="bones"?268:223;cols[2].MinWidth=EffectsMode?217:mode=="bones"?212:194;
   G<DockPanel>("EffectsPane").Visibility=G<DockPanel>("EffectInspector").Visibility=Show(EffectsMode);
   foreach(string k in new[]{"LayersPane","BindingsPane","ChainsPane","JointPanel"})
     G<FrameworkElement>(k).Visibility=Show(k=="LayersPane"?mode=="mesh":k=="BindingsPane"?mode=="bind":mode=="bones");
   G<ScrollViewer>("RightScroll").Visibility=Show(mode!="bones"&&!EffectsMode);
   B("Isolate").Visibility=Show(mode=="bones");if(mode!="bones")Isolate(false);
   B("Focus").Visibility=Show(mode!="character");
   B("Focus").Content=EffectsMode?"定位部件":mode=="mesh"?"定位本层":"定位骨链";
   SyncTools();
 }
 void SyncTools(){
   if(info==null||state==null||Layers.SelectedIndex<0||selectedChain>=state.chains.Length)return;
   bool was=sync;sync=true;
   bool rebuild=listed==null||!listed.jointMasks.SequenceEqual(state.jointMasks)||!listed.parents.SequenceEqual(state.parents)||!listed.joints.SequenceEqual(state.joints)||!listed.pairs.SequenceEqual(state.pairs)||!listed.chains.SequenceEqual(state.chains)||!listed.bindings.SequenceEqual(state.bindings)||listed.sharedCape!=state.sharedCape;
   if(rebuild){
     Targets.Items.Clear();BuildTree();
     foreach(int id in layerIds)Targets.Items.Add(Row(info.layers[id],Relation(id)));
     L("BindCount").Text=state.chains.Length+" 条骨链  ·  "+state.bindings.Count(v=>v>=0)+" 层直接绑定";
   }
   if(rebuild||listed.layer!=state.layer){
     Targets.SelectedIndex=layerIds.IndexOf(state.layer);
     Targets.ScrollIntoView(Targets.SelectedItem);
     bool cape=Cape;
     Chain.Items.Clear();Chain.Items.Add("解除绑定");
     foreach(string name in state.chains)Chain.Items.Add(name);
     if(cape)Chain.Items.Add("双臂联动");
     Chain.SelectedIndex=cape&&state.sharedCape?state.chains.Length+1:state.bindings[state.layer]+1;
     L("ChainTitle").Text=info.layers[state.layer].name;
     if(listed!=null&&listed.layer==state.layer&&listed.bindings[state.layer]!=state.bindings[state.layer])Note(L("ChainTitle").Text+"  ·  "+Relation(state.layer));
     L("LinkHint").Text=state.pairs[state.layer]>=0||Bloom&&new[]{"frill","cuff","upper","cape"}.Contains(info.layers[state.layer].group)?"正反面同步绑定":"";
   }
   if(rebuild||lastChain!=selectedChain){
     ShowChain(rebuild);
     string name=state.chains[selectedChain];
     G<TextBox>("ChainName").Text=name;
     B("Remove").IsEnabled=CanCalibrate&&state.chains.Length>1&&!state.parents.Contains(selectedChain);
     B("Remove").ToolTip=state.parents.Contains(selectedChain)?"需先移除子骨链":"删除当前自定义骨链";
     L("SelectedBone").Text=name;
     L("RangeTitle").Text=name+"  ·  活动限制";
     L("SelectedBone").ToolTip=name;
     SyncParts(listed==null||lastChain!=selectedChain||!listed.pairs.SequenceEqual(state.pairs));
     if(!CanCalibrate)C("EditRest").IsChecked=C("Rest").IsChecked=false;
     C("EditRest").Visibility=C("Rest").Visibility=Show(CanCalibrate);
   }
   var attach=B("AttachCurrent");
   attach.Visibility=Show(!(Cape&&state.sharedCape&&selectedChain<2)&&state.bindings[state.layer]!=selectedChain);
   attach.Content="绑定至 "+state.chains[selectedChain];
   var limits=state.ranges[selectedChain];
   L("BoneStatus").Text=limits!=null&&limits.enabled?"骨长已锁定  ·  根部半径 "+limits.radius+" px":limits!=null&&limits.ribbon?"长带弯曲  ·  中点控制下垂":"自由移动  ·  未限制角度";
   listed=state;lastChain=selectedChain;sync=was;
   DrawingHint();
 }
 void DrawingHint(){
   B("DrawChain").Content=Drawing?"取消绘制":"＋ 绘制骨链";
   L("DrawHint").Text=Drawing?new[]{"1 / 3   点击画布设置根部","2 / 3   点击设置中间关节","3 / 3   点击设置末端"}[marks.draft.Count]:"点 ＋ 接出子骨链。";
 }
 void StartDrawing(){
   if(busy||info==null||mode!="bones")return;
   CancelAction();Isolate(false);Stop();C("EditRest").IsChecked=false;
   marks.draft=new List<Point>();stage.Cursor=Cursors.Cross;
   DrawingHint();Help();Redraw();Note("绘制骨链  ·  右键或 Esc 取消，右键拖动平移。");
 }
 void FinishDrawing(){
   if(!Drawing)return;
   draftParent=draftAnchor=null;marks.draft=null;marks.InvalidateVisual();stage.Cursor=Cursors.Arrow;DrawingHint();Help();
 }
 Point ArtPoint(Point p){
   var box=marks.box??Box;
   return new Point(box[0]+p.X*box[2]/stage.ActualWidth,box[1]+p.Y*box[3]/stage.ActualHeight);
 }
 void AddPoint(Point p){
   Point world=ArtPoint(p);var points=marks.draft;
   if(points.Count>0&&(points.Last()-world).Length<Math.Max(.02,3/Scale)){Note("请把相邻关节分开一些。");return;}
   marks.pointer=world;points.Add(world);marks.InvalidateVisual();
   if(points.Count<3){DrawingHint();return;}
   var rest=points.Select(v=>new[]{v.X,v.Y}).ToArray();
   var parent=draftParent;var anchor=draftAnchor;
   FinishDrawing();Edit(new{kind="addChain",unbound=true,rest,parent,anchor});
   Note("已绘制骨链。在右侧勾选要跟随它的部件。");
 }
 internal bool CancelAction(){
   if(info==null||busy)return false;
   if(G<Popup>("ClipEditor").IsOpen){G<Popup>("ClipEditor").IsOpen=false;return true;}
   if(G<ComboBox>("Clips").IsDropDownOpen){G<ComboBox>("Clips").IsDropDownOpen=false;return true;}
   if(running&&!pan){ExitRun();return true;}
   if(EffectsMode&&effectDraft!=null){DiscardEffect();return true;}
   if(ownerMenu!=null&&ownerMenu.IsOpen){ownerMenu.IsOpen=false;return true;}
   if(Chain.IsDropDownOpen||Pair.IsDropDownOpen){Chain.IsDropDownOpen=Pair.IsDropDownOpen=false;return true;}
   if(pan){AbortPan();return true;}
   if(Drawing)FinishDrawing();
   else if(picked!=null||temporary!=null){
     bool sweep=Scrubbing;
     picked=null;pan=false;temporary=null;stage.ReleaseMouseCapture();
     if(sweep)Seek(sweepPose);
   }else if(playing)Stop();
   else if(isolating){Isolate(false);Redraw();return true;}
   else if(mode=="bones"&&Filter.Text.Length>0){Filter.Clear();return true;}
   else if(mode=="bones"&&On("OnlyLinked")){C("OnlyLinked").IsChecked=false;FilterParts(true);return true;}
   else if(Rest){C("Rest").IsChecked=C("EditRest").IsChecked=false;Help();}
   else if(mode=="bones"&&G<TextBox>("ChainName").Text!=state.chains[selectedChain]){
     G<TextBox>("ChainName").Text=state.chains[selectedChain];
   }else if(mode=="bind"&&editChain>=0&&editChain<state.ranges.Length){
     var saved=state.ranges[editChain]??new JointRange{min1=-40,max1=40,min2=-65,max2=65};
     var input=ReadInput();
     if(SameRange(input,saved))return false;
     ReadRange();
   }else return false;
   Note("已取消当前操作");Redraw();return true;
 }
}
internal sealed partial class Handles {
 internal bool sweepArrows;
 internal List<Point> draft;
 internal Point pointer;
 internal void DrawDraft(DrawingContext g){
   if(draft==null||draft.Count==0)return;
   Func<Point,Point> at=v=>Map(new Handle{x=v.X,y=v.Y});
   var solid=new Pen(Theme.Ink("#7C394A"),3.5);
   var trail=new Pen(Theme.Ink("#7C394A"),2){DashStyle=DashStyles.Dash};
   for(int i=1;i<draft.Count;i++)g.DrawLine(solid,at(draft[i-1]),at(draft[i]));
   g.DrawLine(trail,at(draft.Last()),at(pointer));
   foreach(var p in draft)g.DrawEllipse(Theme.Ink("#FFE1A4"),solid,at(p),6,6);
 }
}
