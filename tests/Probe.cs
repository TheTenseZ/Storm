using System.Diagnostics;
sealed partial class StormWindow{
 public static void Probe(string dir){
 var watch=Stopwatch.StartNew();
 using var db=new Store(dir);
 using var c=new Controller(deferred:true);
 using var w=new StormWindow(dir,db,c,true);
 w.Shown-=w.Initialize;
 w.ShowInTaskbar=false;w.Opacity=0;w.Show();w.Refresh();
 var logo=watch.Elapsed.TotalMilliseconds;
 var proc=Process.GetCurrentProcess();
 proc.Refresh();var initial=proc.PrivateMemorySize64;
 c.Initialize();var withPad=watch.Elapsed.TotalMilliseconds;
 w.loaded=true;w.ShowInterface();
 w.launched=true;w.BeginGamePanel(new Game("probe","Test","game.exe"));w.WindowState=FormWindowState.Minimized;
 int calls=0;w.input.Tick+=(_,_)=>calls++;
 Application.DoEvents();Thread.Sleep(40);
 var cpu=proc.TotalProcessorTime;
 watch.Restart();
 using var stop=new System.Windows.Forms.Timer{Interval=4000};
 var loop=new ApplicationContext();
 stop.Tick+=(_,_)=>{stop.Stop();loop.ExitThread();};
 stop.Start(); Application.Run(loop);loop.Dispose();
 var ms=(proc.TotalProcessorTime-cpu).TotalMilliseconds;
 proc.Refresh();
 Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new{logo,withPad,initial,calls,ms,memory=proc.PrivateMemorySize64}));
 w.Close();
 }
}
