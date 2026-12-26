using System.Runtime.InteropServices;
sealed partial class StormWindow {
    public static void CheckStartup(string dir, Controller pad){
        using var store=new Store(dir);
        using var w=new StormWindow(dir,store,pad,true);
        w.Shown-=w.Initialize;
        w.Opacity=0;w.ShowInTaskbar=false;
        w.Show();w.splash.StartMotion();
        foreach(var mode in new[]{"window","fullscreen","borderless","window"}){
            w.Display(mode);
            w.PerformLayout();
            if(w.Controls.GetChildIndex(w.splash)!=0||!w.splash.Visible||w.splash.Bounds!=w.ClientRectangle||w.web.CoreWebView2!=null)
                throw new Exception("Startup cover "+mode);
            using var frame=new Bitmap(w.splash.Width,w.splash.Height);
            w.splash.DrawToBitmap(frame,w.splash.ClientRectangle);
            int bright=0;
            for(int y=frame.Height*4/10;y<frame.Height*6/10;y+=3)
                for(int x=frame.Width/4;x<frame.Width*3/4;x+=3)if(frame.GetPixel(x,y).R>210)bright++;
            if(bright<15)throw new Exception("No logo");
            if(mode=="fullscreen")frame.Save("native092.png",System.Drawing.Imaging.ImageFormat.Png);
        }
        w.ShowInterface();
        if(w.splash.IsDisposed)throw new Exception("Premature reveal");
        w.loaded=true;w.ShowInterface();
        if(!w.splash.IsDisposed||!w.presented)throw new Exception("No handover");
        Console.WriteLine("Native cover visible before WebView2 and handover OK");
        w.Close();
    }
    public static void CheckRecovery(string dir){
        using var db=new Store(dir);
        var token=Guid.NewGuid().ToString("N");
        var path=Path.Combine(dir,"wg-import-"+token);
        Directory.CreateDirectory(path);
        var file=Path.Combine(path,"STORM.conf");
        File.WriteAllText(file,"test-only");
        var other=Path.Combine(path,"other.txt");
        File.WriteAllText(other,"untouched");
        db.Write("wg-export-id",token);
        using var c=new Controller();
        using var w=new StormWindow(dir,db,c,true);
        if(File.Exists(file)||!File.Exists(other)||db.Read("wg-export-id")!="")throw new Exception("Temporary config recovery");
        Console.WriteLine("Temporary config recovery OK");
    }
    public static void Check(string dir, Controller controller) {
        using var db=new Store(dir);
        using var w=new StormWindow(dir,db,controller,true);
        w.Shown-=w.Initialize;
        w.Opacity=0;w.ShowInTaskbar=false;
        w.Shown+=async (_,_)=>{
            try{
                var old=w.Bounds;
                foreach(var m in new[]{"borderless","fullscreen","window"}){
                    w.Display(m);
                    var s=Screen.FromControl(w);
                    Rectangle target=m=="window"?old:m=="fullscreen"?s.Bounds:s.WorkingArea;
                    Console.WriteLine(m+" "+w.Bounds+" expected "+target);
                    if(w.Bounds!=target)throw new Exception(m);
                }
                w.Browse("");
                w.currentFolder=Path.Combine(dir,"child");
                Directory.CreateDirectory(w.currentFolder);
                w.Browse("parent");
                w.paths["probe"]=Environment.ProcessPath!;
                string probe=Path.Combine(dir,"STORM Test.exe");
                File.Copy(Environment.ProcessPath!,probe,true);
                w.currentFolder=Path.Combine(dir,"child");
                w.Browse("parent");
                string id=w.paths.Single(p=>p.Value==probe).Key;
                w.AddGame(id);w.AddGame(id);
                db.Write("prefs","Тест профиля");
                var game=db.Games.Single();
                foreach(var mode in new[]{"window","fullscreen","borderless"}){
                    w.Display(mode);
                    var bounds=w.Bounds;
                    var session=w.Launch(game);
                    await Task.Delay(160);
                    if(session.IsCompleted||!w.launched||!w.Visible||w.WindowState!=FormWindowState.Normal||w.Bounds!=bounds)
                        throw new Exception("Launcher changed while running EXE: "+mode);
                    await session;
                    if(w.WindowState!=FormWindowState.Normal||w.Bounds!=bounds||w.launched)throw new Exception("Session ended: "+mode);
                }
                w.Display("window");
                Console.WriteLine("Launcher stays open during EXE sessions in all three display modes");
                using var second=new Store(dir);
                if(second.Read("prefs")!="Тест профиля"||second.Games.Single().Seconds<1||w.launched||w.WindowState!=FormWindowState.Normal)throw new Exception("Launch/SQLite");
                Console.WriteLine("EXE + return + SQLite OK "+second.Games.Single().Seconds+"s");
                using(var upgraded=new Store(Path.Combine(dir,"new"),dir)){
                    if(upgraded.Read("prefs")!="Тест профиля"||upgraded.Games.Single().LastPlayed==null)throw new Exception("Migration failed");
                    upgraded.Start(new Session(game.Id,DateTimeOffset.UtcNow.AddMinutes(-60)));
                }
                using(var after=new Store(Path.Combine(dir,"new"),dir)){
                    if(!after.Interrupted||after.Games[0].Seconds!=second.Games[0].Seconds)throw new Exception("Interrupted session");
                }
                var testFolder=Path.Combine(dir,"child");
                foreach(string file in new[]{"Sample.exe","unins000.exe","DXSETUP.exe","game.txt"})File.WriteAllText(Path.Combine(testFolder,file),"test");
                using(var img=new Bitmap(240,360))img.Save(Path.Combine(testFolder,"cover.png"),System.Drawing.Imaging.ImageFormat.Png);
                var before=db.Games.Single();
                var heroFile=Path.Combine(dir,"hero.png");
                using(var img=new Bitmap(2200,1238))img.Save(heroFile,System.Drawing.Imaging.ImageFormat.Png);
                w.browseMode="cover";
                w.paths["square"]=Path.Combine(testFolder,"cover.png");w.paths["wide"]=heroFile;
                await w.Artwork(before.Id,"wide","hero");
                var wide=db.Games.Single().Hero!;
                if(db.Games.Single().Cover!=before.Cover)throw new Exception("Hero affected tile");
                await w.Artwork(before.Id,"square","cover");
                var square=db.Games.Single().Cover!;
                w.RenameGame(before.Id,"  Игра <2> & тест  ");
                foreach(var bad in new[]{"  ",new string('a',97),"test\nname"}){
                    try{w.RenameGame(before.Id,bad);throw new Exception("Bad name accepted");}catch(IOException){}
                }
                using(var saved=new Store(dir)){
                    if(saved.Games.Single()!=(before with{Name="Игра <2> & тест",Cover=square,Hero=wide})||!File.Exists(before.File))throw new Exception("Lost metadata");
                    using var bg=Image.FromFile(Path.Combine(dir,"covers",wide));
                    using var icon=Image.FromFile(Path.Combine(dir,"covers",square));
                    if(bg.Width!=2200||bg.Height!=1238||icon.Width!=240||!wide.EndsWith(".png"))throw new Exception("Wrong artwork size");
                }
                var jpegPath=Path.Combine(dir,"quality.jpg");
                using(var highRes=new Bitmap(3840,2160))highRes.Save(jpegPath,System.Drawing.Imaging.ImageFormat.Jpeg);
                foreach(var original in new[]{jpegPath,heroFile}){
                    var copy=Discovery.Cache(dir,original)??throw new Exception("Cache");
                    if(!File.ReadAllBytes(original).SequenceEqual(File.ReadAllBytes(Path.Combine(dir,"covers",copy))))throw new Exception("Lossy cache");
                    if(!InviteCover.Valid(InviteCover.Create(dir,copy)))throw new Exception("Invite preview");
                }
                Console.WriteLine("Original 4K JPEG and PNG preserved byte for byte, invite previews OK");
                Console.WriteLine("Independent tile + background, rename, validation and SQLite round trip OK");
                w.browseMode="exe";
                w.currentFolder=testFolder;
                await w.Scan("folder");
                if(w.found.Single().Name!="Sample")throw new Exception("Folder");
                var selection=System.Text.Json.JsonSerializer.SerializeToElement(new[]{w.found[0].Id});
                await w.Import(selection);
                if(db.Games.Count!=2||db.Games[1].Cover==null)throw new Exception("Artwork");
                w.currentFolder="";
                await w.Scan("recent");
                if(w.found.Count!=0)throw new Exception("Duplicate file");
                Console.WriteLine("Migration + interruption + folder import + poster OK");
                await w.Scan("steam");
                var count=w.found.Count;
                var offers=w.found.Select(c=>new{c.Id,c.Name,c.File,steam=true,poster=c.Poster.Length>0}).ToList();
                if(count!=w.found.Select(c=>c.SteamId).Distinct().Count())throw new Exception("Steam duplicate");
                Console.WriteLine("Steam detected "+count+" local covers "+w.found.Count(i=>i.Poster.Length>0));
                if(count>0){
                    await w.Import(System.Text.Json.JsonSerializer.SerializeToElement(w.found.Select(c=>c.Id).ToArray()));
                    await w.Scan("steam");
                    if(w.found.Count!=0||db.Games.Count!=count+2)throw new Exception("Steam import");
                    File.WriteAllText(Path.Combine(dir,"preview.json"),System.Text.Json.JsonSerializer.Serialize(new{offers,games=db.Games.Where(g=>!string.IsNullOrEmpty(g.SteamId))},json));
                    Console.WriteLine("Steam import OK, posters "+db.Games.Count(g=>g.Cover!=null&&g.SteamId?.Length>0)+" heroes "+db.Games.Count(g=>g.Hero!=null));
                }
                await w.Scan("epic");
                var epicOffers=w.found.Select(c=>new{c.Id,c.Name,c.File,epic=true,poster=c.Poster.Length>0}).ToList();
                Console.WriteLine("Epic detected "+epicOffers.Count);
                foreach(var c in w.found)Console.WriteLine(c.Name+" · local artwork "+(c.Poster.Length>0)+" · targets "+Epic.Targets(c.File).Count);
                if(epicOffers.Count>0){
                    await w.Import(System.Text.Json.JsonSerializer.SerializeToElement(epicOffers.Select(x=>x.Id).ToArray()));
                    await w.Scan("epic");
                    if(w.found.Count!=0||db.Games.Count(g=>!string.IsNullOrEmpty(g.EpicId))!=epicOffers.Count)throw new Exception("Epic duplicate");
                    using var reopened=new Store(dir);
                    var epicGames=reopened.Games.Where(g=>!string.IsNullOrEmpty(g.EpicId)).ToList();
                    if(epicGames.Count!=epicOffers.Count)throw new Exception("Epic persisted");
                    Console.WriteLine("Epic saved "+epicGames.Count+" posters "+epicGames.Count(g=>g.Cover!=null));
                    File.WriteAllText(Path.Combine(dir,"epic-preview.json"),System.Text.Json.JsonSerializer.Serialize(new{offers=epicOffers,games=epicGames},json));
                }
                EpicTests.Check(dir);
            }catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}
            finally{w.Close();}
        };
        Application.Run(w);
    }
}
class NativeChecks {
    [DllImport("SDL3.dll")] static extern uint SDL_AttachVirtualJoystick(IntPtr desc);
    [DllImport("SDL3.dll")] static extern IntPtr SDL_OpenJoystick(uint id);
    [DllImport("SDL3.dll")] static extern byte SDL_SetJoystickVirtualButton(IntPtr j,int button,byte down);
    [DllImport("SDL3.dll")] static extern byte SDL_SetJoystickVirtualAxis(IntPtr j,int axis,short value);
    [DllImport("SDL3.dll")] static extern void SDL_CloseJoystick(IntPtr j);
    [DllImport("SDL3.dll")] static extern byte SDL_DetachVirtualJoystick(uint id);
    [DllImport("SDL3.dll")] static extern IntPtr SDL_GetError();
    internal static void VerifyGuide(Controller pad){
        var desc=Marshal.AllocHGlobal(160);
        uint id=0; IntPtr joystick=IntPtr.Zero;
        try{
            Marshal.Copy(new byte[160],0,desc,160);
            Marshal.WriteInt32(desc,0,136);Marshal.WriteInt16(desc,4,1);
            Marshal.WriteInt16(desc,12,6);Marshal.WriteInt16(desc,14,15);
            id=SDL_AttachVirtualJoystick(desc);
            if(id==0)throw new Exception(Marshal.PtrToStringUTF8(SDL_GetError()));
            joystick=SDL_OpenJoystick(id);pad.Select(id);
            var events=new List<string>();
            void Press(byte down,bool game=false,bool panel=false){
                if(SDL_SetJoystickVirtualButton(joystick,5,down)==0)throw new Exception("Guide input");
                pad.Poll(true,events.Add,game,panel);
            }
            pad.Capture(true);Press(0);Press(1);Press(0);
            if(pad.Captured!=32||!events.SequenceEqual(["bind"]))throw new Exception("SDL Guide capture "+pad.Captured);
            pad.OverlayMask=32;
            Press(1,true);Press(1,true,true);Press(0,true,true);Press(1,true,true);Press(0,true);
            if(!events.SequenceEqual(["bind","overlay","overlay"]))throw new Exception("SDL Guide toggle "+string.Join(",",events));
            Console.WriteLine("Virtual SDL Guide / PS button: capture + open + hold + close OK");
        }finally{
            if(joystick!=IntPtr.Zero)SDL_CloseJoystick(joystick);
            if(id!=0)SDL_DetachVirtualJoystick(id);
            pad.Poll(false,_=>{});Marshal.FreeHGlobal(desc);
        }
    }
    [STAThread] static void Main(){
        if(Path.GetFileName(Environment.ProcessPath)=="STORM Test.exe"){Thread.Sleep(1250);return;}
        ApplicationConfiguration.Initialize();
        string dir=Path.Combine(Environment.CurrentDirectory,"check-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        if(Environment.GetCommandLineArgs().Contains("--panel-view")){StormWindow.CheckWebPanel(dir);return;}
        if(Environment.GetCommandLineArgs().Contains("--panel")){StormWindow.CheckPanel(dir);return;}
        if(Environment.GetCommandLineArgs().Contains("--update")){Feed.Check(dir,Environment.GetCommandLineArgs().Last()).GetAwaiter().GetResult();return;}
        if(Environment.GetCommandLineArgs().Contains("--bench")){StormWindow.Probe(dir);return;}
        if(Environment.GetCommandLineArgs().Contains("--audio")){
            var disks=StormWindow.StorageSnapshot();
            Console.WriteLine("Ready volumes: "+string.Join(", ",disks.Select(d=>d.Name)));
            if(disks.Length==0||disks.Any(d=>d.Size<=0||d.Free<0||d.Free>d.Size))throw new Exception("Drive data");
            using var devices=new AudioDevices();
            var list=devices.List();
            if(Environment.GetCommandLineArgs().Contains("--device-preview"))
                File.WriteAllText("test-audio-devices.json",System.Text.Json.JsonSerializer.Serialize(list,new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)));
            if(!list.SequenceEqual(devices.List())||list.Select(x=>x.DeviceId).Distinct().Count()!=list.Count)throw new Exception("Audio enumeration");
            Console.WriteLine("Before sign-in: inputs "+list.Count(d=>d.Kind=="audioinput")+", outputs "+list.Count(d=>d.Kind=="audiooutput"));
            if(devices.Open("missing"))throw new Exception("Unknown device");
            if(list.FirstOrDefault(d=>d.Kind=="audiooutput") is {} output){
                if(!devices.Open(output.DeviceId)||!devices.Push(output.DeviceId,new byte[2048]))throw new Exception("Output stream");
                devices.Stop();Console.WriteLine("Native output opened, queued silence, closed OK");
            }
            return;
        }
        if(Environment.GetCommandLineArgs().Contains("--release")){
            ReleaseChecks.Run(dir);return;
        }
        if(Environment.GetCommandLineArgs().Contains("--autostart-test")){
            var temp=Path.Combine(dir,"Вход в Windows");
            string shortcut=Path.Combine(temp,"ШТОРМ.lnk");
            var first=new WindowsStartup(temp,Application.ExecutablePath);
            Directory.CreateDirectory(temp);
            var secondPath=Path.Combine(temp,"Новая версия ШТОРМ.exe");
            File.Copy(Application.ExecutablePath,secondPath);
            var second=new WindowsStartup(temp,secondPath);
            if(first.Status()!="off"||first.Set(true)!="on"||!File.Exists(shortcut))throw new Exception("Create");
            if(first.Set(true)!="on"||second.Status()!="other"||second.Set(true)!="on"||first.Status()!="other")throw new Exception("Update");
            if(second.Set(false)!="off"||second.Set(false)!="off"||File.Exists(shortcut))throw new Exception("Remove");
            Directory.CreateDirectory(shortcut);
            if(first.Set(true)!="conflict"||first.Set(false)!="conflict"||!Directory.Exists(shortcut))throw new Exception("Conflict");
            Console.WriteLine("Isolated Windows shortcut: create, reread, update with Unicode and spaces, disable, conflict OK");
            return;
        }
        foreach(var file in Directory.GetFiles(AppContext.BaseDirectory,"Native.*").Concat(Directory.GetFiles(AppContext.BaseDirectory,"Microsoft.Web.WebView2.*")))File.Copy(file,Path.Combine(dir,Path.GetFileName(file)));
#if LOCAL_TEST
        if(Environment.GetCommandLineArgs().Contains("--voice-host")){
            SocialChecks.VoiceHost(dir).GetAwaiter().GetResult();
            return;
        }
#endif
        if(Environment.GetCommandLineArgs().Contains("--social")){
            try{SocialChecks.Run(dir).GetAwaiter().GetResult();}catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}
            return;
        }
        if(Environment.GetCommandLineArgs().Contains("--sync")){
            try{StormWindow.CheckRecovery(dir);SynchronizationContext.SetSynchronizationContext(null);SyncChecks.Run(dir).GetAwaiter().GetResult();}catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}
            return;
        }
        using var c=new Controller();
        if(Environment.GetCommandLineArgs().Contains("--startup"))StormWindow.CheckStartup(dir,c);
        else StormWindow.Check(dir,c);
        if(!c.Ready)throw new Exception("SDL");
        c.Poll(false,_=>{});Console.WriteLine("Detected "+c.Name+" PS="+c.PS);
        var desc=Marshal.AllocHGlobal(160);
        Marshal.Copy(new byte[160],0,desc,160);
        Marshal.WriteInt32(desc,0,136);
        Marshal.WriteInt16(desc,4,1);Marshal.WriteInt16(desc,12,6);Marshal.WriteInt16(desc,14,15);
        var id=SDL_AttachVirtualJoystick(desc);
        if(id==0)throw new Exception(Marshal.PtrToStringUTF8(SDL_GetError()));
        var j=SDL_OpenJoystick(id);
        c.Select(id);
        var received=new List<string>();
        void Pump()=>c.Poll(true,received.Add);
        Pump();Console.WriteLine(c.Name);
        foreach(var key in new[]{0,1,2,3,6,9,10,11,12,13,14}){
            SDL_SetJoystickVirtualButton(j,key,1);Pump();SDL_SetJoystickVirtualButton(j,key,0);Pump();
        }
        foreach(var axis in new[]{0,1,4,5}){
            SDL_SetJoystickVirtualAxis(j,axis,32000);Pump();SDL_SetJoystickVirtualAxis(j,axis,(short)(axis<4?0:-32000));Pump();
        }
        var repeats=new List<bool>();
        SDL_SetJoystickVirtualAxis(j,4,32000);c.Poll(true,k=>{if(k=="pageup")repeats.Add(c.Repeating);});
        Thread.Sleep(430);c.Poll(true,k=>{if(k=="pageup")repeats.Add(c.Repeating);});
        if(!repeats.SequenceEqual(new[]{false,true}))throw new Exception("Trigger repeat flag");
        SDL_SetJoystickVirtualAxis(j,4,-32000);Pump();
        foreach(var (idButton,key) in new[]{(0,"ok"),(9,"prev"),(10,"next")}){
            var held=new List<bool>();
            void CheckHeld()=>c.Poll(true,k=>{if(k==key)held.Add(c.Repeating);});
            SDL_SetJoystickVirtualButton(j,idButton,1);CheckHeld();CheckHeld();
            Thread.Sleep(430);CheckHeld();
            SDL_SetJoystickVirtualButton(j,idButton,0);CheckHeld();
            Thread.Sleep(155);CheckHeld();
            SDL_SetJoystickVirtualButton(j,idButton,1);CheckHeld();
            SDL_SetJoystickVirtualButton(j,idButton,0);CheckHeld();
            if(!held.SequenceEqual(new[]{false,true,false}))throw new Exception("Press/repeat/release "+key);
        }
        Console.WriteLine("Virtual SDL: confirm, LB and RB repeat and stop on release OK");
        SDL_CloseJoystick(j);SDL_DetachVirtualJoystick(id);Pump();Marshal.FreeHGlobal(desc);
        string events=string.Join(",",received);Console.WriteLine(events);
        if(!events.Contains("ok,back,x,y,menu,prev,next,up,down,left,right,right,down,pageup,pagedown"))Environment.ExitCode=1;
    }
}

