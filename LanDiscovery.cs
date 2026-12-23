using System.Buffers.Binary;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;

sealed partial class SyncNetwork {
    const int DiscoveryPort=42874;
    static readonly IPAddress groupAddress=IPAddress.Parse("239.255.42.87");
    UdpClient? beacon;
    long nextBeacon;
    internal static byte[] Announcement(byte[] key,IPAddress ip,long stamp){
        byte[] data=new byte[12];
        ip.GetAddressBytes().CopyTo(data,0);
        BinaryPrimitives.WriteInt64BigEndian(data.AsSpan(4),stamp);
        return SealedData.Encrypt(key,data,"STORM LAN/1"u8.ToArray());
    }
    internal static bool ValidAnnouncement(byte[] key,IPAddress from,byte[] packet,long now){
        if(packet.Length!=40)return false;
        try{
            var data=SealedData.Decrypt(key,packet,"STORM LAN/1"u8.ToArray());
            long sent=BinaryPrimitives.ReadInt64BigEndian(data.AsSpan(4));
            return sent>=now-30&&sent<=now+30&&data.AsSpan(0,4).SequenceEqual(from.GetAddressBytes());
        }catch(CryptographicException){return false;}
    }
    public void StopDiscovery(){
        beacon?.Dispose();beacon=null;
    }
    public void Announce(){
        if(!book.Direct||Embedded||stop.IsCancellationRequested||LocalPort!=Port){StopDiscovery();return;}
        if(Environment.TickCount64<nextBeacon)return;
        nextBeacon=Environment.TickCount64+6000;
        try{
            if(beacon==null){
                var nic=NetworkInterface.GetAllNetworkInterfaces().SelectMany(i=>i.GetIPProperties().UnicastAddresses)
                    .FirstOrDefault(i=>i.Address.Equals(LocalAddress));
                if(nic==null||nic.PrefixLength<8)return;
                beacon=new UdpClient(AddressFamily.InterNetwork);
                beacon.Client.SetSocketOption(SocketOptionLevel.Socket,SocketOptionName.ReuseAddress,true);
                beacon.Client.Bind(new IPEndPoint(IPAddress.Any,DiscoveryPort));
                beacon.Client.SetSocketOption(SocketOptionLevel.IP,SocketOptionName.MulticastInterface,LocalAddress.GetAddressBytes());
                beacon.Client.SetSocketOption(SocketOptionLevel.IP,SocketOptionName.MulticastTimeToLive,1);
                beacon.JoinMulticastGroup(groupAddress,LocalAddress);
                _=Discover(beacon,LocalAddress,nic.IPv4Mask);
            }
            if(book.Presence!="invisible"&&beacon!=null){
                byte[] packet=Announcement(key,LocalAddress,DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                beacon.Send(packet,packet.Length,new IPEndPoint(groupAddress,DiscoveryPort));
            }
        }catch(Exception e)when(e is SocketException or NetworkInformationException or ObjectDisposedException){StopDiscovery();}
    }
    async Task Discover(UdpClient socket,IPAddress local,IPAddress mask){
        var network=local.GetAddressBytes();var bits=mask.GetAddressBytes();
        var recent=new Dictionary<IPAddress,long>();
        try{
            while(socket==beacon){
                var item=await socket.ReceiveAsync(stop.Token);
                IPAddress ip=item.RemoteEndPoint.Address;
                if(socket!=beacon||!book.Direct||local.Equals(ip)||item.RemoteEndPoint.Port!=DiscoveryPort)continue;
                var b=ip.GetAddressBytes();
                if(b.Length!=4||Enumerable.Range(0,4).Any(i=>(network[i]&bits[i])!=(b[i]&bits[i])))continue;
                long now=Environment.TickCount64;
                if(recent.GetValueOrDefault(ip)>now||!ValidAnnouncement(key,ip,item.Buffer,DateTimeOffset.UtcNow.ToUnixTimeSeconds()))continue;
                foreach(var expired in recent.Where(x=>x.Value<=now).Select(x=>x.Key).ToList())recent.Remove(expired);
                if(recent.Count>=16)continue;
                recent[ip]=now+5000;
                _=Contact(new IPEndPoint(ip,Port));
            }
        }catch(Exception e)when(e is OperationCanceledException or ObjectDisposedException or SocketException){
            if(socket==beacon)StopDiscovery();
        }
    }
}
