using System.Text.Json;
using System.Text.Json.Nodes;

namespace SwissCut;
public sealed class Director(AiSettings config,Preferences preferences)
{
    public record Result(Project Candidate,string Report,string? Draft);
    static object Context(Project p,bool includeText){
        var s=p.Seq;
        return new{
            media=p.Media.Select(a=>new{a.Id,a.W,a.H,a.Seconds,a.Audio,a.Still}),
            s.Fps,s.Width,s.Height,s.End,tracks=s.Tracks.Select(t=>new{t.Id,t.Audio,t.Locked,t.Muted,t.Hidden}),
            clips=s.Clips.Select(c=>new{c.Id,c.AssetId,c.Start,c.Length,c.Offset,c.Speed,c.Lane,
                text=includeText?c.Text:null,c.Fx.Volume,c.Fx.Saturation,c.Fx.Brightness,c.Fx.Effects}),
            markers=s.Marks.Select(m=>m.Frame)
        };
    }
    static Render RenderOf(Project p,Preferences prefs)=>new(p,prefs,0,p.Seq.End,p.Seq.Width,p.Seq.Height,p.Seq.Fps);
    static async Task<object> Analyze(Asset a,int fps,CancellationToken token){
        var c=new Clip{Length=(int)(Math.Min(180,a.Seconds)*fps)};
        double seconds=(double)c.Length/fps;
        var scenes=a.Video&&!a.Still&&seconds>0?await Analysis.Times(c,a,fps,false,token):[];
        var points=a.Video&&!a.Still&&seconds>.1?await Samples.Motion(a,0,seconds,8,token):[];
        var audio=a.Audio&&seconds>0?await Samples.Audio(a,0,seconds,-40,.4,token):null;
        var beats=a.Audio&&seconds>0?await Analysis.Times(c,a,fps,true,token):[];
        return new{a.Id,seconds,scenes=scenes.Take(16),beats=beats.Take(24),quiet=audio?.Gaps.Take(12),peak=audio?.Peaks.DefaultIfEmpty().Max(),
            views=points.Select(m=>new{second=Math.Round(m.Time,2),light=Math.Round(m.Brightness,2),motion=Math.Round(m.Change,2)})};
    }
    static async Task<JsonArray> Attach(Project p,Preferences prefs,AiSettings settings,string mode,string folder,CancellationToken token){
        JsonArray items=[];
        if(mode=="Text only")return items;
        if(p.Seq.End<1)throw new ArgumentException("Place clips on the timeline to attach samples.");
        var r=RenderOf(p,prefs);
        if(mode=="Sampled frames"){
            for(int i=0;i<settings.Samples;i++){
                int frame=(int)((i+.5)*r.Count/settings.Samples);
                var bytes=await Samples.Frame(r,frame,settings.Width,token);
                items.Add(new JsonObject{["type"]="image_url",["image_url"]=new JsonObject{["url"]="data:image/png;base64,"+Convert.ToBase64String(bytes)}});
            }
        }else{
            bool audio=mode=="Audio excerpt";
            var format=EncodingOption.Options.First(o=>o.Ext==(audio?"wav":"mp4"));
            string path=Path.Combine(folder,Guid.NewGuid()+"."+format.Ext);
            int h=Math.Clamp((int)((double)settings.Width*r.Height/r.Width)&~1,2,720);
            var excerpt=r with{Count=Math.Min(r.Count,10*r.Rate),Width=settings.Width,Height=h,Rate=Math.Min(24,r.Rate)};
            await new Job(excerpt,format,path,Quality:28).Execute(_=>{},token);
            if(new FileInfo(path).Length>8000000)throw new IOException("Excerpt exceeds 8 MB.");
            var encoded=Convert.ToBase64String(await File.ReadAllBytesAsync(path,token));
            items.Add(audio?new JsonObject{["type"]="input_audio",["input_audio"]=new JsonObject{["data"]=encoded,["format"]="wav"}}:
                new JsonObject{["type"]="video_url",["video_url"]=new JsonObject{["url"]="data:video/mp4;base64,"+encoded}});
        }
        return items;
    }
    public async Task<Result> Run(Project original,string request,bool director,string mode,bool shareText,Action<string> progress,CancellationToken token){
        var ai=new Inference(config);
        var p=Disk.Clone(original);Commands.Validate(p);
        List<object> analysis=[];List<string> report=[];
        var folder=Path.Combine(Disk.Home,"Drafts",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string? draft=null;
        if(director){
            foreach(var a in p.Media.Take(6)){
                progress($"Analyzing source {analysis.Count+1} of {Math.Min(6,p.Media.Count)}");
                analysis.Add(await Analyze(a,p.Seq.Fps,token));
            }
        }
        int passes=director?config.Iterations:1;
        for(int pass=1;pass<=passes;pass++){
            token.ThrowIfCancellationRequested();
            progress($"Preparing pass {pass}/{passes}");
            string prompt="Task: "+request+"\n"+(pass>1?"Review the current draft. Only propose additional improvements. ":"")+
                "Commands (fields ending in ? optional). Use IDs from current state. fx is a partial Style with case-sensitive properties. "+
                "Common fields: Brightness (-1..1), Saturation, Contrast, Gamma, Exposure, Framing (Fit, Fill, Stretch), crop percentages Left, Right, Top, Bottom, Detail, Softness, Volume, Pan, Mid, MidHz, HighPass, LowPass, StereoWidth, DeEss, Normalize, Compress, Denoise, In, Out, X, Y, Scale, Rotate, Opacity, Transition (Fade, Rise, Slide left), Box, Size, Ink.\n"+
                JsonSerializer.Serialize(new{operations=Commands.Specs,effects=Effects.Filters.Keys,project=Context(p,shareText),analysis,pass,passes});
            var attachments=await Attach(p,preferences,config,mode,folder,token);
            progress($"Planning pass {pass}/{passes}");
            var plan=await ai.Plan(prompt,attachments,progress,token);
            var actions=plan["actions"]!.AsArray();
            p=await Commands.Apply(p,actions,token);
            report.Add($"Pass {pass} · {plan["summary"]}\n{actions.ToJsonString(new(){WriteIndented=true})}");
            if(!director||p.Seq.End==0||pass>1&&actions.Count==0)break;
            var render=RenderOf(p,preferences);
            double scale=Math.Min(1,360.0/render.Height);
            render=render with{Width=Math.Max(2,(int)(render.Width*scale)&~1),Height=Math.Max(2,(int)(render.Height*scale)&~1),Rate=Math.Min(30,render.Rate)};
            draft=Path.Combine(folder,$"draft-{pass}.mp4");
            var ui=new Progress<double>(n=>progress($"Rendering draft {pass} · {n:P0}"));
            await new Job(render,EncodingOption.Options[0],draft,Quality:28).Execute(((IProgress<double>)ui).Report,token);
            progress("Reviewing draft");
            analysis=[await Analyze(await Media.Probe(draft,token),render.Rate,token)];
        }
        report.Add($"{ai.Used} tokens {(ai.Estimated?"(upper estimate)":"(reported)")}"+
            (config.InputRate>0&&config.OutputRate>0?$" · estimated USD {ai.Cost:F5}":""));
        return new(p,string.Join("\n",report),draft);
    }
}
