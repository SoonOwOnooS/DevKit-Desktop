using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;

internal sealed partial class PaintPage {
 readonly Slider tolerance=Range(0,255,24);
 readonly TextBlock applyCrop=Label("裁剪范围",12,true);
 readonly System.Windows.Shapes.Path boundary=new System.Windows.Shapes.Path{Stroke=Brushes.White,StrokeDashArray=new DoubleCollection{4,3},IsHitTestVisible=false};
 readonly System.Windows.Shapes.Path edgeLine=new System.Windows.Shapes.Path{Stroke=Brushes.Black,IsHitTestVisible=false};
 FrameworkElement cropActions,thresholdRow;
 bool cropPending;
 void EditOverlays(StackPanel settings){
   paper.Children.Add(edgeLine);paper.Children.Add(boundary);
   var row=Row();row.Children.Add(applyCrop);row.Children.Add(Cmd("裁剪",Crop,"Enter 应用裁剪",true));row.Children.Add(Cmd("取消",Deselect));
   cropActions=new Border{Child=row,Padding=new Thickness(10,4,5,4),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,14),Background=Theme.Ink("#FCFFFDFB"),Visibility=Visibility.Collapsed};
   view.Children.Add(cropActions);
   thresholdRow=Field("容差",tolerance,"");settings.Children.Add(thresholdRow);
 }
 void Crop(){
   if(!cropPending)return;
   var box=selectedBounds;BeginEdit();doc.width=box.Width;doc.height=box.Height;
   for(int i=0;i<doc.layers.Count;i++){
     var layer=doc.layers[i];
     int left=Math.Max(layer.x,box.X),top=Math.Max(layer.y,box.Y);
     int right=Math.Min(layer.x+layer.w,box.X+box.Width),bottom=Math.Min(layer.y+layer.h,box.Y+box.Height);
     if(left>=right||top>=bottom){var empty=layer.Copy();empty.x=empty.y=0;empty.w=empty.h=1;empty.pixels=new byte[4];empty.mask=null;doc.layers[i]=empty;}
     else{
       var cropped=layer.Region(left,top,right-left,bottom-top);
       cropped.x-=box.X;cropped.y-=box.Y;doc.layers[i]=cropped;
     }
   }
   Deselect();sample=null;sampleImage=null;Rebuild();Fit();
 }
 static int ColorKey(PaintLayer l,int x,int y,bool onMask){
   int k=l.At(x,y);
   if(onMask)return k<0?-1:l.mask[k>>2];
   if(k<0||l.Alpha(k)==0)return 0;
   var a=l.pixels;
   return (l.Alpha(k)<<24)|(a[k+2]<<16)|(a[k+1]<<8)|a[k];
 }
 static bool Similar(int a,int b,int amount){
   if(a==b)return true;
   if((a>>24==0)!=(b>>24==0))return false;
   return Math.Abs((a&255)-(b&255))<=amount&&Math.Abs(((a>>8)&255)-((b>>8)&255))<=amount&&
    Math.Abs(((a>>16)&255)-((b>>16)&255))<=amount&&Math.Abs((a>>24&255)-(b>>24&255))<=amount;
 }
 // Flood horizontal spans. This also handles holes, islands and transparent edges.
 void Flood(int x,int y,bool bucket){
   if(!CanPaint()||bucket&&!Allowed(x,y))return;
   int w=doc.width,h=doc.height,delta=(int)tolerance.Value;var l=Layer;bool edit=maskMode;
   int key=ColorKey(l,x,y,edit);
   var pixels=new byte[w*h];var spans=new Stack<int>();spans.Push(y*w+x);
   int left=w,right=0,top=h,bottom=0,total=0;
   Func<int,int,bool> match=(u,v)=>pixels[v*w+u]==0&&(!bucket||Allowed(u,v))&&Similar(key,ColorKey(l,u,v,edit),delta);
   while(spans.Count!=0){
     int p=spans.Pop(),row=p/w,u=p%w;
     if(!match(u,row))continue;
     while(u>0&&match(u-1,row))u--;
     left=Math.Min(left,u);top=Math.Min(top,row);bottom=Math.Max(bottom,row+1);
     bool up=false,down=false;
     for(;u<w&&match(u,row);u++){
       int j=row*w+u;pixels[j]=1;total++;
       bool a=row>0&&match(u,row-1),b=row<h-1&&match(u,row+1);
       if(a&&!up)spans.Push(j-w);if(b&&!down)spans.Push(j+w);
       up=a;down=b;
     }
     right=Math.Max(right,u);
   }
   if(total==0)return;
   var area=new Int32Rect(left,top,right-left,bottom-top);
   if(bucket){
     var old=selection;var original=selectedBounds;
     selection=pixels;selectedBounds=area;
     try{ColorArea(false);}finally{selection=old;selectedBounds=original;}
     return;
   }
   Deselect();selection=pixels;selectedBounds=area;
   var geo=new StreamGeometry();
   using(var c=geo.Open()){
     int count=0;
     for(int row=top;row<bottom&&count<70000;row++){
       for(int col=left;col<right;){
         if(pixels[row*w+col]==0){col++;continue;}
         int from=col;while(col<right&&pixels[row*w+col]!=0)col++;
         c.BeginFigure(new Point(from,row),false,false);c.LineTo(new Point(from,row+1),true,false);
         c.BeginFigure(new Point(col,row),false,false);c.LineTo(new Point(col,row+1),true,false);
         for(int side=0;side<=1;side++){
           int yy=row+side,neighbor=row+side*2-1,begin=-1;
           for(int a=from;a<=col;a++){
             bool visible=a<col&&(neighbor<0||neighbor>=h||pixels[neighbor*w+a]==0);
             if(visible&&begin<0)begin=a;
             if(!visible&&begin>=0){c.BeginFigure(new Point(begin,yy),false,false);c.LineTo(new Point(a,yy),true,false);begin=-1;}
           }
         }
         count++;
       }
     }
   }
   geo.Freeze();boundary.Data=edgeLine.Data=geo;
   Say("魔棒选中 "+total.ToString("N0")+" 像素");
 }
}
