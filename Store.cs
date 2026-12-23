using System.Runtime.InteropServices;
using System.Text.Json;

sealed record Game(string Id,string Name,string File,long Seconds=0,string? SteamId=null,string? Cover=null,string? Hero=null,DateTimeOffset? LastPlayed=null,string? EpicId=null);
sealed record Session(string GameId,DateTimeOffset Start,DateTimeOffset? End=null,long Seconds=0,bool Interrupted=false,double? Fps=null,string? Capture=null);
sealed class Store : IDisposable
{
    const string Lib="winsqlite3.dll";
    [DllImport(Lib,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int sqlite3_open16(string path,out IntPtr db);
    [DllImport(Lib)] static extern int sqlite3_close(IntPtr db);
    [DllImport(Lib)] static extern int sqlite3_busy_timeout(IntPtr db,int ms);
    [DllImport(Lib,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int n,out IntPtr stmt,IntPtr tail);
    [DllImport(Lib,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int sqlite3_bind_text16(IntPtr stmt,int col,string text,int bytes,IntPtr release);
    [DllImport(Lib)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Lib)] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int col);
    [DllImport(Lib)] static extern int sqlite3_finalize(IntPtr stmt);
    IntPtr db;
    public List<Game> Games {get; private set;}
    [DllImport(Lib)] static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)]string path,out IntPtr db,int flags,IntPtr vfs);
    public bool Interrupted{get;private set;}
    public Store(string folder,string? legacy=null)
    {
        Directory.CreateDirectory(folder);
        if(sqlite3_open16(Path.Combine(folder,"storm.db"),out db)!=0) throw new IOException("Не удалось открыть базу ШТОРМ.");
        sqlite3_busy_timeout(db,2000);
        Query("CREATE TABLE IF NOT EXISTS state (name TEXT PRIMARY KEY, value TEXT NOT NULL)");
        if(legacy!=null&&Read("migration")==null){
            string old=Path.Combine(legacy,"storm.db");
            if(File.Exists(old)){
                if(sqlite3_open_v2(old,out var previous,1,IntPtr.Zero)!=0){sqlite3_close(previous);throw new IOException("Не удалось прочитать данные v0.1.");}
                try{
                    foreach(var key in new[]{"games","prefs"}){
                        if(Read(key)!=null)continue;
                        var live=db;string? value;
                        try{db=previous;value=Read(key);}finally{db=live;}
                        if(value!=null)Write(key,value);
                    }
                }finally{sqlite3_close(previous);}
            }
            Write("migration","done");
        }
        if(Read("active") is string raw&&raw.Length>0&&JsonSerializer.Deserialize<Session>(raw) is Session stopped){
            Write("session-"+stopped.Start.UtcTicks,JsonSerializer.Serialize(stopped with{Interrupted=true}));
            Write("active","");Interrupted=true;
        }
        Games=JsonSerializer.Deserialize<List<Game>>(Read("games")??"[]")??[];
    }
    private string? Query(string sql,params string[] args)
    {
        if(sqlite3_prepare16_v2(db,sql,-1,out var query,IntPtr.Zero)!=0)throw new IOException("Ошибка запроса SQLite.");
        try{
            for(int i=0;i<args.Length;i++)
                if(sqlite3_bind_text16(query,i+1,args[i],-1,new IntPtr(-1))!=0) throw new IOException("Ошибка параметра SQLite.");
            return sqlite3_step(query) switch {100=>Marshal.PtrToStringUni(sqlite3_column_text16(query,0)),101=>null,_=>throw new IOException("Не удалось сохранить данные.")};
        } finally {sqlite3_finalize(query);}
    }
    public string? Read(string key)=>Query("SELECT value FROM state WHERE name=?",key);
    public void Write(string key,string json)=>Query("INSERT OR REPLACE INTO state(name,value) VALUES (?,?)",key,json);
    public void SaveGames()=>Write("games",JsonSerializer.Serialize(Games));
    public IEnumerable<Session> History(){
        const string sql="SELECT value FROM state WHERE name GLOB 'session-[0-9]*' ORDER BY name DESC";
        if(sqlite3_prepare16_v2(db,sql,-1,out var query,IntPtr.Zero)!=0)throw new IOException("Ошибка истории игр.");
        try{
            while(sqlite3_step(query)==100){
                Session? session;
                try{session=JsonSerializer.Deserialize<Session>(Marshal.PtrToStringUni(sqlite3_column_text16(query,0))??"");}
                catch(JsonException){continue;}
                if(session is {Interrupted:false,End:not null,Seconds:>=0})yield return session;
            }
        }finally{sqlite3_finalize(query);}
    }
    public object Report(string id){
        var games=Games.Where(g=>id==""||g.Id==id).ToDictionary(g=>g.Id);
        var sessions=History().Where(x=>games.ContainsKey(x.GameId)).ToList();
        var date=DateTimeOffset.Now.AddDays(-7);
        return new{kind="report",id,total=games.Values.Sum(g=>g.Seconds),count=sessions.Count,
            week=sessions.Where(x=>x.Start>=date).Sum(x=>x.Seconds),
            recent=sessions.Take(5).Select(x=>new{name=games[x.GameId].Name,x.Start,x.Seconds,x.Fps,x.Capture}).ToArray()};
    }
    public void Start(Session session)=>Write("active",JsonSerializer.Serialize(session));
    public void Finish(Session session){
        Query("BEGIN IMMEDIATE");
        try{
            SaveGames();Write("session-"+session.Start.UtcTicks,JsonSerializer.Serialize(session));
            Write("active","");Query("COMMIT");
        }catch{Query("ROLLBACK");throw;}
    }
    public void Dispose(){if(db!=IntPtr.Zero)sqlite3_close(db);db=IntPtr.Zero;}
}
