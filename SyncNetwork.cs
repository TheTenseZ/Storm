using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

sealed record PeerHello(PeerCard Card,string Game,byte[] Signature,string Digest,bool Rooms=false,string Play="",bool Party=false,bool Speaking=false,string Presence="online");

// All calls run on the launcher's synchronization context. Discovery is opt-in on the selected direct interface.
sealed partial class SyncNetwork:IDisposable {
    public const int Port=42872;
    readonly SyncBook book;
    readonly byte[] key;
    readonly TcpListener? listener;
    EmbeddedLink? link;
    readonly CancellationTokenSource stop=new();
    readonly HashSet<IPEndPoint> dialing=[];
    int connections;
    public Action<string>? Problem;
    public bool Embedded=>link!=null;
    public GameRooms Rooms{get;}
    public IPAddress LocalAddress=>link!=null?IPAddress.Parse(link.Address):((IPEndPoint)listener!.LocalEndpoint).Address;
    public int LocalPort=>link!=null?Port:((IPEndPoint)listener!.LocalEndpoint).Port;
    public SyncNetwork(SyncBook book,byte[] key,IPAddress ip,int port=Port){
        if(key.Length!=16)throw new InvalidDataException();
        this.book=book;this.key=key;Rooms=new(this,book);
        listener=new(ip,port);listener.Start(10);
        _=Serve();
    }
    public SyncNetwork(SyncBook book,byte[] key,EmbeddedLink link){
        this.book=book;this.key=key;Rooms=new(this,book);Reattach(link);
    }
    public void Reattach(EmbeddedLink next){
        if(ReferenceEquals(link,next))return;
        if(listener!=null||!next.Confirmed||stop.IsCancellationRequested||link!=null&&next.Address!=link.Address)throw new InvalidOperationException();
        if(link!=null)link.Incoming=null;
        link=next;
        link.Incoming=(stream,ip)=>{if(connections>=28||stop.IsCancellationRequested)stream.Dispose();else _=Receive(stream,ip);};
    }
    public void Dispose(){stop.Cancel();beacon?.Dispose();Rooms.Dispose();book.Voice.Reset();listener?.Stop();if(link!=null)link.Incoming=null;}
    async Task Serve(){
        while(!stop.IsCancellationRequested){
            try{
                var tcp=await listener!.AcceptTcpClientAsync(stop.Token);
                if(connections>=28){tcp.Dispose();continue;}
                tcp.NoDelay=true;_=Receive(tcp.GetStream(),((IPEndPoint)tcp.Client.RemoteEndPoint!).Address.ToString());
            }catch(Exception e)when(e is OperationCanceledException or SocketException or ObjectDisposedException){
                if(!stop.IsCancellationRequested)Problem?.Invoke("Нет доступа к сетевому интерфейсу. Повторите подключение.");
                break;
            }
        }
    }
    async Task Receive(Stream tcp,string ip){
        connections++;
        using(tcp)try{await Exchange(tcp,false,ip);}catch(Exception e)when(e is not OutOfMemoryException){
            if(e is IOException and not EndOfStreamException&&!stop.IsCancellationRequested)Problem?.Invoke("Обмен прерван. Повторим автоматически.");
        }finally{connections--;}
    }
    public async Task<bool> Contact(IPEndPoint peer){
        if(stop.IsCancellationRequested||link!=null&&!WireGuardTools.InPool(peer.Address)||!dialing.Add(peer))return false;
        try{
            using var tcp=link==null?new TcpClient(new IPEndPoint(LocalAddress,0)):null;
            using var limit=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            limit.CancelAfter(3200);
            if(link!=null){
                using var stream=await link.Dial(peer.Address,limit.Token);
                await Exchange(stream,true,peer.Address.ToString());
            }else{
                await tcp!.ConnectAsync(peer.Address,peer.Port,limit.Token);
                tcp.NoDelay=true;
                await Exchange(tcp.GetStream(),true,peer.Address.ToString());
            }
            return true;
        }catch(Exception e)when(e is not OutOfMemoryException){
            if(!stop.IsCancellationRequested&&e is CryptographicException or InvalidDataException or EndOfStreamException)
                Problem?.Invoke("Обмен не подтверждён. Сверьте ключ группы и версии ШТОРМ.");
            return false;
        }finally{dialing.Remove(peer);}
    }
    public async Task ConnectGame(Stream local,string host,string room,IPAddress address,CancellationToken life)
        =>await ConnectGame(pipe=>GameRooms.Bridge(pipe,local,life),host,room,address,life);
    public async Task ConnectGame(Func<Stream,Task> local,string host,string room,IPAddress address,CancellationToken life){
        if(link==null||!WireGuardTools.InPool(address))throw new IOException();
        if(await Rooms.TryDirect(local,host,room,life))return;
        using var connecting=CancellationTokenSource.CreateLinkedTokenSource(stop.Token,life);
        connecting.CancelAfter(6000);
        using var stream=await link.Dial(address,connecting.Token);
        await Exchange(stream,true,address.ToString(),room,host,local,life);
    }
    public async Task JoinVoice(IPAddress address,string host,string digits){
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        timeout.CancelAfter(5500);
        if(link!=null){
            if(!WireGuardTools.InPool(address))throw new InvalidDataException();
            using var stream=await link.Dial(address,timeout.Token);
            await Exchange(stream,true,address.ToString(),host:host,voice:digits);
        }else{
            using var socket=new TcpClient(new IPEndPoint(LocalAddress,0)){NoDelay=true};
            await socket.ConnectAsync(address,Port,timeout.Token);
            await Exchange(socket.GetStream(),true,address.ToString(),host:host,voice:digits);
        }
    }
    public Task DirectExchange(Stream stream,CancellationToken life,string host="",string room="",Func<Stream,Task>? run=null,CancellationToken timeout=default,string path="")
        =>Exchange(stream,run!=null,path,room,host,run,life,direct:true,timeout:timeout);
    async Task Exchange(Stream stream,bool outgoing,string address,string play="",string host="",Func<Stream,Task>? game=null,CancellationToken life=default,string voice="",bool direct=false,CancellationToken timeout=default){
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(stop.Token,life,timeout);
        limit.CancelAfter(direct?3000:8500);
        var token=limit.Token;
        var local=RandomNumberGenerator.GetBytes(32);
        var remote=new byte[32];
        await stream.WriteAsync(local,token);
        await stream.ReadExactlyAsync(remote,token);
        byte[] transcript=outgoing?[..local,..remote]:[..remote,..local];
        byte[] session=HKDF.DeriveKey(HashAlgorithmName.SHA256,key,32,transcript,direct?"STORM direct/1"u8.ToArray():"STORM sync/1"u8.ToArray());
        byte[] Context(byte stage,bool client)=>[..transcript,stage,(byte)(client?1:0)];
        async Task Write<T>(T value,byte stage){
            var bytes=SealedData.Encrypt(session,JsonSerializer.SerializeToUtf8Bytes(value),Context(stage,outgoing));
            if(bytes.Length>1048576)throw new InvalidDataException();
            byte[] size=new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(size,bytes.Length);
            await stream.WriteAsync(size,token);await stream.WriteAsync(bytes,token);
        }
        async Task<T> Read<T>(byte stage,int max) where T:class{
            byte[] size=new byte[4];await stream.ReadExactlyAsync(size,token);
            int length=BinaryPrimitives.ReadInt32BigEndian(size);
            if(length<28||length>max)throw new InvalidDataException();
            byte[] bytes=new byte[length];await stream.ReadExactlyAsync(bytes,token);
            token.ThrowIfCancellationRequested();
            return JsonSerializer.Deserialize<T>(SealedData.Decrypt(session,bytes,Context(stage,!outgoing)))??throw new InvalidDataException();
        }
        async Task<T> Swap<T>(T value,byte stage,int max) where T:class{
            if(outgoing){await Write(value,stage);return await Read<T>(stage,max);}
            var other=await Read<T>(stage,max);await Write(value,stage);return other;
        }
        try{
            string digest=book.Digest();
            var me=new PeerHello(book.Self,book.PublicGame,book.SignSession(Context(voice!=""?(byte)8:play==""?(byte)0:(byte)6,outgoing),book.PublicGame+play),digest,true,play,true,voice!="",book.Presence);
            var peer=await Swap(me,0,8192);
            if(peer.Card.Id==book.Id||peer.Play==null||peer.Play.Length is not (0 or 32)||!book.Authentic(peer.Card,Context(peer.Speaking?(byte)8:peer.Play==""?(byte)0:(byte)6,!outgoing),peer.Game+peer.Play,peer.Signature))throw new InvalidDataException();
            if(direct){
                if(!book.Direct||!book.Friend(peer.Card.Id)||peer.Speaking||!peer.Rooms||link==null)throw new InvalidDataException();
                using var secure=new SecureGameStream(stream,session,outgoing);
                if(outgoing){
                    if(peer.Card.Id!=host||peer.Play!=""||game==null)throw new InvalidDataException();
                    var ack=new byte[1];await secure.ReadExactlyAsync(ack,token);
                    if(ack[0]!=1)throw new InvalidDataException();
                    await game(secure);
                }else{
                    if(!Rooms.CanPlay(peer.Card.Id,peer.Play))throw new InvalidDataException();
                    await secure.WriteAsync(new byte[]{1},token);
                    await Rooms.ServeGame(secure,peer.Card.Id,peer.Play,life,address);
                }
                return;
            }
            if(peer.Speaking||voice!=""){
                if(!peer.Party||!book.Friend(peer.Card.Id)||peer.Play!=""||play!=""||
                    (outgoing?(peer.Card.Id!=host||peer.Speaking||voice==""):!peer.Speaking))throw new InvalidDataException();
                if(link!=null)await link.Play(stream,token);
                limit.CancelAfter(Timeout.Infinite);
                await book.Voice.Run(peer.Card,peer.Game,voice,outgoing,p=>Write(p,9),()=>Read<TalkPacket>(9,8192),token);
                return;
            }
            if(peer.Play!=""||play!=""){
                if(link==null||!peer.Rooms||!book.Friend(peer.Card.Id))throw new InvalidDataException();
                if(outgoing){
                    if(game==null||peer.Card.Id!=host||peer.Play!=""||life.IsCancellationRequested)throw new InvalidDataException();
                    await link.Play(stream,token);
                    await game(stream);
                }else{
                    if(!Rooms.CanPlay(peer.Card.Id,peer.Play))throw new InvalidDataException();
                    await link.Play(stream,token);
                    await Rooms.ServeGame(stream,peer.Card.Id,peer.Play,stop.Token);
                }
                return;
            }
            if(digest!=peer.Digest){
                var inventory=await Swap(book.Inventory(),1,180000);
                var batch=await Swap(book.Missing(inventory),2,1048576);
                token.ThrowIfCancellationRequested();
                book.Merge(batch);
            }
            book.Seen(peer.Card.Id,peer.Game,peer.Presence);
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            await Swap(new[]{true},3,256);
            if(peer.Rooms&&!stop.IsCancellationRequested){
                long reverse=System.Diagnostics.Stopwatch.GetTimestamp();
                var intent=await Swap(Rooms.Intent(peer.Card.Id),4,1024);
                int ping=(int)Math.Ceiling(System.Diagnostics.Stopwatch.GetElapsedTime(outgoing?start:reverse).TotalMilliseconds);
                token.ThrowIfCancellationRequested();
                var answer=Rooms.Respond(peer.Card,address,ping,intent);
                var received=await Swap(answer,5,16384);
                token.ThrowIfCancellationRequested();
                Rooms.Apply(peer.Card.Id,received);
                if(peer.Party){
                    var ad=await Swap(book.Voice.Offer(peer.Card.Id),7,2048);
                    token.ThrowIfCancellationRequested();
                    book.Voice.Seen(peer.Card,address,ad);
                }
            }
        }finally{CryptographicOperations.ZeroMemory(session);}
    }
}
