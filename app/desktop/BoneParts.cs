using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Documents;

internal sealed partial class Studio {
 sealed class PartRow {
   internal Layer layer;
   internal string label,paired,query;
   internal CheckBox check;
   internal Button choose,pick;
   internal Border card;
   internal TextBlock detail,caption;
 }
 readonly List<PartRow> partRows=new List<PartRow>();
 ContextMenu ownerMenu;
 TextBox Filter{get{return G<TextBox>("PartFilter");}}
 bool IsLinked(Layer l,int chain){
   return state.bindings[l.id]==chain||(state.sharedCape&&l.group=="cape"&&chain<2);
 }
 bool IsCape(Layer l){return Bloom&&l.group=="cape";}
 bool isolating;
 void Isolate(bool on){
   isolating=on;
   var b=B("Isolate");
   b.Content=on?"退出单看":"单看关联";
   b.Background=on?Theme.Ink("#824450"):Brushes.White;
   b.Foreground=on?Brushes.White:Theme.Ink("#503638");
 }

 // Use the bindings returned with this frame, including undo and shared
 // shoulders. The worker supplies bounds even for art omitted from the view.
 void ShowPart(RenderReply frame,int id,bool soloBranch){
   marks.owner=-1;
   if(id<0||frame.bounds==null)return;
   var s=frame.state;
   int owner=s.sharedCape&&IsCape(info.layers[id])?-2:s.bindings[id];
   bool visible=soloBranch?frame.bones.Any(b=>owner==-2?b.index<2:b.index==owner):
     !s.hidden.Contains(id)||s.pairs[id]>=0&&!s.hidden.Contains(s.pairs[id]);
   if(visible)marks.owner=owner;
   else frame.bounds=null;
 }
 int selectedPart=-1;
 PartRow PartFor(int id){
   var l=info.layers[id];
   return partRows.FirstOrDefault(r=>r.layer.id==id||state.pairs[r.layer.id]==id||
     Bloom&&r.layer.group==l.group&&r.layer.side==l.side&&r.layer.face!=l.face);
 }
 void SelectPart(PartRow row,bool keepJoint=false){
   selectedPart=row==null?-1:row.layer.id;
   if(!keepJoint&&marks.focusJoint>=0){
     bool old=sync;sync=true;roots[selectedChain].IsSelected=true;sync=old;
     ResetRegion();
   }else foreach(var item in partRows)Shade(item);
 }
 void HighlightPart(PartRow row,bool keepJoint=false){
   SelectPart(row,keepJoint);
   if(row!=null){
     string title=row.label+"  ·  "+PartRegion(row.layer);
     string action=IsLinked(row.layer,selectedChain)?"已关联，取消勾选可解绑。":"勾选将绑定到「"+state.chains[selectedChain]+"」。";
     if(!isolating&&!Bloom&&state.hidden.Contains(selectedPart))action="当前动作已隐藏此层，可在网格中勾选「显示」。";
     Note(title+"    "+action);
   }
   Redraw();
 }
 void Shade(PartRow row){
   bool active=selectedPart==row.layer.id;
   bool linked=AtJoint(row.layer,selectedChain,marks.focusJoint);
   row.card.Background=active?Theme.Ink("#FADAC9"):linked?Theme.Ink("#FFE8D0"):row.check.IsChecked==true?Theme.Ink("#FBEEE8"):Brushes.Transparent;
   row.card.BorderBrush=active?Theme.Ink("#B95A4B"):linked?Theme.Ink("#D99969"):row.card.IsMouseOver?Theme.Ink("#DCC2AE"):Brushes.Transparent;
   row.pick.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
 }


