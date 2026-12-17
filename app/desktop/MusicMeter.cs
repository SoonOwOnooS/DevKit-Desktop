using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

internal static partial class Atmosphere {
 internal static bool MeterActive{get{return track!=null&&ActiveMusic&&MusicError==null&&!Still;}}
 internal static double BeatFrame{get{return !MeterActive?0:track.Position.TotalSeconds*20;}}
 internal static int MeterTrack{get{return Library*3+index;}}
}

// Offline analysis keeps this small visual local to the six licensed recordings.
// A missing level file leaves a quiet baseline and never interferes with playback.
internal sealed class MusicMeter:FrameworkElement {
 const int Bands=14;
 static readonly byte[][] levels=Read();
 static byte[][] Read(){
   var data=new byte[6][];
   try{
     using(var stream=new BinaryReader(File.OpenRead(Path.Combine(Engine.Root,@"app\desktop\design\music\levels.bin")))){
       for(int n=0;n<data.Length;n++){
         int frames=stream.ReadInt32();if(frames<1||frames>20000)break;
         byte[] bytes=stream.ReadBytes(frames*Bands);
         if(bytes.Length!=frames*Bands)break;
         data[n]=bytes;
       }
     }
   }catch(IOException){}catch(UnauthorizedAccessException){}
   return data;
 }
 readonly DispatcherTimer beat=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(32)};
 readonly double[] shown=new double[Bands];
 readonly Brush warm=Theme.Ink("#F9D3B4"),cool=Theme.Ink("#AFE0D6"),dim=Theme.Ink("#5AFCDAC2");
 readonly Brush moon=Theme.Ink("#C2DEFC"),aqua=Theme.Ink("#91D9D8"),quiet=Theme.Ink("#579CC5EB");
 Window owner;
 internal MusicMeter(){
   Width=70;Height=32;HorizontalAlignment=HorizontalAlignment.Left;VerticalAlignment=VerticalAlignment.Center;IsHitTestVisible=false;
   beat.Tick+=(s,e)=>Sample();
   Loaded+=(s,e)=>{
     owner=Window.GetWindow(this);if(owner!=null)owner.StateChanged+=Changed;
     Atmosphere.Changed+=Sync;Sync();
   };
   Unloaded+=(s,e)=>{
     if(owner!=null)owner.StateChanged-=Changed;
     owner=null;Atmosphere.Changed-=Sync;beat.Stop();
   };
   IsVisibleChanged+=(s,e)=>Sync();IsEnabledChanged+=(s,e)=>Sync();
 }
 void Changed(object s,EventArgs e){Sync();}
 void Sync(){
   bool run=owner!=null&&IsVisible&&IsEnabled&&owner.WindowState!=WindowState.Minimized&&Atmosphere.MeterActive;
   if(run)beat.Start();
   else{
     beat.Stop();Array.Clear(shown,0,shown.Length);InvalidateVisual();
   }
 }
 void Sample(){
   double f=Atmosphere.BeatFrame;
   int a=(int)f*Bands;
   var data=levels[Atmosphere.MeterTrack];
   if(data==null||a<0||a+Bands>data.Length)return;
   int b=Math.Min(data.Length-Bands,a+Bands);
   bool changed=false;
   for(int k=0;k<Bands;k++){
      double target=(data[a+k]+(data[b+k]-data[a+k])*(f-Math.Floor(f)))/255;
      double v=shown[k]+(target-shown[k])*(target>shown[k]?.62:.21);
      if(Math.Round(v*24)!=Math.Round(shown[k]*24))changed=true;
      shown[k]=v;
   }
   if(changed)InvalidateVisual();
 }
 protected override void OnRender(DrawingContext g){
   Brush primary=Night.On?moon:warm,accent=Night.On?aqua:cool,baseline=Night.On?quiet:dim;
   for(int k=0;k<Bands;k++){
     double h=2+Math.Round(shown[k]*24);
     g.DrawRectangle(k%5==0?accent:primary,null,new Rect(5*k,28-h,3,h));
     g.DrawRectangle(baseline,null,new Rect(5*k,30,3,1));
   }
 }
#if TEST
 internal static void Verify(int track,double seconds){
    var data=levels[track];
    if(data==null||Math.Abs((data.Length/(20.0*Bands))-seconds)>2||Array.FindIndex(data,x=>x>145)<0)throw new Exception("BGM band data "+track);
 }
#endif
}
