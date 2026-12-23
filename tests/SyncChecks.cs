using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

static class SyncChecks {
    sealed class Node:IDisposable {
        public readonly Store Db;
        public readonly StormIdentity Person;
        public readonly SyncBook Book;
        public readonly SyncNetwork Network;
        public string Id=>Person.Id;
        public Node(string folder,string name,byte[] group){
            Db=new(folder);Person=StormIdentity.Load(Db);Book=new(Db,Person,group,name,2);
            Network=new(Book,group,IPAddress.Loopback,0);
        }
        public JsonElement View=>JsonSerializer.SerializeToElement(Book.View());
        public JsonElement Chat=>View.GetProperty("messages");
        public async Task Talk(Node other,bool expected=true){
            bool ok=await Network.Contact(new IPEndPoint(IPAddress.Loopback,other.Network.LocalPort));
            if(ok!=expected)throw new Exception("Exchange result "+ok);
        }
        public void Dispose(){Network.Dispose();Book.Dispose();Person.Dispose();Db.Dispose();}
    }
    static async Task LinkTest(string root,(string Private,string Public) a,(string Private,string Public) b){
        using var udp1=new System.Net.Sockets.UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        using var udp2=new System.Net.Sockets.UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        int portA=((IPEndPoint)udp1.Client.LocalEndPoint!).Port,portB=((IPEndPoint)udp2.Client.LocalEndPoint!).Port;
        udp1.Close();udp2.Close();
        string shared=Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        string text=$"[Interface]\nAddress = 192.168.60.2/32\nPrivateKey = {a.Private}\nDNS = 192.168.2.1\n[Peer]\nPublicKey = {b.Public}\nEndpoint = 127.0.0.1:{portB}\nPresharedKey = {shared}\nAllowedIPs = 0.0.0.0/0, ::/0";
        foreach(string invalid in new[]{text.Replace("60.2","60.255"),text+"\n[Peer]",text.Replace("0.0.0.0/0","192.168.1.0/24"),text.Replace(a.Private,"")})
            try{LinkProfile.Parse(invalid);throw new Exception("Invalid profile accepted");}catch(InvalidDataException){}
        using var clientA=new EmbeddedLink(LinkProfile.Parse(text),portA);
        using var clientB=new EmbeddedLink(new("192.168.60.3","127.0.0.1:"+portA,b.Private,a.Public,shared),portB);
        for(int i=0;i<120&&!clientA.Failed&&!clientB.Failed&&(!clientA.Confirmed||!clientB.Confirmed);i++)await Task.Delay(100);
        if(!clientA.Confirmed||!clientB.Confirmed)throw new Exception($"WireGuard handshake {clientA.Stamp} {clientB.Stamp} {DateTimeOffset.UtcNow.ToUnixTimeSeconds()} A ready {clientA.Ready} failed {clientA.Failed} B ready {clientB.Ready} failed {clientB.Failed}");
        Console.WriteLine("Embedded WireGuard: two real local handshakes OK");
        var group=RandomNumberGenerator.GetBytes(16);
        using var db1=new Store(Path.Combine(root,"embedded1"));using var db2=new Store(Path.Combine(root,"embedded2"));
        using var id1=StormIdentity.Load(db1);using var id2=StormIdentity.Load(db2);
        using var book1=new SyncBook(db1,id1,group,"First",0);using var book2=new SyncBook(db2,id2,group,"Second",1);
        using var n1=new SyncNetwork(book1,group,clientA);using var n2=new SyncNetwork(book2,group,clientB);
        async Task Exchange(SyncNetwork first,SyncNetwork second){
            if(!await first.Contact(new IPEndPoint(second.LocalAddress,SyncNetwork.Port)))throw new Exception("Embedded exchange");
        }
        await Exchange(n1,n2);
        book1.Act("request",id2.Id,"");await Exchange(n1,n2);
        book2.Act("accept",id1.Id,"");await Exchange(n2,n1);
        book1.Act("message",id2.Id,"Привет через туннель");await Exchange(n1,n2);await Exchange(n2,n1);
        if(!JsonSerializer.SerializeToElement(book1.View()).GetProperty("messages")[0].GetProperty("delivered").GetBoolean())throw new Exception("No receipt");
        if(await n1.Contact(new IPEndPoint(IPAddress.Loopback,SyncNetwork.Port)))throw new Exception("Route leak");
        Console.WriteLine("Embedded WireGuard: friends, message and delivery receipt through virtual TCP OK");
        var va=book1.Voice;var vb=book2.Voice;
        va.Create("Ночная смена");va.Invite(book2.Id);await Exchange(n2,n1);
        if(!JsonSerializer.Serialize(vb.View()).Contains(va.Code))throw new Exception("No party invite");
        var connection=vb.Join(n2,book1.Id,va.Code);
        async Task WaitUntil(Func<bool> match){
            for(int i=0;i<200&&!match();i++)await Task.Delay(25);
            if(!match()){if(connection.IsFaulted)await connection;throw new Exception("Voice timeout");}
        }
        await WaitUntil(()=>vb.Count==2&&va.Count==2);
        byte[] sample=RandomNumberGenerator.GetBytes(1280);
        int heardA=0,heardB=0;
        va.Audio=(id,data)=>{if(id==book2.Id&&sample.SequenceEqual(data))heardA++;};
        vb.Audio=(id,data)=>{if(id==book1.Id&&sample.SequenceEqual(data))heardB++;};
        va.Mic(true);vb.Mic(true);
        await Task.Delay(150);
        for(int i=0;i<26;i++){va.SendAudio(sample);vb.SendAudio(sample);await Task.Delay(40);}
        await WaitUntil(()=>heardA==26&&heardB==26);
        vb.Mic(false);vb.SendAudio(sample);await Task.Delay(120);
        if(heardA!=26)throw new Exception("Voice mute");
        await Exchange(n2,n1);
        // Cross the helper's initial 15 s stream deadline, even during silence.
        await Task.Delay(15500);
        va.SendAudio(sample);await WaitUntil(()=>heardB==27);
        va.Leave();await connection.WaitAsync(TimeSpan.FromSeconds(4));
        if(vb.Count!=0)throw new Exception("Voice cleanup");
        Console.WriteLine("WireGuard voice: invite, duplex PCM, mic mute, concurrent sync and disconnect OK");
        using(var server=new System.Net.Sockets.TcpListener(IPAddress.Loopback,25565)){
            server.Start();
            n1.Rooms.Create("Фьорд","Minecraft Java",true,2,25565);
            await Exchange(n2,n1);
            if(n2.Rooms.Joined||!n1.Rooms.Hosting)throw new Exception("Initial room");
            var bad=n1.Rooms.Code=="111111"?"222222":"111111";
            n2.Rooms.Join(id1.Id,bad);await Exchange(n2,n1);
            if(n2.Rooms.Joined)throw new Exception("Bad code accepted");
            await Task.Delay(2100);
            n2.Rooms.Join(id1.Id,n1.Rooms.Code);await Exchange(n2,n1);
            if(n2.Rooms.Current?.Members.Length!=2||!n2.Rooms.Joined)throw new Exception("Join failed");
            using var limit=new CancellationTokenSource(8000);
            using var guest=new System.Net.Sockets.TcpClient();
            var endpoint=IPEndPoint.Parse(n2.Rooms.Destination);
            if(!IPAddress.IsLoopback(endpoint.Address))throw new Exception("Public socket");
            await guest.ConnectAsync(endpoint,limit.Token);
            using var local=await server.AcceptTcpClientAsync(limit.Token);
            var bytes=RandomNumberGenerator.GetBytes(40000);
            var read=new byte[bytes.Length];
            await guest.GetStream().WriteAsync(bytes,limit.Token);
            await local.GetStream().ReadExactlyAsync(read,limit.Token);
            if(!bytes.SequenceEqual(read))throw new Exception("Client payload mismatch");
            await local.GetStream().WriteAsync(bytes,limit.Token);Array.Clear(read);
            await guest.GetStream().ReadExactlyAsync(read,limit.Token);
            if(!bytes.SequenceEqual(read))throw new Exception("Host payload mismatch");
            n1.Rooms.Kick(id2.Id);await Exchange(n2,n1);
            if(n2.Rooms.Joined||n2.Rooms.Destination!="")throw new Exception("Kick");
            n1.Rooms.Invite(id2.Id);await Exchange(n2,n1);n2.Rooms.Join(id1.Id);await Exchange(n2,n1);
            if(!n2.Rooms.Joined)throw new Exception("Invite not accepted");
            n1.Rooms.Leave();await Exchange(n2,n1);
            if(n2.Rooms.Joined)throw new Exception("Room not closed");
            Console.WriteLine("Private rooms, rejection, code, kick, invite, close and game TCP 40 KB in each direction OK");
        }
        using(var server=new System.Net.Sockets.UdpClient(new IPEndPoint(IPAddress.Loopback,34197)))
        using(var guest=new System.Net.Sockets.UdpClient(new IPEndPoint(IPAddress.Loopback,0))){
            if(!GamePorts.Local().Contains(34197))throw new Exception("Local UDP discovery");
            n1.Rooms.Create("Тест","Factorio",false,3,34197);
            await Exchange(n2,n1);n2.Rooms.Join(id1.Id);await Exchange(n2,n1);
            guest.Connect(IPEndPoint.Parse(n2.Rooms.Destination));
            using var limit=new CancellationTokenSource(12000);
            foreach(int len in new[]{1,1270,24000,43}){
                var data=RandomNumberGenerator.GetBytes(len);
                await guest.SendAsync(data,limit.Token);
                var packet=await server.ReceiveAsync(limit.Token);
                if(!packet.Buffer.SequenceEqual(data))throw new Exception("UDP upload");
                await server.SendAsync(packet.Buffer,packet.RemoteEndPoint,limit.Token);
                if(!(await guest.ReceiveAsync(limit.Token)).Buffer.SequenceEqual(data))throw new Exception("UDP echo");
            }
            n1.Rooms.Kick(id2.Id);await Exchange(n2,n1);
            if(n2.Rooms.Joined||n2.Rooms.Destination!="")throw new Exception("UDP kick");
            n1.Rooms.Leave();
            Console.WriteLine("Local UDP discovery, WireGuard datagrams both ways and kick OK");
        }
        book1.Direct=book2.Direct=true;
        book1.Presence="invisible";book1.Game="Private";await Exchange(n2,n1);
        if(book2.Active!=0||book1.PublicGame!="")throw new Exception("Invisible");
        book1.Presence="dnd";await Exchange(n2,n1);
        if(JsonSerializer.SerializeToElement(book2.View()).GetProperty("friends")[0].GetProperty("presence").GetString()!="dnd")throw new Exception("DND");
        using(var server=new System.Net.Sockets.TcpListener(IPAddress.Loopback,7777)){
            server.Start();n1.Rooms.Create("Тест","Terraria",false,3,7777);
            await Exchange(n2,n1);n2.Rooms.Join(id1.Id);await Exchange(n2,n1);
            using var c=new System.Net.Sockets.TcpClient();
            await c.ConnectAsync(IPEndPoint.Parse(n2.Rooms.Destination));
            using var game=await server.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(6));
            await c.GetStream().WriteAsync(new byte[]{52});
            var read=new byte[1];await game.GetStream().ReadExactlyAsync(read).AsTask().WaitAsync(TimeSpan.FromSeconds(4));
            if(read[0]!=52||!JsonSerializer.SerializeToElement(n2.Rooms.View()).GetProperty("route").GetString()!.StartsWith("P2P"))throw new Exception("Direct game");
            n1.Rooms.Leave();await Exchange(n2,n1);
            Console.WriteLine("DND, invisible, direct encrypted gaming via authenticated room OK");
        }
        using(var server=new System.Net.Sockets.TcpListener(IPAddress.Loopback,7777)){
            server.Start();n1.Rooms.Create("Резерв","Terraria",false,3,7777);
            await Exchange(n2,n1);n2.Rooms.Join(id1.Id);await Exchange(n2,n1);
            n1.Rooms.StopDirect();
            using var c=new System.Net.Sockets.TcpClient();
            await c.ConnectAsync(IPEndPoint.Parse(n2.Rooms.Destination));
            using var game=await server.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(8));
            await c.GetStream().WriteAsync(new byte[]{17});
            var read=new byte[1];await game.GetStream().ReadExactlyAsync(read).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
            if(read[0]!=17||JsonSerializer.SerializeToElement(n2.Rooms.View()).GetProperty("route").GetString()!="WireGuard")throw new Exception("Fallback");
            Console.WriteLine("Direct endpoint unavailable, verified fallback through WireGuard OK");
        }
        string previous=n2.Rooms.Destination;
        clientB.Dispose();
        book1.Act("message",id2.Id,"После перезапуска");
        await Task.Delay(1200);
        using var restarted=new EmbeddedLink(new("192.168.60.3","127.0.0.1:"+portA,b.Private,a.Public,shared),portB);
        for(int i=0;i<120&&!restarted.Failed&&!restarted.Confirmed;i++)await Task.Delay(100);
        if(!restarted.Confirmed)throw new Exception("Reconnection");
        n2.Reattach(restarted);
        await Exchange(n2,n1);await Exchange(n1,n2);
        if(!n2.Rooms.Joined||n2.Rooms.Destination!=previous)throw new Exception("Lost room");
        Console.WriteLine("Room and local game endpoint preserved on transport restart OK");
        var history=JsonSerializer.SerializeToElement(book1.View()).GetProperty("messages");
        if(history.GetArrayLength()!=2||!history[1].GetProperty("delivered").GetBoolean())throw new Exception("Offline replay");
        Console.WriteLine("Embedded WireGuard: restart, fresh handshake and queued delivery OK");
    }
    public static async Task Run(string root){
        var retired=new MeshSetup("group","retired-mode",["192.168.60.1"],true);
        var offline=retired.Upgrade(false);
        if(offline.Auto||offline.Address!=LinkProfile.Mode||offline.Peers!=retired.Peers||offline.Key!=retired.Key||
           !retired.Upgrade(true).Auto||offline.Upgrade(true).Auto)throw new Exception("Legacy group migration");
        var local=retired with{Address="192.168.1.9"};
        if(local.Upgrade(true)!=local||!WireGuardTools.InPool(IPAddress.Parse("192.168.60.1"))||
           WireGuardTools.InPool(IPAddress.Parse("192.168.60.0"))||WireGuardTools.InPool(IPAddress.Parse("192.168.60.255")))
            throw new Exception("Address binding");
        Console.WriteLine("Saved group migration, pause and manual IP preserved");
        var secret=Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var router=Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        if(WireGuardTools.Installed){
            var pair=await WireGuardTools.Keys(null);
            secret=pair.Private;
            var pair2=await WireGuardTools.Keys(null);router=pair2.Public;
            await LinkTest(root,pair,pair2);
            if(!WireGuardTools.IsKey(pair.Public)||pair.Public==secret||router==pair.Public)throw new Exception("WG keys");
            Console.WriteLine("WireGuard: temporary offline keys OK");
        }
        var settings=new TunnelSettings(17,"192.0.2.1",51820,router);
        var config=WireGuardTools.Config(settings,secret);
        if(!config.Contains("Address = 10.77.0.17/24")||!config.Contains("AllowedIPs = 10.77.0.0/24")||
           !config.Contains("Endpoint = 192.0.2.1:51820")||config.Contains("0.0.0.0/0")||config.Contains("DNS"))throw new Exception("Split route");
        foreach(var invalid in new[]{settings with{Slot=1},settings with{Slot=255},settings with{Port=65536},
            settings with{Endpoint="10.77.0.4"},settings with{Endpoint="127.0.0.1"},settings with{RouterKey="invalid"}}){
            try{WireGuardTools.Config(invalid,secret);throw new Exception("Invalid configuration allowed");}
            catch(InvalidDataException){}
        }
        Console.WriteLine("WireGuard: config and invalid values OK");
        string A=Path.Combine(root,"A"),B=Path.Combine(root,"B"),C=Path.Combine(root,"C");
        var group=RandomNumberGenerator.GetBytes(16);
        string aId,bId;
        using(var user=new Node(A,"Анна",group))
        using(var recipient=new Node(B,"Борис",group))
        using(var wrong=new Node(Path.Combine(root,"D"),"Guest",RandomNumberGenerator.GetBytes(16))){
            await user.Talk(wrong,false);if(wrong.Book.Count!=1)throw new Exception("Group isolation");
            await user.Talk(recipient);aId=user.Id;bId=recipient.Id;
            user.Book.Act("request",StormIdentity.Handle("Борис",bId),"");
            await user.Talk(recipient);
            recipient.Book.Act("accept",aId,"");
            await recipient.Talk(user);
            if(user.View.GetProperty("friends").GetArrayLength()!=1)throw new Exception("Friend acceptance");
        }
        using(var user=new Node(A,"Аня",group))
        using(var relay=new Node(C,"Курьер",group)){
            user.Book.Act("message",bId,"offline-SECRET-789");
            if(user.Chat[0].GetProperty("delivered").GetBoolean())throw new Exception("Premature receipt");
            await user.Talk(relay);
            await relay.Talk(user);
            if(relay.Chat.GetArrayLength()!=0||user.Chat[0].GetProperty("delivered").GetBoolean()||
                JsonSerializer.Serialize(relay.Book.Missing([])).Contains("offline-SECRET"))throw new Exception("Relay privacy");
            Console.WriteLine("A -> C, B offline. No relay plaintext, no false delivery.");
        }
        using(var relay=new Node(C,"Курьер",group))
        using(var recipient=new Node(B,"Борис",group)){
            var altered=relay.Book.Missing(recipient.Book.Inventory());
            var original=altered.Packets.Single();
            byte[] broken=original.Encrypted.ToArray();broken[^1]^=1;
            recipient.Book.Merge(altered with{Packets=[original with{Encrypted=broken}]});
            if(recipient.Chat.GetArrayLength()!=0)throw new Exception("Invalid packet accepted");
            await recipient.Talk(relay);await recipient.Talk(relay);
            if(recipient.Chat.GetArrayLength()!=1||recipient.Chat[0].GetProperty("text").GetString()!="offline-SECRET-789"||
               recipient.View.GetProperty("friends")[0].GetProperty("name").GetString()!="Аня")throw new Exception("Delivery");
            Console.WriteLine("C restarted -> B, A offline. Single delivery, rename, tamper rejection OK.");
        }
        using(var user=new Node(A,"Аня",group))
        using(var relay=new Node(C,"Курьер",group))
        using(var recipient=new Node(B,"Борис",group)){
            await relay.Talk(user);
            if(!user.Chat[0].GetProperty("delivered").GetBoolean())throw new Exception("Receipt");
            user.Book.Act("invite",bId,"Northveil");await user.Talk(recipient);
            recipient.Book.Act("yes",aId,recipient.Chat[1].GetProperty("id").GetString()!);
            await user.Talk(recipient);
            if(user.Chat[1].GetProperty("answer").GetString()!="yes")throw new Exception("Invite");
            for(int i=0;i<27;i++)user.Book.Act("message",bId,"test-"+i);
            await user.Talk(recipient);await user.Talk(recipient);await recipient.Talk(user);await recipient.Talk(user);
            if(recipient.Chat.GetArrayLength()!=29||user.Chat.EnumerateArray().Any(m=>!m.GetProperty("delivered").GetBoolean()))throw new Exception("Batch sync");
            Console.WriteLine("Signed receipts via C, invites, multiple batches and deduplication OK.");
            user.Network.Rooms.Create("Команда","Своя игра",false,2,0);
            await relay.Talk(user);
            try{relay.Network.Rooms.Join(aId);throw new Exception("Non-friend has access to room");}
            catch(InvalidDataException){}
            await recipient.Talk(user);recipient.Network.Rooms.Join(aId);await recipient.Talk(user);
            if(!recipient.Network.Rooms.Joined||recipient.Network.Rooms.Destination!="")throw new Exception("Direct room join");
            recipient.Network.Rooms.Leave();await recipient.Talk(user);
            var afterLeave=JsonSerializer.SerializeToElement(user.Network.Rooms.View()).GetProperty("current");
            if(afterLeave.GetProperty("Members").GetArrayLength()!=1||recipient.Network.Rooms.Joined)throw new Exception("Direct room leave");
            user.Network.Rooms.Leave();
            Console.WriteLine("Direct room: friend joined and left, non-friend denied, no game port opened.");
        }
    }
}
