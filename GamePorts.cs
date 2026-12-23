using System.Buffers.Binary;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

static class GamePorts {
    public static bool Udp(int port)=>port is 19132 or 34197 or 27015 or 2456;
    public static bool Allowed(int port)=>port is 0 or 25565 or 7777 || Udp(port);
    public static int[] Local(){
        var ip=IPGlobalProperties.GetIPGlobalProperties();
        bool Bound(IPEndPoint e)=>e.Address.Equals(IPAddress.Any)||e.Address.Equals(IPAddress.Loopback);
        return ip.GetActiveTcpListeners().Where(e=>Bound(e)&&Allowed(e.Port)&&!Udp(e.Port))
            .Concat(ip.GetActiveUdpListeners().Where(e=>Bound(e)&&Udp(e.Port)))
            .Select(e=>e.Port).Distinct().ToArray();
    }
}

sealed partial class GameRooms {
    UdpClient? datagrams;
    void StartDatagrams(string peer,string room,string ip){
        datagrams=new(new IPEndPoint(IPAddress.Loopback,0));
        gameAddress=datagrams.Client.LocalEndPoint!.ToString()!;
        _=DatagramClient(datagrams,peer,room,IPAddress.Parse(ip));
    }
    async Task DatagramClient(UdpClient socket,string peer,string room,IPAddress address){
        using var life=new CancellationTokenSource();
        games[peer]=life;
        try{
            while(!life.IsCancellationRequested){
                var first=await socket.ReceiveAsync(life.Token);
                try{
                    await network.ConnectGame(stream=>RelayDatagrams(socket,stream,first.RemoteEndPoint,first.Buffer,life.Token),
                        peer,room,address,life.Token);
                }catch(Exception e)when(e is not OutOfMemoryException){
                    if(!life.IsCancellationRequested){
                        Changed?.Invoke("Нет ответа от игрового сервера. Повторяем подключение.");
                        await Task.Delay(1200,life.Token);
                    }
                }
            }
        }catch(Exception e)when(e is SocketException or ObjectDisposedException or OperationCanceledException){}
        finally{if(games.GetValueOrDefault(peer)==life)games.Remove(peer);}
    }
    // Preserve one UDP packet per frame inside the existing authenticated WireGuard game stream.
    static async Task RelayDatagrams(UdpClient socket,Stream pipe,IPEndPoint? source,byte[]? first,CancellationToken token){
        using var life=CancellationTokenSource.CreateLinkedTokenSource(token);
        var ct=life.Token;
        life.CancelAfter(45000);
        async Task Upload(){
            var frame=new byte[65509];
            while(true){
                byte[] data;
                if(first!=null){data=first;first=null;}
                else{
                    var packet=await socket.ReceiveAsync(ct);
                    if(source!=null&&!packet.RemoteEndPoint.Equals(source))continue;
                    data=packet.Buffer;
                }
                BinaryPrimitives.WriteUInt16BigEndian(frame,(ushort)data.Length);
                data.CopyTo(frame,2);
                await pipe.WriteAsync(frame.AsMemory(0,2+data.Length),ct);
                life.CancelAfter(45000);
            }
        }
        async Task Download(){
            var frame=new byte[65507];
            while(true){
                await pipe.ReadExactlyAsync(frame.AsMemory(0,2),ct);
                int n=BinaryPrimitives.ReadUInt16BigEndian(frame);
                if(n>frame.Length)throw new InvalidDataException();
                await pipe.ReadExactlyAsync(frame.AsMemory(0,n),ct);
                await socket.SendAsync(frame.AsMemory(0,n),source,ct);
                life.CancelAfter(45000);
            }
        }
        var up=Upload();var down=Download();
        await Task.WhenAny(up,down);
        life.Cancel();
        try{await Task.WhenAll(up,down);}catch(OperationCanceledException){}
    }
}
