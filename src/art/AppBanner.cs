using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Hub
{
    static Color BrandColor(BitmapSource? source){
        if(source==null)return Color.FromRgb(37,76,108);
        var bmp=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
        var pixels=new byte[bmp.PixelWidth*bmp.PixelHeight*4];
        bmp.CopyPixels(pixels,bmp.PixelWidth*4,0);
        var colors=new Dictionary<int,int>();
        for(int i=0;i<pixels.Length;i+=4){
            if(pixels[i+3]<220)continue;
            int b=pixels[i],g=pixels[i+1],r=pixels[i+2];
            int chroma=Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b));
            int key=(r>>3)*1024+(g>>3)*32+(b>>3);
            colors[key]=colors.GetValueOrDefault(key)+chroma+8;
        }
        if(colors.Count==0)return Color.FromRgb(46,58,66);
        int color=colors.MaxBy(kv=>kv.Value).Key;
        return Color.FromRgb((byte)((color>>10)*8+4),(byte)(((color>>5)&31)*8+4),(byte)((color&31)*8+4));
    }
    static void AppBanner(Border cover,Grid overlay,ImageSource? icon,string title){
        var color=BrandColor(icon as BitmapSource);
        // A tonal backdrop drawn from the actual application icon.
        var shade=Color.FromRgb((byte)(color.R*.42),(byte)(color.G*.42),(byte)(color.B*.42));
        cover.Background=new LinearGradientBrush(Color.FromRgb((byte)(color.R*.66),(byte)(color.G*.66),(byte)(color.B*.66)),shade,24);
        var ink="#FFFFFF";
        if(icon!=null){
            var print=new ImageBrush(icon){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Center};
            overlay.Children.Add(new Border{Background=print,Opacity=.08,CornerRadius=cover.CornerRadius});
        }
        var lockup=Row();
        if(icon!=null){
            var logo=new Image{Source=icon,Width=76,Height=76};
            RenderOptions.SetBitmapScalingMode(logo,BitmapScalingMode.HighQuality);
            lockup.Children.Add(logo);lockup.Children.Add(Gap(8));
        }
        var label=T(title,32,ink,true);
        label.FontFamily=new FontFamily("Segoe UI");label.FontWeight=FontWeights.SemiBold;
        label.MaxWidth=380;label.MaxHeight=108;label.TextTrimming=TextTrimming.CharacterEllipsis;
        lockup.Children.Add(label);
        overlay.Children.Add(new Viewbox{Child=lockup,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
            Margin=new Thickness(24,36,24,24),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
    }
}
