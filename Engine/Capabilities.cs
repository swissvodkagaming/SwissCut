using System.Collections.Concurrent;
using System.Windows.Media.Imaging;
namespace SwissCut;
public static class Capabilities
{
    static readonly ConcurrentDictionary<string,Task<bool>> results=new();
    public static Task<bool> Available(EncodingOption opt,bool refresh=false){
        if(!opt.Gpu)return Task.FromResult(true);
        string key=opt.Video!;
        if(refresh)results.TryRemove(key,out _);
        return results.GetOrAdd(key,async codec=>{
            using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(12));
            try{
                await Media.Run(["-f","lavfi","-i","color=s=1280x720","-frames:v","1","-c:v",codec,"-f","null","-"],ct:limit.Token);
                return true;
            }catch(Exception){return false;}
        });
    }
}
public sealed class FrameCache(long capacity)
{
    readonly LinkedList<(int,BitmapSource,long)> list=new();
    readonly Dictionary<int,LinkedListNode<(int,BitmapSource,long)>> frames=[];
    long bytes;
    string context="";
    public void Reset(string key){
        if(key==context)return;
        context=key;list.Clear();frames.Clear();bytes=0;
    }
    public void Put(int index,BitmapSource frame){
        if(frames.ContainsKey(index))return;
        long size=frame.PixelWidth*(long)frame.PixelHeight*4;
        if(size>capacity)return;
        while(bytes+size>capacity&&list.Last!=null){
            var (i,_,cost)=list.Last.Value;frames.Remove(i);bytes-=cost;list.RemoveLast();
        }
        frames[index]=list.AddFirst((index,frame,size));bytes+=size;
    }
    public BitmapSource? Get(int index){
        if(!frames.TryGetValue(index,out var item))return null;
        list.Remove(item);list.AddFirst(item);return item.Value.Item2;
    }
}
