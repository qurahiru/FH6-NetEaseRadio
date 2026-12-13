using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using Microsoft.Win32;

namespace NetEaseRadio
{
    internal static class Setup
    {
        const string GameName = "ForzaHorizon6.exe";
        const string Title = "地平线6 网易云电台";
        static readonly string Installed = Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "Programs", "FH6-NetEaseRadio", "NetEaseRadio.exe");

        internal static bool Valid(string path)
        {
            return File.Exists(path) && Journal.Equal(Path.GetFileName(path), GameName);
        }

        // Read quoted key/value pairs from the Steam library index and app manifest.
        static IEnumerable<string> Values(string file, string key)
        {
            string[] lines;
            try { lines = File.ReadAllLines(file); }
            catch (IOException) { yield break; }
            catch (UnauthorizedAccessException) { yield break; }
            foreach (var line in lines)
            {
                var fields = line.Split('"');
                if (fields.Length >= 5 && Journal.Equal(fields[1], key))
                    yield return fields[3].Replace(@"\\", @"\");
            }
        }

        internal static string Find()
        {
            var roots = new[] {
                Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string,
                Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam","InstallPath",null) as string,
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam")
            };
            foreach (string root in roots.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var libraries = Values(Path.Combine(root,"steamapps","libraryfolders.vdf"),"path");
                foreach (string library in new[]{root}.Concat(libraries).Where(Directory.Exists))
                {
                    string apps = Path.Combine(library,"steamapps");
                    var folders = Values(Path.Combine(apps,"appmanifest_2483190.acf"),"installdir");
                    foreach (var folder in folders.Concat(new[]{"ForzaHorizon6"}))
                    {
                        if (folder.Length == 0 || folder.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) continue;
                        string exe = Path.Combine(apps,"common",folder,GameName);
                        if (Valid(exe)) return Path.GetFullPath(exe);
                    }
                }
            }
            return null;
        }

        internal static ProcessStartInfo LaunchInfo(string path)
        {
            if (!Valid(path)) throw new FileNotFoundException("请重新定位 " + GameName);
            bool steam = Journal.Equal(Find(), path);
            return new ProcessStartInfo(steam ? "steam://rungameid/2483190" : path)
                { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(path) };
        }

        internal static void Install(string path)
        {
            if (!Valid(path)) throw new FileNotFoundException("请选择游戏目录中的 " + GameName);
            string link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Title+".lnk");
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            dynamic shortcut = shell.CreateShortcut(link);
            if (File.Exists(link) && !Journal.Equal((string)shortcut.TargetPath, Installed))
                throw new IOException("桌面存在同名的其他快捷方式，请先将其改名。");
            RadioInstall.Apply(path,true);
            string self = Application.ExecutablePath;
            if (!Journal.Equal(self,Installed))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Installed));
                string temp = Installed + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.Copy(self,temp);
                    if (File.Exists(Installed)) File.Replace(temp,Installed,null);
                    else File.Move(temp,Installed);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            shortcut.TargetPath = Installed;
            shortcut.WorkingDirectory = Path.GetDirectoryName(Installed);
            shortcut.Arguments = "--play \"" + path + "\"";
            shortcut.IconLocation = path + ",0";
            shortcut.Description = "启动地平线 6 并连接网易云音乐";
            shortcut.Save();
            if (!File.Exists(link)) throw new IOException("未能保存桌面快捷方式。");
        }

        internal static void Show()
        {
            Application.EnableVisualStyles();
            using (var form = new Form { Text=Title, Font=new Font("Microsoft YaHei UI",10),
                AutoScaleMode=AutoScaleMode.Dpi, ClientSize=new Size(620,225), StartPosition=FormStartPosition.CenterScreen,
                FormBorderStyle=FormBorderStyle.FixedDialog, MaximizeBox=false })
            {
                var heading = new Label { Text="网易云电台  ·  选择地平线 6 游戏目录", AutoSize=true, Left=22, Top=20, Font=new Font(form.Font,FontStyle.Bold) };
                var box = new TextBox { Left=24, Top=58, Width=475, ReadOnly=true };
                var browse = new Button { Text="浏览…", Left=508, Top=55, Width=88, Height=32 };
                var status = new Label { Left=22, Top=99, Width=578, Height=52 };
                var scan = new Button { Text="自动查找", Left=24, Top=164, Width=112, Height=38 };
                var save = new Button { Text="一键安装 / 更新", Left=359, Top=164, Width=237, Height=38, Enabled=false };
                Action<string,string> select = (path,message) => {
                    box.Text = String.IsNullOrEmpty(path) ? "" : Path.GetDirectoryName(path);
                    save.Enabled = Valid(path);
                    status.Text = message;
                };
                scan.Click += delegate {
                    try {
                        var path = Find();
                        select(path,path == null ? "未在 Steam 库找到游戏，请点「浏览」选择游戏目录。" :
                            "已从 Steam 库定位游戏。将安装电台模组、配置网易云并创建桌面快捷方式。");
                    } catch (Exception ex) { select(null,"自动查找失败，请手动选择。"+ex.Message); }
                };
                browse.Click += delegate {
                    using (var dialog = new FolderBrowserDialog { Description="选择包含 ForzaHorizon6.exe 的游戏目录", ShowNewFolderButton=false })
                    {
                        if (Directory.Exists(box.Text)) dialog.SelectedPath=box.Text;
                        if (dialog.ShowDialog(form)==DialogResult.OK) {
                            string exe=Path.Combine(dialog.SelectedPath,GameName);
                            select(exe,Valid(exe) ? "将安装电台模组、配置网易云并创建桌面快捷方式。" : "此目录没有 "+GameName+"，请重新选择。");
                        }
                    }
                };
                save.Click += delegate {
                    try {
                        save.Enabled=false;
                        form.UseWaitCursor=true;
                        Install(Path.Combine(box.Text,GameName));
                        string note="";
                        try { Launcher.Cable(); } catch { note+="\n请从 https://vb-audio.com/Cable/ 安装标准版 VB-CABLE 并重启。"; }
                        if (Process.GetProcessesByName("cloudmusic").Length==0)
                            note+="\n未检测到运行中的网易云音乐，请安装或打开桌面版并开启 SMTC。";
                        MessageBox.Show(form,"桌面快捷方式「"+Title+"」已就绪。请先打开网易云音乐，再双击快捷方式。"+note,Title);
                        form.Close();
                    } catch (Exception ex) { MessageBox.Show(form,ex.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Warning); } finally { form.UseWaitCursor=false; save.Enabled=true; }
                };
                form.Controls.AddRange(new Control[]{heading,box,browse,status,scan,save});
                form.Shown += delegate { scan.PerformClick(); };
                form.ShowDialog();
            }
        }
    }
}
