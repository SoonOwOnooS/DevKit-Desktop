#if TEST
using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Linq;
internal static class FrameReport {
 internal static bool Active;
 static volatile bool sentWheel;
 static double sentAt;
 static readonly List<double> nativeTime=new List<double>();
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessageW(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
 internal static void NativeInput(){if(Active&&sentWheel){sentWheel=false;nativeTime.Add(Ms-sentAt);}}
 static double Ms{get{return watch.Elapsed.TotalMilliseconds;}}
 static readonly Stopwatch watch=new Stopwatch();
 static List<double> composition=new List<double>(),frames=new List<double>(),latency=new List<double>(),input=new List<double>(),gpu=new List<double>(),copy=new List<double>(),queue=new List<double>();
 static readonly List<double> display=new List<double>();
 internal static void Displayed(){lock(display)if(watch.IsRunning)display.Add(Ms);}
 static int previous;
 static double start=-1;
 static long stamp=-1;
 static LivePortrait portrait;
 internal static void Finished(double a,double b,double c){
   if(!watch.IsRunning)return;input.Add(a);gpu.Add(b);copy.Add(c);
 }
 static void Present(object sender,EventArgs e){
   long t=((RenderingEventArgs)e).RenderingTime.Ticks;if(t==stamp)return;stamp=t;
   double now=Ms;composition.Add(now);
   if(previous!=portrait.Frames){frames.Add(now);previous=portrait.Frames;}
   if(start>=0){latency.Add(now-start);start=-1;}
 }
 static string Summary(List<double> list){
   if(list.Count==0)return "n/a";
   list.Sort();return String.Format("{0:0.0}/{1:0.0}/{2:0.0}",list[list.Count/2],list[(int)(list.Count*.95)],list.Last());
 }
 static string Rate(List<double> ts){
   if(ts.Count<3)return "n/a";
   var d=ts.Skip(1).Select((t,i)=>t-ts[i]).ToList();
   return String.Format("{0:0.0}/s gap={1} >33ms={2}",1000/d.Average(),Summary(d),d.Count(v=>v>33.5));
 }
 internal static async Task Run(string arg){
   Active=true;Atmosphere.Quiet=true;Atmosphere.Still=false;
   var q=new Quick{ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-4400,Top=-2250,Width=982,Height=735};
   q.Show();portrait=q.pad.portrait;var hwnd=new System.Windows.Interop.WindowInteropHelper(q).Handle;
   var timer=Stopwatch.StartNew();
   while(portrait.Frames<65&&timer.ElapsedMilliseconds<15000)await Task.Delay(80);
   if(portrait.Frames==0)throw new Exception("no live frames");
   Console.WriteLine(arg+" "+portrait.Device+" WPF tier="+(RenderCapability.Tier>>16)+" "+q.ActualWidth+"x"+q.ActualHeight+" layered="+q.AllowsTransparency);
   for(int phase=0;phase<2;phase++){
     if(phase>0)await Task.Delay(200);
     bool native=q.pad.wheel.Composed;previous=portrait.Frames;
     composition.Clear();frames.Clear();latency.Clear();queue.Clear();input.Clear();gpu.Clear();copy.Clear();
     lock(display){display.Clear();watch.Restart();}CompositionTarget.Rendering+=Present;
     for(int i=0;i<12;i++){
        int j=i;
        await Task.Run(async delegate {
          await Task.Delay(228).ConfigureAwait(false);double sent=Ms;
          if(phase==1&&native){
             sentAt=sent;sentWheel=true;
             PostMessageW(hwnd,0x20A,new IntPtr((j%6<3?-120:120)<<16),IntPtr.Zero);
             for(int wait=0;wait<100&&sentWheel;wait++)await Task.Delay(4).ConfigureAwait(false);
             if(sentWheel)throw new Exception("Native wheel missed input");
             if(j==3||j==8)await q.Dispatcher.InvokeAsync(()=>portrait.Flick(850,644));
             return;
          }
          await q.Dispatcher.InvokeAsync(new Action(()=>{
             queue.Add(Ms-sent);
             if(phase==1){start=sent;q.pad.wheel.Turn(j%6<3?1:-1);if(j==3||j==8)portrait.Flick(850,644);}
          }),DispatcherPriority.Input);
        });
     }
     CompositionTarget.Rendering-=Present;lock(display){watch.Stop();if(display.Count>0)Console.WriteLine("DirectComposition submissions "+Rate(display));}
     Console.WriteLine((phase==0?"idle":"wheel")+" composition "+Rate(composition)+" portrait "+Rate(frames));
     Console.WriteLine("p50/p95/max (ms) queue="+Summary(queue)+" wheelToCallback="+Summary(latency)+" mesh+IPC="+Summary(input)+" gpu+present="+Summary(gpu)+" UIcopy="+Summary(copy));
   }
   if(nativeTime.Count>0)Console.WriteLine("Win32 wheel to compositor commit (ms), n="+nativeTime.Count+" "+Summary(nativeTime));
   q.Close();
 }
}
#endif
