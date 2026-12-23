using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

static class LocalSecrets {
    public static string Seal(byte[] bytes){
#if LOCAL_TEST
        return Convert.ToBase64String(bytes);
#else
        return Convert.ToBase64String(ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
#endif
    }
    public static byte[] Open(string encoded){
#if LOCAL_TEST
        return Convert.FromBase64String(encoded);
#else
        return ProtectedData.Unprotect(Convert.FromBase64String(encoded),null,DataProtectionScope.CurrentUser);
#endif
    }
}
sealed record PeerCard(string Id,string Name,int Avatar,long Version,byte[] Signing,byte[] Encryption,byte[] Signature);
sealed record Packet(string Id,string From,string To,long Order,DateTimeOffset Sent,byte[] ForSender,byte[] ForRecipient,byte[] Encrypted,byte[] Signature);
sealed record PrivateAction(string Kind,string Text,string Reference,byte[]? Art);
sealed record UpdateBatch(PeerCard[] Cards,Packet[] Packets);
sealed class SyncLog {
    public Dictionary<string,PeerCard> Cards{get;set;}=[];
    public Dictionary<string,Packet> Packets{get;set;}=[];
    public HashSet<string> Stars{get;set;}=[];
}
static class SealedData {
    public static byte[] Encrypt(byte[] key,byte[] plain,byte[] context){
        byte[] output=new byte[28+plain.Length];
        RandomNumberGenerator.Fill(output.AsSpan(0,12));
        using var cipher=new AesGcm(key,16);
        cipher.Encrypt(output.AsSpan(0,12),plain,output.AsSpan(28),output.AsSpan(12,16),context);
        return output;
    }
    public static byte[] Decrypt(byte[] key,byte[] packet,byte[] context){
        if(packet.Length<28)throw new InvalidDataException();
        byte[] result=new byte[packet.Length-28];
        using var cipher=new AesGcm(key,16);
        cipher.Decrypt(packet.AsSpan(0,12),packet.AsSpan(28),packet.AsSpan(12,16),result,context);
        return result;
    }
}
// The group replicates signed envelopes. Only the two endpoints have a wrapped message key.
sealed class SyncBook:IDisposable {
    readonly Store db;
    readonly StormIdentity identity;
    readonly RSA box=RSA.Create();
    readonly string group,storage;
    SyncLog log;
    readonly Dictionary<string,PrivateAction> opened=[];
    readonly Dictionary<string,(long Seen,string Game,string Status)> online=[];
    public string Id=>identity.Id;
    public MeshVoice Voice{get;}
    public PeerCard Self=>log.Cards[Id];
    public int Count=>log.Cards.Count;
    public int Active=>online.Count;
    public bool Visible(string id)=>online.ContainsKey(id);
    public string Game="";
    public bool Direct;
    public string Presence="online";
    public string PublicGame=>Presence=="invisible"?"":Game;
    public Action<string>? Changed;
    public string[] Inventory()=>log.Packets.Keys.ToArray();
    public string Digest(){
        var records=log.Cards.Values.Select(c=>c.Id+"-"+c.Version).Concat(log.Packets.Keys).Order(StringComparer.Ordinal);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(",",records))));
    }
    public SyncBook(Store db,StormIdentity identity,byte[] secret,string name,int avatar){
        this.db=db;this.identity=identity;Voice=new(this);
        group=Convert.ToHexString(SHA256.HashData(secret));
        storage="sync-v1-"+group;
        var saved=db.Read("sync-rsa-"+Id);
        if(saved==null){
            box.KeySize=2048;
            var raw=box.ExportPkcs8PrivateKey();
            try{db.Write("sync-rsa-"+Id,LocalSecrets.Seal(raw));}
            finally{CryptographicOperations.ZeroMemory(raw);}
        }else{
            var raw=LocalSecrets.Open(saved);
            try{box.ImportPkcs8PrivateKey(raw,out _);}finally{CryptographicOperations.ZeroMemory(raw);}
        }
        log=JsonSerializer.Deserialize<SyncLog>(db.Read(storage)??"{}")??new();
        if(log.Cards.TryGetValue(Id,out var old)&&(!old.Signing.SequenceEqual(identity.PublicKey)||!old.Encryption.SequenceEqual(box.ExportSubjectPublicKeyInfo())))
            throw new InvalidDataException("Профиль группы принадлежит другому ключу.");
        foreach(var packet in log.Packets.Values)Open(packet);
        Profile(name,avatar);
    }
    public void Dispose()=>box.Dispose();
    byte[] Data<T>(string purpose,T item)=>JsonSerializer.SerializeToUtf8Bytes(new object[]{"STORM/sync/1",group,purpose,item!});
    byte[] Header(Packet p)=>Data("message",new{p.Id,p.From,p.To,p.Order,p.Sent});
    byte[] CardBytes(PeerCard card)=>Data("profile",card with{Signature=[]});
    byte[] PacketBytes(Packet p)=>Data("envelope",p with{Signature=[]});
    public byte[] SignSession(byte[] nonce,string game)=>identity.SignSync(Data("session",new{nonce,game}));
    public bool Authentic(PeerCard card,byte[] nonce,string game,byte[] sig)=>
        Valid(card)&&game is {Length:<=256}&&StormIdentity.CheckSync(card.Signing,Data("session",new{nonce,game}),sig);
    bool Valid(PeerCard c){
        if(c==null||c.Signing is not {Length:64}||c.Encryption is not {Length:>=260 and <=360}||
            c.Id!=StormIdentity.Number(c.Signing)||c.Version is <1 or >9000000000000000||c.Avatar is <0 or >8||
            string.IsNullOrWhiteSpace(c.Name)||c.Name.Length>16||c.Name.Any(char.IsControl))return false;
        if(log.Cards.TryGetValue(c.Id,out var prior)&&(!prior.Signing.SequenceEqual(c.Signing)||!prior.Encryption.SequenceEqual(c.Encryption)))return false;
        if(!StormIdentity.CheckSync(c.Signing,CardBytes(c),c.Signature))return false;
        using var peer=RSA.Create();
        peer.ImportSubjectPublicKeyInfo(c.Encryption,out int used);
        return used==c.Encryption.Length&&peer.KeySize==2048;
    }
    void Commit(string note=""){
        try{db.Write(storage,JsonSerializer.Serialize(log));}
        catch{
            log=JsonSerializer.Deserialize<SyncLog>(db.Read(storage)??"{}")??new();
            opened.Clear();foreach(var p in log.Packets.Values)Open(p);
            throw;
        }
        Changed?.Invoke(note);
    }
    public void Profile(string name,int avatar){
        name=name.Trim();
        if(string.IsNullOrEmpty(name)||name.Length>16||name.Any(char.IsControl))throw new InvalidDataException("Проверьте имя.");
        if(log.Cards.TryGetValue(Id,out var old)&&old.Name==name&&old.Avatar==avatar)return;
        var card=new PeerCard(Id,name,Math.Clamp(avatar,0,8),(old?.Version??0)+1,identity.PublicKey,box.ExportSubjectPublicKeyInfo(),[]);
        log.Cards[Id]=card with{Signature=identity.SignSync(CardBytes(card))};
        Commit();
    }
    public void Seen(string id,string game,string presence="online"){
        if(presence=="invisible"){
            if(online.Remove(id))Changed?.Invoke("");
            return;
        }
        if(presence!="dnd")presence="online";
        bool change=!online.TryGetValue(id,out var status)||status.Game!=game||status.Status!=presence;
        online[id]=(Environment.TickCount64,game,presence);
        if(change)Changed?.Invoke("");
    }
    public void Expire(){
        var expired=online.Where(x=>Environment.TickCount64-x.Value.Seen>12000).Select(x=>x.Key).ToArray();
        foreach(var id in expired)online.Remove(id);
        if(expired.Length>0)Changed?.Invoke("");
    }
    public UpdateBatch Missing(string[] known){
        if(known==null||known.Length>4096)throw new InvalidDataException();
        var ids=known.ToHashSet();
        return new(log.Cards.Values.ToArray(),log.Packets.Values.Where(x=>!ids.Contains(x.Id)).OrderBy(x=>x.Order).ThenBy(x=>x.Id).Take(24).ToArray());
    }
    void Open(Packet p){
        if(p.From!=Id&&p.To!=Id)return;
        var secret=box.Decrypt(p.From==Id?p.ForSender:p.ForRecipient,RSAEncryptionPadding.OaepSHA256);
        try{
            var plain=SealedData.Decrypt(secret,p.Encrypted,Header(p));
            var value=JsonSerializer.Deserialize<PrivateAction>(plain);
            if(value?.Text is not {Length:<=400}||value.Reference is not {Length:<=32}||
               value.Kind is not ("request" or "accept" or "cancel" or "decline" or "message" or "invite" or "yes" or "no" or "receipt"))throw new InvalidDataException();
            opened[p.Id]=value;
        }finally{CryptographicOperations.ZeroMemory(secret);}
    }
    void Add(string to,string kind,string text="",string reference="",byte[]? art=null){
        if(log.Packets.Count>=4096)throw new InvalidDataException("Журнал группы заполнен. Новые сообщения пока не отправляются.");
        using var target=RSA.Create();
        target.ImportSubjectPublicKeyInfo(log.Cards[to].Encryption,out _);
        byte[] secret=RandomNumberGenerator.GetBytes(32);
        try{
            var body=new PrivateAction(kind,text,reference,art);
            var p=new Packet(Guid.NewGuid().ToString("N"),Id,to,log.Packets.Values.Select(x=>x.Order).DefaultIfEmpty().Max()+1,DateTimeOffset.UtcNow,
                box.Encrypt(secret,RSAEncryptionPadding.OaepSHA256),target.Encrypt(secret,RSAEncryptionPadding.OaepSHA256),[],[]);
            p=p with{Encrypted=SealedData.Encrypt(secret,JsonSerializer.SerializeToUtf8Bytes(body),Header(p))};
            log.Packets.Add(p.Id,p with{Signature=identity.SignSync(PacketBytes(p))});
            opened[p.Id]=body;
        }finally{CryptographicOperations.ZeroMemory(secret);}
    }
    public void Merge(UpdateBatch batch){
        if(batch.Cards is not {Length:<=48}||batch.Packets is not {Length:<=24})throw new InvalidDataException();
        bool changed=false;
        foreach(var c in batch.Cards){
            if(c==null||c.Id==null||c.Id==Id)continue;
            if(log.Cards.TryGetValue(c.Id,out var old)?old.Version>=c.Version:log.Cards.Count>=48)continue;
            if(!Valid(c))continue;
            log.Cards[c.Id]=c;changed=true;
        }
        foreach(var p in batch.Packets){
            if(p==null||p.From==null||p.To==null||p.From==p.To||p.Id is not {Length:32}||!Guid.TryParseExact(p.Id,"N",out _)||
              log.Packets.ContainsKey(p.Id)||!log.Cards.TryGetValue(p.From,out var owner)||!log.Cards.ContainsKey(p.To)||
              p.Order is <1 or >9000000000000000||p.Encrypted is not {Length:>=28 and <=14000}||
              p.ForSender is not {Length:256}||p.ForRecipient is not {Length:256}||
              !StormIdentity.CheckSync(owner.Signing,PacketBytes(p),p.Signature))continue;
            if(log.Packets.Count>=4096)break;
            try{Open(p);}catch(Exception e)when(e is CryptographicException or JsonException or InvalidDataException){continue;}
            log.Packets.Add(p.Id,p);changed=true;
        }
        if(!changed)return;
        var state=Reduce();
        foreach(var p in state.Messages.Values.Where(m=>m.To==Id&&!state.Received.Contains(m.Id))){
            if(log.Packets.Count>=4096)break;
            Add(p.From,"receipt",reference:p.Id);
        }
        Commit();
    }
    sealed class State {
        public HashSet<string> Friends=[];
        public Dictionary<string,Packet> Incoming=[],Outgoing=[];
        public Dictionary<string,Letter> Messages=[];
        public HashSet<string> Received=[];
    }
    State Reduce(){
        var s=new State();
        foreach(var p in log.Packets.Values.Where(p=>opened.ContainsKey(p.Id)).OrderBy(p=>p.Order).ThenBy(p=>p.Id,StringComparer.Ordinal)){
            var a=opened[p.Id];
            bool mine=p.From==Id;
            string other=mine?p.To:p.From;
            var sent=mine?s.Outgoing:s.Incoming;
            var reverse=mine?s.Incoming:s.Outgoing;
            if(a.Kind=="request"&&!s.Friends.Contains(other)){sent[other]=p;continue;}
            if(a.Kind=="cancel"&&sent.GetValueOrDefault(other)?.Id==a.Reference)sent.Remove(other);
            if((a.Kind=="accept"||a.Kind=="decline")&&reverse.GetValueOrDefault(other)?.Id==a.Reference){
                reverse.Remove(other);
                if(a.Kind=="accept"){s.Friends.Add(other);sent.Remove(other);}
            }
            if(!s.Friends.Contains(other))continue;
            if(a.Kind is "message" or "invite"){
                s.Messages[p.Id]=new(p.Id,p.From,p.To,a.Text,p.Sent,a.Kind=="invite"?a.Text:"",Art:InviteCover.Valid(a.Art)?p.Id:null);
            }else if(s.Messages.TryGetValue(a.Reference,out var original)&&original.From==p.To&&original.To==p.From){
                if(a.Kind=="receipt")s.Received.Add(original.Id);
                if((a.Kind=="yes"||a.Kind=="no")&&original.Game!=""&&original.Answer=="")
                   s.Messages[original.Id]=original with{Answer=a.Kind};
            }
        }
        return s;
    }
    public bool Friend(string id)=>Reduce().Friends.Contains(id);
    public void Act(string action,string target,string value,int avatar=0,byte[]? art=null){
        if(action=="profile"){Profile(value,avatar);return;}
        var s=Reduce();
        if(action=="request"){
            var matches=log.Cards.Values.Where(c=>c.Id==target||string.Equals(StormIdentity.Handle(c.Name,c.Id),target,StringComparison.OrdinalIgnoreCase)).ToArray();
            if(matches.Length!=1)throw new InvalidDataException(matches.Length>1?"Совпадают ник и ID. Попросите друга изменить ник.":"Игрок не найден. Сначала синхронизируйте профили в одной группе.");
            target=matches[0].Id;
            if(target==Id||s.Friends.Contains(target)||s.Outgoing.ContainsKey(target)||s.Incoming.ContainsKey(target))throw new InvalidDataException("Проверьте список друзей и заявки.");
            Add(target,"request");Commit("Заявка отправлена");return;
        }
        if(action is "cancel" or "accept" or "decline"){
            if(!(action=="cancel"?s.Outgoing:s.Incoming).TryGetValue(target,out var request))throw new InvalidDataException("Заявка уже недоступна.");
            Add(target,action,reference:request.Id);Commit();return;
        }
        if(!s.Friends.Contains(target))throw new InvalidDataException("Сначала добавьте друга.");
        switch(action){
            case "star":if(!log.Stars.Add(target))log.Stars.Remove(target);break;
            case "message":case "invite":
                if(string.IsNullOrWhiteSpace(value)||value.Length>400||value.Any(char.IsControl))throw new InvalidDataException("Проверьте сообщение.");
                Add(target,action,value,art:action=="invite"&&InviteCover.Valid(art)?art:null);break;
            case "yes":case "no":
                if(!s.Messages.TryGetValue(value,out var msg)||msg.From!=target||msg.To!=Id||msg.Game==""||msg.Answer!="")throw new InvalidDataException("Приглашение недоступно.");
                Add(target,action,reference:value);break;
            default:throw new InvalidDataException("Команда недоступна.");
        }
        Commit();
    }
    public object View(string note=""){
        var s=Reduce();
        object Info(string id){
            var c=log.Cards[id];
            bool live=online.TryGetValue(id,out var status);
            return new{id,stormId=id,name=c.Name,avatar=c.Avatar,online=live,presence=live?status.Status:"offline",game=live?status.Game:"",star=log.Stars.Contains(id)};
        }
        var visible=s.Messages.Values.GroupBy(m=>m.From==Id?m.To:m.From).SelectMany(g=>g.TakeLast(100))
            .OrderBy(m=>log.Packets[m.Id].Order).ThenBy(m=>m.Id,StringComparer.Ordinal).ToArray();
        var messages=visible.Select(m=>new{id=m.Id,from=m.From,to=m.To,text=m.Text,game=m.Game,answer=m.Answer,sent=m.Sent,art=m.Art,delivered=s.Received.Contains(m.Id)}).ToArray();
        return new{kind="social",id=Id,stormId=Id,mesh=true,voice=Voice.View(),note,friends=s.Friends.Select(Info).ToArray(),
            incoming=s.Incoming.Keys.Select(Info).ToArray(),outgoing=s.Outgoing.Keys.Select(Info).ToArray(),messages,
            covers=visible.Where(m=>m.Art!=null).TakeLast(64).ToDictionary(m=>m.Id,m=>opened[m.Id].Art)};
    }
}
