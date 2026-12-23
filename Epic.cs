using System.Diagnostics;
using System.Text.Json;
using Microsoft.Win32;

static class Epic
{
    static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
    static readonly EnumerationOptions Safe=new(){IgnoreInaccessible=true,AttributesToSkip=FileAttributes.System|FileAttributes.ReparsePoint};
    static bool Expected(Exception e)=>e is IOException or UnauthorizedAccessException or ArgumentException or JsonException or NotSupportedException or System.Security.SecurityException;
    static string Read(JsonElement element,string name)=>element.TryGetProperty(name,out var v)&&v.ValueKind==JsonValueKind.String?(v.GetString()??"").Trim():"";
    static bool Flag(JsonElement e,string key)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.True;
    static bool HasMarker(string path){
        var eg=Path.Combine(path,".egstore");
        return Directory.Exists(eg)&&!File.GetAttributes(eg).HasFlag(FileAttributes.ReparsePoint)
            &&Directory.EnumerateFiles(eg,"*.manifest",Safe).Any(f=>new FileInfo(f).Length>0);
    }
    static bool ValidFolder(string path)=>Discovery.Local(path)&&path.Length>3&&Directory.Exists(path)&&!File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
    // Bounded search inside a single installation. Ignore installers, crash reporters and anti-cheat tools.
    static IEnumerable<string> Executables(string path){
        var dirs=new Queue<(string Path,int Depth)>();dirs.Enqueue((path,0));
        int seen=0;
        while(dirs.TryDequeue(out var dir)&&++seen<=600){
            foreach(var exe in Directory.EnumerateFiles(dir.Path,"*.exe",Safe)){
                string name=Path.GetFileNameWithoutExtension(exe).ToLowerInvariant();
                if(name.StartsWith("unins")||name.Contains("crash")||name.Contains("anticheat")||name.Contains("bootstrapper")||
                   name.Contains("_eac")||name.Contains("redist")||name.Contains("setup")||name.Contains("prereq")||name=="fortnitelauncher")continue;
                yield return exe;
            }
            if(dir.Depth>=6)continue;
            foreach(string sub in Directory.EnumerateDirectories(dir.Path,"*",Safe)){
                if(dirs.Count>=600)break;
                if(Path.GetFileName(sub).ToLowerInvariant() is ".egstore" or "content" or "saved" or "engine" or "plugins" or "data" or "support" or "redist")continue;
                dirs.Enqueue((sub,dir.Depth+1));
            }
        }
    }
    public static Candidate? FromFolder(string folder,string title="",string app="",bool registered=false){
        if(!Discovery.Local(folder))return null;
        string path=Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if(!ValidFolder(path)||(!registered&&!HasMarker(path))||!Executables(path).Any())return null;
        if(title=="")title=Path.GetFileName(path);
        string? poster=null,hero=null;
        foreach(var name in new[]{"cover.jpg","cover.png","folder.jpg","poster.jpg","poster.png"})
            if(File.Exists(Path.Combine(path,name))){poster=Path.Combine(path,name);break;}
        foreach(var root in new[]{path}.Concat(Directory.EnumerateDirectories(path,"*",Safe).Take(100))){
            foreach(var name in new[]{"hero.jpg","hero.png",@"Content\Splash\Splash.bmp",@"Content\Splash\Splash.png"}){
                string image=Path.Combine(root,name);
                if(File.Exists(image)){hero=image;break;}
            }
            if(hero!=null)break;
        }
        return new(Guid.NewGuid().ToString("N"),title,path,"",poster??hero??"",hero??"",app.Length>0?app:"folder:"+path);
    }
    public static ScanResult Discover(CancellationToken token){
        var bases=new List<string>();
        foreach(var folder in new[]{Environment.SpecialFolder.CommonApplicationData,Environment.SpecialFolder.LocalApplicationData}){
            var dir=Environment.GetFolderPath(folder);
            if(!string.IsNullOrEmpty(dir))bases.Add(Path.Combine(dir,"Epic"));
        }
        var manifests=bases.Select(b=>Path.Combine(b,@"EpicGamesLauncher\Data\Manifests")).ToList();
        var catalogs=bases.Select(b=>Path.Combine(b,@"UnrealEngineLauncher\LauncherInstalled.dat")).ToList();
        foreach(string key in new[]{@"HKEY_CURRENT_USER\Software\Epic Games\EpicGamesLauncher",@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Epic Games\EpicGamesLauncher",@"HKEY_LOCAL_MACHINE\SOFTWARE\Epic Games\EpicGamesLauncher"}){
            try{
                if(Registry.GetValue(key,"AppDataPath",null) is string value&&Discovery.Local(value)){
                    manifests.Add(Path.Combine(value,"Manifests"));
                    manifests.Add(Path.Combine(value,"Data","Manifests"));
                }
            }catch(Exception e)when(Expected(e)){}
        }
        var roots=new List<string>();
        foreach(var drive in DriveInfo.GetDrives()){
            if(drive.DriveType!=DriveType.Fixed||!drive.IsReady)continue;
            foreach(string name in new[]{"Epic Games","EpicGames","Games","Игры",@"Games\Epic Games",@"Games\EpicGames",@"Program Files\Epic Games",@"Program Files (x86)\Epic Games"})
                roots.Add(Path.Combine(drive.Name,name));
        }
        return Scan(manifests,catalogs,roots,token);
    }
    public static ScanResult Scan(IEnumerable<string> manifests,IEnumerable<string> catalogs,IEnumerable<string> roots,CancellationToken cancel){
        var games=new List<Candidate>();
        var paths=new HashSet<string>(CI);var ids=new HashSet<string>(CI);
        var excluded=new HashSet<string>(CI);
        bool partial=false;
        void Add(string path,string app="",string name="",bool confirmed=false){
            cancel.ThrowIfCancellationRequested();
            try{
                if(!Discovery.Local(path))return;
                path=Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
                if(paths.Contains(path)||excluded.Contains(path)||(app!=""&&ids.Contains(app)))return;
                var c=FromFolder(path,name,app,confirmed);
                if(c==null)return;
                paths.Add(path);ids.Add(c.EpicId);games.Add(c);
            }catch(Exception e)when(Expected(e)){partial=true;}
        }
        void Parse(string file,bool catalog){
            cancel.ThrowIfCancellationRequested();
            try{
                if(new FileInfo(file).Length>8_000_000){partial=true;return;}
                using var doc=JsonDocument.Parse(File.ReadAllText(file));
                var node=doc.RootElement;
                if(node.ValueKind!=JsonValueKind.Object)return;
                if(catalog){
                    if(!node.TryGetProperty("InstallationList",out var list)||list.ValueKind!=JsonValueKind.Array)return;
                    foreach(var item in list.EnumerateArray()){
                        if(item.ValueKind!=JsonValueKind.Object)continue;
                        var app=Read(item,"AppName");
                        if(app.Length>0&&!app.StartsWith("UE_",StringComparison.OrdinalIgnoreCase))Add(Read(item,"InstallLocation"),app,Read(item,"DisplayName"),true);
                    }
                    return;
                }
                string id=Read(node,"AppName"),folder=Read(node,"InstallLocation"),main=Read(node,"MainGameAppName");
                if(id.Length==0||!Discovery.Local(folder)||main!=""&&!CI.Equals(main,id)||Flag(node,"bIsDLC"))return;
                if(Flag(node,"bIsIncompleteInstall")||Flag(node,"bIsHidden")||
                   node.TryGetProperty("bIsLaunchable",out var launchable)&&launchable.ValueKind==JsonValueKind.False||
                   id.StartsWith("UE_",StringComparison.OrdinalIgnoreCase)){
                    excluded.Add(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)));return;
                }
                Add(folder,id,Read(node,"DisplayName"),true);
            }catch(Exception e)when(Expected(e)){partial=true;}
        }
        foreach(var dir in manifests.Distinct(CI)){
            if(!Directory.Exists(dir))continue;
            try{foreach(var file in Directory.EnumerateFiles(dir,"*.item",Safe))Parse(file,false);}
            catch(Exception e)when(Expected(e)){partial=true;}
        }
        foreach(var file in catalogs.Distinct(CI))if(File.Exists(file))Parse(file,true);
        foreach(var root in roots.Distinct(CI)){
            cancel.ThrowIfCancellationRequested();
            try{
                if(!ValidFolder(root))continue;
                Add(root);
                foreach(var dir in Directory.EnumerateDirectories(root,"*",Safe).Take(1000))Add(dir);
            }catch(Exception e)when(Expected(e)){partial=true;}
        }
        return new(games,partial);
    }
    public static string LaunchUri(string path){
        if(!ValidFolder(path))throw new IOException("Проверьте установку игры в Epic Games Launcher.");
        return "com.epicgames.launcher://apps/"+Uri.EscapeDataString(Path.GetFullPath(path).Replace('\\','/'))+"?action=launch&silent=true";
    }
    public static HashSet<string> Targets(string path)=>Executables(path).Take(120).ToHashSet(CI);
    public static bool Running(HashSet<string> files){
        var names=files.Select(Path.GetFileNameWithoutExtension).ToHashSet(CI);
        var processes=Process.GetProcesses();
        try{
            foreach(var process in processes){
                try{
                    if(names.Contains(process.ProcessName)&&process.MainModule?.FileName is string path&&files.Contains(path))return true;
                }catch(Exception e)when(e is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException){}
            }
            return false;
        }finally{foreach(var process in processes)process.Dispose();}
    }
}
