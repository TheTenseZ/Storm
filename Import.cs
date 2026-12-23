using System.Text.Json;
sealed partial class StormWindow
{
    string browseMode="exe";
    List<Candidate> found=[];
    CancellationTokenSource? scanning;
    bool importing;
    async Task Scan(string kind){
        if(importing)return;
        scanning?.Cancel();
        var cts=new CancellationTokenSource();scanning=cts;
        found=[];
        var path=kind=="recent"?store.Read("scanFolder")??"":currentFolder;
        try{
            var result=await Task.Run(()=>kind switch{
                "catalog"=>Discovery.Catalog(cts.Token),
                "steam"=>Discovery.Steam(Discovery.SteamRoot()),
                "epic"=>Epic.Discover(cts.Token),
                _=>Discovery.Folder(path,cts.Token)
            });
            if(cts.IsCancellationRequested||closing)return;
            found=result.Items.Where(c=>!store.Games.Any(g=>Discovery.Duplicate(g,c))).OrderBy(c=>c.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
            if(kind=="folder")store.Write("scanFolder",path);
            Post(new{kind="found",partial=result.Partial,lastFolder=store.Read("scanFolder"),skipped=result.Items.Count-found.Count,
              candidates=found.Select(c=>new{c.Id,c.Name,c.File,steam=c.SteamId.Length>0,epic=c.EpicId.Length>0,poster=c.Poster.Length>0})});
        }catch(OperationCanceledException){}
        finally{if(scanning==cts)scanning=null;cts.Dispose();}
    }
    async Task Import(JsonElement ids){
        if(importing||ids.ValueKind!=JsonValueKind.Array)return;
        var selected=ids.EnumerateArray().Select(i=>i.GetString()).ToHashSet();
        var list=found.Where(c=>selected.Contains(c.Id)).ToList();
        if(list.Count==0)throw new IOException("Сначала отметьте игры.");
        importing=true;
        try{
            var games=await Task.Run(()=>{
                var rows=new List<Game>();
                foreach(var c in list){
                    if(closing)break;
                    if((c.SteamId.Length>0||c.EpicId.Length>0)?!Directory.Exists(c.File):!ValidExe(c.File))continue;
                    if(rows.Any(g=>Discovery.Duplicate(g,c)))continue;
                    rows.Add(new Game(c.Id,c.Name,c.File,0,c.SteamId,Discovery.AutoCover(folder,c),Discovery.Cache(folder,c.Hero),EpicId:c.EpicId));
                }
                return rows;
            });
            if(closing)return;
            games.RemoveAll(game=>store.Games.Any(g=>Discovery.Duplicate(g,new(game.Id,game.Name,game.File,game.SteamId??"",EpicId:game.EpicId??""))));
            if(games.Count>0){
                store.Games.AddRange(games);
                try{store.SaveGames();}catch{store.Games.RemoveRange(store.Games.Count-games.Count,games.Count);throw;}
            }
            found=[];
            Post(new{kind="games",games=store.Games,imported=games.Count,omitted=list.Count-games.Count,focus=games.FirstOrDefault()?.Id});
        }finally{importing=false;}
    }
    static bool ImagePath(string file)=>Path.GetExtension(file).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg";
    void UpdateGame(string id,Func<Game,Game> change){
        int index=store.Games.FindIndex(g=>g.Id==id);
        if(index<0)throw new IOException("Игра уже удалена из библиотеки.");
        var original=store.Games[index];
        store.Games[index]=change(original);
        try{store.SaveGames();}
        catch{store.Games[index]=original;throw;}
    }
    void RenameGame(string id,string name){
        name=name.Trim();
        if(name.Length is <1 or >96||name.Any(char.IsControl))throw new IOException("Введите название от 1 до 96 символов.");
        UpdateGame(id,g=>g with{Name=name});
        Post(new{kind="games",games=store.Games,renamed=id});
    }
    async Task Artwork(string id,string entry,string slot){
        if(slot is not ("cover" or "hero"))throw new IOException("Выберите значок или фон игры.");
        if(browseMode!="cover"||!paths.TryGetValue(entry,out var file)||!ImagePath(file))throw new IOException("Выберите JPG или PNG.");
        string? key=await Task.Run(()=>Discovery.Cache(folder,file));
        if(closing)return;
        if(key==null)throw new IOException("Не удалось прочитать обложку. Выберите JPG или PNG до 24 МБ и 32 Мп.");
        UpdateGame(id,g=>slot=="hero"?g with{Hero=key}:g with{Cover=key});
        Post(new{kind="games",games=store.Games,artwork=id});
    }
}
