using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

static class Protocol
{
    static void Reply(object value)=>Console.WriteLine(JsonSerializer.Serialize(value));
    static object Result(object data){
        List<object> content=[];
        if(data is List<Workspace.Sample> images){
            foreach(var sample in images){
                content.Add(new{type="text",text=$"Frame {sample.Frame}, {sample.Time:F3} s"});
                content.Add(new{type="image",mimeType="image/png",data=Convert.ToBase64String(sample.Png)});
            }
            data=images.Select(i=>new{i.Frame,i.Time}).ToArray();
        }
        else content.Add(new{type="text",text=JsonSerializer.Serialize(data)});
        return new{content,structuredContent=new{data},isError=false};
    }
    public static async Task Serve(Workspace workspace,CancellationToken token){
        Console.InputEncoding=Console.OutputEncoding=new UTF8Encoding(false);
        var active=new ConcurrentDictionary<string,CancellationTokenSource>();
        using var gate=new SemaphoreSlim(1);
        using var session=CancellationTokenSource.CreateLinkedTokenSource(token);
        async Task Handle(JsonNode id,string method,JsonObject args,CancellationTokenSource timeout){
            try{
                await gate.WaitAsync(timeout.Token);
                try{
                    object result=method switch{
                        "initialize"=>new{protocolVersion="2025-06-18",capabilities=new{tools=new{}},serverInfo=new{name="SwissCut",version="0.2.0-alpha.1"}},
                        "ping"=>new{}, "tools/list"=>new{tools=workspace.Tools()},
                        "tools/call"=>Result(await workspace.Call(args["name"]!.GetValue<string>(),args["arguments"]?.AsObject()??new(),timeout.Token)),
                        _=>throw new NotSupportedException("Unknown method.")
                    };
                    Reply(new{jsonrpc="2.0",id,result});
                }finally{gate.Release();}
            }catch(Exception e){
                string message=timeout.IsCancellationRequested?"Request cancelled or timed out.":e.Message;
                if(method=="tools/call")Reply(new{jsonrpc="2.0",id,result=new{isError=true,content=new[]{new{type="text",text=message}}}});
                else Reply(new{jsonrpc="2.0",id,error=new{code=-32601,message}});
            }finally{active.TryRemove(id.ToJsonString(),out _);timeout.Dispose();}
        }
        var pending=new List<Task>();
        try{
            var buffer=new char[8192];var line=new StringBuilder();
            while(await Console.In.ReadAsync(buffer.AsMemory(),session.Token) is int n&&n>0){
                for(int i=0;i<n;i++){
                    if(buffer[i]!='\n'){
                        if(line.Length>=1048576)throw new InvalidDataException("Request exceeds 1 MiB.");
                        line.Append(buffer[i]);continue;
                    }
                    string raw=line.ToString();line.Clear();
                    try{
                        var request=JsonNode.Parse(raw)!.AsObject();
                        string method=request["method"]!.GetValue<string>();var args=request["params"]?.AsObject()??new();
                        if(request["id"] is not JsonNode id){
                            if(method=="notifications/cancelled"&&active.TryGetValue(args["requestId"]!.ToJsonString(),out var stop))stop.Cancel();
                            continue;
                        }
                        if(active.Count>=16)throw new InvalidOperationException("Too many pending requests.");
                        var timeout=CancellationTokenSource.CreateLinkedTokenSource(session.Token);timeout.CancelAfter(TimeSpan.FromMinutes(15));
                        if(!active.TryAdd(id.ToJsonString(),timeout))throw new ArgumentException("Duplicate request ID.");
                        pending.RemoveAll(t=>t.IsCompleted);
                        pending.Add(Task.Run(()=>Handle(id,method,args,timeout)));
                    }catch(Exception ex){Reply(new{jsonrpc="2.0",id=(object?)null,error=new{code=-32600,message=ex.Message}});}
                }
            }
        }finally{session.Cancel();await Task.WhenAll(pending);await workspace.Close();}
    }
}
