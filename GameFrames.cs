using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

sealed class FrameSamples {
    int interval=-1,chain=-1;
    readonly Dictionary<string,(long Count,double Millis)> series=[];
    public double? Average{
        get{
            if(series.Count==0)return null;
            var best=series.Values.MaxBy(x=>x.Count);
            return best.Count>=2?Math.Round(1000*best.Count/best.Millis,1):null;
        }
    }
    public bool Read(string csv){
        var fields=csv.Split(',');
        if(interval<0){
            interval=Array.FindIndex(fields,x=>x.Equals("MsBetweenPresents",StringComparison.OrdinalIgnoreCase));
            chain=Array.FindIndex(fields,x=>x.Equals("SwapChainAddress",StringComparison.OrdinalIgnoreCase));
            return false;
        }
        if(fields.Length<=Math.Max(interval,chain)||!double.TryParse(fields[interval],NumberStyles.Float,CultureInfo.InvariantCulture,out double ms)
            ||!double.IsFinite(ms)||ms<=0)return false;
        string key=chain<0?"":fields[chain];
        var previous=series.GetValueOrDefault(key);
        series[key]=(previous.Count+1,previous.Millis+ms);
        return true;
    }
    public void Reset()=>series.Clear();
}
sealed class GameFrames:IDisposable {
    const string Hash="809C339627136CB618B1C702A330045614D90BED42A9A4C74F0D817D8142845A";
    readonly FrameSamples all=new(),moment=new();
    readonly CancellationTokenSource end=new();
    readonly string session="StormFrames-"+Guid.NewGuid().ToString("N");
    readonly string exe=AppFiles.Tool("PresentMon.exe");
    readonly Action<double?> update;
    Process? worker;
    public double? Average=>all.Average;
    public string Status{get;private set;}="Нет данных";
    public GameFrames(Game game,int? pid,HashSet<string> targets,Action<double?> update){
        this.update=update;
        _=Run(game,pid,targets);
    }
    static int? Find(Game game,HashSet<string> targets){
        var processes=Process.GetProcesses();
        try{
            int? result=null;
            foreach(var p in processes){
                try{
                    if(p.MainModule?.FileName is not string file)continue;
                    if(!(targets.Count>0?targets.Contains(file):file.StartsWith(Path.TrimEndingDirectorySeparator(game.File)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)))continue;
                    if(p.MainWindowHandle!=IntPtr.Zero)return p.Id;
                    result??=p.Id;
                }catch(Exception e)when(e is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException){}
            }
            return result;
        }finally{foreach(var p in processes)p.Dispose();}
    }
    ProcessStartInfo Command(params string[] args){
        var cfg=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in args)cfg.ArgumentList.Add(arg);
        return cfg;
    }
    async Task Run(Game game,int? pid,HashSet<string> targets){
        var token=end.Token;
        try{
            if(!await Task.Run(()=>File.Exists(exe)&&Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(exe)))==Hash)){
                Status="Проверьте PresentMon";return;
            }
            for(int i=0;pid==null&&i<25;i++){
                await Task.Delay(800,token);pid=await Task.Run(()=>Find(game,targets),token);
            }
            if(pid==null){Status="Процесс не найден";return;}
            token.ThrowIfCancellationRequested();
            worker=Process.Start(Command("--process_id",pid.ToString()!,"--session_name",session,"--output_stdout","--v1_metrics",
                "--no_console_stats","--no_track_display","--no_track_input","--no_track_gpu","--terminate_on_proc_exit"));
            if(worker==null)return;
            var error=worker.StandardError.ReadToEndAsync();
            long last=Environment.TickCount64;
            while(await worker.StandardOutput.ReadLineAsync(token) is string line){
                token.ThrowIfCancellationRequested();
                all.Read(line);moment.Read(line);
                if(Environment.TickCount64-last>=1000){
                    update(moment.Average);moment.Reset();last=Environment.TickCount64;
                }
            }
            var warning=await error;
            if(warning.Contains("access denied",StringComparison.OrdinalIgnoreCase))Status="Нет прав на сбор FPS";
            if(!token.IsCancellationRequested)update(null);
        }catch(OperationCanceledException){}
        catch(Exception ex)when(ex is not OutOfMemoryException){Status="Сбор FPS недоступен";}
    }
    public void Dispose(){
        end.Cancel();end.Dispose();
        if(worker!=null)_=Finish(worker);
    }
    async Task Finish(Process process){
        using(process)try{
            if(process.HasExited)return;
            using var stop=Process.Start(Command("--session_name",session,"--terminate_existing_session"));
            if(stop!=null)await stop.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(2));
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(2));
        }catch(Exception e)when(e is not OutOfMemoryException){try{if(!process.HasExited)process.Kill();}catch{}}
    }
}
sealed partial class StormWindow {
    GameFrames? frames;
    bool RecordFps(){
        try{
        using var doc=JsonDocument.Parse(store.Read("prefs")??"{}");
        return doc.RootElement.TryGetProperty("fps",out var value)&&value.ValueKind==JsonValueKind.True;
        }catch(JsonException){return false;}
    }
}
