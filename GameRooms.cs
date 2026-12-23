using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;

sealed record RoomMember(string Id,string Name,int Avatar,string Address,int? Ping,string? Path=null);
sealed record RoomInfo(string Id,string Host,string Name,string Game,int Limit,bool Hidden,int Port,int Count,bool Invited,RoomMember[] Members,DirectOffer? Direct=null);
sealed record RoomIntent(string Room,string Code,string Attempt);
sealed record RoomAnswer(RoomInfo? Offer,string Error,string Attempt);
sealed record RoomPeer(string Id,string Name,int Avatar,string Address,int Ping,long Seen);
sealed partial class GameRooms:IDisposable {
    readonly SyncBook book;
    readonly SyncNetwork network;
    readonly Dictionary<string,RoomPeer> paths=[];
    readonly Dictionary<string,RoomInfo> offers=[];
    readonly Dictionary<string,(string Attempt,long Seen)> members=[];
    readonly Dictionary<string,long> attempts=[];
    readonly HashSet<string> invites=[],blocked=[];
    readonly Dictionary<string,CancellationTokenSource> games=[];
    readonly Dictionary<string,string> playerPaths=[];
    RoomInfo? own,joined;
    string code="",target="",ticket="",entry="",wanted="";
    long waitingSince;
    TcpListener? gameSocket;
    string gameAddress="";
    public Action<string>? Changed;
    public GameRooms(SyncNetwork network,SyncBook book){this.network=network;this.book=book;}
    public bool Paused;
    public bool Hosting=>own!=null;
    public bool Joined=>joined!=null;
    public string Code=>code;
    public string Destination=>gameAddress;
    public RoomInfo? Current=>own??joined;
    public bool CanPlay(string peer,string id)=>!Paused&&network.Embedded&&own is {Port:>0}&&own.Id==id&&members.ContainsKey(peer);
    public int Port=>own?.Port??0;
    static long Now=>Environment.TickCount64;
    static string Clean(string value){
        if(string.IsNullOrWhiteSpace(value)||value.Length>24||value.Any(char.IsControl))throw new InvalidDataException("Укажите название длиной до 24 символов.");
        return value.Trim();
    }
    RoomMember Me()=>new(book.Id,book.Self.Name,book.Self.Avatar,network.LocalAddress.ToString(),null);
    RoomInfo Details(RoomInfo room){
        var list=new List<RoomMember>{Me()};
        foreach(var id in members.Keys)if(paths.TryGetValue(id,out var p))list.Add(new(p.Id,p.Name,p.Avatar,p.Address,p.Ping<0?null:p.Ping,p.Ping<0?"Ожидание":playerPaths.GetValueOrDefault(id)));
        return room with{Count=list.Count,Members=list.ToArray()};
    }
    public object View(string note="")=>new{kind="rooms",note,me=book.Id,groupRoute=network.Embedded?"WireGuard":"Прямой IP",route=activePath??(network.Embedded?"WireGuard":"Прямой IP"),
        current=own!=null?Details(own):joined is null?null:joined with{Direct=null},code,pending=target!=""&&joined==null,reconnecting=Paused||target!=""&&paths.GetValueOrDefault(target)?.Ping<0,gameAddress,
        peers=paths.Values.Where(p=>p.Ping>=0&&book.Visible(p.Id)).ToArray(),offers=offers.Values.OrderByDescending(r=>r.Invited).ThenBy(r=>r.Name).ToArray()};
    public void Create(string name,string game,bool hidden,int limit,int port){
        if(Current!=null||target!="")throw new InvalidDataException("Сначала выйдите из текущей комнаты.");
        if(limit is <2 or >16||!GamePorts.Allowed(port))throw new InvalidDataException("Проверьте порт и лимит игроков.");
        own=new(Guid.NewGuid().ToString("N"),book.Id,Clean(name),Clean(game),limit,hidden,port,1,false,[]);
        if(port!=0&&network.Embedded&&book.Direct)StartDirect();
        code=RandomNumberGenerator.GetInt32(100000,1000000).ToString();
        if(port!=0)gameAddress=(network.Embedded?"127.0.0.1":network.LocalAddress.ToString())+":"+port;
        Changed?.Invoke("Комната создана");
    }
    public void Invite(string id){
        if(own==null||!paths.ContainsKey(id)||members.ContainsKey(id))throw new InvalidDataException("Друг сейчас недоступен.");
        blocked.Remove(id);invites.Add(id);Changed?.Invoke("Приглашение подготовлено");
    }
    public void Kick(string id){
        if(own==null||!members.ContainsKey(id))throw new InvalidDataException("Участник уже вышел.");
        blocked.Add(id);Remove(id);Changed?.Invoke("Участник удалён");
    }
    public void Join(string host,string digits=""){
        if(Current!=null||target!=""||!paths.ContainsKey(host))throw new InvalidDataException("Нет связи с владельцем комнаты.");
        if(digits!=""&&(digits.Length!=6||!digits.All(char.IsAsciiDigit)))throw new InvalidDataException("Введите шесть цифр.");
        if(digits==""&&!offers.ContainsKey(host))throw new InvalidDataException("Комната уже недоступна.");
        target=host;ticket=Guid.NewGuid().ToString("N");entry=digits;wanted=digits==""?offers[host].Id:"";
        waitingSince=Now;Changed?.Invoke("Ожидаем ответа владельца");
    }
    public RoomIntent Intent(string peer)=>peer==target?new(wanted,entry,ticket):new("","","");
    public RoomAnswer Respond(PeerCard peer,string address,int ping,RoomIntent request){
        if(!book.Friend(peer.Id))return new(null,"","");
        if(request.Code is not {Length:<=6}||request.Room is not {Length:<=32})throw new InvalidDataException();
        string id=peer.Id;
        paths[id]=new(id,peer.Name,peer.Avatar,address,ping,Now);
        string error="";
        if(request.Attempt==""){
            if(members.ContainsKey(id))Remove(id);
        }else if(request.Attempt is not {Length:32}||own==null||blocked.Contains(id))error="Вход недоступен";
        else if(members.TryGetValue(id,out var existing)&&existing.Attempt==request.Attempt&&request.Room==own.Id){
            members[id]=(request.Attempt,Now);
        }else{
            bool byCode=request.Code is {Length:6};
            if(byCode&&attempts.TryGetValue(id,out long last)&&Now-last<2000)error="Повторите ввод через пару секунд";
            else if(byCode?request.Code!=code:request.Room!=own.Id||own.Hidden&&!invites.Contains(id)){
                if(byCode)attempts[id]=Now;
                error="Неверный код или комната закрыта";
            }else if(!members.ContainsKey(id)&&members.Count+1>=own.Limit)error="В комнате нет мест";
            else{members[id]=(request.Attempt,Now);invites.Remove(id);}
        }
        RoomInfo? ad=null;
        if(own!=null&&!blocked.Contains(id)){
            if(members.ContainsKey(id))ad=Details(own) with{Direct=OfferFor(id)};
            else if(!own.Hidden&&book.Presence!="invisible"||invites.Contains(id))ad=own with{Count=members.Count+1,Invited=invites.Contains(id)};
        }
        return new(ad,error,request.Attempt);
    }
    public void Apply(string peer,RoomAnswer answer){
        if(!paths.ContainsKey(peer))return;
        if(answer.Error is not {Length:<=100})throw new InvalidDataException();
        var ad=answer.Offer;
        if(ad!=null){
            if(ad.Host!=peer||ad.Id is not {Length:32}||ad.Members is not {Length:<=16}||!GamePorts.Allowed(ad.Port)||
               ad.Limit is <2 or >16||ad.Count<1||ad.Count>ad.Limit||ad.Members.Any(m=>m==null||m.Avatar is <0 or >8||m.Name is not {Length:>0 and <=16}||m.Path is not (null or "WireGuard" or "P2P · LAN" or "Radmin VPN" or "Ожидание")||
               !IPAddress.TryParse(m.Address,out _)||m.Id is not {Length:16}))throw new InvalidDataException();
            Clean(ad.Name);Clean(ad.Game);
        }
        bool incoming=ad?.Invited==true&&offers.GetValueOrDefault(peer)?.Invited!=true;
        if(ad==null)offers.Remove(peer);else offers[peer]=ad with{Direct=null};
        string note=incoming?paths[peer].Name+" приглашает в комнату":""; 
        if(target==peer&&ticket==answer.Attempt){
            if(ad==null||!ad.Members.Any(m=>m.Id==book.Id)||wanted!=""&&ad.Id!=wanted){
                Leave(string.IsNullOrEmpty(answer.Error)?"Комната закрыта или вы вышли":answer.Error);return;
            }
            bool first=joined==null;
            joined=ad;entry="";wanted=ad.Id;
            if(first){
                note="Вы вошли в комнату";
                if(ad.Port!=0){
                    if(network.Embedded){
                        try{
                            if(GamePorts.Udp(ad.Port)){
                                StartDatagrams(peer,ad.Id,paths[peer].Address);
                            }else{
                            gameSocket=new TcpListener(IPAddress.Loopback,0);
                            gameSocket.Start(4);
                            gameAddress=gameSocket.LocalEndpoint.ToString()!;
                            _=AcceptGame(gameSocket,peer,ad.Id,paths[peer].Address);
                            }
                        }catch(SocketException){Leave("Не удалось выделить локальный порт игры");return;}
                    }else gameAddress=paths[peer].Address+":"+ad.Port;
                }
            }
        }
        Changed?.Invoke(note);
    }
    async Task AcceptGame(TcpListener listener,string host,string room,string ip){
        try{
            while(gameSocket==listener){
                var client=await listener.AcceptTcpClientAsync();
                if(gameSocket!=listener||games.ContainsKey(host)){client.Dispose();continue;}
                _=JoinGame(client,host,room,ip);
            }
        }catch(Exception e)when(e is SocketException or ObjectDisposedException or InvalidOperationException){}
    }
    async Task JoinGame(TcpClient local,string host,string room,string ip){
        using(local)using(var life=new CancellationTokenSource()){
            games[host]=life;
            try{local.NoDelay=true;await network.ConnectGame(local.GetStream(),host,room,IPAddress.Parse(ip),life.Token);}
            catch(Exception e)when(e is not OutOfMemoryException){if(!life.IsCancellationRequested)Changed?.Invoke("Не удалось подключиться к игре. Проверьте сервер у владельца.");}
            finally{if(games.GetValueOrDefault(host)==life)games.Remove(host);}
        }
    }
    public async Task ServeGame(Stream pipe,string peer,string room,CancellationToken stop,string path="WireGuard"){
        if(!CanPlay(peer,room)||games.ContainsKey(peer))return;
        using var life=CancellationTokenSource.CreateLinkedTokenSource(stop);
        games[peer]=life;playerPaths[peer]=path;Changed?.Invoke("");
        try{
            if(GamePorts.Udp(Port)){
                using var socket=new UdpClient(AddressFamily.InterNetwork);
                socket.Connect(IPAddress.Loopback,Port);
                await RelayDatagrams(socket,pipe,null,null,life.Token);
                return;
            }
            using var local=new TcpClient{NoDelay=true};
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(life.Token);
            timeout.CancelAfter(3000);
            await local.ConnectAsync(IPAddress.Loopback,Port,timeout.Token);
            await Bridge(pipe,local.GetStream(),life.Token);
        }catch(SocketException){Changed?.Invoke("Игровой сервер не отвечает на порту "+Port);}
        finally{if(games.GetValueOrDefault(peer)==life){games.Remove(peer);playerPaths.Remove(peer);Changed?.Invoke("");}}
    }
    public static async Task Bridge(Stream a,Stream b,CancellationToken token){
        using var end=CancellationTokenSource.CreateLinkedTokenSource(token);
        async Task Copy(Stream from,Stream to){
            var buffer=new byte[16384];
            while(true){
                int n=await from.ReadAsync(buffer.AsMemory(),end.Token);
                if(n==0)return;
                await to.WriteAsync(buffer.AsMemory(0,n),end.Token);
            }
        }
        var x=Copy(a,b);var y=Copy(b,a);
        await Task.WhenAny(x,y);end.Cancel();
        try{await Task.WhenAll(x,y);}catch(OperationCanceledException){}
    }
    void Remove(string id){
        members.Remove(id);invites.Remove(id);playerPaths.Remove(id);
        if(games.Remove(id,out var c))c.Cancel();
    }
    public void Expire(){
        bool changed=false;
        foreach(var p in paths.Values.Where(p=>Now-p.Seen>14000).ToArray()){
            offers.Remove(p.Id);
            if(Now-p.Seen<45000&&(members.ContainsKey(p.Id)||target==p.Id&&joined!=null)){
                if(p.Ping>=0){paths[p.Id]=p with{Ping=-1};changed=true;}
                continue;
            }
            paths.Remove(p.Id);Remove(p.Id);changed=true;
        }
        foreach(var id in members.Where(m=>Now-m.Value.Seen>45000).Select(m=>m.Key).ToArray()){Remove(id);changed=true;}
        if(target!=""&&(!paths.ContainsKey(target)||joined==null&&Now-waitingSince>14000)){Leave("Владелец комнаты недоступен");return;}
        if(changed)Changed?.Invoke("");
    }
    public void Leave(string note=""){
        StopDirect();activePath=null;
        own=joined=null;target=ticket=entry=wanted=code=gameAddress="";
        members.Clear();invites.Clear();blocked.Clear();playerPaths.Clear();attempts.Clear();
        datagrams?.Dispose();datagrams=null;
        gameSocket?.Stop();gameSocket=null;
        foreach(var c in games.Values.ToArray())c.Cancel();
        games.Clear();Changed?.Invoke(note);
    }
    public void Dispose(){Changed=null;Leave();}
}
