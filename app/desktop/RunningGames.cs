using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;

// Only compare image paths in the current Windows session with installed games.
// Do not record the process list or read command lines. Launchers are not games.
internal static class RunningGames {
 [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint access,bool inherit,int id);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(IntPtr handle,uint flags,StringBuilder name,ref int length);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr window);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr window,int command);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr window);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out int id);
 const StringComparison Same=StringComparison.OrdinalIgnoreCase;
 static string Image(int id,StringBuilder path){
   const uint queryLimitedInformation=0x1000;
   var handle=OpenProcess(queryLimitedInformation,false,id);
   if(handle==IntPtr.Zero)return null;
   try{
     int length=path.Capacity;
     return QueryFullProcessImageName(handle,0,path,ref length)?path.ToString():null;
   }finally{CloseHandle(handle);}
 }
 internal static bool Matches(Game game,string path){
   if(String.IsNullOrEmpty(path)||path.Equals(game.Client,Same))return false;
   if(game.Manual)return path.Equals(game.Exe,Same);
   if(!path.StartsWith(game.Folder+"\\",Same))return false;
   string name=Path.GetFileName(path);
   if(!GameIndex.PlayerName(name))return false;
   if(path.Equals(game.Exe,Same))return true;
   // Store installations often launch a second binary in Binaries\Win64.
   // Never infer a match from a generic directory or a different manual EXE.
   return game.Folder.Length>3;
 }
 internal static Dictionary<string,int> Read(IEnumerable<Game> games){
   var found=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
   var candidates=games.OrderByDescending(g=>g.Folder.Length).ToArray();
   if(candidates.Length==0)return found;
   int session;
   using(var current=Process.GetCurrentProcess())session=current.SessionId;
   var buffer=new StringBuilder(2048);
   foreach(var p in Process.GetProcesses()){
     using(p)try{
       if(p.SessionId!=session)continue;
       var path=Image(p.Id,buffer);
       if(path==null)continue;
       foreach(var game in candidates){
         if(!Matches(game,path))continue;
         if(!found.ContainsKey(game.Key)||p.MainWindowHandle!=IntPtr.Zero)found[game.Key]=p.Id;
         break;
       }
     }catch(Win32Exception){}catch(InvalidOperationException){}catch(ArgumentException){}
   }
   return found;
 }
 // The process may have exited since the last poll. Recheck its identity
 // and the window owner before responding to an explicit "return" click.
 internal static bool Activate(Game game,int id){
   try{
     using(var p=Process.GetProcessById(id)){
       var window=p.MainWindowHandle;
       if(window==IntPtr.Zero||!Matches(game,Image(id,new StringBuilder(2048))))return false;
       int owner;
       if(GetWindowThreadProcessId(window,out owner)==0||owner!=id)return false;
       if(IsIconic(window))ShowWindowAsync(window,9);
       return SetForegroundWindow(window);
     }
   }catch(InvalidOperationException){}catch(Win32Exception){}catch(ArgumentException){}
   return false;
 }
}
