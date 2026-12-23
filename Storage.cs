sealed record LibraryDisk(string Name,long Free,long Size);
sealed partial class StormWindow {
    bool readingStorage;
    internal static LibraryDisk[] StorageSnapshot(){
        var result=new List<LibraryDisk>();
        foreach(var disk in DriveInfo.GetDrives()){
            try{
                if(!disk.IsReady||disk.DriveType==DriveType.NoRootDirectory)continue;
                long size=disk.TotalSize;
                if(size>0)result.Add(new(disk.Name.TrimEnd(Path.DirectorySeparatorChar),disk.AvailableFreeSpace,size));
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException){}
        }
        return result.ToArray();
    }
    async Task ReadStorage(){
        if(readingStorage)return;
        readingStorage=true;
        try{
            var disks=await Task.Run(StorageSnapshot);
            if(!closing)Post(new{kind="storage",disks});
        }catch(IOException){if(!closing)Post(new{kind="storage",disks=Array.Empty<LibraryDisk>()});}
        finally{readingStorage=false;}
    }
}
