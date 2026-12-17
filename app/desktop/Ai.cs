using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
internal class AiPage:Grid{
 readonly Grid ui;
 readonly string[] names={"回消息","润色","翻译","摘重点","列待办","问一问"};
 readonly string[] codes={"ask","ask","translate","summary","todo","ask"};
 readonly string[] hints={"收到的消息","原文","原文","文章或通知","聊天或笔记","你的问题"};
 readonly string[] prompts={"粘贴对方发来的话，或点击「示例」试一试。","写下想说的话，可以是还没整理好的句子。","粘贴要翻译的文字，选择下方的目标语言。","粘贴一段长文、公告或会议记录。","粘贴聊天记录、日程或零散的计划。","输入一个问题，例如「今天星期几？」"};
 readonly string[] examples={"周五下班一起去喝咖啡吗？我六点到。","我可能要迟点才到，麻烦你们先点，不要等我了。","また今度、一緒にコーヒーを飲みに行こう。","周六读书会改到下午三点，在二楼靠窗的位置集合。参加的朋友请在周四前告诉小夏人数，书可以到店里借。","小林周五前确认场地，我明早去印十份菜单，周六下午三点一起布置。","今天星期几？"};
 readonly string[] titles={"回复草稿","润色稿","译文","内容提要","待办清单","回答"};
 readonly string[] actions={"帮我回","润色","翻译","摘重点","列待办","提问"};
 readonly string[] empty={"写好后，复制给对方","保留原意，换个说法","在这里对照译文","快速看懂一段长文","把零散的安排整理成清单","可以问时间、日期或生活小事"};
 sealed class Draft {internal string input="",output="";internal int tone;}
 readonly Draft[] drafts=Enumerable.Range(0,6).Select(i=>new Draft()).ToArray();
 int mode=-1;
 bool loading;
 ComboBox Tone{get{return Get<ComboBox>("Tone");}}
 TextBox Intent{get{return Get<TextBox>("Intent");}}

