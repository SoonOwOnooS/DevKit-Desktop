using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Reflection;
using System.Runtime.InteropServices;
using Path=System.IO.Path;

public class Layer {
 public int id,side,face;

 public string group,name,thumb;
 BitmapImage preview;
 public BitmapSource Thumbnail(){
   if(preview==null&&!String.IsNullOrEmpty(thumb)){
     using(var data=new MemoryStream(Convert.FromBase64String(thumb))){
       var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
       image.StreamSource=data;image.EndInit();image.Freeze();preview=image;
     }
     thumb=null;
   }
   return preview;
 }
}
public class EffectParam {
 public string key,name,unit;
 public double initial,min,max,step;
}
public class EffectTrack {
 public string id,title,section,file,parent;
 public int layer;
 public double[] box;
 public string[] keys;
 public EffectParam[] parameters;
}
public class Info {
 public EffectTrack[] tracks;
 public string name,profile,origin,notice;
 public int width,height,radius,minR,maxR;
 public double[] home;
 public double[][][] sweep;
 public Layer[] layers;
}
public class ProjectState {
 public Dictionary<string,Dictionary<string,double>> effects;
 public int pose,layer;
 public string[] chains,clips;
 public int clipIndex;
 public double seconds;
 public JointRange[] ranges;
 public int[] hidden,keys,bindings,pairs,parents,joints,jointMasks,meshKeys;
 public int[][] boneKeys;
 public bool undo,redo,sharedCape;
}
public class Handle {
 public double x,y,sx,sy;
 public int id,i,j;
}
public class BoneRow {
 public int index;
 public double[][] from,to;
 public JointRange range;
}
public class RenderReply {
 public double[] bounds;
 public double[][] guide;
 public double runPose;
 public bool finished;
 public Info info;
 public ProjectState state;
 public string error;
 public int W,H,handleCount;
 public double limit,blink;
 public Handle[] points;
 public BoneRow[] bones;
 public byte[] buffer;
 public int size;
 public TextureInfo[] textures;
 public float[] box;
 public int samples;
}
public class TextureInfo { public int w,h,n,k;public float opacity; }
internal static class Gpu {
 const string Library="DevKitRender48.dll";
 [DllImport(Library)]internal static extern IntPtr ConnectPortrait(IntPtr device,IntPtr window);
 [DllImport(Library)]internal static extern void DisconnectPortrait(IntPtr view);
 [DllImport(Library)]internal static extern int DisplayPortrait(IntPtr view,IntPtr device,int x,int y,int w,int h,float[] box,byte[] data,int size,float[] dial);
 [DllImport(Library)]internal static extern int PortraitSpark(IntPtr view,IntPtr device,int x,int y,int click);
 [DllImport(Library)]internal static extern int PortraitHit(IntPtr device,int x,int y);
 [DllImport(Library)]internal static extern IntPtr Create();
 [DllImport(Library)]internal static extern IntPtr Adapter(IntPtr p);
 [DllImport(Library)]internal static extern void Destroy(IntPtr p);
 [DllImport(Library)]internal static extern int Add(IntPtr p,int w,int h,int n,int k,float alpha,byte[] rgba,int size);
 [DllImport(Library)]internal static extern int Frame(IntPtr p,int w,int h,float[] box,byte[] data,int bytes,[Out]byte[] destination,int size);
}
internal sealed class StudioPipe: IDisposable {
 readonly Process child;
 readonly BinaryReader reader;
 IntPtr device,overlay;
 internal bool Direct{get{return overlay!=IntPtr.Zero;}}
 internal bool Connect(IntPtr hwnd){if(!Accelerated||hwnd==IntPtr.Zero)return false;try{overlay=Gpu.ConnectPortrait(device,hwnd);}catch(EntryPointNotFoundException){}return Direct;}
 internal void Detach(){if(Direct)Gpu.DisconnectPortrait(overlay);overlay=IntPtr.Zero;}
 internal void Spark(int x,int y,bool click){if(Direct)Gpu.PortraitSpark(overlay,device,x,y,click?1:0);}
 internal bool Hit(int x,int y){return Direct&&Gpu.PortraitHit(device,x,y)!=0;}
 internal void UseBuffer(byte[] next){picture=next;}
 byte[] picture,packet,packedHandles;
 float[] handleData;
 void ReadHandles(RenderReply r){
   // The worker sends seven float32 values per point before the pixel or
   // geometry packet. Keep handles immutable to the UI thread during drags.
   int n=r.handleCount;
   if(n<1||n>100000)throw new IOException("网格点数量无效。");
   packedHandles=Read(packedHandles,n*28);
   if(handleData==null||handleData.Length!=n*7)handleData=new float[n*7];
   Buffer.BlockCopy(packedHandles,0,handleData,0,packedHandles.Length);
   var data=handleData;
   r.points=new Handle[n];
   for(int i=0,k=0;i<n;i++,k+=7)r.points[i]=new Handle{id=(int)data[k],i=(int)data[k+1],j=(int)data[k+2],x=data[k+3],y=data[k+4],sx=data[k+5],sy=data[k+6]};
 }
 internal string Adapter{get{if(!Accelerated)return "Software";try{return Marshal.PtrToStringUni(Gpu.Adapter(device));}catch(EntryPointNotFoundException){return "Direct3D 11";}}}
#if TEST
 internal double lastInputMs,lastGpuMs,lastReadMs,lastJsonMs;
 internal int lastMeta;
#endif
 internal bool Accelerated{get{return device!=IntPtr.Zero;}}
 void Release(){Detach();if(Accelerated)Gpu.Destroy(device);device=IntPtr.Zero;}
 byte[] Read(byte[] b,int len){
   if(b==null||b.Length!=len)b=new byte[len];
   for(int off=0;off<len;){int n=reader.Read(b,off,len-off);if(n<1)throw new EndOfStreamException("渲染数据中断。");off+=n;}
   return b;
 }
 readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=16000000};
 internal StudioPipe(string script=@"tools\character\worker.cjs"){
    var start=Engine.StartInfo(new string[0],true);
    start.Arguments="\""+Path.Combine(Engine.Root,script)+"\"";
    start.RedirectStandardInput=true;
    child=Process.Start(start);
    child.BeginErrorReadLine();
    reader=new BinaryReader(child.StandardOutput.BaseStream);
 }
 // Pan and zoom reuse the last uploaded rig. No worker request or pose
 // evaluation is necessary when the camera alone has changed.
 internal RenderReply Reframe(RenderReply previous,double[] box){
   if(previous==null||!Accelerated||previous.box==null||packet==null||previous.size!=packet.Length)return null;
   var coords=Array.ConvertAll(box,x=>(float)x);
   int quality=Gpu.Frame(device,previous.W,previous.H,coords,packet,packet.Length,picture,picture.Length);
   if(quality<1)return null;
   previous.samples=quality;previous.box=coords;return previous;
 }
 internal RenderReply Ask(object msg,int x=0,int y=0,float[] dial=null){
#if TEST
   var elapsed=Stopwatch.StartNew();
#endif
   byte[] bytes=Encoding.UTF8.GetBytes(json.Serialize(msg)+"\n");
   var input=child.StandardInput.BaseStream;
   input.Write(bytes,0,bytes.Length);input.Flush();
   int size=reader.ReadInt32();
   if(size<=0||size>16000000)throw new IOException("无效的预览数据。");
   var meta=reader.ReadBytes(size);
#if TEST
   lastMeta=size;lastReadMs=elapsed.Elapsed.TotalMilliseconds;
#endif
   var r=json.Deserialize<RenderReply>(Encoding.UTF8.GetString(meta));
#if TEST
   lastJsonMs=elapsed.Elapsed.TotalMilliseconds-lastReadMs;
#endif
   if(!String.IsNullOrEmpty(r.error))throw new Exception(r.error);
   if(r.handleCount!=0)ReadHandles(r);
   if(r.info!=null){
    Release();
    if(r.textures!=null){
     try{device=Gpu.Create();}catch(DllNotFoundException){}catch(BadImageFormatException){}
     foreach(var t in r.textures){
      var rgba=Read(null,checked(t.w*t.h*4));
      if(Accelerated&&Gpu.Add(device,t.w,t.h,t.n,t.k,t.opacity,rgba,rgba.Length)==0)Release();
     }
    }
   }
   if(r.W>0){
    int count=checked(r.W*r.H*4);
    if(r.box!=null){
     packet=Read(packet,r.size);

#if TEST
     lastInputMs=elapsed.Elapsed.TotalMilliseconds;
#endif
     if(Direct){r.samples=Gpu.DisplayPortrait(overlay,device,x,y,r.W,r.H,r.box,packet,r.size,dial);if(r.samples<1)Detach();}
     if(!Direct){
       if(picture==null||picture.Length!=count)picture=new byte[count];
       r.samples=Gpu.Frame(device,r.W,r.H,r.box,packet,r.size,picture,count);
     }
#if TEST
     lastGpuMs=elapsed.Elapsed.TotalMilliseconds-lastInputMs;
#endif
     if(r.samples<1){Release();throw new Exception("显卡暂不可用，已切换至等尺寸软件渲染。");}
    }else picture=Read(picture,count);
    r.buffer=picture;
   }
   return r;
 }
 public void Dispose(){
   Release();
   try{child.StandardInput.Close();if(!child.WaitForExit(1500))child.Kill();}catch{}
   child.Dispose();
 }
}
