using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Threading;

internal static class EnglishSpeech {
 const string Worker=@"app\desktop\english.py";
 static readonly string home=Path.Combine(Engine.Root,"runtime","speech-en");
 static readonly string python=Path.Combine(home,@"venv\Scripts\python.exe");
 internal static bool Ready{get{return File.Exists(python)&&File.Exists(Path.Combine(home,"kokoro-v1.0.onnx"))&&File.Exists(Path.Combine(home,"voices-v1.0.bin"));}}
 static readonly DispatcherTimer idle=new DispatcherTimer{Interval=TimeSpan.FromSeconds(75)};
 static Process worker;
 static Task readTail=Task.FromResult(0);
 static int translation,serial;
 static bool active;
 static EnglishSpeech(){
   idle.Tick+=(s,e)=>Close();
   if(Application.Current!=null)Application.Current.Exit+=(s,e)=>Close();
 }
 internal static void Warm(){
   if(!Ready)return;
   try{Open(true);}catch(Exception){Close();}
 }
 static Process Open(bool prime=false){
   idle.Stop();
   if(worker==null||worker.HasExited){
     Close();
     if(!Ready)throw new Exception("未安装英语语音");
     string args="-I -B -X utf8 -u "+Engine.Quote(Path.Combine(Engine.Root,Worker));
     if(prime)args+=" --prime";
#if TEST
     args+=" --check";
#endif
     worker=Process.Start(new ProcessStartInfo(python,args){WorkingDirectory=home,UseShellExecute=false,CreateNoWindow=true,
       RedirectStandardInput=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8});
   }
   if(!active)idle.Start();
   return worker;
 }
 static void Close(){
   idle.Stop();
   var p=worker;worker=null;
   if(p==null)return;
   try{
     p.StandardInput.Close();
     // Exit or worker failure only. A normal interruption keeps the model hot.
     if(active&&!p.HasExited)p.Kill();
   }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}catch(IOException){}
   p.Dispose();readTail=Task.FromResult(0);
 }
 internal static void Cancel(){
   if(!active)return;
   int old=serial++;
   if(translation!=0){LocalHost.Cancel(translation);translation=0;}
   try{
     if(worker!=null){
       byte[] bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(new{cancel=old})+"\n");
       var input=worker.StandardInput.BaseStream;
       input.Write(bytes,0,bytes.Length);input.Flush();
       idle.Start();
     }
   }catch(Exception){Close();}
   active=false;
 }
#if TEST
 internal static async Task CheckCadence(){
   VoiceOutput.Choose(true,true);
   foreach(string text in new[]{
     "Welcome back. I kept your coffee warm. We can finish the rest after a short break. Take your time. I'll be right here.",
     "欢迎回来。咖啡还是热的。你可以按一下键盘上的 Tab 键，打开全部工具。选中游戏库，就可以看到已安装的游戏了。"
   }){
     var watch=Stopwatch.StartNew();
     long end=0;
     int total=0,finished=0;
     bool playing=false;
     await Read(text,reply=>{
       var elapsed=watch.ElapsedMilliseconds;
       if(reply.lip.Length>0){
         if(playing||reply.from<finished||reply.to<=reply.from||reply.to>text.Length)throw new Exception("Out of order voice cue");
         playing=true;finished=reply.to;
         Console.WriteLine((total==0?"First clip ":"Gap ")+(elapsed-end)+" ms, length "+reply.lip.Length*20+" ms");
         total++;
       }else{
         if(!playing)throw new Exception("Duplicate stop cue");
         playing=false;end=elapsed;
       }
     });
     if(total<2||playing||finished!=text.Length)throw new Exception("Missing clip or caption");
     Console.WriteLine("PASS "+(asian.IsMatch(text)?"translated":"English")+" clip order and offsets, total "+watch.ElapsedMilliseconds+" ms");
   }
   int cues=0;
   await Read("First sentence in the queue. Another sentence to be synthesized. And a final one for the test.",reply=>{
     ++cues;Cancel();
   });
   if(cues!=1||active)throw new Exception("Voice continued after interruption");
   var previous=worker;var warmStart=Stopwatch.StartNew();
   await Read("A new answer.",reply=>{if(reply.lip.Length>0){cues++;Console.WriteLine("After interrupt "+warmStart.ElapsedMilliseconds+" ms");}});
   if(previous!=worker||cues!=2||active)throw new Exception("Worker restarted or stale speech");
   Console.WriteLine("PASS cancellation with pending audio and warm restart");
 }