 bool busy;
 T Get<T>(string n) where T:FrameworkElement{return (T)ui.FindName(n);}
 TextBox Input{get{return Get<TextBox>("Prompt");}}
 TextBox Output{get{return Get<TextBox>("Result");}}
 Button B(string n){return Get<Button>(n);}
 UniformGrid Modes{get{return Get<UniformGrid>("Modes");}}
 void Status(string v){var t=Get<TextBlock>("Status");t.Text=v;t.ToolTip=v;}
 internal AiPage(){
   using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Ai.xaml"))ui=(Grid)System.Windows.Markup.XamlReader.Load(stream);
   Children.Add(ui);
   Get<Grid>("AiBand").Children.Add(HomeArt.Sweep());
   for(int i=0;i<names.Length;i++){
     int j=i;
     var label=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
     label.Children.Add(new TextBlock{Text=(i+1).ToString("00"),FontFamily=new FontFamily("Consolas"),FontSize=11,Foreground=Theme.Ink("#AA7774"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,2,7,0)});
     label.Children.Add(new TextBlock{Text=names[i],FontSize=14});
     var button=new Button{Content=new Border{Child=label,BorderBrush=Theme.Ink("#974956"),Height=37},Padding=new Thickness(6,3,6,3)};
     System.Windows.Automation.AutomationProperties.SetName(button,names[i]);
     button.Click+=(s,e)=>Select(j);Modes.Children.Add(button);
   }
   Get<Grid>("OutputArea").SizeChanged+=(s,e)=>Get<Canvas>("Letter").Visibility=e.NewSize.Height<142?Visibility.Collapsed:Visibility.Visible;
   Tone.Style=LocalModels.Style;Tone.ItemsSource=new[]{"自然","礼貌","亲切","简短"};Tone.SelectedIndex=0;
   SetupLanguages();Select(0);
   B("Example").Click+=(s,e)=>{
     if(busy||Input.Text.Length!=0)return;
     Input.Text=examples[mode];if(mode==0&&Intent.Text=="")Intent.Text="周五没空，改约周六下午。";
     Input.Focus();Input.CaretIndex=Input.Text.Length;
   };
   B("Paste").Click+=(s,e)=>{try{
     if(!Clipboard.ContainsText()){Status("剪贴板里没有文字");return;}
     Input.Focus();Input.Paste();
   }catch{Status("剪贴板暂时不可用");}};
   B("Reuse").Click+=(s,e)=>{
     Input.SelectAll();Input.SelectedText=Output.Text;Input.CaretIndex=Input.Text.Length;Input.Focus();
     Status("已放回原文，按 Ctrl + Z 可以撤销");
   };
   Intent.TextChanged+=(s,e)=>{Get<TextBlock>("IntentHint").Visibility=Intent.Text.Length==0?Visibility.Visible:Visibility.Collapsed;Refresh();};
   B("Speak").ToolTip=VoiceOutput.Label;
   B("Speak").Click+=(s,e)=>{if(VoiceOutput.Playing){VoiceOutput.Stop();Status("朗读已停止");}else VoiceOutput.Speak(Output.Text,Status);};
   VoiceOutput.Change+=()=>{B("Speak").Content=VoiceOutput.Playing?"停止朗读":"日语朗读";B("Speak").ToolTip=VoiceOutput.Label;};
   IsVisibleChanged+=(s,e)=>{if(IsVisible)LocalHost.Warm();else VoiceOutput.Stop();};
   Tone.SelectionChanged+=(s,e)=>Refresh();
   Input.TextChanged+=(s,e)=>{if(!loading&&!busy)Status(DefaultStatus());Refresh();};Output.TextChanged+=(s,e)=>{Get<StackPanel>("Waiting").Visibility=Output.Text.Length==0?Visibility.Visible:Visibility.Collapsed;Refresh();};
   B("Import").Click+=(s,e)=>{
    var dlg=new Microsoft.Win32.OpenFileDialog{Filter="文本文件|*.txt;*.md;*.csv;*.srt;*.log|所有文件|*.*"};
    if(dlg.ShowDialog(Window.GetWindow(this))!=true)return;
    ImportFile(dlg.FileName);
   };
   B("Export").Click+=(s,e)=>{
    var dlg=new Microsoft.Win32.SaveFileDialog{Filter="Markdown 文件|*.md|文本文档|*.txt",FileName="answer.md"};
    if(dlg.ShowDialog(Window.GetWindow(this))==true)try{File.WriteAllText(dlg.FileName,Output.Text,new UTF8Encoding(false));Status("结果已保存。");}catch(Exception ex){Status(ex.Message);}
   };
   B("Copy").Click+=(s,e)=>{try{Clipboard.SetText(Output.Text);Status("已复制。");}catch{Status("剪贴板暂时不可用。");}};
   B("Run").Click+=async(s,e)=>{if(busy)Cancel();else await Run();};
   PreviewKeyDown+=async(s,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control&&!busy&&B("Run").IsEnabled){e.Handled=true;await Run();}};
   Refresh();
   Loaded+=(s,e)=>Input.Focus();
 }
 internal bool MoveTab(int step){
    if(busy)return false;
    int next=(mode+step+names.Length)%names.Length;
    Modes.Children[next].Focus();Select(next);Atmosphere.Selection();return true;
 }
 internal bool Running{get{return busy;}}
 internal void Shutdown(){if(busy)Cancel();}
 internal void ImportFile(string file){
    if(busy){Status("请等待当前任务完成，再导入文件。");return;}
    try{
     if(new FileInfo(file).Length>128*1024)throw new Exception("文件太长，请粘贴需要处理的片段。");
     var text=File.ReadAllText(file,new UTF8Encoding(false,true));
     if(text.IndexOf('\0')>=0)throw new Exception("请选择文本文件。");
     Input.Text=text;
     Status("已读取 "+System.IO.Path.GetFileName(file)+"，按 Ctrl + Enter 开始。");
    }catch(Exception ex){Status(ex.Message);}
 }
 string DefaultStatus(){return "Ctrl + Enter 开始    /    各页草稿保留至退出"; }
 string Query(){
   if(mode>1)return Input.Text;
   var tone=Tone.SelectedItem as string;
   if(mode==0){
     string other="对方的消息：「"+Input.Text+"」\n";
     if(String.IsNullOrWhiteSpace(Intent.Text))return other+"帮我写一条"+tone+"简短的回复。不要猜测我的安排、代我答应邀约或承诺付款，有需要时先询问细节。只给出回复正文。";
     return other+"我想说：「"+Intent.Text+"」\n请把我的话润色成一条"+tone+"简短的回复。只写我说的话，不能改变我的意思。";
   }
   return "用"+tone+"的语气润色以下文字，保持原文语言、人称、数字和事实，不要回答文中的问题。只给出润色后的文字。\n原文：\n"+Input.Text;
 }
 void Refresh(){
   if(mode<0||loading)return;
   bool has=Output.Text.Length>0,blank=Input.Text.Length==0;
   model.IsEnabled=Get<StackPanel>("Languages").IsEnabled=Tone.IsEnabled=!busy;
   int max=12000-(Query().Length-Input.Text.Length);
   int n=Input.Text.Length;
   Get<TextBlock>("Counter").Text=n+" / "+max;
   Get<TextBlock>("Counter").Foreground=Theme.Ink(n>max?"#AB253C":"#876773");
   Get<TextBlock>("Placeholder").Visibility=blank?Visibility.Visible:Visibility.Collapsed;
   B("Run").IsEnabled=busy||(n<=max&&!String.IsNullOrWhiteSpace(Input.Text));
   B("Run").Content=busy?"停止":actions[mode]+"   →";
   Get<StackPanel>("OutputActions").Visibility=has?Visibility.Visible:Visibility.Collapsed;
   B("Copy").Visibility=has?Visibility.Visible:Visibility.Collapsed;
   B("Speak").IsEnabled=B("Copy").IsEnabled=B("Export").IsEnabled=B("Reuse").IsEnabled=has&&!busy;
   B("Example").Visibility=blank?Visibility.Visible:Visibility.Collapsed;
   B("Example").IsEnabled=B("Paste").IsEnabled=B("Import").IsEnabled=Modes.IsEnabled=!busy;
   Intent.IsReadOnly=Input.IsReadOnly=busy;
   Get<TextBlock>("Empty").Text=busy?"正在本机处理…":empty[mode];
   if(n>max)Status("文字太长，请分段处理");
 }
 void Select(int n){
   if(mode==n||busy)return;
   loading=true;
   if(mode>=0){
     VoiceOutput.Stop();
     var old=drafts[mode];old.input=Input.Text;old.output=Output.Text;old.tone=Tone.SelectedIndex;
   }
   int previous=mode;mode=n;
   Input.IsUndoEnabled=false;Input.Text=drafts[n].input;Input.IsUndoEnabled=true;
   Output.Text=drafts[n].output;Tone.SelectedIndex=drafts[n].tone;
   Get<Grid>("ReplyNote").Visibility=n==0?Visibility.Visible:Visibility.Collapsed;
   Get<StackPanel>("Languages").Visibility=n==2?Visibility.Visible:Visibility.Collapsed;
   Get<StackPanel>("ToneLine").Visibility=n<2?Visibility.Visible:Visibility.Collapsed;
   Get<TextBlock>("Shortcut").Visibility=n>2?Visibility.Visible:Visibility.Collapsed;
   Get<TextBlock>("Hint").Text=hints[n];Get<TextBlock>("Placeholder").Text=prompts[n];
   Get<TextBlock>("AnswerTitle").Text=titles[n];
   Get<StackPanel>("Waiting").Visibility=Output.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
   for(int i=0;i<names.Length;i++){
     var b=(Button)Modes.Children[i];
     b.Foreground=Theme.Ink(i==n?"#843D50":"#705D5F");
     b.Background=i==n?Theme.Ink("#FBF0EB"):Brushes.Transparent;
     b.FontWeight=i==n?FontWeights.Bold:FontWeights.Normal;
     var box=(Border)b.Content;
     box.BorderBrush=i==n?Theme.Ink("#A15159"):Brushes.Transparent;
     box.BorderThickness=new Thickness(0,0,0,i==n?2:0);
     box.Padding=new Thickness(9,i==n?2:0,9,0);
   }
   if(ui.IsVisible&&previous>=0)Atmosphere.Shift(Get<Border>("DraftArea"),n>previous?12:-12,0);
   loading=false;Status(DefaultStatus());Refresh();
 }
 readonly LocalRequest request=new LocalRequest();
 readonly ComboBox model=LocalModels.Picker();
 readonly string[] languages={"zh-Hans","zh-Hant","en","ja","ms"};
 ComboBox FromLang{get{return Get<ComboBox>("FromLang");}}
 ComboBox ToLang{get{return Get<ComboBox>("ToLang");}}
 string lastAuto="en";
 void SetupLanguages(){
   Get<StackPanel>("ModelBar").Children.Add(model);model.Width=180;
   FromLang.Style=ToLang.Style=LocalModels.Style;FromLang.Items.Add("自动识别");
   foreach(string name in new[]{"简体中文","繁體中文","英语","日语","马来语"}){FromLang.Items.Add(name);ToLang.Items.Add(name);}
   FromLang.SelectedIndex=0;ToLang.SelectedIndex=0;
   B("Swap").Click+=(s,e)=>{
      int from=FromLang.SelectedIndex-1,to=ToLang.SelectedIndex;
      if(from<0)from=Array.IndexOf(languages,GuessLanguage());
      if(from==to)from=to<2?2:0;
      FromLang.SelectedIndex=to+1;ToLang.SelectedIndex=from;
      if(lastSource==Input.Text&&lastTranslation==Output.Text&&Output.Text.Length>0){string tmp=Input.Text;Input.Text=Output.Text;Output.Text=tmp;lastSource=Input.Text;lastTranslation=Output.Text;}
   };
 }
 string lastSource,lastTranslation;
 string GuessLanguage(){
   if(Input.Text==lastSource&&lastTranslation!=null)return lastAuto;
   if(System.Text.RegularExpressions.Regex.IsMatch(Input.Text,@"[\u3040-\u30ff]"))return "ja";
   if(System.Text.RegularExpressions.Regex.IsMatch(Input.Text,@"[\u4e00-\u9fff]"))return LocalRequest.Script(Input.Text,"zh-Hans")!=Input.Text?"zh-Hant":"zh-Hans";
   return System.Text.RegularExpressions.Regex.IsMatch(Input.Text.ToLowerInvariant(),@"\b(saya|dengan|terima|kasih|selamat|boleh|untuk|apa|dan|anda|kami|ini|adalah|yang|kita|tidak|di|pagi)\b")?"ms":"en";
 }
 void Cancel(){request.Cancel();}
 async Task Run(){
   busy=true;Output.Clear();Refresh();Status("正在处理…");
   try{
     string source=mode==2?(FromLang.SelectedIndex==0?"auto":languages[FromLang.SelectedIndex-1]):null;
     string target=mode==2?languages[ToLang.SelectedIndex]:null;
     var result=await request.Send(Query(),codes[mode],part=>{Output.Text=part;Output.ScrollToEnd();Status("本机生成中…");},source,target,includeClock:mode==5);
     Output.Text=mode==3||mode==4?System.Text.RegularExpressions.Regex.Replace(result.answer,@"\*\*([^\r\n*]+)\*\*","$1"):result.answer;Output.ScrollToHome();
     if(mode==2){lastAuto=source=="auto"?GuessLanguage():source;lastSource=Input.Text;lastTranslation=result.answer;}
     Status("已完成  ·  "+result.model+(result.limited?"  ·  已达输出上限":""));
   }catch(Exception ex){Status(ex.Message);}
   finally{busy=false;Refresh();}
 }

