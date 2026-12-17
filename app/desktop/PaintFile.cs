using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Pixel planes are cropped, straight-alpha BGRA. History entries share the
// untouched planes, including the remaining layers of a large character PSD.
internal sealed class PaintLayer {
 public string name;
 public int ownerId=-1;
 internal object identity=new object();
 public string[] groups;
 public int x,y,w,h;
 public double opacity=1;
 public bool visible=true;
 [ScriptIgnore] public byte[] pixels,mask;
 public bool hasMask{get{return mask!=null;}set{if(value)mask=new byte[0];}}
 public bool maskOff{get;set;}
 internal byte Alpha(int k){return mask==null||maskOff?pixels[k+3]:(byte)((pixels[k+3]*mask[k>>2]+127)/255);}
 internal byte[] Display(){
   if(mask==null||maskOff)return pixels;
   var shown=(byte[])pixels.Clone();
   for(int k=0;k<shown.Length;k+=4)shown[k+3]=Alpha(k);
   return shown;
 }
 internal PaintLayer Copy(){return (PaintLayer)MemberwiseClone();}
 public PaintLayer(){}
 internal PaintLayer(string title,int width=1,int height=1){
   name=title;w=width;h=height;Allocate();
 }
 void Allocate(){pixels=new byte[checked(w*h*4)];}
 internal int At(int col,int row){
   col-=x;row-=y;
   return col<0||row<0||col>=w||row>=h?-1:(row*w+col)*4;
 }
 internal PaintLayer Region(int left,int top,int width,int height){
   var copy=Copy();copy.x=left;copy.y=top;copy.w=width;copy.h=height;copy.Allocate();
   int a=Math.Max(left,x),b=Math.Min(left+width,x+w);
   if(b>a)for(int j=Math.Max(top,y);j<Math.Min(top+height,y+h);j++)
     Buffer.BlockCopy(pixels,At(a,j),copy.pixels,copy.At(a,j),(b-a)*4);
   if(mask!=null){
     copy.mask=new byte[width*height];
     for(int k=0;k<copy.mask.Length;k++)copy.mask[k]=255;
     if(b>a)for(int j=Math.Max(top,y);j<Math.Min(top+height,y+h);j++)
       Buffer.BlockCopy(mask,At(a,j)/4,copy.mask,copy.At(a,j)/4,b-a);
   }
   return copy;
 }
 internal BitmapSource Image(){
   var image=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,Display(),w*4);image.Freeze();return image;
 }
}
internal sealed class PaintFile {
 public PaintFile(){}
 public int width,height;
 public bool masked{get;set;}
 public bool complex{get;set;}
 public List<PaintLayer> layers=new List<PaintLayer>();
 internal PaintFile Clone(){
   var d=(PaintFile)MemberwiseClone();d.layers=layers.Select(l=>l.Copy()).ToList();return d;
 }
 internal static PaintFile Blank(int w,int h){
   CheckSize(w,h);var d=new PaintFile{width=w,height=h};d.layers.Add(new PaintLayer("图层 1"));return d;
 }
 static void CheckSize(int w,int h){
   if(w<=0||h<=0||w>12000||h>12000||(long)w*h>24000000)throw new Exception("画布需在 2400 万像素以内，单边最多 12000 像素。");
 }
 static readonly UTF8Encoding utf=new UTF8Encoding(false);
 internal static void Bridge(string mode,string dir,string src){
   var p=Engine.StartInfo(new string[0],true);
   p.Arguments=String.Join(" ",new[]{Path.Combine(Engine.Root,mode.StartsWith("paint-")?@"app\desktop\paint-link.cjs":@"app\desktop\paint-psd.cjs"),mode,dir,src}.Select(Engine.Quote));
   using(var worker=Process.Start(p)){
     string err=worker.StandardError.ReadToEnd();worker.WaitForExit();
     if(worker.ExitCode!=0)throw new Exception(String.IsNullOrWhiteSpace(err)?"PSD 读写失败。":err.Trim());
   }
 }
 internal static void Scratch(Action<string> action){
   string dir=Path.Combine(Path.GetTempPath(),"DevKit-Paint-"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(dir);
   try{action(dir);}
   finally{
     try{foreach(var f in Directory.GetFiles(dir))File.Delete(f);Directory.Delete(dir);}
     catch(IOException){}catch(UnauthorizedAccessException){}
   }
 }
 internal static PaintFile Read(string src,bool rig=false){
   if(rig||String.Equals(Path.GetExtension(src),".psd",StringComparison.OrdinalIgnoreCase)){
     PaintFile doc=null;
     Scratch(dir=>{
       Bridge(rig?"paint-read":"read-layers",dir,src);
       doc=new JavaScriptSerializer().Deserialize<PaintFile>(File.ReadAllText(Path.Combine(dir,"layers.json"),utf));
       CheckSize(doc.width,doc.height);
       if(doc.layers.Count==0)throw new Exception("未找到绘画层。");
       for(int i=0;i<doc.layers.Count;i++){
         var l=doc.layers[i];l.pixels=File.ReadAllBytes(Path.Combine(dir,i+".raw"));
         if(l.hasMask){
           l.mask=File.ReadAllBytes(Path.Combine(dir,i+".mask"));
           if(l.mask.Length!=checked(l.w*l.h))throw new Exception("蒙版数据不完整。");
         }
         if(l.pixels.Length!=checked(l.w*l.h*4))throw new Exception("图层数据不完整。");
       }
     });
     return doc;
   }
   using(var stream=File.OpenRead(src)){
     var srcFrame=BitmapDecoder.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnDemand).Frames[0];
     var doc=Blank(srcFrame.PixelWidth,srcFrame.PixelHeight);
     var layer=new PaintLayer(Path.GetFileNameWithoutExtension(src),doc.width,doc.height);
     new FormatConvertedBitmap(srcFrame,PixelFormats.Bgra32,null,0).CopyPixels(layer.pixels,doc.width*4,0);
     doc.layers[0]=layer;return doc;
   }
 }
 internal BitmapSource Composite(){
   var v=new DrawingVisual();
   using(var d=v.RenderOpen())foreach(var l in layers)if(l.visible&&l.opacity>0){
     d.PushOpacity(l.opacity);d.DrawImage(l.Image(),new Rect(l.x,l.y,l.w,l.h));d.Pop();
   }
   var img=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
   img.Render(v);img.Freeze();return img;
 }
 internal void Write(string dest){
   var temp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
     if(String.Equals(Path.GetExtension(dest),".psd",StringComparison.OrdinalIgnoreCase)){
       Scratch(dir=>{
         File.WriteAllText(Path.Combine(dir,"layers.json"),new JavaScriptSerializer().Serialize(this),utf);
         for(int i=0;i<layers.Count;i++)File.WriteAllBytes(Path.Combine(dir,i+".raw"),layers[i].pixels);
         for(int i=0;i<layers.Count;i++)if(layers[i].hasMask)File.WriteAllBytes(Path.Combine(dir,i+".mask"),layers[i].mask);
         Bridge("write",dir,"");File.Copy(Path.Combine(dir,"result.psd"),temp);
       });
     }else{
       var codec=new PngBitmapEncoder();codec.Frames.Add(BitmapFrame.Create(Composite()));
       using(var stream=File.Open(temp,FileMode.CreateNew))codec.Save(stream);
     }
     if(File.Exists(dest))File.Replace(temp,dest,null);else File.Move(temp,dest);
   }finally{if(File.Exists(temp))File.Delete(temp);}
 }
}
