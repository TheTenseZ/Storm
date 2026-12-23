using System.Text.Json;
static class EpicTests {
    public static void Check(string dir){
        string meta=Path.Combine(dir,"epic-data"),root=Path.Combine(dir,"Games");
        Directory.CreateDirectory(meta);
        string Info(string folder,string app,bool incomplete=false){
            var path=Path.Combine(root,folder);
            Directory.CreateDirectory(Path.Combine(path,".egstore"));
            File.WriteAllText(Path.Combine(path,".egstore","abc.manifest"),"test");
            File.WriteAllText(Path.Combine(path,"app.exe"),"test");
            File.WriteAllText(Path.Combine(meta,app+".item"),JsonSerializer.Serialize(new{AppName=app,InstallLocation=path,DisplayName=app+" Title",bIsIncompleteInstall=incomplete,bIsLaunchable=true}));
            return path;
        }
        var game=Info("Проверка 1","app-one");
        var bad=Info("Unfinished","unfinished",true);
        var catalogPath=Path.Combine(meta,"LauncherInstalled.dat");
        var second=Path.Combine(root,"TestTwo");
        Directory.CreateDirectory(second);
        File.WriteAllText(Path.Combine(second,"game.exe"),"test");
        File.WriteAllText(catalogPath,JsonSerializer.Serialize(new{InstallationList=new[]{new{AppName="app-one",InstallLocation=game},new{AppName="unfinished",InstallLocation=bad},new{AppName="other",InstallLocation=second}}}));
        File.WriteAllText(Path.Combine(meta,"invalid.item"),"{");
        File.WriteAllText(Path.Combine(meta,"dlc.item"),JsonSerializer.Serialize(new{AppName="extra",InstallLocation=game,MainGameAppName="app-one"}));
        var result=Epic.Scan([meta],[catalogPath],[root],CancellationToken.None);
        if(!result.Partial||result.Items.Count!=2||result.Items.Single(c=>c.EpicId=="app-one").Name!="app-one Title")throw new Exception("Epic metadata");
        var picked=Discovery.Folder(game,CancellationToken.None).Items.Single();
        if(picked.EpicId.Length==0||!Discovery.Duplicate(new Game("x","Test",Path.Combine(game,"app.exe")),picked))throw new Exception("Epic folder match");
        if(!Epic.LaunchUri(game).EndsWith("%20"+"1?action=launch&silent=true")||Epic.LaunchUri(game).Contains('\\'))throw new Exception("Epic URI");
        if(!Epic.Running(new HashSet<string>(StringComparer.OrdinalIgnoreCase){Environment.ProcessPath!}))throw new Exception("Game detection");
        Console.WriteLine("Epic manifest, catalog, incomplete, duplicate, folder, protocol and process checks OK");
    }
}
