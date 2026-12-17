using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Automation;

internal partial class Quick {
 Grid exitLayer;
 Button stay,quit;
 IInputElement priorFocus;

 void AskExit(){
   if(exitLayer!=null||page!="home"||pad.Talking||pad.OptionsOpen)return;
   priorFocus=Keyboard.FocusedElement;
   var veil=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
   veil.GradientStops.Add(new GradientStop(Color.FromArgb(39,101,51,78),0));
   veil.GradientStops.Add(new GradientStop(Colors.Transparent,.45));
   var overlay=new Grid{Background=veil};
   overlay.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(45,GridUnitType.Star)});
   overlay.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(55,GridUnitType.Star)});
   Panel.SetZIndex(overlay,300);
   var body=new StackPanel{Margin=new Thickness(25,23,25,21)};
   var heading=new StackPanel{Orientation=Orientation.Horizontal};
   heading.Children.Add(Theme.Image("mark",29));
   var title=Theme.Text("退出莉莉娅丝？",20,"#553344",true);
   title.Margin=new Thickness(11,0,0,0);heading.Children.Add(title);body.Children.Add(heading);
   var message=Theme.Text("退出后，本次对话记录会清空。",14,"#73555B");
   message.Margin=new Thickness(1,14,0,22);body.Children.Add(message);
   var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
   body.Children.Add(actions);
   Func<string,bool,Action,Button> option=(text,primary,act)=>{
      var label=Theme.Text(text,14,primary?"#FFF9EF":"#794958",true);
      label.HorizontalAlignment=HorizontalAlignment.Center;
      Brush bg=primary?(Brush)Theme.Fade("#683F51","#914E59",20):Theme.Ink("#FFF9F4");
      var b=Theme.Button(label,text,bg,8,act);
      b.Width=93;b.Height=36;b.Margin=new Thickness(9,0,0,0);
      b.BorderBrush=Theme.Ink(primary?"#774251":"#D5B9AF");
      actions.Children.Add(b);return b;
   };
   stay=option("取消",false,()=>DismissExit(true));stay.Uid="silent";
   quit=option("退出",true,()=>{DismissExit(false);Close();});
   var card=new Border{MaxWidth=370,Margin=new Thickness(19,90,12,0),Child=body,Background=Theme.Fade("#FFFDF9","#FCF2ED",70),
     BorderBrush=Theme.Ink("#E9C8B9"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(15),
     HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Center};
   AutomationProperties.SetName(card,title.Text+" "+message.Text);
   overlay.Children.Add(card);
   overlay.PreviewMouseRightButtonDown+=(s,e)=>{e.Handled=true;DismissExit(true);};
   overlay.PreviewMouseLeftButtonDown+=(s,e)=>{if(e.OriginalSource==overlay){e.Handled=true;DismissExit(true);}};
   exitLayer=overlay;pad.ShowConfirmation(true);pad.Root.Children.Add(overlay);
   stay.Focus();
   Atmosphere.Play("open");
   if(!Atmosphere.Still)Atmosphere.Reveal(card);
 }
 void DismissExit(bool sound){
   if(exitLayer==null)return;
   pad.Root.Children.Remove(exitLayer);exitLayer=null;
   pad.ShowConfirmation(false);
   if(priorFocus!=null)Keyboard.Focus(priorFocus);
   priorFocus=null;stay=quit=null;
   if(sound)Atmosphere.Returned();
 }
 void ExitKey(KeyEventArgs e){
   e.Handled=true;
   if(e.IsRepeat)return;
   if(e.Key==Key.Escape){DismissExit(true);return;}
   if(e.Key==Key.Tab||e.Key==Key.Left||e.Key==Key.Right){
      (e.Key==Key.Right||e.Key==Key.Tab&&!quit.IsKeyboardFocused?quit:stay).Focus();
      return;
   }
   if(e.Key==Key.Enter||e.Key==Key.Space){
      var current=quit.IsKeyboardFocused?quit:stay;
      current.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,current));
   }
 }
#if TEST
 async System.Threading.Tasks.Task CheckExit(string dir){
    bool requested=false;
    System.ComponentModel.CancelEventHandler guard=(s,e)=>{requested=true;e.Cancel=true;};
    Closing+=guard;
    try{
      var live=pad.portrait;
      int previous=live.Frames;
      for(int i=0;i<75&&live.Frames<previous+2;i++)await System.Threading.Tasks.Task.Delay(20);
      int count=live.Frames,copies=live.Bridges;bool native=live.Direct;
      SendKey(Key.Escape);
      if(exitLayer==null||requested||!stay.IsVisible||Application.Current.Windows.Count!=1)throw new Exception("Esc bypassed confirmation");
      await System.Threading.Tasks.Task.Delay(240);
      if(live.Frames<=count||live.HasCover||live.Bridges!=copies||native&&!live.Direct)throw new Exception("Confirmation interrupted portrait");
      var card=(FrameworkElement)exitLayer.Children[0];
      if(card.TranslatePoint(new Point(card.ActualWidth,0),pad.Root).X>pad.Root.ActualWidth*.45)throw new Exception("Exit prompt overlaps portrait");
      Desk.Snapshot(pad.Root,dir,"exit-confirm");
      SendKey(Key.Escape);
      if(exitLayer!=null||requested)throw new Exception("Esc did not cancel");
      SendKey(Key.Escape);SendKey(Key.Enter);
      if(exitLayer!=null||requested)throw new Exception("Unsafe default choice");
      SendKey(Key.Escape);
      var cancel=new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right){RoutedEvent=Mouse.PreviewMouseDownEvent};
      exitLayer.RaiseEvent(cancel);
      if(!cancel.Handled||exitLayer!=null||requested)throw new Exception("Right click did not cancel");
      SendKey(Key.Escape);
      quit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,quit));
      await System.Threading.Tasks.Task.Delay(150);
      if(live.Bridges!=copies||native&&!live.Direct||live.HasCover)throw new Exception("Exit cancelled on a different surface");
      Console.WriteLine("PASS uninterrupted portrait during repeated exit prompts, native "+native+", frames +"+(live.Frames-count)+", copies "+(live.Bridges-copies));
      if(!requested||exitLayer!=null||!IsVisible)throw new Exception("Exit ignored close guard");
      Console.WriteLine("PASS Esc confirmation, safe default, right click, confirmed exit respects close guard");
    }finally{Closing-=guard;}
 }
#endif
}
