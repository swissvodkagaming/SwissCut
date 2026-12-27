namespace SwissCut;

public static class Delivery
{
    public static readonly EncodingOption[] Photos=[
        new("PNG  ·  Still","png","png",null,"rgba"),
        new("JPEG  ·  Still","jpg","mjpeg",null,"yuvj444p"),
        new("WebP  ·  Still","webp","libwebp",null,"bgra")];

    public static EncodingOption Default(Project p){
        var pictures=p.Seq.Clips.Where(c=>!p.Seq.Tracks[c.Lane].Audio&&!p.Seq.Tracks[c.Lane].Hidden)
            .Select(p.Source).Where(a=>a?.Video!=false).ToArray();
        if(pictures.Length==0)return EncodingOption.Options.First(o=>o.Ext=="wav");
        return pictures.All(a=>a==null||a.Still)&&pictures.Any(a=>a!=null)
            &&!p.Seq.Clips.Any(c=>p.Source(c)?.Audio==true)?Photos[0]:EncodingOption.Options[0];
    }
    public static string Unused(string dir,string stem,string ext){
        for(int i=1;;i++){
            string name=stem+" - edited"+(i==1?"":" "+i)+"."+ext;
            string path=Path.Combine(dir,name);
            if(!File.Exists(path)&&!Directory.Exists(path))return name;
        }
    }
    public static async Task Photo(Render r,EncodingOption fmt,string path,CancellationToken token){
        if(File.Exists(path))throw new IOException("Choose a new image filename.");
        var tmp=Path.Combine(Path.GetDirectoryName(path)!,Guid.NewGuid()+"."+fmt.Ext);
        try{
            using var graph=new Graph(r with{Count=1,Rate=r.Project.Seq.Fps,Alpha=fmt.Ext!="jpg"},true,false);
            await Media.Run([..graph.Args,"-frames:v","1","-c:v",fmt.Video!,"-pix_fmt",fmt.Pixel,
                "-q:v","2","-f","image2","-update","1",tmp],ct:token,dir:graph.Folder);
            var info=await Media.Probe(tmp,token);
            if(info.W!=r.Width||info.H!=r.Height)throw new IOException("Invalid image dimensions.");
            token.ThrowIfCancellationRequested();
            File.Move(tmp,path);
        }finally{File.Delete(tmp);}
    }
}
