using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

sealed class FriendsClient : IDisposable {
    static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    readonly ClientWebSocket socket=new();
    readonly CancellationTokenSource stop=new();
    readonly SemaphoreSlim sending=new(1,1);
    readonly Action<JsonElement> receive;
    readonly Action<string> ended;
    bool closed;
    public FriendsClient(Action<JsonElement> receive,Action<string> ended){this.receive=receive;this.ended=ended;}
    public static async Task<string> Probe(IPAddress address,int port=FriendsHost.Port){
        using var cts=new CancellationTokenSource(6000);
        using var tcp=new TcpClient();
        await tcp.ConnectAsync(address,port,cts.Token);
        string? pin=null;
        using var stream=new SslStream(tcp.GetStream(),false,(_,cert,_,_)=>{
            pin=cert?.GetCertHashString(HashAlgorithmName.SHA256);
            return false; // inspection only, no application data
        });
        try{await stream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions{TargetHost=address.ToString()},cts.Token);}
        catch(AuthenticationException)when(pin!=null){}
        return pin??throw new IOException("Сертификат сервера недоступен.");
    }
    public static string DeviceKey(string directory,string pin){
        Directory.CreateDirectory(directory);
        string file=Path.Combine(directory,"account-"+pin+".bin");
        if(!File.Exists(file)){
            byte[] data=RandomNumberGenerator.GetBytes(32);
            File.WriteAllBytes(file,ProtectedData.Protect(data,null,DataProtectionScope.CurrentUser));
        }
        return Convert.ToHexString(ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser));
    }
    public async Task Connect(IPAddress address,string pin,SocialCommand login,int port=FriendsHost.Port,StormIdentity? identity=null){
        if(pin.Length!=64||!pin.All(char.IsAsciiHexDigit))throw new IOException("Неверный отпечаток.");
        socket.Options.Proxy=null;
        socket.Options.RemoteCertificateValidationCallback=(_,cert,_,_)=>cert!=null&&cert.GetCertHashString(HashAlgorithmName.SHA256)==pin;
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        timeout.CancelAfter(8000);
#if LOCAL_TEST
        if(!IPAddress.IsLoopback(address))throw new InvalidOperationException();
        await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/friends"),timeout.Token);
#else
        await socket.ConnectAsync(new Uri($"wss://{address}:{port}/friends"),timeout.Token);
#endif
        await SendFrame(new{protocol="json",version=1});
        var first=await ReadFrame(timeout.Token);
        if(first.TryGetProperty("error",out _))throw new IOException("Ошибка согласования SignalR.");
        if(identity!=null){
            await Send(new("identityHello"));
            var response=await ReadFrame(timeout.Token);
            if(!response.TryGetProperty("target",out var action)||action.GetString()!="IdentityChallenge")
                throw new InvalidDataException("Для входа со STORM ID обновите сервер друзей до версии 0.5.");
            string nonce=response.GetProperty("arguments")[0].GetString()??"";
            if(nonce.Length!=64||!nonce.All(char.IsAsciiHexDigit))throw new InvalidDataException("Некорректный ответ сервера.");
            login=login with{Proof=identity.Prove(nonce,pin,login)};
        }
        await Send(login);
        _=Listen();_=Heartbeat();
    }
    public Task Send(SocialCommand command)=>SendFrame(new{type=1,target="Act",arguments=new[]{command}});
    async Task SendFrame(object data){
        byte[] raw=Encoding.UTF8.GetBytes(JsonSerializer.Serialize(data,Json)+"\u001e");
        await sending.WaitAsync(stop.Token);
        try{await socket.SendAsync(raw.AsMemory(),WebSocketMessageType.Text,true,stop.Token);}
        finally{sending.Release();}
    }
    readonly List<byte> buffer=[];
    readonly byte[] chunk=new byte[16384];
    async Task<JsonElement> ReadFrame(CancellationToken token){
        int pos;
        while((pos=buffer.IndexOf(30))<0){
            var frame=await socket.ReceiveAsync(chunk.AsMemory(),token);
            if(frame.MessageType!=WebSocketMessageType.Text)throw new IOException("Соединение закрыто.");
            buffer.AddRange(chunk.AsSpan(0,frame.Count));
            if(buffer.Count>6_000_000)throw new IOException("Слишком большой ответ.");
        }
        var message=JsonSerializer.Deserialize<JsonElement>(buffer.GetRange(0,pos).ToArray());
        buffer.RemoveRange(0,pos+1);
        return message;
    }
    async Task Listen(){
        try{
            while(!stop.IsCancellationRequested){
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                timeout.CancelAfter(35000);
                var frame=await ReadFrame(timeout.Token);
                if(!frame.TryGetProperty("type",out var type))continue;
                if(type.GetInt32()==7)break;
                if(type.GetInt32()!=1)continue;
                string? action=frame.GetProperty("target").GetString();
                var arg=frame.GetProperty("arguments")[0];
                if(action is "Snapshot" or "Voice")receive(arg);
                else if(action=="Problem")receive(JsonSerializer.SerializeToElement(new{kind="socialError",error=arg.GetString()}));
            }
        }catch(Exception){}
        Lost();
    }
    async Task Heartbeat(){
        try{while(!stop.IsCancellationRequested){await Task.Delay(9000,stop.Token);await SendFrame(new{type=6});}}
        catch(Exception){Lost();}
    }
    void Lost(){if(!closed){Dispose();ended("Связь с сервером друзей потеряна.");}}
    public void Dispose(){if(closed)return;closed=true;stop.Cancel();socket.Dispose();}
}
