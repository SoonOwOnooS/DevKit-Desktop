using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;

internal sealed partial class Studio {
 readonly List<TreeViewItem> roots=new List<TreeViewItem>();
 readonly List<TreeViewItem[]> anchors=new List<TreeViewItem[]>();
 int? draftParent,draftAnchor;

 static Border Thumb(Layer l,int size){
   var view=new Image{Source=l.Thumbnail(),Stretch=Stretch.Uniform};
   RenderOptions.SetBitmapScalingMode(view,BitmapScalingMode.HighQuality);
   AutomationProperties.SetName(view,l.name);
   return new Border{Child=view,Width=size,Height=size,Background=Theme.Ink("#E7DAD4"),CornerRadius=new CornerRadius(4),
       Padding=new Thickness(1),Margin=new Thickness(0,0,5,0),VerticalAlignment=VerticalAlignment.Center};
 }
 static DockPanel Illustrated(Layer layer,UIElement label,int size){
   var box=new DockPanel();
   var picture=Thumb(layer,size);DockPanel.SetDock(picture,Dock.Left);
   box.Children.Add(picture);box.Children.Add(label);return box;
 }
 static StackPanel PreviewFaces(Layer l,Layer mate,TextBlock caption){
   var box=new StackPanel();
   var images=new StackPanel{Orientation=Orientation.Horizontal};
   foreach(var face in new[]{l,mate}.Where(x=>x!=null)){
     var cell=new StackPanel();cell.Children.Add(Thumb(face,96));
     if(mate!=null)cell.Children.Add(Theme.Text(face.face==1?"正面":face.face==-1?"背面":face.name,12,"#69424A"));
     images.Children.Add(cell);
   }
   box.Children.Add(images);caption.Margin=new Thickness(0,6,0,0);box.Children.Add(caption);return box;
 }
 TreeViewItem Node(int chain,int joint,FrameworkElement header,string title){
   var item=new TreeViewItem{Header=header,Tag=chain,Padding=new Thickness(3,3,4,3),ToolTip=title};
   AutomationProperties.SetName(item,title);
   header.PreviewMouseLeftButtonDown+=(s,e)=>{
     if(item.IsSelected&&marks.Suppressed(chain)){marks.revealed=chain;marks.InvalidateVisual();}
   };
   item.Selected+=(s,e)=>{
     if(sync||info==null||e.OriginalSource!=item)return;
     marks.revealed=chain;
     FinishDrawing();if(selectedChain!=chain)C("EditRest").IsChecked=false;
     selectedPart=-1;foreach(var part in partRows)Shade(part);
     marks.focusJoint=joint;selectedChain=chain;ReadRange();SyncTools();Help();Redraw();
     if(joint>=0){roots[chain].IsExpanded=true;anchors[chain][joint].IsExpanded=true;SelectRegion(joint);}else ResetRegion();
   };
   return item;
 }
 string JointName(int chain,int j){
   return Bloom&&chain<2?new[]{"肩部","肘部","手腕"}[j]:new[]{"根部","中点","末端"}[j];
 }
 bool AtJoint(Layer layer,int chain,int j){
   return j>=0&&IsLinked(layer,chain)&&(state.jointMasks[layer.id]&(1<<j))!=0;
 }
 string PartRegion(Layer layer){
   int id=layer.id;
   if(state.sharedCape&&IsCape(layer))return "双肩联动";
   int chain=state.bindings[id];
   if(chain<0)return "未绑定";
   var names=Enumerable.Range(0,3).Where(j=>AtJoint(layer,chain,j)).Select(j=>JointName(chain,j));
   return state.chains[chain]+" · "+String.Join("/",names);
 }
 void SelectRegion(int joint){
   marks.focusJoint=joint;
   foreach(var row in partRows)Shade(row);
   if(joint<0)return;
   var related=partRows.Where(r=>AtJoint(r.layer,selectedChain,joint)).ToList();
   string name=JointName(selectedChain,joint);
   L("SelectedBone").Text=state.chains[selectedChain]+" · "+name;
   L("LinkCount").Text=name+"关联  "+related.Count;
   var linked=G<StackPanel>("Linked");
   var ordered=partRows.OrderByDescending(r=>AtJoint(r.layer,selectedChain,joint)).ThenByDescending(r=>IsLinked(r.layer,selectedChain)).ToList();
   linked.Children.Clear();foreach(var row in ordered)linked.Children.Add(row.card);
   FilterParts(true);
   Note(related.Count>0?name+"  ·  "+String.Join("、",related.Select(r=>r.label.Replace("左 · ","").Replace("右 · ","")))+"    跨关节部件会在两处显示。":name+"  ·  尚无直接关联的部件。");
 }
 void ResetRegion(){
   marks.focusJoint=-1;
   L("SelectedBone").Text=state.chains[selectedChain];
   L("LinkCount").Text="关联部件  "+partRows.Count(r=>r.check.IsChecked==true)+"/"+partRows.Count;
   foreach(var item in partRows)Shade(item);
   FilterParts(false);
 }

