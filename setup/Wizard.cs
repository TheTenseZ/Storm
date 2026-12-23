using System.Diagnostics;
using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Threading;
using System.Runtime.InteropServices;
using IOPath=System.IO.Path;
partial class Setup {
 static Window window;
 static bool writing,done,launch;
 static T Get<T>(string name) where T:class{return (T)window.FindName(name);}
 static Button ButtonOf(string name){return Get<Button>(name);}
 static TextBlock Label(string name){return Get<TextBlock>(name);}
 static TextBox Field{get{return Get<TextBox>("Location");}}
 static void Hint(string text,bool error){
    Label("Hint").Text=text;Label("Hint").Foreground=new SolidColorBrush(error?Color.FromRgb(255,157,170):Color.FromRgb(188,178,209));
 }
 static string Message(Exception ex){
    if(ex is UnauthorizedAccessException)return "Нет прав на запись. Выберите папку, доступную вашему пользователю.";
    if(ex is ArgumentException||ex is NotSupportedException)return "Проверьте путь к папке установки.";
    return ex.Message;
 }
 static void ValidatePath(){
    if(writing||done)return;
    string size="Требуется "+Math.Ceiling((required+Reserve)/1048576d)+" МБ";
    try{
       string path=Target(Field.Text);
       long free=Space(path);
       Label("SpaceLabel").Text=size+"     ·     Свободно на "+path.Substring(0,2)+"  "+(free/1073741824d).ToString("N1")+" ГБ";
       bool update=Same(path,previous);
       Label("ActionText").Text=update?"Переустановить":previous!=""?"Перенести":"Установить";
       string hint=update?"Найдена установленная копия. Настройки и библиотека сохранятся.":previous!=""?"Лаунчер будет перенесён в новую папку. Игры останутся на своих местах.":"Папка STORM будет создана автоматически.";
       if(!Same(path,Field.Text.Trim().TrimEnd('\\')))hint="Итоговая папка  "+path;
       Hint(hint,false);ButtonOf("Go").IsEnabled=true;
    }catch(Exception ex){
       Label("SpaceLabel").Text=size;
       Hint(Message(ex),true);ButtonOf("Go").IsEnabled=false;
    }
 }
 static void UpdateProgress(int percent){
    Get<Border>("Progress").Width=726d*percent/100;
    Label("Step").Text=(percent<95?"Распаковка файлов":percent==100?"Готово":"Настройка ярлыков")+"    ·    "+percent+" %";
 }
 static void Busy(){
    writing=true;Get<Grid>("Options").Visibility=Visibility.Collapsed;Get<Grid>("State").Visibility=Visibility.Visible;
    Label("StateTitle").Text="Установка ШТОРМ";Label("StatePath").Text=root;UpdateProgress(0);
    Label("ActionText").Text="Установка…";ButtonOf("CloseBtn").IsEnabled=ButtonOf("CancelBtn").IsEnabled=ButtonOf("Go").IsEnabled=false;
 }
 static void Finish(Exception error){
    writing=false;
    ButtonOf("Go").IsEnabled=ButtonOf("CancelBtn").IsEnabled=ButtonOf("CloseBtn").IsEnabled=true;
    if(error!=null){
       Get<Grid>("Options").Visibility=Visibility.Visible;Get<Grid>("State").Visibility=Visibility.Collapsed;
       ValidatePath();Hint(Message(error),true);return;
    }
    done=true;UpdateProgress(100);
    Label("StateTitle").Text="ШТОРМ установлен";Label("Step").Text="Теперь можно запускать лаунчер.";
    ButtonOf("CancelBtn").Content="Закрыть";Label("ActionText").Text="Запустить";
 }
 static void Begin(){
    if(writing)return;
    if(done){launch=true;window.Close();return;}
    try{
       root=Target(Field.Text);Space(root);
       bool shortcut=Get<CheckBox>("DesktopLink").IsChecked==true;
       bool start=Get<CheckBox>("StartLink").IsChecked==true;
       Busy();
       var job=new Thread(new ThreadStart(delegate{
          Exception error=null;
          try{Locked(()=>Install(shortcut,start,false,percent=>window.Dispatcher.BeginInvoke(new Action(()=>UpdateProgress(percent)))));}
          catch(Exception ex){error=ex;}
          window.Dispatcher.BeginInvoke(new Action(()=>Finish(error)));
       }));
       job.SetApartmentState(ApartmentState.STA);job.Start();
    }catch(Exception ex){Finish(ex);}
 }
 static void Capture(string file){
    window.UpdateLayout();
    var surface=Get<Border>("Surface");
    var result=new RenderTargetBitmap(816,570,96,96,PixelFormats.Pbgra32);
    result.Render(surface);
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(result));
    using(var output=File.Create(file+".png"))png.Save(output);
 }
 static int Wizard(bool preview){
    var asm=Assembly.GetExecutingAssembly();
    using(var x=asm.GetManifestResourceStream("Window"))window=(Window)XamlReader.Load(x);
    Label("Tag").Text="Установка лаунчера   ·   "+Release;
    using(var image=asm.GetManifestResourceStream("Art")){
       var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=image;
       bitmap.EndInit();bitmap.Freeze();Get<Image>("Hero").Source=bitmap;
    }
    double scale=Math.Min(1,Math.Min((SystemParameters.WorkArea.Width-12)/816d,(SystemParameters.WorkArea.Height-12)/570d));
    window.Width=Math.Max(1,816*scale);window.Height=Math.Max(1,570*scale);
    window.SourceInitialized+=delegate{
       var handle=new WindowInteropHelper(window).Handle;
       int option=2;
       try{DwmSetWindowAttribute(handle,33,ref option,4);}catch(Exception){}
    };
    ButtonOf("CloseBtn").Click+=delegate{window.Close();};
    ButtonOf("Min").Click+=delegate{window.WindowState=WindowState.Minimized;};
    ButtonOf("CancelBtn").Click+=delegate{window.Close();};
    ButtonOf("Go").Click+=delegate{Begin();};
    ButtonOf("Auto").Click+=delegate{Field.Text=Suggest();ValidatePath();Field.Focus();Field.SelectAll();};
    ButtonOf("Browse").Click+=delegate{
       try{
          var selected=Browse(new WindowInteropHelper(window).Handle,Field.Text);
          if(selected!=null){Field.Text=Target(selected);ValidatePath();}
       }catch(Exception e){Hint(Message(e),true);}
    };
    Get<Grid>("Banner").MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){if(e.ButtonState==MouseButtonState.Pressed)window.DragMove();};
    window.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Escape&&!writing)window.Close();};
    window.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){e.Cancel=writing;};
    Get<CheckBox>("StartLink").IsChecked=previous==""||File.Exists(IOPath.Combine(shortcuts,Product+".lnk"));
    Get<CheckBox>("DesktopLink").IsChecked=previous==""||File.Exists(IOPath.Combine(desktop,Product+".lnk"));
    Field.TextChanged+=delegate{ValidatePath();};
    Field.LostKeyboardFocus+=delegate{try{if(!writing&&ButtonOf("Go").IsEnabled)Field.Text=Target(Field.Text);}catch{}};
    Field.Text=Suggest();ValidatePath();
    if(preview){
       Require(Same(Field.Text,Suggest()),"Initial path");
       Field.Text="bad";
       Require(!ButtonOf("Go").IsEnabled,"Invalid path");
       ButtonOf("Auto").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
       Require(Same(Field.Text,Suggest()),"Automatic choice");
       Field.Text=@"D:\Игры\STORM";
       if(!ButtonOf("Go").IsEnabled)Field.Text=IOPath.Combine(IOPath.GetPathRoot(Environment.CurrentDirectory),"Игры","STORM");
       window.ShowInTaskbar=false;window.Opacity=0;
       window.Show();
       Require(ButtonOf("Go").IsEnabled,"Selected folder");
       Browse(new WindowInteropHelper(window).Handle,Field.Text,true);
       Capture("setup101");
       root=Field.Text;Busy();UpdateProgress(64);Capture("setup101-progress");
       Finish(null);Capture("setup101-done");window.Close();return 0;
    }
    window.ShowDialog();
    if(launch)Process.Start(new ProcessStartInfo(Exe(root)){WorkingDirectory=root});
    return 0;
 }
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr window,int attr,ref int value,int size);
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
 static extern void SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IShellItem item);
 [ComImport,Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")] class OpenFolder {}
 [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IShellItem{
    void BindToHandler(IntPtr a,IntPtr b,IntPtr c,out IntPtr d);
    void GetParent(out IShellItem parent);
    void GetDisplayName(uint format,[MarshalAs(UnmanagedType.LPWStr)]out string text);
 }
 [ComImport,Guid("42f85136-db7e-439c-85f1-e4075d135fc8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IFileDialog{
    [PreserveSig]int Show(IntPtr owner);
    void SetFileTypes(uint count,IntPtr items);void SetFileTypeIndex(uint index);void GetFileTypeIndex(out uint index);
    void Advise(IntPtr handler,out uint cookie);void Unadvise(uint cookie);
    void SetOptions(uint flags);void GetOptions(out uint flags);
    void SetDefaultFolder(IShellItem folder);void SetFolder(IShellItem folder);void GetFolder(out IShellItem folder);
    void GetCurrentSelection(out IShellItem item);void SetFileName([MarshalAs(UnmanagedType.LPWStr)]string name);
    void GetFileName(out IntPtr name);void SetTitle([MarshalAs(UnmanagedType.LPWStr)]string title);
    void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)]string label);void SetFileNameLabel(IntPtr title);
    void GetResult(out IShellItem item);
 }
 static string Browse(IntPtr owner,string seed,bool probe=false){
    var dlg=(IFileDialog)new OpenFolder();
    IShellItem start=null,end=null;
    try{
       uint flags;dlg.GetOptions(out flags);dlg.SetOptions(flags|0x20u|0x40u|0x800u|0x02000000u);
       dlg.SetTitle("Папка для установки ШТОРМ");dlg.SetOkButtonLabel("Выбрать папку");
       try{
          var path=Target(seed);
          while(path!=null&&!Directory.Exists(path))path=IOPath.GetDirectoryName(path);
          if(path!=null){var id=typeof(IShellItem).GUID;SHCreateItemFromParsingName(path,IntPtr.Zero,ref id,out start);dlg.SetFolder(start);}
       }catch(Exception){}
       if(probe)return null;
       int code=dlg.Show(owner);if(code==unchecked((int)0x800704C7))return null;
       Marshal.ThrowExceptionForHR(code);dlg.GetResult(out end);string selected;end.GetDisplayName(0x80058000,out selected);return selected;
    }finally{
       if(start!=null)Marshal.ReleaseComObject(start);if(end!=null)Marshal.ReleaseComObject(end);
       Marshal.ReleaseComObject(dlg);
    }
 }
}
