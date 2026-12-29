using System.Drawing;
using PixelFormat=System.Drawing.Imaging.PixelFormat;
using DrawSize=System.Drawing.Size;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HamirDock;

// Snapshot of what is behind the dock panel, blurred and tinted with the
// user's transparency/blur settings (true glassmorphism with adjustable radius).
internal static class GlassImage
{
    internal static BitmapSource? Capture(int x,int y,int width,int height)
    {
        if(width<1||height<1)return null;
        try
        {
            using var bitmap=new Bitmap(width,height,PixelFormat.Format32bppArgb);
            using(var graphics=Graphics.FromImage(bitmap))
                graphics.CopyFromScreen(x,y,0,0,new DrawSize(width,height),CopyPixelOperation.SourceCopy);
            var data=bitmap.LockBits(new Rectangle(0,0,width,height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try
            {
                var pixels=new int[width*height];
                Marshal.Copy(data.Scan0,pixels,0,pixels.Length);
                return BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,pixels,width*4);
            }
            finally{bitmap.UnlockBits(data);}
        }
        catch{return null;}
    }
    internal static BitmapSource? Render(BitmapSource source,int blurRadius,System.Windows.Media.Color tint,int tintAlpha)
    {
        int sourceWidth=source.PixelWidth,sourceHeight=source.PixelHeight;
        if(sourceWidth<1||sourceHeight<1)return null;
        const int factor=4;
        int width=Math.Max(1,sourceWidth/factor),height=Math.Max(1,sourceHeight/factor);
        var full=new int[sourceWidth*sourceHeight];
        source.CopyPixels(full,sourceWidth*4,0);
        var pixels=new int[width*height];
        for(int y=0;y<height;y++)
        {
            for(int x=0;x<width;x++)
            {
                int sb=0,sg=0,sr=0,n=0;
                for(int dy=0;dy<factor;dy++)
                {
                    int yy=Math.Min(sourceHeight-1,y*factor+dy);
                    for(int dx=0;dx<factor;dx++)
                    {
                        int xx=Math.Min(sourceWidth-1,x*factor+dx);
                        int p=full[yy*sourceWidth+xx];
                        sb+=p&255;sg+=(p>>8)&255;sr+=(p>>16)&255;n++;
                    }
                }
                pixels[y*width+x]=unchecked((int)0xFF000000)|((sr/n)<<16)|((sg/n)<<8)|(sb/n);
            }
        }
        int radius=(int)Math.Round(blurRadius/(double)factor);
        if(radius>0)
        {
            BoxBlur(pixels,width,height,radius);
            BoxBlur(pixels,width,height,Math.Max(1,radius/2));
        }
        int alpha=Math.Clamp(tintAlpha,0,255);
        if(alpha>0)
        {
            int tr=tint.R,tg=tint.G,tb=tint.B,keep=255-alpha;
            for(int i=0;i<pixels.Length;i++)
            {
                int pixel=pixels[i];
                int b=pixel&255,g=(pixel>>8)&255,r=(pixel>>16)&255;
                r=(r*keep+tr*alpha)/255;
                g=(g*keep+tg*alpha)/255;
                b=(b*keep+tb*alpha)/255;
                pixels[i]=unchecked((int)0xFF000000)|(r<<16)|(g<<8)|b;
            }
        }
        var result=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,pixels,width*4);
        result.Freeze();
        return result;
    }
    private static void BoxBlur(int[] pixels,int width,int height,int radius)
    {
        int r=Math.Min(radius,Math.Min(width,height)/2);
        if(r<1)return;
        var horizontal=new int[pixels.Length];
        for(int y=0;y<height;y++)
        {
            int row=y*width;
            for(int x=0;x<width;x++)
            {
                int sb=0,sg=0,sr=0;
                for(int dx=-r;dx<=r;dx++)
                {
                    int xx=x+dx;
                    if(xx<0)xx=0;else if(xx>=width)xx=width-1;
                    int p=pixels[row+xx];
                    sb+=p&255;sg+=(p>>8)&255;sr+=(p>>16)&255;
                }
                int n=2*r+1;
                horizontal[row+x]=unchecked((int)0xFF000000)|((sr/n)<<16)|((sg/n)<<8)|(sb/n);
            }
        }
        int diameter=2*r+1;
        for(int x=0;x<width;x++)
        {
            for(int y=0;y<height;y++)
            {
                int sb=0,sg=0,sr=0;
                for(int dy=-r;dy<=r;dy++)
                {
                    int yy=y+dy;
                    if(yy<0)yy=0;else if(yy>=height)yy=height-1;
                    int p=horizontal[yy*width+x];
                    sb+=p&255;sg+=(p>>8)&255;sr+=(p>>16)&255;
                }
                pixels[y*width+x]=unchecked((int)0xFF000000)|((sr/diameter)<<16)|((sg/diameter)<<8)|(sb/diameter);
            }
        }
    }
}
