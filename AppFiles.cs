static class AppFiles {
    static readonly string Base=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    static readonly bool Packaged=Path.GetFileName(Base).Equals("bin",StringComparison.OrdinalIgnoreCase)
        &&File.Exists(Path.GetFullPath(Path.Combine(Base,"..","ui","index.html")));
    public static readonly string Root=Packaged?Directory.GetParent(Base)!.FullName:Base;
    public static string Launcher=>Packaged?Path.Combine(Root,"STORM.exe"):Application.ExecutablePath;
    public static string Tool(string name)=>Path.Combine(Packaged?Path.Combine(Root,"tools"):Base,name);
    public static bool Self(string file)=>StringComparer.OrdinalIgnoreCase.Equals(file,Launcher)||StringComparer.OrdinalIgnoreCase.Equals(file,Environment.ProcessPath);
}
