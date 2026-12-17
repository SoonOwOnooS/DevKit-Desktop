using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

// Only read local installation records. Scanning and resolving a launch never start a process.
internal sealed class Game {
 internal string Name,Store,Folder,Exe,Cover,Hero,Uri,Client;
 internal bool Manual;
 internal string Key{get{return Uri??Exe;}}
 internal ProcessStartInfo Uninstall(){
   // Only dispatch known management screens. Never execute registry uninstall strings.
   if(Store=="Steam"&&File.Exists(Client)&&Uri!=null&&Regex.IsMatch(Uri,@"^steam://rungameid/[0-9]{1,10}$"))
     return new ProcessStartInfo(Uri.Replace("/rungameid/","/uninstall/")){UseShellExecute=true};
   if(Store=="Epic Games"&&File.Exists(Client))
     return new ProcessStartInfo("com.epicgames.launcher://store/library"){UseShellExecute=true};
   if((Store=="GRYPHLINK"||Store=="NTE")&&GameIndex.ProgramFile(Client))
     return new ProcessStartInfo(Client){WorkingDirectory=Path.GetDirectoryName(Client),UseShellExecute=false};
   return new ProcessStartInfo("ms-settings:appsfeatures"){UseShellExecute=true};
 }
 internal string UninstallHint(){
   if(Via=="Steam")return "请在 Steam 中确认卸载。";
   if(Via=="Epic Games")return "请在 Epic 游戏库中找到本游戏，点击「…」选择卸载。";
   if(Via!="直接运行")return "请在 "+Store+" 的游戏管理中选择卸载。";
   return "请在 Windows 已安装的应用中找到游戏，再选择卸载。";
 }
 internal string Via{get{return File.Exists(Client)?Store:"直接运行";}}
 internal ProcessStartInfo Resolve(){
   if(!Directory.Exists(Folder))return null;
   bool through=File.Exists(Client);
   if(through&&Uri!=null)return new ProcessStartInfo(Uri){UseShellExecute=true};
   string path=through?Client:Exe;
   if(!GameIndex.ProgramFile(path))return null;
   return new ProcessStartInfo(path){WorkingDirectory=Path.GetDirectoryName(path),UseShellExecute=false};
 }
}
internal sealed class GameIndex {
 internal static readonly string UserList=Path.Combine(Engine.Root,"local-games.txt");
 internal static readonly string RemovedList=Path.Combine(Engine.Root,"removed-games.txt");
 internal static HashSet<string> ReadRemoved(){
   var keys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   Read(()=>{if(File.Exists(RemovedList))keys.UnionWith(File.ReadAllLines(RemovedList));});
   return keys;
 }
 readonly List<Game> games=new List<Game>();
 readonly HashSet<string> folders=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 static readonly StringComparison same=StringComparison.OrdinalIgnoreCase;
 static readonly Regex helper=new Regex(@"^(unins|uninst|install|setup|redist|vcredist|dxsetup|crash|unitycrash|createdump|prereq|update|cef|report|config|repair|easyanticheat|ue4prereq|ueprereq)|crash(handler|report)",RegexOptions.IgnoreCase);
 static readonly Regex skip=new Regex(@"^(Steamworks Common Redistributables|Steam Linux Runtime|SteamVR|Steam (Dedicated|Windows)|Proton |Wallpaper Engine|OBS Studio|RPG Maker |Lossless Scaling|3DMark|VRoid Studio|Aseprite|Soundpad|Source SDK|.* Dedicated Server$)",RegexOptions.IgnoreCase);
 static readonly Regex kv=new Regex("\"([a-zA-Z]+)\"\\s*\"((?:[^\"\\\\]|\\\\.)*)\"",RegexOptions.CultureInvariant);
 static void Read(Action action){
   try{action();}
   catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
   catch(ArgumentException){}catch(NotSupportedException){}catch(InvalidOperationException){}
 }
 static string Local(string path){
   if(String.IsNullOrWhiteSpace(path)||path.Length<3||path.Length>1024||path[1]!=':'||(path[2]!='\\'&&path[2]!='/')||path.IndexOf(':',2)>=0)return null;
   string full=Path.GetFullPath(path);
   if(new DriveInfo(Path.GetPathRoot(full)).DriveType!=DriveType.Fixed)return null;
   return full.TrimEnd('\\');
 }
 static string Under(string folder,string rel){
   if(String.IsNullOrWhiteSpace(folder)||String.IsNullOrWhiteSpace(rel)||Path.IsPathRooted(rel)||rel.Contains(":"))return null;
   var full=Path.GetFullPath(Path.Combine(folder,rel));
   return full.StartsWith(folder.TrimEnd('\\')+"\\",same)?full:null;
 }
 static readonly Regex auxiliary=new Regex(@"launcher|bootstrap|anticheat|anti.cheat|easyanticheat|crash|reporter|_eac|_be\.exe$|webhelper|subprocess|steamservice|overlay|updater|diagnostic|splash|uninstaller|battleye|^install|^setup",RegexOptions.IgnoreCase);
 internal static bool PlayerName(string name){
   return name.EndsWith(".exe",same)&&!helper.IsMatch(name)&&!auxiliary.IsMatch(name);
 }
 internal static bool ProgramFile(string exe){
   return !String.IsNullOrEmpty(exe)&&exe.EndsWith(".exe",same)&&File.Exists(exe)&&!helper.IsMatch(Path.GetFileName(exe));
 }
 static string[] Files(string dir,string pattern,bool sub=false){
   string[] result=new string[0];
   Read(()=>{if(Directory.Exists(dir))result=sub?Directory.GetDirectories(dir,pattern):Directory.GetFiles(dir,pattern);});
   return result;
 }
 static string TextFile(string path){
   var file=new FileInfo(path);
   return file.Exists&&file.Length<4*1024*1024?File.ReadAllText(path):"";
 }
 // Determine the local client behind a protocol without running registry command text.
 static string ClientFor(string scheme,string expected){
   string result=null;
   Read(()=>{
     using(var k=Registry.ClassesRoot.OpenSubKey(scheme+@"\shell\open\command")){
       if(k==null)return;
       var cmd=(k.GetValue("") as string??"").TrimStart();
       int end=cmd.IndexOf(".exe",same);
       if(end<0)return;
       var exe=Local(cmd.Substring(0,end+4).TrimStart('"'));
       if(String.Equals(Path.GetFileName(exe),expected,same)&&File.Exists(exe))result=exe;
     }
   });
   return result;
 }
 void Add(Game game){
   if(String.IsNullOrWhiteSpace(game.Name)||!Directory.Exists(game.Folder)||game.Resolve()==null)return;
   if(!folders.Add(game.Folder))return;
   games.Add(game);
 }
 // Never pick the first in a directory containing several unrelated executables.
 static string FindMain(string dir){
   var files=Files(dir,"*.exe").Where(ProgramFile).ToArray();
   if(files.Length==1)return files[0];
   return files.FirstOrDefault(p=>String.Equals(Path.GetFileNameWithoutExtension(p),Path.GetFileName(dir),same))
     ??files.FirstOrDefault(p=>String.Equals(Path.GetFileName(p),"Launcher.exe",same));
 }
 static string Field(string text,string name){
   foreach(Match m in kv.Matches(text))if(m.Groups[1].Value.Equals(name,same))return m.Groups[2].Value.Replace(@"\\",@"\");
   return "";
 }
 internal void Steam(string home,string client,IEnumerable<string> roots){
   var libs=new HashSet<string>(roots,StringComparer.OrdinalIgnoreCase);
   if(home!=null){
     libs.Add(home);
     Read(()=>{
       foreach(Match m in kv.Matches(TextFile(Path.Combine(home,@"steamapps\libraryfolders.vdf")))){
         if(m.Groups[1].Value!="path")continue;
         Read(()=>{var dir=Local(m.Groups[2].Value.Replace(@"\\",@"\"));if(dir!=null)libs.Add(dir);});
       }
     });
   }
   foreach(string root in libs){
     var apps=Path.Combine(root,"steamapps");
     foreach(var file in Files(apps,"appmanifest_*.acf"))Read(()=>{
       var data=TextFile(file);
       string id=Field(data,"appid"),name=Field(data,"name");
       int flags;
       if(!Regex.IsMatch(id,@"^[0-9]{1,10}$")||!Path.GetFileName(file).Equals("appmanifest_"+id+".acf",same)
         ||!Int32.TryParse(Field(data,"StateFlags"),out flags)||(flags&4)==0||skip.IsMatch(name))return;
       string folder=Under(Path.Combine(apps,"common"),Field(data,"installdir"));
       if(!Directory.Exists(folder))return;
       // Steam caches artwork both directly and in per-image hash folders.
       var cache=home==null?null:Path.Combine(home,@"appcache\librarycache",id);
       var art=cache==null?new string[0]:new[]{cache}.Concat(Files(cache,"*",true)).ToArray();
       Func<string,string> find=fileName=>art.Select(dir=>Path.Combine(dir,fileName)).FirstOrDefault(File.Exists);
       var hero=find("library_hero.jpg");
       var header=find("library_header.jpg")??find("header.jpg")??hero;
       var exe=FindMain(folder);
       if(exe==null&&!File.Exists(client)){
         var nested=Files(folder,"*",true).Select(FindMain).Where(p=>p!=null).Take(2).ToArray();
         if(nested.Length==1)exe=nested[0];
       }
       Add(new Game{Name=name,Folder=folder,Store="Steam",Client=client,Uri="steam://rungameid/"+id,Exe=exe,Cover=header,Hero=hero});
     });
   }
 }
 internal void Epic(string dir,string client){
   var parser=new JavaScriptSerializer();
   foreach(var file in Files(dir,"*.item"))Read(()=>{
     var doc=parser.Deserialize<Dictionary<string,object>>(TextFile(file));
     if(doc==null)return;
     Func<string,string> field=key=>doc.ContainsKey(key)?Convert.ToString(doc[key]):"";
     if(field("bIsApplication")!="True"||field("bIsIncompleteInstall")=="True"||field("bIsExecutable")=="False")return;
     string folder=Local(field("InstallLocation")),exe=Under(folder,field("LaunchExecutable"));
     if(!ProgramFile(exe))return;
     string[] id={field("CatalogNamespace"),field("CatalogItemId"),field("AppName")};
     bool valid=id.All(x=>Regex.IsMatch(x,@"^[A-Za-z0-9_.-]{1,150}$"));
     Add(new Game{Name=field("DisplayName"),Folder=folder,Exe=exe,Store="Epic Games",
       Client=valid?client:null,Uri=valid?"com.epicgames.launcher://apps/"+String.Join("%3A",id)+"?action=launch&silent=true":null});
   });
 }
 void Dedicated(string root){
   if(!Directory.Exists(root))return;
   var link=Path.Combine(root,"Launcher.exe");
   string end=Path.Combine(root,@"games\EndField Game");
   var endExe=Path.Combine(end,"Endfield.exe");
   if(File.Exists(endExe))Add(new Game{Name="明日方舟：终末地",Store="GRYPHLINK",Client=link,Folder=end,Exe=endExe});
   var nte=Path.Combine(root,@"Client\WindowsNoEditor\HT\Binaries\Win64\HTGame.exe");
   if(File.Exists(nte))Add(new Game{Name="异环",Store="NTE",Client=Path.Combine(root,"NTEGlobalLauncher.exe"),Folder=root,Exe=nte});
 }
 void Registered(){
   foreach(var hive in new[]{Registry.LocalMachine,Registry.CurrentUser})
   foreach(var baseKey in new[]{@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"})
   Read(()=>{
     using(var key=hive.OpenSubKey(baseKey)){
       if(key==null)return;
       foreach(var id in key.GetSubKeyNames())Read(()=>{
         using(var entry=key.OpenSubKey(id)){
           if(entry==null)return;
           string icon=entry.GetValue("DisplayIcon") as string??"";
           if(!icon.EndsWith(@"\NTEGlobalLauncher.exe",same)&&!icon.EndsWith(@"\Launcher.exe",same))return;
           Dedicated(Local(entry.GetValue("InstallLocation") as string));
         }
       });
     }
   });
 }
 internal void Standalone(string folder){
   if(folders.Contains(folder)||!Directory.Exists(folder))return;
   var exe=FindMain(folder);
   if(exe==null)return;
   string stem=Path.GetFileNameWithoutExtension(exe);
   // Avoid listing a random utility as a game, even inside a games folder.
   if(!Directory.Exists(Path.Combine(folder,stem+"_Data"))&&!File.Exists(Path.Combine(folder,stem+".pck"))
     &&!Directory.Exists(Path.Combine(folder,@"Engine\Binaries"))&&!File.Exists(Path.Combine(folder,@"www\data\System.json"))
     &&!File.Exists(Path.Combine(folder,"Game.rgss3a"))&&!File.Exists(Path.Combine(folder,@"data\System.json")))return;
   Add(new Game{Name=Path.GetFileName(folder),Store="本地",Folder=folder,Exe=exe});
 }
 internal static bool CanAdd(string path){return ProgramFile(Local(path));}
 internal static bool Known(IEnumerable<Game> list,string exe){
   var folder=Path.GetDirectoryName(exe);
   // Keep the official route when a user picks an executable from an existing installation.
   return list.Any(x=>String.Equals(x.Exe,exe,same)||String.Equals(x.Client,exe,same)||
      !x.Manual&&(folder.Equals(x.Folder,same)||folder.StartsWith(x.Folder+"\\",same)));
 }
 internal void Manual(string path){
   var exe=Local(path);
   if(!ProgramFile(exe)||Known(games,exe))return;
   var folder=Path.GetDirectoryName(exe);
   var title=Path.GetFileNameWithoutExtension(exe);
   if(title.Equals("game",same)||title.Equals("launcher",same))title=Path.GetFileName(folder);
   games.Add(new Game{Name=title,Store="本地",Manual=true,Folder=folder,Exe=exe});
 }
 internal List<Game> Entries{get{return games.OrderBy(g=>g.Name,StringComparer.CurrentCultureIgnoreCase).ToList();}}
 internal static List<Game> Scan(){
   var index=new GameIndex();
   var drives=new List<string>();
   foreach(var d in DriveInfo.GetDrives())Read(()=>{if(d.DriveType==DriveType.Fixed&&d.IsReady)drives.Add(d.Name);});
   var steam=ClientFor("steam","Steam.exe");
   string home=steam==null?null:Path.GetDirectoryName(steam);
   if(home==null)Read(()=>home=Local(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string));
   if(home==null)home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
   index.Steam(home,steam,drives.Select(d=>Path.Combine(d,"SteamLibrary")));
   index.Epic(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),@"Epic\EpicGamesLauncher\Data\Manifests"),ClientFor("com.epicgames.launcher","EpicGamesLauncher.exe"));
   index.Registered();
   foreach(var drive in drives){
     foreach(var vendor in new[]{"GRYPHLINK","Neverness To Everness"})Read(()=>index.Dedicated(Path.Combine(drive,vendor)));
     // Only check game folders directly below the drive. Never crawl personal files.
     foreach(var root in Files(drive,"*",true)){
       var name=Path.GetFileName(root);
       if(!Regex.IsMatch(name,@"^(Games?|GOG Games|游戏|单机游戏|.+GamesGlobal)$",RegexOptions.IgnoreCase))continue;
       foreach(var dir in Files(root,"*",true))Read(()=>index.Standalone(dir));
     }
   }
   Read(()=>{foreach(string path in TextFile(UserList).Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries))Read(()=>index.Manual(path));});
   return index.Entries;
 }
 internal static int Report(){
   var hidden=ReadRemoved();
   var prefs=LibraryPrefs.Load();
   var catalog=Scan().Where(g=>!hidden.Contains(g.Key)).ToArray();
   var running=RunningGames.Read(catalog);
   var list=catalog.Select(g=>new {name=g.Name,platform=g.Store,via=g.Via,available=g.Resolve()!=null,running=running.ContainsKey(g.Key),
     favorite=prefs.Favorite(g),recentRank=prefs.Rank(g)+1}).ToArray();
   using(var writer=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false))){
     writer.WriteLine(new JavaScriptSerializer().Serialize(new {ok=true,count=list.Length,games=list}));
   }
   return 0;
 }
}
