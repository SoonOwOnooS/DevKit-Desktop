using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Runtime.InteropServices;

internal static class LocalModels {
 internal static readonly Style Style=(Style)System.Windows.Markup.XamlReader.Parse(@"<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""ComboBox"">
  <Setter Property=""Foreground"" Value=""#54393A""/><Setter Property=""Background"" Value=""#FFFDF9""/><Setter Property=""BorderBrush"" Value=""#DAC6B6""/>
  <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""ComboBox"">
   <Grid>
    <ToggleButton Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" Foreground=""{TemplateBinding Foreground}"" Focusable=""False"" IsChecked=""{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"" ClickMode=""Press"" Cursor=""Hand"">
     <ToggleButton.Template><ControlTemplate TargetType=""ToggleButton"">
      <Border Name=""Combo"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""1"" CornerRadius=""7"">
       <Path Data=""M0 0 L5 5 10 0"" HorizontalAlignment=""Right"" Margin=""0,0,12,0"" StrokeThickness=""1.5"" Stroke=""{TemplateBinding Foreground}"" VerticalAlignment=""Center""/>
      </Border>
      <ControlTemplate.Triggers><Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Combo"" Property=""BorderBrush"" Value=""#BD895B""/></Trigger></ControlTemplate.Triggers>
     </ControlTemplate></ToggleButton.Template>
    </ToggleButton>
    <ContentPresenter Content=""{TemplateBinding SelectionBoxItem}"" ContentTemplate=""{TemplateBinding SelectionBoxItemTemplate}"" IsHitTestVisible=""False"" VerticalAlignment=""Center"" Margin=""11,0,28,0"" TextElement.Foreground=""{TemplateBinding Foreground}""/>
    <Popup x:Name=""PART_Popup"" Placement=""Bottom"" IsOpen=""{TemplateBinding IsDropDownOpen}"" AllowsTransparency=""True"" Focusable=""False"" PopupAnimation=""Fade"">
     <Border MinWidth=""{TemplateBinding ActualWidth}"" MaxHeight=""296"" Padding=""5"" CornerRadius=""6"" Background=""#FFFFFD"" BorderBrush=""#D7BFA9"" BorderThickness=""1"">
      <ScrollViewer VerticalScrollBarVisibility=""Auto""><ItemsPresenter KeyboardNavigation.DirectionalNavigation=""Contained""/></ScrollViewer>
     </Border>
    </Popup>
   </Grid>
   <ControlTemplate.Triggers><Trigger Property=""IsEnabled"" Value=""False""><Setter Property=""Opacity"" Value="".56""/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>");
 static readonly string file=Path.Combine(Engine.Root,"user-models.txt");
 static readonly string folder=Path.Combine(Engine.Root,@"runtime\models");
 static readonly List<string> files=new List<string>();
 static readonly List<ComboBox> selectors=new List<ComboBox>();
 sealed class DesktopConfig {public Dictionary<string,string> models{get;set;}}
 static readonly Dictionary<string,string> external=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 static bool changing;
 internal static string Selected{get;private set;}
 static bool Usable(string name){
   try{
     if(String.IsNullOrEmpty(name)||(!external.ContainsKey(name)&&!name.EndsWith(".gguf",StringComparison.OrdinalIgnoreCase))||name.StartsWith(@"\\")||name.StartsWith("//")||!File.Exists(name))return false;
     using(var f=new BinaryReader(File.OpenRead(name)))return f.ReadUInt32()==0x46554747;
   }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
 }
 static void Add(string path){
    if(Usable(path)&&!files.Contains(path,StringComparer.OrdinalIgnoreCase))files.Add(path);
 }
 static LocalModels(){
    try{
       var cfg=Path.Combine(Engine.Root,@"runtime\desktop.json");
       if(File.Exists(cfg)){
          var doc=new JavaScriptSerializer().Deserialize<DesktopConfig>(File.ReadAllText(cfg));
          if(doc!=null&&doc.models!=null)foreach(var pair in doc.models)external[pair.Value]=pair.Key;
       }
    }catch(Exception){}
    try{if(File.Exists(file))foreach(string p in File.ReadAllLines(file))Add(p);}catch(IOException){}catch(UnauthorizedAccessException){}
    Add(Path.Combine(folder,"Qwen3.5-2B-Q4_K_M.gguf"));Scan();foreach(var model in external.Keys)Add(model);Selected=files.FirstOrDefault();
 }
 static void Scan(){
   try{if(Directory.Exists(folder))foreach(string f in Directory.GetFiles(folder,"*.gguf").OrderBy(x=>x))Add(f);}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 static string DisplayName(string fileName){
   if(external.ContainsKey(fileName))return external[fileName];
   string name=Path.GetFileNameWithoutExtension(fileName);
   if(name.Equals("gemma-3-1b-it-Q4_K_M",StringComparison.OrdinalIgnoreCase))return "Gemma 3  1B";
   if(name.Equals("Llama-3.2-1B-Instruct-Q4_K_M",StringComparison.OrdinalIgnoreCase))return "Llama 3.2  1B";
   if(name.Equals("Qwen3.5-2B-Q4_K_M",StringComparison.OrdinalIgnoreCase))return "Qwen3.5  2B";
   return name.Replace("-Q8_0","").Replace("Qwen3-","Qwen3  ");
 }
 // The character has a separate quality profile. Verify the GGUF layout,
 // including for the old desktop pet's hash-named Ollama blob. Never fall
 // back to the general task picker merely because a file moved.
 internal static string CompanionModel{get{return files.FirstOrDefault(CompanionReady);}}
 internal static bool CompanionReady(string path){
   if(!Usable(path))return false;
   try{
     using(var reader=new BinaryReader(File.OpenRead(path))){
       var b=reader.ReadBytes(32768);string metadata=Encoding.ASCII.GetString(b);
       Func<string,int,bool> field=(name,n)=>{
         int i=metadata.IndexOf(name,StringComparison.Ordinal);
         if(i<0)return false;i+=name.Length;
         return i+8<=b.Length&&BitConverter.ToUInt32(b,i)==4&&BitConverter.ToUInt32(b,i+4)==n;
       };
       return field("gemma3.embedding_length",2560)&&field("gemma3.block_count",34)&&
         (external.ContainsKey(path)||System.Text.RegularExpressions.Regex.IsMatch(metadata,@"(?i)gemma[ _.-]*3[ _.-]*4b[ _.-]*(it|instruct)\b"));
     }
   }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
 }
 static void Refresh(){
   changing=true;
   try{
     foreach(var c in selectors){
       c.Items.Clear();
       foreach(var p in files)c.Items.Add(new ComboBoxItem{Content=DisplayName(p),ToolTip=p});
       c.Items.Add(new ComboBoxItem{Content="＋  添加本地模型…",ToolTip="选择兼容 ChatML、Llama 3 或 Gemma 3 对话格式的 GGUF 模型，不复制原文件"});
       c.SelectedIndex=files.IndexOf(Selected);c.ToolTip=Selected??"添加本地模型";
     }
   }finally{changing=false;}
 }
 internal static void Choose(string chosen,bool save){
    if(Usable(chosen)){
       Add(chosen);Selected=chosen;
       if(save)try{File.WriteAllLines(file,new[]{chosen}.Concat(files.Where(x=>x!=chosen)),new UTF8Encoding(false));}
       catch(Exception ex){MessageBox.Show("本次选择已生效，保存偏好失败。\n"+ex.Message,"本地 AI");}
    }
    Refresh();
 }
 internal static ComboBox Picker(){
   var c=new ComboBox{Style=Style,MinWidth=120,Height=32,FontSize=13,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(8,3,7,3),Background=Theme.Ink("#FFFDF9"),Foreground=Theme.Ink("#563940"),BorderBrush=Theme.Ink("#DECAC1"),MaxDropDownHeight=250};
   System.Windows.Automation.AutomationProperties.SetName(c,"本地模型");
   selectors.Add(c);Refresh();
   c.SelectionChanged+=(s,e)=>{
     if(changing||c.SelectedIndex<0)return;
     if(c.SelectedIndex<files.Count){VoiceOutput.Stop();Choose(files[c.SelectedIndex],true);LocalHost.Warm();return;}
     changing=true;c.SelectedIndex=files.IndexOf(Selected);changing=false;
     c.Dispatcher.BeginInvoke(new Action(()=>{
        var dialog=new Microsoft.Win32.OpenFileDialog{Title="选择兼容 ChatML、Llama 3 或 Gemma 3 对话格式的本地模型",Filter="GGUF 模型|*.gguf",CheckFileExists=true};
        if(dialog.ShowDialog(Window.GetWindow(c))!=true)return;
        if(!Usable(dialog.FileName)){MessageBox.Show("请选择有效的本地 GGUF 文件。","本地 AI");return;}
        VoiceOutput.Stop();Choose(dialog.FileName,true);LocalHost.Warm();
     }));
   };
   return c;
 }
}

internal sealed class LocalRequest {
 int current;
 bool cancelled;
 internal bool Running{get{return current!=0;}}
 internal void Cancel(){if(Running){cancelled=true;LocalHost.Cancel(current);}}
 internal async Task Say(string text,Action<string> partial,bool companion){
   current=LocalHost.Id();cancelled=false;
   try{await LocalHost.Run(new{id=current,voice=true,text,model=companion?LocalModels.CompanionModel:LocalModels.Selected,level=Atmosphere.Level},partial,()=>cancelled);}
   finally{current=0;}
 }
 internal sealed class Reply {
    public int[] lip{get;set;}
    public int speechId{get;set;}
    public int from{get;set;} public int to{get;set;}
    public bool spoken{get;set;}
    public Reply written{get;set;}
    public string error{get;set;}public string partial{get;set;}public string answer{get;set;}public bool limited{get;set;}public string model{get;set;}
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int LCMapStringEx(string locale,uint flags,string input,int count,[Out] char[] output,int size,IntPtr reserved,IntPtr sort,IntPtr option);
 internal static string Script(string input,string lang){
    if(String.IsNullOrEmpty(input)||lang!="zh-Hans"&&lang!="zh-Hant")return input;
    var output=new char[2*input.Length+16];
    bool traditional=lang=="zh-Hant";
    int n=LCMapStringEx(traditional?"zh-TW":"zh-CN",traditional?0x4000000u:0x2000000u,input,input.Length,output,output.Length,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
    return n>0?new string(output,0,n):input;
 }
 internal async Task<Reply> Send(string text,string mode,Action<string> partial,string source=null,string target=null,object history=null,bool companion=false,Action<Reply> caption=null,bool includeClock=true){
   if(Running)throw new Exception("请稍候，上一条还没完成。");
   if(mode=="ask"&&includeClock){
     var now=DateTimeOffset.Now;
     string exact=LocalClock.Answer(text,now);
     if(exact!=null){
       VoiceOutput.Stop();
       if(companion&&caption!=null){
         caption(new Reply());
         VoiceOutput.Speak(exact,delegate{},true);
       }
       return new Reply{answer=exact,model="本机时钟"};
     }
     text=LocalClock.Context(text,now);
   }
   if(mode=="translate"&&target!=null){
     bool isChinese=source=="zh-Hans"||source=="zh-Hant";
     if(source=="auto")isChinese=!System.Text.RegularExpressions.Regex.IsMatch(text,@"[\u3040-\u30ff]")&&System.Text.RegularExpressions.Regex.IsMatch(text,@"[\u4e00-\u9fff]")&&!System.Text.RegularExpressions.Regex.IsMatch(text,@"[A-Za-z]{3,}\s+[A-Za-z]{3,}");
     if(source==target||isChinese&&target.StartsWith("zh-"))return new Reply{answer=Script(text,target),model="本地文字转换"};
     if(target.StartsWith("zh-")&&(source=="ja"||source=="auto"&&System.Text.RegularExpressions.Regex.IsMatch(text,@"[\u3040-\u30ff]"))){
       string prompt="请将以下日文翻译成自然的简体中文，准确传达原文的时间和语气，只给出译文。\n";
       if(text.Length+prompt.Length<=12000){text=prompt+text;mode="ask";}
     }
   }
   string preferred=companion?LocalModels.CompanionModel:LocalModels.Selected;
   if(companion&&preferred==null)throw new Exception("未找到角色模型，请在本地 AI 中添加 Gemma 3 4B IT 模型。");
   if(preferred==null||!File.Exists(preferred))throw new Exception("未找到模型，请先添加本地 GGUF 模型。");
   VoiceOutput.Stop();
   current=LocalHost.Id();cancelled=false;
   try{
     if(companion&&caption!=null){
       if(VoiceOutput.English)EnglishSpeech.Warm();
       var job=new{id=current,mode,text,model=preferred,source,target,history,companion,narrate=!VoiceOutput.English,level=Atmosphere.Level};
       return await VoiceOutput.ReadAlong(current,job,partial,caption,()=>cancelled);
     }
     var final=await LocalHost.Run(new{id=current,mode,text,model=preferred,source,target,history,companion},v=>partial(Script(v,target)),()=>cancelled);
     final.answer=Script(final.answer,target);return final;
   }finally{current=0;}
 }
}

internal static class LocalHost {
 static readonly System.Threading.SemaphoreSlim gate=new System.Threading.SemaphoreSlim(1,1);
 static Process child;
 static int serial;
 static bool hooked,closed;
 static Task drain;
 internal static int Id(){return System.Threading.Interlocked.Increment(ref serial);}
 static void Start(){
    if(closed)throw new InvalidOperationException("应用已关闭。");
    if(child!=null&&!child.HasExited)return;
    if(child!=null)child.Dispose();
    var settings=Engine.StartInfo(new string[0],true);
    settings.Arguments="\""+Path.Combine(Engine.Root,@"tools\ai\host.cjs")+"\"";settings.RedirectStandardInput=true;
#if TEST
    settings.Arguments+=" --check-voice --pace-voice";
#endif
    child=Process.Start(settings);drain=child.StandardError.ReadToEndAsync();
    if(!hooked&&Application.Current!=null){
      Application.Current.Exit+=(s,e)=>Stop();hooked=true;
    }
 }
 internal static void Stop(){
    closed=true;
    if(child!=null)try{child.StandardInput.Close();}catch(Exception){}
 }
 static void Write(object job){
    var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(job)+"\n");
    child.StandardInput.BaseStream.Write(bytes,0,bytes.Length);child.StandardInput.BaseStream.Flush();
 }
 internal static void Cancel(int id,bool mute=false){
    if(child==null||id==0)return;
    try{Write(new{cancel=!mute,mute,id});}catch(IOException){}catch(InvalidOperationException){}
 }
 internal static void Warm(bool preloadVoice=false,bool companion=false){
#if !TEST
    var preferred=companion?LocalModels.CompanionModel:LocalModels.Selected;
    if(closed||gate.CurrentCount==0||preferred==null)return;
    try{Start();Write(new{warm=true,model=preferred,preloadVoice});}catch(Exception){}
#endif
 }
 internal static async Task<LocalRequest.Reply> Run(object job,Action<string> partial,Func<bool> cancelled,Action<LocalRequest.Reply> track=null){
    await gate.WaitAsync();
    try{
       if(cancelled())throw new OperationCanceledException("已停止。");
       Start();Write(job);var json=new JavaScriptSerializer();
       string line;
       while((line=await child.StandardOutput.ReadLineAsync())!=null){
          var msg=json.Deserialize<LocalRequest.Reply>(line);
          if(track!=null&&(msg.written!=null||msg.lip!=null||msg.spoken)){
             if(!cancelled()&&!msg.spoken)track(msg);
             continue;
          }
          if(msg.lip!=null){if(!cancelled()&&VoiceOutput.Playing)LipTrack.Set(msg.lip);continue;}
          if(msg.error!=null)throw new Exception(msg.error);
          if(msg.answer!=null)return msg;
          if(!cancelled()&&msg.partial!=null)partial(msg.partial);
       }
       throw new Exception("本地推理进程已结束，请重新发送。");
    }finally{gate.Release();}
 }
}
internal static class LipTrack {
 sealed class Clip {
   internal readonly int[] levels;
   internal readonly long start=Stopwatch.GetTimestamp();
   internal Clip(int[] samples){levels=samples;}
 }
 static volatile Clip current;
 internal static void Set(int[] samples){current=samples==null||samples.Length==0?null:new Clip(samples);}
 internal static double Value{
   get{
     Clip c=current;if(c==null)return 0;
     double pos=(Stopwatch.GetTimestamp()-c.start)*50.0/Stopwatch.Frequency;
     if(pos<0||pos>=c.levels.Length)return 0;
     int i=(int)pos;
     int x=c.levels[i],y=i+1<c.levels.Length?c.levels[i+1]:0;
     return Math.Min(1,Math.Max(0,(x+(y-x)*(pos-i))*.01));
   }
 }
}

internal static class VoiceOutput {
 static readonly string settings=Path.Combine(Engine.Root,"voice-ja-off.txt");
 static readonly string language=Path.Combine(Engine.Root,"companion-language.txt");
 internal static bool Auto=!File.Exists(settings);
 internal static bool English=EnglishSpeech.Ready;
 internal static string Language{get{return English?"英语":"日语";}}
 internal const string StyleName="轻声微倦";
 internal static string Description{get{return English?"英语朗读 · "+StyleName:Label;}}
 internal const string Label="日语朗读 · 原声 · VOICEVOX:ナースロボ＿タイプＴ（ノーマル）";
 internal static event Action Change;
 static LocalRequest player;
 static int reading;
 static Action<LocalRequest.Reply> captions;
 static MediaPlayer opening;
 internal static bool Greeting{get{return opening!=null;}}
 internal static bool Playing{get{return Greeting||player!=null||reading!=0;}}
 // The fixed line is rendered with the companion voices. It never queues
 // inference or blocks the user's first question on a cold speech worker.
 internal static bool Greet(bool replay=false){
   if(Playing||Atmosphere.Quiet||!replay&&!Auto)return false;
   string asset=Path.Combine(Engine.Root,@"app\desktop\design",English?"greeting-en":"greeting-ja");
   if(!File.Exists(asset+".wav")||!File.Exists(asset+".lip"))return false;
   try{
     var lips=Array.ConvertAll(File.ReadAllBytes(asset+".lip"),x=>(int)x);
     var clip=new MediaPlayer{Volume=Atmosphere.Level*.01};
#if TEST
     clip.IsMuted=true;
#endif
     clip.MediaOpened+=(s,e)=>{
       if(opening!=clip)return;
       LipTrack.Set(lips);clip.Play();
     };
     clip.MediaEnded+=(s,e)=>{if(opening==clip)StopGreeting();};
     clip.MediaFailed+=(s,e)=>{if(opening==clip)StopGreeting();};
     opening=clip;Refresh();
     clip.Open(new Uri(asset+".wav"));return true;
   }catch(Exception e){
     StopGreeting();
     if(!(e is IOException||e is UnauthorizedAccessException||e is InvalidOperationException||e is COMException))throw;
     return false;
   }
 }
 internal static void StopGreeting(){
   var clip=opening;
   if(clip==null)return;
   opening=null;clip.Close();LipTrack.Set(null);Refresh();
 }
 static VoiceOutput(){
    try{
      if(File.Exists(language)){
        string saved=File.ReadAllText(language).Trim();
        English=EnglishSpeech.Ready&&(saved=="en"||saved=="en-cool"||saved=="en-drowsy");
      }
    }catch(IOException){}catch(UnauthorizedAccessException){}
    Atmosphere.Changed+=()=>{if(Atmosphere.Quiet)Stop();};
 }
 static void Refresh(){if(Change!=null)Change();}
 internal static void Warm(){
   bool on=Auto&&!Atmosphere.Quiet;
   if(on&&English)EnglishSpeech.Warm();
   LocalHost.Warm(on&&!English,true);
 }
 internal static void Choose(bool english,bool on){
   Stop();English=english&&EnglishSpeech.Ready;Auto=on;
#if !TEST
   try{File.WriteAllText(language,English?"en":"ja");}catch(IOException){}catch(UnauthorizedAccessException){}
   if(on)Warm();
   try{if(on){if(File.Exists(settings))File.Delete(settings);}else File.WriteAllText(settings,"off");}catch(IOException){}catch(UnauthorizedAccessException){}
#endif
   Refresh();
 }
 internal static void Stop(){
   StopGreeting();LipTrack.Set(null);
   EnglishSpeech.Cancel();
   if(reading!=0){if(!English)LocalHost.Cancel(reading,true);EndReading(null);}
   if(player!=null){player.Cancel();player=null;Refresh();}
 }
 static void EndReading(string error){
   var done=captions;captions=null;reading=0;LipTrack.Set(null);
   if(done!=null)done(new LocalRequest.Reply{error=error});
   Refresh();
 }
 // Text completion unlocks input independently of audio. The host pipe stays
 // with this turn until playback ends or is interrupted by the next question.
 internal static Task<LocalRequest.Reply> ReadAlong(int id,object job,Action<string> partial,Action<LocalRequest.Reply> cue,Func<bool> cancelled){
   reading=id;captions=cue;Refresh();
   var answer=new TaskCompletionSource<LocalRequest.Reply>();
   Pump(id,job,partial,cue,cancelled,answer);
   return answer.Task;
 }
 static async void Pump(int id,object job,Action<string> partial,Action<LocalRequest.Reply> cue,Func<bool> cancelled,TaskCompletionSource<LocalRequest.Reply> answer){
   string error=null;
   try{
      bool english=English;
      var result=await LocalHost.Run(job,partial,cancelled,msg=>{
         if(msg.written!=null){answer.TrySetResult(msg.written);return;}
         if(reading!=id)return;
         LipTrack.Set(msg.lip);cue(msg);
      });
      if(cancelled())throw new OperationCanceledException("已停止。");
      answer.TrySetResult(result);
      if(english&&reading==id)await EnglishSpeech.Read(result.answer,msg=>{
        if(reading!=id)return;
        LipTrack.Set(msg.lip);cue(msg);
      });
   }catch(Exception ex){error=ex.Message;answer.TrySetException(ex);}
   finally{if(reading==id)EndReading(error);}
 }
 internal static async void Speak(string text,Action<string> report,bool companion=false){
    Stop();if(String.IsNullOrWhiteSpace(text))return;
    if(Atmosphere.Quiet){report("当前已静音");return;}
    bool english=companion&&English;
    string name=english?"英语":"日语";
    var p=new LocalRequest();player=p;Refresh();report("准备"+name+"朗读…");
    try{
       if(english)await EnglishSpeech.Read(text,msg=>{if(player==p){LipTrack.Set(msg.lip);report("英语朗读中");}});
       else await p.Say(text,part=>{if(player==p)report("日语朗读中");},companion);
       if(player==p)report("朗读完成");
    }catch(Exception ex){if(player==p)report(ex.Message);}
    finally{if(player==p){LipTrack.Set(null);player=null;Refresh();}}
 }
}
