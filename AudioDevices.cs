using System.Runtime.InteropServices;
using System.Text.Json;

// SDL enumerates Windows endpoints without opening a capture device.
// Persist names and ordinals, never the volatile SDL device instance numbers.
sealed class AudioDevices:IDisposable {
    const string Dll="SDL3.dll";
    const uint Audio=0x10;
    [DllImport(Dll)] static extern byte SDL_InitSubSystem(uint flags);
    [DllImport(Dll)] static extern void SDL_QuitSubSystem(uint flags);
    [DllImport(Dll)] static extern IntPtr SDL_GetAudioRecordingDevices(out int count);
    [DllImport(Dll)] static extern IntPtr SDL_GetAudioPlaybackDevices(out int count);
    [DllImport(Dll)] static extern IntPtr SDL_GetAudioDeviceName(uint id);
    [DllImport(Dll)] static extern void SDL_free(IntPtr pointer);
    [StructLayout(LayoutKind.Sequential)]
    struct Format { public int format,channels,freq; }
    [DllImport(Dll)] static extern IntPtr SDL_OpenAudioDeviceStream(uint id,ref Format spec,IntPtr callback,IntPtr state);
    [DllImport(Dll)] static extern byte SDL_ResumeAudioStreamDevice(IntPtr stream);
    [DllImport(Dll)] static extern int SDL_GetAudioStreamQueued(IntPtr stream);
    [DllImport(Dll)] static extern byte SDL_PutAudioStreamData(IntPtr stream,byte[] data,int length);
    [DllImport(Dll)] static extern void SDL_DestroyAudioStream(IntPtr stream);
    internal record Endpoint(string Kind,string DeviceId,string Label);
    readonly Dictionary<string,uint> outputs=[];
    bool active;
    IntPtr playback;
    string playing="";
    public List<Endpoint> List(){
        if(!active)active=SDL_InitSubSystem(Audio)!=0;
        var result=new List<Endpoint>();
        outputs.Clear();
        if(!active)return result;
        void Read(bool input){
            int count;
            var ids=input?SDL_GetAudioRecordingDevices(out count):SDL_GetAudioPlaybackDevices(out count);
            if(ids==IntPtr.Zero)return;
            try{
                var names=new Dictionary<string,int>();
                string kind=input?"audioinput":"audiooutput";
                for(int i=0;i<count;i++){
                    uint id=unchecked((uint)Marshal.ReadInt32(ids,i*4));
                    string? label=Marshal.PtrToStringUTF8(SDL_GetAudioDeviceName(id))?.Trim();
                    if(string.IsNullOrEmpty(label))continue;
                    int ordinal=names.GetValueOrDefault(label);
                    names[label]=ordinal+1;
                    string key=$"sdl:{kind}:{ordinal}:{label}";
                    result.Add(new(kind,key,label));
                    if(!input)outputs[key]=id;
                }
            }finally{SDL_free(ids);}
        }
        Read(true);Read(false);
        return result;
    }
    public bool Open(string device){
        Stop();List();
        if(!outputs.TryGetValue(device,out var id))return false;
        var format=new Format{format=0x8010,channels=1,freq=48000};
        playback=SDL_OpenAudioDeviceStream(id,ref format,IntPtr.Zero,IntPtr.Zero);
        if(playback==IntPtr.Zero||SDL_ResumeAudioStreamDevice(playback)==0){Stop();return false;}
        playing=device;return true;
    }
    public bool Push(string device,byte[] block){
        if(playback==IntPtr.Zero||device!=playing||block.Length!=2048)return false;
        int queue=SDL_GetAudioStreamQueued(playback);
        return queue>=0&&(queue>19200||SDL_PutAudioStreamData(playback,block,block.Length)!=0);
    }
    public void Stop(){
        if(playback!=IntPtr.Zero)SDL_DestroyAudioStream(playback);
        playback=IntPtr.Zero;playing="";
    }
    public void Dispose(){Stop();if(active)SDL_QuitSubSystem(Audio);active=false;}
}

sealed partial class StormWindow {
    readonly AudioDevices audioDevices=new();
    void AudioAction(JsonElement msg){
        string action=msg.GetProperty("action").GetString()??"";
        if(action=="list"){
            Post(new{kind="audioDevices",items=audioDevices.List()});return;
        }
        if(action=="stop"){audioDevices.Stop();return;}
        if(test||voiceToken==""||msg.GetProperty("token").GetString()!=voiceToken)return;
        string id=msg.GetProperty("device").GetString()??"";
        if(action=="open"){
            Post(new{kind="audioOutput",token=voiceToken,device=id,ok=audioDevices.Open(id)});return;
        }
        if(action=="play"&&msg.GetProperty("data").GetString() is {Length:2732} data){
            if(!audioDevices.Push(id,Convert.FromBase64String(data))){
                audioDevices.Stop();
                Post(new{kind="audioOutput",token=voiceToken,device=id,ok=false});
            }
        }
    }
}
