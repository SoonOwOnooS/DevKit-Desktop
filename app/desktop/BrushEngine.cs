using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Web.Script.Serialization;

internal sealed class BrushTip {
 public string name="",group="",kind="round",key="";
 public int diameter=26,hardness=68,density=85,w=0,h=0;
 public double aspect=1,angle=0,spacing=.095;
 public int tw=0,th=0;
 public double minSize=.09,minFlow=.24;
 [ScriptIgnore] public byte[] sample,grain;
 public BrushTip(){}
 internal static byte Noise(int x,int y){
   unchecked{uint v=(uint)(x*73856093^y*19349663);v^=v>>13;v*=1274126177;return (byte)(v>>24);}
 }
 // Prefilter large imported ABR masks once. Pressure changes reuse these
 // levels so thin bristles survive when the pen is smaller than its sample.
 readonly List<byte[]> levels=new List<byte[]>();
 byte[] FilteredSample(int n,out int width,out int height){
   width=w;height=h;int level=0;
   if(levels.Count==0)levels.Add(sample);
   while(Math.Max(width,height)>n*2&&Math.Min(width,height)>1){
     int cols=(width+1)/2,rows=(height+1)/2;
     if(levels.Count==level+1){
       var src=levels[level];var dst=new byte[cols*rows];
       for(int y=0;y<rows;y++)for(int x=0;x<cols;x++){
          int i=y*2*width+x*2,j=i+(y*2+1<height?width:0),k=x*2+1<width?1:0;
          dst[y*cols+x]=(byte)((src[i]+src[j]+src[i+k]+src[j+k]+2)/4);
       }
       levels.Add(dst);
     }
     width=cols;height=rows;level++;
   }
   return levels[level];
 }
 internal byte[] Stamp(int n,int hard){
   var dst=new byte[n*n];
   int cols=0,rows=0;
   var mask=sample==null?null:FilteredSample(n,out cols,out rows);
   double radius=n*.5,edge=Math.Max(1,radius*(1-hard*.01));
   double cos=Math.Cos(angle*Math.PI/180),sin=Math.Sin(angle*Math.PI/180);
   for(int y=0;y<n;y++)for(int x=0;x<n;x++){
     double dx=x+.5-radius,dy=y+.5-radius;
     double a=cos*dx-sin*dy,b=(sin*dx+cos*dy)/aspect;
     double v;
     if(sample!=null){
       double ratio=(double)Math.Max(cols,rows)/n;
       double u=a*ratio+cols*.5-.5,j=b*ratio+rows*.5-.5;
       if(u<-.5||j<-.5||u>cols-.5||j>rows-.5)continue;
       u=Math.Max(0,u);j=Math.Max(0,j);
       int ix=(int)u,iy=(int)j,k=iy*cols+ix,next=ix+1<cols?1:0,down=iy+1<rows?cols:0;
       double fx=u-ix,fy=j-iy;
       v=((mask[k]*(1-fx)+mask[k+next]*fx)*(1-fy)+(mask[k+down]*(1-fx)+mask[k+down+next]*fx)*fy)/255;
       if(hard<100)v*=Math.Min(1,(radius+.45-Math.Max(Math.Abs(a),Math.Abs(b)))/edge);
     }else{
       double ax=Math.Abs(a),ay=Math.Abs(b),dist;
       switch(kind){
         case "square":dist=Math.Max(ax,ay);break;
         case "diamond":dist=ax+ay;break;
         case "flat":dist=Math.Max(ax*1.24,ay);break;
         case "rake":dist=Math.Max(ax,Math.Abs(ay-Math.Min(2,Math.Round(ay/(radius*.375)))*radius*.375)*10);break;
         case "leaf":dist=ay+ax*ax/radius;break;
         case "spark":dist=Math.Sqrt(ax)+Math.Sqrt(ay);dist*=dist;break;
         default:dist=Math.Sqrt(a*a+b*b);break;
       }
       double feather=kind=="rake"?.1:kind=="diamond"?.707:aspect;
       double aa=.5/feather;
       v=(radius+aa-dist)/Math.Max(2*aa,radius*(1-hard*.01)+aa);
       if(n==1)v=1;
       if(v<=0)continue;
       if(v>1)v=1;
       if(kind=="bristle")v*=.22+.78*Noise(9,y*70/n)/255.0;
       if(kind=="mist")v=v*v*(3-2*v);
     }
     if(v>0)dst[y*n+x]=(byte)(255*v+.5);
   }
   return dst;
 }
 internal int Texture(int x,int y){
   if(grain!=null)return grain[(y%th)*tw+x%tw];
   if(kind=="pencil")return 40+(Noise(x,y)*215>>8);
   if(kind=="chalk")return 30+(Noise(x>>1,y>>1)+Noise(x,y))*225/510;
   if(kind=="dots"){
     int j=y&7,i=(x+((y>>3)&1)*4)&7;
     return (i-4)*(i-4)+(j-4)*(j-4)<=6?255:0;
   }
   return 255;
 }
}

