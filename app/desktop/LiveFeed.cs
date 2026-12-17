using System;
using System.Threading;
using System.Diagnostics;
// The UI only hands off the newest pointer and viewport. One worker owns the rig
// and D3D context. Only the one-shot menu cover needs a UI handoff.
internal sealed class LiveFeed : IDisposable {
 internal sealed class Input {
   internal int w,h,turn,version,x,y,audibleTurn;
   internal IntPtr hwnd;
   internal bool interactive,covered;
   internal bool? folded,wide;
   internal double t,scale,left;
   internal double[] aim,box,sway;
   internal float[] dial;
   internal long stamp;
   internal object Request(bool gpu,bool packed,double elapsed=0,int count=-1){
     return new{t=t+elapsed,aim,sway,turn=count<0?turn:count,box,w,h,gpu,folded,wide,lip=LipTrack.Value,packed=gpu&&packed};
   }
 }
 internal sealed class Frame {
   internal Input view;
   internal RenderReply result;
   internal bool direct,bridge;
   internal int chime;
   internal bool background;
   internal string adapter;
   internal Exception error;
#if TEST
   internal int impulses;
   internal double inputMs,gpuMs;
#endif
 }
 readonly AutoResetEvent wake=new AutoResetEvent(false);
 readonly object gate=new object();
 readonly System.Collections.Generic.Stack<byte[]> spare=new System.Collections.Generic.Stack<byte[]>();
 Frame ready;
 Action<Frame> cover;
 Input command;
 int version;
 bool closed,paused;
 int sx,sy;
 bool spark,burst;
 internal void SparkAt(int x,int y,bool click){
   lock(gate){if(!closed&&!paused&&(!burst||click)){spark=true;sx=x;sy=y;burst=click;}}
 }
 internal volatile bool software;
 readonly bool full;
 internal LiveFeed(bool fullBody=false){
    full=fullBody;
    new Thread(Work){Name="DevKit portrait",IsBackground=true}.Start();
 }
 internal void Submit(Input latest){
   lock(gate){
     if(closed)return;
     paused=false;cover=null;latest.version=version;command=latest;wake.Set();
   }
 }
 internal Frame Take(){
   lock(gate){var f=ready;ready=null;return f;}
 }
 internal void Recycle(Frame f){
   if(f==null||f.result==null||f.result.buffer==null)return;
   lock(gate)if(!closed&&spare.Count<3)spare.Push(f.result.buffer);
 }
 internal void Pause(Action<Frame> snapshot=null){
   lock(gate){version++;cover=snapshot;spark=burst=false;paused=true;command=null;Recycle(ready);ready=null;if(!closed)wake.Set();}
 }
 public void Dispose(){
    lock(gate){if(!closed){closed=true;command=null;ready=null;wake.Set();}}
 }
 // Copy the exact pose on the native surface without advancing the rig.
 // The UI may still own the source frame, so never reuse its reply or buffer.
 static Frame Snapshot(StudioPipe pipe,Frame source,byte[] buffer=null){
    var old=source.result;
    int size=checked(old.W*old.H*4);
    var r=new RenderReply{W=old.W,H=old.H,box=old.box,size=old.size,buffer=buffer!=null&&buffer.Length==size?buffer:new byte[size]};
    pipe.UseBuffer(r.buffer);
    if(pipe.Reframe(r,source.view.box)==null)return null;
    var copy=new Frame{view=source.view,result=r,adapter=source.adapter,bridge=true,chime=source.chime,background=source.background};
#if TEST
    copy.impulses=source.impulses;
#endif
    return copy;
 }
 void Work(){
   try{
     using(var pipe=new StudioPipe(@"app\desktop\scene.cjs")){
       bool gpu=Environment.GetEnvironmentVariable("DEVKIT_SOFTWARE")!="1";
       pipe.Ask(new{open=true,gpu,full,includeLegs=true});
       string name=pipe.Adapter;software=!pipe.Accelerated;
       bool allowed=Environment.GetEnvironmentVariable("DEVKIT_COMPOSITOR")!="bitmap";
       int seen=0,accepted=0,chime=0;bool background=false;
       Input last=null;Frame displayed=null;int preparedVersion=-1;
       while(true){
         if(last==null||!pipe.Direct||!last.interactive)wake.WaitOne();
         Action<Frame> receive;
         Input v;byte[] buffer;bool detach,showFx,tap;int fx,fy;
         lock(gate){
           if(closed)break;
           v=command;command=null;
           if(v==null&&last!=null&&last.version==version&&last.interactive&&pipe.Direct&&(Stopwatch.GetTimestamp()-last.stamp)<Stopwatch.Frequency/6)v=last;
           receive=cover;cover=null;
           detach=paused;showFx=spark;tap=burst;fx=sx;fy=sy;if(v!=null)spark=burst=false;
           buffer=v==null||spare.Count==0||preparedVersion==version&&!v.covered?null:spare.Pop();
         }
         if(v==null){
           last=null;
           if(detach){
             if(receive!=null&&pipe.Direct&&displayed!=null)receive(Snapshot(pipe,displayed));
             displayed=null;preparedVersion=-1;pipe.Detach();
           }
           continue;
         }
         // Leave the native surface attached until WPF has rendered its copy.
         // Wait for fresh UI input instead of animating behind the frozen pose.
         if(v.hwnd==IntPtr.Zero&&pipe.Direct&&displayed!=null&&!v.covered){
           last=null;
           if(preparedVersion==v.version)continue;
           var copy=Snapshot(pipe,displayed,buffer);
           if(copy!=null){
             lock(gate){
               if(closed)break;
               if(v.version==version){Recycle(ready);ready=copy;preparedVersion=v.version;}
             }
             continue;
           }
         }
         preparedVersion=-1;
         gpu=pipe.Accelerated;
         var f=new Frame{view=v,adapter=name};
         pipe.UseBuffer(buffer);
         last=v;
         // Test against the image that received the tap, before changing surfaces.
         if(seen!=v.turn){
           seen=v.turn;
           int px=(int)((v.aim[2]-v.box[0])*v.w/v.box[2]),py=(int)((v.aim[3]-v.box[1])*v.h/v.box[3]);
           bool hit=!pipe.Direct||pipe.Hit(px,py);
           if(hit)accepted++;
           // With direct composition the alpha result is available only here.
           // Preserve it until the UI consumes a frame with this click.
           if(v.audibleTurn==seen){chime=seen;background=!hit;}
         }
         if(v.hwnd==IntPtr.Zero)pipe.Detach();
         else if(allowed&&gpu&&!pipe.Direct)allowed=pipe.Connect(v.hwnd);
         if(showFx)pipe.Spark(fx,fy,tap);
         f.chime=chime;f.background=background;
         var elapsed=Math.Min(.17,(Stopwatch.GetTimestamp()-v.stamp)/(double)Stopwatch.Frequency);
         try{bool direct=pipe.Direct;f.result=pipe.Ask(v.Request(gpu,name!="Direct3D 11",elapsed,accepted),v.x,v.y,v.dial);f.direct=pipe.Direct;if(direct&&!f.direct)allowed=false;}

         catch(Exception){if(gpu&&!pipe.Accelerated){software=true;name=pipe.Adapter;continue;}throw;}
#if TEST
         f.impulses=accepted;
         if(f.direct){
           if(v.dial!=null){
             if(!pipe.Hit((int)((1010-v.box[0])*v.w/v.box[2]),(int)(v.h*.37)))
                throw new Exception("Empty portrait frame in chat");
             if(v.dial[0]>=.999f&&pipe.Hit((int)v.dial[1],(int)v.dial[2]))
                throw new Exception("Portrait covers profile button");
           }
           FrameReport.Displayed();
         }
         f.inputMs=pipe.lastInputMs;f.gpuMs=pipe.lastGpuMs;
#endif
         if(f.direct)displayed=f;
         lock(gate){
           if(closed)break;
           if(v.version!=version){Recycle(f);continue;}
           Recycle(ready);ready=f;
         }
       }
     }
   }catch(Exception ex){lock(gate){if(!closed)ready=new Frame{error=ex};}}
   finally{lock(gate){closed=true;wake.Dispose();}}
 }
}