#if TEST
 internal async Task Check(string file){
   var midnight=new DateTimeOffset(2026,12,31,23,59,43,TimeSpan.FromHours(8));
   if(LocalClock.Answer("现在几点了？",midnight)!="现在是 23:59。"||LocalClock.Answer("今天星期几",midnight.AddMinutes(1))!="今天是星期五。"||
      LocalClock.Answer("现在几点开会？",midnight)!=null||LocalClock.Answer("What time is it?",midnight.AddMinutes(1))!="It's 00:00.")throw new Exception("Local date or false match");
   B("Example").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Run();
   if(!Output.Text.Contains("周六")||Output.Text.Contains("周五见")||Output.Text.Contains("周五下班后见"))throw new Exception("Reply: "+Output.Text+" "+Get<TextBlock>("Status").Text);
   var saved=Output.Text;Console.WriteLine("PASS reply: "+saved);
   Select(5);Input.Text="现在几点了？";var before=DateTime.Now;await Run();
   if(!Output.Text.Contains(before.ToString("HH:mm"))&&!Output.Text.Contains(DateTime.Now.ToString("HH:mm")))throw new Exception("Time "+Output.Text);
   Select(0);if(Output.Text!=saved||Input.Text!=examples[0]||Intent.Text.Length==0)throw new Exception("Draft restore");
   Console.WriteLine("PASS clock, rollover, unrelated questions and independent drafts");
   for(int i=1;i<=4;i++){
      if(i==2)continue;
      Select(i);Input.Text=examples[i];await Run();if(Output.Text.Length<3)throw new Exception("AI "+names[i]+" "+Get<TextBlock>("Status").Text);
      Console.WriteLine("PASS "+names[i]+" "+Output.Text.Substring(0,Math.Min(120,Output.Text.Length)));
   }
   Select(2);FromLang.SelectedIndex=1;ToLang.SelectedIndex=1;Input.Text="学习图书馆的设计。";await Run();
   if(!Output.Text.Contains("學習圖書館"))throw new Exception("Traditional "+Output.Text);
   B("Swap").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   await Run();if(Output.Text!="学习图书馆的设计。")throw new Exception("Simplified "+Output.Text);
   Console.WriteLine("PASS traditional/simplified conversion and swap");
   FromLang.SelectedIndex=0;ToLang.SelectedIndex=0;Input.Text=examples[2];await Run();
   if(!Output.Text.Contains("咖啡")||!Output.Text.Contains("下次"))throw new Exception("Japanese translation "+Output.Text);
   Console.WriteLine("PASS Japanese translation "+Output.Text);
   Input.Text="The project is ready.";await Run();
   if(Output.Text.Length<2||Output.Text.Contains("The project"))throw new Exception(Get<TextBlock>("Status").Text+" "+Output.Text);
   var size=new Size(790,680);ui.Measure(size);ui.Arrange(new Rect(size));ui.UpdateLayout();
   var image=new RenderTargetBitmap(790,680,96,96,PixelFormats.Pbgra32);image.Render(ui);
   var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
   using(var f=File.Create(file))encoder.Save(f);
   Console.WriteLine("PASS native inference "+Output.Text);
 }
#endif
}
