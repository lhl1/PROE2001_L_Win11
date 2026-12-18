using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Pro/ENGINEER 2001 Win10/11 优化版 (LHL)")]
[assembly: AssemblyDescription("Pro/ENGINEER 2001 Windows 10/11 硬件加速兼容层 - LHL | https://github.com/lhl1/PROE2001_L_Win11")]
[assembly: AssemblyCompany("LHL (https://github.com/lhl1/PROE2001_L_Win11)")]
[assembly: AssemblyProduct("Pro/ENGINEER 2001 Win10/11 (LHL)")]
[assembly: AssemblyCopyright("LHL - https://github.com/lhl1/PROE2001_L_Win11")]
[assembly: AssemblyVersion("2001.280.4.0")]

// This launcher is adjacent to the supplied program. It never writes to its installation.
internal static partial class Launcher
{
    static string root, machine, runDir, work, log, converter, configDir;
    static int port;
    static Process server;
    static bool test;
    static bool glCompat = true;
    static bool glTrace = false;
    static bool useLaa = true;
    static readonly string[] samples = {"exercise1_1.prt","exercise1_2.prt","exercise1.asm"};

    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
    static extern uint GetShortPathName(string path, StringBuilder buffer, int length);

    static string LegacyPath(string path, int max)
    {
        path = Path.GetFullPath(path);
        const string safe = @"^[A-Za-z]:\\[A-Za-z0-9_~.\\-]+$";
        if (path.Length<=max && Regex.IsMatch(path,safe)) return path;
        var sb = new StringBuilder(1024);
        uint n = GetShortPathName(path,sb,sb.Capacity);
        if (n>0 && n<=max && Regex.IsMatch(sb.ToString(),safe)) return sb.ToString();
        throw new IOException("Pro/E 2001 无法可靠地使用这个目录。请选用较短的本地英文路径。\r\n"+path);
    }
    static string Folder(string dir)
    {
        Directory.CreateDirectory(dir);
        return Path.GetFullPath(dir);
    }
    static void Log(string line)
    {
        if (log!=null) File.AppendAllText(log,DateTime.Now.ToString("HH:mm:ss")+"  "+line+Environment.NewLine,Encoding.UTF8);
    }
    static string Hash(string path)
    {
        using (var file=File.OpenRead(path))
        using (var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
    }
    static void CheckFiles()
    {
        foreach(string line in File.ReadAllLines(Path.Combine(root,@"Win10\core.sha256"),Encoding.UTF8)) {
            string relative=line.Substring(66);
            string file=Path.Combine(root,relative);
            if (!File.Exists(file) || !String.Equals(Hash(file),line.Substring(0,64),StringComparison.OrdinalIgnoreCase))
                throw new IOException("关键文件与本次验证版本不一致。请先与备份核对。\r\n"+relative);
        }
        if (!File.Exists(Path.Combine(root,"license.dat")))
            throw new FileNotFoundException("未找到本目录的 license.dat。请核对已有的 Pro/E 2001 授权。");
        Log("已核对核心文件。程序目录 "+root);
    }
    static string ImageConverter()
    {
        string original=Path.Combine(machine,@"obj\convert_image.exe");
        using(var f=new BinaryReader(File.OpenRead(original))) {
            f.BaseStream.Position=60;
            f.BaseStream.Position=f.ReadInt32()+4;
            if(f.ReadUInt16()!=0x0200) return original;
        }
        // Only the supplied Itanium image utility fails on this machine.
        // Use the tested, locally installed PTC utility for raster images only.
        const string expected="8469E4355C41E8D12DA0CDAD3C23F3C7810975FCC82780E8B1A93750B0BA1039";
        try {
            // GetShortPathName may require listing a parent folder. The optional
            // host-specific hint must refer to the same verified image binary.
            string hint=Path.Combine(root,@"Win10\ptc-image.txt");
            if (File.Exists(hint)) {
                string path=File.ReadAllText(hint).Trim();
                if(Regex.IsMatch(path,@"\A[A-Za-z]:\\[A-Za-z0-9_.~\\-]+\.exe\z",RegexOptions.IgnoreCase) &&
                    File.Exists(path) && Hash(path)==expected) {
                    Log("仅光栅图像转换使用本机 PTC 工具 "+path);
                    return path;
                }
            }
        } catch (Exception ex) { Log("图像路径提示不可用。"+ex.Message); }
        try {
        if (Environment.Is64BitOperatingSystem) {
            using (var hive=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry64))
            using (var keys=hive.OpenSubKey(@"SOFTWARE\PTC\PTC Creo Common Files")) {
                if(keys!=null) foreach(string v in keys.GetSubKeyNames()) {
                    using(var key=keys.OpenSubKey(v)) {
                        string baseDir=key==null ? null : key.GetValue("InstallDir") as string;
                        if(String.IsNullOrEmpty(baseDir)) continue;
                        string exe=Path.Combine(baseDir,@"x86e_win64\obj\convert_image.exe");
                        if(File.Exists(exe) && Hash(exe)==expected) {
                            string shortExe=LegacyPath(exe,120);
                            Log("仅光栅图像转换使用 "+exe);
                            return shortExe;
                        }
                    }
                }
            }
        }
        } catch (Exception ex) { Log("图像转换器不可用。"+ex.Message); }
        Log("警告：未找到已验证的 PTC 图像工具。原 IA-64 转换工具在本系统不可用。");
        return original;
    }
    static ProcessStartInfo Command(string exe,string args,string cwd)
    {
        var info=new ProcessStartInfo(exe,args);
        info.UseShellExecute=false;
        info.CreateNoWindow=true;
        info.WorkingDirectory=cwd;
        var e=info.EnvironmentVariables;
        foreach (string key in "PTC_BMODE PTCPATH PRO_DIRECTORY PRODIR PROOBJ_START_DIRECTORY".Split(' ')) e.Remove(key);
        e["PATH"]=root+@"\bin;"+machine+@"\obj;"+Environment.SystemDirectory+";"+Environment.GetEnvironmentVariable("WINDIR");
        if(e["PROCESSOR_ARCHITECTURE"]!="AMD64" && e["PROCESSOR_ARCHITECTURE"]!="x86")
            e["PROCESSOR"]="INTEL_486"; // Original PTC fallback for the x86 executable.
        e["PTCNMSPORT"]=port.ToString();
        e["PTC_D_LICENSE_FILE"]=e["LM_LICENSE_FILE"]=Path.Combine(root,"license.dat");
        e["LANG"]=Encoding.Default.CodePage==936 ? "chinese_cn" : "usascii";
        e["W10_WORK"]=work;
        e["W10_IMAGE"]=converter;
        if(!test && !String.IsNullOrEmpty(configDir)) e["HOME"]=configDir;
        if(glCompat) {
            e["PROE_GL_COMPAT"]="1";
            e["PROE_GL_OPT"]="1";
            if(glTrace && !String.IsNullOrEmpty(runDir)) e["PROE_GL_TRACE"]=Path.Combine(runDir,"gl_trace.log");
            else e.Remove("PROE_GL_TRACE");
        } else {
            e["PROE_GL_COMPAT"]="0";
            e["PROE_GL_OPT"]="0";
            e.Remove("PROE_GL_TRACE");
        }
        if(test) e["TEMP"]=e["TMP"]=runDir;
        return info;
    }
    static int Query(string action)
    {
        using (Process p=Process.Start(Command(Path.Combine(machine,@"nms\nmsq.exe"),"-quiet "+action,runDir))) {
            if(!p.WaitForExit(6000)) { if(!p.HasExited)p.Kill(); return -1; }
            return p.ExitCode;
        }
    }
    static void StopOwnedServer()
    {
        if(server==null) return;
        try {
            if(!server.HasExited) {
                try { Query("-shutdown"); } catch {}
                if(!server.WaitForExit(3000) && !server.HasExited) server.Kill();
            }
        } finally { server.Dispose(); server=null; }
    }
    static void StartServer()
    {
        string[] choices={Path.Combine(machine,@"nms\nmsd.exe"),Path.Combine(root,@"Win10\nmsd_2001280.exe")};
        foreach(string file in choices) {
            var socket=new TcpListener(IPAddress.Any,0);
            try { socket.Start(); port=((IPEndPoint)socket.LocalEndpoint).Port; }
            finally { socket.Stop(); }
            server=Process.Start(Command(file,"-noservice -timeout 300",runDir));
            for(int i=0;i<5;i++) {
                if(server.WaitForExit(200)) break;
                // Use the same host selection as the supplied proe2001.bat.
                if(Query("-ping")==0 && !server.HasExited) {
                    Log("名称服务通过原版 nmsq 检查  "+Path.GetFileName(file)+"  端口 "+port);
                    return;
                }
            }
            Log(Path.GetFileName(file)+" 未能提供通信。");
            StopOwnedServer();
        }
        throw new IOException("名称服务不能正常通信，已中止启动。");
    }
}
