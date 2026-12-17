using System;
using System.Globalization;
using System.Text.RegularExpressions;

internal static class LocalClock {
 static readonly CultureInfo zh=CultureInfo.GetCultureInfo("zh-CN");
 internal static string Context(string text,DateTimeOffset now){
   // Keep short follow-ups short enough for the companion's context lookup.
   string stamp=now.ToString("yyyy-MM-dd ddd HH:mm",zh);
   string suffix="\n[本机 "+stamp+"]";
   if(text.Length+suffix.Length>12000)return text;
   return text+suffix;
 }
 internal static string Answer(string input,DateTimeOffset now){
   if(input.Length>90)return null;
   string q=Regex.Replace(input.Trim().ToLowerInvariant(),@"[\s，,。？！!?、～~]+","").TrimEnd('呀','啊','呢','啦','嘛','吗','吧');
   string hhmm=now.ToString("HH:mm",CultureInfo.InvariantCulture);
   q=Regex.Replace(q,@"^(?:莉莉娅丝|请问|问一下|我想知道|你知道|能不能告诉我|能告诉我|麻烦告诉我|告诉我|看一下|帮我看看|报一下)+","");
   if(Regex.IsMatch(q,@"^(?:现在|当前|此刻)?(?:是)?几点几分几秒$"))return "现在是 "+now.ToString("HH:mm:ss",CultureInfo.InvariantCulture)+"。";
   if(Regex.IsMatch(q,@"^(?:现在|当前|此刻|本地|电脑|你那里|你那边|你|今天|的|是)*(?:几点(?:钟|了|几分|钟了)?|什么时间|时间(?:是多少|是什么|多少|报时)?|报时)$"))
     return "现在是 "+hhmm+"。";
   var date=Regex.Match(q,@"^(?:现在|那)?(今天|明天|后天|昨天|今日)?(?:的|是)?(星期几|周几|礼拜几|几号|几月几号|几月几日|几号星期几|几月几号星期几|日期|什么日期|日期是什么|几月几日星期几)$");
   if(date.Success){
     string day=date.Groups[1].Value;
     var d=now.AddDays(day=="明天"?1:day=="后天"?2:day=="昨天"?-1:0);
     return (day==""?"今天":day)+"是"+d.ToString(Regex.IsMatch(date.Groups[2].Value,@"^(星期几|周几|礼拜几)$")?"dddd":"yyyy年M月d日，dddd",zh)+"。";
   }
   if(Regex.IsMatch(q,@"^(?:(?:can|could)you(?:please)?tellme)?(?:whattimeisit|what(?:is|'?s)(?:the)?(?:current|local)?time|time)(?:now|rightnow|please)?$"))return "It's "+hhmm+".";
   if(Regex.IsMatch(q,@"^(?:whatdayisit|what(?:'s|is)thedate)(?:today)?$"))return "Today is "+now.ToString("dddd, MMMM d, yyyy",CultureInfo.GetCultureInfo("en-US"))+".";
   if(Regex.IsMatch(q,@"^(?:今は?)?何時(?:ですか)?$"))return "今は"+now.ToString("H時m分",CultureInfo.InvariantCulture)+"です。";
   if(Regex.IsMatch(q,@"^(?:今日は?)?何(?:曜日|日)(?:ですか)?$"))return now.ToString("今日はM月d日、ddddです。",CultureInfo.GetCultureInfo("ja-JP"));
   return null;
 }
}
