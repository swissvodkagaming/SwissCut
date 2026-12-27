using System.Text;
using System.Text.RegularExpressions;
using System.Net.Http;
using System.Security.Cryptography;
namespace SwissCut;
public static class Captions
{
    public static List<Clip> Parse(string raw,int fps){
        var result=new List<Clip>();
        int Frame(string s){
            var parts=s.Replace(',','.').Split(':');double seconds=0;
            foreach(string part in parts)seconds=seconds*60+double.Parse(part,CultureInfo.InvariantCulture);
            return (int)Math.Round(seconds*fps);
        }
        void Add(string first,string last,string text){
            int start=Frame(first),end=Frame(last);if(end<=start||string.IsNullOrWhiteSpace(text))return;
            result.Add(new(){Start=start,Length=end-start,Text=text.Trim(),Fx=new(){Box=true,Size=4.1,Bold=false,Y=37}});
        }
        var lines=raw.TrimStart('\uFEFF').Replace("\r","").Split('\n');
        for(int i=0;i<lines.Length;i++){
            if(lines[i].StartsWith("Dialogue:",StringComparison.OrdinalIgnoreCase)){
                var fields=lines[i].Split(',',10);
                if(fields.Length==10)Add(fields[1],fields[2],Regex.Replace(fields[9],@"\{[^}]*\}","").Replace("\\N","\n"));continue;
            }
            var m=Regex.Match(lines[i],@"^\s*([\d:,\.]+)\s*-->\s*([\d:,\.]+)");
            if(!m.Success)continue;
            List<string> body=[];
            while(i+1<lines.Length&&!string.IsNullOrWhiteSpace(lines[i+1])&&!lines[i+1].Contains("-->"))body.Add(lines[++i]);
            Add(m.Groups[1].Value,m.Groups[2].Value,Regex.Replace(string.Join('\n',body),"<[^>]+>",""));
        }
        return result;
    }
    public static string Serialize(Sequence seq,string ext){
        bool ass=ext==".ass",vtt=ext==".vtt";
        string Time(int frame){
            var t=TimeSpan.FromMilliseconds(Math.Round(frame*1000.0/seq.Fps));
            return ass?$"{(int)t.TotalHours}:{t:mm\\:ss\\.ff}":$"{(int)t.TotalHours:00}:{t:mm\\:ss}{(vtt?".":",")}{t.Milliseconds:000}";
        }
        var sb=new StringBuilder();
        if(ass)sb.AppendLine("[Script Info]\nScriptType: v4.00+\nPlayResX: 1920\nPlayResY: 1080\n[V4+ Styles]\nFormat: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding\nStyle: Default,Arial,54,&H00FFFFFF,&H00FFFFFF,&H00000000,&H00000000,0,0,0,0,100,100,0,0,1,2,1,2,40,40,60,1\n[Events]\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text");
        if(vtt)sb.AppendLine("WEBVTT\n");
        int index=0;
        foreach(var c in seq.Clips.Where(c=>c.AssetId==null&&c.SequenceId==null&&!c.Adjustment).OrderBy(c=>c.Start)){
            if(ass)sb.AppendLine($"Dialogue: 0,{Time(c.Start)},{Time(c.End)},Default,,0,0,0,,"+c.Text.Replace("\r","").Replace("\n","\\N"));
            else sb.AppendLine($"{++index}\n{Time(c.Start)} --> {Time(c.End)}\n{c.Text}\n");
        }return sb.ToString();
    }
    public static async Task<List<Clip>> Transcribe(Render r,string model,bool gpu,bool translate,CancellationToken token){
        using var g=new Graph(r,false,true);
        File.Copy(model,Path.Combine(g.Folder,"model.bin"));
        var graph=Path.Combine(g.Folder,"graph.txt");
        File.AppendAllText(graph,$";\n[sound]whisper=model=model.bin:language=auto:queue=10:use_gpu={(gpu?1:0)}:translate={(translate?1:0)}:destination=captions.srt:format=srt[spoken]");
        var args=g.Args;args[args.IndexOf("[sound]")]="[spoken]";
        await Media.Run([..args,"-f","null","-"],ct:token,dir:g.Folder);
        var outFile=Path.Combine(g.Folder,"captions.srt");
        return File.Exists(outFile)?Parse(await File.ReadAllTextAsync(outFile,token),r.Project.Seq.Fps):[];
    }
    public static async Task Download(string name,string file,Action<double> progress,CancellationToken token){
        string expected=name=="tiny"?"bd577a113a864445d4c299885e0cb97d4ba92b5f":"465707469ff3a37a2b9b8d8f89f2f99de7299dac";
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string tmp=file+"."+Guid.NewGuid()+".part";
        try{
            using var http=new HttpClient();
            using var result=await http.GetAsync($"https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-{name}.bin",HttpCompletionOption.ResponseHeadersRead,token);
            result.EnsureSuccessStatusCode();
            await using var stream=await result.Content.ReadAsStreamAsync(token);
            await using(var dest=new FileStream(tmp,FileMode.CreateNew,FileAccess.ReadWrite)){
                var b=new byte[131072];int n;
                while((n=await stream.ReadAsync(b,token))>0){
                    await dest.WriteAsync(b.AsMemory(0,n),token);progress((double)dest.Length/(result.Content.Headers.ContentLength??(name=="tiny"?77700000:148000000)));
                }
                dest.Position=0;
                if(!Convert.ToHexString(await SHA1.HashDataAsync(dest,token)).Equals(expected,StringComparison.OrdinalIgnoreCase))throw new IOException("Model checksum mismatch.");
            }
            File.Move(tmp,file);
        }finally{File.Delete(tmp);}
    }
}
