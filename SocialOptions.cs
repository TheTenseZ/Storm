using System.Text.Json;

sealed partial class StormWindow {
    NotifyIcon? notification;
    long nextAlert;
    void ApplySocialOptions(JsonElement value){
        if(mesh==null)return;
        mesh.Presence=value.TryGetProperty("presence",out var p)&&p.GetString() is "invisible" or "dnd"?p.GetString()!:"online";
        mesh.Direct=value.TryGetProperty("direct",out var d)&&d.ValueKind==JsonValueKind.True;
        if(!mesh.Direct){transport?.Rooms.StopDirect();transport?.StopDiscovery();}
    }
    void NotifyFriend(string text){
        if(test||closing||text.Length is <1 or >220||mesh?.Presence=="dnd"||Environment.TickCount64<nextAlert)return;
        if(WindowState!=FormWindowState.Minimized&&ContainsFocus)return;
        nextAlert=Environment.TickCount64+2200;
        if(notification==null){
            notification=new NotifyIcon{Icon=Icon??SystemIcons.Application,Text="ШТОРМ",Visible=true};
            notification.BalloonTipClicked+=(_,_)=>{if(!closing&&!launched){WindowState=FormWindowState.Normal;Activate();web.Focus();}};
        }
        try{notification.ShowBalloonTip(4000,"ШТОРМ",text,ToolTipIcon.None);}catch(System.ComponentModel.Win32Exception){}
    }
}
