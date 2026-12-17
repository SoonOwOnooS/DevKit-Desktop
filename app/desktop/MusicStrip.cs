using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

internal sealed partial class Pad {
 const double DiscWidth=40,MinPlayerWidth=278;
 double PlayerWidth{
   get{
     // Leave space for the navigation labels when they expand again.
     double spare=main.ActualWidth-(nav.Children.Count>0?1040:842);
     return MinPlayerWidth+Math.Floor(Math.Max(0,Math.Min(142,spare*.30)));
   }
 }
 Grid player;
 StackPanel playerControls,brand;
 Border playerPaper;
 Button disc,previousTrack,playTrack,nextTrack,songList;
 TextBlock trackName,creditLine,trackNumber;
 bool musicExpanded;
 void InstallMusic(StackPanel bar,StackPanel logo){
   brand=logo;
   player=new Grid{Width=DiscWidth,Height=42,ClipToBounds=true,VerticalAlignment=VerticalAlignment.Center};
   bar.Children.Add(player);
   playerPaper=new Border{Background=Theme.Fade("#FEF6F0","#F7E5DF",26),BorderBrush=Ink("#E6C9BA"),
     BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(21),Opacity=0};
   player.Children.Add(playerPaper);
   // Anchor every control to the record. The other title-bar actions never move.
   var canvas=new Canvas{ClipToBounds=true};player.Children.Add(canvas);
   disc=Theme.Button(record,"展开播放器",blank,16,()=>ExpandMusic(!musicExpanded));
   disc.Name="PlayerDial";disc.Uid="silent";disc.Width=disc.Height=32;
   // Centre the vinyl on the semicircular end cap at every expansion width.
   double inset=(player.Height-disc.Height)*.5;
   Canvas.SetRight(disc,inset);Canvas.SetTop(disc,inset);canvas.Children.Add(disc);
   playerControls=Across(false);playerControls.Height=40;playerControls.Visibility=Visibility.Hidden;
   Canvas.SetRight(playerControls,disc.Width+inset+7);Canvas.SetTop(playerControls,1);canvas.Children.Add(playerControls);
   var lines=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,0,0,0)};
   trackName=Text("",11.8,"#573345",true);trackName.TextTrimming=TextTrimming.CharacterEllipsis;
   var meta=new DockPanel{LastChildFill=true};
   var gem=Shape("M0,3 L3,0 6,3 3,6 Z",Ink("#669D99"));gem.Width=gem.Height=6;meta.Children.Add(gem);
   trackNumber=Text("",10.4,"#90695F");trackNumber.HorizontalAlignment=HorizontalAlignment.Right;
   creditLine=Text("",10.4,"#90695F");creditLine.Margin=new Thickness(6,0,44,0);creditLine.TextTrimming=TextTrimming.CharacterEllipsis;
   meta.Children.Add(creditLine);lines.Children.Add(trackName);lines.Children.Add(meta);
   var info=new Grid();info.Children.Add(lines);info.Children.Add(trackNumber);
   songList=Theme.Button(info,"选择音乐与调节音量",blank,10,()=>Menu(disc,true));
   songList.Uid="silent";songList.Width=140;songList.Height=36;playerControls.Children.Add(songList);
   Func<string,string,Action,Button> control=(icon,title,click)=>{
      var b=Theme.Button(Theme.Icon(icon,16,"#773F51"),title,blank,14,click);
      b.Width=b.Height=27;b.Uid="silent";playerControls.Children.Add(b);return b;
   };
   previousTrack=control("prev","上一首",()=>AdvanceSong(-1));
   playTrack=control("play","播放",()=>{
     if(Atmosphere.Quiet)Atmosphere.Toggle(true);
     else Atmosphere.SetMusic(Atmosphere.MusicOn?0:Atmosphere.MusicLevel);
   });
   playTrack.Background=Theme.Fade("#713C50","#A3545D",35);
   nextTrack=control("next","下一首",()=>AdvanceSong(1));
   player.MouseRightButtonUp+=(s,e)=>{e.Handled=true;Menu(disc,true);};
   // The title bar also handles double-click, drag-to-restore and maximize.
   main.PreviewMouseDown+=(s,e)=>{if(musicExpanded&&!((UIElement)brand.Parent).IsMouseOver&&!OptionsOpen)ExpandMusic(false);};
   main.SizeChanged+=(s,e)=>{
     if(e.WidthChanged&&musicExpanded){
       player.BeginAnimation(FrameworkElement.WidthProperty,null);
       player.Width=PlayerWidth;
     }
     FitPlayer();
   };
 }
 static void AdvanceSong(int direction){
   int n=Atmosphere.Songs.Length;
   Atmosphere.ChooseSong((Atmosphere.Song+n+direction)%n);
 }
 void SyncMusic(){
   if(player==null)return;
   bool on=Atmosphere.MusicOn&&!Atmosphere.Quiet&&Atmosphere.MusicError==null;
   record.Playing(on);
   trackName.Text=Atmosphere.Songs[Atmosphere.Song];
   creditLine.Text=Atmosphere.MusicError!=null?"载入失败":Atmosphere.Quiet?"已静音":!on?"已暂停":Atmosphere.Artist;
   trackNumber.Text=(Atmosphere.Song+1).ToString("00")+"/"+Atmosphere.Songs.Length.ToString("00");
   playTrack.Content=Theme.Icon(Atmosphere.Quiet?"off":on?"pause":"play",15,"#FFF8E9");
   Tip(playTrack,Atmosphere.Quiet?"取消静音":on?"暂停背景音乐":"播放背景音乐");
   Tip(disc,(musicExpanded?"收起播放器":"展开播放器")+"  ·  "+Atmosphere.NowPlaying+"  ·  右键选曲与调节音量");
   Tip(songList,Atmosphere.NowPlaying+"  ·  选择曲目");
 }
 void FitPlayer(){
   if(player==null||main.ActualWidth<1)return;
   bool open=musicExpanded||player.Width>DiscWidth+.1;
   if(open){
     double extra=PlayerWidth-MinPlayerWidth;
     double gap=Math.Round(extra*.08),grow=Math.Round(extra*.05);
     playTrack.Margin=new Thickness(gap,0,gap,0);
     previousTrack.Width=nextTrack.Width=27+grow;
     Canvas.SetRight(playerControls,44+gap);
     songList.Margin=new Thickness(0,0,gap,0);
     songList.Width=140+extra-4*gap-2*grow;
     bool roomy=extra>=76;
     trackNumber.Margin=new Thickness(0,roomy?0:14,5,0);
     trackName.Margin=new Thickness(0,0,roomy?44:0,0);
     trackName.FontSize=11.8+extra*.009;
     creditLine.FontSize=trackNumber.FontSize=10.4+extra*.006;
   }
   if(skyButton!=null)skyButton.Visibility=open&&main.ActualWidth<842?Visibility.Collapsed:Visibility.Visible;
   bool compact=open&&nav.Children.Count>0&&main.ActualWidth<1040;
   bool icons=compact&&main.ActualWidth<917||!open&&main.ActualWidth<808;
   brand.Children[1].Visibility=compact?Visibility.Collapsed:Visibility.Visible;
   bool tight=open&&!compact&&main.ActualWidth<804;
   brand.LayoutTransform=tight?new ScaleTransform(.88,.88):Transform.Identity;
   brand.Margin=new Thickness(compact?14:tight?12:26,0,0,0);
   nav.Margin=new Thickness(compact?(icons?56:66):183,0,0,0);
   foreach(Button b in nav.Children){
     var label=b.Resources["NavText"] as TextBlock;
     if(label!=null)label.Visibility=icons?Visibility.Collapsed:Visibility.Visible;
   }
 }
 void ExpandMusic(bool on){
   if(player==null||musicExpanded==on)return;
   musicExpanded=on;
   if(on)playerControls.Visibility=Visibility.Visible;
   playerControls.IsHitTestVisible=on;
   double start=player.Width,end=on?PlayerWidth:DiscWidth;
   player.BeginAnimation(FrameworkElement.WidthProperty,null);player.Width=end;
   Action finish=()=>{
     if(on!=musicExpanded)return;
     if(!on)playerControls.Visibility=Visibility.Hidden;
     FitPlayer();
   };
   if(!Atmosphere.Still){
     var slide=new DoubleAnimation(start,end,TimeSpan.FromMilliseconds(on?265:190)){
       EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
     };
     slide.Completed+=(s,e)=>finish();
     player.BeginAnimation(FrameworkElement.WidthProperty,slide);
   }else finish();
   foreach(var item in new UIElement[]{playerPaper,playerControls}){
     double from=item.Opacity;item.BeginAnimation(OpacityProperty,null);
     item.Opacity=on?1:0;
     if(!Atmosphere.Still)item.BeginAnimation(OpacityProperty,new DoubleAnimation(from,item.Opacity,
       TimeSpan.FromMilliseconds(on?220:125)){FillBehavior=FillBehavior.Stop});
   }
   FitPlayer();SyncMusic();
 }
