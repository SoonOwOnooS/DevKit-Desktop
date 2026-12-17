using System;
using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Threading;

// A caption and the mouth receive the very same 20 ms envelope. The original
// answer is kept intact even when its spoken translation has a different length.
internal sealed class SpokenText {
 readonly TextBox bubble;
 readonly Action changed;
 readonly Action<string> state;
 readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(32)};
 readonly Stopwatch watch=new Stopwatch();
 string text="";
 int shown,from,to;
 int[] weight;
 bool following=true,started;
 internal bool Active{get{return following;}}
#if TEST
 internal string VisibleText{get{return bubble.Text;}}
#endif
 internal bool Started{get{return started;}}
 internal SpokenText(TextBox box,Action refresh,Action<string> status){
   bubble=box;changed=refresh;state=status;timer.Tick+=(s,e)=>Tick();
 }
 internal void Write(string value){
   text=value;
   if(!following){Show(text.Length);return;}
   if(text.Length>0&&!watch.IsRunning){
     watch.Start();timer.Start();state("准备语音");
   }
   if(!started&&shown==0)bubble.Text="…";
 }
 void Show(int count){
   count=Math.Min(text.Length,Math.Max(shown,count));
   if(count<text.Length&&count>0&&Char.IsHighSurrogate(text[count-1]))count--;
   if(count==shown&&shown>0&&bubble.Text.Length==count&&text.StartsWith(bubble.Text,StringComparison.Ordinal))return;
   shown=count;
   bubble.Text=text.Substring(0,count);
   changed();
 }
 internal void All(){
   if(!following)return;
   following=false;timer.Stop();
   if(text.Length>0)Show(text.Length);
 }
 internal void Cue(LocalRequest.Reply msg){
   if(msg.lip==null){
     All();state(msg.error==null?"本地运行":msg.error);return;
   }
   if(msg.lip.Length==0){
     if(following)Show(to);
     weight=null;watch.Restart();return;
   }
   started=true;state(VoiceOutput.Language+"朗读中");
   if(!following)return;
   from=msg.from;to=msg.to;
   weight=new int[msg.lip.Length+1];
   for(int i=0;i<msg.lip.Length;i++)weight[i+1]=weight[i]+(msg.lip[i]>6?5:1);
   watch.Restart();timer.Start();Tick();
 }
 void Tick(){
   if(!following)return;
   if(weight==null){
     // On a stalled voice worker never leave the answer trapped behind it.
     if(watch.ElapsedMilliseconds>5000){All();return;}
     if(!started&&watch.ElapsedMilliseconds>2100)Show(Math.Min(5,text.Length));
     return;
   }
   int t=Math.Min(weight.Length-1,(int)(watch.ElapsedMilliseconds/20)+3);
   double fraction=weight[t]/(double)weight[weight.Length-1];
   Show(from+Math.Max(1,(int)Math.Ceiling((to-from)*fraction)));
 }
}
