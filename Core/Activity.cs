namespace SwissCut;
public static class Activity
{
    public static string Log=>Path.Combine(Disk.Home,"activity.log");
    public static void Record(string source,string action){
        try{
            Directory.CreateDirectory(Disk.Home);
            if(File.Exists(Log)&&new FileInfo(Log).Length>2000000)File.Move(Log,Log+".previous",true);
            File.AppendAllText(Log,$"{DateTimeOffset.UtcNow:O} {source} {action}\n");
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
}
