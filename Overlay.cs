using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
sealed partial class StormWindow {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
    // Never restore the minimized launcher to show an overlay. The game remains
    // the foreground window. Reuse the live WebView so voice and chat stay connected.
    sealed class PanelHost:Form {
        public PanelHost(){
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
            AutoScaleMode=AutoScaleMode.None;BackColor=Color.FromArgb(9,8,17);
            TopMost=true;
        }
        protected override bool ShowWithoutActivation=>true;
        protected override CreateParams CreateParams {
            get{var cp=base.CreateParams;cp.ExStyle|=0x08000000|0x80;return cp;} // NOACTIVATE | TOOLWINDOW
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==0x21){m.Result=(IntPtr)3;return;} // WM_MOUSEACTIVATE: MA_NOACTIVATE
            base.WndProc(ref m);
        }
        public void Present(Rectangle area){
            Bounds=area;
            Show();
            // WinForms can constrain Bounds to the work area during a DPI change.
            SetWindowPos(Handle,(IntPtr)(-1),area.X,area.Y,area.Width,area.Height,0x0010|0x0040);
        }
    }
    const int HotId=0x52A;
    Game? activeGame;
    bool gamePanel,shortcut,lowMemory;
    long gameStart;
    IntPtr gameWindow;
    PanelHost? overlayHost;
    static readonly (Keys Key,string Action)[] PanelKeys=[
        (Keys.Up,"up"),(Keys.Down,"down"),(Keys.Left,"left"),(Keys.Right,"right"),(Keys.Return,"ok"),
        (Keys.Escape,"back"),(Keys.Back,"back"),(Keys.Space,"ok"),(Keys.PageUp,"pageup"),(Keys.PageDown,"pagedown"),
        (Keys.Q,"prev"),(Keys.E,"next"),(Keys.X,"x"),(Keys.Y,"y"),(Keys.F1,"menu")];
    readonly HashSet<int> panelKeys=new();
    void EnablePanelKeys(){
        if(test)return;
        for(int i=0;i<PanelKeys.Length;i++){
            int id=HotId+1+i;
            if(RegisterHotKey(Handle,id,0x4000,(uint)PanelKeys[i].Key))panelKeys.Add(id);
        }
    }
    void DropPanelKeys(){
        foreach(int id in panelKeys)UnregisterHotKey(Handle,id);
        panelKeys.Clear();
    }
    bool PanelEnabled(){
        try{using var raw=System.Text.Json.JsonDocument.Parse(store.Read("prefs")??"{}");
            return !raw.RootElement.TryGetProperty("gamePanel",out var enabled)||enabled.ValueKind!=System.Text.Json.JsonValueKind.False;
        }catch{return true;}
    }
    void TuneInput(){
        if(closing)return;
        bool hidden=!gamePanel&&(WindowState==FormWindowState.Minimized||
            (launched&&!waitingClient&&!ContainsFocus&&ActiveForm!=this));
        input.Interval=hidden?(activeGame==null?400:pad.Connected?32:115):!gamePanel&&!ContainsFocus&&ActiveForm!=this?150:pad.Connected?16:90;
        if(lowMemory==hidden||web.CoreWebView2==null)return;
        try{
            web.CoreWebView2.MemoryUsageTargetLevel=hidden?CoreWebView2MemoryUsageTargetLevel.Low:CoreWebView2MemoryUsageTargetLevel.Normal;
            lowMemory=hidden;
        }catch(Exception ex)when(ex is NotImplementedException or COMException or InvalidOperationException or NotSupportedException){}
    }
    void PollPad(){
        if(gamePanel&&!test){
            var foreground=GetForegroundWindow();
            if(foreground!=IntPtr.Zero&&foreground!=gameWindow&&foreground!=overlayHost?.Handle){
                HidePanel();return;
            }
        }
        bool active=loaded&&(gamePanel||(ContainsFocus||ActiveForm==this)&&WindowState!=FormWindowState.Minimized);
        if(!active&&activeGame==null)return;
        pad.Poll(active,key=>{
            if(key=="bind"){Post(new{kind="padBind",mask=pad.Captured});return;}
            if(key=="overlay"){TogglePanel();return;}
            if(key=="device")TuneInput();
            if(active||key=="device")Post(new{kind="input",key,repeat=pad.Repeating,ps=pad.PS,name=pad.Name});
        },activeGame!=null,gamePanel);
    }
    void BeginGamePanel(Game game){
        if(!PanelEnabled())return;
        activeGame=game;gameStart=Environment.TickCount64;
        bindings=OverlayBindings.Read(store.Read("prefs"));
        pad.OverlayMask=bindings.Pad;
        pad.Capture(false);
        if(!test)shortcut=bindings.Mouse?MouseEvents(true):RegisterHotKey(Handle,HotId,0x4000u|(uint)bindings.Modifiers,(uint)bindings.Key);
        if(!test&&!shortcut)Post(new{kind="panelBusy"});
    }
    void ReleaseShortcut(){if(shortcut){if(bindings.Mouse)MouseEvents(false);else UnregisterHotKey(Handle,HotId);shortcut=false;}}
    protected override void WndProc(ref Message m){
        if(m.Msg==0xff && shortcut && bindings.Mouse)OnMousePacket(m.LParam);
        if(m.Msg==0x0312&&shortcut&&!bindings.Mouse&&m.WParam==(IntPtr)HotId){TogglePanel();return;}
        if(m.Msg==0x0312&&gamePanel&&panelKeys.Contains((int)m.WParam)){
            if(GetForegroundWindow()==gameWindow)Post(new{kind="panelKey",key=PanelKeys[(int)m.WParam-HotId-1].Action});
            else HidePanel();
            return;
        }
        base.WndProc(ref m);
    }
    void TogglePanel(){
        if(activeGame==null||closing)return;
        if(gamePanel){HidePanel();return;}
        gameWindow=GetForegroundWindow();
        var area=Screen.FromHandle(gameWindow).Bounds;
        overlayHost=new PanelHost{Opacity=test?0:.90};
        gamePanel=true;
        try{
            overlayHost.Controls.Add(web);
            overlayHost.Present(area);
            EnablePanelKeys();
            TuneInput();
            Post(new{kind="gamePanel",active=true,name=activeGame.Name,seconds=(Environment.TickCount64-gameStart)/1000,shortcut});
        }catch(Exception ex) when(ex is InvalidOperationException or COMException or System.ComponentModel.Win32Exception){
            HidePanel();
            Post(new{kind="error",error="Не удалось показать оверлей. Попробуйте безрамочный режим игры."});
        }
    }
    void HidePanel(){
        if(!gamePanel)return;
        gamePanel=false;
        DropPanelKeys();
        overlayHost?.Hide();
        if(web.Parent!=this)Controls.Add(web);
        overlayHost?.Dispose();overlayHost=null;
        gameWindow=IntPtr.Zero;
        Post(new{kind="gamePanel",active=false});
        TuneInput();
    }
    void EndGamePanel(){
        if(gamePanel)HidePanel();
        ReleaseShortcut();activeGame=null;
        TuneInput();
    }
}
