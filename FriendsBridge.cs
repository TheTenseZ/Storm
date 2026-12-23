using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Diagnostics;

sealed partial class StormWindow {
    FriendsHost? host;
    FriendsClient? social;
    string? pin;
    IPAddress? peer;
    bool signedIn,working,supportsCovers;
    string voiceToken="";
    long micPermitUntil;
    async Task VoiceAction(JsonElement msg){
        string Arg(string key)=>msg.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
        string action=Arg("action");
        if(mesh==null&&(!signedIn||social==null)){FriendStatus();return;}
        if(action=="micAccess"){
            if(voiceToken!=""&&Arg("token")==voiceToken){
                micPermitUntil=Environment.TickCount64+10000;
                Post(new{kind="micAccess",token=voiceToken});
            }
            return;
        }
        if(mesh is {} book){
            var channel=book.Voice;
            if(action is "pcm" or "voiceInvite" or "voiceMute" or "voiceLeave"){
                if(voiceToken==""||voiceToken!=Arg("token"))return;
            }
            try{
                switch(action){
                    case "pcm":
                        if(Arg("value").Length==1708)channel.SendAudio(Convert.FromBase64String(Arg("value")));
                        return;
                    case "voiceCreate":channel.Create(Arg("value").Trim());break;
                    case "voiceDecline":channel.Decline(Arg("value"));break;
                    case "voiceInvite":channel.Invite(Arg("target"));break;
                    case "voiceLeave":channel.Leave();break;
                    case "voiceMute":channel.Mic(Arg("value")=="on");return;
                    case "voiceJoin":
                        if(transport==null)throw new InvalidDataException("Нет связи с группой.");
                        await channel.Join(transport,Arg("target"),Arg("value"));return;
                    default:return;
                }
                PollSync();
            }catch(Exception e)when(e is not OutOfMemoryException){
                if(mesh==book&&!closing&&e is not OperationCanceledException)
                    Post(new{kind="socialError",error=e is InvalidDataException?e.Message:"Нет связи с каналом. Проверьте код и подключение друга."});
            }
            return;
        }
        if(action is not ("voiceCreate" or "voiceJoin" or "voiceDecline" or "voiceInvite" or "voiceLeave" or "voiceMute" or "voiceOffer" or "voiceAnswer"))return;
        var client=social;
        try{await client!.Send(new(action,Arg("target"),Arg("value"),Key:Arg("peer"),Code:Arg("token")));}
        catch{if(social==client){ForgetSocket();FriendStatus("Связь с голосовым каналом прервалась.");}}
    }
    string nowPlaying="";
    static bool IsPrivate(IPAddress ip){
        if(ip.AddressFamily!=AddressFamily.InterNetwork)return false;
        var b=ip.GetAddressBytes();
        return ip.Equals(IPAddress.Loopback)||b[0]==10||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<=31||b[0]==26;
    }
    static string[] Addresses(){
        try{
            return NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up)
                .SelectMany(n=>n.GetIPProperties().UnicastAddresses).Select(a=>a.Address)
                .Where(a=>IsPrivate(a)&&!IPAddress.IsLoopback(a)).Select(a=>a.ToString()).Distinct().ToArray();
        }catch(NetworkInformationException){return [];}
    }
    static string PrintPin(string value)=>string.Join(" ",value[..32].Chunk(4).Select(c=>new string(c)));
    void FriendStatus(string error=""){
        Post(new{kind="socialStatus",active=signedIn||mesh!=null,hosting=host!=null,address=host?.Address??peer?.ToString()??"",
          code=host?.Code??"",fingerprint=pin==null?"":PrintPin(pin),error,addresses=Addresses(),guest});
    }
    void ForgetSocket(){
        var old=social;social=null;signedIn=false;voiceToken="";micPermitUntil=0;old?.Dispose();
    }
    async Task StopFriends(){
        StopSync();
        ForgetSocket();pin=null;peer=null;
        if(host!=null){var h=host;host=null;await h.DisposeAsync();}
    }
    async Task GameActivity(string name){
        nowPlaying=name;
        if(mesh!=null)mesh.Game=name;
        if(signedIn&&social!=null){
            try{await social.Send(new("game","",name));}catch{ForgetSocket();FriendStatus("Статус игры не отправлен.");}
        }
    }
    async Task Login(string name,int avatar,string code){
        if(identity==null)throw new InvalidDataException("STORM ID недоступен. Проверьте исходный профиль Windows.");
        if(peer==null||pin==null||code.Length!=8)throw new IOException("Проверьте адрес и восьмизначный код сервера.");
        string key=FriendsClient.DeviceKey(Path.Combine(folder,"accounts"),pin);
        ForgetSocket();
        FriendsClient? client=null;
        client=new FriendsClient(message=>{
            if(closing||client!=social)return;
            if(message.GetProperty("kind").GetString()=="social"){
                // Older hosts have a smaller message limit and only understand game names.
                supportsCovers=message.TryGetProperty("covers",out _);
                string token="";
                if(message.TryGetProperty("voice",out var voice)&&voice.TryGetProperty("room",out var room)&&room.ValueKind==JsonValueKind.Object){
                    foreach(var member in room.GetProperty("members").EnumerateArray())
                        if(member.GetProperty("id").GetString()==message.GetProperty("id").GetString())token=member.GetProperty("token").GetString()??"";
                }
                if(voiceToken!=token){voiceToken=token;micPermitUntil=0;}
                if(!signedIn){
                    signedIn=true;
                    FriendStatus();
                    if(nowPlaying!="")_=GameActivity(nowPlaying);
                }
            }else if(!signedIn){ForgetSocket();}
            Post(message);
        },reason=>{if(!closing&&client==social){ForgetSocket();FriendStatus(reason);}});
        social=client;
        await client.Connect(peer,pin,new("login","",name,avatar,key,code),identity:identity);
    }
    async Task FriendsAction(JsonElement msg){
        string Arg(string key)=>msg.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
        string action=Arg("action"),value=Arg("value"),name=Arg("name");
        int avatar=msg.TryGetProperty("avatar",out var a)&&a.TryGetInt32(out int n)?n:0;
        if(working&&action!="status"){Post(new{kind="socialError",error="Дождитесь завершения подключения."});return;}
        if(action=="status"){FriendStatus();return;}
        working=true;
        try{
            if(mesh!=null){
                if(action=="disconnect"){SaveSetup(setup! with{Auto=false});StopSync();FriendStatus();SyncState();return;}
                byte[]? art=null;
                if(action=="invite"){
                    var game=store.Games.FirstOrDefault(g=>g.Id==value)??throw new InvalidDataException("Выберите игру из библиотеки.");
                    value=game.Name;art=InviteCover.Create(folder,game.Cover??game.Hero);
                }
                mesh.Act(action,Arg("target"),value,avatar,art);PollSync();return;
            }
            switch(action){
                case "guest":
                    if(!guest&&!test)Process.Start(new ProcessStartInfo(AppFiles.Launcher,"--guest"){UseShellExecute=false});
                    break;
                case "host":
                    if(host!=null||social!=null)throw new IOException("Сначала отключитесь.");
                    if(value!="127.0.0.1"&&!Addresses().Contains(value))throw new IOException("Выберите доступный сетевой интерфейс.");
                    host=new FriendsHost(Path.Combine(folder,"friends-server"),IPAddress.Parse(value));
                    await host.Start();
                    peer=IPAddress.Loopback;pin=host.Fingerprint;
                    await Login(name,avatar,host.Code);
                    break;
                case "probe":
                    if(host!=null||social!=null)throw new IOException("Сначала отключитесь.");
                    if(!IPAddress.TryParse(value,out var address)||!IsPrivate(address))throw new IOException("Укажите IPv4 локальной сети или Radmin VPN.");
                    pin=null;peer=null;
                    var hash=await FriendsClient.Probe(address);
                    peer=address;pin=hash;
                    Post(new{kind="certificate",address=peer.ToString(),fingerprint=PrintPin(hash)});
                    break;
                case "join":
                    if(social!=null||host!=null)throw new IOException("Сначала отключитесь.");
                    await Login(name,avatar,value);break;
                case "disconnect":
                    await StopFriends();FriendStatus();break;
                case "profile":case "request":case "accept":case "decline":case "cancel":case "message":case "star":case "invite":case "yes":case "no":
                    if(!signedIn||social==null)throw new IOException("Нет соединения с сервером друзей.");
                    byte[]? thumbnail=null;
                    if(action=="invite"){
                        var game=store.Games.FirstOrDefault(g=>g.Id==value)??throw new IOException("Выберите игру из библиотеки.");
                        value=game.Name;
                        if(supportsCovers)thumbnail=InviteCover.Create(folder,game.Cover??game.Hero);
                    }
                    await social.Send(new(action,Arg("target"),value,avatar,Thumbnail:thumbnail));break;
            }
        }catch(Exception e){
            if(action=="host")await StopFriends();
            if(action=="join")ForgetSocket();
            string error=e switch{
                InvalidDataException=>e.Message,
                CryptographicException=>"Windows не предоставила доступ к ключам профиля. Проверьте вход в Windows.",
                IOException when action!="host"&&action!="probe"&&action!="join"=>e.Message,
                _ when action=="host"=>"Не удалось запустить сервер. Проверьте доступность порта 42871 и ключей Windows.",
                _=>"Не удалось подключиться. Проверьте адрес сервера, сертификат и доступ к сети."};
            Post(new{kind="socialError",error});
        }finally{working=false;}
    }
}
