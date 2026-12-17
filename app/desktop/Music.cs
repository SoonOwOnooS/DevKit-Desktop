using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

internal static partial class Atmosphere {
 internal static int MusicLevel=24;
 internal static bool MusicOn=true;
 internal static string MusicError;
 internal static bool Rain;
 static readonly string[][] titles={new[]{"Lobby Time","George Street Shuffle","Easy Lemon"},new[]{"Night in Venice","Just As Soon","Cool Vibes"}};
 static readonly string[][] musicFiles={new[]{"lobby-time","george-street-shuffle","easy-lemon"},new[]{"night-in-venice","just-as-soon","cool-vibes"}};
 static readonly double[][] durations={new[]{193.2,268.30,126.38},new[]{218.15,228.10,218.41}};
 static readonly double[][] gains={new[]{.58,.53,.47},new[]{.30,1.0,1.0}};
 static int Library{get{return Rain?1:0;}}
 internal const string Artist="Kevin MacLeod";
 internal static string[] Songs{get{return titles[Library];}}
 internal static string TimeLabel(int song){return TimeSpan.FromSeconds(Math.Round(durations[Library][song])).ToString(@"m\:ss");}
 internal static void ChooseSet(bool rain){
   if(rain==Rain)return;
   Rain=rain;preferred=0;OpenSong(0);Save();
 }
 static int index,preferred;
 internal static int Song{get{return index;}}
 internal static string NowPlaying{get{return Songs[index]+"  ·  "+Artist;}}
 static string SongPath(int id){return Path.Combine(Engine.Root,@"app\desktop\design\music",musicFiles[Library][id]+".mp3");}
 internal static void ChooseSong(int id){
   if(id<0||id>=Songs.Length)return;
   preferred=id;
   MusicOn=true;OpenSong(id);Save();
 }
 static void OpenSong(int id){
   index=id;
   if(track==null)return;
   MusicError=null;fade.Stop();track.Volume=0;
   var path=SongPath(id);
   if(File.Exists(path)){track.Open(new Uri(path));Mix();}
   else{track.Close();MusicError="找不到背景音乐";}
   if(Changed!=null)Changed();
 }
 static MediaPlayer track;
 static DispatcherTimer fade;
 static double target;
 static bool ActiveMusic{get{return MusicOn&&!Quiet&&MusicLevel>0;}}
 internal static void SetMusic(int level){
   if(level>0)MusicLevel=Math.Min(level,100);
   MusicOn=level>0;Save();
 }
 internal static void StartMusic(){
   if(track!=null)return;
   track=new MediaPlayer{Volume=0};
#if TEST
   track.IsMuted=true;
#endif
   fade=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(36)};
   fade.Tick+=(s,e)=>{
     double diff=target-track.Volume;
     if(Math.Abs(diff)<.003){
       track.Volume=target;fade.Stop();return;
     }
     track.Volume+=diff*(diff<0?.34:.13);
   };
   track.MediaEnded+=(s,e)=>OpenSong((index+1)%Songs.Length);
   track.MediaFailed+=(s,e)=>{fade.Stop();MusicError="背景音乐载入失败";if(Changed!=null)Changed();};
   VoiceOutput.Change+=Mix;
   Changed+=Mix;
   Application.Current.Exit+=(s,e)=>{fade.Stop();track.Close();Changed-=Mix;VoiceOutput.Change-=Mix;};
   OpenSong(preferred);
 }
 static double LevelFor(bool speaking){return ActiveMusic?gains[Library][index]*MusicLevel*.01*(speaking?.18:1):0;}
 static void Mix(){
   if(track==null||MusicError!=null)return;
   target=LevelFor(VoiceOutput.Playing);
   // A user pause must take effect even while WPF is loading another view.
   if(target==0){fade.Stop();track.Volume=0;track.Pause();return;}
   track.Play();
   fade.Start();
 }
#if TEST
 internal static async System.Threading.Tasks.Task CheckContinuity(bool playing,Func<System.Threading.Tasks.Task> change){
   if(track==null||!track.IsMuted)throw new Exception("Missing silent music player");
   var player=track;var id=index;var start=track.Position;
   await change();
   await System.Threading.Tasks.Task.Delay(370);
   if(track!=player||MusicError!=null||index!=id||(target>0)!=playing||
      (playing?(track.Position-start).TotalSeconds<.12:Math.Abs((track.Position-start).TotalSeconds)>.05))
     throw new Exception("Pet music discontinuity "+playing+" "+start+" -> "+track.Position+" on="+MusicOn+" quiet="+Quiet+" target="+target+" volume="+track.Volume);
 }
 internal static async System.Threading.Tasks.Task CheckMusic(){
   var old=preferred;var muted=Quiet;var on=MusicOn;
   Quiet=false;MusicOn=true;StartMusic();
   ChooseSong(1);
   for(int t=0;t<60&&!track.NaturalDuration.HasTimeSpan;t++)await System.Threading.Tasks.Task.Delay(50);
   if(!track.IsMuted||MusicError!=null||Song!=1||target<=0||Math.Abs(LevelFor(true)/target-.18)>.001)throw new Exception("BGM select or voice duck");
   Quiet=true;Mix();if(target!=0||track.Volume!=0)throw new Exception("BGM mute");
   Quiet=false;SetMusic(0);if(target!=0)throw new Exception("BGM pause");
   SetMusic(MusicLevel);if(target<=0)throw new Exception("BGM resume");
   track.Position=track.NaturalDuration.TimeSpan-TimeSpan.FromMilliseconds(200);
   for(int t=0;t<90&&Song==1;t++)await System.Threading.Tasks.Task.Delay(50);
   if(Song!=2)throw new Exception("BGM next track");
   Quiet=muted;MusicOn=on;preferred=old;OpenSong(old);
   Console.WriteLine("PASS muted BGM selection, next, ducking gain, mute and pause");

   bool previousSet=Rain;
   for(int a=0;a<titles.Length;a++){
   ChooseSet(a==1);
   for(int i=0;i<Songs.Length;i++){
   var p=new MediaPlayer{IsMuted=true,Volume=0};
   try{
     bool opened=false,ended=false;
     p.MediaOpened+=(s,e)=>{opened=true;p.Position=p.NaturalDuration.TimeSpan-TimeSpan.FromMilliseconds(290);p.Play();};
     p.MediaEnded+=(s,e)=>{ended=true;p.Position=TimeSpan.Zero;p.Play();};
     p.Open(new Uri(SongPath(i)));
     for(int t=0;t<80&&!ended;t++)await System.Threading.Tasks.Task.Delay(50);
     if(!opened||!ended||Math.Abs(p.NaturalDuration.TimeSpan.TotalSeconds-durations[a][i])>2)throw new Exception("BGM decode/loop");
     await System.Threading.Tasks.Task.Delay(300);
     if(p.Position.TotalSeconds>3||p.Position.TotalSeconds<=0)throw new Exception("BGM restart");
     MusicMeter.Verify(a*3+i,durations[a][i]);
     Console.WriteLine("PASS muted BGM decode, meter and restart "+Songs[i]);
   }finally{p.Close();}
   }
   }
   ChooseSet(previousSet);preferred=old;OpenSong(old);
 }
#endif
}