// Undo tiles are anchored to the document so extending a cropped layer while
// drawing does not change their coordinates. Only touched blocks are copied.
internal sealed class PaintPatch {
 internal const int Side=64;
 internal readonly int columns;
 internal int layerIndex;
 internal readonly byte[][] saved,pressure;
 internal readonly bool mask;
 internal long bytes;
 internal PaintPatch(int w,int h,bool onMask){
   columns=(w+63)>>6;mask=onMask;
   saved=new byte[columns*((h+63)>>6)][];pressure=new byte[saved.Length][];
 }
 internal void Capture(int id,PaintLayer src){
   var block=saved[id]=new byte[4096*(mask?1:4)];
   pressure[id]=new byte[4096];bytes+=block.Length;
   Copy(id,src,block,false,null);
 }
 void Copy(int id,PaintLayer l,byte[] data,bool write,byte[] swap){
   int left=id%columns*64,top=id/columns*64;
   int x=Math.Max(left,l.x),end=Math.Min(left+64,l.x+l.w);
   int channels=mask?1:4,count=(end-x)*channels;
   if(count<=0)return;
   var src=mask?l.mask:l.pixels;
   for(int y=Math.Max(top,l.y);y<Math.Min(top+64,l.y+l.h);y++){
     int a=((y-l.y)*l.w+x-l.x)*channels,b=((y-top)*64+x-left)*channels;
     if(!write)Buffer.BlockCopy(src,a,data,b,count);
     else{
       if(swap!=null)Buffer.BlockCopy(src,a,swap,0,count);
       Buffer.BlockCopy(data,b,src,a,count);
       if(swap!=null)Buffer.BlockCopy(swap,0,data,b,count);
     }
   }
 }
 internal void Restore(PaintLayer layer,bool exchange){
   var tmp=exchange?new byte[256]:null;
   for(int i=0;i<saved.Length;i++)if(saved[i]!=null)Copy(i,layer,saved[i],true,tmp);
 }
}

