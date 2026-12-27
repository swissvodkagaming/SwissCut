namespace SwissCut;
public static class Effects
{
    public static readonly Dictionary<string,string> Filters=new()
    {
        ["Monochrome"]="hue=s=0",
        ["Faded film"]="curves=all='0/0.08 0.5/0.56 1/0.94',eq=saturation=0.78",
        ["Warm print"]="colorbalance=rs=0.06:gm=0.02:bh=-0.10",
        ["Teal shadows"]="colorbalance=rs=-0.12:gs=0.04:bs=0.12:rh=0.08",
        ["Sepia"]="colorchannelmixer=.393:.769:.189:0:.349:.686:.168:0:.272:.534:.131",
        ["Negative"]="negate",
        ["Vignette"]="vignette=PI/5",
        ["Film grain"]="noise=alls=10:allf=t+u",
        ["Gaussian blur"]="gblur=sigma=5",
        ["Directional blur"]="dblur=angle=30:radius=12",
        ["Motion blur"]="tmix=frames=4:weights='1 2 3 5'",
        ["Sharpen"]="unsharp=5:5:1.1",
        ["Lens bend"]="lenscorrection=k1=-0.28:k2=0.08",
        ["RGB split"]="rgbashift=rh=5:bh=-5",
        ["VHS"]="noise=alls=12:allf=t+u,rgbashift=rh=-3:bh=3,drawgrid=width=iw:height=4:thickness=1:color=black@0.15",
        ["Mosaic"]="pixelize=w=16:h=16",
        ["Mirror"]="hflip",
        ["Flip vertically"]="vflip",
        ["Cinema bars"]="drawbox=w=iw:h=ih*0.12:c=black:t=fill,drawbox=y=ih*0.88:w=iw:h=ih*0.12:c=black:t=fill",
        ["Pencil"]="edgedetect=mode=colormix:high=0.18",
        ["Soft glow"]="gblur=sigma=1.4,eq=gamma=1.25:saturation=1.18",
        ["Denoise"]="hqdn3d",
        ["Stabilize"]="deshake=rx=32:ry=32:edge=mirror",
        ["Soft border"]="vignette=PI/3.5",
        ["Burn in"]="fade=t=in:d=0.45:color=0xff9f42",
        ["Perspective"]="perspective=x0=W*0.08:y0=H*0.04:x1=W*0.92:y1=H*0.04:x2=0:y2=H:x3=W:y3=H:sense=destination",
        ["Auto levels"]="histeq=strength=0.25:intensity=0.15",
        ["Optical flow"]="minterpolate=fps={fps}:mi_mode=mci"
    };
}