 void BuildTree(){
   var expanded=roots.Select(r=>r.IsExpanded).ToArray();
   var open=anchors.Select(a=>a.Select(v=>v.IsExpanded).ToArray()).ToArray();
   BonesList.Items.Clear();roots.Clear();anchors.Clear();
   for(int i=0;i<state.chains.Length;i++){
     int chain=i;
     var layers=info.layers.Where(l=>IsLinked(l,chain)).ToArray();
     var items=layers.Where(l=>Bloom?l.face==1:state.pairs[l.id]<0||state.pairs[l.id]<l.id).ToArray();
     var label=new StackPanel{Orientation=Orientation.Horizontal,Height=23};
     var title=Theme.Text(state.chains[i],12,"#63323B",true);title.MaxWidth=78;title.TextTrimming=TextTrimming.CharacterEllipsis;label.Children.Add(title);
     label.Children.Add(Theme.Text(layers.Length==0?"   未绑":"   "+items.Length+" 件",10,"#835D52"));
     var node=Node(i,-1,label,state.chains[i]+"  ·  "+layers.Length+" 层");
     roots.Add(node);
     var joints=new TreeViewItem[3];anchors.Add(joints);
     for(int j=0;j<3;j++){
       int at=j;
       string name=JointName(chain,at);
       var head=new StackPanel{Orientation=Orientation.Horizontal};
       var connected=items.Where(l=>AtJoint(l,chain,at)).ToArray();
       var jointName=Theme.Text(name+"  "+connected.Length,12,"#634248",true);jointName.Width=61;head.Children.Add(jointName);
       string hint="从"+state.chains[chain]+"的"+name+"接出子骨链";
       var plus=Theme.Button(Theme.Text("＋",15,"#8B4751",true),hint,Theme.Ink("#FAE9DF"),5,()=>BeginChild(chain,at));
       plus.Width=22;plus.MinHeight=18;plus.Height=19;plus.Padding=new Thickness(0);plus.ToolTip=hint;head.Children.Add(plus);
       var joint=Node(chain,at,head,name);joints[j]=joint;node.Items.Add(joint);
       joint.ToolTip=connected.Length==0?hint:name+"  ·  "+String.Join("、",connected.Select(l=>l.name));
       foreach(var layer in connected){
         var labelText=layer.name.Replace("左 · ","").Replace("右 · ","");
         if(state.sharedCape&&IsCape(layer))labelText+=" · 双肩";
         var text=Theme.Text(labelText,11,"#63323B");text.TextTrimming=TextTrimming.CharacterEllipsis;text.MaxWidth=92;
         var leaf=Node(chain,at,Illustrated(layer,text,18),layer.name+"  ·  "+PartRegion(layer));
         leaf.Selected+=(s,e)=>{
           if(sync||e.OriginalSource!=leaf)return;
           var row=PartFor(layer.id);
           if(row!=null){Filter.Clear();HighlightPart(row,true);row.card.BringIntoView();}
         };
         joint.Items.Add(leaf);
       }
       bool hasChildren=Enumerable.Range(0,state.parents.Length).Any(k=>state.parents[k]==chain&&state.joints[k]==at);
       joint.IsExpanded=listed!=null&&chain<open.Length?open[chain][at]:chain==selectedChain&&(at==0||hasChildren);
     }

     int parent=state.parents[i];
     if(parent<0)BonesList.Items.Add(node);else anchors[parent][state.joints[i]].Items.Add(node);
     node.IsExpanded=listed!=null&&chain<expanded.Length?expanded[chain]:i==selectedChain;
   }
 }
 void ShowChain(bool rebuild){
   var node=roots[selectedChain];
   if(!rebuild&&BonesList.SelectedItem is TreeViewItem&&(int)((TreeViewItem)BonesList.SelectedItem).Tag==selectedChain)return;
   marks.focusJoint=-1;
   for(int i=selectedChain;state.parents[i]>=0;i=state.parents[i]){
     roots[state.parents[i]].IsExpanded=true;
     anchors[state.parents[i]][state.joints[i]].IsExpanded=true;
   }
   if(lastChain!=selectedChain){
     var path=new HashSet<int>();for(int i=selectedChain;i>=0;i=state.parents[i])path.Add(i);
     for(int i=0;i<roots.Count;i++)roots[i].IsExpanded=path.Contains(i);
   }
   node.IsSelected=true;
   if(mode=="bones")node.Dispatcher.BeginInvoke(new Action(()=>{if(node.IsSelected)node.BringIntoView();}),System.Windows.Threading.DispatcherPriority.Loaded);
 }
 void BeginChild(int parent,int at){
   if(busy||marks.frame==null||mode!="bones")return;
   var row=marks.frame.bones.FirstOrDefault(r=>r.index==parent);
   if(row==null){Isolate(false);Redraw();Note("已退出单独显示，请再点一次 ＋。");return;}
   var p=row.to[at];
   anchors[parent][at].IsSelected=true;
   StartDrawing();if(!Drawing)return;
   draftParent=parent;draftAnchor=at;
   var origin=new Point(p[0],p[1]);marks.draft.Add(origin);marks.pointer=origin;
   DrawingHint();Help();Note("已连接到 "+state.chains[parent]+"。依次点选中间关节和末端。");
 }
}
