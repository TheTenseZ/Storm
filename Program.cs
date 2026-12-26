using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Text.Json;

sealed partial class StormWindow : Form
{
    const string Home="https://storm.invalid/index.html";
    readonly StartupScreen splash=new();
    readonly WebView2 web=new();
    bool presented;
    void ShowInterface(){
        if(!loaded||closing||presented)return;
        presented=true;
        splash.Dispose();
        web.Focus();TuneInput();input.Start();if(!guest&&!test)_=CheckUpdates(false);
    }
    readonly System.Windows.Forms.Timer input=new(){Interval=16};
    readonly Store store;
    StormIdentity? identity;
    readonly Controller pad;
    readonly string folder;
    string mode="window";
    bool launched,loaded,closing;
    Rectangle windowBounds;
    readonly bool test;
    readonly bool guest;
    static readonly JsonSerializerOptions json=new(JsonSerializerDefaults.Web);
    [STAThread] static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if(args.Contains("--verify-layout")){
            string[] required=[AppFiles.Launcher,AppFiles.Tool("STORM.Link.exe"),AppFiles.Tool("PresentMon.exe"),Path.Combine(AppFiles.Root,"ui","app.js"),Path.Combine(AppContext.BaseDirectory,"WebView2Loader.dll")];
            using var inputCheck=new Controller();
            Environment.ExitCode=required.All(File.Exists)&&inputCheck.Ready&&!string.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString())?0:3;
            return;
        }
        bool test=args.Contains("--smoke-test");
        bool guest=args.Contains("--guest");
        string instance=guest?@"Local\Storm.Launcher.Guest":@"Local\Storm.Launcher.v01";
        string folder=test?Path.Combine(Environment.CurrentDirectory,"storm-smoke"):
          Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"STORM",guest?"Guest-v0.3":"v0.2");
#if STORM_PREVIEW
        // Seed this build once from the read-only library. Never share the live database.
        var mainProfile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"STORM","v0.2");
        if(!test){
            guest=true;
            instance=@"Local\Storm.Launcher.Preview110";
            folder=Path.Combine(mainProfile,"..","Preview-1.1.0");
        }
#endif
        try{
            Directory.CreateDirectory(folder);
            using var mutex=new Mutex(true,test?@"Local\Storm.Launcher.Test":instance,out var first);
            if(!first){if(!test&&!args.Contains("--autostart"))MessageBox.Show("ШТОРМ уже запущен. Переключитесь в окно лаунчера.","ШТОРМ");return;}
#if STORM_PREVIEW
            using var store=new Store(folder,test?null:mainProfile);
            if(!test&&store.Read("previewArt")==null){
                string dest=Path.Combine(folder,"covers");
                Directory.CreateDirectory(dest);
                foreach(var key in store.Games.SelectMany(g=>new[]{g.Cover,g.Hero}).Distinct()){
                    if(key==null||!System.Text.RegularExpressions.Regex.IsMatch(key,@"\A[a-f0-9]{32}\.(jpg|png)\z"))continue;
                    string src=Path.Combine(mainProfile,"covers",key),copy=Path.Combine(dest,key);
                    try{
                        if(File.Exists(src)&&!File.Exists(copy))File.Copy(src,copy);
                    }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){
                        // One unavailable picture must not prevent the preview from starting.
                    }
                }
                store.Write("previewArt","done");
            }
#else
            using var store=new Store(folder,test||guest?null:Path.Combine(folder,"..","v0.1"));
