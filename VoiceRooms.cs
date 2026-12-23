using Microsoft.AspNetCore.SignalR;
using System.Security.Cryptography;

sealed partial class SocialState {
    sealed class VoiceRoom(string name,string code) {
        public readonly string Name=name,Code=code;
        public readonly Dictionary<string,VoiceSeat> Members=[];
        public readonly Dictionary<string,string> Invited=[];
    }
    sealed class VoiceSeat {
        public readonly string Token=Guid.NewGuid().ToString("N");
        public bool Muted=true;
    }
    readonly Dictionary<string,VoiceRoom> rooms=[];
    VoiceRoom? CurrentRoom(string id)=>rooms.Values.FirstOrDefault(r=>r.Members.ContainsKey(id));
    void ExitVoice(string id){
        var r=CurrentRoom(id);
        if(r==null)return;
        r.Members.Remove(id);
        foreach(var key in r.Invited.Where(p=>p.Value==id).Select(p=>p.Key).ToArray())r.Invited.Remove(key);
        if(r.Members.Count==0)rooms.Remove(r.Code);
    }
    object VoiceView(string id){
        var r=CurrentRoom(id);
        return new{
            room=r==null?null:new{name=r.Name,code=r.Code,members=r.Members.Select(pair=>{
                var p=data.Players[pair.Key];
                return new{id=pair.Key,name=p.Name,avatar=p.Avatar,game=playing.GetValueOrDefault(pair.Key,""),
                    token=pair.Value.Token,muted=pair.Value.Muted};
            }).ToArray()},
            invites=rooms.Values.Where(x=>x.Invited.ContainsKey(id)).Select(x=>new{
                code=x.Code,name=x.Name,count=x.Members.Count,from=data.Players[x.Invited[id]].Name}).ToArray()
        };
    }
    public (string? destination,object? signal,string note) Voice(string connection,SocialCommand cmd){
        Throttle(connection);
        if(!online.TryGetValue(connection,out var id))throw new HubException("Сначала подключитесь.");
        var r=CurrentRoom(id);
        string target=cmd.Target??"";
        switch(cmd.Kind){
            case "voiceCreate":case "voiceJoin":
                if(r!=null)throw new HubException("Сначала покиньте текущий канал.");
                if(cmd.Kind=="voiceCreate"){
                    string code;
                    do{code=RandomNumberGenerator.GetInt32(10000000,100000000).ToString();}while(rooms.ContainsKey(code)||code==Code);
                    r=new(Clean(cmd.Value,24),code);
                    rooms.Add(code,r);
                }else if(!rooms.TryGetValue(cmd.Value??"",out r))throw new HubException("Проверьте код. Возможно, канал уже закрыт.");
                if(r.Members.Count>=4)throw new HubException("В канале уже четыре участника.");
                r.Invited.Remove(id);
                r.Members.Add(id,new());
                return (null,null,"");
            case "voiceDecline":
                if(rooms.TryGetValue(cmd.Value??"",out var invitation))invitation.Invited.Remove(id);
                return (null,null,"");
        }
        if(r==null||r.Members[id].Token!=cmd.Code)throw new HubException("Голосовой канал недоступен.");
        switch(cmd.Kind){
            case "voiceLeave":ExitVoice(id);break;
            case "voiceMute":r.Members[id].Muted=cmd.Value!="on";break;
            case "voiceInvite":
                if(!data.Players[id].Friends.Contains(target)||!online.ContainsValue(target))throw new HubException("Друг недоступен.");
                if(r.Members.ContainsKey(target))throw new HubException("Друг уже в канале.");
                if(r.Members.Count>=4)throw new HubException("Канал заполнен.");
                r.Invited[target]=id;
                return (null,null,"Приглашение в тусовку отправлено");
            case "voiceOffer":case "voiceAnswer":
                if(id==target||!r.Members.TryGetValue(target,out var seat)||seat.Token!=cmd.Key)
                    throw new HubException("Участник уже покинул канал.");
                if(cmd.Value is not {Length:>0 and <=16384}||!cmd.Value.StartsWith("v=0\r\n",StringComparison.Ordinal)
                    ||!cmd.Value.Contains("\nm=audio ")||cmd.Value.Split("\nm=").Length!=2)
                    throw new HubException("Не удалось согласовать звук.");
                return (online.Single(x=>x.Value==target).Key,new{kind="voiceSignal",from=id,token=cmd.Code,
                    toToken=cmd.Key,type=cmd.Kind=="voiceOffer"?"offer":"answer",sdp=cmd.Value},"");
            default:throw new HubException("Неизвестная команда канала.");
        }
        return (null,null,"");
    }
}
