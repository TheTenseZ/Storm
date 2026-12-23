using System.Text.Json;
using System.Net;
using System.Threading.Channels;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
static class SocialChecks {
#if LOCAL_TEST
 public static async Task VoiceHost(string root){
   using var rsa=RSA.Create(2048);
   var request=new CertificateRequest("CN=STORM Voice Test",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
   using var temp=request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1),DateTimeOffset.UtcNow.AddHours(1));
   int port=Random.Shared.Next(46000,49000);
   await using var host=new FriendsHost(root,IPAddress.Loopback,port,temp);
   await host.Start();
   Console.WriteLine(JsonSerializer.Serialize(new{port,code=host.Code}));
   await Console.In.ReadLineAsync();
 }
#endif
 sealed class Probe : IDisposable {
   public readonly FriendsClient Client;
   readonly Channel<JsonElement> inbox=Channel.CreateUnbounded<JsonElement>();
   public Probe(){Client=new FriendsClient(x=>inbox.Writer.TryWrite(x),reason=>inbox.Writer.TryComplete(new IOException(reason)));}
   public async Task<JsonElement> Until(Func<JsonElement,bool> predicate){
     using var cts=new CancellationTokenSource(6500);
     while(true){var x=await inbox.Reader.ReadAsync(cts.Token);if(predicate(x))return x;}
   }
   public Task<JsonElement> Count(string property,int count)=>Until(x=>x.TryGetProperty(property,out var items)&&items.GetArrayLength()==count);
   public void Dispose()=>Client.Dispose();
 }
 public static async Task Run(string root){
   string dir=Path.Combine(root,"friends");
   int port=Random.Shared.Next(46000,49000);
   var loop=IPAddress.Loopback;
   string aKey,bKey,aId,bId,pin;
#if LOCAL_TEST
   Console.WriteLine("Isolated WS loopback test. TLS and DPAPI not exercised.");
   using var rsa=RSA.Create(2048);
   var request=new CertificateRequest("CN=STORM Test",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
   using var temp=request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1),DateTimeOffset.UtcNow.AddHours(1));
   X509Certificate2 TestCert()=>X509CertificateLoader.LoadPkcs12(temp.Export(X509ContentType.Pfx),null,X509KeyStorageFlags.EphemeralKeySet);
#else
   X509Certificate2? TestCert()=>null;
