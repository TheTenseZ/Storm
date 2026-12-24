using System.Diagnostics;
using Microsoft.Win32;
sealed partial class StormWindow
{
    Dictionary<string,string> paths=[];
    string currentFolder="";
    bool waitingClient,cancelWait;
    static bool ValidExe(string file)=>Path.GetExtension(file).Equals(".exe",StringComparison.OrdinalIgnoreCase)
      &&File.Exists(file)&&!AppFiles.Self(file);
    void AddGame(string id){
        if(!paths.TryGetValue(id,out var file)||!ValidExe(file))throw new IOException("Файл недоступен.");
        if(browseMode!="exe")throw new IOException("Выберите EXE.");
        var game=store.Games.FirstOrDefault(g=>Discovery.Duplicate(g,new("","",file)));
        if(game==null){
            game=new Game(Guid.NewGuid().ToString("N"),Path.GetFileNameWithoutExtension(file),file,Cover:Discovery.AutoCover(folder,new Candidate("","",file)));
            store.Games.Insert(0,game);store.SaveGames();
        }
        Post(new{kind="games",games=store.Games,added=game.Id});
    }
    void Browse(string id){
        string path=id switch{
            ""=>"",
            "parent"=>currentFolder==""?"":Directory.GetParent(currentFolder)?.FullName??"",
            _=>paths.TryGetValue(id,out var candidate)&&Directory.Exists(candidate)?candidate:throw new IOException("Папка недоступна.")};
        var fresh=new Dictionary<string,string>();
        var items=new List<object>();
        void Add(string p,string label,bool dir){
            var key=Guid.NewGuid().ToString("N");fresh[key]=p;items.Add(new {id=key,label,dir});
        }
        if(path==""){
            if(browseMode=="link"){
                string downloads=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
                if(Directory.Exists(downloads))Add(downloads,"Загрузки",true);
            }
            foreach(var d in DriveInfo.GetDrives().Where(d=>(d.DriveType is DriveType.Fixed or DriveType.Removable) && d.IsReady)) Add(d.Name,d.Name,true);
            foreach(var d in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.MyDocuments,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}){
                var p=Environment.GetFolderPath(d);if(Directory.Exists(p))Add(p,Path.GetFileName(p),true);
            }
        }else{
            var dirs=new DirectoryInfo(path).EnumerateFileSystemInfos("*",new EnumerationOptions{IgnoreInaccessible=true,AttributesToSkip=FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint});
            foreach(var f in dirs.Where(f=>f is DirectoryInfo||(browseMode=="link"&&f.Extension.Equals(".conf",StringComparison.OrdinalIgnoreCase))||(browseMode=="exe"&&ValidExe(f.FullName))||(browseMode=="cover"&&ImagePath(f.FullName))).OrderByDescending(f=>f is DirectoryInfo).ThenBy(f=>f.Name,StringComparer.CurrentCultureIgnoreCase))Add(f.FullName,f.Name,f is DirectoryInfo);
        }
        currentFolder=path;paths=fresh;
        Post(new{kind="browse",path,items,mode=browseMode});
    }
    static bool SteamRunning(uint app)=>Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\Apps\"+app,"Running",0) is int value&&value==1;
    async Task Launch(Game game){
        bool steam=!string.IsNullOrEmpty(game.SteamId);
        bool epic=!string.IsNullOrEmpty(game.EpicId);
        bool external=steam||epic;
        string client=epic?"Epic Games Launcher":"Steam";
        string uri="";
        HashSet<string> targets=[];
        uint app=0;
        if(steam){
            if(!uint.TryParse(game.SteamId,out app)||app==0||!Directory.Exists(game.File))throw new IOException("Проверьте установку игры в Steam.");
            if(SteamRunning(app))throw new IOException("Эта игра уже запущена в Steam.");
            uri="steam://run/"+app;
        }else if(epic){
            uri=Epic.LaunchUri(game.File);
            targets=await Task.Run(()=>Epic.Targets(game.File));
            if(closing||launched)return;
            if(targets.Count==0)throw new IOException("Файлы игры не найдены. Проверьте установку в Epic Games Launcher.");
            if(Epic.Running(targets))throw new IOException("Эта игра уже запущена.");
        }else if(!ValidExe(game.File))throw new IOException("EXE недоступен. Проверьте путь к игре.");
        launched=true;
        try{
            using var process=external?Process.Start(new ProcessStartInfo(uri){UseShellExecute=true}):
                Process.Start(new ProcessStartInfo(game.File){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(game.File)!})
                ??throw new IOException("Не удалось запустить игру.");
            if(external){
                waitingClient=true;cancelWait=false;
                Post(new{kind="waiting",epic});
                var start=Stopwatch.StartNew();
                while(true){
                    if(closing)return;
                    if(cancelWait){Post(new{kind="waitStopped"});return;}
                    if(epic?await Task.Run(()=>Epic.Running(targets)):SteamRunning(app))break;
                    if(start.Elapsed.TotalSeconds>=90)throw new IOException("Запуск через "+client+" не подтверждён за 90 с. Время не начислено.");
                    await Task.Delay(500);
                }
                waitingClient=false;
                Post(new{kind="gameStarted"});
            }
            if(closing)return;
            var session=new Session(game.Id,DateTimeOffset.UtcNow);
            store.Start(session);
            if(RecordFps())frames=new GameFrames(game,external?null:process!.Id,targets,fps=>{
                if(!closing)Post(new{kind="fps",fps});
            });
            _=GameActivity(game.Name);
            BeginGamePanel(game);
            TuneInput();
            var watch=Stopwatch.StartNew();
            if(epic){
                // Allow a launcher to hand over to the game without ending the session.
                int absent=0;
                while(!closing&&absent<3){
                    await Task.Delay(1000);
                    absent=await Task.Run(()=>Epic.Running(targets))?0:absent+1;
                }
            }else if(steam){
                while(!closing&&SteamRunning(app))await Task.Delay(750);
            }else await process!.WaitForExitAsync();
            if(closing)return;
            long elapsed=Math.Max(0,(long)watch.Elapsed.TotalSeconds-(epic?3:0));
            var i=store.Games.FindIndex(g=>g.Id==game.Id);
            if(i>=0){
                var old=store.Games[i];store.Games.RemoveAt(i);
                store.Games.Insert(0,old with{Seconds=old.Seconds+elapsed,LastPlayed=session.Start});
            }
            store.Finish(session with{Seconds=elapsed,End=DateTimeOffset.UtcNow,Fps=frames?.Average,Capture=frames?.Average==null?frames?.Status:null});
            EndGamePanel();
            Post(new{kind="games",games=store.Games,returned=game.Id});
        }finally{
            if(frames!=null){frames.Dispose();frames=null;if(!closing)Post(new{kind="fps",fps=(double?)null});}
            EndGamePanel();
            launched=false;waitingClient=false;_=GameActivity("");
            // Windows restores the previous foreground window. Respect manual
            // minimization and other apps the player switched to during the game.
            TuneInput();
        }
    }
}
