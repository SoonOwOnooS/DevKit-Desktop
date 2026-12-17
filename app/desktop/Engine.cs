using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
#if CLI
[assembly: AssemblyTitle("DevKit")]
#else
[assembly: AssemblyTitle("莉莉娅丝 · DevKit")]
#endif
[assembly: AssemblyProduct("DevKit")]
[assembly: AssemblyVersion("5.3.1.0")]
#if !CLI && !STUDIO_LINK
[assembly: AssemblyFileVersion("5.3.6.4")]
#endif

internal static class Engine {
    internal static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
    static string Node(){
        string hint=Path.Combine(Root, @"app\desktop\node-path.txt");
        string[] candidates={ Path.Combine(Root,@"runtime\node\node.exe"),
            File.Exists(hint)?File.ReadAllText(hint).Trim():"",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"nodejs\node.exe") };
        foreach(string exe in candidates)
            if(Path.IsPathRooted(exe)&&File.Exists(exe)) return exe;
        throw new FileNotFoundException(@"找不到 Node.js。请更新 app\desktop\node-path.txt 中的 node.exe 绝对路径。");
    }
    // Pass arguments straight to the runtime using Windows argv rules. Never invoke a shell.
    internal static string Quote(string arg) {
        var s = new StringBuilder("\""); int slash=0;
        foreach(char c in arg) {
            if(c=='\\'){ slash++;continue; }
            if(c=='"')s.Append('\\',slash*2+1);
            else s.Append('\\',slash);
            s.Append(c);slash=0;
        }
        return s.Append('\\',slash*2).Append('"').ToString();
    }
    internal static ProcessStartInfo StartInfo(string[] args,bool quiet) {
        var command = new[]{Path.Combine(Root,@"app\cli.cjs")}.Concat(args);
        var p = new ProcessStartInfo(Node(),String.Join(" ",command.Select(Quote))){
            UseShellExecute=false,CreateNoWindow=quiet, RedirectStandardOutput=quiet,
            RedirectStandardError=quiet, WorkingDirectory=quiet ? Root : Environment.CurrentDirectory
        };
        if(quiet){p.StandardOutputEncoding=Encoding.UTF8;p.StandardErrorEncoding=Encoding.UTF8;}
        return p;
    }
}
#if CLI
internal static class Agent {
    static int Main(string[] args) {
        try {
            if(!Console.IsOutputRedirected)Console.OutputEncoding=new UTF8Encoding(false);
            using(var p = Process.Start(Engine.StartInfo(args,false))) {
                p.WaitForExit();return p.ExitCode;
            }
        } catch(Exception e) {
            if(args.Contains("--json")||args.Contains("--data"))
                Console.WriteLine(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new {ok=false,error=e.Message}));
            else Console.Error.WriteLine(e.Message);
            return 1;
        }
    }
}
#endif


#if STUDIO_LINK
internal static class StudioLink {
    [STAThread] static int Main(string[] args) {
        string file=args.Length==0?"":" "+Engine.Quote(Path.GetFullPath(args[0]));
        using(var client=Process.Start(new ProcessStartInfo(Path.Combine(Engine.Root,"DevKit.exe"),"--studio"+file){UseShellExecute=false,WorkingDirectory=Engine.Root}))return 0;
    }
}
#endif
