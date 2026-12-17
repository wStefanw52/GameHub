using System;
using System.Windows;
using System.Windows.Media;

static partial class Art
{
    // Four original vector prints. The composition stays legible when the card crops its edges.
    static readonly ImageSource?[] posters=new ImageSource?[4];
    public static ImageSource Poster(string title,long id){
        int n=title switch{"Neon Ridge"=>0,"Blue Horizon"=>1,"Ember Valley"=>2,"Polar Drift"=>3,_=>(int)(id%4)};
        return posters[n]??=DrawPoster(n);
    }
    static ImageSource DrawPoster(int n){
        var group=new DrawingGroup{ClipGeometry=new RectangleGeometry(new Rect(0,0,800,320))};
        using(var d=group.Open()){
            void P(string color,string shape)=>d.DrawGeometry(B(color),null,Geometry.Parse(shape));
            void R(string c,double x,double y,double w,double h)=>d.DrawRectangle(B(c),null,new Rect(x,y,w,h));
            void L(string c,double width,double x,double y,double u,double v)=>d.DrawLine(new Pen(B(c),width),new Point(x,y),new Point(u,v));
            void Sun(string c,double x,double y,double r)=>d.DrawEllipse(B(c),null,new Point(x,y),r,r);
            var random=new Random(76);
            R(new[]{"35365F","70C4D0","F7AC59","C6E3EC"}[n],0,0,800,320);
            if(n==0){
                Sun("FF8F74",396,137,109);
                for(int i=0;i<8;i++)R("35365F",270,126+13*i,250,2+i);
                P("68568A","M0 128L90 99 180 129 234 76 331 164 389 193 580 101 800 164V320H0Z");
                P("23294A","M0 27L102 142 201 131 290 191 419 201 550 157 654 54 800 145V320H0Z");
                P("13182F","M0 161L267 206 396 198 586 184 800 125V320H0Z");
                P("3C3A5D","M0 320L385 199H436L800 320Z");
                P("F47F76","M0 305L383 199 58 320H0Z M800 303L436 199 733 320H800Z");
                P("F9DDB8","M271 320L397 199 299 320Z M521 320L422 199 549 320Z");
                for(int i=0;i<7;i++){
                    double k=Math.Pow(.69,i),x=402-334*k,y=200+58*k;
                    foreach(double a in new[]{x,817-x}){
                        L("13182F",6*k,a,y,a,y-220*k);L("FFAB84",3*k,a,y-220*k,a+(a<400?1:-1)*36*k,y-220*k);
                    }
                }
            }else if(n==1){
                Sun("FFF2CD",248,103,64);
                P("F1EAD2","M0 120L116 106 164 118 250 122H0Z M440 86L555 66 680 89Z");
                P("368998","M0 113L120 163 252 195 491 183 655 124 800 154V210H0Z");
                R("125669",0,194,800,126);
                for(int i=0;i<98;i++)R(i%5==0?"87CCBF":"287787",random.Next(800),random.Next(197,320),random.Next(8,94),random.Next(1,5));
                P("082F45","M259 229L511 211 461 244 301 246Z");
                L("123B4B",4,402,30,402,224);
                P("FFF1CD","M394 37Q271 135 285 214L394 201Z");
                P("FF7350","M411 60L411 200 500 194Z");
                P("FDE5BC","M410 125L452 154 464 172 410 142Z");
                P("BEE4D9","M243 244L368 251 210 259Z M420 245L554 231 477 246Z");
                for(int i=0;i<4;i++){double x=515+i*38,y=105-i*9;L("0D404E",3,x,y,x+12,y+5);L("0D404E",3,x+12,y+5,x+22,y-3);}
            }else if(n==2){
                Sun("FFE5A4",491,118,86);
                P("DF6D39","M0 61L116 136 233 76 392 172 577 127 686 65 800 139V320H0Z");
                P("A63E2F","M0 192L141 125 270 186 423 207 630 126 800 185V320H0Z");
                P("582334","M0 152L180 200 376 260 591 193 800 100V320H0Z");
                const string pine="281F2C";
                for(int i=0;i<120;i++){
                    double x=random.Next(800),y=305-Math.Abs(x-400)*.27,h=random.Next(24,118);
                    for(int j=0;j<4;j++)L(pine,2+j*4,x,y-h+j*h*.20,x,y-h+j*h*.20+h*.42);
                }
                P(pine,"M0 192L249 258 402 275 600 245 800 160V320H0Z");
                for(int i=0;i<3;i++){L(pine,6,456,137+i*40,532,177+i*40);L(pine,6,532,137+i*40,456,177+i*40);}
                R(pine,452,131,8,145);R(pine,530,131,8,145);R(pine,430,121,128,15);R(pine,451,77,88,49);
                P(pine,"M432 79L495 52 557 79Z");L(pine,3,511,36,511,72);
                for(int i=0;i<4;i++)R("FFCB75",459+i*19,87,14,20);
            }else{
                P("6A95B4","M0 199L198 39 300 135 410 18 546 134 620 61 800 194V320H0Z");
                P("F5F5E9","M0 199L198 39 159 131 134 112Z M290 148L410 18 455 97 403 70 374 131 368 93Z M550 135L620 61 656 123 616 93Z");
                P("245273","M0 80L200 202 540 173 800 98V265H0Z");
                P("EFF7F8","M0 161L800 239V320H0Z");
                P("92B9D2","M0 228L800 274V320H0Z");
                P("244961","M126 269L585 215 651 236 421 271Z");
                d.PushTransform(new RotateTransform(-6,400,206));
                P("DB452B","M218 181L265 169 309 122 447 122 514 175 595 192 611 232H216Z");
                P("142F44","M288 169L320 132H438L495 174Z");L("DC4729",8,373,129,373,175);
                P("FFB33D","M218 190H530L444 205H218Z");
                foreach(int x in new[]{287,529}){Sun("152334",x,229,39);Sun("EBECE1",x,229,22);Sun("435462",x,229,12);}
                R("FFF4CC",564,195,34,11);R("152334",206,156,76,8);L("152334",6,217,161,242,184);
                d.Pop();
                for(int i=0;i<44;i++)Sun("F4F7F9",random.Next(10,247),random.Next(214,294),random.Next(2,7));
            }
        }
        var result=new DrawingImage(group);result.Freeze();return result;
    }
}
