using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

sealed record LinkProfile(string Address,string Endpoint,string Private,string Public,string Psk){
    public const string Mode="storm-link";
    public static LinkProfile Parse(string text){
        if(text.Length>32768||text.Contains('\0'))throw new InvalidDataException();
        var fields=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        string section="";
        foreach(string raw in text.Split('\n')){
            string line=raw.Split('#')[0].Trim();
            if(line.Length==0)continue;
            if(line=="[Interface]"&&section==""){section="Interface";continue;}
            if(line=="[Peer]"&&section=="Interface"){section="Peer";continue;}
            var pair=line.Split('=',2,StringSplitOptions.TrimEntries);
            if(pair.Length!=2||section==""||pair[0].Length==0||!fields.TryAdd(section+"."+pair[0],pair[1]))
                throw new InvalidDataException();
        }
        string Get(string k)=>fields.GetValueOrDefault(k,"");
        string address=Get("Interface.Address").Split(',')[0].Trim().Split('/')[0];
        string endpoint=Get("Peer.Endpoint"),priv=Get("Interface.PrivateKey"),pub=Get("Peer.PublicKey"),psk=Get("Peer.PresharedKey");
        var host=endpoint.Split(':');
        if(!IPAddress.TryParse(address,out var ip)||ip.ToString()!=address||!WireGuardTools.InPool(ip)||
            host.Length!=2||host[0].Length>253||host[0].Any(c=>!char.IsAsciiLetterOrDigit(c)&&c!='.'&&c!='-')||
            Uri.CheckHostName(host[0]) is not (UriHostNameType.IPv4 or UriHostNameType.Dns)||
            !ushort.TryParse(host[1],out var port)||port==0||port.ToString()!=host[1]||
            !WireGuardTools.IsKey(priv)||!WireGuardTools.IsKey(pub)||priv==pub||psk!=""&&!WireGuardTools.IsKey(psk))throw new InvalidDataException();
        // Only the peer subnet is routed and only inside our private netstack.
        if(!Get("Peer.AllowedIPs").Split(',',StringSplitOptions.TrimEntries).Any(s=>
            IPNetwork.TryParse(s,out var network)&&network.PrefixLength<=24&&network.Contains(ip)))throw new InvalidDataException();
        return new(address,endpoint,priv,pub,psk);
    }
    public override string ToString()=>"STORM LINK";
}

