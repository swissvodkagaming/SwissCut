using SwissCut;
using System.IO;
public static class Formats
{
    public static async Task Run(string root){
        var file=Path.Combine(root,"sample.mp4");
        await Media.Run(["-f","lavfi","-i","testsrc2=s=1280x720:r=30:d=1","-f","lavfi","-i","sine=f=500:d=1","-c:v","libx264","-c:a","aac",file]);
        var source=await Media.Probe(file);
        var p=new Project{Media=[source]};
        p.Seq.Clips.Add(new(){AssetId=source.Id,Length=30,Fx=new(){Scale=70}});
        var prefs=new Preferences{Cache=root};
        foreach(var fmt in EncodingOption.Options){
            var dest=Path.Combine(root,fmt.Video+"-"+fmt.Audio+"-"+fmt.Pixel+"."+fmt.Ext);
            try{
                using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(30));
                var r=new Render(p,prefs,0,30,1280,720,30,Alpha:fmt.Pixel.Contains("yuva"));
                await new Job(r,fmt,dest).Execute(_=>{},limit.Token);
                if(fmt.Ext!="png"){
                    await Media.Run(["-i",dest,"-f","null","-"],ct:limit.Token);
                    if(r.Alpha){
                        var alpha=await Media.Bytes(["-i",dest,"-vf","alphaextract","-frames:v","1","-pix_fmt","gray","-f","rawvideo","pipe:1"]);
                        if(alpha[0]>10||alpha[360*1280+640]<245)throw new Exception($"Unexpected alpha {alpha[0]} / {alpha[360*1280+640]}");
                    }
                }
                Console.WriteLine("PASS "+fmt.Title);
            }catch(Exception ex){Console.WriteLine("FAIL "+fmt.Title+" "+ex.Message.Split('\n')[0]);}
        }
        foreach(var mode in new[]{"CBR","VBR"}){
            var dest=Path.Combine(root,mode+".mp4");
            await new Job(new Render(p,prefs,0,30,1280,720,30),EncodingOption.Options[0],dest,mode,Mbps:5).Execute(_=>{},default);
            Console.WriteLine("PASS libx264 "+mode);
        }
    }
}
