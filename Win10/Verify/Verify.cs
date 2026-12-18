using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

// Separate optional verification executable. No Java component is loaded by the launcher.
internal static partial class Launcher
{
    const string reportHash="B179B15338CAA3160FA6F53942CEB6F9DC6A19412F22337C10B7D727409F9DA7";
    static readonly string[] parts={"exercise1_1.prt","exercise1_2.prt","exercise1.asm","ncmdl_bar.prt","ncmdl_billet.prt",
        "exercise4.prt","ms4.prt","ph_6.prt","singtip2.prt","tp25way.prt","fixed_sing_tip.asm"};
    static string verify;
    static string Sample(string name)
    {
        if(name.StartsWith("exercise1"))return @"jlink\jlink_tutorial\exercise_1_and_2";
        if(name.StartsWith("ncmdl_"))return @"text\ncmdl_data";
        if(name=="exercise4.prt")return @"jlink\jlink_tutorial\exercise_4";
        return @"text\probes\fixed_sing_tip";
    }
    static void RunTest(string dir)
    {
        string java=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),@"Java\j2re1.4.2\bin\java.exe");
        if(!File.Exists(java))throw new IOException("本机未找到本次测试使用的 32 位 Java 运行环境。");
        work=dir;
        File.Copy(Path.Combine(verify,"Inspect.class"),Path.Combine(dir,"Inspect.class"));
        File.WriteAllLines(Path.Combine(dir,"models.txt"),parts,Encoding.ASCII);
        File.WriteAllText(Path.Combine(dir,"vary-samples"),"");
        string jars=Path.Combine(root,@"text\java");
        string cp=dir+";"+jars+@"\pfcn.jar;"+jars+@"\cipjavan.jar;"+jars+@"\pfcasync.jar";
        File.WriteAllText(Path.Combine(dir,"measure.bat"),
            "@echo off\r\necho %* >rpc.log\r\nstart \"\" /b /wait \""+Path.Combine(root,"ProE2001-Win10.exe")+"\" %* >>rpc.log 2>&1\r\necho %errorlevel% >>rpc.log\r\n",Encoding.ASCII);
        string args="-cp "+cp+" Inspect \"measure.bat -g:no_graphics -i:rpc_input\"";
        var psi=Command(java,args,dir);
        var e=psi.EnvironmentVariables;
        e["COMSPEC"]=Path.Combine(Environment.SystemDirectory,"cmd.exe");
        e["COMPUTERNAME"]=Environment.MachineName;
        e["PATH"]=Path.GetDirectoryName(java)+";"+machine+@"\lib;"+machine+@"\deflib;"+e["PATH"];
        e["PRODIR"]=e["PRO_DIRECTORY"]=root;
        e["PRO_COMM_MSG_EXE"]=machine+@"\obj\pro_comm_msg.exe";
        e["CLASSPATH"]=cp;
        Log("启动独立 J-Link 检查 "+dir);
        using(Process p=Process.Start(psi)) {
            if(!p.WaitForExit(180000)) {
                if(!p.HasExited)p.Kill();
                throw new IOException("J-Link 检查超时。");
            }
            if(p.ExitCode!=0)throw new IOException("J-Link 返回 "+p.ExitCode);
        }
        string report=Path.Combine(dir,"results.txt");
        if(Hash(report)!=reportHash)throw new IOException("数值记录与原版基准不同，请核对 "+report);
        Log("PASS  9 个零件、2 套装配、103 个尺寸和两个参数修改试验与原版基准一致。");
    }
    [STAThread]
    static int Main(string[] args)
    {
        bool quiet=args.Length==1 && args[0]=="--quiet";
        try {
            test=true;
            verify=Path.GetDirectoryName(Application.ExecutablePath);
            root=LegacyPath(Path.GetFullPath(Path.Combine(verify,@"..\..")),79);
            machine=Path.Combine(root,"i486_nt");
            runDir=LegacyPath(Folder(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ProE2001-W10",DateTime.Now.ToString("yyyyMMdd-HHmmss-")+Process.GetCurrentProcess().Id)),110);
            log=Path.Combine(runDir,"geometry.log");
            CheckFiles();
            if(Hash(Path.Combine(verify,"Inspect.class"))!="0D00760BBF0ADB1459674C6290231A3E9F82CB53800CFCAE4551BA9577623A69" ||
               Hash(Path.Combine(verify,"baseline.txt"))!=reportHash)throw new IOException("验证程序或基准文件已改变。");
            work=runDir;
            converter=ImageConverter();
            string first=Folder(Path.Combine(runDir,"save"));
            string second=Folder(Path.Combine(runDir,"reopen"));
            foreach(string name in parts)File.Copy(Path.Combine(root,Sample(name),name),Path.Combine(first,name));
            File.WriteAllText(Path.Combine(first,"write-versions"),"");
            File.WriteAllText(Path.Combine(first,"config.pro"),"save_objects all\r\n",Encoding.ASCII);
            StartServer();
            RunTest(first);
            foreach(string name in parts) {
                var file=Directory.GetFiles(first,name+".*")
                    .Where(v=>String.Equals(Path.GetFileNameWithoutExtension(v),name,StringComparison.OrdinalIgnoreCase)
                        && System.Text.RegularExpressions.Regex.IsMatch(Path.GetExtension(v),@"^\.[1-9][0-9]*$"))
                    .OrderByDescending(v=>Int32.Parse(Path.GetExtension(v).Substring(1))).First();
                if(new FileInfo(file).Length<1024)throw new IOException("存盘文件大小异常。");
                File.Copy(file,Path.Combine(second,Path.GetFileName(file)));
                Log("重开 "+Path.GetFileName(file));
            }
            RunTest(second);
            Log("PASS  两次独立会话的数值记录 SHA-256 均为 "+reportHash);
            if(!quiet)MessageBox.Show("样件数值及保存重开检查通过。请按项目核对单位和跨语言标注。\r\n"+log,"Pro/E 2001 样件验证");
            return 0;
        } catch(Exception ex) {
            Log("FAIL  "+ex.ToString());
            if(!quiet)MessageBox.Show(ex.Message+"\r\n"+log,"Pro/E 2001 样件验证",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return 1;
        } finally { StopOwnedServer(); }
    }
}
