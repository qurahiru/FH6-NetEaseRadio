using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// The Windows 11 AudioPolicyConfig factory IID and method order are documented
// in File-New-Project/EarTrumpet, Interop/MMDeviceAPI/IAudioPolicyConfigFactoryVariantFor21H2.cs.
namespace NetEaseRadio
{
    interface IRoutes { string Read(int role); void Write(int role,string id); }

    sealed class WindowsRoutes : IRoutes, IDisposable
    {
        readonly Process process;
        IntPtr factory;
        bool initialized;
        [DllImport("combase.dll")] static extern int RoInitialize(uint type);
        [DllImport("combase.dll")] static extern void RoUninitialize();
        [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr name,ref Guid iid,out IntPtr result);
        [DllImport("combase.dll",CharSet=CharSet.Unicode)] static extern int WindowsCreateString(string text,int length,out IntPtr value);
        [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr value);
        [DllImport("combase.dll")] static extern IntPtr WindowsGetStringRawBuffer(IntPtr value,out int length);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int ReadRoute(IntPtr self,uint pid,int direction,int role,out IntPtr id);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int WriteRoute(IntPtr self,uint pid,int direction,int role,IntPtr id);

        public WindowsRoutes(Process p)
        {
            process=p;
            int hr=RoInitialize(1);
            if(hr<0 && hr!=unchecked((int)0x80010106)) Marshal.ThrowExceptionForHR(hr);
            initialized=hr>=0;
            IntPtr name=IntPtr.Zero;
            try {
                const string type="Windows.Media.Internal.AudioPolicyConfig";
                Marshal.ThrowExceptionForHR(WindowsCreateString(type,type.Length,out name));
                Guid iid=new Guid("ab3d4648-e242-459f-b02f-541c70306324");
                Marshal.ThrowExceptionForHR(RoGetActivationFactory(name,ref iid,out factory));
            } catch {Dispose();throw;} finally{WindowsDeleteString(name);}
        }
        Delegate Method(int index,Type type)
        {
            return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(factory),index*IntPtr.Size),type);
        }
        uint Pid()
        {
            if(process.HasExited) throw new InvalidOperationException("网易云音乐已退出。");
            return (uint)process.Id;
        }
        public string Read(int role)
        {
            IntPtr id=IntPtr.Zero;
            int hr=((ReadRoute)Method(26,typeof(ReadRoute)))(factory,Pid(),0,role,out id);
            try {
                if(hr==unchecked((int)0x80070490))return "";
                Marshal.ThrowExceptionForHR(hr);
                if(id==IntPtr.Zero)return "";
                int len;IntPtr ptr=WindowsGetStringRawBuffer(id,out len);
                return Marshal.PtrToStringUni(ptr,len)??"";
            } finally { WindowsDeleteString(id); }
        }
        public void Write(int role,string id)
        {
            IntPtr h=IntPtr.Zero;
            try {
                if(!String.IsNullOrEmpty(id))Marshal.ThrowExceptionForHR(WindowsCreateString(id,id.Length,out h));
                Marshal.ThrowExceptionForHR(((WriteRoute)Method(25,typeof(WriteRoute)))(factory,Pid(),0,role,h));
            } finally { WindowsDeleteString(h); }
        }
        public void Dispose()
        {
            if(factory!=IntPtr.Zero){Marshal.Release(factory);factory=IntPtr.Zero;}
            if(initialized){RoUninitialize();initialized=false;}
        }
    }

    sealed class Journal
    {
        public string Token, App, Cable;
        public string[] Old;
        internal static bool Equal(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        public static Journal Snapshot(IRoutes routes,string app,string cable)
        {
            return new Journal {Token=Guid.NewGuid().ToString("N"),App=app,Cable=cable,Old=Enumerable.Range(0,3).Select(routes.Read).ToArray()};
        }
        public void Apply(IRoutes routes)
        {
            for(int role=0;role<3;role++) {
                if(!Equal(routes.Read(role),Old[role])) throw new IOException("音频设置刚刚发生变化，请重试。");
                if(!Equal(Old[role],Cable))routes.Write(role,Cable);
                if(!Equal(routes.Read(role),Cable))throw new IOException("Windows 未将网易云输出切到游戏音频线。");
            }
        }
        public void Restore(IRoutes routes)
        {
            for(int role=0;role<3;role++){
                if(!Equal(routes.Read(role),Cable) || Equal(Old[role],Cable))continue;
                routes.Write(role,Old[role]);
                if(!Equal(routes.Read(role),Old[role]))throw new IOException("Windows 尚未恢复网易云原输出。");
            }
        }
        public void Save(string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)); string temp=file+"."+Token;
            using(var s=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var w=new BinaryWriter(s,Encoding.UTF8)){w.Write(1);w.Write(Token);w.Write(App);w.Write(Cable);foreach(var id in Old)w.Write(id);w.Flush();s.Flush(true);}
            File.Move(temp,file);
        }
        public static Journal Load(string file)
        {
            using(var r=new BinaryReader(File.OpenRead(file),Encoding.UTF8)){
                if(r.ReadInt32()!=1)throw new InvalidDataException("音频恢复记录格式不匹配。");
                return new Journal{Token=r.ReadString(),App=r.ReadString(),Cable=r.ReadString(),Old=new[]{r.ReadString(),r.ReadString(),r.ReadString()}};
            }
        }
    }

    static class Launcher
    {
        static readonly string StateFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NetEaseFH6Radio","route.bin");
        const string MutexName=@"Local\NetEaseFH6Radio-Playback-v1";
        static Process Music(string path)
        {
            var matches=new List<Process>();
            foreach(var p in Process.GetProcessesByName("cloudmusic")){
                try {if((path==null || Journal.Equal(p.MainModule.FileName,path)) && !p.HasExited){matches.Add(p);continue;}}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                p.Dispose();
            }
            var selected=matches.OrderByDescending(p=>p.MainWindowHandle!=IntPtr.Zero).ThenBy(p=>p.Id).FirstOrDefault();
            foreach(var p in matches)if(p!=selected)p.Dispose();
            return selected;
        }
        static Process Game()
        {
            var games=Process.GetProcessesByName("forzahorizon6");
            foreach(var p in games.Skip(1))p.Dispose();
            return games.FirstOrDefault();
        }
        internal static string Cable()
        {
            const string render=@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render";
            using(var list=Registry.LocalMachine.OpenSubKey(render))
            {
                foreach(var id in list.GetSubKeyNames()){
                    using(var dev=list.OpenSubKey(id))
                    using(var properties=dev.OpenSubKey("Properties")){
                        if(Convert.ToInt32(dev.GetValue("DeviceState",0))!=1 || properties==null)continue;
                        if((string)properties.GetValue("{a45c254e-df1c-4efd-8020-67d146a850e0},2")=="CABLE Input" &&
                            (string)properties.GetValue("{b3f8fa53-0004-438e-9003-51a46e139bfc},6")=="VB-Audio Virtual Cable")
                            return @"\\?\SWD#MMDEVAPI#{0.0.0.00000000}."+id+"#{e6327cad-dcec-4949-ae8a-991e976a79d2}";
                    }
                }
            }
            throw new InvalidOperationException("Windows 没有可用的 CABLE Input 播放设备。");
        }
        static bool Recover(string token)
        {
            if(!File.Exists(StateFile))return true;
            var saved=Journal.Load(StateFile);
            if(token!=null && !Journal.Equal(saved.Token,token))return true;
            using(var p=Music(saved.App)){
                if(p==null)return false;
                using(var routes=new WindowsRoutes(p))saved.Restore(routes);
            }
            File.Delete(StateFile); return true;
        }
        static bool Enter(Mutex mutex)
        {
            try{return mutex.WaitOne(0);}catch(AbandonedMutexException){return true;}
        }
        static void Guard(string token,int owner)
        {
            try{using(var p=Process.GetProcessById(owner))p.WaitForExit();}catch(ArgumentException){}
            using(var m=new Mutex(false,MutexName)){
                while(File.Exists(StateFile)){
                    if(Enter(m)){try{if(Recover(token))return;}catch(IOException){}catch(InvalidOperationException){}catch(COMException){}finally{m.ReleaseMutex();}}
                    Thread.Sleep(2000);
                }
            }
        }
        static void StartGame(bool attach, string path)
        {
            using(var m=new Mutex(false,MutexName)){
                if(!Enter(m))return;
                try {
                    if(!Recover(null))throw new InvalidOperationException("请先打开原来的网易云音乐客户端，以恢复上次的输出设备。");
                    string cable=Cable();
                    using(var check=Music(null)){if(check==null)throw new InvalidOperationException("请先打开网易云音乐客户端。");}
                    Process game=Game();
                    if(game==null){
                        if(attach)throw new InvalidOperationException("游戏尚未运行。");
                        RadioInstall.Apply(path,false);
                        using(Process.Start(Setup.LaunchInfo(path))){}
                        var timer=Stopwatch.StartNew();
                        while(game==null && timer.Elapsed.TotalMinutes<3){Thread.Sleep(500);game=Game();}
                        if(game==null)throw new InvalidOperationException("三分钟内未检测到游戏启动。");
                    }
                    using(game) Lease(game,cable);
                } finally {m.ReleaseMutex();}
            }
        }
        internal static void Lease(Process game, string cable)
        {
            using (var player = Music(null))
            {
                if (player == null)
                    throw new InvalidOperationException("请打开网易云音乐后重新运行启动器。");

                using (var routes = new WindowsRoutes(player))
                {
                    var saved = Journal.Snapshot(routes, player.MainModule.FileName, cable);
                    saved.Save(StateFile);
                    try
                    {
                        string self = Assembly.GetExecutingAssembly().Location;
                        using (var owner = Process.GetCurrentProcess())
                        using (Process.Start(new ProcessStartInfo(self, "--guard " + saved.Token + " " + owner.Id)
                            { UseShellExecute = false, CreateNoWindow = true })) { }

                        saved.Apply(routes);
                        game.WaitForExit();
                    }
                    finally
                    {
                        Recover(saved.Token);
                    }
                }
            }
        }

        static void RestoreOnly()
        {
            using (var mutex = new Mutex(false, MutexName))
            {
                if (!Enter(mutex))
                    throw new InvalidOperationException("游戏电台正在运行，退出游戏后会自动恢复。");
                try
                {
                    if (!Recover(null))
                        throw new InvalidOperationException("请先打开网易云音乐，再恢复输出。");
                }
                finally { mutex.ReleaseMutex(); }
            }
        }

        [STAThread] internal static int Main(string[] args)
        {
            bool inspect=args.Length==1 && args[0]=="--inspect";
            try {
                if(inspect){
                    using(var p=Music(null)){if(p==null)throw new InvalidOperationException("网易云未运行。");using(var r=new WindowsRoutes(p)){Console.WriteLine("PID "+p.Id);Console.WriteLine("Target "+Cable());for(int i=0;i<3;i++)Console.WriteLine("role "+i+" = "+r.Read(i));}}
                } else if(args.Length==3 && args[0]=="--guard")Guard(args[1],Int32.Parse(args[2]));
                else if(args.Length==1 && args[0]=="--restore")RestoreOnly();
                else if(args.Length==0)Setup.Show();
                else if(args.Length==2 && args[0]=="--verify-pause")RadioInstall.Apply(args[1],false);
                else if(args.Length==1 && args[0]=="--attach")StartGame(true,null);
                else if(args.Length==2 && args[0]=="--play"){
                    if(Setup.Valid(args[1]))StartGame(false,args[1]);
                    else Setup.Show();
                }
                else if(args.Length==1 && args[0]=="--install-auto"){
                    var path=Setup.Find();
                    if(path==null)return 3;
                    Setup.Install(path);
                }
                else return 2;
                return 0;
            }catch(Exception ex){if(inspect || (args.Length>0 && (args[0]=="--install-auto" || args[0]=="--verify-pause")))Console.Error.WriteLine(ex);else if(args.Length==0 || args[0]=="--play" || args[0]=="--attach" || args[0]=="--restore")MessageBox.Show(ex.Message,"网易云 · 地平线电台",MessageBoxButtons.OK,MessageBoxIcon.Information);return 1;}
        }
    }
}
