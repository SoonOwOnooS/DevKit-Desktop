using System;
using System.IO;
using System.IO.Pipes;
using System.Diagnostics;
using System.Security.Principal;
using System.Security.AccessControl;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

// Route shortcuts within this Windows sign-in session to the current window.
internal sealed class SingleSession:IDisposable {
 readonly SecurityIdentifier user=WindowsIdentity.GetCurrent().User;
 readonly string name;
 readonly Mutex gate;
 readonly bool first;
 readonly object sync=new object();
 NamedPipeServerStream listener;
 volatile bool closed;
 internal SingleSession(){
   name="DevKit-"+user.Value+"-"+Process.GetCurrentProcess().SessionId;
   gate=new Mutex(true,@"Local\"+name,out first);
 }
 internal int Run(Application app,string[] args){
   string key=args.Length>0?args[0]:"--quick";
   if(key!="--studio"&&key!="--ai"&&key!="--all"&&key!="--games"&&key!="--pet")key="--quick";
   string file=key=="--studio"&&args.Length>1?Path.GetFullPath(args[1]):"";
   if(!first){
     try{
       using(var client=new NamedPipeClientStream(".",name,PipeDirection.Out,PipeOptions.None,TokenImpersonationLevel.Identification)){
         client.Connect(4000);
         using(var writer=new BinaryWriter(client,Encoding.UTF8)){writer.Write(key);writer.Write(file);writer.Flush();}
       }
       return 0;
     }catch(IOException){return 1;}catch(TimeoutException){return 1;}
   }
   var shell=new Quick();
   shell.Loaded+=(s,e)=>Atmosphere.StartMusic();
   var thread=new Thread(()=>Listen(shell)){IsBackground=true};thread.Start();
   if(key=="--pet"){
     app.MainWindow=shell;
     app.Dispatcher.BeginInvoke(new Action(()=>shell.ActivateRoute(key,file,false)));
     return app.Run();
   }
   if(key=="--studio")shell.SourceInitialized+=(s,e)=>shell.ActivateRoute(key,file,false);
   else shell.Loaded+=(s,e)=>shell.ActivateRoute(key,file,false);
   return app.Run(shell);
 }
 void Listen(Quick shell){
   var acl=new PipeSecurity();acl.SetAccessRuleProtection(true,false);
   acl.AddAccessRule(new PipeAccessRule(user,PipeAccessRights.FullControl,AccessControlType.Allow));
   while(!closed){
     try{
       using(var server=new NamedPipeServerStream(name,PipeDirection.In,1,PipeTransmissionMode.Byte,PipeOptions.None,4096,4096,acl)){
         lock(sync){if(closed)return;listener=server;}
         server.WaitForConnection();
         using(var reader=new BinaryReader(server,Encoding.UTF8)){
           string key=reader.ReadString(),file=reader.ReadString();
           if(key!="--quick"&&key!="--all"&&key!="--games"&&key!="--ai"&&key!="--studio"&&key!="--pet")continue;
           if(key!="--studio"||file.Length>32768||file.StartsWith(@"\\")||!Path.IsPathRooted(file))file="";
           shell.Dispatcher.BeginInvoke(new Action(()=>shell.ActivateRoute(key,file,true)));
         }
       }
     }catch(ObjectDisposedException){return;}catch(IOException){if(!closed)Thread.Sleep(25);}
      catch(ArgumentException){}catch(UnauthorizedAccessException){return;}
   }
 }
 public void Dispose(){
   closed=true;lock(sync){if(listener!=null)listener.Dispose();}
   if(first)gate.ReleaseMutex();gate.Dispose();
 }
}