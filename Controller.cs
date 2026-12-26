using System.Runtime.InteropServices;

sealed class Controller : IDisposable
{
    const string Dll="SDL3.dll";
    [DllImport(Dll)] static extern byte SDL_Init(uint flags);
    [DllImport(Dll)] static extern void SDL_Quit();
    [DllImport(Dll)] static extern void SDL_PumpEvents();
    [DllImport(Dll)] static extern void SDL_FlushEvents(uint min,uint max);
    [DllImport(Dll)] static extern IntPtr SDL_GetGamepads(out int count);
    [DllImport(Dll)] static extern void SDL_free(IntPtr ptr);
    [DllImport(Dll)] static extern IntPtr SDL_OpenGamepad(uint id);
    [DllImport(Dll)] static extern void SDL_CloseGamepad(IntPtr gamepad);
    [DllImport(Dll)] static extern byte SDL_GamepadConnected(IntPtr gamepad);
    [DllImport(Dll)] static extern int SDL_GetGamepadType(IntPtr gamepad);
    [DllImport(Dll)] static extern byte SDL_GetGamepadButton(IntPtr gamepad,int button);
    [DllImport(Dll)] static extern short SDL_GetGamepadAxis(IntPtr gamepad,int axis);
    [DllImport(Dll)] static extern IntPtr SDL_GetGamepadName(IntPtr gamepad);
    static readonly (int id,string action)[] Keys=[(0,"ok"),(1,"back"),(2,"x"),(3,"y"),(4,"back"),(6,"menu"),(9,"prev"),(10,"next"),(11,"up"),(12,"down"),(13,"left"),(14,"right")];
    public bool Ready{get;private set;}
    bool initialized;
    public bool Repeating{get;private set;}
    IntPtr pad;
    long scan;
    readonly Dictionary<string,long> down=new();
    public bool PS=>pad!=IntPtr.Zero && SDL_GetGamepadType(pad) is 4 or 5 or 6;
    public string Name=>pad==IntPtr.Zero?"":Marshal.PtrToStringUTF8(SDL_GetGamepadName(pad))??"Контроллер";
    [DllImport(Dll)] static extern byte SDL_SetHint(string name,string value);
    public bool Connected=>pad!=IntPtr.Zero;
    bool combo,capturing,armed;
    public int OverlayMask {get;set;}=OverlayBindings.DefaultPad;
    public int Captured {get;private set;}
    int candidate;
    public void Capture(bool enabled){
        capturing=enabled;armed=false;candidate=0;combo=false;down.Clear();
    }
    int Buttons(){
        int mask=0;
        for(int i=0;i<=14;i++)if(SDL_GetGamepadButton(pad,i)!=0)mask|=1<<i;
        if(SDL_GetGamepadAxis(pad,4)>15000)mask|=1<<15;
        if(SDL_GetGamepadAxis(pad,5)>15000)mask|=1<<16;
        return mask;
    }
    internal bool Bindings(int held,bool inGame,bool panel,Action<string> dispatch){
        if(capturing){
            // Wait for release of the button that opened the dialog.
            if(!armed){armed=held==0;return true;}
            if(held!=0){candidate|=held;return true;}
            if(candidate!=0){Captured=candidate;Capture(false);dispatch("bind");}
            return true;
        }
        if(combo){
            if(inGame&&(held&OverlayMask)!=0)return true;
            combo=false;
        }
        // A single navigation button must still work inside the open overlay.
        bool single=(OverlayMask&(OverlayMask-1))==0;
        if(inGame&&(held&OverlayMask)==OverlayMask&&(!panel||!single||(OverlayMask&0x1e0)!=0)){
            combo=true;down.Clear();dispatch("overlay");return true;
        }
        return false;
    }
    public Controller(bool deferred=false){if(!deferred)Initialize();}
    public void Initialize(){if(initialized)return;initialized=true;SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS","1");Ready=SDL_Init(0x2000)!=0;}
    internal void Select(uint id){
        if(pad!=IntPtr.Zero)SDL_CloseGamepad(pad);
        pad=SDL_OpenGamepad(id);
        down.Clear();
    }
    public void Poll(bool active,Action<string> dispatch,bool inGame=false,bool panel=false)
    {
        Repeating=false;
        if(!Ready)return;
        long now=Environment.TickCount64;
        SDL_PumpEvents();SDL_FlushEvents(0,0xffff);
        if(pad!=IntPtr.Zero && SDL_GamepadConnected(pad)==0){
            SDL_CloseGamepad(pad);pad=IntPtr.Zero;down.Clear();dispatch("device");
        }
        if(pad==IntPtr.Zero && now>=scan){
            scan=now+800;var ids=SDL_GetGamepads(out int count);
            if(ids!=IntPtr.Zero){
                try{for(int i=0;i<count && pad==IntPtr.Zero;i++)pad=SDL_OpenGamepad((uint)Marshal.ReadInt32(ids,i*4));}
                finally{SDL_free(ids);}
                if(pad!=IntPtr.Zero)dispatch("device");
            }
        }
        if(pad==IntPtr.Zero){combo=false;armed=false;candidate=0;return;}
        if((capturing||inGame||combo)&&Bindings(Buttons(),inGame,panel,dispatch))return;
        if(!active){down.Clear();return;}
        var x=SDL_GetGamepadAxis(pad,0);var y=SDL_GetGamepadAxis(pad,1);
        foreach(var (id,action) in Keys){
            if(id==4)continue;
            bool held=SDL_GetGamepadButton(pad,id)!=0 || id switch{
                1=>SDL_GetGamepadButton(pad,4)!=0,
                11=>y< -17500 && Math.Abs((int)y)>=Math.Abs((int)x),
                12=>y>17500 && Math.Abs((int)y)>=Math.Abs((int)x),
                13=>x< -17500 && Math.Abs((int)x)>Math.Abs((int)y),
                14=>x>17500 && Math.Abs((int)x)>Math.Abs((int)y),_=>false};
            // The UI accepts held confirm and bumpers only for the active text editor.
            Emit(action,held,id==0 || id>=9);
        }
        Emit("pageup",SDL_GetGamepadAxis(pad,4)>15000,true);
        Emit("pagedown",SDL_GetGamepadAxis(pad,5)>15000,true);
        void Emit(string key,bool held,bool repeat){
            if(!held){down.Remove(key);return;}
            if(!active){down[key]=long.MaxValue;return;}
            bool pressed=down.TryGetValue(key,out var due);
            if(!pressed || (repeat&&now>=due)){down[key]=now+(pressed?135:390);Repeating=pressed;dispatch(key);Repeating=false;}
        }
    }
    public void Dispose(){if(pad!=IntPtr.Zero)SDL_CloseGamepad(pad);if(Ready)SDL_Quit();}
}
