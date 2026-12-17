using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

internal sealed partial class DesktopPet {
 Window pane;
 Forms.NotifyIcon tray;
 Drawing.Icon trayIcon;
 bool passing;
 bool Floating{get{return pane!=null;}}
 internal bool ChatOpen{get{return pane!=null&&pane.Content is Companion;}}
 bool MenuOpen{get{return pane!=null&&!ChatOpen;}}
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]static extern IntPtr GetStyle(IntPtr hwnd,int index);
 [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")]static extern IntPtr SetStyle(IntPtr hwnd,int index,IntPtr value);
 void PassThrough(bool on){
   if(dead||on==passing||on&&tray==null)return;
   var h=new WindowInteropHelper(this).Handle;
   const long transparent=0x20L;
   long value=GetStyle(h,-20).ToInt64();
   SetStyle(h,-20,new IntPtr(on?value|transparent:value&~transparent));
   passing=(GetStyle(h,-20).ToInt64()&transparent)!=0;
   if(tray!=null)tray.Text=passing?"莉莉娅丝 · 单击恢复鼠标交互":"莉莉娅丝 · 单击返回工作台，右键打开菜单";
   if(passing)Dismiss();
 }
 void InstallTray(){
#if TEST
   if(testHidden)return;
#endif
   try{
     trayIcon=Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
     if(trayIcon==null)return;
     tray=new Forms.NotifyIcon{Icon=trayIcon,Text="莉莉娅丝 · 单击返回工作台，右键打开菜单",Visible=true};
     tray.MouseClick+=(sender,e)=>Dispatcher.BeginInvoke(new Action(()=>{
       if(dead)return;
       if(passing){RestorePet();PassThrough(false);Menu();}
       else if(e.Button==Forms.MouseButtons.Left)shell.LeavePet();
       else if(e.Button==Forms.MouseButtons.Right)Menu();
     }));
   }catch(Exception){DisposeTray();}
 }
 void DisposeTray(){
   if(tray!=null){tray.Visible=false;tray.Dispose();tray=null;}
   if(trayIcon!=null){trayIcon.Dispose();trayIcon=null;}
 }
 void PlacePane(){
   if(!Floating)return;
   var area=Work(BodyCenter);
   var x=body.Left-pane.Width-10;
   if(x<area.Left)x=body.Right+10;
   pane.Left=Limit(x,area.Left+4,area.Right-pane.Width-4);
   pane.Top=Limit(BodyCenter.Y-pane.Height*.5,area.Top+4,area.Bottom-pane.Height-4);
#if TEST
   if(testHidden){pane.Left=-5800;pane.Top=-2900;}
#endif
 }
 void Dismiss(){
   if(!Floating)return;
   var old=pane;bool chat=ChatOpen;pane=null;old.Content=null;
   if(chat)shell.pad.PutChat();
   old.Close();
 }
 void RevealPane(FrameworkElement content,double w,double h){
   var area=Work(BodyCenter);
   var host=pane=new Window{Owner=this,Title="莉莉娅丝",WindowStyle=WindowStyle.None,
     ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,
     AllowsTransparency=true,Background=null,Topmost=Topmost,Opacity=1,
     Width=Math.Min(w,area.Width-12),Height=Math.Min(h,area.Height-12),Content=content};
   Night.Initialize(host);
   host.PreviewKeyDown+=(s,e)=>{
     if(content is Companion&&((Companion)content).GameKey(e)){e.Handled=true;return;}
     if(e.Key==Key.Escape){e.Handled=true;if(!e.IsRepeat&&(!(content is Companion)||!((Companion)content).BackGame()))Dismiss();}
     else if(e.Key==Key.Tab&&MenuOpen){e.Handled=true;shell.ActivateRoute("--all",null,true);}
   };
   host.PreviewMouseRightButtonDown+=(s,e)=>{
     if(content is Companion&&((Companion)content).BackGame()){e.Handled=true;return;}
     for(DependencyObject a=e.OriginalSource as DependencyObject;a!=null&&a!=host;a=a is Visual?VisualTreeHelper.GetParent(a):LogicalTreeHelper.GetParent(a)){
        var field=a as TextBox;if(field!=null&&(!field.IsReadOnly||field.SelectionLength!=0))return;
     }
     e.Handled=true;Dismiss();
   };
   host.Closing+=(s,e)=>{if(pane==host&&!dead){e.Cancel=true;Dispatcher.BeginInvoke(new Action(()=>{if(pane==host)Dismiss();}));}};
   host.Deactivated+=(s,e)=>{if(host==pane&&MenuOpen)Dispatcher.BeginInvoke(new Action(()=>{if(pane==host&&!host.IsActive&&!IsActive)Dismiss();}));};
   PlacePane();
#if TEST
   if(testHidden)host.ShowActivated=false;
#endif
   host.Show();if(host.ShowActivated)host.Activate();
   Atmosphere.Reveal(content);
 }
 internal void Ask(){
   if(dead||!ready)return;
   if(ChatOpen){pane.Activate();return;}
   Dismiss();
   var c=shell.pad.TakeChat(Dismiss);
   try{RevealPane(c,375,434);c.OpenChat();}
   catch{shell.pad.PutChat();throw;}
 }
 void Menu(){
   if(dead||!ready)return;
   RestorePet();
   if(!MenuOpen){Dismiss();details=false;RevealPane(PetActions(),OrbitWidth,OrbitHeight);}
   else{pane.Content=details?MenuCard():PetActions();PlacePane();pane.Activate();}
 }

}

