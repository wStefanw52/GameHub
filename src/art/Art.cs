using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static partial class Art
{
    static Color C(string hex)=>(Color)ColorConverter.ConvertFromString("#"+hex);
    static Brush B(string hex)=>new SolidColorBrush(C(hex));
    static Brush Fade(string a,string b)=>new LinearGradientBrush(C(a),C(b),90);
    public static ImageSource Landscape(int seed,bool tall=false)
    {
        string[][] colors=[
            ["0E2027","287976","EFA975","FFF2BE","286161","153E46","102933"],
            ["0C2247","057CA3","7DF2CD","EDFFDF","13738D","144669","101C36"],
            ["390F41","C33865","FFA25A","FFEFAC","AD375D","652349","260F30"],
            ["161833","375ACE","FF89BD","FAEDFC","6C49A9","34337B","151735"]];
        var p=colors[seed%4];
        int h=tall?880:370;
        var rand=new Random(seed);
        var visual=new DrawingVisual();
        using(var d=visual.RenderOpen()){
            d.DrawRectangle(Fade(p[0],p[1]),null,new Rect(0,0,800,h*.56));
            d.DrawRectangle(Fade(p[1],p[2]),null,new Rect(0,h*.55,800,h*.22));
            for(int i=0;i<105;i++){
                double r=rand.NextDouble()*1.8;
                d.DrawEllipse(Brushes.White,null,new Point(rand.Next(800),rand.Next((int)(h*.49))),r,r);
            }
            double x=tall?477:490+rand.Next(130), y=h*.48, radius=tall?155:98;
            d.PushClip(new EllipseGeometry(new Point(x,y),radius,radius));
            d.DrawRectangle(Fade(p[3],p[2]),null,new Rect(x-radius,y-radius,2*radius,2*radius));
            for(int i=0;i<9;i++)d.DrawRectangle(B(p[1]),null,new Rect(x-radius,y+i*radius/9,2*radius,1+i*.7));
            d.Pop();
            for(int layer=0;layer<3;layer++){
                var geo=new StreamGeometry();
                using(var g=geo.Open()){
                    g.BeginFigure(new Point(0,h),true,true);
                    for(int i=0;i<=800;i+=10){
                        double a=h*(.57+layer*.10+.08*Math.Sin(i/77.0+seed+layer*2)+.025*Math.Sin(i/17.0)+rand.NextDouble()*.035);
                        g.LineTo(new Point(i,a),true,false);
                    }
                    g.LineTo(new Point(800,h),true,false);
                }
                d.DrawGeometry(B(p[4+layer]),null,geo);
            }
            for(int i=0;i<70;i++){
                double a=rand.Next(800),b=h*(.80+.19*rand.NextDouble()),size=h*(.04+rand.NextDouble()*.18)*Math.Abs(a-400)/400;
                for(int j=0;j<4;j++){
                    var t=new StreamGeometry();
                    using(var g=t.Open()){
                        double top=b-size+j*size*.18,w=size*(.08+j*.035);
                        g.BeginFigure(new Point(a,top),true,true);
                        g.LineTo(new Point(a-w,top+size*.43),true,false);
                        g.LineTo(new Point(a+w,top+size*.43),true,false);
                    }
                    d.DrawGeometry(B("101123"),null,t);
                }
            }
        }
        var bmp=new RenderTargetBitmap(800,h,96,96,PixelFormats.Pbgra32);
        bmp.Render(visual);bmp.Freeze();return bmp;
    }
}
