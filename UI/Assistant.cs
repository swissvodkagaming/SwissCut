using Microsoft.Win32;
using System.Text.Json;
using static SwissCut.UI;
namespace SwissCut;

public sealed partial class Editor
{
    static string AiFile=>Path.Combine(Disk.Home,"ai.json");
    static AiSettings AiConfig()=>File.Exists(AiFile)?Disk.Read<AiSettings>(AiFile):new();
    IEnumerable<(string,Action)> AiMenu(){
        yield return ("Assistant…",()=>Assistant(false));
        yield return ("Director…",()=>Assistant(true));
        yield return ("AI settings & agent access…",AiPreferences);
        yield return ("Activity log…",()=>{
            var log=Field(File.Exists(Activity.Log)?string.Join("\n",File.ReadLines(Activity.Log).TakeLast(200)):"No activity yet.");
            log.IsReadOnly=true;log.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            Dialog(this,"Local AI activity",log,630,520).ShowDialog();
        });
    }
    void AiPreferences(){
        var c=AiConfig();var address=Field(c.Address);var model=Field(c.Model);var key=new PasswordBox{Margin=new(5),Padding=new(5)};
        var summary=Note("");var statusText=Note("");var models=new ComboBox();
        Dictionary<string,string> capabilities=[];
        var providers=Pick(AiSettings.Providers.Keys,c.Provider,name=>{
            address.Text=AiSettings.Providers[name];model.Clear();key.Clear();models.ItemsSource=null;
        });
        void Describe(){
            try{
                var uri=new AiSettings{Address=address.Text.Trim()}.Endpoint();
                summary.Text=(AiSettings.Local(uri)?"Local loopback":"Remote HTTPS · requests leave this computer")+
                    (Vault.Read(uri)==""?" · no saved key":" · key in Windows Credential Manager");
            }catch{summary.Text="Enter a valid base URL.";}
        }
        address.TextChanged+=(_,_)=>{key.Clear();Describe();};Describe();
        var effort=Field(c.Effort);var context=Field(c.Context.ToString());var tokens=Field(c.Tokens.ToString());
        var seconds=Field(c.Timeout.ToString());var minutes=Field(c.Minutes.ToString());var loops=Field(c.Iterations.ToString());
        var priceIn=Field(c.InputRate.ToString());var priceOut=Field(c.OutputRate.ToString());var cap=Field(c.Limit.ToString());
        var samples=Field(c.Samples.ToString());var pixels=Field(c.Width.ToString());
        var stream=Check("Stream responses with usage reporting",c.Stream);
        var tools=Check("Use the propose_edits function",c.Tools);
        var json=Check("Request JSON mode for plain responses",c.JsonMode);
        var folder=Field(c.Root);
        var edit=Check("Edit",c.Grants.Contains("edit"));var save=Check("Save",c.Grants.Contains("save"));var render=Check("Render",c.Grants.Contains("render"));
        var config=Field("");config.IsReadOnly=true;config.TextWrapping=TextWrapping.Wrap;config.MinHeight=68;
        string Grants()=>string.Join(",",new[]{"read",edit.IsChecked==true?"edit":"",save.IsChecked==true?"save":"",render.IsChecked==true?"render":""}.Where(x=>x!=""));
        void ShowConfig(){
            config.Text=JsonSerializer.Serialize(new{mcpServers=new{swisscut=new{command=Path.Combine(AppContext.BaseDirectory,"SwissCut.Cli.exe"),args=new[]{"mcp",folder.Text,Grants()}}}});
        }
        folder.TextChanged+=(_,_)=>ShowConfig();foreach(var box in new[]{edit,save,render})box.Click+=(_,_)=>ShowConfig();ShowConfig();
        static double Money(TextBox field)=>double.TryParse(field.Text,out double x)&&x>=0&&x<=100000?x:throw new ArgumentException("Enter nonnegative prices.");
        void Read(){
            c.Provider=(string)providers.SelectedItem;c.Address=address.Text.Trim();var url=c.Endpoint();
            c.Model=model.Text.Trim();c.Effort=effort.Text.Trim();c.Stream=stream.IsChecked==true;c.Tools=tools.IsChecked==true;c.JsonMode=json.IsChecked==true;
            c.Context=Int(context,512,2000000);c.Tokens=Int(tokens,512,10000000);c.Timeout=Int(seconds,5,3600);c.Minutes=Int(minutes,1,480);c.Iterations=Int(loops,1,10);
            c.Samples=Int(samples,1,12);c.Width=Int(pixels,64,1280)&~1;
            c.Limit=Money(cap);c.InputRate=Money(priceIn);c.OutputRate=Money(priceOut);
            c.Root=folder.Text;c.Grants=Grants();
            if(key.Password.Length>0){Vault.Save(url,key.Password);key.Clear();Describe();}
        }
        var test=Btn("Test & list models",()=>{});
        models.SelectionChanged+=(_,_)=>{if(models.SelectedItem is string id){model.Text=id;statusText.Text=capabilities[id];}};
        var body=Col(Heading("Inference"),Pair("Provider",providers),Pair("Base URL",address),summary,Pair("API key",key),
            Note("A new key is saved for this exact endpoint on Test or Save. Leave blank to keep the saved key."),
            Even(test,Btn("Forget key",()=>{Vault.Save(new AiSettings{Address=address.Text.Trim()}.Endpoint(),"");key.Clear();Describe();})),
            Pair("Available",models),Pair("Model ID",model),statusText,
            Heading("Model features"),Note("Use only features supported by the selected model. No automatic provider fallback."),
            Pair("Reasoning effort",effort,155),stream,tools,json,
            Heading("Per request / run"),Pair("Context tokens",context,155),Pair("Run token budget",tokens,155),
            Pair("Timeout · seconds",seconds,155),Pair("Run limit · minutes",minutes,155),Pair("Director passes",loops,155),
            Pair("Sample count",samples,155),Pair("Sample width",pixels,155),
            Heading("Remote usage estimates"),Note("Enter USD per million tokens. Zero disables the estimated cost limit. Provider billing can differ."),
            Pair("Input / output",Even(priceIn,priceOut)),Pair("Run limit · USD",cap),
            Heading("External agents · stdio MCP"),Note("Choose a dedicated project folder. Copy this configuration to your client to start a session. Stop it in the client. Changes here only affect newly copied configurations."),
            Dock(folder,right:Btn("Browse",()=>{var d=new OpenFolderDialog();if(d.ShowDialog()==true)folder.Text=d.FolderName;})),
            Row(edit,save,render),config,Btn("Copy client configuration",()=>{if(!Directory.Exists(folder.Text))throw new ArgumentException("Choose an existing folder.");Clipboard.SetText(config.Text);}));
        var apply=Btn("Save settings",()=>{},"","Accent");
        var win=Dialog(this,"AI settings",Dock(Scroll(body),bottom:apply),570,810);
        using var cancel=new CancellationTokenSource();win.Closed+=(_,_)=>cancel.Cancel();
        test.Click+=async (_,_)=>{
            try{
                Read();test.IsEnabled=false;statusText.Text="Connecting…";
                capabilities=await new Inference(c).Discover(cancel.Token);
                models.ItemsSource=capabilities.Keys.ToArray();statusText.Text=$"{capabilities.Count} models found.";
                if(capabilities.ContainsKey(c.Model))models.SelectedItem=c.Model;
            }catch(Exception e){statusText.Text=e.Message;}finally{test.IsEnabled=true;}
        };
        apply.Click+=(_,_)=>{Read();Disk.Write(AiFile,c);win.Close();};
        win.ShowDialog();
    }