#endif
 static readonly Regex ignored=new Regex(@"(?s)\x60\x60\x60.*?(?:\x60\x60\x60|\z)|\x60[^\x60\n]*\x60|https?://[^\s。！？]+",RegexOptions.IgnoreCase);
 static readonly Regex segments=new Regex(@"[^。！？!?\n]{1,112}?(?:[。！？!?\n]+|\.(?=\s|$)|\z)|[^。！？!?\n]{40,112}[\s,，；]|[^。！？!?\n]{1,112}");
 static readonly Regex asian=new Regex(@"[\u3040-\u30ff\u3400-\u9fff\uac00-\ud7af]");
 static readonly Regex clauses=new Regex(@"[^。！？!?\n]{1,36}?(?:[。！？!?\n]+|\.(?=\s|$)|\z)|[^。！？!?\n]{8,36}[，、；：,;]|[^。！？!?\n]{1,112}[。！？!?\n]*");
 sealed class Phrase {
   internal int from,to;
   internal string text;
 }
 static IEnumerable<Phrase> Phrases(string original){
   var clean=ignored.Replace(original,m=>new string(' ',m.Length));
   bool translate=asian.IsMatch(clean);
   var chunks=(translate?clauses:segments).Matches(clean);
   Phrase prev=null;
   foreach(Match chunk in chunks){
     int end=chunk.Index+chunk.Length;
     var text=Clean(chunk.Value);
     if(!Regex.IsMatch(text,@"[\p{L}\p{N}]"))continue;
     // Bundle brief introductions with their sentence. Keep original UTF-16
     // offsets for the caption, even when the spoken text is translated.
     if(prev!=null&&end-prev.from<=(translate?28:96)&&
        (prev.text.Length<(translate?9:20)||end==clean.Length&&text.Length<(translate?6:12))){
        prev.to=end;prev.text=Clean(clean.Substring(prev.from,end-prev.from));continue;
     }
     if(prev!=null)yield return prev;
     prev=new Phrase{from=chunk.Index,to=end,text=text};
   }
   if(prev!=null)yield return prev;
 }
 // Preserve the original caption but never ask the phonemizer to name emoji.
 static readonly Regex decorations=new Regex(@"[\uD83C-\uD83E][\uDC00-\uDFFF]|[\u200D\uFE0E\uFE0F\u2600-\u27BF]");
 static string Clean(string s){
   s=decorations.Replace(s," ");
   s=Regex.Replace(s,@"[*#_~>|]+"," ").Replace("莉莉娅丝","Lilias").Replace("莉莉娅絲","Lilias").Replace("リリアス","Lilias");
   return Regex.Replace(s,@"\s+"," ").Trim();
 }
#if TEST
 internal static void CheckGreeting(){
   if(Pronounce(Clean("Hello! Is there anything I can help you with? 😊"))!="Hello, is there anything I can help you with?")
      throw new Exception("English greeting rhythm");
   if(Clean("你好呀！有什么需要我帮忙的吗？ 😊")!="你好呀！有什么需要我帮忙的吗？"||Clean("😊")!="")
      throw new Exception("Emoji in spoken prompt");
   Console.WriteLine("PASS spoken greeting, punctuation and silent emoji");
 }
#endif
 static string Pronounce(string s){
   s=Regex.Replace(s,@"^(Hello|Hi|Hey)( there)?[!.]+\s+([A-Z])(?=[a-z])",
     m=>m.Groups[1].Value+m.Groups[2].Value+", "+m.Groups[3].Value.ToLowerInvariant());
   s=Regex.Replace(s,@"\bDevKit\b","Dev Kit",RegexOptions.IgnoreCase);
   s=Regex.Replace(s,@"\bEsc\b","Escape",RegexOptions.IgnoreCase);
   s=Regex.Replace(s,@"\bF(\d{1,2})\b","F $1");
   return Regex.Replace(s,@"\b(AI|PSD|GPU|CPU|UI|PNG)\b",m=>String.Join(" ",m.Value.ToCharArray()));
 }
 // Keep one reader on stdout. Each continuation owns exactly one pair of
 // start/end cues, so synthesis may run ahead without moving the mouth early.
 static async Task Listen(Task previous,Process p,Phrase phrase,int run,Action<LocalRequest.Reply> cue){
   try{
     await previous;
     if(run!=serial)return;
     var json=new JavaScriptSerializer();
     for(int i=0;i<2;i++){
       var input=p.StandardOutput.ReadLineAsync();
       if(await Task.WhenAny(input,Task.Delay(60000))!=input)throw new Exception("英语朗读超时");
       var value=await input;
       if(run!=serial)return;
       var reply=value==null?null:json.Deserialize<LocalRequest.Reply>(value);
       if(reply!=null&&reply.speechId!=run){i--;continue;}
       if(reply==null||reply.lip==null||(i==0)!=(reply.lip.Length>0))throw new Exception("英语语音未完成");
       reply.from=phrase.from;reply.to=phrase.to;
       cue(reply);
     }
   }catch(Exception){if(run==serial)throw;}
 }
 internal static async Task Read(string original,Action<LocalRequest.Reply> cue){
   Cancel();int run=++serial;active=true;
   var queue=new Queue<Task>();
   Task last=Task.FromResult(0);
   try{
     var p=Open();last=readTail;
     var json=new JavaScriptSerializer();
     foreach(var phrase in Phrases(original)){
       // At most one speaking, one synthesizing and one being translated.
       if(queue.Count==3)await queue.Dequeue();
       if(run!=serial)return;
       string line=phrase.text;
       if(asian.IsMatch(line)){
         int id=translation=LocalHost.Id();
         var result=await LocalHost.Run(new{id,text=line,mode="translate",source="auto",target="en",model=LocalModels.CompanionModel},v=>{},()=>serial!=run);
         if(serial!=run)return;
         translation=0;line=Clean(result.answer).Trim('"','「','」');
         if(!Regex.IsMatch(line,"[A-Za-z0-9]"))throw new Exception("英语翻译未完成");
       }
       if(serial!=run)return;
       byte[] bytes=Encoding.UTF8.GetBytes(json.Serialize(new{text=Pronounce(line),level=Atmosphere.Level,speechId=run})+"\n");
       await p.StandardInput.BaseStream.WriteAsync(bytes,0,bytes.Length);
       await p.StandardInput.BaseStream.FlushAsync();
       if(serial!=run)return;
       readTail=last=Listen(last,p,phrase,run,cue);
       queue.Enqueue(last);
     }
     if(queue.Count==0)throw new Exception("没有可朗读的正文");
     await last;
   }catch(Exception){
     if(serial!=run)return;
     ++serial;Close();active=false;translation=0;
     if(last.IsFaulted)last.Exception.Handle(ex=>true);
     throw;
   }finally{
     if(serial==run){active=false;translation=0;if(worker!=null)idle.Start();}
   }
 }
}
