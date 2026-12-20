using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

partial class Hub
{
    Border Poster(Game g,double height){
        var box=new Border{Height=height,CornerRadius=new CornerRadius(12),Background=Paint(Raised)};
        ImageSource? source=db.InMemory&&g.Path==""?Art.Poster(g.Title,g.Id):null;
        var bytes=(g.HasCover?db.Cover(g.Id):null)??Steam.Cover(Steam.Id(g.Path));
        source=PictureOrDefault(bytes,height>120?1080:360)??source;
        if(source!=null)box.Background=new ImageBrush(source){Stretch=Stretch.UniformToFill};
        else {
            var icon=IconReader.Read(Shortcuts.IconPath(g.Path),128);
            var art=new Grid();
            box.Child=art;
            if(icon!=null){
                box.Background=new SolidColorBrush(BrandColor(icon as System.Windows.Media.Imaging.BitmapSource));
                art.Children.Add(new Image{Source=icon,Height=height*.64,HorizontalAlignment=height>180?HorizontalAlignment.Right:HorizontalAlignment.Center,
                    Margin=new Thickness(0,0,height>180?80:0,0)});
            }else art.Children.Add(Mark("pad",Quiet,Math.Min(84,height*.65)));
        }
        return box;
    }
    sealed record HomeArt(ImageSource? Icon, ImageSource? Cover, Color Tone, string Initial);
    HomeArt ReadHomeArt(Game game){
        var path=Shortcuts.IconPath(game.Path);
        if(DiscordRoot(path) is string root &&
           (Path.GetFileName(path).Equals("Update.exe",StringComparison.OrdinalIgnoreCase)||!File.Exists(path))){
            var main=Path.Combine(root,Path.GetFileName(root)+".exe");
            if(File.Exists(main))path=main;
        }
        var icon=IconReader.Read(path,128)??SteamMark(Steam.Id(game.Path));
        var bytes=(game.HasCover?db.Cover(game.Id):null)??Steam.Cover(Steam.Id(game.Path));
        var cover=PictureOrDefault(bytes,1080)??(db.InMemory&&game.Path==""?Art.Poster(game.Title,game.Id):null);
        var sample=icon as System.Windows.Media.Imaging.BitmapSource;
        if(sample==null&&cover is System.Windows.Media.Imaging.BitmapSource bitmap){
            double factor=48d/Math.Max(bitmap.PixelWidth,bitmap.PixelHeight);
            sample=new System.Windows.Media.Imaging.TransformedBitmap(bitmap,new ScaleTransform(factor,factor));
        }
        var initial=System.Globalization.StringInfo.GetNextTextElement(game.Title.Trim()).ToUpperInvariant();
        return new(icon,cover,BrandColor(sample),initial);
    }
    static ImageSource? SteamMark(uint id){
        if(id==0||Steam.Root=="")return null;
        var folder=Path.Combine(Steam.Root,"appcache","librarycache",id.ToString());
        try{
            if(!Directory.Exists(folder))return null;
            foreach(var file in Directory.EnumerateFiles(folder,"*.jpg")){
                var key=Path.GetFileNameWithoutExtension(file);
                if(key.Length!=40||!key.All(Uri.IsHexDigit)||new FileInfo(file).Length>1000000)continue;
                var icon=PictureOrDefault(File.ReadAllBytes(file),128);
                if(icon!=null&&icon.PixelHeight==icon.PixelWidth)return icon;
            }
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
        return null;
    }
    static FrameworkElement HomeMark(HomeArt artwork,double size,bool print=false){
        if(artwork.Icon!=null){
            var logo=new Image{Source=artwork.Icon,Width=size,Height=size,Stretch=Stretch.Uniform};
            RenderOptions.SetBitmapScalingMode(logo,BitmapScalingMode.HighQuality);
            return logo;
        }
        if(!print&&artwork.Cover!=null)
            return new Border{Width=size,Height=size,CornerRadius=new CornerRadius(8),
                Background=Paint("#B0121515"),Child=new Image{Source=artwork.Cover,Stretch=Stretch.Uniform,Margin=new Thickness(2)}};
        var initial=T(artwork.Initial,size*.61,White,true);
        initial.HorizontalAlignment=HorizontalAlignment.Center;initial.TextWrapping=TextWrapping.NoWrap;
        return new Border{Width=size,Height=size,CornerRadius=new CornerRadius(print?0:8),
            Background=Paint(print?"Transparent":"#50232323"),Child=initial};
    }
    static Border HomeCanvas(HomeArt artwork,double height,bool hero){
        byte Dark(byte v)=>(byte)(24+v*.28);
        var tone=Color.FromRgb(Dark(artwork.Tone.R),Dark(artwork.Tone.G),Dark(artwork.Tone.B));
        var art=new Grid{ClipToBounds=true,IsHitTestVisible=false};
        if(artwork.Cover!=null){
            var poster=new ImageBrush(artwork.Cover){Stretch=Stretch.UniformToFill,Opacity=hero?.55:.35};
            art.Children.Add(new Border{CornerRadius=new CornerRadius(12),Background=poster});
            art.Children.Add(new Border{CornerRadius=new CornerRadius(12),Background=new LinearGradientBrush(
                Color.FromArgb(230,tone.R,tone.G,tone.B),Color.FromArgb(hero?(byte)65:(byte)110,tone.R,tone.G,tone.B),0)});
        }
        else {
            var print=HomeMark(artwork,hero?210:128,true);
            print.Opacity=hero?.22:.18;
            print.HorizontalAlignment=HorizontalAlignment.Right;print.VerticalAlignment=VerticalAlignment.Center;
            print.Margin=new Thickness(0,0,hero?86:8,0);
            art.Children.Add(print);
        }
        return new Border{Height=height,CornerRadius=new CornerRadius(12),Background=new SolidColorBrush(tone),Child=art};
    }
    Button HomeStar(Game game){
        bool starred=game.Star;
        var star=Btn("",()=>{
            db.Toggle(game.Id);
            // Shelves update together while keeping the current game in view.
            preferredHomeGame=game.Id;
            ShowPage(5);
        },"#CF111616");
        star.Width=34;star.Height=34;star.Padding=new Thickness(0);
        star.Content=Mark("star",starred?Mint:White,17,starred);
        star.ToolTip=starred?"Убрать из избранного":"В избранное";
        System.Windows.Automation.AutomationProperties.SetName(star,(string)star.ToolTip+" · "+game.Title);
        return star;
    }
    long? preferredHomeGame;
    void Home(){
        var games=db.Games();
        var recent=games.Where(g=>g.Last>0).OrderByDescending(g=>g.Last).Take(5).ToArray();
        var slides=recent.Length>0?recent:games.Take(5).ToArray();
        body.Children.Add(Split(T("Главная",26,White,true),ActionButton("add","Добавить игру",AddGame,Mint,Ink)));
        body.Children.Add(Gap(16));
        var total=Digits(0,22,Mint);var achievements=T("",22,White,true);
        var medals=new MedalDisplay(this,true);

        void AddOverview()=>Metrics(("Игр",T(games.Count.ToString(),22,White,true)),("Общее время",total),
            ("Достижения",Stack(achievements,Gap(4),medals.Grid)));
        if(games.Count==0){
            body.Children.Add(Box(Stack(Mark("pad",Mint,64),Gap(16),T("Соберите свою библиотеку",24,White,true),Gap(8),
                T("Перетащите сюда ярлыки с рабочего стола или выберите установленные игры из Steam.",15,Quiet),Gap(20),
                Btn("Выбрать игры Steam",ImportSteam))));
            body.Children.Add(Gap(12));AddOverview();
            achievements.Text=medals.Refresh();
            return;
        }
        var hero=new Grid{Height=212};
        var pane=new Grid();hero.Children.Add(pane);
        var active=Btn("",()=>sessionHeading?.BringIntoView(),"#E6121917",sessions.Count>0?Mint:Quiet);
        active.Content="Сейчас запущено: "+sessions.Count;
        active.ToolTip=sessions.Count==0?"Нет активных сеансов":"Показать активные сеансы, включая ожидание Steam";
        active.Focusable=sessions.Count>0;
        active.HorizontalAlignment=HorizontalAlignment.Right;active.VerticalAlignment=VerticalAlignment.Top;
        active.Margin=new Thickness(0,14,14,0);hero.Children.Add(active);
        var artwork=new System.Collections.Generic.Dictionary<long,HomeArt>();
        HomeArt ArtFor(Game game){
            if(!artwork.TryGetValue(game.Id,out var result))artwork[game.Id]=result=ReadHomeArt(game);
            return result;
        }
        int selected=0;
        TextBlock time=Digits(0);
        long CurrentSeconds(Game g)=>sessions.TryGetValue(g.Id,out var s)?s.Game.Seconds+s.SavedMs/1000:g.Seconds;
        void Slide(int index){
            selected=(index+slides.Length)%slides.Length;
            var game=slides[selected];
            pane.Children.Clear();
            var media=ArtFor(game);
            var art=HomeCanvas(media,212,true);pane.Children.Add(art);
            var live=sessions.TryGetValue(game.Id,out var current);
            time=Digits(CurrentSeconds(game),16,White);
            var action=live?Btn("В библиотеку",()=>ShowPage(0),Raised,White):ActionButton("play",game.Last>0?"Продолжить":"Играть",()=>Play(game),Mint,Ink,true);
            var title=Line(game.Title,29,White,true);
            var name=new DockPanel();
            var icon=new Border{Child=HomeMark(media,52),Margin=new Thickness(0,0,14,0)};
            name.Children.Add(icon);
            name.Children.Add(Stack(Line(live?(current!.Waiting?"Запуск Steam":"В игре"):game.Category,13,live?Mint:White,true),Gap(2),title));
            var details=Stack(name,Gap(8),Row(T("Всего  ",14,White),time),Gap(12),
                Row(action,Gap(8),Btn("Подробнее об игре",()=>GameDetails(game),"#D2192221")));
            details.VerticalAlignment=VerticalAlignment.Center;details.Margin=new Thickness(24,0,130,0);
            pane.Children.Add(details);
            var star=HomeStar(game);
            star.HorizontalAlignment=HorizontalAlignment.Right;star.VerticalAlignment=VerticalAlignment.Bottom;
            star.Margin=new Thickness(0,0,14,14);pane.Children.Add(star);
            if(slides.Length>1){
                var controls=Row(ActionButton("previous","",()=>Slide(selected-1),"#CC111616"),Gap(8),
                    ActionButton("next","",()=>Slide(selected+1),"#CC111616"));
                controls.VerticalAlignment=VerticalAlignment.Center;controls.HorizontalAlignment=HorizontalAlignment.Right;
                controls.Margin=new Thickness(14);pane.Children.Add(controls);
                var dots=Row();
                for(int i=0;i<slides.Length;i++){
                    int target=i;
                    var dot=Btn("",()=>Slide(target),"Transparent");
                    dot.Width=28;dot.Height=28;dot.Padding=new Thickness(0);
                    dot.Content=new Border{Background=Paint(i==selected?Mint:"#B4FFFFFF"),Width=i==selected?20:7,Height=7,CornerRadius=new CornerRadius(4)};
                    dot.ToolTip=slides[i].Title;
                    System.Windows.Automation.AutomationProperties.SetName(dot,$"Игра {i+1} из {slides.Length}: {slides[i].Title}");
                    dots.Children.Add(dot);
                }
                dots.VerticalAlignment=VerticalAlignment.Bottom;dots.HorizontalAlignment=HorizontalAlignment.Center;
                dots.Margin=new Thickness(2);pane.Children.Add(dots);
            }
            if(IsVisible&&SystemParameters.ClientAreaAnimation)art.BeginAnimation(OpacityProperty,Motion(.4,1,280));
        }
        Slide(Math.Max(0,Array.FindIndex(slides,g=>g.Id==preferredHomeGame)));
        preferredHomeGame=null;
        if(slides.Length>1){
            rotate=()=>{if(!hero.IsMouseOver&&!hero.IsKeyboardFocusWithin)Slide(selected+1);};
            carousel.Start();
        }
        body.Children.Add(hero);body.Children.Add(Gap(12));
        AddOverview();
        refreshStats=()=>{
            long seconds=games.Sum(CurrentSeconds);
            total.Text=Clock(seconds);time.Text=Clock(CurrentSeconds(slides[selected]));
            achievements.Text=medals.Refresh();
        };
        void Shelf(string title,Game[] items,int section){
            if(items.Length==0)return;
            body.Children.Add(Split(T(title,19,White,true),Btn("Показать все",()=>ShowPage(section),Ink,Mint)));
            var grid=new UniformGrid{Columns=3,Margin=new Thickness(-6,4,-6,16)};
            foreach(var game in items.Take(3)){
                var tile=new Grid{Height=122,Margin=new Thickness(6,0,6,0)};
                var media=ArtFor(game);
                tile.Children.Add(HomeCanvas(media,122,false));
                var button=Btn(game.Title,()=>GameDetails(game),"Transparent");
                button.Height=122;button.Padding=new Thickness(0);
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                var lockup=new DockPanel{Margin=new Thickness(12,29,9,0)};
                lockup.Children.Add(new Border{Child=HomeMark(media,34),Margin=new Thickness(0,0,9,0)});
                lockup.Children.Add(Stack(Line(game.Title,16,White,true),Gap(2),Line("Подробнее об игре",12,White)));
                button.Content=lockup;button.ToolTip="Подробнее об игре · "+game.Title;
                System.Windows.Automation.AutomationProperties.SetName(button,(string)button.ToolTip);
                tile.Children.Add(button);
                var star=HomeStar(game);
                star.HorizontalAlignment=HorizontalAlignment.Right;star.VerticalAlignment=VerticalAlignment.Top;
                star.Margin=new Thickness(0,8,8,0);tile.Children.Add(star);
                grid.Children.Add(tile);
            }
            body.Children.Add(grid);
        }
        Shelf(recent.Length==0?"Библиотека":"Недавно запущенные",slides,0);
        Shelf("Избранное",games.Where(g=>g.Star).ToArray(),1);
    }
}
