using Microsoft.Win32;
using System.Drawing.Imaging;

static partial class Discovery {
    public static ScanResult Catalog(CancellationToken token){
        var steam=Steam(SteamRoot());
        token.ThrowIfCancellationRequested();
        var epic=Epic.Discover(token);
        var games=steam.Items.Concat(epic.Items).ToList();
        bool partial=steam.Partial||epic.Partial;
        foreach(var view in new[]{RegistryView.Registry32,RegistryView.Registry64}){
            try{
                using var machine=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view);
                using var gog=machine.OpenSubKey(@"SOFTWARE\GOG.com\Games");
                if(gog==null)continue;
                foreach(var id in gog.GetSubKeyNames()){
                    token.ThrowIfCancellationRequested();
                    using var game=gog.OpenSubKey(id);
                    if(game?.GetValue("exe") is not string exe||game.GetValue("path") is not string path)continue;
                    var candidate=Installed(path,exe,game.GetValue("gameName") as string);
                    if(candidate!=null&&!games.Any(x=>CI.Equals(x.File,candidate.File)))games.Add(candidate);
                }
            }catch(Exception e)when(Skip(e)||e is System.Security.SecurityException){partial=true;}
        }
        return new(games,partial);
    }
    internal static Candidate? Installed(string path,string file,string? name){
        if(!Local(path)||!Directory.Exists(path))return null;
        string dir=Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        string exe=Path.GetFullPath(Path.Combine(dir,file));
        if(!exe.StartsWith(dir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||
           !CI.Equals(Path.GetExtension(exe),".exe")||!File.Exists(exe)||AppFiles.Self(exe))return null;
        return new(Key(),string.IsNullOrWhiteSpace(name)?Path.GetFileNameWithoutExtension(exe):name.Trim(),exe,"",Nearby(dir,exe));
    }
    static string Nearby(string dir,string exe)=>new[]{"cover.jpg","cover.png","poster.jpg","poster.png","folder.jpg","folder.png",
        Path.GetFileNameWithoutExtension(exe)+".jpg",Path.GetFileNameWithoutExtension(exe)+".png"}
        .Select(n=>Path.Combine(dir,n)).FirstOrDefault(File.Exists)??"";
    public static string? AutoCover(string folder,Candidate c){
        string? result=Cache(folder,c.Poster);
        if(result!=null)return result;
        try{
            var exe=c.File;
            bool app=c.SteamId!=""||c.EpicId!="";
            var dir=app?c.File:Path.GetDirectoryName(c.File)!;
            if(!Local(dir)||!Directory.Exists(dir))return null;
            result=Cache(folder,Nearby(dir,exe));
            if(result!=null)return result;
            if(app)exe=Directory.EnumerateFiles(dir,"*.exe").Where(x=>!Helper.IsMatch(Path.GetFileNameWithoutExtension(x))).Take(50)
                .OrderByDescending(x=>new FileInfo(x).Length).FirstOrDefault()??"";
            if(!File.Exists(exe)||!Local(exe))return null;
            using var icon=Icon.ExtractIcon(exe,0,256)??Icon.ExtractAssociatedIcon(exe);
            if(icon==null)return null;
            using var image=icon.ToBitmap();
            using var card=new Bitmap(480,720);
            using var graphics=Graphics.FromImage(card);
            using var fill=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0,0,480,720),Color.FromArgb(66,41,103),Color.FromArgb(16,13,30),65f);
            graphics.FillRectangle(fill,0,0,480,720);
            graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(image,144,264,192,192);
            string key=Key()+".png";
            Directory.CreateDirectory(Path.Combine(folder,"covers"));
            card.Save(Path.Combine(folder,"covers",key),ImageFormat.Png);
            return key;
        }catch(Exception e)when(e is not OutOfMemoryException){return null;}
    }
}
sealed partial class StormWindow {
    async Task RefreshArt(){
        if(importing)return;
        importing=true;
        try{
            var snapshot=store.Games.ToArray();
            var updates=await Task.Run(()=>{
                var catalog=Discovery.Catalog(CancellationToken.None);
                var changed=new List<Game>();
                foreach(var game in snapshot){
                    if(closing)break;
                    bool Has(string? key)=>key!=null&&File.Exists(Path.Combine(folder,"covers",key));
                    var c=catalog.Items.FirstOrDefault(i=>game.SteamId is {Length:>0}?game.SteamId==i.SteamId:
                        string.Equals(game.File,i.File,StringComparison.OrdinalIgnoreCase));
                    c??=new Candidate(game.Id,game.Name,game.File,game.SteamId??"",EpicId:game.EpicId??"");
                    var next=game with{Cover=Has(game.Cover)?game.Cover:Discovery.AutoCover(folder,c),
                        Hero=Has(game.Hero)?game.Hero:Discovery.Cache(folder,c.Hero)};
                    if(next!=game)changed.Add(next);
                }
                return changed;
            });
            if(closing)return;
            foreach(var game in updates){
                var index=store.Games.FindIndex(g=>g.Id==game.Id);
                if(index>=0)store.Games[index]=game;
            }
            if(updates.Count>0)store.SaveGames();
            Post(new{kind="covers",games=store.Games,count=updates.Count});
        }finally{importing=false;}
    }
}
