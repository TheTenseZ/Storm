using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

sealed record TunnelSettings(int Slot=2,string Endpoint="",int Port=51820,string RouterKey="");
sealed record TunnelReport(bool installed,string ip,string state,long? ping,long? handshake,bool conflict);
static class WireGuardTools {
    public static bool InPool(IPAddress ip)=>ip.GetAddressBytes() is [192,168,60,>0 and <255];
    public const string Gateway="10.77.0.1";
    static string Tool(string file)=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"WireGuard",file);
    public static bool Installed=>File.Exists(Tool("wg.exe"))&&File.Exists(Tool("wireguard.exe"));
    public static void Launch(){
        if(!Installed)throw new IOException("Сначала установите WireGuard для Windows.");
        Process.Start(new ProcessStartInfo(Tool("wireguard.exe")){UseShellExecute=true});
    }
    public static string Address(int slot)=>"10.77.0."+slot;
    public static bool IsKey(string key){
        Span<byte> data=stackalloc byte[32];
        return key.Length==44&&Convert.TryFromBase64String(key,data,out var size)&&size==32&&
            data.ContainsAnyExcept((byte)0)&&Convert.ToBase64String(data)==key;
    }
    static async Task<string> Run(string args,string? input=null){
        if(!Installed)throw new IOException("Не найден WireGuard для Windows.");
        using var tool=new Process{StartInfo=new ProcessStartInfo(Tool("wg.exe"),args){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true}};
        tool.Start();
        using var cts=new CancellationTokenSource(5000);
        var text=tool.StandardOutput.ReadToEndAsync(cts.Token);
        var error=tool.StandardError.ReadToEndAsync(cts.Token);
        try{
            if(input!=null)await tool.StandardInput.WriteLineAsync(input);
            tool.StandardInput.Close();
            await tool.WaitForExitAsync(cts.Token);
            await error;
            if(tool.ExitCode!=0)throw new IOException("WireGuard не выполнил команду.");
            return (await text).Trim();
        }finally{if(!tool.HasExited)tool.Kill();}
    }
    public static async Task<(string Private,string Public)> Keys(string? saved){
        string secret=saved==null?await Run("genkey"):Encoding.ASCII.GetString(LocalSecrets.Open(saved));
        if(!IsKey(secret))throw new InvalidDataException("Проверьте ключ ПК.");
        var pub=await Run("pubkey",secret);
        if(!IsKey(pub))throw new InvalidDataException("Нет открытого ключа.");
        return (secret,pub);
    }
    public static string Config(TunnelSettings config,string secret){
        if(config.Slot is <2 or >254||config.Port is <1 or >65535||!IPAddress.TryParse(config.Endpoint,out var ip)||
           ip.AddressFamily!=AddressFamily.InterNetwork||ip.ToString()!=config.Endpoint||IPAddress.IsLoopback(ip)||
           ip.GetAddressBytes()[0] is 0 or >=224||config.Endpoint.StartsWith("10.77.0."))
            throw new InvalidDataException("Проверьте IPv4 роутера, порт и адрес участника.");
        if(!IsKey(config.RouterKey)||!IsKey(secret))throw new InvalidDataException("Скопируйте открытый ключ сервера WireGuard.");
        return $"[Interface]\r\nPrivateKey = {secret}\r\nAddress = {Address(config.Slot)}/24\r\n\r\n[Peer]\r\nPublicKey = {config.RouterKey}\r\nAllowedIPs = 10.77.0.0/24\r\nEndpoint = {config.Endpoint}:{config.Port}\r\nPersistentKeepalive = 25\r\n";
    }
    [DllImport("iphlpapi.dll")] static extern uint GetBestInterface(uint address,out uint index);
    public static async Task<TunnelReport> Report(bool check){
        var all=NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up)
            .SelectMany(n=>n.GetIPProperties().UnicastAddresses.Where(a=>a.Address.AddressFamily==AddressFamily.InterNetwork).Select(a=>(adapter:n,ip:a.Address))).ToArray();
        var live=all.FirstOrDefault(x=>x.adapter.Name.Equals("STORM",StringComparison.OrdinalIgnoreCase)&&
            x.adapter.Description.Contains("WireGuard",StringComparison.OrdinalIgnoreCase)&&x.ip.ToString().StartsWith("10.77.0."));
        bool conflict=all.Any(x=>x.ip.ToString().StartsWith("10.77.0.")&&x.adapter!=live.adapter);
        long? ping=null,handshake=null;
        string state=conflict?"Конфликт подсетей":live.adapter==null?"Туннель не активен":"Адаптер включён";
        if(check&&!conflict&&live.adapter!=null){
            var router=IPAddress.Parse(Gateway);
            if(GetBestInterface(BitConverter.ToUInt32(router.GetAddressBytes()),out uint index)!=0||index!=live.adapter.GetIPProperties().GetIPv4Properties()?.Index)
                state="Маршрут через другой адаптер";
            else{
                try{
                    using var probe=new Ping();
                    var response=await probe.SendPingAsync(router,2000);
                    if(response.Status==IPStatus.Success&&response.Address.Equals(router))ping=response.RoundtripTime;
                }catch(PingException){}
                try{
                    var raw=await Run("show STORM latest-handshakes");
                    long latest=raw.Split('\n').Select(x=>long.TryParse(x.Split('\t').Last(),out var stamp)?stamp:0).Max();
                    if(latest>0)handshake=DateTimeOffset.UtcNow.ToUnixTimeSeconds()-latest;
                }catch(Exception e)when(e is IOException or OperationCanceledException or System.ComponentModel.Win32Exception){}
                state=ping!=null?"Сервер отвечает":handshake is >=0 and <180?"Есть обмен ключами":"Нет ответа от роутера";
            }
        }
        return new(Installed,live.ip?.ToString()??"",state,ping,handshake,conflict);
    }
}
sealed partial class StormWindow {
    bool wgBusy;
    string? exportPath;
    readonly System.Windows.Forms.Timer exportTimer=new(){Interval=600000};
    string TempConfig(Guid id)=>Path.Combine(folder,"wg-import-"+id.ToString("N"),"STORM.conf");
    void RecoverExport(){
        if(Guid.TryParseExact(store.Read("wg-export-id"),"N",out var id)){
            exportPath=TempConfig(id);
            ClearExport();
        }
    }
    void ClearExport(){
        exportTimer.Stop();
        if(exportPath==null)return;
        try{
            var dir=new DirectoryInfo(Path.GetDirectoryName(exportPath)!);
            if(dir.Exists){
                if(dir.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException();
                File.Delete(exportPath);
                if(!dir.EnumerateFileSystemInfos().Any())dir.Delete();
            }
            store.Write("wg-export-id","");
            exportPath=null;
        }
        catch(Exception e)when(e is IOException or UnauthorizedAccessException){if(!closing){exportTimer.Start();Post(new{kind="error",error="Не удалось удалить временный STORM.conf. Удалите его после импорта."});}}
    }
    async Task WireGuardAction(JsonElement msg){
        if(wgBusy)return;
        wgBusy=true;
        try{
            string action=msg.GetProperty("action").GetString()??"";
            string field=msg.TryGetProperty("field",out var f)?f.GetString()??"":"";
            string value=msg.TryGetProperty("value",out var v)?v.GetString()??"":"";
            var settings=JsonSerializer.Deserialize<TunnelSettings>(store.Read("wg-config")??"{}")??new();
            string pub=store.Read("wg-public")??"";
            string note="";
            if(action=="launch"){WireGuardTools.Launch();return;}
            if(action=="clear")ClearExport();
            if(action=="edit"){
                if(field=="router"){
                    value=Clipboard.GetText().Trim();
                    if(!WireGuardTools.IsKey(value)||value==pub)throw new InvalidDataException("Скопируйте открытый ключ роутера, затем нажмите «Вставить».");
                    settings=settings with{RouterKey=value};
                }else if(field=="endpoint"&&IPAddress.TryParse(value,out var ip)&&ip.AddressFamily==AddressFamily.InterNetwork&&ip.ToString()==value)
                    settings=settings with{Endpoint=value};
                else if(field=="port"&&int.TryParse(value,out int port)&&port is >=1 and <=65535)settings=settings with{Port=port};
                else if(field=="slot"&&int.TryParse(value,out int slot)&&slot is >=2 and <=254)settings=settings with{Slot=slot};
                else throw new InvalidDataException("Проверьте значение. Номер ПК — от 2 до 254.");
                if(exportPath!=null){ClearExport();if(exportPath!=null)return;}
                store.Write("wg-config",JsonSerializer.Serialize(settings));
            }
            if(action is "keys" or "export"){
                var saved=store.Read("wg-private");
                if(saved==null&&pub!="")throw new InvalidDataException("Закрытый ключ ПК не найден. Проверьте профиль Windows.");
                var keys=await WireGuardTools.Keys(saved);
                if(pub!=""&&pub!=keys.Public)throw new InvalidDataException("Ключи ПК не совпадают. Проверьте профиль Windows.");
                if(closing)return;
                if(saved==null)store.Write("wg-private",LocalSecrets.Seal(Encoding.ASCII.GetBytes(keys.Private)));
                store.Write("wg-public",pub=keys.Public);
                if(action=="keys"){Clipboard.SetText(pub);note="Открытый ключ ПК скопирован для добавления на сервер WireGuard.";}
                else{
                    if(settings.RouterKey==pub)throw new InvalidDataException("Укажите открытый ключ роутера, а не ПК.");
                    if((await WireGuardTools.Report(false)).conflict)throw new InvalidDataException("Подсеть 10.77.0.0/24 уже занята другим адаптером.");
                    var content=WireGuardTools.Config(settings,keys.Private);
                    ClearExport();
                    if(exportPath!=null)return;
                    var id=Guid.NewGuid();
                    store.Write("wg-export-id",id.ToString("N"));
                    exportPath=TempConfig(id);
                    try{
                        Directory.CreateDirectory(Path.GetDirectoryName(exportPath)!);
                        using(var file=new FileStream(exportPath,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                            file.Write(Encoding.ASCII.GetBytes(content));
                        Clipboard.SetText(exportPath);
                        exportTimer.Start();
                    }catch{ClearExport();throw;}
                    note="Путь скопирован. В WireGuard выберите импорт из файла и вставьте путь.";
                }
            }
            var report=await WireGuardTools.Report(action=="check");
            if(!closing)Post(new{kind="wgState",report,slot=settings.Slot,endpoint=settings.Endpoint,port=settings.Port,
                router=settings.RouterKey!="",pub,exported=exportPath!=null,note});
        }catch(InvalidDataException e){Post(new{kind="error",error=e.Message});}
        catch{Post(new{kind="error",error="Не удалось выполнить действие. Проверьте WireGuard, буфер обмена и разрешения Windows."});}
        finally{wgBusy=false;}
    }
}
