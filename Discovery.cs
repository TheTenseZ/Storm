using Microsoft.Win32;
using System.Text.RegularExpressions;
using System.Drawing.Imaging;

sealed record Candidate(string Id,string Name,string File,string SteamId="",string Poster="",string Hero="",string EpicId="");
sealed record ScanResult(List<Candidate> Items,bool Partial=false);
static partial class Discovery
{
    static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
    static readonly Regex Pair=new("\"([a-zA-Z0-9_]+)\"\\s*\"((?:[^\"\\\\]|\\\\.)*)\"",RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
    static IEnumerable<(string Key,string Value)> Pairs(string file){
        if(!File.Exists(file)||new FileInfo(file).Length>4_000_000)yield break;
        foreach(Match m in Pair.Matches(File.ReadAllText(file)))
            yield return (m.Groups[1].Value.ToLowerInvariant(),m.Groups[2].Value.Replace(@"\\",@"\").Replace("\\\"","\""));
    }
    static string Key()=>Guid.NewGuid().ToString("N");
    public static bool Local(string path)=>Path.IsPathFullyQualified(path)&&path.Length>2&&char.IsAsciiLetter(path[0])&&path[1]==':'&&new DriveInfo(path[..3]).DriveType is DriveType.Fixed or DriveType.Removable;
    static bool Skip(Exception ex)=>ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or RegexMatchTimeoutException;
    public static string? SteamRoot(){
        foreach(var (key,value) in new[]{(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath"),(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam","InstallPath"),(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam","InstallPath")})
            if(Registry.GetValue(key,value,null) is string p&&Directory.Exists(p))return Path.GetFullPath(p);
        return null;
    }
    public static ScanResult Steam(string? root){
        if(root==null)return new([]);
        var roots=new HashSet<string>(CI){root};
        var ids=new HashSet<string>();
        var games=new List<Candidate>();
        bool partial=false;
        try{
            foreach(var (k,v) in Pairs(Path.Combine(root,"steamapps","libraryfolders.vdf")))
                if((k=="path"||int.TryParse(k,out _))&&Local(v))roots.Add(Path.GetFullPath(v));
        }catch(Exception e)when(Skip(e)){partial=true;}
        foreach(var lib in roots){
            var dir=Path.Combine(lib,"steamapps");
            if(!Directory.Exists(dir))continue;
            try{
                foreach(var file in Directory.EnumerateFiles(dir,"appmanifest_*.acf")){
                    try{
                        var props=Pairs(file).GroupBy(p=>p.Key).ToDictionary(g=>g.Key,g=>g.First().Value);
                        string Get(string k)=>props.GetValueOrDefault(k,"");
                        string id=Get("appid"),title=Get("name").Trim(),sub=Get("installdir");
                        if(!uint.TryParse(id,out var app)||id!=app.ToString()||app is 0 or 228980||ids.Contains(id)||
                           !CI.Equals(Path.GetFileName(file),"appmanifest_"+id+".acf")||title.Length==0||
                           !uint.TryParse(Get("stateflags"),out var flags)||(flags&4)==0||
                           sub.Length==0||sub is "." or ".."||sub.IndexOfAny(Path.GetInvalidFileNameChars())>=0)continue;
                        var folder=Path.Combine(dir,"common",sub);
                        if(!Directory.Exists(folder))continue;
                        var cache=Path.Combine(root,"appcache","librarycache");
                        string gameCache=Path.Combine(cache,id);
                        var dirs=new List<string>{gameCache};
                        if(Directory.Exists(gameCache))
                            dirs.AddRange(Directory.EnumerateDirectories(gameCache,"*",new EnumerationOptions{AttributesToSkip=FileAttributes.ReparsePoint}).Take(100));
                        string Art(params string[] names){
                            foreach(string name in names)foreach(string path in dirs.Select(d=>Path.Combine(d,name)).Append(Path.Combine(cache,id+"_"+name)))
                                if(File.Exists(path))return path;
                            return "";
                        }
                        ids.Add(id);
                        games.Add(new(Key(),title,folder,id,Art("library_capsule_2x.jpg","library_capsule_2x.png","library_600x900_2x.jpg","library_600x900_2x.png","library_capsule.jpg","library_capsule.png","library_600x900.jpg","library_600x900.png","library_header.jpg","header.jpg"),Art("library_hero_2x.jpg","library_hero_2x.png","library_hero.jpg","library_hero.png","library_header.jpg","header.jpg")));
                    }catch(Exception e)when(Skip(e)){partial=true;}
                }
            }catch(Exception e)when(Skip(e)){partial=true;}
        }
        return new(games,partial);
    }
    static readonly Regex Helper=new(@"^(unins.*|uninstall.*|install(er)?|setup.*|update(r)?|vc_redist.*|vcredist.*|dxsetup|crash(report|pad|handler).*|unitycrashhandler.*|easyanticheat.*|ue[45]prereq.*|steamwebhelper|cefsharp.*|dotnet|service|redist.*|repair|storm)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    public static ScanResult Folder(string folder,CancellationToken cancel){
        if(!Local(folder)||!Directory.Exists(folder)||Path.GetPathRoot(folder)==folder)throw new IOException("Выберите отдельную папку с играми.");
        var queue=new Queue<(string Path,int Depth)>();queue.Enqueue((folder,0));
        var games=new List<Candidate>();int count=0;bool partial=false;
        var opt=new EnumerationOptions{AttributesToSkip=FileAttributes.System|FileAttributes.Hidden|FileAttributes.ReparsePoint,IgnoreInaccessible=false};
        while(queue.TryDequeue(out var dir)){
            cancel.ThrowIfCancellationRequested();
            try{
                if(Directory.Exists(Path.Combine(dir.Path,".egstore"))&&Epic.FromFolder(dir.Path) is Candidate epic){
                    games.Add(epic);
                    if(games.Count>=500)return new(games,true);
                    continue;
                }
                foreach(var entry in new DirectoryInfo(dir.Path).EnumerateFileSystemInfos("*",opt)){
                    cancel.ThrowIfCancellationRequested();
                    if(++count>150000||games.Count>=500)return new(games,true);
                    if(entry is DirectoryInfo){
                        if(dir.Depth>=7){partial=true;continue;}
                        if(!Regex.IsMatch(entry.Name,@"^(windows|_commonredist|redist|directx|easyanticheat|__installer|dotnet|support|\.git|node_modules)$",RegexOptions.IgnoreCase))queue.Enqueue((entry.FullName,dir.Depth+1));
                        continue;
                    }
                    var name=Path.GetFileNameWithoutExtension(entry.Name);
                    if(!CI.Equals(entry.Extension,".exe")||Helper.IsMatch(name)||AppFiles.Self(entry.FullName))continue;
                    string image=new[]{name+".jpg",name+".png","cover.jpg","cover.png","poster.jpg","poster.png","folder.jpg","folder.png"}.Select(n=>Path.Combine(dir.Path,n)).FirstOrDefault(File.Exists)??"";
                    games.Add(new(Key(),name,entry.FullName,"",image));
                }
            }catch(Exception e)when(Skip(e)){partial=true;}
        }
        return new(games,partial);
    }
    public static bool Duplicate(Game g,Candidate c)=>CI.Equals(g.File,c.File)||
        (c.EpicId.Length>0&&(CI.Equals(g.EpicId,c.EpicId)||g.File.StartsWith(c.File+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)))||
        (!string.IsNullOrEmpty(g.EpicId)&&c.File.StartsWith(g.File+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))||
        (c.SteamId.Length>0&&(g.SteamId==c.SteamId||g.File.StartsWith(c.File+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)))||
        (!string.IsNullOrEmpty(g.SteamId)&&c.File.StartsWith(g.File+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase));
    public static string? Cache(string folder,string? source){
        if(string.IsNullOrEmpty(source)||!File.Exists(source))return null;
        try{
            using var stream=File.OpenRead(source);
            if(stream.Length>24*1024*1024)return null;
            using var image=Image.FromStream(stream,false,false);
            if((long)image.Width*image.Height>32_000_000)return null;
            bool jpeg=image.RawFormat.Guid==ImageFormat.Jpeg.Guid;
            bool png=image.RawFormat.Guid==ImageFormat.Png.Guid;
            if(!jpeg&&!png&&image.RawFormat.Guid!=ImageFormat.Bmp.Guid)return null;
            string key=Key()+(jpeg?".jpg":".png");
            Directory.CreateDirectory(Path.Combine(folder,"covers"));
            string path=Path.Combine(folder,"covers",key);
            // Keep original pixels, including transparency. WebView2 scales to the actual display.
            if(jpeg||png){
                stream.Position=0;
                using var target=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                stream.CopyTo(target);
            }else image.Save(path,ImageFormat.Png);
            return key;
        }catch(Exception e)when(Skip(e)||e is OutOfMemoryException or System.Runtime.InteropServices.ExternalException){return null;}
    }
}
