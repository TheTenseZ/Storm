using System.Net;
using System.Net.NetworkInformation;

using System.Net.Sockets;
using System.Security.Cryptography;


sealed record DirectOffer(string[] Addresses);
sealed partial class GameRooms {
    const int DirectPort=42873;
    readonly List<TcpListener> directSockets=[];
    CancellationTokenSource? directLife;
    string? activePath;
    int negotiating;
    static IEnumerable<(IPAddress IP,IPNetwork Network,bool Radmin)> Interfaces(){
#if LOCAL_TEST
        yield return (IPAddress.Loopback,new IPNetwork(IPAddress.Loopback,32),false);
        yield break;
#else
        foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
            if(nic.OperationalStatus!=OperationalStatus.Up)continue;
            foreach(var u in nic.GetIPProperties().UnicastAddresses){
                var ip=u.Address;
                if(ip.AddressFamily!=AddressFamily.InterNetwork||u.PrefixLength<8)continue;
                var b=ip.GetAddressBytes();
                bool vpn=b[0]==26&&(nic.Description+" "+nic.Name).Contains("Radmin",StringComparison.OrdinalIgnoreCase);
                if(!vpn&&!(b[0]==10||b[0]==192&&b[1]==168||b[0]==172&&b[1] is >=16 and <=31))continue;
                var mask=u.IPv4Mask.GetAddressBytes();
                yield return (ip,new IPNetwork(new IPAddress(b.Zip(mask,(x,y)=>(byte)(x&y)).ToArray()),u.PrefixLength),vpn);
            }
        }
#endif
    }
    void StartDirect(){
        try{
            directLife=new CancellationTokenSource();
            foreach(var nic in Interfaces().Take(6)){
                var server=new TcpListener(nic.IP,DirectPort);
                try{server.Start(6);}catch(SocketException){continue;}
                directSockets.Add(server);_=DirectAccept(server,nic.Network,nic.Radmin);
            }
        }catch(Exception e)when(e is NetworkInformationException or SocketException){StopDirect();}
    }
    public void StopDirect(){
        foreach(var socket in directSockets)socket.Stop();
        directSockets.Clear();directLife?.Cancel();directLife?.Dispose();directLife=null;
    }
    DirectOffer? OfferFor(string id){
        if(!book.Direct||directSockets.Count==0)return null;
        return new(directSockets.Select(s=>((IPEndPoint)s.LocalEndpoint).Address.ToString()).ToArray());
    }
    async Task DirectAccept(TcpListener server,IPNetwork subnet,bool vpn){
        try{
            while(directSockets.Contains(server)){
                var client=await server.AcceptTcpClientAsync();
                if(!directSockets.Contains(server)||negotiating>=18||!subnet.Contains(((IPEndPoint)client.Client.RemoteEndPoint!).Address)){
                    client.Dispose();continue;
                }
                _=DirectServe(client,vpn);
            }
        }catch(Exception e)when(e is SocketException or ObjectDisposedException or InvalidOperationException){}
    }
    async Task DirectServe(TcpClient client,bool vpn){
        negotiating++;
        using(client)try{
            client.NoDelay=true;
            if(directLife!=null)await network.DirectExchange(client.GetStream(),directLife.Token,path:vpn?"Radmin VPN":"P2P · LAN");
        }catch(Exception e)when(e is not OutOfMemoryException){}
        finally{negotiating--;}
    }
    public async Task<bool> TryDirect(Func<Stream,Task> run,string host,string room,CancellationToken life){
        if(!book.Direct||joined?.Direct is not {Addresses:{Length:>0 and <=6}} offer
            ||joined.Id!=room||joined.Host!=host)return false;
        bool established=false;
        try{
            // Only destinations advertised via the authenticated room, on a matching connected subnet.
            var paths=Interfaces().OrderBy(i=>i.Radmin).ToArray();
            using var total=CancellationTokenSource.CreateLinkedTokenSource(life);
            total.CancelAfter(2600);
            foreach(var nic in paths)foreach(var ip in offer.Addresses){
                if(!IPAddress.TryParse(ip,out var dest)||!nic.Network.Contains(dest)||dest.AddressFamily!=AddressFamily.InterNetwork)continue;
                using var timer=CancellationTokenSource.CreateLinkedTokenSource(total.Token);
                timer.CancelAfter(900);
                using var socket=new TcpClient(new IPEndPoint(nic.IP,0)){NoDelay=true};
                try{
                    await socket.ConnectAsync(dest,DirectPort,timer.Token);
                    await network.DirectExchange(socket.GetStream(),life,host,room,async stream=>{
                        established=true;activePath=nic.Radmin?"Radmin VPN":"P2P · LAN";Changed?.Invoke("");
                        await run(stream);
                    },timer.Token);
                    if(established)return true;
                }catch(Exception e)when(!established&&e is not OutOfMemoryException){}
                finally{if(established&&joined?.Id==room){activePath=null;Changed?.Invoke("");}}
            }
        }catch(Exception e)when(!established&&e is not OutOfMemoryException){}
        return false;
    }
}