#endif
            using var pad=new Controller(deferred:true);
            using var window=new StormWindow(folder,store,pad,test,guest);
            Application.Run(window);
        }catch(Exception e){
            if(test)File.WriteAllText(Path.Combine(folder,"error.txt"),e.ToString());
            else MessageBox.Show("ШТОРМ не удалось запустить.\n"+e.Message,"ШТОРМ");
            Environment.ExitCode=1;
        }
    }
    StormWindow(string folder,Store store,Controller pad,bool test,bool guest=false)
    {
        this.folder=folder;this.store=store;this.pad=pad;this.test=test;this.guest=guest;
        Text=guest?"ШТОРМ  •  Второй профиль":"ШТОРМ  •  Big Picture";BackColor=Color.FromArgb(9,8,17);
#if STORM_PREVIEW
        Text="ШТОРМ  •  Тестовая сборка "+Updates.Current;
#endif
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        var area=Screen.PrimaryScreen!.WorkingArea;
        int w=Math.Min(1440,Math.Min(area.Width-64,(area.Height-90)*16/9));
        ClientSize=new Size(w,w*9/16);MinimumSize=new Size(640,400);StartPosition=FormStartPosition.CenterScreen;
        web.Dock=DockStyle.Fill;web.DefaultBackgroundColor=BackColor;Controls.Add(web);
        Controls.Add(splash);splash.BringToFront();
        Load+=(_,_)=>{
            if(test||guest)return;
            string initial="fullscreen";
            bool motion=true;
            try{
                using var prefs=JsonDocument.Parse(store.Read("prefs")??"{}");
                if(prefs.RootElement.ValueKind==JsonValueKind.Object&&prefs.RootElement.TryGetProperty("animation",out var animate))
                    motion=animate.ValueKind!=JsonValueKind.False;
                if(prefs.RootElement.ValueKind==JsonValueKind.Object&&prefs.RootElement.TryGetProperty("mode",out var saved)
                    &&saved.ValueKind==JsonValueKind.String)initial=saved.GetString()!;
            }catch(JsonException){}
            Display(initial);
            if(motion)splash.StartMotion();
        };
        input.Tick+=(_,_)=>PollPad();
        Resize+=(_,_)=>{if(presented&&!closing)TuneInput();};
        Activated+=(_,_)=>{if(presented&&!closing)TuneInput();};
        Deactivate+=(_,_)=>{if(presented&&!closing)TuneInput();};
        RecoverExport();
        exportTimer.Tick+=(_,_)=>{ClearExport();if(exportPath==null)Post(new{kind="wgCleared"});};
        FormClosing+=(_,_)=>{closing=true;EndGamePanel();audioDevices.Dispose();frames?.Dispose();frames=null;notification?.Dispose();StopLink();linkTick.Dispose();ClearExport();exportTimer.Dispose();scanning?.Cancel();input.Stop();_=StopFriends();};
        FormClosed+=(_,_)=>{FinishUpdate();pulse.Dispose();identity?.Dispose();input.Dispose();};
        Shown+=Initialize;
    }
    void Display(string next)
    {
        if(next==mode || next is not ("window" or "borderless" or "fullscreen"))return;
        var screen=Screen.FromControl(this);
        if(mode=="window"){WindowState=FormWindowState.Normal;windowBounds=Bounds;}
        FormBorderStyle=next=="window"?FormBorderStyle.Sizable:FormBorderStyle.None;
        Bounds=next=="window"?windowBounds:next=="borderless"?screen.WorkingArea:screen.Bounds;
        mode=next;if(presented)web.Focus();
    }
    void Post(object message){
        if(!closing&&web.CoreWebView2!=null)web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(message,json));
    }
    async void Initialize(object? sender,EventArgs args){
        try{
            splash.Refresh();
            // SDL buttons do not produce browser activation events. Only the local app can navigate here.
            var options=new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
            var runtime=CoreWebView2Environment.CreateAsync(null,Path.Combine(folder,"WebView"),options);
            // Display the native frame first. SDL runs on the UI thread while the browser starts.
            pad.Initialize();
            var env=await runtime;
            await web.EnsureCoreWebView2Async(env);
            if(closing)return;
            var view=web.CoreWebView2;
            view.ProcessFailed+=(_,e)=>{
                if(!closing&&e.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited)
                    BeginInvoke(new Action(()=>{if(!closing)Fail("WebView2 завершил работу. Перезапустите ШТОРМ. Если ошибка повторится, проверьте установку WebView2 Runtime и доступ к папке данных.");}));
            };
            if(test){
                void Log(string text)=>File.AppendAllText(Path.Combine(folder,"trace.txt"),text+Environment.NewLine);
                Log(env.BrowserVersionString);
                view.ProcessFailed+=(_,e)=>Log(e.ProcessFailedKind.ToString());
                view.NavigationCompleted+=(_,e)=>Log("Navigation "+e.WebErrorStatus+" "+view.Source);
                view.WebMessageReceived+=(_,e)=>Log("Message "+e.Source+" "+e.WebMessageAsJson[..Math.Min(e.WebMessageAsJson.Length,80)]);
                await view.AddScriptToExecuteOnDocumentCreatedAsync("window.addEventListener('error',e=>chrome.webview.postMessage({error:e.message||e.target?.src,line:e.lineno}),true)");
            }
            view.Settings.AreDefaultContextMenusEnabled=false;view.Settings.IsZoomControlEnabled=false;
            view.Settings.AreBrowserAcceleratorKeysEnabled=false;view.Settings.AreDevToolsEnabled=false;
            view.Settings.IsStatusBarEnabled=false;view.Settings.AreHostObjectsAllowed=false;
            view.SetVirtualHostNameToFolderMapping("storm.invalid",Path.Combine(AppFiles.Root,"ui"),CoreWebView2HostResourceAccessKind.Deny);
            Directory.CreateDirectory(Path.Combine(folder,"covers"));
            view.SetVirtualHostNameToFolderMapping("covers.invalid",Path.Combine(folder,"covers"),CoreWebView2HostResourceAccessKind.DenyCors);
            view.NavigationStarting+=(_,e)=>e.Cancel=e.Uri!=Home;
            view.NewWindowRequested+=(_,e)=>e.Handled=true;
            view.PermissionRequested+=(_,e)=>{
                e.SavesInProfile=false;
                bool allow=!test&&(signedIn||mesh!=null)&&voiceToken!=""&&Environment.TickCount64<micPermitUntil
                    &&view.Source==Home&&(e.Uri is "https://storm.invalid/" or Home or "https://storm.invalid")
                    &&e.PermissionKind==CoreWebView2PermissionKind.Microphone;
                if(allow)micPermitUntil=0;
                e.State=allow?CoreWebView2PermissionState.Allow:CoreWebView2PermissionState.Deny;
            };
            view.WebMessageReceived+=Message;
            view.NavigationCompleted+=(_,e)=>{if(!e.IsSuccess)Fail("Ошибка загрузки интерфейса. "+e.WebErrorStatus);};
            splash.BringToFront();view.Navigate(Home);
            if(test)await Smoke(view);
            else{
                await Task.Delay(TimeSpan.FromSeconds(25));
                if(!presented&&!closing)Fail("Интерфейс не загрузился. Проверьте, что папка ui находится рядом с STORM.exe.");
            }
        }catch(Exception ex){if(!closing)Fail("Проверьте WebView2 Runtime и комплект файлов.\n"+ex);}
    }
    void Fail(string message){
        if(test)File.WriteAllText(Path.Combine(folder,"error.txt"),message);
        else MessageBox.Show(message,Text);
        Environment.ExitCode=1;Close();
    }
    async Task Smoke(CoreWebView2 view){
        for(int i=0;i<80&&!presented;i++)await Task.Delay(150);
        if(!presented)throw new TimeoutException("Интерфейс не запустился "+await view.ExecuteScriptAsync("JSON.stringify([location.href,document.readyState,document.body?.innerText.slice(0,100),typeof receive,typeof chrome.webview])"));
        await Task.Delay(700);
        var report=new List<string>();
        async Task Record(){
            report.Add(await view.ExecuteScriptAsync("JSON.stringify({tab:document.querySelector('nav .on')?.getAttribute('aria-label'),focus:document.querySelector('.cursor')?.innerText})"));
        }
        await Record();
        using(var file=File.Create(Path.Combine(folder,"home.png")))await view.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
        for(int i=0;i<5;i++){Post(new{kind="input",key="next",ps=i%2==0,name="Test"});await Task.Delay(270);await Record();}
        foreach(var m in new[]{"borderless","fullscreen","window"}){Display(m);report.Add(m+" "+Bounds.ToString());}
        store.Write("check","42");
        report.Add("sqlite="+store.Read("check")+" SDL="+pad.Ready+" device="+(pad.Name.Length>0));
        File.WriteAllLines(Path.Combine(folder,"result.txt"),report);Close();
    }
    async void Message(object? sender,CoreWebView2WebMessageReceivedEventArgs e)
    {
        if(e.Source!=Home||closing)return;
        try{
            using var doc=JsonDocument.Parse(e.WebMessageAsJson);var msg=doc.RootElement;
            string Arg(string key)=>msg.TryGetProperty(key,out var v)?v.GetString()??"":"";
            switch(Arg("op")){
                case "painted":ShowInterface();break;
                case "ready":
                    loaded=true;
                    try{identity??=StormIdentity.Load(store);}
                    catch(Exception ex)when(ex is System.Security.Cryptography.CryptographicException or FormatException or IOException){
                        // Keep the original data. Local games must still work if Windows cannot unlock the ID.
                    }
                    Post(new{kind="state",version=Updates.Current.ToString(),nativeSplash=true,stormId=identity?.Id,prefs=store.Read("prefs"),games=store.Games,lastFolder=store.Read("scanFolder"),ps=pad.PS,name=pad.Name,ready=pad.Ready,interrupted=store.Interrupted,test,guest});
#if STORM_PREVIEW
                    Post(new{kind="updates",enabled=false,installed=false,repo="",note="Тестовая сборка",available=""});
#endif
                    FriendStatus();if(!initializedSync)InitLink();InitSync();break;
                case "autoStart":
                    if(msg.TryGetProperty("enabled",out var enabled))AutoStart(enabled.GetBoolean());
                    else AutoStart();
                    break;
                case "report":Post(store.Report(Arg("id")));break;
                case "notify":NotifyFriend(Arg("text"));break;
                case "room":RoomAction(msg);break;
                case "link":LinkAction(Arg("action"),Arg("id"));break;
                case "sync":SyncAction(msg);break;
                case "wireguard":await WireGuardAction(msg);break;
                case "copyId":
                    if(identity!=null){
                        string handle=StormIdentity.Handle(Arg("name"),identity.Id);
                        if(!StormIdentity.IsHandle(handle))break;
                        try{Clipboard.SetText(handle);Post(new{kind="idCopied"});}
                        catch(System.Runtime.InteropServices.ExternalException){Post(new{kind="error",error="Буфер обмена занят. Повторите попытку."});}
                    }
                    break;
                case "pasteId":
                    string clipboardId="";
                    try{
                        string pasted=Clipboard.GetText().Trim();
                        if(pasted.Length<=32){
                            string candidate=pasted.Replace(" ","").Replace("-","");
                            if(Arg("purpose")=="addContact"&&StormIdentity.IsHandle(pasted))clipboardId=pasted;
                            else if(candidate.Length is 8 or 16&&candidate.All(char.IsAsciiDigit))clipboardId=candidate;
                        }
                    }catch(System.Runtime.InteropServices.ExternalException){}
                    Post(new{kind="idPasted",stormId=clipboardId});
                    break;
                case "friends":await FriendsAction(msg);break;
                case "audio":AudioAction(msg);break;
                case "voice":await VoiceAction(msg);break;
                case "save":
                    var value=msg.GetProperty("value");if(value.ValueKind==JsonValueKind.Object&&value.GetRawText().Length<=100000){store.Write("prefs",value.GetRawText());ApplySocialOptions(value);}break;
                case "updates":
                    if(test||guest)break;
                    if(Arg("action")=="toggle"){store.Write("updates-off",AutoUpdates?"1":"0");if(!AutoUpdates)pending=null;}
                    if(Arg("action")=="install")InstallPending();else if(Arg("action")=="check")await CheckUpdates(true);else UpdateState();
                    break;
                case "padCapture":
                    pad.Capture(!launched && Arg("action")=="start");
                    break;
                case "gameBack":if(gamePanel)HidePanel();break;
                case "mode":if(!gamePanel)Display(Arg("value"));break;
                case "minimize":if(gamePanel)HidePanel();else WindowState=FormWindowState.Minimized;break;
                case "close":BeginInvoke(new Action(Close));break;
                case "browse":
                    if(Arg("id")=="")browseMode=Arg("mode") switch{"link"=>"link","folder"=>"folder","cover"=>"cover",_=>"exe"};
                    Browse(Arg("id"));break;
                case "refreshArt":await RefreshArt();break;
                case "storage":await ReadStorage();break;
                case "scan":await Scan(Arg("source"));break;
                case "stopScan":scanning?.Cancel();found=[];break;
                case "cancelWait":if(waitingClient)cancelWait=true;break;
                case "import":await Import(msg.GetProperty("ids"));break;
                case "artwork":await Artwork(Arg("id"),Arg("entry"),Arg("slot"));break;
                case "rename":RenameGame(Arg("id"),Arg("name"));break;
                case "add":AddGame(Arg("id"));break;
                case "remove":
                    store.Games.RemoveAll(g=>g.Id==Arg("id"));store.SaveGames();Post(new{kind="games",games=store.Games});break;
                case "launch":
                    if(launched)Post(new{kind="error",error="Сначала завершите текущую игру."});
                    else if(store.Games.Find(g=>g.Id==Arg("id")) is Game choice)await Launch(choice);
                    break;
            }
        } catch(Exception ex){Post(new{kind="error",error=ex.Message});}
    }
}
