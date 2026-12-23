using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Diagnostics;
record ReleaseInfo(string Version,long Size,string Hash,string Signature);
static class Updates{
    internal const string Installer="STORM-Setup.exe";
    internal const string Manifest="STORM.release.json";
    internal static readonly string Data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"STORM");
    public static readonly Version Current=Version.Parse(typeof(Updates).Assembly.GetName().Version!.ToString(3));
    internal static string Repository(){
        foreach(string path in new[]{Path.Combine(Data,"GitHub.txt"),Path.Combine(AppFiles.Root,"GitHub.txt")}){
            if(!File.Exists(path))continue;
            var name=File.ReadAllText(path).Trim();
            if(Regex.IsMatch(name,@"\A[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9_][A-Za-z0-9_.-]{0,99}\z"))return name;
        }
        return "TheTenseZ/Storm";
    }
    public static bool Installed=>File.Exists(Path.Combine(AppFiles.Root,".storm-install"));
    internal static bool Authentic(ReleaseInfo info){
        if(info.Size<1||info.Size>512L*1024*1024||!Version.TryParse(info.Version,out _)||!Regex.IsMatch(info.Hash,"^[0-9A-F]{64}$"))return false;
        using var rsa=RSA.Create();
        rsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(ReleaseKey.Public),out _);
        return rsa.VerifyData(Encoding.UTF8.GetBytes($"STORM\n{info.Version}\n{info.Size}\n{info.Hash}"),Convert.FromBase64String(info.Signature),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
    }
    internal static bool Matches(string file,ReleaseInfo info){
        using var data=File.OpenRead(file);
        return data.Length==info.Size&&Convert.ToHexString(SHA256.HashData(data))==info.Hash;
    }
    internal static async Task<(string File,ReleaseInfo Info)?> Stage(HttpClient http,string repo,string dir,Version current,CancellationToken stop){
        var root="https://github.com/"+repo+"/releases/latest/download/";
        using var response=await http.GetAsync(root+Manifest,HttpCompletionOption.ResponseHeadersRead,stop);
        response.EnsureSuccessStatusCode();
        await response.Content.LoadIntoBufferAsync(16384,stop);
        var info=JsonSerializer.Deserialize<ReleaseInfo>(await response.Content.ReadAsByteArrayAsync(stop))??throw new InvalidDataException();
        if(!Authentic(info))throw new InvalidDataException();
        if(Version.Parse(info.Version)<=current)return null;
        Directory.CreateDirectory(dir);
        string file=Path.Combine(dir,info.Hash+".exe");
        if(File.Exists(file)&&Matches(file,info))return(file,info);
        using var binary=await http.GetAsync(root+Installer,HttpCompletionOption.ResponseHeadersRead,stop);
        binary.EnsureSuccessStatusCode();
        string temp=file+"."+Guid.NewGuid().ToString("N")+".part";
        try{
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true)){
                using var input=await binary.Content.ReadAsStreamAsync(stop);
                var buffer=new byte[81920];int count;
                while((count=await input.ReadAsync(buffer,stop))>0){
                    if(output.Length+count>info.Size)throw new InvalidDataException();
                    await output.WriteAsync(buffer.AsMemory(0,count),stop);
                }
            }
            if(!Matches(temp,info))throw new InvalidDataException();
            File.Move(temp,file,true);
            return (file,info);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
sealed partial class StormWindow{
    readonly CancellationTokenSource updateStop=new();
    (string File,ReleaseInfo Info)? pending;
    bool checking,installNow;
    string updateNote="";
    bool AutoUpdates=>store.Read("updates-off")!="1";
    void UpdateState(string? note=null){
        if(note!=null)updateNote=note;
        Post(new{kind="updates",enabled=AutoUpdates,installed=Updates.Installed,repo=Updates.Repository(),note=updateNote,available=pending?.Info.Version??""});
    }
    void InstallPending(){
        if(pending is not {} next||closing||checking)return;
        if(launched||waitingClient){UpdateState("Сначала завершите игру");return;}
        try{
            if(!Updates.Installed || !Updates.Authentic(next.Info)||Version.Parse(next.Info.Version)<=Updates.Current||!Updates.Matches(next.File,next.Info))throw new InvalidDataException();
            installNow=true;Close();
        }catch{pending=null;UpdateState("Нужно скачать обновление заново");}
    }
    async Task CheckUpdates(bool manual){
        if(closing||checking||test||guest)return;
        if(!manual){await Task.Delay(8000);if(closing||checking||!AutoUpdates||launched||pending!=null)return;}
        checking=true;
        try{
            var repo=Updates.Repository();
            if(!Updates.Installed){UpdateState("Нужна установка");return;}
            if(pending!=null){UpdateState("Доступно обновление");return;}
            UpdateState("Проверяем обновления…");
            using var http=new HttpClient();
            http.DefaultRequestHeaders.UserAgent.ParseAdd("STORM/"+Updates.Current);
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(updateStop.Token);
            limit.CancelAfter(TimeSpan.FromMinutes(4));
            var result=await Task.Run(()=>Updates.Stage(http,repo,Path.Combine(Updates.Data,"Updates"),Updates.Current,limit.Token));
            if(!closing&&(manual||AutoUpdates)){
                pending=result;
                UpdateState(pending==null?"Установлена последняя версия":"Доступно обновление");
            }
        }catch(Exception ex){if(!closing)UpdateState(ex is InvalidDataException?"Проверка пакета не пройдена":"Не удалось проверить версию");}
        finally{checking=false;}
    }
    void FinishUpdate(){
        updateStop.Cancel();
        if(pending is not {} item||(!installNow&&(!AutoUpdates||launched)))return;
        try{
            using var hold=File.OpenRead(item.File);
            if(Updates.Authentic(item.Info)&&Version.Parse(item.Info.Version)>Updates.Current&&Updates.Matches(item.File,item.Info))
                Process.Start(new ProcessStartInfo(item.File,(installNow?"/restart ":"/update ")+Environment.ProcessId){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(item.File)!});
        }catch(Exception){/* Retry on next launch, preserving the current installation. */}
    }
}