// The child has no control socket. Only the launcher's redirected streams can request a connection.
sealed class EmbeddedLink:IDisposable {
    readonly Process child=new();
    readonly SemaphoreSlim writer=new(1);
    readonly System.Collections.Concurrent.ConcurrentDictionary<int,LinkStream> streams=new();
    readonly CancellationTokenSource stop=new();
    int next;
    public bool Ready{get;private set;}
    public bool Failed{get;private set;}
    public long Stamp{get;private set;}
    public bool Confirmed=>Ready&&Stamp>0&&DateTimeOffset.UtcNow.ToUnixTimeSeconds()-Stamp is >=0 and <180;
    public Action? Changed;
    public Action<Stream,string>? Incoming;
    public readonly string Address;
    public EmbeddedLink(LinkProfile profile,int listen=0){
        Address=profile.Address;
        child.StartInfo=new(AppFiles.Tool("STORM.Link.exe")){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,
            StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=Encoding.UTF8};
        if(!child.Start())throw new IOException();
        _=Pump(profile,listen);
    }
    async Task Pump(LinkProfile profile,int listen){
        try{
            await Send(new{profile.Address,profile.Endpoint,profile.Private,profile.Public,profile.Psk,Listen=listen},stop.Token);
            while(!stop.IsCancellationRequested){
                var raw=await child.StandardOutput.ReadLineAsync(stop.Token);
                if(raw==null)break;
                using var doc=JsonDocument.Parse(raw);
                var m=doc.RootElement;
                string? op=m.GetProperty("op").GetString();
                if(op=="ready"){Ready=true;Changed?.Invoke();continue;}
                if(op=="handshake"){Stamp=m.GetProperty("stamp").GetInt64();Changed?.Invoke();continue;}
                int id=m.GetProperty("id").GetInt32();
                if(op=="open"&&id<0){
                    if(Incoming==null||streams.Count>=28){await Send(new{op="end",id},stop.Token);continue;}
                    var incoming=new LinkStream(this,id);
                    streams.TryAdd(id,incoming);Incoming(incoming,m.GetProperty("ip").GetString()!);continue;
                }
                if(!streams.TryGetValue(id,out var channel))continue;
                if(op=="open")channel.Opened.TrySetResult();
                if(op=="end"){streams.TryRemove(id,out _);channel.Finish();}
                if(op=="data"&&!channel.Queue.Writer.TryWrite(m.GetProperty("data").GetBytesFromBase64()))channel.Dispose();
            }
        }catch(Exception e)when(e is not OutOfMemoryException){}
        finally{
            if(!stop.IsCancellationRequested){
                Failed=true;Ready=false;
                foreach(var s in streams.Values.ToArray())s.Finish();
                streams.Clear();Changed?.Invoke();
            }
        }
    }
    async Task Send(object frame,CancellationToken ct){
        await writer.WaitAsync(ct);
        try{
            if(stop.IsCancellationRequested)throw new IOException();
            await child.StandardInput.WriteLineAsync(JsonSerializer.Serialize(frame).AsMemory(),ct);
        }finally{writer.Release();}
    }
    public Task Play(Stream pipe,CancellationToken token)=>Send(new{op="play",id=((LinkStream)pipe).Id},token);
    public async Task<Stream> Dial(IPAddress ip,CancellationToken ct){
        if(!Ready||!WireGuardTools.InPool(ip)||ip.ToString()==Address||streams.Count>=28)throw new IOException();
        int id=++next;
        var s=new LinkStream(this,id);streams.TryAdd(id,s);
        try{
            await Send(new{op="dial",id,ip=ip.ToString()},ct);
            await s.Opened.Task.WaitAsync(ct);
            return s;
        }catch{s.Dispose();throw;}
    }
    async Task CloseChannel(int id){
        if(!streams.TryRemove(id,out _))return;
        try{await Send(new{op="end",id},stop.Token);}catch(Exception e)when(e is not OutOfMemoryException){}
    }
    public void Dispose(){
        if(stop.IsCancellationRequested)return;
        stop.Cancel();Ready=false;
        foreach(var s in streams.Values.ToArray())s.Finish();
        streams.Clear();
        try{if(!child.HasExited)child.Kill();}catch(InvalidOperationException){}
        child.Dispose();
    }
    sealed class LinkStream(EmbeddedLink link,int id):Stream{
        public int Id=>id;
        public readonly TaskCompletionSource Opened=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly Channel<byte[]> Queue=Channel.CreateBounded<byte[]>(256);
        ReadOnlyMemory<byte> pending;
        public void Finish(){Opened.TrySetCanceled();Queue.Writer.TryComplete();}
        protected override void Dispose(bool disposing){if(disposing){Finish();_=link.CloseChannel(id);}base.Dispose(disposing);}
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken token=default){
            if(buffer.IsEmpty)return 0;
            if(pending.IsEmpty){
                try{pending=await Queue.Reader.ReadAsync(token);}catch(ChannelClosedException){return 0;}
            }
            int n=Math.Min(buffer.Length,pending.Length);
            pending[..n].CopyTo(buffer);pending=pending[n..];return n;
        }
        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> bytes,CancellationToken token=default){
            while(!bytes.IsEmpty){
                int n=Math.Min(16384,bytes.Length);
                await link.Send(new{op="data",id,data=bytes[..n].ToArray()},token);
                bytes=bytes[n..];
            }
        }
        public override bool CanRead=>true;
        public override bool CanWrite=>true;
        public override bool CanSeek=>false;
        public override long Length=>throw new NotSupportedException();
        public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
        public override void Flush(){}
        public override void SetLength(long n)=>throw new NotSupportedException();
        public override long Seek(long a,SeekOrigin b)=>throw new NotSupportedException();
        public override int Read(byte[] b,int o,int n)=>throw new NotSupportedException();
        public override void Write(byte[] b,int o,int n)=>throw new NotSupportedException();
    }
}
