using System.Text.Json;
using System.Net;
sealed partial class StormWindow {
    static void CheckBindings(Controller pad){
        if(OverlayBindings.Read("{}")!=OverlayBindings.Default||OverlayBindings.Read("""{"overlayPad":131072,"overlayKey":117,"overlayMods":10}""")!=OverlayBindings.Default)throw new Exception("Binding defaults");
        var selected=OverlayBindings.Read("""{"overlayKey":79,"overlayMods":6,"overlayPad":384}""");
        if(selected!=new OverlayBindings(384,79,6))throw new Exception("Custom bindings");
        foreach(var (key,flag) in new[]{(4,16),(5,64),(6,256)}){
            var m=selected with{Key=key};
            if(!m.MouseDown(flag,6)||m.MouseDown(flag,4)||m.MouseDown(flag*2,6))throw new Exception("Mouse modifiers");
        }
        var actions=new List<string>();
        pad.Capture(true);
        foreach(int held in new[]{1,1,0,128,384,384,256,0})pad.Bindings(held,false,false,actions.Add);
        if(pad.Captured!=384||!actions.SequenceEqual(["bind"]))throw new Exception("Button capture");
        pad.OverlayMask=pad.Captured;
        foreach(int held in new[]{1600,0,128,384,384,256,384,0,384,0})pad.Bindings(held,true,true,actions.Add);
        if(!actions.SequenceEqual(["bind","overlay","overlay"]))throw new Exception("Chord debounce");
        pad.OverlayMask=1;
        if(!pad.Bindings(1,true,false,actions.Add)||!pad.Bindings(1,true,true,actions.Add)||pad.Bindings(0,true,true,actions.Add)||pad.Bindings(1,true,true,actions.Add))throw new Exception("Navigation after single button");
        pad.OverlayMask=OverlayBindings.DefaultPad;
        Console.WriteLine("Custom pad chords, release, KBM modifiers, single-button navigation, defaults OK");
    }
    public static void CheckWebPanel(string dir){
        using var db=new Store(dir);
        using var pad=new Controller();
        using var w=new StormWindow(dir,db,pad,true);
        w.Shown-=w.Initialize;w.ShowInTaskbar=false;w.Opacity=0;
        using var game=new Form{ShowInTaskbar=false,Opacity=0,FormBorderStyle=FormBorderStyle.None,Bounds=Screen.PrimaryScreen!.Bounds};
        w.Shown+=async (_,_)=>{
            try{
                var env=await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(null,Path.Combine(dir,"WebPanelData"),new Microsoft.Web.WebView2.Core.CoreWebView2EnvironmentOptions("--disable-gpu"));
                await w.web.EnsureCoreWebView2Async(env);
                var view=w.web.CoreWebView2;
                view.SetVirtualHostNameToFolderMapping("storm.invalid",Path.GetFullPath("ui"),Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.Deny);
                var loaded=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                view.WebMessageReceived+=(_,e)=>{if(e.WebMessageAsJson.Contains("ready"))loaded.TrySetResult(true);};
                view.NavigationCompleted+=async (_,args)=>Console.WriteLine("Local UI "+args.WebErrorStatus+" "+await view.ExecuteScriptAsync("[location.origin,typeof draw,document.readyState]"));
                view.ProcessFailed+=(_,args)=>{Console.WriteLine("WebView "+args.ProcessFailedKind);loaded.TrySetException(new Exception("Local WebView unavailable"));};
                await view.AddScriptToExecuteOnDocumentCreatedAsync("window.addEventListener('error',e=>chrome.webview.postMessage({error:e.message,line:e.lineno}))");
                view.WebMessageReceived+=(_,e)=>Console.WriteLine("Local web message: "+e.WebMessageAsJson[..Math.Min(100,e.WebMessageAsJson.Length)]);
                view.Navigate(Home);await loaded.Task.WaitAsync(TimeSpan.FromSeconds(12));
                w.Post(new{kind="state",test=true,nativeSplash=true,ps=true,ready=true,prefs="""{"overlayPad":32,"sounds":false}""",games=Array.Empty<Game>()});
                w.loaded=true;w.ShowInterface();
                await Task.Delay(250);
                w.launched=true;w.BeginGamePanel(new Game("1","Проверка экрана","example.exe"));
                w.WindowState=FormWindowState.Minimized;
                game.Show();game.Activate();await Task.Delay(200);
                var before=GetForegroundWindow();
                Console.WriteLine("Simulated foreground game: "+(before==game.Handle));
                for(int i=0;i<3;i++){
                    w.TogglePanel();await Task.Delay(350);
                    if(w.overlayHost==null||!w.overlayHost.Visible||w.overlayHost.Bounds!=Screen.FromHandle(before).Bounds||!w.web.Visible||game.WindowState==FormWindowState.Minimized||GetForegroundWindow()!=before)throw new Exception("Window or focus failure");
                    var check=await view.ExecuteScriptAsync("!!document.querySelector('.inGame .sessionHint') && innerWidth>0 && Math.abs(document.body.getBoundingClientRect().width-innerWidth)<2");
                    if(check!="true")throw new Exception("WebView geometry: "+await view.ExecuteScriptAsync("[innerWidth,innerHeight,document.body.className,document.body.innerText.slice(0,160)]"));
                    w.Post(new{kind="panelKey",key="next"});await Task.Delay(120);
                    if(await view.ExecuteScriptAsync("!!document.querySelector('.inGame .friends')")!="true")throw new Exception("Panel keys");
                    w.HidePanel();await Task.Delay(150);
                    if(GetForegroundWindow()!=before||w.web.Parent!=w||w.web.CoreWebView2!=view)throw new Exception("Web view restoration");
                }
                w.EndGamePanel();w.WindowState=FormWindowState.Normal;await Task.Delay(200);
                if(await view.ExecuteScriptAsync("!!document.querySelector('.home')&&!document.body.classList.contains('inGame')")!="true")throw new Exception("Return to home");
                Console.WriteLine("Live WebView: three fullscreen cycles, navigation, unchanged foreground and return OK");
            }catch(Exception ex){Environment.ExitCode=1;Console.Error.WriteLine(ex);}
            finally{w.Close();}
        };
        Application.Run(w);
    }
    public static void CheckPanel(string dir){
        using var db=new Store(dir);
        using var pad=new Controller();
        CheckBindings(pad);
        NativeChecks.VerifyGuide(pad);
        using var w=new StormWindow(dir,db,pad,true);
        w.Shown-=w.Initialize;w.ShowInTaskbar=false;w.Opacity=0;w.Show();
        w.loaded=true;w.ShowInterface();
        if(!w.MouseEvents(true))throw new Exception("Mouse registration");
        if(!w.MouseEvents(false))throw new Exception("Mouse release");
        Console.WriteLine("Windows mouse subscription / release OK");
        db.Write("prefs","""{"overlayPad":384,"overlayKey":79,"overlayMods":6}""");
        foreach(var mode in new[]{"window","fullscreen","borderless"}){
            w.Display(mode);
            var old=w.Bounds;
            w.BeginGamePanel(new Game("1","Пример","example.exe"));w.launched=true;
            var loadedBindings=w.bindings;
            if(pad.OverlayMask!=384 || loadedBindings!=new OverlayBindings(384,79,6))throw new Exception("Load from profile");
            w.WindowState=FormWindowState.Minimized;
            Application.DoEvents();
            var foreground=GetForegroundWindow();
            w.TogglePanel();Application.DoEvents();
            if(!w.gamePanel||w.overlayHost==null||!w.overlayHost.TopMost||w.WindowState!=FormWindowState.Minimized||w.web.Parent!=w.overlayHost||w.overlayHost.Bounds!=Screen.FromHandle(foreground).Bounds||w.web.Size!=w.overlayHost.ClientSize)throw new Exception("Wrong panel bounds: "+w.overlayHost?.Bounds+" / "+w.web.Bounds);
            if(GetForegroundWindow()!=foreground)throw new Exception("Overlay stole focus");
            w.HidePanel();Application.DoEvents();
            if(w.overlayHost!=null||w.web.Parent!=w||w.TopMost||w.WindowState!=FormWindowState.Minimized||GetForegroundWindow()!=foreground)throw new Exception("Hide");
            w.TogglePanel();w.EndGamePanel();w.WindowState=FormWindowState.Normal;w.launched=false;Application.DoEvents();
            if(w.Bounds!=old||w.gamePanel||w.TopMost)throw new Exception("Restore "+mode+" "+old+" => "+w.Bounds);
        }
        w.Close();Console.WriteLine("Native panel: window / fullscreen / borderless, restore OK");
    }
}
class Feed:HttpMessageHandler{
    public string Root="";
    public bool Tamper;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){
        var uri=request.RequestUri!;
        if(uri.Host!="github.com"||!uri.AbsolutePath.StartsWith("/local/testing/releases/latest/download/"))throw new Exception("URL");
        var file=Path.GetFileName(uri.AbsolutePath);
        HttpContent content=Tamper&&file==Updates.Installer?new ByteArrayContent([0,1,2,3]):new StreamContent(File.OpenRead(Path.Combine(Root,file)));
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=content});
    }
    public static async Task Check(string dir,string root){
        var feed=new Feed{Root=root};using var http=new HttpClient(feed);
        var latest=await Updates.Stage(http,"local/testing",dir,Updates.Current,default);
        if(latest!=null)throw new Exception("same version");
        var info=JsonSerializer.Deserialize<ReleaseInfo>(File.ReadAllText(Path.Combine(root,Updates.Manifest)))!;
        if(Updates.Authentic(info with{Version="9.0.0"}))throw new Exception("tampered manifest");
        feed.Tamper=true;
        try{await Updates.Stage(http,"local/testing",dir,new Version(0,12,3),default);throw new Exception("tampered payload");}catch(InvalidDataException){}
        feed.Tamper=false;
        var result=await Updates.Stage(http,"local/testing",dir,new Version(0,12,3),default);
        if(result==null||!Updates.Matches(result.Value.File,result.Value.Info))throw new Exception("valid update");
        File.Delete(result.Value.File);
        Console.WriteLine("Release signature + simulated HTTP: valid, same version, modified manifest and damaged download OK");
    }
}
