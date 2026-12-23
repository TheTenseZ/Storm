using System.Net;
using System.Text.Json;
static class ReleaseChecks {
    public static void Run(string dir){
        var key=System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
        var address=IPAddress.Parse("192.168.17.12");
        var ad=SyncNetwork.Announcement(key,address,1234);
        if(!SyncNetwork.ValidAnnouncement(key,address,ad,1236)||SyncNetwork.ValidAnnouncement(key,address,ad,1300)||
           SyncNetwork.ValidAnnouncement(key,IPAddress.Parse("192.168.17.11"),ad,1236)||
           SyncNetwork.ValidAnnouncement(new byte[16],address,ad,1236))throw new Exception("Discovery");
        var frames=new FrameSamples();
        frames.Read("Application,ProcessID,SwapChainAddress,MsBetweenPresents");
        frames.Read("demo.exe,321,0x1,0");frames.Read("demo.exe,321,0x1,NaN");
        frames.Read("demo.exe,321,0x1,20");frames.Read("demo.exe,321,0x1,10");frames.Read("demo.exe,321,0x2,1000");
        if(frames.Average!=66.7)throw new Exception("Frame sample");
        using var store=new Store(dir);
        store.Games.Add(new Game("1","Пример","Example.exe",1000));
        store.Finish(new Session("1",DateTimeOffset.UtcNow.AddDays(-8),DateTimeOffset.UtcNow.AddDays(-8).AddMinutes(10),600));
        store.Finish(new Session("1",DateTimeOffset.UtcNow.AddMinutes(-10),DateTimeOffset.UtcNow,400,false,frames.Average));
        store.Finish(new Session("1",DateTimeOffset.UtcNow.AddMinutes(-5),null,60,true));
        var r=JsonSerializer.SerializeToElement(store.Report(""));
        if(r.GetProperty("week").GetInt64()!=400||r.GetProperty("count").GetInt32()!=2||
            r.GetProperty("recent")[0].GetProperty("Fps").GetDouble()!=66.7)throw new Exception("Statistics");
        var exe=Path.Combine(dir,"GOG.exe");File.Copy(Environment.ProcessPath!,exe);
        var game=Discovery.Installed(dir,"GOG.exe","Проверка")!;
        if(game==null||Discovery.Installed(dir,@"..\outside.exe","")!=null||Discovery.AutoCover(dir,game)==null)throw new Exception("GOG");
        Console.WriteLine("Discovery packet, frame data, session history, GOG entry and EXE artwork OK");
    }
}