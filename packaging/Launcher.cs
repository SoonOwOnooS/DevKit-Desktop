using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("DevKit Desktop")]
[assembly: AssemblyProduct("DevKit Desktop")]
[assembly: AssemblyVersion("5.3.6.4")]

internal static class Launcher
{
    private const string Version = "5.3.6.4";
    private const string PackageHash = "d661516f812153dc6d94e7a03ca2691033b66c72b06ba1ddff377dda985c1882";
    private static string App(string root) { return Path.Combine(root, "DevKit", "DevKit.exe"); }

    private static bool Complete(string root)
    {
        string marker = Path.Combine(root, ".ready");
        return File.Exists(marker) && File.ReadAllText(marker) == PackageHash &&
               File.Exists(App(root)) && File.Exists(Path.Combine(root, @"DevKit\runtime\node\node.exe"));
    }

    private static void Prepare(string root, Action<int> report)
    {
        if (Complete(root)) return;
        string parent = Path.GetDirectoryName(root);
        Directory.CreateDirectory(parent);
        if (Directory.Exists(root))
            throw new IOException("已有的程序目录不完整，未覆盖任何文件。请先备份并重命名此目录，或使用备用 ZIP。\n" + root);
        string stage = Path.Combine(parent, "prepare-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            using (Stream stream = typeof(Launcher).Assembly.GetManifestResourceStream("DevKitPackage"))
            {
                using (var sha = SHA256.Create())
                {
                    string hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                    if (hash != PackageHash) throw new InvalidDataException("文件校验失败，请重新下载。");
                }
                report(5);
                stream.Position = 0;
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    int done = 0, percent = 5;
                    string prefix = Path.Combine(stage, "DevKit") + Path.DirectorySeparatorChar;
                    foreach (var item in archive.Entries)
                    {
                        string name = item.FullName.Replace('/', '\\');
                        string target = Path.GetFullPath(Path.Combine(stage, name));
                        if (name.Contains(":") || Path.IsPathRooted(name) ||
                            !target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("压缩包路径无效。");
                        if (name.EndsWith("\\", StringComparison.Ordinal))
                            Directory.CreateDirectory(target);
                        else
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(target));
                            using (var source = item.Open())
                            using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                            {
                                source.CopyTo(output);
                                if (output.Length != item.Length) throw new InvalidDataException("文件解压不完整。");
                            }
                        }
                        int current = 5 + ++done * 94 / archive.Entries.Count;
                        if (current > percent) { report(current); percent = current; }
                    }
                }
            }
            File.WriteAllText(Path.Combine(stage, ".ready"), PackageHash);
            if (!Complete(stage)) throw new InvalidDataException("没有找到 DevKit 的程序文件。");
            try { Directory.Move(stage, root); }
            catch (IOException) { if (!Complete(root)) throw; }
            report(100);
        }
        finally
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, true);
        }
    }

    private static void ShowProgress(string root)
    {
        Application.EnableVisualStyles();
        Exception failure = null;
        using (var form = new Form {
            Text = "DevKit", ClientSize = new Size(398, 143), StartPosition = FormStartPosition.CenterScreen,
            ControlBox = false, FormBorderStyle = FormBorderStyle.FixedSingle, BackColor = Color.FromArgb(255, 250, 245),
            AutoScaleMode = AutoScaleMode.Dpi })
        {
            var title = new Label { Text = "正在准备 DevKit", AutoSize = true, Location = new Point(22, 17),
                Font = new Font("Microsoft YaHei UI", 14, FontStyle.Bold), ForeColor = Color.FromArgb(118, 50, 77) };
            var hint = new Label { Text = "首次打开需要一点时间，准备好后会自动启动。", AutoSize = true,
                Location = new Point(24, 58), Font = new Font("Microsoft YaHei UI", 9), ForeColor = Color.FromArgb(82, 67, 75) };
            var bar = new ProgressBar { Location = new Point(26, 101), Size = new Size(346, 13) };
            form.Controls.AddRange(new Control[] { title, hint, bar });
            form.Shown += async delegate
            {
                try
                {
                    IProgress<int> progress = new Progress<int>(v => { if (!bar.IsDisposed) bar.Value = v; });
                    await Task.Run(() => Prepare(root, progress.Report));
                }
                catch (Exception e) { failure = e; }
                finally { form.Close(); }
            };
            Application.Run(form);
        }
        if (failure != null) throw failure;
    }

    [STAThread]
    private static int Main(string[] args)
    {
        bool verify = args.Length == 1 && args[0] == "--verify";
        try
        {
            if (verify)
            {
                string test = Path.Combine(Path.GetTempPath(), "DevKit-verify-" + Guid.NewGuid().ToString("N"));
                Prepare(test, v => { });
                return Complete(test) ? 0 : 1;
            }
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                       "DevKit-Desktop", Version);
            if (!Complete(root)) ShowProgress(root);
            string exe = App(root);
            Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = false });
            return 0;
        }
        catch (Exception error)
        {
            if (!verify) MessageBox.Show(error.Message, "DevKit 暂时无法启动", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}
