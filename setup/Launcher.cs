using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
[assembly:AssemblyProduct("ШТОРМ")]
[assembly:AssemblyTitle("ШТОРМ")]
[assembly:AssemblyVersion("1.0.4.0")]
[assembly:AssemblyInformationalVersion("1.0.4")]
static class Launcher {
    [STAThread] static int Main(string[] args){
        string root=AppDomain.CurrentDomain.BaseDirectory;
        string app=Path.Combine(root,"bin","STORM.exe");
        try{
            if(!File.Exists(app))throw new IOException("Не найден файл bin\\STORM.exe. Переустановите ШТОРМ.");
            bool check=Array.IndexOf(args,"--verify-layout")>=0;
            string flag=check?"--verify-layout":Array.IndexOf(args,"--guest")>=0?"--guest":Array.IndexOf(args,"--autostart")>=0?"--autostart":"";
            using(var p=Process.Start(new ProcessStartInfo(app,flag){UseShellExecute=false,WorkingDirectory=root})){
                if(!check)return 0;
                if(!p.WaitForExit(20000))return 2;
                return p.ExitCode;
            }
        }catch(Exception ex){if(Array.IndexOf(args,"--verify-layout")<0)MessageBox.Show(ex.Message,"ШТОРМ");return 1;}
    }
}