using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal static partial class Launcher
{
    // Use PTC's own startup hook. Its setvars helper creates/deletes a fixed filename,
    // so run the original .bat in a private folder, then switch to the model directory.
    const string hook =
        "@echo off\r\n"+
        "if /i not \"%PRO_DIRECTORY%\"==\"%W10_ROOT%\" exit 21\r\n"+
        "set \"LM_LICENSE_FILE=%PTC_D_LICENSE_FILE%\"\r\n"+
        "set \"PRO_IMAGE_CONVERTER=%W10_IMAGE%\"\r\n"+
        "set \"slashw=/w\"\r\n"+
        "cd /d \"%W10_WORK%\" || exit 22\r\n";
    static DateTime Updated(string file)
    {
        return File.Exists(file) ? File.GetLastWriteTimeUtc(file) : DateTime.MinValue;
    }
    static string BatchFile()
    {
        string original=Path.Combine(root,@"bin\proe2001.bat");
        string laaExe=Path.Combine(machine,@"obj\xtop_laa.exe");
        bool wantLaa=useLaa && File.Exists(laaExe);
        if (!wantLaa) {
            string helper=Path.Combine(root,@"bin\i486_nt_ptc_setvars.exe");
            string vars=Path.Combine(runDir,"ptc_setvars.bat");
            using(var p=Process.Start(Command(helper,original+" proe2001 bat",runDir))) {
                if(!p.WaitForExit(5000)) { if(!p.HasExited)p.Kill(); throw new IOException("目录助手超时。"); }
                if(p.ExitCode==0 && File.Exists(vars)) {
                    foreach(string line in File.ReadAllLines(vars,Encoding.Default))
                        if(String.Equals(line.Trim(),"set PRODIR="+root,StringComparison.OrdinalIgnoreCase)) {
                            Log("原版目录检测正常，使用 bin\\proe2001.bat。");
                            return original;
                        }
                }
            }
        }
        // Keep the original commands. Correct PRODIR (and optionally switch to 4GB LAA xtop_laa) in a per-session copy.
        string script=File.ReadAllText(original,Encoding.ASCII);
        const string call="call ptc_setvars.bat";
        if(!script.Contains(call))throw new IOException("原批处理版本不符。");
        script=script.Replace(call,call+"\r\nset \"PRODIR=%W10_ROOT%\"");
        if (wantLaa) {
            const string xtopCmd="\"%PRO_DIRECTORY%\\%MC%\\obj\\xtop\"";
            if (script.Contains(xtopCmd)) {
                script=script.Replace(xtopCmd,"\"%PRO_DIRECTORY%\\%MC%\\obj\\xtop_laa\"");
                Log("大地址空间 4GB 模式已启用 (xtop_laa.exe)。");
            }
        } else {
            Log("原目录助手未返回正确路径。仅在本次批处理副本中补入 PRODIR。");
        }
        string copy=Path.Combine(runDir,"proe2001.bat");
        File.WriteAllText(copy,script,Encoding.ASCII);
        return copy;
    }
    static void Launch(string arguments,string folder)
    {
        work=LegacyPath(folder,120);
        string output=Path.Combine(work,"std.out");
        DateTime before=Updated(output);
        string batch=BatchFile();
        var psi=Command(Path.Combine(Environment.SystemDirectory,"cmd.exe"),
            @"/d /q /v:off /c call "+batch+" "+arguments+@" >>"+runDir+@"\startup.log 2>&1",runDir);
        psi.EnvironmentVariables["W10_ROOT"]=root;
        Log("工作目录 "+work);
        int code;
        using(Process process=Process.Start(psi)) {
            process.WaitForExit();
            code=process.ExitCode;
        }
        Log("原批处理退出码 "+code);
        if(code!=0)throw new IOException("原版启动脚本返回 "+code+"。请检查工作目录和 std.out。");
        if(Updated(output)==before)return;
        string msg;
        using(var stream=new FileStream(output,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
        using(var reader=new StreamReader(stream,Encoding.Default)){
            var buf=new char[32768];
            msg=new string(buf,0,reader.ReadBlock(buf,0,buf.Length));
        }
        if(Regex.IsMatch(msg,"License request failed|FLEXlm error|Failed to initialize communications|Exception - code|trail file out of sequence",RegexOptions.IgnoreCase))
            throw new IOException("原程序报告许可、通信或执行错误，请检查 "+output);
        if(msg.IndexOf("integrity",StringComparison.OrdinalIgnoreCase)>=0)
            Log("注意：原程序报告跨语言数据完整性警告，请核对文字和标注。");
    }
    static void TestModel(string folder,string filename,string kind,bool display)
    {
        string dir=Folder(Path.Combine(runDir,folder));
        bool asm=kind=="ASSEMBLY";
        if(asm) {
            foreach(string f in samples) File.Copy(Path.Combine(root,@"jlink\jlink_tutorial\exercise_1_and_2",f),Path.Combine(dir,f));
        } else File.Copy(Path.Combine(root,"templates",filename),Path.Combine(dir,filename));
        string[] commands={
            "!trail file version No. 1151",
            "!Pro/ENGINEER  TM  2001  (c) 1988-2001 by Wisdom Systems  All Rights Reserved.",
            "#"+kind,"#RETRIEVE",filename,
            "~ Activate \u0060main_dlg_cur\u0060 \u0060File.psh_save\u0060",filename.ToUpperInvariant(),
            "~ Activate \u0060main_dlg_cur\u0060 \u0060File.psh_exit\u0060",
            "~ Activate \u0060UI Message Dialog\u0060 \u0060yes\u0060"
        };
        File.WriteAllLines(Path.Combine(dir,"check.txt"),commands,Encoding.ASCII);
        File.WriteAllText(Path.Combine(dir,"config.pro"),"save_objects all\r\ntrail_delay "+(display?"4":"0")+"\r\n",Encoding.ASCII);
        Launch(display?"check.txt":"-g:no_graphics check.txt",dir);
        string result=Path.Combine(dir,filename+".2");
        string trail=File.ReadAllText(Path.Combine(dir,"trail.txt.1"),Encoding.Default);
        if(!File.Exists(result) || new FileInfo(result).Length<1024 || !trail.Contains("File.psh_exit") ||
            trail.IndexOf(filename,StringComparison.OrdinalIgnoreCase)<0)
            throw new IOException("未能确认样件读取、保存和退出。"+dir);
        if(asm)foreach(string name in samples)
            if(trail.IndexOf(name,StringComparison.OrdinalIgnoreCase)<0)
                throw new IOException("未能确认装配引用 "+name);
        Log("PASS  "+filename+" → "+filename+".2  "+new FileInfo(result).Length+" B");
    }
    static void Verify(bool display)
    {
        Launch("-v",runDir);
        string version=File.ReadAllText(Path.Combine(runDir,"pro.ver")).Trim();
        if(!version.Contains("2001280"))throw new IOException("主程序版本不符。");
        Log("PASS  "+version);
        TestModel("asm","exercise1.asm","ASSEMBLY",display);
        if(!display) {
            TestModel("drw","a4_drawing.drw","DRAWING",false);
            if(converter!=Path.Combine(machine,@"obj\convert_image.exe")) CheckImage();
        }
        Log("PASS  测试完成。测试配置只在样件目录中生效。");
    }
    static void CheckImage()
    {
        using(var input=new System.Drawing.Bitmap(24,16,System.Drawing.Imaging.PixelFormat.Format24bppRgb)) {
            for(int y=0;y<16;y++)for(int x=0;x<24;x++)
                input.SetPixel(x,y,System.Drawing.Color.FromArgb(10*x,15*y,(x+3*y)*3));
            input.Save(Path.Combine(runDir,"input.bmp"),System.Drawing.Imaging.ImageFormat.Bmp);
            using(var p=Process.Start(Command(converter,"-I BMP input.bmp -O TIFF result.tif",runDir))) {
                if(!p.WaitForExit(15000)) { if(!p.HasExited)p.Kill(); throw new IOException("图像转换超时。"); }
                if(p.ExitCode!=0)throw new IOException("PTC 图像转换失败。");
            }
            using(var result=new System.Drawing.Bitmap(Path.Combine(runDir,"result.tif"))) {
                if(result.Size!=input.Size)throw new IOException("图像尺寸不符。");
                for(int y=0;y<16;y++)for(int x=0;x<24;x++)
                    if((result.GetPixel(x,y).ToArgb()&0xffffff)!=(input.GetPixel(x,y).ToArgb()&0xffffff))
                        throw new IOException("转换前后 RGB 不一致。");
            }
            Log("PASS  BMP → TIFF  24×16，384 个像素的 RGB 均一致。");
        }
    }
    [STAThread]
    static int Main(string[] args)
    {
        var rest = new System.Collections.Generic.List<string>();
        foreach(string a in args) {
            if(a=="--about") {
                MessageBox.Show(
                    "Pro/ENGINEER 2001 (2001280) Windows 10/11 硬件加速兼容版\r\n" +
                    "署名: LHL\r\n" +
                    "项目主页: https://github.com/lhl1/PROE2001_L_Win11\r\n\r\n" +
                    "核心特性:\r\n" +
                    "- 双屏原生硬件 OpenGL 解锁 & 硬件 ICD PFD 升级\r\n" +
                    "- Windows 10/11 DWM 前缓冲刷新合并 & 线框合批\r\n" +
                    "- Creo 9 启发的自适应 GPU VBO 显存缓存 (按物理内存/显存动态分配至 1GB + 实时 VA 防溢出保护)\r\n" +
                    "- 4GB 大地址空间模式 (xtop_laa.exe，32 位 x86 架构理论极限，支持 200 万面级超大 STL)\r\n" +
                    "- 零改动磁盘原版 xtop.exe，默认从 \\configL 加载快捷键与界面配置",
                    "Pro/ENGINEER 2001 [LHL]", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }
            if(a=="--stock-gl") glCompat=false;
            else if(a=="--gl-trace") glTrace=true;
            else if(a=="--no-laa") useLaa=false;
            else rest.Add(a);
        }
        args = rest.ToArray();
        test=args.Length==1 && (args[0]=="--check" || args[0]=="--display-check");
        bool rpc=args.Length==3 && args[0]=="-g:no_graphics" && args[1]=="-i:rpc_input" &&
            Regex.IsMatch(args[2],@"\A-rpc:[A-Za-z0-9_.-]+:[0-9]+:\.:-1\z");
        try {
            root=LegacyPath(Path.GetDirectoryName(Application.ExecutablePath),79);
            machine=Path.Combine(root,"i486_nt");
            string cfg=Path.Combine(root,"configL");
            if(!test && !rpc && Directory.Exists(cfg)) configDir=LegacyPath(cfg,120);
            string home=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            runDir=LegacyPath(Folder(Path.Combine(home,"ProE2001-W10",
                DateTime.Now.ToString("yyyyMMdd-HHmmss-")+Process.GetCurrentProcess().Id)),110);
            log=Path.Combine(runDir,"run.log");
            Log("Pro/ENGINEER 2001 Win10/11 硬件优化版 | 署名: LHL | https://github.com/lhl1/PROE2001_L_Win11");
            if(!String.IsNullOrEmpty(configDir)) Log("默认配置目录 "+configDir);
            Log("图形兼容层 " + (glCompat ? ("已启用 (硬件 OpenGL + DWM 刷新合并" + (glTrace ? " + 剖析日志" : "") + ")") : "已停用 (--stock-gl)"));
            CheckFiles();
            converter=ImageConverter();
            File.WriteAllText(Path.Combine(runDir,"ptc_startup.bat"),hook,Encoding.ASCII);
            work=runDir;
            if(rpc) {
                // Asynchronous J-Link must use the caller's own PTC name service.
                if(!int.TryParse(Environment.GetEnvironmentVariable("PTCNMSPORT"),out port)
                   || port<=0 || port>65535 || Query("-ping")!=0) throw new IOException("J-Link 通信检查失败。");
                Launch(String.Join(" ",args),Environment.CurrentDirectory);
            } else {
                StartServer();
                if(test) Verify(args[0]=="--display-check");
                else if(args.Length==0) {
                    if(!String.IsNullOrEmpty(configDir)) Launch("",configDir);
                    else {
                        string docs=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                        Launch("",Folder(Path.Combine(docs,"ProE2001-2001280")));
                    }
                } else if(args.Length==1 && Directory.Exists(args[0])) Launch("",args[0]);
                else if(args.Length==1 && File.Exists(args[0]) && Regex.IsMatch(Path.GetFileName(args[0]),
                    @"\A[a-zA-Z0-9_.-]+\.(?:prt|asm|drw)(?:\.[0-9]+)?\z",RegexOptions.IgnoreCase)) {
                    string file=Path.GetFullPath(args[0]);
                    Launch(Path.GetFileName(file),Path.GetDirectoryName(file));
                } else throw new ArgumentException("请直接启动程序，或拖入一个工作目录、零件、装配或工程图。");
            }
            return 0;
        } catch(Exception ex) {
            try { Log("FAIL  "+ex.Message); } catch {}
            if(!test && !rpc) MessageBox.Show(ex.Message+"\r\n"+log+"\r\n项目主页: https://github.com/lhl1/PROE2001_L_Win11","Pro/ENGINEER 2001 [LHL]",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return 1;
        } finally { StopOwnedServer(); }
    }
}