internal sealed partial class PaintPage {
 BrushTip brush=new BrushTip(),cachedTip;
 int cachedHard;
 readonly Dictionary<int,byte[]> stamps=new Dictionary<int,byte[]>();
 PaintPatch stroke;
 bool maskMode;
 byte[] display;
 double carry;
 byte[] Stamp(BrushTip tip,int width,int hardness){
   if(tip!=cachedTip||hardness!=cachedHard){stamps.Clear();cachedTip=tip;cachedHard=hardness;}
   byte[] pixels;
   if(!stamps.TryGetValue(width,out pixels))stamps[width]=pixels=tip.Stamp(width,hardness);
   return pixels;
 }
 void BeginInk(){
   stroke=new PaintPatch(doc.width,doc.height,maskMode){layerIndex=index};
   past[past.Count-1].patch=stroke;
   carry=0;replaceKey=ColorKey(origin,(int)start.X,(int)start.Y,false);threshold=(int)tolerance.Value;wetR=ink.R;wetG=ink.G;wetB=ink.B;
   if(active==Tool.Clone&&sampleImage==null)cloneOrigin=origin.Region(origin.x,origin.y,origin.w,origin.h);
 }
 PaintLayer cloneOrigin;
 int replaceKey,threshold;
 double wetR,wetG,wetB;
 static readonly BrushTip crisp=new BrushTip();
 // Read from the original stroke state even when neighbouring samples overlap.
 int OriginalPixel(int x,int y){
   var l=origin;int k=l.At(x,y);
   if(k<0||x<0||y<0||x>=doc.width||y>=doc.height)return 0;
   var p=stroke.saved[(y>>6)*stroke.columns+(x>>6)];
   if(p==null||l.pixels!=Layer.pixels)p=l.pixels;
   else k=(((y&63)<<6)+(x&63))*4;
   return p[k]|p[k+1]<<8|p[k+2]<<16|p[k+3]<<24;
 }
 static int Limit(int n){return n<0?0:n>255?255:n;}
 void EndInk(){
   if(stroke==null)return;
   Array.Clear(stroke.pressure,0,stroke.pressure.Length);stroke=null;cloneOrigin=null;
   if(maskMode)UpdateMaskThumb(index);
 }
 void EnsureSurface(Point dest,double pad){
   var l=Layer;
   int x=(int)Clamp(Math.Floor((Math.Min(last.X,dest.X)-pad)/128)*128,0,doc.width);
   int y=(int)Clamp(Math.Floor((Math.Min(last.Y,dest.Y)-pad)/128)*128,0,doc.height);
   int endX=(int)Clamp(Math.Ceiling((Math.Max(last.X,dest.X)+pad)/128)*128,0,doc.width);
   int endY=(int)Clamp(Math.Ceiling((Math.Max(last.Y,dest.Y)+pad)/128)*128,0,doc.height);
   if(active==Tool.Erase||maskMode||alphaLock.IsChecked==true){
     x=l.x;y=l.y;endX=x+l.w;endY=y+l.h;
   }else if(l.w!=1||l.h!=1||l.pixels[3]!=0||l.mask!=null){
     x=Math.Min(x,l.x);y=Math.Min(y,l.y);endX=Math.Max(endX,l.x+l.w);endY=Math.Max(endY,l.y+l.h);
   }
   bool grow=x!=l.x||y!=l.y||endX!=x+l.w||endY!=y+l.h;
   if(!grow&&surface!=null)return;
   if(grow){
     var expanded=l.Region(x,y,endX-x,endY-y);
     if(l.pixels==origin.pixels){
       stroke.Restore(origin,false);
       past[past.Count-1].patch=null;
     }
     doc.layers[index]=l=expanded;planesShown[index]=l.pixels;
   }
   var image=images[index];
   surface=grow?null:image.Source as WriteableBitmap;
   if(l.mask!=null)display=l.Display();
   if(surface!=null)return;
   surface=new WriteableBitmap(l.w,l.h,96,96,PixelFormats.Bgra32,null);
   image.Width=l.w;image.Height=l.h;Canvas.SetLeft(image,l.x);Canvas.SetTop(image,l.y);
   surface.WritePixels(new Int32Rect(0,0,l.w,l.h),display??l.pixels,l.w*4,0);
   thumbs[index].Source=image.Source=surface;
 }
 void PaintSegment(Point dest,double force){
   var delta=dest-last;
   double diameter=size.Value,opacity=flow.Value*.01,dist=delta.Length;
   bool first=surface==null,locked=alphaLock.IsChecked==true&&!maskMode;
   EnsureSurface(dest,diameter*.5+2);
   var l=Layer;var a=l.pixels;var mask=l.mask;var tip=active==Tool.Pencil?crisp:brush;
   int hardness=active==Tool.Pencil?100:(int)hard.Value,left=doc.width,top=doc.height,right=0,bottom=0;
   int cloneX=(int)Math.Round(cloneDelta.X),cloneY=(int)Math.Round(cloneDelta.Y);
   byte red=ink.R,green=ink.G,blue=ink.B;
   int gray=(red*54+green*183+blue*19+128)>>8;
   bool textured=tip.grain!=null||tip.kind=="pencil"||tip.kind=="chalk"||tip.kind=="dots";
   bool spaced=tip.spacing>.12;
   double spacing=Math.Max(.7,diameter*tip.spacing*(tip.minSize+(1-tip.minSize)*Math.Min(lastPressure,force)));
   int steps=first?1:spaced?(int)((carry+dist)/spacing):Math.Max(1,(int)Math.Ceiling(dist/spacing));
   steps=Math.Min(steps,8192);
   double offset=carry;int fromX=(int)Math.Round(delta.X/Math.Max(steps,1)),fromY=(int)Math.Round(delta.Y/Math.Max(steps,1));
   if(spaced&&!first)carry=(carry+dist)%spacing;
   for(int s=1;s<=steps;s++){
     double f=spaced&&!first&&dist>0?Clamp((spacing*s-offset)/dist,0,1):(double)s/steps;
     double t=lastPressure+(force-lastPressure)*f;
     int n=Math.Max(1,(int)(diameter*(tip.minSize+(1-tip.minSize)*t)+.5));
     int ox=(int)Math.Floor(last.X+delta.X*f-n*.5+.5),oy=(int)Math.Floor(last.Y+delta.Y*f-n*.5+.5);
     int x1=Math.Max(Math.Max(0,l.x),ox),x2=Math.Min(Math.Min(doc.width,l.x+l.w),ox+n);
     int y1=Math.Max(Math.Max(0,l.y),oy),y2=Math.Min(Math.Min(doc.height,l.y+l.h),oy+n);
     if(x2<=x1||y2<=y1)continue;
     var stamp=Stamp(tip,n,hardness);int scale=(int)(opacity*(tip.minFlow+(1-tip.minFlow)*t)*256+.5);
     if(active==Tool.Mixer){
       int point=l.At(ox+n/2,oy+n/2);
       if(point>=0){
         double wet=.28*a[point+3]/255.0;
         wetR+=wet*(a[point+2]-wetR);wetG+=wet*(a[point+1]-wetG);wetB+=wet*(a[point]-wetB);
       }
       red=Byte(wetR*.8+ink.R*.2);green=Byte(wetG*.8+ink.G*.2);blue=Byte(wetB*.8+ink.B*.2);
     }
     left=Math.Min(left,x1);right=Math.Max(right,x2);top=Math.Min(top,y1);bottom=Math.Max(bottom,y2);
     for(int y=y1;y<y2;y++){
       int row=(y-l.y)*l.w-l.x,si=(y-oy)*n-ox;
       for(int begin=x1,end;begin<x2;begin=end){
         end=Math.Min(x2,(begin|63)+1);
         int tile=(y>>6)*stroke.columns+(begin>>6);
         if(stroke.saved[tile]==null)stroke.Capture(tile,l);
         var before=stroke.saved[tile];var cover=stroke.pressure[tile];
         int b=(y&63)*64+(begin&63);
         for(int x=begin;x<end;x++,b++){
           int q=(stamp[si+x]*scale+128)>>8;
           if(active==Tool.Pencil)q=stamp[si+x]>=128?(int)(opacity*255+.5):0;
           if(q<=cover[b]&&active!=Tool.Smudge||q==0||selection!=null&&selection[y*doc.width+x]==0)continue;
           if(textured){q=q*tip.Texture(x,y)/255;if(q<=cover[b])continue;}
           int id=row+x,k=id*4,orig=b*4;
           if(maskMode){
             int target=active==Tool.Erase?0:gray;
             mask[id]=(byte)((target*q+before[b]*(255-q)+127)/255);
           }else if(active==Tool.Erase){
             if(locked)continue;
             a[k+3]=(byte)((before[orig+3]*(255-q)+127)/255);
           }else{
             int alpha=before[orig+3],amount=q;
             int r=red,g=green,bl=blue;
             bool protect=locked;
             if(active==Tool.Replace){
               if(alpha==0||!Similar(replaceKey,ColorKey(l,x,y,false),threshold))continue;
               int shift=((before[orig+2]-r)*54+(before[orig+1]-g)*183+(before[orig]-bl)*19)>>8;
               r=Limit(r+shift);g=Limit(g+shift);bl=Limit(bl+shift);protect=true;
             }else if(active==Tool.Blur){
               int step=Math.Max(1,n/24),sr=0,sg=0,sb=0,sum=0;
               for(int yy=-step;yy<=step;yy+=step)for(int xx=-step;xx<=step;xx+=step){
                 int c=OriginalPixel(x+xx,y+yy),weight=(xx==0?2:1)*(yy==0?2:1);
                 int t0=(c>>24&255)*weight;sum+=t0;sr+=(c>>16&255)*t0;sg+=(c>>8&255)*t0;sb+=(c&255)*t0;
               }
               if(sum==0)continue;
               r=sr/sum;g=sg/sum;bl=sb/sum;protect=true;
             }else if(active==Tool.Smudge){
               if(fromX==0&&fromY==0)continue;
               int z=l.At(x-fromX,y-fromY);
               if(z<0||a[z+3]==0)continue;
               r=a[z+2];g=a[z+1];bl=a[z];amount=amount*a[z+3]/255;
               if(amount==0)continue;
             }else if(active==Tool.Clone){
               var src=sampleImage??cloneOrigin;
               int j=src.At(x+cloneX,y+cloneY);if(j<0)continue;
               bl=src.pixels[j];g=src.pixels[j+1];r=src.pixels[j+2];amount=amount*src.Alpha(j)/255;
               if(amount==0)continue;
             }
             if(protect&&alpha==0)continue;
             int den=protect?65025:amount*255+alpha*(255-amount);
             if(alpha==0||amount==255){a[k]=(byte)bl;a[k+1]=(byte)g;a[k+2]=(byte)r;}
             else{
               int mix=amount*255,other=den-mix,round=den>>1;
               a[k]=(byte)((bl*mix+before[orig]*other+round)/den);
               a[k+1]=(byte)((g*mix+before[orig+1]*other+round)/den);
               a[k+2]=(byte)((r*mix+before[orig+2]*other+round)/den);
             }
             if(!protect)a[k+3]=(byte)((den+127)/255);
           }
           if(display!=null){
             display[k]=a[k];display[k+1]=a[k+1];display[k+2]=a[k+2];display[k+3]=l.Alpha(k);
           }
           cover[b]=(byte)q;
         }
       }
     }
   }
   if(right>left&&bottom>top)surface.WritePixels(new Int32Rect(left-l.x,top-l.y,right-left,bottom-top),display??a,l.w*4,l.At(left,top));
 }
}
