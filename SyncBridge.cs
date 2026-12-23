using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

sealed record MeshSetup(string Key,string Address,string[] Peers,bool Auto){
    // Obsolete non-IP modes must never fall back to an arbitrary LAN adapter.
    public MeshSetup Upgrade(bool linkEnabled){
        if(Address==LinkProfile.Mode||IPAddress.TryParse(Address,out _))return this;
        return this with{Address=LinkProfile.Mode,Auto=Auto&&linkEnabled};
    }
}
sealed partial class StormWindow {
    MeshSetup? setup;
    SyncBook? mesh;
    SyncNetwork? transport;
    readonly System.Windows.Forms.Timer pulse=new(){Interval=3500};
    string syncProblem="";
    bool initializedSync;
    void SaveSetup(MeshSetup next){
        store.Write("sync-setup-v1",LocalSecrets.Seal(JsonSerializer.SerializeToUtf8Bytes(next)));
        setup=next;
    }
    void InitSync(){
        if(initializedSync)return;
        initializedSync=true;
        pulse.Tick+=(_,_)=>PollSync();
        try{
            if(store.Read("sync-setup-v1") is {} raw)
                setup=JsonSerializer.Deserialize<MeshSetup>(LocalSecrets.Open(raw));
            if(setup!=null&&setup.Upgrade(wantLink) is {} next&&next!=setup)SaveSetup(next);
            if(setup?.Auto==true&&identity!=null&&!test){
                using var prefs=JsonDocument.Parse(store.Read("prefs")??"{}");
                var v=prefs.RootElement;
                StartSync(setup,v.TryGetProperty("profile",out var p)?p.GetString()??"Phantom":guest?"Гость":"Phantom",
                    v.TryGetProperty("avatar",out var a)?a.GetInt32():guest?1:5);
            }
        }catch{StopSync();syncProblem="Не удалось открыть группу. Проверьте профиль Windows.";}
        SyncState();
    }
    static Dictionary<string,string> NetworkNames(){
        var names=new Dictionary<string,string>();
        try{
            foreach(var card in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()){
                if(card.OperationalStatus!=System.Net.NetworkInformation.OperationalStatus.Up)continue;
                foreach(var address in card.GetIPProperties().UnicastAddresses)
                    if(IsPrivate(address.Address)&&!IPAddress.IsLoopback(address.Address))
                        names[address.Address.ToString()]=card.Name;
            }
        }catch(System.Net.NetworkInformation.NetworkInformationException){}
        return names;
    }
    void SyncState(){
        Post(new{kind="syncState",configured=setup!=null,active=mesh!=null,listening=transport!=null&&interruptedAt==0,
            address=setup?.Address??"",peers=setup?.Peers??[],known=mesh?.Count??0,online=mesh?.Active??0,
            addresses=Addresses(),labels=NetworkNames(),problem=syncProblem});
    }
    void StartSync(MeshSetup next,string name,int avatar){
        if(identity==null||host!=null||social!=null||mesh!=null)throw new InvalidDataException("Проверьте STORM ID и отключитесь от текущего сервера.");
        var book=new SyncBook(store,identity,Convert.FromHexString(next.Key),name,avatar){Game=nowPlaying};
        try{SaveSetup(next);}catch{book.Dispose();throw;}
        mesh=book;
        using(var prefs=JsonDocument.Parse(store.Read("prefs")??"{}"))ApplySocialOptions(prefs.RootElement);
        book.Voice.Changed=note=>{
            if(mesh!=book||closing)return;
            if(voiceToken!=book.Voice.Token){voiceToken=book.Voice.Token;micPermitUntil=0;}
            Post(book.View(note));
        };
        book.Voice.Audio=(id,data)=>{if(mesh==book&&!closing)Post(new{kind="pcm",id,data,token=voiceToken});};
        book.Changed=note=>{if(mesh==book&&!closing){Post(book.View(note));SyncState();}};
        syncProblem="";pulse.Start();PollSync();FriendStatus();Post(book.View());
    }
    void StopSync(){
        pulse.Stop();StopTransport();
        if(mesh!=null){voiceToken="";micPermitUntil=0;}
        mesh?.Dispose();mesh=null;syncProblem="";
    }
    void PollSync(){
        if(setup==null||mesh==null||closing)return;
        mesh.Expire();mesh.Voice.Tick();transport?.Rooms.Expire();
        if(setup.Address==LinkProfile.Mode){
            if(link==null||!link.Ready||!link.Confirmed){
                WaitForLink();
                const string wait="Ждём подтверждения от сервера WireGuard. Сообщения сохранены на ПК.";
                if(syncProblem!=wait){syncProblem=wait;SyncState();}
                return;
            }
            if(transport==null){
                transport=new SyncNetwork(mesh,Convert.FromHexString(setup.Key),link);
                ListenForRooms(transport);
                syncProblem="";SyncState();
            }
            if(interruptedAt!=0){
                transport.Reattach(link);
                interruptedAt=0;transport.Rooms.Paused=false;syncProblem="";
                Post(transport.Rooms.View("Связь с WireGuard восстановлена"));SyncState();
            }
            foreach(var peer in setup.Peers)
                if(peer!=link.Address&&WireGuardTools.InPool(IPAddress.Parse(peer)))_=TryExchange(transport,peer);
            return;
        }
        string selected=setup.Address;
        if(transport!=null&&transport.LocalAddress.ToString()!=selected){
            StopTransport();
        }
        if(string.IsNullOrEmpty(selected)||!Addresses().Contains(selected)){
            StopTransport();
            const string reason="Нет выбранного адаптера. Сообщения сохраняются на ПК.";
            if(syncProblem!=reason){
                syncProblem=reason;SyncState();
            }
            return;
        }
        if(transport==null){
            try{
                transport=new SyncNetwork(mesh,Convert.FromHexString(setup.Key),IPAddress.Parse(selected));
                ListenForRooms(transport);
                transport.Problem=message=>{if(!closing&&syncProblem!=message){syncProblem=message;SyncState();}};
                syncProblem="";SyncState();
            }catch(System.Net.Sockets.SocketException){
                syncProblem="Не удалось открыть порт TCP 42872. Проверьте адрес и другие запуски ШТОРМ.";SyncState();return;
            }
        }
        transport.Announce();
        foreach(string addr in setup.Peers)if(addr!=selected)_=TryExchange(transport,addr);
    }
    async Task TryExchange(SyncNetwork channel,string address){
        if(await channel.Contact(new IPEndPoint(IPAddress.Parse(address),SyncNetwork.Port))&&transport==channel&&syncProblem!=""){
            syncProblem="";SyncState();
        }
    }
    void SyncAction(JsonElement msg){
        string Arg(string k)=>msg.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
        var action=Arg("action");var value=Arg("value").Trim();
        string address=Arg("address");
        if(address==LinkProfile.Mode&&action is "join" or "create" or "resume" or "interface"){
            if(profile==null||!wantLink)throw new InvalidDataException("Подключите встроенный профиль STORM LINK.");
        }
        switch(action){
            case "status":SyncState();return;
            case "create":case "join":case "resume":{
                if(address!=LinkProfile.Mode&&!Addresses().Contains(address))throw new InvalidDataException("Выберите доступный адаптер.");
                if(action=="resume"&&setup==null)throw new InvalidDataException("Сначала создайте группу.");
                var key=action=="create"?Convert.ToHexString(RandomNumberGenerator.GetBytes(16)):action=="resume"?setup!.Key:value.ToUpperInvariant();
                if(key.Length!=32||!key.All(char.IsAsciiHexDigit))throw new InvalidDataException("Нужен ключ группы из 32 символов.");
                var peers=setup?.Key==key?setup.Peers:[];
                StartSync(new(key,address,peers,true),Arg("name"),msg.GetProperty("avatar").GetInt32());
                break;
            }
            case "paste":{
                string key=Clipboard.GetText().Trim();
                if(key.Length!=32||!key.All(char.IsAsciiHexDigit))throw new InvalidDataException("Скопируйте ключ группы целиком.");
                Post(new{kind="syncPasted",value=key});return;
            }
            case "pause":
                if(setup!=null)SaveSetup(setup with{Auto=false});
                StopSync();FriendStatus();break;
            case "copy" when setup!=null:
                Clipboard.SetText(setup.Key);
                Post(new{kind="syncNote",text="Ключ скопирован. Передавайте его только участникам группы."});break;
            case "add" when setup!=null:
                if(!IPAddress.TryParse(value,out var ip)||ip.ToString()!=value||!IsPrivate(ip)||IPAddress.IsLoopback(ip)||Addresses().Contains(value))
                    throw new InvalidDataException("Укажите частный IPv4 другого ПК.");
                if(setup.Address==LinkProfile.Mode&&(!WireGuardTools.InPool(ip)||profile?.Address==value))
                    throw new InvalidDataException("Для STORM LINK укажите адрес друга из сети 192.168.60.0/24.");
                if(setup.Peers.Length>=16)throw new InvalidDataException("Можно указать до 16 адресов.");
                SaveSetup(setup with{Peers=setup.Peers.Append(value).Distinct().ToArray()});
                PollSync();break;
            case "remove" when setup!=null:
                SaveSetup(setup with{Peers=setup.Peers.Where(s=>s!=value).ToArray()});break;
            case "interface" when setup!=null:
                if(address!=LinkProfile.Mode&&!Addresses().Contains(address))throw new InvalidDataException("Адаптер недоступен.");
                SaveSetup(setup with{Address=address});
                StopTransport();PollSync();break;
        }
        SyncState();
    }
}