#endif
   await using(var host=new FriendsHost(dir,loop,port,TestCert())){
    await host.Start();
#if LOCAL_TEST
    pin=host.Fingerprint;
    aKey=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    bKey=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
#else
    pin=await FriendsClient.Probe(loop,port);
    if(host.Fingerprint!=pin)throw new Exception("Certificate mismatch");
    aKey=FriendsClient.DeviceKey(Path.Combine(root,"a"),pin);
    bKey=FriendsClient.DeviceKey(Path.Combine(root,"b"),pin);
#endif
    using var a=new Probe();using var b=new Probe();using var bad=new Probe();
    await bad.Client.Connect(loop,pin,new("login","","Guest",2,bKey,"00000000"),port);
    await bad.Until(m=>m.GetProperty("kind").GetString()=="socialError");
    await a.Client.Connect(loop,pin,new("login","","Север",3,aKey,host.Code),port);
    aId=(await a.Count("friends",0)).GetProperty("id").GetString()!;
    await b.Client.Connect(loop,pin,new("login","","Ветер",1,bKey,host.Code),port);
    bId=(await b.Count("friends",0)).GetProperty("id").GetString()!;
    await a.Client.Send(new("message",bId,"refused"));
    await a.Until(m=>m.GetProperty("kind").GetString()=="socialError");
    await a.Client.Send(new("request",bId));await b.Count("incoming",1);
    await b.Client.Send(new("accept",aId));await b.Count("friends",1);await a.Count("friends",1);
    await a.Client.Send(new("star",bId));await a.Until(m=>m.GetProperty("friends")[0].GetProperty("star").GetBoolean());
    await b.Client.Send(new("game","","Test Game"));
    await a.Until(m=>m.GetProperty("friends")[0].GetProperty("game").GetString()=="Test Game");
    await a.Client.Send(new("message",bId,"Привет!"));
    if((await b.Count("messages",1)).GetProperty("messages")[0].GetProperty("text").GetString()!="Привет!")throw new Exception("Chat");
    string imagePath=Path.Combine(root,"cover.png");
    using(var bitmap=new Bitmap(240,360)){
        using(var g=Graphics.FromImage(bitmap))g.Clear(Color.DarkViolet);
        bitmap.Save(imagePath,System.Drawing.Imaging.ImageFormat.Png);
    }
    var thumb=InviteCover.Create(root,Discovery.Cache(root,imagePath));
    if(!InviteCover.Valid(thumb)||InviteCover.Valid(new byte[50])||InviteCover.Create(root,"../cover.png")!=null)throw new Exception("Thumbnail");
    await b.Client.Send(new("invite",aId,"First Game"));
    await b.Client.Send(new("invite",aId,"Test Game",Thumbnail:thumb));
    var delivery=await a.Count("messages",3);
    var first=delivery.GetProperty("messages")[1].GetProperty("id").GetString()!;
    var second=delivery.GetProperty("messages")[2];
    var id=second.GetProperty("id").GetString()!;
    string art=second.GetProperty("art").GetString()!;
    if(!delivery.GetProperty("covers").GetProperty(art).GetBytesFromBase64().SequenceEqual(thumb!))throw new Exception("Cover transfer");
    await a.Client.Send(new("yes",bId,id));
    var result=await b.Until(m=>m.GetProperty("messages").GetArrayLength()==3&&m.GetProperty("messages")[2].GetProperty("answer").GetString()=="yes");
    if(result.GetProperty("messages")[1].GetProperty("answer").GetString()!="")throw new Exception("Wrong invitation answered");
    await a.Client.Send(new("no",bId,id));await a.Until(m=>m.GetProperty("kind").GetString()=="socialError");
    await a.Client.Send(new("no",bId,first));await b.Until(m=>m.GetProperty("messages")[1].GetProperty("answer").GetString()=="no");
    Console.WriteLine("Cover transfer, individual replies and duplicate rejection OK");
    static JsonElement Room(JsonElement x)=>x.GetProperty("voice").GetProperty("room");
    static bool InRoom(JsonElement x,int count)=>x.TryGetProperty("voice",out _)&&Room(x).ValueKind==JsonValueKind.Object&&Room(x).GetProperty("members").GetArrayLength()==count;
    await a.Client.Send(new("voiceCreate","","Ночная смена"));
    var room=Room(await a.Until(m=>InRoom(m,1)));
    var code=room.GetProperty("code").GetString()!;
    var token=room.GetProperty("members")[0].GetProperty("token").GetString()!;
    await a.Client.Send(new("voiceInvite",bId,Code:token));
    await b.Until(m=>m.GetProperty("voice").GetProperty("invites").GetArrayLength()==1);
    await b.Client.Send(new("voiceJoin","",code));
    var members=Room(await a.Until(m=>InRoom(m,2))).GetProperty("members");
    var remote=members[1].GetProperty("token").GetString()!;
    string sample="v=0\r\nm=audio 9 UDP/TLS/RTP/SAVPF 111\r\n";
    await a.Client.Send(new("voiceOffer",bId,sample,Key:"stale",Code:token));
    await a.Until(m=>m.GetProperty("kind").GetString()=="socialError");
    await a.Client.Send(new("voiceOffer",bId,sample,Key:remote,Code:token));
    var received=await b.Until(m=>m.GetProperty("kind").GetString()=="voiceSignal");
    if(received.GetProperty("from").GetString()!=aId||received.GetProperty("sdp").GetString()!=sample)throw new Exception("Signaling");
    await b.Client.Send(new("voiceMute",Value:"on",Code:remote));
    await a.Until(m=>InRoom(m,2)&&!Room(m).GetProperty("members")[1].GetProperty("muted").GetBoolean());
    b.Dispose();
    await a.Until(m=>InRoom(m,1)&&!m.GetProperty("friends")[0].GetProperty("online").GetBoolean());
    await a.Client.Send(new("voiceLeave",Code:token));
    await a.Until(m=>Room(m).ValueKind==JsonValueKind.Null);
    Console.WriteLine("Native voice membership, invite, stale token, signaling, mic and disconnect OK");
    await a.Client.Send(new("message",bId,"До завтра"));await a.Count("messages",4);
    Console.WriteLine("Accounts, access, requests, presence, favorites, game, messages, invitation, offline OK");
   }
   string profile=Path.Combine(root,"profile"),savedId;
   using(var db=new Store(profile)){
    db.Write("prefs","{\"profile\":\"Ветер\",\"avatar\":1}");
    using var first=StormIdentity.Load(db);
    savedId=first.Id;
    if(savedId.Length!=16||!savedId.All(char.IsAsciiDigit))throw new Exception("ID format");
   }
   using var account=new Store(profile);
   using var owner=StormIdentity.Load(account);
   using var guestDb=new Store(Path.Combine(root,"guest"));
   using var guest=StormIdentity.Load(guestDb);
   if(owner.Id!=savedId||owner.Id==guest.Id||!account.Read("prefs")!.Contains("Ветер"))throw new Exception("Profile persistence");
   await using(var host=new FriendsHost(dir,loop,port,TestCert())){
    await host.Start();
    if(pin!=host.Fingerprint)throw new Exception("Host identity");
    using var b=new Probe();
    await b.Client.Connect(loop,pin,new("login","","Ветер",1,bKey,host.Code),port,owner);
    var snapshot=await b.Count("messages",4);
    if(snapshot.GetProperty("stormId").GetString()!=savedId||snapshot.GetProperty("friends")[0].GetProperty("id").GetString()!=aId)throw new Exception("Migration");
    if(snapshot.GetProperty("id").GetString()!=bId||snapshot.GetProperty("messages")[3].GetProperty("text").GetString()!="До завтра"||snapshot.GetProperty("covers").EnumerateObject().Count()!=1)throw new Exception("Persistence");
    Console.WriteLine("Server restart, account identity and offline delivery OK");
   }
   await using(var host=new FriendsHost(dir,loop,port,TestCert())){
    await host.Start();
    using var wrong=new Probe();using var old=new Probe();using var right=new Probe();
    var login=new SocialCommand("login","","Ветер",1,bKey,host.Code);
    await wrong.Client.Connect(loop,pin,login,port,guest);
    await wrong.Until(m=>m.GetProperty("kind").GetString()=="socialError");
    await old.Client.Connect(loop,pin,login,port);
    await old.Until(m=>m.GetProperty("kind").GetString()=="socialError");
    await right.Client.Connect(loop,pin,login,port,owner);
    if((await right.Count("messages",4)).GetProperty("stormId").GetString()!=savedId)throw new Exception("Bound profile");
   }
   await using(var host=new FriendsHost(Path.Combine(root,"second-host"),loop,port,TestCert())){
    await host.Start();
    using var x=new Probe();using var y=new Probe();
    await x.Client.Connect(loop,host.Fingerprint,new("login","","Ветер",1,Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),host.Code),port,owner);
    var contact=await x.Count("friends",0);
    if(contact.GetProperty("stormId").GetString()!=savedId||contact.GetProperty("messages").GetArrayLength()!=0)throw new Exception("Second host");
    await y.Client.Connect(loop,host.Fingerprint,new("login","","Гость",2,aKey,host.Code),port,guest);
    await y.Count("friends",0);
    if(!StormIdentity.IsHandle("Зима#0017")||StormIdentity.IsHandle("Зима#017")||
       StormIdentity.Handle("Зима","1234567890120017")!="Зима#0017")throw new Exception("Short tag");
    await y.Client.Send(new("request","Чужой#"+savedId[^4..]));
    await y.Until(m=>m.GetProperty("kind").GetString()=="socialError");
    await y.Client.Send(new("request","ветер#"+savedId[^4..]));
    var incoming=await x.Count("incoming",1);
    if(incoming.GetProperty("incoming")[0].GetProperty("stormId").GetString()!=guest.Id)throw new Exception("Lookup");
    await x.Client.Send(new("accept",incoming.GetProperty("incoming")[0].GetProperty("id").GetString()!));
    await x.Client.Send(new("profile","","Смена имени",4));
    await y.Until(m=>m.GetProperty("friends").GetArrayLength()==1&&m.GetProperty("friends")[0].GetProperty("name").GetString()=="Смена имени"&&m.GetProperty("friends")[0].GetProperty("stormId").GetString()==savedId);
   }
   guestDb.Write("storm-identity-v1","invalid");
   try{using var bad=StormIdentity.Load(guestDb);throw new Exception("Replaced damaged ID");}catch(FormatException){}
   if(guestDb.Read("storm-identity-v1")!="invalid")throw new Exception("Overwrote damaged ID");
   Console.WriteLine("Permanent ID, two servers, v0.4 migration, signed login, isolation, lookup, rename and damaged storage OK");
 }
}
