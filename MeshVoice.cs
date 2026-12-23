using System.Net;
using System.Security.Cryptography;
using System.Threading.Channels;

sealed record TalkSeat(string Id,string Name,int Avatar,string Game,string Token,bool Muted=true);
sealed record TalkInvite(string Code,string Name,int Count,string From,string Host);
sealed record TalkPacket(string Kind,string Id="",byte[]? Data=null,TalkSeat[]? Seats=null,string Name="",bool Muted=true);

// One live connection per guest. The channel owner fans audio out to the other guests.
// Room membership, audio and invitations are ephemeral, never written to the chat log.
sealed class MeshVoice(SyncBook book){
    sealed class Pipe{
        public readonly CancellationTokenSource Stop=new();
        public readonly Channel<TalkPacket> Out=Channel.CreateBounded<TalkPacket>(16);
        public void Send(TalkPacket p){
            if(!Out.Writer.TryWrite(p)&&p.Kind!="pcm")Stop.Cancel();
        }
    }
    readonly Dictionary<string,Pipe> pipes=[];
    readonly Dictionary<string,(IPAddress Ip,long Seen)> routes=[];
    readonly Dictionary<string,TalkInvite> inbox=[];
    readonly HashSet<string> invited=[];
    readonly Dictionary<string,string> ignored=[];
    readonly Dictionary<string,long> attempts=[];
    TalkSeat[] seats=[];
    string code="",name="",host="";
    bool joining;
    public Action<string>? Changed;
    public Action<string,byte[]>? Audio;
    public string Token=>seats.FirstOrDefault(x=>x.Id==book.Id)?.Token??"";
    public string Code=>code;
    public int Count=>seats.Length;
    public object View()=>new{room=Count==0?null:new{code,name,members=seats,host},invites=inbox.Values.ToArray()};
    static TalkSeat Seat(PeerCard c,string game)=>new(c.Id,c.Name,c.Avatar,game,Guid.NewGuid().ToString("N"));
    public void Create(string title){
        if(Count>0||joining||string.IsNullOrWhiteSpace(title)||title.Length>24||title.Any(char.IsControl))
            throw new InvalidDataException("Проверьте название и текущий канал.");
        name=title;host=book.Id;code=RandomNumberGenerator.GetInt32(10000000,100000000).ToString();
        seats=[Seat(book.Self,book.PublicGame)];Changed?.Invoke("");
    }
    public void Invite(string id){
        if(host!=book.Id)throw new InvalidDataException("Приглашения отправляет создатель канала.");
        if(!book.Friend(id)||!routes.ContainsKey(id)||pipes.ContainsKey(id)||Count>=4)
            throw new InvalidDataException("Проверьте свободные места и связь с другом. Нужен ШТОРМ 0.9.1.");
        invited.Add(id);
    }
    public TalkInvite Offer(string id)=>host==book.Id&&invited.Contains(id)&&book.Friend(id)
        ?new(code,name,Count,book.Self.Name,book.Id):new("","",0,"","");
    public void Decline(string digits){
        foreach(var x in inbox.Values.Where(x=>x.Code==digits).ToArray()){inbox.Remove(x.Host);ignored[x.Host]=digits;}
        Changed?.Invoke("");
    }
    public void Seen(PeerCard peer,string address,TalkInvite ad){
        if(!book.Friend(peer.Id))return;
        routes[peer.Id]=(IPAddress.Parse(address),Environment.TickCount64);
        if(ad.Code==""){
            ignored.Remove(peer.Id);
            if(inbox.Remove(peer.Id))Changed?.Invoke("");
        }else if(ad.Code is {Length:8}&&ad.Code.All(char.IsAsciiDigit)&&ad.Name is {Length:>0 and <=24}
            &&ad.Count is >=1 and <=4&&ignored.GetValueOrDefault(peer.Id)!=ad.Code&&host!=peer.Id){
            var valid=ad with{Host=peer.Id,From=peer.Name};
            if(inbox.GetValueOrDefault(peer.Id)!=valid){inbox[peer.Id]=valid;Changed?.Invoke("");}
        }
    }
    public void Tick(){
        foreach(var id in routes.Keys.ToArray())if(Environment.TickCount64-routes[id].Seen>15000){
            routes.Remove(id);invited.Remove(id);
            if(inbox.Remove(id))Changed?.Invoke("");
        }
        if(Count>0&&seats.FirstOrDefault(s=>s.Id==book.Id) is {} me&&me.Game!=book.PublicGame){
            if(host==book.Id){seats[0]=me with{Game=book.PublicGame};Roster();}
            else if(pipes.TryGetValue(host,out var p))p.Send(new("game",Name:book.PublicGame));
        }
    }
    public void Reset(){
        routes.Clear();inbox.Clear();invited.Clear();ignored.Clear();attempts.Clear();
        Leave();
    }
    public void Leave(string note=""){
        var old=pipes.Values.ToArray();pipes.Clear();seats=[];name=host=code="";invited.Clear();
        foreach(var p in old)p.Stop.Cancel();
        Changed?.Invoke(note);
    }
    void Roster(){
        foreach(var p in pipes.Values)p.Send(new("roster",Seats:seats,Name:name));
        Changed?.Invoke("");
    }
    public void Mic(bool on){
        if(Count==0)return;
        if(host==book.Id){seats[0]=seats[0] with{Muted=!on};Roster();}
        else if(pipes.TryGetValue(host,out var p))p.Send(new("mic",Muted:!on));
    }
    public void SendAudio(byte[] bytes){
        if(Count==0||bytes.Length!=1280)return;
        foreach(var p in pipes.Values)p.Send(new("pcm",book.Id,bytes));
    }
    public async Task Join(SyncNetwork net,string id,string digits){
        if(Count!=0||joining||digits.Length!=8||!digits.All(char.IsAsciiDigit)||!routes.TryGetValue(id,out var route)||!book.Friend(id))
            throw new InvalidDataException("Выберите друга на связи и проверьте код.");
        joining=true;
        try{await net.JoinVoice(route.Ip,id,digits);}
        finally{joining=false;}
    }
    public async Task Run(PeerCard peer,string game,string digits,bool guest,Func<TalkPacket,Task> write,Func<Task<TalkPacket>> read,CancellationToken stop){
        string id=peer.Id;
        if(guest){
            if(Count!=0)throw new InvalidDataException();
            await write(new("join",Name:digits));
        }else{
            var hello=await read().WaitAsync(TimeSpan.FromSeconds(6),stop);
            if(hello.Kind!="join"||host!=book.Id||pipes.ContainsKey(id)||Count>=4||
                attempts.TryGetValue(id,out long last)&&Environment.TickCount64-last<2000)throw new InvalidDataException();
            if(hello.Name!=code){attempts[id]=Environment.TickCount64;throw new InvalidDataException();}
        }
        var pipe=new Pipe();
        pipes.Add(id,pipe);
        using var life=CancellationTokenSource.CreateLinkedTokenSource(stop,pipe.Stop.Token);
        var ct=life.Token;
        if(!guest){
            invited.Remove(id);
            seats=[..seats,Seat(peer,game)];
            Roster();
        }
        async Task Pump(){
            try{
                while(!ct.IsCancellationRequested){
                    using var wait=CancellationTokenSource.CreateLinkedTokenSource(ct);
                    wait.CancelAfter(2500);
                    TalkPacket next;
                    try{next=await pipe.Out.Reader.ReadAsync(wait.Token);}
                    catch(OperationCanceledException)when(!ct.IsCancellationRequested){next=new("ping");}
                    await write(next);
                }
            }catch(Exception e)when(e is not OutOfMemoryException){life.Cancel();}
        }
        var sender=Pump();
        try{
            long window=Environment.TickCount64;int rate=0;
            while(!ct.IsCancellationRequested){
                var msg=await read().WaitAsync(TimeSpan.FromSeconds(10),ct);
                ct.ThrowIfCancellationRequested();
                if(Environment.TickCount64-window>=1000){window=Environment.TickCount64;rate=0;}
                if(++rate>150)throw new InvalidDataException();
                if(guest&&Count==0&&msg.Kind!="roster")throw new InvalidDataException();
                if(msg.Kind=="ping")continue;
                if(guest&&msg.Kind=="roster"){
                    if(msg.Seats is not {Length:>=2 and <=4} list||list[0].Id!=id||!list.Any(s=>s.Id==book.Id)
                       ||list.Select(s=>s.Id).Distinct().Count()!=list.Length||msg.Name is not {Length:>0 and <=24}
                       ||list.Any(s=>s.Id is not {Length:>0 and <=32}||!s.Id.All(char.IsAsciiDigit)||s.Token is not {Length:32}
                           ||s.Name is not {Length:>0 and <=32}||s.Game is not {Length:<=256}||s.Avatar is <0 or >8))throw new InvalidDataException();
                    host=id;code=digits;name=msg.Name;seats=list;inbox.Remove(id);Changed?.Invoke("");
                }else if(!guest&&msg.Kind is "mic" or "game"){
                    seats=seats.Select(s=>s.Id!=id?s:msg.Kind=="mic"?s with{Muted=msg.Muted}:s with{Game=msg.Name is {Length:<=256}?msg.Name:""}).ToArray();
                    Roster();
                }else if(msg.Kind=="pcm"&&msg.Data is {Length:1280} data){
                    string from=guest?msg.Id:id;
                    if(!seats.Any(s=>s.Id==from&&!s.Muted)||from==book.Id)continue;
                    Audio?.Invoke(from,data);
                    if(!guest)foreach(var (to,p) in pipes)if(to!=id)p.Send(new("pcm",id,data));
                }else throw new InvalidDataException();
            }
        }catch(Exception e)when(guest&&Count>0&&e is IOException or TimeoutException or OperationCanceledException){
            // The owner closed the channel or the upstream audio stream stopped.
        }finally{
            life.Cancel();
            if(pipes.GetValueOrDefault(id)==pipe){
                pipes.Remove(id);
                if(guest)Leave(Count==0?"Проверьте код и наличие мест в канале.":"Канал закрыт или связь потеряна.");
                else{seats=seats.Where(s=>s.Id!=id).ToArray();Roster();}
            }
            await sender;
            pipe.Stop.Dispose();
        }
    }
}
