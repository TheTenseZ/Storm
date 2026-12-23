using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;

sealed record SocialCommand(string Kind,string Target="",string Value="",int Avatar=0,string Key="",string Code="",byte[]? Thumbnail=null,IdentityProof? Proof=null);
sealed record Letter(string Id,string From,string To,string Text,DateTimeOffset Sent,string Game="",string Answer="",string? Art=null);
sealed class Player {
    public string Name{get;set;}="";
    public int Avatar{get;set;}
    public string DeviceHash{get;set;}="";
    public byte[]? IdentityKey{get;set;}
    [System.Text.Json.Serialization.JsonIgnore]
    public string? StormId=>IdentityKey==null?null:StormIdentity.Number(IdentityKey);
    public HashSet<string> Friends{get;set;}=[];
    public HashSet<string> Requests{get;set;}=[];
    public HashSet<string> Stars{get;set;}=[];
}
sealed class Roster {
    public Dictionary<string,Player> Players{get;set;}=[];
    public List<Letter> History{get;set;}=[];
    public Dictionary<string,byte[]> Covers{get;set;}=[];
}
sealed partial class SocialState : IDisposable {
    readonly Store db;
    Roster data;
    readonly Dictionary<string,string> online=[];
    readonly Dictionary<string,string> playing=[];
    readonly Dictionary<string,Queue<long>> limits=[];
    public readonly SemaphoreSlim Gate=new(1,1);
    public readonly string Code=RandomNumberGenerator.GetInt32(10000000,100000000).ToString();
    readonly string fingerprint;
    readonly Dictionary<string,string> challenges=[];
    public SocialState(string dir,string fingerprint){
        this.fingerprint=fingerprint;
        db=new Store(dir);
        data=JsonSerializer.Deserialize<Roster>(db.Read("roster")??"{}")??new();
    }
    public void Dispose()=>db.Dispose();
    public IEnumerable<KeyValuePair<string,string>> Connections=>online;
    public bool Leave(string connection){
        challenges.Remove(connection);
        limits.Remove(connection);
        if(!online.Remove(connection,out var id))return false;
        ExitVoice(id);playing.Remove(id);return true;
    }
    static string Clean(string? value,int length){
        string v=(value??"").Trim();
        if(v.Length==0||v.Length>length||v.Any(char.IsControl))throw new HubException("Проверьте длину и символы.");
        return v;
    }
    public object View(string id,string note){
        var me=data.Players[id];
        object Info(string other){
            var p=data.Players[other];
            bool friend=me.Friends.Contains(other);
            return new{id=other,stormId=p.StormId,name=p.Name,avatar=p.Avatar,online=friend&&online.ContainsValue(other),
                game=friend?playing.GetValueOrDefault(other,""):"",star=me.Stars.Contains(other)};
        }
        var messages=data.History.Where(m=>(m.From==id&&me.Friends.Contains(m.To))||(m.To==id&&me.Friends.Contains(m.From))).ToArray();
        // Only include images referenced by this user's conversations, once per cover.
        var covers=messages.Reverse().Select(m=>m.Art).OfType<string>().Distinct()
            .Where(data.Covers.ContainsKey).Take(64).ToDictionary(key=>key,key=>data.Covers[key]);
        return new{kind="social",id,stormId=me.StormId,note,voice=VoiceView(id),covers,friends=me.Friends.Select(Info).ToArray(),
            incoming=me.Requests.Select(Info).ToArray(),outgoing=data.Players.Where(x=>x.Value.Requests.Contains(id)).Select(x=>Info(x.Key)).ToArray(),messages};
    }
    void Throttle(string connection){
        long now=Environment.TickCount64;
        if(!limits.TryGetValue(connection,out var times))limits[connection]=times=new();
        while(times.TryPeek(out long stamp)&&stamp<now-10000)times.Dequeue();
        if(times.Count>=25)throw new HubException("Слишком много действий. Подождите несколько секунд.");
        times.Enqueue(now);
    }
    public string Challenge(string connection){
        Throttle(connection);
        if(online.ContainsKey(connection))throw new HubException("Профиль уже подключён.");
        return challenges[connection]=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    }
    public string Apply(string connection,SocialCommand cmd){
        Throttle(connection);
        bool login=cmd.Kind=="login";
        var id=online.GetValueOrDefault(connection,"");
        string note="";
        if(login){
            if(id!=""||cmd.Code!=Code||cmd.Key is not {Length:64}||!cmd.Key.All(char.IsAsciiHexDigit))throw new HubException("Проверьте код подключения.");
            string name=Clean(cmd.Value,16);
            var hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(cmd.Key)));
            id=data.Players.FirstOrDefault(e=>e.Value.DeviceHash==hash).Key??"";
            if(cmd.Proof is { } proof){
                if(!challenges.Remove(connection,out var nonce)||!StormIdentity.Verify(nonce,fingerprint,cmd))
                    throw new HubException("Не удалось подтвердить STORM ID.");
                var number=StormIdentity.Number(proof.PublicKey);
                var known=data.Players.FirstOrDefault(p=>p.Value.StormId==number);
                if(known.Key!=null){
                    if(!known.Value.IdentityKey!.SequenceEqual(proof.PublicKey)||(id!=""&&id!=known.Key))
                        throw new HubException("Конфликт профилей. Проверьте данные учётной записи.");
                    id=known.Key;
                }
            }
            if(id!=""&&data.Players[id].IdentityKey is {} bound &&
                (cmd.Proof==null||!bound.SequenceEqual(cmd.Proof.PublicKey)))
                throw new HubException("Для входа нужен исходный профиль STORM ID и ШТОРМ версии 0.5 или новее.");
            if(id==""){
                if(data.Players.Count>=48)throw new HubException("На этом сервере нет свободных мест.");
                do{id=RandomNumberGenerator.GetInt32(10000000,100000000).ToString();}while(data.Players.ContainsKey(id));
                data.Players[id]=new Player{DeviceHash=hash};
            }
            if(online.ContainsValue(id))throw new HubException("Этот профиль уже подключён.");
            // Keep the existing server-local primary key, friend relations and message references.
            if(cmd.Proof!=null)data.Players[id].IdentityKey=cmd.Proof.PublicKey;
            online[connection]=id;
            note="Подключено к серверу друзей";
        }
        if(id=="")throw new HubException("Сначала подключитесь.");
        var me=data.Players[id];
        string target=cmd.Target??"";
        if(cmd.Kind=="request"&&StormIdentity.IsHandle(target)){
            var matches=data.Players.Where(p=>p.Value.StormId is string number&&
                string.Equals(StormIdentity.Handle(p.Value.Name,number),target,StringComparison.OrdinalIgnoreCase))
                .Select(p=>p.Key).Take(2).ToArray();
            if(matches.Length==0)throw new HubException("Игрок не найден. Проверьте ник и четыре цифры. Друг должен хотя бы раз войти на этот сервер.");
            if(matches.Length>1)throw new HubException("Найдено два одинаковых имени с этим ID. Используйте восьмизначный код друга на сервере.");
            target=matches[0];
        }else if(cmd.Kind=="request"&&target.Length==16)
            target=data.Players.FirstOrDefault(p=>p.Value.StormId==target).Key??throw new HubException("STORM ID не найден. Другу нужно хотя бы раз войти на этот сервер.");
        bool friend=me.Friends.Contains(target);
        var other=data.Players.GetValueOrDefault(target);
        switch(cmd.Kind){
            case "login":case "profile":
                me.Name=Clean(cmd.Value,16);me.Avatar=Math.Clamp(cmd.Avatar,0,8);break;
            case "game":
                playing[id]=string.IsNullOrEmpty(cmd.Value)?"":Clean(cmd.Value,256);return "";
            case "request":
                if(other==null||target==id||friend)throw new HubException("Проверьте код друга. Нельзя добавить себя или добавить друга дважды.");
                if(me.Requests.Contains(target))throw new HubException("Есть встречная заявка. Откройте «Заявки».");
                if(!other.Requests.Add(id))throw new HubException("Заявка уже отправлена.");
                note="Заявка отправлена";break;
            case "accept":case "decline":
                if(other==null||!me.Requests.Remove(target))throw new HubException("Заявка недоступна.");
                if(cmd.Kind=="accept"){me.Friends.Add(target);other.Friends.Add(id);note="Друг добавлен";}
                else note="Заявка отклонена";
                break;
            case "cancel":
                if(other==null||!other.Requests.Remove(id))throw new HubException("Заявка недоступна.");
                note="Заявка отменена";break;
            case "star" when friend:
                if(!me.Stars.Add(target))me.Stars.Remove(target);break;
            case "message" when friend:case "invite" when friend:
                string value=Clean(cmd.Value,cmd.Kind=="message"?400:256);
                bool invite=cmd.Kind=="invite";
                string? art=null;
                if(invite&&InviteCover.Valid(cmd.Thumbnail)){
                    art=Convert.ToHexString(SHA256.HashData(cmd.Thumbnail!));
                    data.Covers[art]=cmd.Thumbnail!;
                }
                data.History.Add(new(Guid.NewGuid().ToString("N"),id,target,invite?"Приглашение в игру":value,DateTimeOffset.UtcNow,invite?value:"",Art:art));
                var old=data.History.Where(m=>m.From==id&&m.To==target||m.From==target&&m.To==id).SkipLast(100).ToHashSet();
                if(old.Count>0)data.History.RemoveAll(old.Contains);
                if(old.Count>0||data.Covers.Count>512){
                    var keep=data.History.AsEnumerable().Reverse().Select(m=>m.Art).OfType<string>().Distinct().Take(512).ToHashSet();
                    foreach(var key in data.Covers.Keys.Where(k=>!keep.Contains(k)).ToArray())data.Covers.Remove(key);
                }
                if(invite)note="Приглашение отправлено";
                break;
            case "yes" when friend:case "no" when friend:
                int i=data.History.FindIndex(m=>m.To==id&&m.From==target&&m.Game!=""&&m.Id==cmd.Value&&m.Answer=="");
                if(i<0)throw new HubException("Приглашение недоступно.");
                data.History[i]=data.History[i] with{Answer=cmd.Kind};break;
            default:throw new HubException("Действие доступно только друзьям.");
        }
        try{db.Write("roster",JsonSerializer.Serialize(data));}
        catch{
            data=JsonSerializer.Deserialize<Roster>(db.Read("roster")??"{}")??new();
            if(login)Leave(connection);
            throw new HubException("Сервер не сохранил изменения.");
        }
        return note;
    }
}
sealed class FriendsHub(SocialState state):Hub {
    async Task Update(string note){
        await Task.WhenAll(state.Connections.Select(c=>Clients.Client(c.Key).SendAsync("Snapshot",state.View(c.Value,c.Key==Context.ConnectionId?note:""))));
    }
    public async Task Act(SocialCommand cmd){
        await state.Gate.WaitAsync();
        try{
            if(cmd.Kind=="identityHello"){
                await Clients.Caller.SendAsync("IdentityChallenge",state.Challenge(Context.ConnectionId));
                return;
            }
            if(cmd.Kind?.StartsWith("voice",StringComparison.Ordinal)==true){
                var result=state.Voice(Context.ConnectionId,cmd);
                if(result.destination!=null)await Clients.Client(result.destination).SendAsync("Voice",result.signal);
                else await Update(result.note);
                return;
            }
            string note=state.Apply(Context.ConnectionId,cmd);
            await Update(note);
        }catch(HubException e){await Clients.Caller.SendAsync("Problem",e.Message);}
        finally{state.Gate.Release();}
    }
    public override async Task OnDisconnectedAsync(Exception? error){
        await state.Gate.WaitAsync();
        try{if(state.Leave(Context.ConnectionId))await Update("");}
        finally{state.Gate.Release();}
    }
}
sealed class FriendsHost : IAsyncDisposable {
    public const int Port=42871;
    readonly WebApplication app;
    readonly X509Certificate2 certificate;
    readonly SocialState state;
    public string Code=>state.Code;
    public string Fingerprint=>certificate.GetCertHashString(HashAlgorithmName.SHA256);
    public string Address{get;}
    static X509Certificate2 LoadCertificate(string path){
        Directory.CreateDirectory(path);
        string file=Path.Combine(path,"host.bin");
        if(!File.Exists(file)){
            using var rsa=RSA.Create(2048);
            var req=new CertificateRequest("CN=STORM Friends",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
            using var cert=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5),DateTimeOffset.UtcNow.AddYears(3));
            File.WriteAllBytes(file,ProtectedData.Protect(cert.Export(X509ContentType.Pfx),null,DataProtectionScope.CurrentUser));
        }
        var pfx=ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
        try{return X509CertificateLoader.LoadPkcs12(pfx,null,X509KeyStorageFlags.UserKeySet);}
        finally{CryptographicOperations.ZeroMemory(pfx);}
    }
    public FriendsHost(string path,IPAddress address,int port=Port,X509Certificate2? testCert=null){
        Address=address.ToString();
        Directory.CreateDirectory(path);
        certificate=testCert??LoadCertificate(path);
        var builder=WebApplication.CreateSlimBuilder(new WebApplicationOptions{Args=[],ContentRootPath=path});
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k=>{
            k.Limits.MaxConcurrentConnections=64;
#if LOCAL_TEST
            if(!IPAddress.IsLoopback(address))throw new InvalidOperationException();
            k.Listen(IPAddress.Loopback,port);
#else
            k.Listen(IPAddress.Loopback,port,l=>l.UseHttps(certificate));
            if(!IPAddress.IsLoopback(address))k.Listen(address,port,l=>l.UseHttps(certificate));
#endif
        });
        state=new(path,Fingerprint);
        builder.Services.AddSingleton(state);
        builder.Services.AddSignalR(o=>{o.MaximumReceiveMessageSize=32768;o.ClientTimeoutInterval=TimeSpan.FromSeconds(32);o.KeepAliveInterval=TimeSpan.FromSeconds(9);});
        app=builder.Build();
        app.MapHub<FriendsHub>("/friends",o=>o.Transports=Microsoft.AspNetCore.Http.Connections.HttpTransportType.WebSockets);
    }
    public Task Start()=>app.StartAsync();
    public async ValueTask DisposeAsync(){
        using var cts=new CancellationTokenSource(2500);
        try{await app.StopAsync(cts.Token);}catch(OperationCanceledException){}
        await app.DisposeAsync();state.Dispose();certificate.Dispose();
    }
}