 void SetupParts(){
   B("Isolate").Click+=(o,e)=>{Isolate(!isolating);Redraw();};
   Filter.TextChanged+=(o,e)=>FilterParts(true);
   B("ResetFilter").Click+=(o,e)=>{Filter.Clear();Filter.Focus();};
   C("OnlyLinked").Click+=(o,e)=>FilterParts(true);
 }
 PartRow CreatePartRow(Layer l,int mate){
   var row=new PartRow{layer=l,label=l.name,paired=""};
   if(mate>=0){
     if(Bloom)row.paired="正反面";
     else{row.paired="配对";row.label+=" / "+info.layers[mate].name;}
   }
   var title=new TextBlock{Text=row.label.Replace(" · ","·"),FontSize=12,TextTrimming=TextTrimming.CharacterEllipsis};
   row.detail=new TextBlock{Foreground=Theme.Ink("#82665F"),FontSize=11,Margin=new Thickness(0,1,0,0),TextTrimming=TextTrimming.CharacterEllipsis};
   var labels=new StackPanel();
   labels.Children.Add(title);labels.Children.Add(row.detail);
   row.check=new CheckBox{Style=(Style)ui.FindResource("PartCheck"),Width=28,Tag=l.id};
   row.pick=new Button{Style=(Style)ui.FindResource("PickPart"),Content=Illustrated(l,labels,32)};
   System.Windows.Automation.AutomationProperties.SetName(row.pick,"定位部件 · "+row.label);row.pick.Click+=(o,e)=>HighlightPart(row);
   row.caption=Theme.Text("",12,"#614249");row.pick.ToolTip=PreviewFaces(l,mate<0?null:info.layers[mate],row.caption);
   System.Windows.Automation.AutomationProperties.SetName(row.check,row.label);
   row.choose=new Button{Content="⌄",Width=25,MinHeight=25,FontSize=17,Padding=new Thickness(0,0,0,4),
     BorderBrush=Brushes.Transparent,Background=Brushes.Transparent,Foreground=Theme.Ink("#8A4853"),VerticalAlignment=VerticalAlignment.Center,ToolTip="改绑到其他骨链"};
   System.Windows.Automation.AutomationProperties.SetName(row.choose,"选择骨链 · "+row.label);
   var body=new DockPanel();DockPanel.SetDock(row.choose,Dock.Right);body.Children.Add(row.choose);body.Children.Add(row.check);body.Children.Add(row.pick);
   row.card=new Border{Child=body,CornerRadius=new CornerRadius(6),Margin=new Thickness(0,1,0,1),BorderThickness=new Thickness(1),BorderBrush=Brushes.Transparent};
   row.card.MouseEnter+=(o,e)=>Shade(row);row.card.MouseLeave+=(o,e)=>Shade(row);
   row.check.Click+=(o,e)=>{
     if(sync||busy)return;
     int target=row.check.IsChecked==true?selectedChain:-1;
     // The shared cape can lose one arm without losing the other.
     if(IsCape(l)&&selectedChain<2){
       if(target<0&&state.sharedCape)target=1-selectedChain;
       else if(target>=0&&state.bindings[l.id]==1-selectedChain)target=-2;
     }
     SetPart(row,target);
   };
   row.choose.Click+=(o,e)=>{HighlightPart(row);ShowOwners(row);};
   return row;
 }
 void SetPart(PartRow row,int target){
   if(busy||mode!="bones"||!partRows.Contains(row))return;
   SelectPart(row);
   bool shared=IsCape(row.layer)&&state.sharedCape;
   if(target==(shared?-2:state.bindings[row.layer.id])){PaintPart(row);Redraw();return;}
   FinishDrawing();
   row.card.IsEnabled=false;
   if(isolating&&target!=selectedChain&&target!=-2&&partRows.Count(r=>IsLinked(r.layer,selectedChain))==1)Isolate(false);
   Edit(new{kind="bind",layer=row.layer.id,chain=target});
 }
 void ShowOwners(PartRow row){
   if(busy||mode!="bones")return;
   var menu=new ContextMenu{PlacementTarget=row.choose,Placement=PlacementMode.Bottom,MinWidth=152,MaxHeight=320,
     Background=Theme.Ink("#FFFCFA"),Foreground=Theme.Ink("#503638"),BorderBrush=Theme.Ink("#DEC5B5"),FontFamily=ui.GetValue(TextElement.FontFamilyProperty) as FontFamily,FontSize=13};
   int active=IsCape(row.layer)&&state.sharedCape?-2:state.bindings[row.layer.id];
   Action<int,string> option=(target,label)=>{
     var item=new MenuItem{Header=label,IsChecked=active==target,Tag=target,Padding=new Thickness(6,4,8,4)};
     item.Click+=(s,e)=>SetPart(row,target);
     menu.Items.Add(item);
   };
   for(int i=0;i<state.chains.Length;i++)option(i,state.chains[i]);
   if(IsCape(row.layer))option(-2,"双臂联动");
   menu.Items.Add(new Separator());option(-1,"解除绑定");
   ownerMenu=menu;menu.Closed+=(o,e)=>{if(ownerMenu==menu)ownerMenu=null;};menu.IsOpen=true;
 }
 void PaintPart(PartRow row){
   bool on=IsLinked(row.layer,selectedChain);
   string owner=PartRegion(row.layer);
   row.query=row.label+" "+owner+" "+row.paired;
   row.check.IsChecked=on;row.card.IsEnabled=true;
   Shade(row);
   row.check.Foreground=Theme.Ink(on?"#763B42":"#523E40");
   row.detail.Text=owner+(row.paired.Length==0?"":" · "+row.paired);
   string action=on?"取消勾选以解除关联":"勾选以绑定到「"+state.chains[selectedChain]+"」";
   if(IsCape(row.layer)&&selectedChain<2&&!on&&state.bindings[row.layer.id]==1-selectedChain)action="勾选以恢复双臂联动";
   row.check.ToolTip=action;
   row.caption.Text=row.label+"  ·  "+row.detail.Text+"\n"+action;
 }
 void SyncParts(bool regroup){
   if(regroup){
     selectedPart=-1;
     if(ownerMenu!=null)ownerMenu.IsOpen=false;
     var list=G<StackPanel>("Linked");list.Children.Clear();partRows.Clear();
     C("OnlyLinked").IsChecked=false;Filter.Clear();
     // One checkbox per linked front/back pair. The rig worker owns both surfaces.
     var used=new HashSet<int>();
     foreach(int id in layerIds.OrderByDescending(v=>IsLinked(info.layers[v],selectedChain))){
       if(!used.Add(id))continue;
       var l=info.layers[id];
       int mate=state.pairs[id];
       if(Bloom)mate=Array.FindIndex(info.layers,x=>x.group==l.group&&x.side==l.side&&x.face!=l.face);
       if(mate>=0){
         used.Add(mate);
         if(Bloom&&l.face!=1){l=info.layers[mate];mate=id;}
       }
       var row=CreatePartRow(l,mate);
       partRows.Add(row);list.Children.Add(row.card);
     }
   }
   foreach(var row in partRows)PaintPart(row);
   B("Isolate").IsEnabled=partRows.Any(r=>r.check.IsChecked==true)||state.parents.Contains(selectedChain);
   if(!B("Isolate").IsEnabled&&isolating){Isolate(false);need=true;pendingModel=true;}
   L("LinkCount").Text="关联部件  "+partRows.Count(r=>r.check.IsChecked==true)+"/"+partRows.Count;
   L("LinkCount").ToolTip="同组正反面算一个部件。勾选绑定，取消勾选解绑。";
   FilterParts(regroup);
 }
 void FilterParts(bool reset){
   string q=Filter.Text.Trim();int count=0;
   L("PartPlaceholder").Visibility=Show(Filter.Text.Length==0);
   B("ResetFilter").Visibility=Show(Filter.Text.Length!=0);
   foreach(var row in partRows){
     bool visible=(!On("OnlyLinked")||row.check.IsChecked==true&&(marks.focusJoint<0||AtJoint(row.layer,selectedChain,marks.focusJoint)))&&row.query.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;
     row.card.Visibility=Show(visible);
     if(visible)count++;
   }
   L("NoParts").Visibility=Show(count==0);
   L("NoParts").Text=q!=""?"没有匹配的部件":"取消「只看已选」可添加部件";
   if(reset)G<ScrollViewer>("PartScroll").ScrollToTop();
 }
}
