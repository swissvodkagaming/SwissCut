using System.Windows.Media.Imaging;
using static SwissCut.UI;
namespace SwissCut;
public sealed partial class Editor
{
    void Scopes(){
        if(monitor.Source is not BitmapSource frame){Say("Preview a video frame first.");return;}
        var w=frame.PixelWidth;var h=frame.PixelHeight;
        byte[] pixels=new byte[w*h*4];frame.CopyPixels(pixels,w*4,0);
        const int width=512,height=256;
        var signal=new byte[width*height*3];var parade=new byte[signal.Length];var vector=new byte[signal.Length];var hist=new byte[signal.Length];
        var counts=new int[3,256];
        void Point(byte[] buf,int x,int y,int channel,int val){
            int i=3*((255-Math.Clamp(y,0,255))*width+Math.Clamp(x,0,width-1))+channel;
            buf[i]=(byte)Math.Min(255,buf[i]+val);
        }
        for(int i=0;i<w*h;i++){
            int b=pixels[4*i],g=pixels[4*i+1],r=pixels[4*i+2];
            int y=(54*r+183*g+19*b)/256;int x=i%w;
            for(int c=0;c<3;c++){
                int v=pixels[4*i+c];
                counts[c,v]++;Point(signal,x*width/w,y,c,24);
                Point(parade,((2-c)*w+x)*width/(3*w),v,c,35);
                Point(vector,256+(int)((b-y)/1.8556),128+(int)((r-y)/1.5748),c,3+v/10);
            }
        }
        for(int c=0;c<3;c++)for(int i=0;i<256;i++){
            int level=(int)(255*Math.Log(1+counts[c,i])/Math.Log(1+counts.Cast<int>().Max()));
            for(int y=0;y<level;y++){Point(hist,i*2,y,c,210);Point(hist,i*2+1,y,c,210);}
        }
        StackPanel Plot(string title,byte[] data){
            for(int i=0;i<width*height;i++)if(i/width%64==0||i%width%128==0)for(int c=0;c<3;c++)data[3*i+c]=Math.Max(data[3*i+c],(byte)40);
            return Col(Heading(title),new Image{Source=BitmapSource.Create(width,height,96,96,PixelFormats.Bgr24,null,data,width*3),Margin=new(5)});
        }
        var body=Col(Note("Preview snapshot   ·   "+clock.Text+"   ·   display RGB, 8-bit"),Even(Plot("Luma waveform",signal),Plot("RGB parade",parade)),Even(Plot("RGB histogram · log scale",hist),Plot("Vectorscope · Cb / Cr",vector)));
        var win=Dialog(this,"Color scopes",Scroll(body),960,660);win.Show();
    }
}
