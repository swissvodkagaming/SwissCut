using System.Runtime.InteropServices;
namespace SwissCut;

// Render Unicode text with system fonts. Pass text as literal UTF-8, never filter syntax or markup.
static class LinuxTitle
{
    const string Cairo="libcairo.so.2",Pango="libpango-1.0.so.0",PC="libpangocairo-1.0.so.0";
    [DllImport(Cairo)] static extern IntPtr cairo_image_surface_create(int format,int w,int h);
    [DllImport(Cairo)] static extern IntPtr cairo_create(IntPtr surface);
    [DllImport(Cairo)] static extern void cairo_set_source_rgba(IntPtr cr,double r,double g,double b,double a);
    [DllImport(Cairo)] static extern void cairo_rectangle(IntPtr cr,double x,double y,double w,double h);
    [DllImport(Cairo)] static extern void cairo_fill(IntPtr cr);
    [DllImport(Cairo)] static extern void cairo_move_to(IntPtr cr,double x,double y);
    [DllImport(Cairo)] static extern void cairo_set_line_width(IntPtr cr,double width);
    [DllImport(Cairo)] static extern void cairo_stroke(IntPtr cr);
    [DllImport(Cairo)] static extern int cairo_surface_write_to_png(IntPtr surface,string file);
    [DllImport(Cairo)] static extern void cairo_destroy(IntPtr cr);
    [DllImport(Cairo)] static extern void cairo_surface_destroy(IntPtr surface);
    [DllImport(PC)] static extern IntPtr pango_cairo_create_layout(IntPtr cr);
    [DllImport(PC)] static extern void pango_cairo_show_layout(IntPtr cr,IntPtr layout);
    [DllImport(PC)] static extern void pango_cairo_layout_path(IntPtr cr,IntPtr layout);
    [DllImport(Pango)] static extern IntPtr pango_font_description_new();
    [DllImport(Pango)] static extern void pango_font_description_set_family(IntPtr font,string name);
    [DllImport(Pango)] static extern void pango_font_description_set_weight(IntPtr font,int weight);
    [DllImport(Pango)] static extern void pango_font_description_set_absolute_size(IntPtr font,double size);
    [DllImport(Pango)] static extern void pango_font_description_free(IntPtr font);
    [DllImport(Pango)] static extern void pango_layout_set_font_description(IntPtr layout,IntPtr font);
    [DllImport(Pango)] static extern void pango_layout_set_text(IntPtr layout,string text,int length);
    [DllImport(Pango)] static extern void pango_layout_set_width(IntPtr layout,int width);
    [DllImport(Pango)] static extern void pango_layout_set_alignment(IntPtr layout,int align);
    [DllImport(Pango)] static extern void pango_layout_set_wrap(IntPtr layout,int wrap);
    [DllImport(Pango)] static extern void pango_layout_get_pixel_size(IntPtr layout,out int w,out int h);
    [DllImport("libgobject-2.0.so.0")] static extern void g_object_unref(IntPtr obj);

    public static void Write(string file,string text,Style f,int width,int height,string color){
        var surface=cairo_image_surface_create(0,width,height);
        var cr=cairo_create(surface);
        var layout=pango_cairo_create_layout(cr);
        var font=pango_font_description_new();
        try{
            pango_font_description_set_family(font,f.Font=="Segoe UI"?"Sans":f.Font);
            pango_font_description_set_weight(font,f.Bold?700:400);
            pango_font_description_set_absolute_size(font,height*f.Size*1024/100);
            pango_layout_set_font_description(layout,font);
            pango_layout_set_text(layout,(f.RTL?"\u200f":"")+text,-1);
            pango_layout_set_width(layout,(int)(width*.96*1024));
            pango_layout_set_wrap(layout,2);
            pango_layout_set_alignment(layout,1);
            pango_layout_get_pixel_size(layout,out int w,out int h);
            double x=.02*width,y=(height-h)/2.0;
            cairo_set_source_rgba(cr,0,0,0,.7);
            if(f.Box){
                cairo_rectangle(cr,(width-w)/2.0-height*.018,y-height*.006,w+height*.036,h+height*.012);
                cairo_fill(cr);
            }
            if(f.Shadow){
                cairo_move_to(cr,x+height*.003,y+height*.004);
                pango_cairo_show_layout(cr,layout);
            }
            if(f.Outline){
                cairo_move_to(cr,x,y);
                pango_cairo_layout_path(cr,layout);
                cairo_set_line_width(cr,Math.Max(1,height*.006));
                cairo_stroke(cr);
            }
            double Channel(int pos)=>Convert.ToInt32(color.Substring(pos,2),16)/255.0;
            cairo_set_source_rgba(cr,Channel(1),Channel(3),Channel(5),1);
            cairo_move_to(cr,x,y);
            pango_cairo_show_layout(cr,layout);
            if(cairo_surface_write_to_png(surface,file)!=0)throw new IOException("Cannot write rendered title.");
        }finally{
            pango_font_description_free(font);g_object_unref(layout);
            cairo_destroy(cr);cairo_surface_destroy(surface);
        }
    }
}
