using System.Text.Json;
using System.Runtime.InteropServices;
using System.Numerics;

// SDL standard face buttons, Back, Start, stick clicks, bumpers, D-pad and triggers.
// SDL Guide (index 5) is PS on DualSense. Triggers use two virtual button indices.
readonly record struct OverlayBindings(int Pad, int Key, int Modifiers) {
    internal const int DefaultPad=(1<<9)|(1<<10)|(1<<6);
    internal static readonly OverlayBindings Default=new(DefaultPad,121,6);
    internal static bool ValidPad(int bits)=>bits>0 && (bits & ~0x1ffff)==0 && BitOperations.PopCount((uint)bits)<=3;
    public bool Mouse=>Key is 4 or 5 or 6;
    public bool ValidKey=>Modifiers is >=0 and <=7 && (Mouse || Key is 35 or 36 or 45 or 46 or 192 or >=112 and <=122 || Modifiers!=0 && (Key is >=48 and <=57 or >=65 and <=90 or >=96 and <=105 or 32 or 9))
        && !(Key==115 && (Modifiers&1)!=0) && !(Key==9 && (Modifiers&1)!=0);
    internal static OverlayBindings Read(string? text){
        try{
            using var doc=JsonDocument.Parse(text??"{}");
            int Number(string name,int fallback)=>doc.RootElement.TryGetProperty(name,out var item)&&item.ValueKind==JsonValueKind.Number&&item.TryGetInt32(out int n)?n:fallback;
            var v=new OverlayBindings(Number("overlayPad",DefaultPad),Number("overlayKey",121),Number("overlayMods",6));
            if(!ValidPad(v.Pad))v=v with{Pad=DefaultPad};
            return v.ValidKey?v:Default with{Pad=v.Pad};
        }catch(Exception ex)when(ex is JsonException or InvalidOperationException){return Default;}
    }
    internal bool MouseDown(int flags,int mods)=>Mouse && mods==Modifiers && (flags & (Key==4?0x10:Key==5?0x40:0x100))!=0;
}

sealed partial class StormWindow {
    OverlayBindings bindings=OverlayBindings.Default;
    [StructLayout(LayoutKind.Sequential)]
    struct RawDevice {public ushort Page,Usage; public uint Flags; public IntPtr Target;}
    [StructLayout(LayoutKind.Sequential)]
    struct MousePacket {
        public uint Type,Size;
        public IntPtr Device,Parameter;
        public uint Flags,Buttons,RawButtons;
        public int X,Y;
        public uint Extra;
    }
    [DllImport("user32.dll")]static extern bool RegisterRawInputDevices(ref RawDevice device,uint count,uint size);
    [DllImport("user32.dll")]static extern uint GetRawInputData(IntPtr handle,uint command,out MousePacket packet,ref uint size,uint headerSize);
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    bool MouseEvents(bool enable){
        var device=new RawDevice{Page=1,Usage=2,Flags=enable?0x100u:1u,Target=enable?Handle:IntPtr.Zero};
        return RegisterRawInputDevices(ref device,1,(uint)Marshal.SizeOf<RawDevice>());
    }
    void OnMousePacket(IntPtr handle){
        uint size=(uint)Marshal.SizeOf<MousePacket>();
        if(GetRawInputData(handle,0x10000003,out var data,ref size,(uint)(8+IntPtr.Size*2))!=size||data.Type!=0||(data.Buttons&0x150)==0)return;
        int mods=(GetAsyncKeyState(18)<0?1:0)|(GetAsyncKeyState(17)<0?2:0)|(GetAsyncKeyState(16)<0?4:0);
        if(bindings.MouseDown((int)data.Buttons,mods))TogglePanel();
    }
}
