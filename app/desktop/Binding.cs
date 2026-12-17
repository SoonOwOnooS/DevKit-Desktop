using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;

public sealed class JointRange {
 public bool enabled,pinChildTips,ribbon;
 public double radius,min1,max1,min2,max2,softness=28;
}
internal sealed partial class Studio {
 readonly string[] entries={"Travel","Start1","End1","Start2","End2"};
 int editChain=-1;
 ProjectState shown;
 bool FoldCase{get{return info!=null&&info.sweep!=null&&info.sweep.Length==2;}}
 int sweepPose;
 bool Scrubbing{get{return picked!=null&&picked.id<0&&picked.j>0&&picked.i<2&&mode=="bind"&&FoldCase;}}
 void Arm(int index){
    if(!FoldCase||busy)return;
    selectedChain=index;
    int id=Array.FindIndex(info.layers,l=>l.group=="hand"&&state.bindings[l.id]==index);
    if(id>=0&&LayerId!=id){Layers.SelectedIndex=layerIds.IndexOf(id);Layers.ScrollIntoView(Layers.SelectedItem);}
    ReadRange();SyncTools();
 }
 void Sweep(Point p){
    var v=info.sweep[picked.i];
    double span=v[1][picked.j]-v[0][picked.j];
    if(Math.Abs(span)<1)return;
    int pose=(int)Math.Round(sweepPose+100*(p.X-start.X)/Scale/span);
    Seek(Math.Max(0,Math.Min(100,pose)));
 }
 void SetupBinding(){
   B("LeftArm").Click+=(s,e)=>Arm(0);
   B("RightArm").Click+=(s,e)=>Arm(1);
   Slider("JointBlend").ValueChanged+=(s,e)=>L("BlendValue").Text=Math.Round(Slider("JointBlend").Value)+"%";
   B("Bind").Click+=(s,e)=>Mode("bind");
   B("TryPose").Click+=(s,e)=>CommitRange();
   C("Restrict").Click+=(s,e)=>{SyncRibbon();Guide();};
   C("Ribbon").Click+=(s,e)=>{SyncRibbon();Guide();};
   foreach(var name in entries){
     var field=G<TextBox>(name);
     field.TextChanged+=(s,e)=>{if(!sync){C("Restrict").IsChecked=true;SyncRibbon();Guide();}};
     field.GotKeyboardFocus+=(s,e)=>field.SelectAll();
     field.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;CommitRange();}};
   }
 }
 void SyncRibbon(){
   var ribbon=C("Ribbon");
   ribbon.IsEnabled=CanCalibrate&&!On("Restrict");
   if(!ribbon.IsEnabled)ribbon.IsChecked=false;
   L("RibbonHint").Visibility=Show(On("Ribbon"));
 }
 void ReadRange(){
   if(state==null||selectedChain<0||selectedChain>=state.chains.Length)return;
   bool old=sync;sync=true;
   var l=state.ranges[selectedChain]??new JointRange{radius=0,min1=-40,max1=40,min2=-65,max2=65};
   editChain=selectedChain;shown=state;
   G<StackPanel>("BlendControls").Visibility=Visibility.Visible;
   Slider("JointBlend").Value=l.softness;L("BlendValue").Text=l.softness+"%";
   if(FoldCase){
      for(int i=0;i<2;i++){
         var b=B(i==0?"LeftArm":"RightArm");
         b.Content=(i==0?"左臂":"右臂")+" · "+state.bindings.Count(v=>v==i)+" 层";
         b.Background=Theme.Ink(i==selectedChain?"#F7E1D4":"#FFFDF9");
         b.Foreground=Theme.Ink(i==selectedChain?"#7A3547":"#715757");
      }
   }
   L("RangeTitle").Text=state.chains[selectedChain]+"  ·  活动限制";
   C("Restrict").IsChecked=l.enabled;
   C("PinChildTips").Visibility=Show(state.parents.Where((v,i)=>v==selectedChain&&(state.ranges[i]==null||!state.ranges[i].enabled)).Any());
   C("PinChildTips").IsChecked=l.pinChildTips;
   C("Ribbon").IsChecked=l.ribbon;SyncRibbon();
   var values=new[]{l.radius,l.min1,l.max1,l.min2,l.max2};
   for(int i=0;i<entries.Length;i++)G<TextBox>(entries[i]).Text=values[i].ToString("0.##");
   sync=old;Guide();
 }
 JointRange ReadInput(){
   double[] t=new double[entries.Length];
   for(int i=0;i<t.Length;i++){
     if(!Double.TryParse(G<TextBox>(entries[i]).Text,out t[i])||Double.IsNaN(t[i])||Double.IsInfinity(t[i]))return null;
   }
   if(t[0]<0||t[0]>100000||t[1]<-180||t[1]>0||t[2]<0||t[2]>180||t[3]<-180||t[3]>0||t[4]<0||t[4]>180)return null;
   return new JointRange{enabled=On("Restrict"),pinChildTips=On("PinChildTips"),ribbon=CanCalibrate&&!On("Restrict")&&On("Ribbon"),softness=Slider("JointBlend").Value,radius=t[0],min1=t[1],max1=t[2],min2=t[3],max2=t[4]};
 }
 void Guide(){
   marks.chain=selectedChain;
   marks.range=mode=="bind"?ReadInput():mode=="bones"&&state!=null&&selectedChain>=0&&selectedChain<state.chains.Length?state.ranges[selectedChain]:null;
   marks.InvalidateVisual();
 }
 void CommitRange(){
    if(info==null||busy||mode!="bind"||editChain<0)return;
    var l=ReadInput();
    if(l==null){Note("半径不能为负。起始角在 −180° 到 0°，结束角在 0° 到 180°。");return;}
    changes.Add(new{kind="limits",chain=editChain,l.pinChildTips,l.ribbon,l.softness,l.enabled,l.radius,l.min1,l.max1,l.min2,l.max2});
    dirty=true;C("Rest").IsChecked=false;
    Mode(FoldCase?"bind":"bones");
    if(FoldCase&&editChain<2){Note(l.enabled?"已应用到"+state.chains[editChain]+"。拖动手腕或播放，检查收拢幅度。":"已解除该臂限制。");return;}
    Note(l.ribbon?"长带已沿骨链弯曲。拖动中点调整下垂。":l.enabled?"已限制移动和旋转，拖动关节试动作。":"已解除活动限制。");
 }
}
internal sealed partial class Handles {
 internal int chain;
 internal JointRange range;
 void DrawRange(DrawingContext g,BoneRow row,Handle[] joints){
   if(range==null||!range.enabled||chain!=row.index||row.from==null)return;
   var pen=new Pen(new SolidColorBrush(Color.FromArgb(210,163,75,68)),1.35);
   var fill=new SolidColorBrush(Color.FromArgb(34,229,150,84));
   var root=Map(new Handle{x=row.from[0][0],y=row.from[0][1]});
   double r=range.radius*ActualWidth/box[2];
   g.DrawEllipse(fill,pen,root,Math.Max(11,r),Math.Max(11,r));
   double inherited=0;
   for(int i=1;i<3;i++){
     var a=row.from[i-1];var b=row.from[i];
     double theta=Math.Atan2(b[1]-a[1],b[0]-a[0]);
     var origin=Map(joints[i-1]);var vec=Map(joints[i])-origin;
     var visible=row.range??range;
     double lo=i==1?visible.min1:visible.min2,hi=i==1?visible.max1:visible.max2;
     double radius=Math.Min(72,Math.Max(20,vec.Length*.44)),start=theta+inherited;
     Func<double,Point> at=t=>new Point(origin.X+radius*Math.Cos(start+t*Math.PI/180),origin.Y+radius*Math.Sin(start+t*Math.PI/180));
     var shape=new StreamGeometry();
     using(var c=shape.Open()){
       c.BeginFigure(origin,true,true);
       int count=Math.Max(1,(int)Math.Ceiling((hi-lo)/4));
       for(int k=0;k<=count;k++)c.LineTo(at(lo+(hi-lo)*k/count),true,false);
     }
     shape.Freeze();g.DrawGeometry(fill,pen,shape);
     inherited=Math.Atan2(vec.Y,vec.X)-theta;
   }
 }
}