#if TEST
 static void PressMusic(Button button){button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));}
 internal void CheckPlayerBounds(string dir,string mode,bool withNav){
   ExpandMusic(true);main.UpdateLayout();
   var pivot=disc.TranslatePoint(new Point(disc.ActualWidth*.5,disc.ActualHeight*.5),player);
   double corner=player.ActualHeight*.5;
   if(Math.Abs(pivot.Y-corner)>1||Math.Abs(player.ActualWidth-pivot.X-corner)>1||
      disc.TranslatePoint(new Point(),player).X-nextTrack.TranslatePoint(new Point(nextTrack.ActualWidth,0),player).X<5)
     throw new Exception("Record not centred in end cap "+mode);
   double edge=player.TranslatePoint(new Point(),main).X;
   var left=withNav?nav:brand;
   if(left.TranslatePoint(new Point(left.ActualWidth,0),main).X>edge-10||playerControls.ActualWidth<195||
       songList.TranslatePoint(new Point(),player).X<0)throw new Exception("Player overlaps header "+mode+" at "+edge+" nav "+withNav+" ends "+left.TranslatePoint(new Point(left.ActualWidth,0),main).X);
   if(Math.Abs(player.ActualWidth-PlayerWidth)>1||main.ActualWidth>=1300&&songList.ActualWidth<=180||
      trackNumber.TranslatePoint(new Point(),player).X<creditLine.TranslatePoint(new Point(creditLine.ActualWidth,0),player).X+3)
     throw new Exception("Player layout did not adapt "+mode);
   if(mode=="small"||mode=="saved"||mode=="max")Desk.Snapshot((Grid)brand.Parent,dir,mode+(withNav?"-nav-music":"-music"));
   ExpandMusic(false);main.UpdateLayout();
 }
 internal async System.Threading.Tasks.Task CheckPlayer(string dir,Action escape){
    var initial=Atmosphere.Song;
    bool music=Atmosphere.MusicOn,mute=Atmosphere.Quiet;
    Atmosphere.Quiet=false;Atmosphere.SetMusic(Atmosphere.MusicLevel);
    PressMusic(disc);
    await System.Threading.Tasks.Task.Delay(110);
    if(player.Width<=DiscWidth||player.Width>=PlayerWidth)throw new Exception("Player did not slide");
    await System.Threading.Tasks.Task.Delay(240);
    if(Atmosphere.Song!=initial||!Atmosphere.MusicOn||player.Width!=PlayerWidth||!playerControls.IsVisible)
       throw new Exception("Record click interrupted song");
    double saved=popup.Width;
    foreach(double width in new[]{776,1180,1480,940,saved}){
      popup.Width=width;await System.Threading.Tasks.Task.Delay(90);main.UpdateLayout();
      if(!musicExpanded||Math.Abs(player.ActualWidth-PlayerWidth)>1||Atmosphere.Song!=initial||!Atmosphere.MusicOn)
        throw new Exception("Player changed playback or missed resize at "+width);
    }
    Console.WriteLine("PASS open player follows window width and preserves playback");
    PressMusic(nextTrack);
    if(Atmosphere.Song!=(initial+1)%Atmosphere.Songs.Length||trackName.Text!=Atmosphere.Songs[Atmosphere.Song])throw new Exception("Next song");
    PressMusic(previousTrack);if(Atmosphere.Song!=initial)throw new Exception("Previous song");
    PressMusic(playTrack);if(Atmosphere.MusicOn)throw new Exception("Player pause");
    PressMusic(playTrack);if(!Atmosphere.MusicOn)throw new Exception("Player resume");
    escape();await System.Threading.Tasks.Task.Delay(270);
    if(musicExpanded||playerControls.IsVisible||player.Width!=DiscWidth)throw new Exception("Player Escape");
    Atmosphere.Quiet=mute;Atmosphere.SetMusic(music?Atmosphere.MusicLevel:0);
    Console.WriteLine("PASS expanding record, uninterrupted playback, switch tracks, pause/resume and Escape");
 }
#endif
 internal bool MusicKey(KeyEventArgs e){
   if(!musicExpanded||OptionsOpen)return false;
   if(e.Key==Key.Escape){ExpandMusic(false);disc.Focus();return true;}
   if(!player.IsKeyboardFocusWithin)return false;
   if(e.Key==Key.Left||e.Key==Key.Right){
      if(!e.IsRepeat)AdvanceSong(e.Key==Key.Left?-1:1);
      return true;
   }
   if(e.Key==Key.Enter||e.Key==Key.Space){
     var button=Keyboard.FocusedElement as Button;
     if(button!=null&&!e.IsRepeat)button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));
     return true;
   }
   return false;
 }
}
