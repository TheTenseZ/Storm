using System.Security.Cryptography;
using System.Text.Json;

sealed partial class StormWindow {
    EmbeddedLink? link;
    LinkProfile? profile;
    LinkProfile? pendingProfile;
    bool wantLink;
    long retryAt,started;
    readonly System.Windows.Forms.Timer linkTick=new(){Interval=3500};
    void InitLink(){
        linkTick.Tick+=(_,_)=>CheckLink();
        try{
            if(store.Read("link-profile") is {} encrypted){
                var data=LocalSecrets.Open(encrypted);
                try{profile=JsonSerializer.Deserialize<LinkProfile>(data);}
                finally{CryptographicOperations.ZeroMemory(data);}
            }
            if(profile!=null&&store.Read("link-start")=="1"&&!test)StartLink();
            else LinkState();
        }catch{LinkState("Не удалось открыть профиль. Импортируйте его снова.");}
    }
    void LinkState(string error=""){
        if(closing)return;
        var age=Environment.TickCount64-started;
        string state=error!=""?error:profile==null?"Нужен профиль":!wantLink?"Отключено":
          link?.Confirmed==true?"Связь подтверждена":link==null||link.Failed?"Повторное подключение":
          age<15000?"Подключение…":"Нет ответа от сервера WireGuard";
        Post(new{kind="linkState",state,configured=profile!=null,enabled=wantLink,online=link?.Confirmed==true,
            address=profile?.Address??"",endpoint=profile?.Endpoint??"",stamp=link?.Stamp??0,
            preview=pendingProfile==null?null:new{address=pendingProfile.Address,endpoint=pendingProfile.Endpoint}});
    }
    void StopLink(){
        if(setup?.Address==LinkProfile.Mode){StopTransport();}
        wantLink=false;linkTick.Stop();link?.Dispose();link=null;
    }
    void StartLink(){
        if(profile==null)throw new InvalidDataException("Сначала выберите профиль WireGuard.");
        wantLink=true;linkTick.Start();retryAt=0;CheckLink();
    }
    void CheckLink(){
        if(!wantLink||closing||profile==null)return;
        long now=Environment.TickCount64;
        bool busy=Addresses().Contains(profile.Address);
        if(link!=null&&(busy||link.Failed||(!link.Confirmed&&now-started>240000))){
            if(setup?.Address==LinkProfile.Mode){if(busy)StopTransport();else WaitForLink();}
            link.Dispose();link=null;
        }
        if(busy){LinkState("Этот адрес занят в Windows");return;}
        if(link==null&&now>=retryAt){
            retryAt=now+15000;started=now;
            try{
                var active=link=new EmbeddedLink(profile);
                active.Changed=()=>{if(link==active&&!closing){LinkState();if(setup?.Address==LinkProfile.Mode)PollSync();}};
            }catch(Exception ex)when(ex is IOException or System.ComponentModel.Win32Exception or InvalidOperationException){
                LinkState("Модуль STORM.Link недоступен");return;
            }
        }
        LinkState();
    }
    void LinkAction(string action,string id){
        switch(action){
            case "preview":
                pendingProfile=null;
                if(browseMode!="link"||!paths.TryGetValue(id,out var path)||!path.EndsWith(".conf",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Выберите профиль .conf");
                try{
                    var f=new FileInfo(path);
                    if(f.Length>32768||f.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new InvalidDataException();
                    pendingProfile=LinkProfile.Parse(File.ReadAllText(path));
                }catch{throw new InvalidDataException("Нужен профиль WireGuard с одним пиром и доступом к 192.168.60.0/24.");}
                break;
            case "cancel":pendingProfile=null;break;
            case "import":
                if(pendingProfile==null||wantLink)throw new InvalidDataException("Отключитесь перед заменой профиля.");
                var bytes=JsonSerializer.SerializeToUtf8Bytes(pendingProfile);
                try{store.Write("link-profile",LocalSecrets.Seal(bytes));}
                finally{CryptographicOperations.ZeroMemory(bytes);}
                profile=pendingProfile;pendingProfile=null;
                goto case "connect";
            case "connect":
                if(profile==null)throw new InvalidDataException("Выберите профиль WireGuard.");
                store.Write("link-start","1");StartLink();return;
            case "disconnect":
                store.Write("link-start","0");
                if(setup?.Address==LinkProfile.Mode&&mesh!=null){
                    SaveSetup(setup with{Auto=false});StopSync();FriendStatus();SyncState();
                }
                StopLink();break;
        }
        LinkState();
    }
}
