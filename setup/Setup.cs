using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using Forms=System.Windows.Forms;
using System.Reflection;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Microsoft.Win32;
[assembly:AssemblyTitle("Установка ШТОРМ")]
[assembly:AssemblyProduct("ШТОРМ")]
[assembly:AssemblyVersion("1.0.4.0")]
partial class Setup {
 const string Product="ШТОРМ", Release="1.0.4", Marker=".storm-install";
 const string Reg=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\STORM.BigPicture";
 static string DefaultPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","STORM");
 static string root=DefaultPath, previous="",testRecord="";
 static string shortcuts=Environment.GetFolderPath(Environment.SpecialFolder.Programs,Environment.SpecialFolderOption.DoNotVerify);
 [System.Runtime.InteropServices.DllImport("shell32.dll",ExactSpelling=true,CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern void SHChangeNotify(int change,uint flags,string path,IntPtr unused);
 static void RefreshPrograms(){
    // SHCNE_UPDATEDIR, SHCNF_PATHW. Let Explorer refresh its list after a committed change.
    if(!test&&Directory.Exists(shortcuts))SHChangeNotify(0x1000,0x0005,shortcuts,IntPtr.Zero);
 }
 static string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
 static string startup=Environment.GetFolderPath(Environment.SpecialFolder.Startup);
 static bool test=false;
 static void Require(bool ok,string reason){if(!ok)throw new IOException(reason);}
 static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static string Exe(string path){return Path.Combine(path,"STORM.exe");}
 static bool Managed(string dir){
    if(String.IsNullOrEmpty(dir)||dir.Length<4||!Path.IsPathRooted(dir)||!File.Exists(Path.Combine(dir,Marker)))return false;
    if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)return false;
    var files=File.ReadAllLines(Path.Combine(dir,Marker));
    return files.Contains("STORM.exe")&&files.Contains("Uninstall.exe")&&files.Contains(@"ui\index.html");
 }
 static string FindInstalled(){
    string path=test?testRecord:Registry.GetValue(@"HKEY_CURRENT_USER\"+Reg,"InstallLocation",null) as string;
    if(!String.IsNullOrEmpty(path)&&Managed(path))return Path.GetFullPath(path).TrimEnd('\\');
    return Managed(DefaultPath)?DefaultPath:"";
 }
 static void Link(string dir,bool create,bool keepOnly){
    if(String.IsNullOrEmpty(dir)||!Path.IsPathRooted(dir)){
       Require(!create||keepOnly,"Windows не вернула путь для создания ярлыка.");return;
    }
    string lnk=Path.Combine(dir,Product+".lnk");
    bool exists=File.Exists(lnk);
    if(!exists&&(!create||keepOnly))return;
    if(!exists)Directory.CreateDirectory(dir);
    dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
    dynamic link=shell.CreateShortcut(lnk);
    string exe=Exe(root);
    if(exists&&!Same(link.TargetPath,exe)&&(previous==""||!Same(link.TargetPath,Exe(previous)))){
       Require(!create||!Same(dir,shortcuts),"В меню «Пуск» уже есть ярлык ШТОРМ для другой программы. Переименуйте его или снимите галочку.");
       return;
    }
    if(Same(dir,startup)&&link.Arguments!="--autostart")return;
    if(!create){File.Delete(lnk);return;}
    link.TargetPath=exe;link.WorkingDirectory=root;link.IconLocation=exe+",0";
    if(Same(dir,shortcuts)){link.Description="ШТОРМ · STORM";link.WindowStyle=1;}
    link.Save();
    if(Same(dir,shortcuts)){
       Require(File.Exists(lnk)&&Same(shell.CreateShortcut(lnk).TargetPath,exe),"Не удалось сохранить ярлык ШТОРМ в меню «Пуск».");
    }
 }
 static void Register(bool shortcut,bool start,bool fault){
    var saved=new Dictionary<string,byte[]>();
    foreach(var folder in new[]{shortcuts,desktop,startup}){
       string file=Path.Combine(folder,Product+".lnk");
       saved[file]=File.Exists(file)?File.ReadAllBytes(file):null;
    }
    var original=new Dictionary<string,object>();
    bool registered=false;
    if(!test)using(var key=Registry.CurrentUser.OpenSubKey(Reg)){
       registered=key!=null;
       if(registered)foreach(var name in new[]{"DisplayName","DisplayVersion","DisplayIcon","InstallLocation","UninstallString","NoModify","NoRepair"})original[name]=key.GetValue(name);
    }
    try{
       SaveRegistration(shortcut,start,fault);
       RefreshPrograms();
    }catch{
       foreach(var entry in saved){
          if(entry.Value==null){if(File.Exists(entry.Key))File.Delete(entry.Key);}
          else if(!File.Exists(entry.Key)||!File.ReadAllBytes(entry.Key).SequenceEqual(entry.Value))File.WriteAllBytes(entry.Key,entry.Value);
       }
       if(!test){
          if(!registered)Registry.CurrentUser.DeleteSubKey(Reg,false);
          else using(var key=Registry.CurrentUser.CreateSubKey(Reg)){
             foreach(var entry in original){
                if(entry.Value==null)key.DeleteValue(entry.Key,false);else key.SetValue(entry.Key,entry.Value);
             }
          }
       }
       throw;
    }
 }
 static void SaveRegistration(bool shortcut,bool start,bool fault){
    Link(shortcuts,start,false);
    Link(desktop,shortcut,false);
    Link(startup,true,true);
    if(fault)throw new IOException("Rollback probe");
    if(test){testRecord=root;return;}
    using(var key=Registry.CurrentUser.CreateSubKey(Reg)){
       key.SetValue("DisplayName",Product+" · Big Picture");
       key.SetValue("DisplayVersion",Release);
       key.SetValue("DisplayIcon",Exe(root));
       key.SetValue("InstallLocation",root);
       key.SetValue("UninstallString","\""+Path.Combine(root,"Uninstall.exe")+"\"");
       key.SetValue("NoModify",1);key.SetValue("NoRepair",1);
    }
 }
 static void RemoveManaged(string dir,bool staging=false){
    if(!staging&&!Managed(dir))return;
    string marker=Path.Combine(dir,Marker);
    var folders=new HashSet<string>();
    foreach(string relative in File.ReadAllLines(marker)){
       if(String.IsNullOrWhiteSpace(relative)||relative.Contains("..")||relative.Contains(":")||Path.IsPathRooted(relative))continue;
       string p=Path.GetFullPath(Path.Combine(dir,relative));
       if(!p.StartsWith(dir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))continue;
       string sub=Path.GetDirectoryName(p);
       bool safe=true;
       while(!Same(sub,dir)){
          if(!Directory.Exists(sub)||(File.GetAttributes(sub)&FileAttributes.ReparsePoint)!=0){safe=false;break;}
          folders.Add(sub);sub=Path.GetDirectoryName(sub);
       }
       if(safe&&File.Exists(p))File.Delete(p);
    }
    foreach(var sub in folders.OrderByDescending(s=>s.Length))if(Directory.Exists(sub)&&!Directory.EnumerateFileSystemEntries(sub).Any())Directory.Delete(sub);
    File.Delete(marker);
    if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
 }
 static void Remove(){
    Require(Managed(root)&&Same(root,FindInstalled()),"Установка не найдена.");
    Link(shortcuts,false,false);Link(desktop,false,false);Link(startup,false,false);
    RefreshPrograms();
    RemoveManaged(root);
    if(test)testRecord="";else Registry.CurrentUser.DeleteSubKeyTree(Reg,false);
 }
 static void Locked(Action operation){
    bool owned;
    using(var mutex=new Mutex(true,@"Local\Storm.Launcher.v01",out owned)){
        Require(owned,"Закройте ШТОРМ и повторите попытку.");
        bool other;
        using(var guest=new Mutex(true,@"Local\Storm.Launcher.Guest",out other)){
            Require(other,"Закройте гостевой профиль ШТОРМ.");
            operation();
        }
    }
 }
 static void Wait(string value){
    int id;if(!int.TryParse(value,out id))throw new ArgumentException();
    try{using(var p=Process.GetProcessById(id))Require(p.WaitForExit(60000),"Закройте ШТОРМ.");}catch(ArgumentException){}
 }
#if !REMOVE
 const long Reserve=16L*1024*1024;
 static long required;
 static long PayloadSize(){
    using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload"))
    using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))return zip.Entries.Sum(e=>e.Length);
 }
 static string Target(string input){
    string s=Environment.ExpandEnvironmentVariables(input.Trim().Trim('"')).Replace('/','\\');
    Require(s.Length>=3&&Char.IsLetter(s[0])&&s[1]==':'&&s[2]=='\\'&&s.IndexOf(':',2)<0&&s.IndexOfAny(new[]{'*','?','"','|','<','>'})<0,"Укажите диск и папку, например D:\\Игры.");
    var path=Path.GetFullPath(s).TrimEnd('\\');
    if(path.Length==2)path+="\\";
    if(!Same(Path.GetFileName(path),"STORM")&&!Same(path,previous))path=Path.Combine(path,"STORM");
    Require(path.Length<170,"Выберите более короткий путь установки.");
    return path;
 }
 static long Space(string path){
    var drive=new DriveInfo(Path.GetPathRoot(path));
    Require(drive.IsReady&&(drive.DriveType==DriveType.Fixed||drive.DriveType==DriveType.Removable),"Выберите доступный локальный диск.");
    Require(!File.Exists(path),"По этому пути уже есть файл. Выберите другую папку.");
    if(Directory.Exists(path)){
       Require((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,"Выберите обычную папку, без перенаправления.");
       Require((Same(path,previous)&&Managed(path))||!Directory.EnumerateFileSystemEntries(path).Any(),"В этой папке уже есть другие файлы. Выберите другую папку.");
    }
    if(previous!=""&&!Same(previous,path)){
       Require(!path.StartsWith(previous+"\\",StringComparison.OrdinalIgnoreCase)&&!previous.StartsWith(path+"\\",StringComparison.OrdinalIgnoreCase),"Выберите папку вне прежней установки.");
    }
    long free=drive.AvailableFreeSpace;
    Require(free>=required+Reserve,"Недостаточно места. Выберите другой диск.");
    return free;
 }
 static string Suggest(){
    if(previous!="")return previous;
    try{Space(DefaultPath);return DefaultPath;}catch{}
    foreach(var d in DriveInfo.GetDrives()){
       try{
          if(d.DriveType!=DriveType.Fixed||!d.IsReady)continue;
          var p=Target(Path.Combine(d.RootDirectory.FullName,"Games"));Space(p);return p;
       }catch{}
    }
    return DefaultPath;
 }
 // Keep additional user files in place after an in-place reinstall.
 static void RestoreExtras(string source,string destination){
    foreach(var file in Directory.GetFiles(source)){
       var target=Path.Combine(destination,Path.GetFileName(file));
       if(!File.Exists(target)&&!Directory.Exists(target))File.Move(file,target);
    }
    foreach(var dir in Directory.GetDirectories(source)){
       var target=Path.Combine(destination,Path.GetFileName(dir));
       if(!Directory.Exists(target)&&!File.Exists(target))Directory.Move(dir,target);
       else if(Directory.Exists(target)&&(File.GetAttributes(dir)&FileAttributes.ReparsePoint)==0)RestoreExtras(dir,target);
    }
    if(!Directory.EnumerateFileSystemEntries(source).Any())Directory.Delete(source);
 }
 static void Install(bool shortcut,bool start,bool fault,Action<int> progress){
    Require(Same(previous,FindInstalled()),"Расположение ШТОРМ изменилось. Откройте установщик заново.");
    Space(root);
    Directory.CreateDirectory(Path.GetDirectoryName(root));
    bool existing=Directory.Exists(root),same=Same(root,previous);
    var parent=Path.GetDirectoryName(root);
    string stage=Path.Combine(parent,".storm-new-"+Guid.NewGuid().ToString("N")),backup=Path.Combine(parent,".storm-old-"+Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(stage);
    var files=new List<string>();
    string marker=Path.Combine(stage,Marker);
    long done=0;int last=0;
    try{
       using(var payload=Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload"))
       using(var zip=new ZipArchive(payload,ZipArchiveMode.Read)){
          foreach(var item in zip.Entries){
             if(item.Name.Length==0)continue;
             var path=Path.GetFullPath(Path.Combine(stage,item.FullName));
             Require(path.StartsWith(stage+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"Недопустимое имя файла.");
             Directory.CreateDirectory(Path.GetDirectoryName(path));
             files.Add(path.Substring(stage.Length+1));
             item.ExtractToFile(path);
             done+=item.Length;int pc=(int)(done*94/Math.Max(1,required));
             if(progress!=null&&pc!=last){progress(pc);last=pc;}
          }
       }
       Require(File.Exists(Exe(stage))&&File.Exists(Path.Combine(stage,"ui","index.html"))&&File.Exists(Path.Combine(stage,"Uninstall.exe")),"Комплект повреждён.");
       File.WriteAllLines(marker,files);
       if(existing){
          if(same){Require(Managed(root),"Папка изменилась.");Directory.Move(root,backup);}
          else Directory.Delete(root,false);
       }
       bool moved=false;
       try{
          Directory.Move(stage,root);moved=true;
          if(progress!=null)progress(97);
          Register(shortcut,start,fault);
       }catch{
          if(moved)Directory.Move(root,stage);
          if(existing&&same)Directory.Move(backup,root);
          else if(existing&&!Directory.Exists(root))Directory.CreateDirectory(root);
          throw;
       }
       if(previous!=""){
          try{
             RemoveManaged(same?backup:previous);
             if(same&&Directory.Exists(backup))RestoreExtras(backup,root);
          }
          catch(UnauthorizedAccessException){}catch(IOException){}
       }
       if(progress!=null)progress(100);
    }finally{
       if(Directory.Exists(stage)){File.WriteAllLines(marker,files);RemoveManaged(stage,true);}
    }
 }
 static void Test(){
    test=true;
    var box=Path.Combine(Environment.CurrentDirectory,"installer101-"+Guid.NewGuid().ToString("N"));
    DefaultPath=Path.Combine(box,"Local","Programs","STORM");
    desktop=Path.Combine(box,"Desktop");shortcuts=Path.Combine(box,"Programs");startup=Path.Combine(box,"Startup");
    previous=FindInstalled();root=Suggest();
    Require(root==DefaultPath&&Target(root)==root,"Default");
    string dir=Path.Combine(box,"Игры на ПК");
    root=Target(dir);
    Require(Same(root,Path.Combine(dir,"STORM"))&&Same(root,Target(root+"\\"))&&Target(@"D:\")==@"D:\STORM","Resolve");
    Directory.CreateDirectory(root);
    string foreign=Path.Combine(root,"other.txt");File.WriteAllText(foreign,"keep");
    bool blocked=false;try{Space(root);}catch(IOException){blocked=true;}
    Require(blocked&&File.ReadAllText(foreign)=="keep","Foreign files");
    File.Delete(foreign);
    int percent=0;
    Install(true,false,false,x=>{Require(x>=percent&&x<=100,"Progress");percent=x;});
    Require(percent==100&&!File.Exists(Path.Combine(shortcuts,Product+".lnk"))&&File.Exists(Path.Combine(desktop,Product+".lnk")),"Desktop");
    previous=FindInstalled();Require(Same(previous,root)&&Same(root,Suggest()),"Remember");
    string sample=Path.Combine(root,"ui","app.js");
    File.WriteAllText(sample,"first");
    try{Install(false,true,true,null);throw new Exception("No rollback");}catch(IOException ex){if(ex.Message!="Rollback probe")throw;}
    Require(!File.Exists(Path.Combine(shortcuts,Product+".lnk"))&&File.ReadAllText(sample)=="first"&&File.Exists(Path.Combine(desktop,Product+".lnk")),"Rollback");
    string user=Path.Combine(root,"ui","keep.txt");File.WriteAllText(user,"personal");
    Install(false,true,false,null);Require(File.Exists(Path.Combine(shortcuts,Product+".lnk"))&&File.ReadAllText(sample).Length>50000&&File.ReadAllText(user)=="personal","Update");
    Directory.CreateDirectory(startup);
    dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
    string menu=Path.Combine(shortcuts,Product+".lnk");
    Require(Same(shell.CreateShortcut(menu).TargetPath,Exe(root))&&shell.CreateShortcut(menu).WindowStyle==1,"Menu target");
    File.Delete(menu);Register(false,true,false);
    Require(File.Exists(menu)&&Same(shell.CreateShortcut(menu).TargetPath,Exe(root)),"Repair menu");
    dynamic other=shell.CreateShortcut(menu);other.TargetPath=Path.Combine(box,"Other.exe");other.Save();
    try{Register(false,true,false);throw new Exception("Conflict not reported");}catch(IOException ex){if(!ex.Message.Contains("другой программы"))throw;}
    Require(Same(shell.CreateShortcut(menu).TargetPath,Path.Combine(box,"Other.exe")),"Preserve unrelated link");
    File.Delete(menu);Register(false,true,false);
    string autostart=Path.Combine(startup,Product+".lnk");
    dynamic autoLink=shell.CreateShortcut(autostart);
    autoLink.TargetPath=Exe(root);autoLink.Arguments="--autostart";autoLink.Save();
    root=Target(Path.Combine(box,"Новая папка"));
    Install(false,false,false,null);
    Require(!File.Exists(Path.Combine(shortcuts,Product+".lnk"))&&File.Exists(user)&&!File.Exists(sample)&&!File.Exists(Path.Combine(desktop,Product+".lnk"))&&File.Exists(Exe(root))&&Same(FindInstalled(),root),"Move");
    Require(Same(shell.CreateShortcut(autostart).TargetPath,Exe(root)),"Startup link");
    previous=FindInstalled();Remove();
    Require(!File.Exists(autostart)&&File.Exists(user)&&!File.Exists(Exe(root))&&!File.Exists(Path.Combine(shortcuts,Product+".lnk")),"Removal");
    File.WriteAllText(Path.Combine(box,"passed.txt"),"Auto path, custom path, occupied folder, progress, remember, rollback including desktop shortcut, update, relocate, independent desktop and Start menu shortcuts, startup and removal OK");
 }
#endif
 [STAThread] static int Main(string[] args){
    try{
#if REMOVE
      Forms.Application.EnableVisualStyles();
      root=FindInstalled();
      if(args.Length==0){
         Require(Same(root,Path.GetDirectoryName(Forms.Application.ExecutablePath)),"Откройте удаление из текущей папки ШТОРМ.");
         if(Forms.MessageBox.Show("Удалить ШТОРМ? Ваша библиотека, настройки и переписка сохранятся.",Product,Forms.MessageBoxButtons.YesNo)!=Forms.DialogResult.Yes)return 0;
         string copy=Path.Combine(Path.GetTempPath(),"STORM-remove-"+Guid.NewGuid().ToString("N")+".exe");
         File.Copy(Forms.Application.ExecutablePath,copy);
         Process.Start(new ProcessStartInfo(copy,"/remove "+Process.GetCurrentProcess().Id){WorkingDirectory=Path.GetTempPath()});return 0;
      }
      Require(args.Length==2&&args[0]=="/remove","Аргументы");Wait(args[1]);previous=root;Locked(Remove);return 0;
#else
      required=PayloadSize();
      if(args.Length==1&&args[0]=="/test"){Test();return 0;}
      if(args.Length==1&&args[0]=="/preview"){test=true;return Wizard(true);}
      previous=FindInstalled();
      if(args.Length>0){
         Require(args.Length==2&&(args[0]=="/update"||args[0]=="/restart")&&previous!="","Установка не найдена.");
         Wait(args[1]);root=previous;
         Locked(()=>Install(File.Exists(Path.Combine(desktop,Product+".lnk")),File.Exists(Path.Combine(shortcuts,Product+".lnk")),false,null));
         if(args[0]=="/restart")Process.Start(new ProcessStartInfo(Exe(root)){WorkingDirectory=root});
         return 0;
      }
      return Wizard(false);
#endif
    }catch(Exception e){
       if(test)File.WriteAllText("setup-error.txt",e.ToString());
       else Forms.MessageBox.Show(e.Message,Product,Forms.MessageBoxButtons.OK,Forms.MessageBoxIcon.Warning);
       return 1;
    }
 }
}
