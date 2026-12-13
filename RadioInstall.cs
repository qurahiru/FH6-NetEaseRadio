using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace NetEaseRadio
{
    internal static class RadioInstall
    {
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        const string Data = "fh6-radio/";
        const string Config = Data + "config.toml";
        const string Pause = Data + "netease-pause.ini";
        static readonly string[] Earlier = {
            "0B3F65A00A9D9751CA0855A1056DCFD5359C62667D20E63C34F6A4AAE7AAD816",
            "885DD49E41C94EB7C5333ECB9E39EC925FB7542D5114E979588CDFF4C7686851"
        };

        static string Hash(byte[] data)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
        }

        static Dictionary<string,byte[]> Payload()
        {
            var files = new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Radio.zip"))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                foreach (var item in zip.Entries)
                {
                    if (item.Name.Length == 0) continue;
                    string name = item.FullName.Replace('\\','/');
                    if ((name != "version.dll" && !name.StartsWith(Data,StringComparison.Ordinal)) ||
                        name.Contains(":") || name.Split('/').Any(x => x == ".." || x == "." || x.Length == 0))
                        throw new InvalidDataException("安装包文件名无效。");
                    using (var input = item.Open())
                    using (var output = new MemoryStream())
                    {
                        input.CopyTo(output);
                        files.Add(name,output.ToArray());
                    }
                }
            }
            foreach (var name in new[]{"version.dll",Config,Data+"fh6-radio-worker.exe",Data+"ui/index.html",Data+"assets/default_artwork.png"})
                if (!files.ContainsKey(name) || files[name].Length == 0) throw new InvalidDataException("安装包缺少 "+name);
            return files;
        }

        // Edit only the radio source keys. Leave unrelated TOML and comments intact.
        static string Set(string text, string section, string key, string value)
        {
            string nl = text.Contains("\r\n") ? "\r\n" : "\n";
            var lines = text.Replace("\r\n","\n").Split('\n').ToList();
            string header = "[" + section + "]";
            int start = lines.FindIndex(l => l.Split('#')[0].Trim() == header);
            if (start < 0) return text + nl + header + nl + key + " = " + value + nl;
            int i = start + 1;
            for (;i < lines.Count && !lines[i].TrimStart().StartsWith("[");i++)
            {
                if (!Regex.IsMatch(lines[i],@"^\s*" + key + @"\s*=")) continue;
                int comment = lines[i].IndexOf('#');
                lines[i] = key + " = " + value + (comment >= 0 ? " " + lines[i].Substring(comment) : "");
                return String.Join(nl,lines);
            }
            lines.Insert(start+1,key+" = "+value);
            return String.Join(nl,lines);
        }

        static byte[] Settings(string file, byte[] template)
        {
            bool fresh = !File.Exists(file);
            string s = fresh ? Utf8.GetString(template).TrimStart('\uFEFF') : File.ReadAllText(file,Utf8);
            s = Set(s,"general","default_source","\"external_audio\"");
            s = Set(s,"external_audio","enabled","true");
            s = Set(s,"external_audio","endpoint_id","'CABLE Input'");
            s = Set(s,"external_audio","media_session_id","'cloudmusic.exe'");
            if (fresh) {
                s = Set(s,"online_radio","enabled","false");
                s = Set(s,"playback","race_start_playback","\"ignore\"");
                s = Set(s,"hotkeys","kb_prev","632");
                s = Set(s,"hotkeys","kb_playpause","633");
                s = Set(s,"hotkeys","kb_skip","634");
            }
            return Utf8.GetBytes(s);
        }

        static byte[] Timing(string file)
        {
            string previous = File.Exists(file) ? File.ReadAllText(file) : "";
            Func<string,int,int> ms = (key,limit) => {
                var match = Regex.Match(previous,@"(?im)^\s*"+key+@"\s*=\s*(\d+)\s*$");
                int n;
                return Int32.TryParse(match.Groups[1].Value,out n) && n >= 20 && n <= limit
                    ? ((n+19)/20)*20 : limit;
            };
            return Utf8.GetBytes("[Pause]\r\nStationMs="+ms("StationMs",60)+"\r\nMenuMs="+ms("MenuMs",160)+"\r\n");
        }

        static void CheckPath(string root, string path)
        {
            for (string current=path; !Journal.Equal(current,root); current=Path.GetDirectoryName(current)) {
                if (String.IsNullOrEmpty(current)) throw new IOException("路径不在游戏目录中。");
                if ((File.Exists(current)||Directory.Exists(current)) &&
                    (File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("为避免写入其他位置，已跳过链接路径 "+current);
            }
        }

        // Explicit install configures NetEase. Startup only repairs timings or known builds.
        internal static string Apply(string exe, bool install)
        {
            if (!Setup.Valid(exe)) throw new IOException("请选择包含 ForzaHorizon6.exe 的游戏目录。");
            if (Process.GetProcessesByName("ForzaHorizon6").Length != 0)
                throw new IOException("请先退出地平线 6。");
            string root = Path.GetDirectoryName(Path.GetFullPath(exe));
            var files = Payload();
            string dll = Path.Combine(root,"version.dll");
            CheckPath(root,dll);
            string old = File.Exists(dll) ? Hash(File.ReadAllBytes(dll)) : null;
            bool upgrade = Earlier.Contains(old);
            if (old != null && !upgrade && old != Hash(files["version.dll"]))
                throw new IOException("发现其他版本的 version.dll，未覆盖。请先确认来源并移走冲突的模组。");
            if (!install && old == null)
                throw new IOException("未找到电台模组，请重新打开安装器执行一键安装。");

            string config = Path.GetFullPath(Path.Combine(root,Config));
            string timing = Path.GetFullPath(Path.Combine(root,Pause));
            CheckPath(root,config);
            CheckPath(root,timing);
            if (install || !File.Exists(config)) files[Config] = Settings(config,files[Config]);
            else files.Remove(Config);
            files[Pause] = Timing(timing);
            string backup = Path.Combine(root,"FH6-NetEase-backups",DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
            CheckPath(root,backup);
            var undo = new Stack<Action>();
            bool saved = false;
            try {
                foreach (var pair in files.OrderBy(p => p.Key=="version.dll" ? 1 : 0)) {
                    string path = Path.GetFullPath(Path.Combine(root,pair.Key));
                    CheckPath(root,path);
                    bool exists = File.Exists(path);
                    if (!install && !upgrade && exists && pair.Key!=Pause && pair.Key!="version.dll") continue;
                    if (exists && Hash(File.ReadAllBytes(path))==Hash(pair.Value)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    string temp = path+"."+Guid.NewGuid().ToString("N")+".tmp";
                    string copy = Path.Combine(backup,pair.Key);
                    try {
                        File.WriteAllBytes(temp,pair.Value);
                        if (exists) {
                            Directory.CreateDirectory(Path.GetDirectoryName(copy));
                            File.Replace(temp,path,copy);
                            saved = true;
                            undo.Push(delegate { File.Copy(copy,path,true); });
                        } else {
                            File.Move(temp,path);
                            undo.Push(delegate { File.Delete(path); });
                        }
                        if (Hash(File.ReadAllBytes(path))!=Hash(pair.Value)) throw new IOException("写入校验失败 "+path);
                    } finally { if (File.Exists(temp)) File.Delete(temp); }
                }
                return saved ? backup : "";
            } catch (Exception error) {
                bool failed = false;
                while (undo.Count>0) try { undo.Pop()(); } catch { failed=true; }
                if (failed) throw new IOException("部分文件未能回滚，请检查备份 "+backup,error);
                throw;
            }
        }
    }
}
