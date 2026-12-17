using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

internal sealed partial class PaintPage {
 enum Tool{Brush,Erase,Clone,Picker,Rect,Lasso,Fill,Move,Pan,Wand,Crop,Zoom,Pencil,Replace,Mixer,Blur,Smudge}
 Tool tool,active;
 bool drag;
 Point start,last,lastScreen;
 Point? sample;
 PaintLayer sampleImage;
 Vector cloneDelta;
 double lastPressure;
 readonly Polyline outline=new Polyline{IsHitTestVisible=false,Stroke=Brushes.White,StrokeDashArray=new DoubleCollection{5,4}};
 readonly Polyline shadow=new Polyline{IsHitTestVisible=false,Stroke=Brushes.Black};
 readonly Path ring=new Path{Stroke=Brushes.White,StrokeThickness=1,IsHitTestVisible=false,Visibility=Visibility.Hidden};
 readonly Path rim=new Path{Stroke=Brushes.Black,StrokeThickness=2.5,IsHitTestVisible=false,Visibility=Visibility.Hidden,Opacity=.55};
 byte[] selection;
 Int32Rect selectedBounds;
 Image floating;
 PaintLayer cut,piece;
 PaintLayer origin;
 WriteableBitmap surface;
 static double Clamp(double x,double min,double max){return Math.Min(max,Math.Max(min,x));}
 static byte Byte(double v){return (byte)Clamp(Math.Round(v),0,255);}
 void InitCanvas(){
   var checks=new DrawingGroup();
   using(var d=checks.Open()){
     d.DrawRectangle(Theme.Ink("#DDD8D7"),null,new Rect(0,0,24,24));
     var white=Theme.Ink("#F6F3F1");d.DrawRectangle(white,null,new Rect(0,0,12,12));d.DrawRectangle(white,null,new Rect(12,12,12,12));
   }
   paper.UseLayoutRounding=planes.UseLayoutRounding=false;
   paper.SnapsToDevicePixels=planes.SnapsToDevicePixels=false;
   paper.Background=new DrawingBrush(checks){Viewport=new Rect(0,0,24,24),ViewportUnits=BrushMappingMode.Absolute,TileMode=TileMode.Tile};
   paper.HorizontalAlignment=HorizontalAlignment.Left;paper.VerticalAlignment=VerticalAlignment.Top;
   paper.RenderTransform=camera;view.Children.Add(paper);paper.Children.Add(planes);
   paper.Children.Add(shadow);paper.Children.Add(outline);
   view.Children.Add(rim);view.Children.Add(ring);
   view.SizeChanged+=(s,e)=>{if(fit)Fit();};
   view.MouseWheel+=(s,e)=>{
     if(!drag)Zoom(e.GetPosition(view),e.Delta>0?1.18:1/1.18);e.Handled=true;
   };
   WireInput();
 }
 double Force(StylusPoint p){return pressure.IsChecked==true?Clamp(p.PressureFactor,.025,1):1;}
 void Position(double scale,double x,double y){
   camera.Matrix=new Matrix(scale,0,0,scale,x,y);
   var checks=(DrawingBrush)paper.Background;
   if(!checks.IsFrozen)checks.Viewport=new Rect(0,0,16/scale,16/scale);
   shadow.StrokeThickness=edgeLine.StrokeThickness=2/scale;outline.StrokeThickness=boundary.StrokeThickness=1/scale;
   RefreshSampling();
   scaleLabel.Text=(scale*100).ToString("0.#")+"%";
 }
 void Center(double scale){
   fit=false;Position(scale,(view.ActualWidth-doc.width*scale)/2,(view.ActualHeight-doc.height*scale)/2);
 }
 void Fit(){
   Center(Clamp(Math.Min((view.ActualWidth-44)/doc.width,(view.ActualHeight-44)/doc.height),.01,48));fit=true;
 }
 Point Pixel(Point screen){var m=camera.Matrix;m.Invert();return m.Transform(screen);}
 void Zoom(Point screen,double factor){
   var p=Pixel(screen);double z=Clamp(camera.Matrix.M11*factor,.01,48);
   fit=false;Position(z,screen.X-p.X*z,screen.Y-p.Y*z);
 }
 void Choose(Tool value){
   if(drag)return;if(cropPending&&value!=Tool.Crop)Deselect();tool=value;
   for(int i=0;i<tools.Count;i++){
     var b=tools[i];bool on=i==(int)value;
     b.Background=on?(Brush)Theme.Fade("#4D3046","#903F55",5):Brushes.Transparent;
     toolNames[i].Foreground=symbols[i].Stroke=Theme.Ink(on?"#FFFAF2":"#643B4D");
   }
   thresholdRow.Visibility=value==Tool.Wand||value==Tool.Fill||value==Tool.Replace?Visibility.Visible:Visibility.Collapsed;
   view.Cursor=value==Tool.Pan?Cursors.Hand:value==Tool.Move?Cursors.SizeAll:Cursors.Cross;
   Say(tools[(int)value].ToolTip.ToString());
 }
 bool CanPaint(){
   if(Layer.visible)return true;
   Say("此层已隐藏，双击图层名称可显示");return false;
 }
 bool Allowed(int x,int y){return x>=0&&x<doc.width&&y>=0&&y<doc.height&&(selection==null||selection[y*doc.width+x]!=0);}
 void Deselect(){cropPending=false;cropActions.Visibility=Visibility.Collapsed;edgeLine.Data=boundary.Data=null;selection=null;outline.Points=new PointCollection();shadow.Points=outline.Points;}
 void SelectAll(){
   Deselect();
   outline.Points.Add(new Point(0,0));outline.Points.Add(new Point(doc.width,0));outline.Points.Add(new Point(doc.width,doc.height));outline.Points.Add(new Point(0,doc.height));Seal();
 }
 void Trace(Point p){
   var pts=outline.Points;
   if(active==Tool.Rect||active==Tool.Crop){
     pts.Clear();pts.Add(start);pts.Add(new Point(p.X,start.Y));pts.Add(p);pts.Add(new Point(start.X,p.Y));pts.Add(start);
   }else if(pts.Count==0||(p-pts[pts.Count-1]).Length*camera.Matrix.M11>=1.5)pts.Add(p);
 }
 void Seal(){
   var pts=outline.Points;
   if(pts.Count<3){Deselect();return;}
   if(pts[0]!=pts[pts.Count-1])pts.Add(pts[0]);
   var geo=new StreamGeometry();
   using(var c=geo.Open()){c.BeginFigure(pts[0],true,true);for(int j=1;j<pts.Count;j++)c.LineTo(pts[j],true,false);}
   var v=new DrawingVisual();
   using(var c=v.RenderOpen())c.DrawGeometry(Brushes.White,null,geo);
   var img=new RenderTargetBitmap(doc.width,doc.height,96,96,PixelFormats.Pbgra32);img.Render(v);
   var mask=new byte[doc.width*doc.height];
   int left=doc.width,top=doc.height,right=0,bottom=0;
   var scan=new byte[doc.width*4];long n=0;
   for(int y=0;y<doc.height;y++){
     img.CopyPixels(new Int32Rect(0,y,doc.width,1),scan,scan.Length,0);
     for(int x=0;x<doc.width;x++)if(scan[4*x+3]>=128){
       mask[y*doc.width+x]=1;n++;
       left=Math.Min(left,x);right=Math.Max(right,x+1);top=Math.Min(top,y);bottom=y+1;
     }
   }
   if(n==0){Deselect();return;}
   selectedBounds=new Int32Rect(left,top,right-left,bottom-top);
   selection=mask;
   if(active==Tool.Crop){
     cropPending=true;cropActions.Visibility=Visibility.Visible;applyCrop.Text=selectedBounds.Width+" × "+selectedBounds.Height+"   ";return;
   }
   Say("已选 "+n.ToString("N0")+" 像素  ·  Ctrl + J 复制到新层");
 }
 void PickLayer(int x,int y){
   for(int i=doc.layers.Count-1;i>=0;i--){
     var l=doc.layers[i];int k=l.At(x,y);
     if(k>=0&&l.visible&&l.opacity*l.Alpha(k)>5){SelectLayer(i);return;}
   }
   Say("此处没有可见像素");
 }
 void Pick(Point p){
   int x=(int)p.X,y=(int)p.Y;double a=0,r=0,g=0,b=0;
   foreach(var l in doc.layers){
     int k=l.At(x,y);if(!l.visible||k<0)continue;
     double t=l.Alpha(k)*l.opacity/255;
     r=r*(1-t)+l.pixels[k+2]*t;g=g*(1-t)+l.pixels[k+1]*t;b=b*(1-t)+l.pixels[k]*t;a=a*(1-t)+t;
   }
   if(a>0)SetInk(Color.FromRgb(Byte(r/a),Byte(g/a),Byte(b/a)));
 }
 static PaintLayer Include(PaintLayer src,Int32Rect area){
   if(src.w==1&&src.h==1&&src.pixels[3]==0)return src.Region(area.X,area.Y,area.Width,area.Height);
   int x=Math.Min(src.x,area.X),y=Math.Min(src.y,area.Y);
   return src.Region(x,y,Math.Max(src.x+src.w,area.X+area.Width)-x,Math.Max(src.y+src.h,area.Y+area.Height)-y);
 }
 void ColorArea(bool clear){
   if(!CanPaint())return;
   if(clear&&selection==null){Say("请先用选框或套索选中像素，Ctrl + A 全选");return;}
   if(maskMode){PaintMaskArea(clear);return;}
   var box=selection==null?new Int32Rect(0,0,doc.width,doc.height):selectedBounds;
   var l=clear?Layer.Region(Layer.x,Layer.y,Layer.w,Layer.h):Include(Layer,box);
   double amount=flow.Value/100;bool locked=alphaLock.IsChecked==true;
   for(int y=box.Y;y<box.Y+box.Height;y++)for(int x=box.X;x<box.X+box.Width;x++){
     if(!Allowed(x,y))continue;
     int k=l.At(x,y);if(k<0)continue;
     if(clear)l.pixels[k+3]=0;
     else Blend(l.pixels,k,ink.B,ink.G,ink.R,amount,locked);
   }
   BeginEdit();doc.layers[index]=l;ShowLayer(index);
 }
 static void Blend(byte[] a,int k,byte b,byte g,byte r,double amount,bool locked){
   double alpha=a[k+3]/255.0;
   if(locked&&alpha==0||amount<=0)return;
   double next=amount+alpha*(1-amount),t=locked?amount:amount/next;
   a[k]=Byte(a[k]+(b-a[k])*t);a[k+1]=Byte(a[k+1]+(g-a[k+1])*t);a[k+2]=Byte(a[k+2]+(r-a[k+2])*t);
   if(!locked)a[k+3]=Byte(255*next);
 }
 void Sample(Point at,bool merged){
   sample=at;sampleImage=null;
   if(merged){
     sampleImage=new PaintLayer("可见图层",doc.width,doc.height);
     new FormatConvertedBitmap(doc.Composite(),PixelFormats.Bgra32,null,0).CopyPixels(sampleImage.pixels,doc.width*4,0);
   }
   Say(merged?"已取样可见画面，可以在空白层仿制":"已取样本层，下一笔从这个位置复制");
 }
 void BeginStroke(Point screen,double force,bool pan,bool inverted){
   if(Busy||drag||sizing||sheet!=null)return;
   view.Focus();
   active=pan||Keyboard.IsKeyDown(Key.Space)?Tool.Pan:inverted?Tool.Erase:tool;
   bool alt=(Keyboard.Modifiers&ModifierKeys.Alt)!=0;
   lastScreen=screen;start=last=Pixel(screen);lastPressure=force;
   if(active!=Tool.Pan&&(start.X<0||start.Y<0||start.X>=doc.width||start.Y>=doc.height))return;
   if(!pan&&(Keyboard.Modifiers&ModifierKeys.Control)!=0){
     PickLayer((int)start.X,(int)start.Y);return;
   }
   if(active==Tool.Zoom){Zoom(screen,alt?.666666667:1.5);return;}
   if(alt&&active==Tool.Clone){Sample(start,(Keyboard.Modifiers&ModifierKeys.Shift)!=0);return;}
   if(active==Tool.Picker||alt&&!pan){Pick(start);return;}
   if(active==Tool.Fill||active==Tool.Wand){
     if(active==Tool.Fill&&Keyboard.Modifiers==ModifierKeys.Shift)ColorArea(false);
     else Flood((int)start.X,(int)start.Y,active==Tool.Fill);
     return;
   }
   if(active==Tool.Pan){drag=true;return;}
   if(active==Tool.Rect||active==Tool.Lasso||active==Tool.Crop){Deselect();Trace(start);drag=true;return;}
   if(!CanPaint())return;
   if(maskMode&&(active==Tool.Move&&selection!=null||active==Tool.Clone||active>=Tool.Replace)){Say("请点击图层缩略图，返回像素编辑");return;}
   if(active==Tool.Clone){
     if(sample==null){Say("先按住 Alt 点击本层取样");return;}
     cloneDelta=sample.Value-start;
   }
   ring.Visibility=rim.Visibility=Visibility.Hidden;
   origin=Layer;
   BeginEdit();drag=true;
   if(active==Tool.Move){
     if(selection!=null)LiftSelection();
     return;
   }
   BeginInk();
   PaintSegment(start,force);
 }
 void Travel(Point screen,double force){
   var p=Pixel(screen);
   if(!drag){
     if(tool==Tool.Brush||tool==Tool.Erase||tool==Tool.Clone||tool>=Tool.Pencil)ShowCursor(screen);
     else ring.Visibility=rim.Visibility=Visibility.Hidden;
     return;
   }
   if(active==Tool.Pan){
     var m=camera.Matrix;var d=screen-lastScreen;
     Position(m.M11,m.OffsetX+d.X,m.OffsetY+d.Y);lastScreen=screen;fit=false;
   }else if(active==Tool.Rect||active==Tool.Lasso||active==Tool.Crop)Trace(p);
   else if(active==Tool.Move){
     var d=p-start;
     if(selection==null){
       Layer.x=(int)Clamp(origin.x+Math.Round(d.X),1-Layer.w,doc.width-1);
       Layer.y=(int)Clamp(origin.y+Math.Round(d.Y),1-Layer.h,doc.height-1);
       Canvas.SetLeft(images[index],Layer.x);Canvas.SetTop(images[index],Layer.y);
     }else{
       edgeLine.RenderTransform=boundary.RenderTransform=floating.RenderTransform=outline.RenderTransform=shadow.RenderTransform=new TranslateTransform(Math.Round(d.X),Math.Round(d.Y));
     }
   }else PaintSegment(p,force);
   last=p;lastPressure=force;
 }
 void LiftSelection(){
   var b=selectedBounds;
   piece=origin.Region(b.X,b.Y,b.Width,b.Height);
   cut=origin.Region(origin.x,origin.y,origin.w,origin.h);
   for(int j=0;j<b.Height;j++)for(int i=0;i<b.Width;i++){
     int x=b.X+i,y=b.Y+j,k=cut.At(x,y);
     if(!Allowed(x,y))piece.pixels[4*(j*b.Width+i)+3]=0;
     else if(k>=0)cut.pixels[k+3]=0;
   }
   images[index].Source=cut.Image();
   floating=new Image{Source=piece.Image(),Width=b.Width,Height=b.Height,Opacity=origin.opacity,IsHitTestVisible=false};
   Canvas.SetLeft(floating,b.X);Canvas.SetTop(floating,b.Y);planes.Children.Insert(index+1,floating);
 }
 void DropSelection(){
   var d=last-start;int dx=(int)Math.Round(d.X),dy=(int)Math.Round(d.Y);
   if(dx==0&&dy==0){ShowLayer(index);return;}
   int left=Math.Max(0,piece.x+dx),top=Math.Max(0,piece.y+dy);
   int right=Math.Min(doc.width,piece.x+piece.w+dx),bottom=Math.Min(doc.height,piece.y+piece.h+dy);
   if(right<=left||bottom<=top){ShowLayer(index);Say("移出画布，已取消");return;}
   var moved=Include(cut,new Int32Rect(left,top,right-left,bottom-top));var a=piece.pixels;
   for(int y=top;y<bottom;y++)for(int x=left;x<right;x++){
     int src=piece.At(x-dx,y-dy);
     if(a[src+3]!=0)Blend(moved.pixels,moved.At(x,y),a[src],a[src+1],a[src+2],a[src+3]/255.0,false);
   }
   doc.layers[index]=moved;ShowLayer(index);Deselect();
 }
 void RemoveFloating(){
   if(floating==null)return;planes.Children.Remove(floating);
   floating=null;cut=piece=null;edgeLine.RenderTransform=boundary.RenderTransform=outline.RenderTransform=shadow.RenderTransform=Transform.Identity;
 }
 void FinishStroke(){
   if(!drag)return;drag=false;
   if(active==Tool.Rect||active==Tool.Lasso||active==Tool.Crop)Seal();
   else if(floating!=null){DropSelection();RemoveFloating();}
   EndInk();origin=null;display=null;surface=null;
 }
 bool CancelGesture(){
   if(sizing){EndBrushSize(true);EndInput();return true;}
   if(cancelSheet!=null){cancelSheet();return true;}
   if(drag){
     bool changed=origin!=null;drag=false;EndInput();view.ReleaseMouseCapture();view.ReleaseStylusCapture();
     EndInk();origin=null;display=null;surface=null;
     RemoveFloating();
     if(changed){History(false);future.Clear();RefreshState();}
     else Deselect();
     return true;
   }
   if(selection!=null){Deselect();return true;}
   return false;
 }
 internal bool KeyDownForCanvas(KeyEventArgs e){
   var k=e.Key;
   if(Busy)return true;
   if(k==Key.Escape)return CancelGesture();
   if(sheet!=null||Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase)return false;
   if(drag)return true;
   if(DockKey(k,e.IsRepeat,Keyboard.Modifiers))return true;
   if((Keyboard.Modifiers&ModifierKeys.Control)!=0){
     bool shift=(Keyboard.Modifiers&ModifierKeys.Shift)!=0;
     switch(k){
       case Key.S:Save(!shift);break;
       case Key.N:if(shift)NewLayer(false);else New();break;
       case Key.O:Open();break;
       case Key.A:SelectAll();break;
       case Key.D:Deselect();break;
       case Key.Z:History(shift);break;
       case Key.Y:History(true);break;
       case Key.J:NewLayer(true);break;
       case Key.U:Adjust();break;
       case Key.D0:Fit();break;
       case Key.D1:Center(1);break;
       default:return false;
     }
     return true;
   }
   if(Keyboard.Modifiers!=ModifierKeys.None)return false;
   if(k==Key.F6){BrushPanel(null);return true;}
   if(k==Key.F7){PickColor();return true;}
   if(cropPending&&k==Key.Enter){Crop();return true;}
   int key=Array.IndexOf(new[]{Key.B,Key.E,Key.S,Key.I,Key.M,Key.L,Key.G,Key.V,Key.H,Key.W,Key.C,Key.Z,Key.P,Key.R,Key.N,Key.U,Key.F},k);
   if(key>=0){Choose((Tool)key);return true;}
   if(k==Key.X){var c=ink;SetInk(secondary);secondary=c;return true;}
   if(k==Key.D){secondary=Colors.White;SetInk(Colors.Black);return true;}
   if(k==Key.Delete){ColorArea(true);return true;}
   if(k==Key.OemOpenBrackets||k==Key.OemCloseBrackets){size.Value+=k==Key.OemOpenBrackets?-2:2;return true;}
   return k==Key.Space;
 }
}