    void Assistant(bool director){
        Stop();
        var c=AiConfig();var uri=c.Endpoint();bool local=AiSettings.Local(uri);
        var task=Field("");task.AcceptsReturn=true;task.TextWrapping=TextWrapping.Wrap;task.MinHeight=80;
        var media=Pick(new[]{"Text only","Sampled frames","Audio excerpt","Video excerpt"},"Text only");
        var captions=Check("Include title and subtitle text",false);
        var log=Field("");log.IsReadOnly=true;log.AcceptsReturn=true;log.TextWrapping=TextWrapping.Wrap;log.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        var state=Note("Review changes before applying. Originals stay untouched.");
        var run=Btn("Generate plan",()=>{},"","Accent");var cancel=Btn("Cancel",()=>{});var apply=Btn("Apply edits",()=>{});var draft=Btn("View draft",()=>{});
        apply.IsEnabled=draft.IsEnabled=cancel.IsEnabled=false;
        var panel=Col(Heading((local?"Local":"Remote")+" · "+c.Provider+" / "+c.Model),Note(uri.AbsoluteUri),
            Heading(director?$"Director · up to {c.Iterations} passes":"Assistant · one pass"),task,Pair("Model input",media),captions,
            Note($"Frames are sampled evenly ({c.Samples} at {c.Width} px). Excerpts include the first 10 seconds. Video includes audio."),Even(run,cancel),state);
        var win=Dialog(this,director?"AI Director":"AI Assistant",Dock(log,top:panel,bottom:Even(draft,apply)),640,760);
        Director.Result? result=null;CancellationTokenSource? running=null;
        cancel.Click+=(_,_)=>running?.Cancel();win.Closed+=(_,_)=>running?.Cancel();
        run.Click+=async (_,_)=>{
            if(c.Model==""){Warn("Select a model under AI settings first.");return;}
            if(string.IsNullOrWhiteSpace(task.Text)){Warn("Describe an edit first.");return;}
            string mode=(string)media.SelectedItem;bool text=captions.IsChecked==true;
            if(!local&&!Ask($"Send to {uri.Host} for up to {(director?c.Iterations:1)} requests?\n\nYour prompt, timeline timing, IDs, media dimensions and effect settings"+
                (director?", local scene, sound and draft summaries":"")+(text?", title and subtitle text":"")+
                ".\n"+(mode=="Text only"?"No media files.":mode=="Sampled frames"?$"{c.Samples} PNG samples per request.":mode+" of up to 10 seconds per request.")+
                "\nThe provider may bill for usage. Continue?"))return;
            result=null;log.Clear();apply.IsEnabled=draft.IsEnabled=run.IsEnabled=false;cancel.IsEnabled=true;
            using var stop=new CancellationTokenSource(TimeSpan.FromMinutes(c.Minutes));running=stop;
            try{
                result=await new Director(c,prefs).Run(P,task.Text,director,mode,text,value=>state.Text=value,stop.Token);
                stop.Token.ThrowIfCancellationRequested();
                log.Text=result.Report;apply.IsEnabled=true;draft.IsEnabled=result.Draft!=null;state.Text="Review the proposed timeline changes below.";
            }catch(Exception ex){state.Text=stop.IsCancellationRequested?"Cancelled or time limit reached. Timeline unchanged.":ex.Message;}
            finally{running=null;run.IsEnabled=true;cancel.IsEnabled=false;}
        };
        draft.Click+=(_,_)=>{if(result?.Draft is string path)System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true});};
        apply.Click+=(_,_)=>{
            if(result==null)return;
            var checkpoint=Path.Combine(Disk.Home,"Checkpoints",Guid.NewGuid()+".swisscut");
            Disk.Write(checkpoint,P,replace:false);
            Change(()=>{P=result.Candidate;Head=0;ClearRange();source=null;});
            timeline.Fit();Activity.Record("editor","apply");win.Close();Say("AI changes applied · Ctrl+Z to undo");
            if(director&&S.End>0&&Ask("Open export settings for the approved timeline?"))ExportDialog();
        };
        win.ShowDialog();
    }
}
