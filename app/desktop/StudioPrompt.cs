using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

internal sealed class StudioPrompt {
 internal enum Choice {Cancel,Discard,Save}
 internal readonly Grid View;
 Choice result;
 readonly Window dialog;
 T Part<T>(string name) where T:FrameworkElement{return (T)View.FindName(name);}
 internal StudioPrompt(Window owner,string file,bool opening,bool busy){
   using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("StudioPrompt.xaml"))View=(Grid)XamlReader.Load(stream);
   dialog=new Window{Content=View,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Background=Brushes.Transparent,AllowsTransparency=true,ShowInTaskbar=false,SizeToContent=SizeToContent.WidthAndHeight,WindowStartupLocation=WindowStartupLocation.CenterOwner,Title=busy?"任务进行中":"保存工程修改"};
   if(owner!=null&&owner.IsVisible)dialog.Owner=owner;
   Part<Border>("Logo").Child=Theme.Image("mark",25);
   var banner=Part<Border>("Banner");
   banner.Background=new ImageBrush(Theme.Art("bar")){Stretch=Stretch.UniformToFill};
   banner.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)dialog.DragMove();};
   var keep=Part<Button>("Keep");var discard=Part<Button>("Discard");var save=Part<Button>("Save");
   Part<TextBlock>("Body").Text="「"+file+"」还有未保存的修改。"+(opening?"打开其他工程":"关闭窗口")+"前，可以另存一份完整工程。";
   if(opening)save.Content="另存并打开";
   if(busy){
     Part<TextBlock>("Title").Text="任务还在进行中";
     Part<TextBlock>("Area").Text="任务提醒";
     Part<TextBlock>("Body").Text="请等当前任务完成后再关闭窗口。";
     discard.Visibility=save.Visibility=Visibility.Collapsed;keep.Content="返回";keep.Margin=new Thickness(0);
   }
   dialog.Loaded+=(s,e)=>keep.Focus();
   keep.Click+=(s,e)=>dialog.Close();
   Part<Button>("Dismiss").Click+=(s,e)=>dialog.Close();
   save.Click+=(s,e)=>{result=Choice.Save;dialog.Close();};
   discard.Click+=(s,e)=>{result=Choice.Discard;dialog.Close();};
   dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;dialog.Close();}};
   dialog.PreviewMouseRightButtonDown+=(s,e)=>{e.Handled=true;dialog.Close();};
 }
 internal Choice Ask(){dialog.ShowDialog();return result;}
 internal static void Busy(Window owner){new StudioPrompt(owner,"",false,true).Ask();}
}
internal sealed partial class Studio {
#if TEST
 internal Func<bool,StudioPrompt.Choice> testChoice;
 internal Func<Microsoft.Win32.SaveFileDialog,bool> testPick;
#endif
 StudioPrompt.Choice ConfirmLeave(bool opening){
#if TEST
   if(testChoice!=null)return testChoice(opening);
#endif
   return new StudioPrompt(window,info.name,opening,false).Ask();
 }
 bool PickSave(Microsoft.Win32.SaveFileDialog dialog){
#if TEST
   if(testPick!=null)return testPick(dialog);
#endif
   return dialog.ShowDialog(window)==true;
 }

 bool CanLeave(string next=null){
   CommitEffect();
   if(!dirty)return true;
   var result=ConfirmLeave(next!=null);
   if(result==StudioPrompt.Choice.Save){
     // Let WPF finish cancelling the pending close before opening the file picker.
     ui.Dispatcher.BeginInvoke(new Action(async()=>{
       await Save("project");
       if(dirty)return;
       if(next==null)window.Close();else await Load(next);
     }));
   }
   return result==StudioPrompt.Choice.Discard;
 }
}
