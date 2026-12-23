using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

// Only the current user's Startup folder is used. Neither the target nor
// the shortcut path comes from the WebView.
sealed class WindowsStartup {
    const string Marker="--autostart";
    const string Description="ШТОРМ • Запуск при входе в Windows";
    readonly string folder,exe,file;
    public WindowsStartup(string directory,string executable){
        if(!Path.IsPathFullyQualified(directory)||!Path.IsPathFullyQualified(executable))throw new IOException();
        folder=directory;
        exe=Path.GetFullPath(executable);
        file=Path.Combine(folder,"ШТОРМ.lnk");
    }

    [ComImport,Guid("00021401-0000-0000-C000-000000000046")]
    class ShellLink {}
    [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW {
        void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int count,IntPtr data,uint flags);
        void GetIDList(out IntPtr list);
        void SetIDList(IntPtr list);
        void GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder text,int count);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)]string text);
        void GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int count);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)]string path);
        void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder args,int count);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)]string args);
        void GetHotkey(out short key);
        void SetHotkey(short key);
        void GetShowCmd(out int show);
        void SetShowCmd(int show);
        void GetIconLocation([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int count,out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)]string path,int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)]string path,uint reserved);
        void Resolve(IntPtr window,uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)]string path);
    }
    public string Status(){
        FileAttributes flags;
        try{flags=File.GetAttributes(file);}
        catch(FileNotFoundException){return "off";}
        catch(DirectoryNotFoundException){return "off";}
        if((flags&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)return "conflict";
        var link=(IShellLinkW)new ShellLink();
        try{
            ((IPersistFile)link).Load(file,0);
            var args=new StringBuilder(512);
            var text=new StringBuilder(512);
            var path=new StringBuilder(32768);
            link.GetArguments(args,args.Capacity);
            link.GetDescription(text,text.Capacity);
            if(args.ToString()!=Marker||text.ToString()!=Description)return "conflict";
            link.GetPath(path,path.Capacity,IntPtr.Zero,4); // SLGP_RAWPATH, no Resolve or shell prompts.
            return string.Equals(exe,path.ToString(),StringComparison.OrdinalIgnoreCase)?"on":"other";
        }finally{Marshal.FinalReleaseComObject(link);}
    }
    public string Set(bool enable){
        string before=Status();
        if(before=="conflict"||before==(enable?"on":"off"))return before;
        if(!enable){
            File.Delete(file);
            return Status();
        }
        if(!File.Exists(exe))throw new FileNotFoundException();
        Directory.CreateDirectory(folder);
        var link=(IShellLinkW)new ShellLink();
        try{
            link.SetPath(exe);
            link.SetWorkingDirectory(Path.GetDirectoryName(exe)!);
            link.SetArguments(Marker);
            link.SetDescription(Description);
            ((IPersistFile)link).Save(file,true);
        }finally{Marshal.FinalReleaseComObject(link);}
        return Status();
    }
}

sealed partial class StormWindow {
    void AutoStart(bool? enable=null){
        if(test||guest){Post(new{kind="autoStart",status="guest"});return;}
        string status="unknown",error="";
        try{
            var folder=Environment.GetFolderPath(Environment.SpecialFolder.Startup,Environment.SpecialFolderOption.DoNotVerify);
            var startup=new WindowsStartup(folder,AppFiles.Launcher);
            status=enable is bool desired?startup.Set(desired):startup.Status();
            if(enable.HasValue&&status!=(enable.Value?"on":"off"))error="Настройка автозапуска не изменилась.";
        }catch(Exception e)when(e is not OutOfMemoryException){
            error=enable.HasValue?"Не удалось изменить автозапуск. Проверьте доступ к папке автозагрузки Windows.":"Не удалось проверить автозапуск Windows.";
        }
        Post(new{kind="autoStart",status,error,changed=enable.HasValue&&error==""});
    }
}
