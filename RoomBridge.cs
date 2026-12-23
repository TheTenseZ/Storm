using System.Text.Json;

sealed partial class StormWindow {
    void ListenForRooms(SyncNetwork channel){
        channel.Rooms.Changed=note=>{
            if(channel==transport&&!closing)Post(channel.Rooms.View(note));
        };
        Post(channel.Rooms.View());
    }
    long interruptedAt;
    void WaitForLink(){
        if(transport==null)return;
        if(!transport.Embedded||transport.Rooms.Current==null||!wantLink){StopTransport();return;}
        if(interruptedAt==0){
            interruptedAt=Environment.TickCount64;
            transport.Rooms.Paused=true;
            Post(transport.Rooms.View("Восстанавливаем связь с группой…"));
            SyncState();
        }else if(Environment.TickCount64-interruptedAt>=45000)StopTransport();
    }
    void StopTransport(){
        interruptedAt=0;
        if(transport==null)return;
        bool active=transport.Rooms.Current!=null;
        transport.Dispose();transport=null;
        if(!closing)Post(new{kind="rooms",note=active?"Соединение с группой прервано. Комната закрыта.":"",me="",route="",current=(object?)null,code="",pending=false,gameAddress="",peers=Array.Empty<object>(),offers=Array.Empty<object>()});
    }
    void RoomAction(JsonElement msg){
        string Get(string k)=>msg.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
        string action=Get("action"),peer=Get("peer");
        if(action=="detect"){Post(new{kind="servers",ports=GamePorts.Local()});return;}
        if(action=="refresh"){PollSync();if(transport!=null)Post(transport.Rooms.View());return;}
        var rooms=transport?.Rooms??throw new InvalidDataException("Подключитесь к группе синхронизации.");
        if(rooms.Paused&&action!="leave")throw new InvalidDataException("Идёт восстановление связи.");
        switch(action){
            case "create":
                rooms.Create(Get("name"),Get("game"),msg.GetProperty("hidden").GetBoolean(),msg.GetProperty("limit").GetInt32(),msg.GetProperty("port").GetInt32());break;
            case "join":rooms.Join(peer,Get("code"));break;
            case "invite":rooms.Invite(peer);break;
            case "kick":rooms.Kick(peer);break;
            case "leave":rooms.Leave("Вы вышли из комнаты");break;
            case "copy":
                if(rooms.Destination!=""){Clipboard.SetText(rooms.Destination);Post(new{kind="syncNote",text="Адрес для игры скопирован"});}
                return;
            default:return;
        }
        PollSync();
    }
}
