using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

partial class Hub
{
    static BitmapImage Decode(byte[] data,int width=560){
        using var stream=new MemoryStream(data);
        var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;
        var source=BitmapFrame.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
        if(source.PixelHeight>source.PixelWidth)b.DecodePixelHeight=Math.Min(source.PixelHeight,width);
        else b.DecodePixelWidth=Math.Min(source.PixelWidth,width);
        stream.Position=0;b.StreamSource=stream;b.EndInit();b.Freeze();return b;
    }
    static BitmapSource? PictureOrDefault(byte[]? bytes,int width){
        if(bytes==null)return null;
        try{return Decode(bytes,width);}
        catch(Exception e)when(e is IOException or NotSupportedException or ArgumentException or FormatException or System.Runtime.InteropServices.COMException){return null;}
    }
    string query="";
    int sort=2, libraryPage;
    void Library(){
        var library=db.Games();
        bool compact=db.Preference("compact."+db.User,"0")=="1";
        var metadata=library.ToDictionary(g=>g.Id,g=>db.Info(g.Id));
        var installed=library.Any(g=>Steam.Id(g.Path)>0)?Steam.Scan(Steam.Root).Select(e=>e.Id).ToHashSet():new System.Collections.Generic.HashSet<uint>();
        var shelves=db.Shelves();
        if(!shelves.Any(s=>s.id==selectedShelf))selectedShelf=0;
        var members=db.Members(selectedShelf);
        var list=library.Where(g=>(page==0||g.Star)&&(selectedShelf==0||members.Contains(g.Id)));
        var games=list.ToList();
        var search=Input(query);search.ToolTip="Поиск по названию или категории";
        search.Padding=new Thickness(28,0,4,0);search.Height=36;
        var field=new Grid{MaxWidth=320,Margin=new Thickness(16,0,8,0)};
        var hint=T("Поиск игр",13,Quiet);hint.Margin=new Thickness(36,0,0,0);hint.IsHitTestVisible=false;
        var lens=Mark("search",Quiet);lens.Margin=new Thickness(12,0,0,0);lens.HorizontalAlignment=HorizontalAlignment.Left;lens.IsHitTestVisible=false;
        field.Children.Add(search);field.Children.Add(lens);field.Children.Add(hint);
        hint.Visibility=query.Length>0?Visibility.Hidden:Visibility.Visible;
        if(games.Count==0)field.Visibility=Visibility.Collapsed;
        var header=Row(T(page==0?"Библиотека":"Избранное",28,White,true),Gap(12),T(games.Count.ToString(),16,Quiet));
        var heading=new DockPanel();
        heading.Children.Add(header);
        var actions=Row(Btn("Steam",ImportSteam),Gap(8),ActionButton("add","Добавить игру",AddGame,Mint,Ink));
        DockPanel.SetDock(actions,Dock.Right);heading.Children.Add(actions);
        heading.Children.Add(field);body.Children.Add(heading);
        body.Children.Add(Gap(12));
        if(page==0){
            void Select(long id){selectedShelf=id;query="";libraryPage=0;ShowPage(0);}
            var tabs=new WrapPanel();
            void Tab(string title,long id){
                var button=Btn(title,()=>Select(id),selectedShelf==id?Raised:Ink,selectedShelf==id?Mint:Quiet);
                button.Margin=new Thickness(0,0,8,0);button.MaxWidth=208;button.Content=Line(title,14,selectedShelf==id?Mint:Quiet,true);tabs.Children.Add(button);
            }
            Tab("Все игры",0);
            foreach(var s in shelves)Tab(s.name,s.id);
            tabs.Children.Add(ActionButton("add","Коллекция",()=>EditShelf(0),Ink,Quiet));

            var auto=ActionButton("search","Автопоиск",DiscoverGames,Ink,Quiet);
            var trash=ActionButton("delete","Корзина  "+db.Games(true).Count,Recycle,Ink,Quiet);
            body.Children.Add(Split(tabs,Row(auto,Gap(4),trash)));
            body.Children.Add(new Border{Background=Paint(Raised),Height=1,Margin=new Thickness(0,12,0,12)});
            if(selectedShelf!=0){
                ShelfBanner();
                body.Children.Add(Row(Btn("Выбрать игры",()=>EditShelf(selectedShelf)),Gap(8),Btn("Удалить коллекцию",()=>{
                    if(Prompt("Удалить коллекцию?","Игры останутся в библиотеке.","Удалить")){db.DropShelf(selectedShelf);Select(0);}
                },Ink,Quiet)));body.Children.Add(Gap(12));
                if(games.Count==0){body.Children.Add(T("Выберите игры для этой коллекции",15,Quiet));return;}
            }
        }
        if(games.Count==0){
            var empty=Stack(T(page==0?"Первая игра":"Здесь появятся любимые игры",22,"#FFFFFF",true),Gap(),
                T(page==0?"Выберите «Steam» для импорта или «Добавить игру» для выбора EXE, LNK или URL.":"Нажмите звезду на обложке игры.",15,Quiet));
            var backdrop=new Border{Background=new ImageBrush(Art.Landscape(0,true)){Stretch=Stretch.UniformToFill},CornerRadius=new CornerRadius(12),Height=200};
            if(page==0){empty.Children.Add(Gap(16));empty.Children.Add(Row(Btn("Выбрать файл",AddGame,Mint,Ink),Gap(8),Btn("Импорт из Steam",ImportSteam)));}
            empty.VerticalAlignment=VerticalAlignment.Center;
            backdrop.Child=Box(empty,"#CB0E1917",28);
            body.Children.Add(backdrop);return;
        }
        string genre="",categoryFilter="",platform="";
        var filters=new Grid();
        foreach(var weight in new[]{1d,1.14,1.12,1.36})
            filters.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(weight,GridUnitType.Star)});
        var sizeButton=Btn("",()=>{},Raised);
        sizeButton.Width=36;sizeButton.Padding=new Thickness(0);
        body.Children.Add(Split(filters,sizeButton));
        body.Children.Add(Gap());
        var wrap=new WrapPanel{Margin=new Thickness(0,0,-16,-16)};body.Children.Add(wrap);
        const int pageSize=12;
        var pager=Row();
        pager.Margin=new Thickness(0,20,0,0);
        body.Children.Add(pager);
        void SizeCards(){
            var columns=Math.Max(2,Math.Floor(wrap.ActualWidth/(compact?232:344)));
            foreach(var card in wrap.Children.OfType<Border>())card.Width=Math.Max(compact?216:260,Math.Floor(wrap.ActualWidth/columns)-16);
        }
        void Filter(){
            query=search.Text;
            hint.Visibility=query.Length>0?Visibility.Hidden:Visibility.Visible;
            var matches=games.Where(g=>(genre==""||metadata[g.Id].genre==genre)&&(categoryFilter==""||g.Category==categoryFilter)&&(platform==""||Platform(g)==platform)).Where(g=>(g.Title+" "+g.Category).Contains(query.Trim(),StringComparison.OrdinalIgnoreCase)).ToList();
            matches=(sort switch{
                0=>matches.OrderBy(g=>g.Title,StringComparer.CurrentCultureIgnoreCase),
                1=>matches.OrderByDescending(g=>g.Seconds),
                _=>matches.OrderByDescending(g=>g.Last)
            }).ToList();
            int last=Math.Max(0,(matches.Count-1)/pageSize);
            libraryPage=Math.Min(libraryPage,last);
            wrap.Children.Clear();pager.Children.Clear();counters.Clear();
            if(matches.Count==0)wrap.Children.Add(T("Ничего не найдено",15,Quiet));
            foreach(var game in matches.Skip(libraryPage*pageSize).Take(pageSize))wrap.Children.Add(Card(game,compact,metadata[game.Id],installed));
            SizeCards();
            if(last>0){
                void Move(int by){
                    libraryPage+=by;Filter();
                    if(body.Parent is ScrollViewer scroll)scroll.ScrollToTop();
                }
                if(libraryPage>0)pager.Children.Add(Btn("Назад",()=>Move(-1)));
                pager.Children.Add(T($"    {libraryPage+1} из {last+1}    ",14,Quiet));
                if(libraryPage<last)pager.Children.Add(Btn("Дальше",()=>Move(1)));
            }
            UpdateTime();
        }
        void Filters(){
            filters.Children.Clear();
            sizeButton.Content=Mark(compact?"smallgrid":"games",White);
            sizeButton.ToolTip=compact?"Мелкие карточки":"Крупные карточки";
            System.Windows.Automation.AutomationProperties.SetName(sizeButton,(string)sizeButton.ToolTip);
            void Place(Button button){
                Grid.SetColumn(button,filters.Children.Count);
                button.Margin=new Thickness(0,0,8,0);filters.Children.Add(button);
            }
            void Add(string label,string current,System.Collections.Generic.IEnumerable<string> options,Action<string> change){
                Place(Selector(current==""?label:current,options.Where(o=>o!="").Distinct().OrderBy(o=>o).Prepend(label),choice=>{
                    change(choice==label?"":choice);libraryPage=0;Filters();Filter();
                }));
            }
            Add("Все жанры",genre,games.Select(g=>metadata[g.Id].genre),x=>genre=x);
            Add("Все платформы",platform,games.Select(Platform),x=>platform=x);
            Add("Все категории",categoryFilter,games.Select(g=>g.Category),x=>categoryFilter=x);
            string[] modes=["По названию","По времени","Последний запуск"];
            var order=Selector(modes[sort],modes,value=>{
                sort=Array.IndexOf(modes,value);libraryPage=0;Filters();Filter();
            });
            order.ToolTip="Сортировка · "+modes[sort];Place(order);
        }
        sizeButton.Click+=(_,_)=>Safe(()=>{
            compact=!compact;
            db.SetPreference("compact."+db.User,compact?"1":"0");
            Filters();Filter();
        });
        Filters();
        wrap.SizeChanged+=(_,_)=>SizeCards();
        search.TextChanged+=(_,_)=>{libraryPage=0;Filter();};Filter();
    }
    Border Card(Game g,bool compact,(string genre,int rating) info,System.Collections.Generic.HashSet<uint> installed){
        var overlay=new Grid();
        var cover=new Border{Child=overlay,Height=compact?104:148,CornerRadius=new CornerRadius(12,12,0,0),Background=Paint("#292C30")};
        var iconPath=Shortcuts.IconPath(g.Path);
        if(DiscordRoot(iconPath) is string root &&
           (Path.GetFileName(iconPath).Equals("Update.exe",StringComparison.OrdinalIgnoreCase)||!File.Exists(iconPath))){
            var main=Path.Combine(root,Path.GetFileName(root)+".exe");
            if(File.Exists(main))iconPath=main;
        }
        var steamId=Steam.Id(g.Path);
        var icon=steamId==0?IconReader.Read(iconPath,!g.HasCover?128:32):null;
        ImageSource? art=db.InMemory&&g.Path==""?Art.Poster(g.Title,g.Id):null;
        var bytes=(g.HasCover?db.Cover(g.Id):null)??Steam.Cover(steamId);
        if(bytes!=null){
            try{art=Decode(bytes);}
            catch(Exception e)when(e is IOException or NotSupportedException or ArgumentException or FormatException){}
        }
        if(art==null)AppBanner(cover,overlay,icon,g.Title);
        else cover.Background=new ImageBrush(art){Stretch=Stretch.UniformToFill};
        var star=ActionButton("star","",()=>{db.Toggle(g.Id);ShowPage(page);},"#DC121416",g.Star?Mint:White,g.Star);
        star.ToolTip=g.Star?"Убрать из избранного":"В избранное";
        star.HorizontalAlignment=HorizontalAlignment.Right;star.VerticalAlignment=VerticalAlignment.Top;
        star.Margin=new Thickness(12);overlay.Children.Add(star);
        overlay.Children.Insert(0,new Border{CornerRadius=cover.CornerRadius,IsHitTestVisible=false,
            Background=new LinearGradientBrush(Color.FromArgb(78,5,12,10),Colors.Transparent,90)});
        bool live=sessions.TryGetValue(g.Id,out var session);
        var elapsed=live?Digits(0,15,Mint):null;
        if(live){
            var tag=Box(session!.Waiting?T("Запуск Steam",13,Mint,true):Row(Mark("play",Mint,14,true),Gap(8),elapsed!),"#EE121416",8);tag.CornerRadius=new CornerRadius(8);
            tag.HorizontalAlignment=HorizontalAlignment.Left;tag.VerticalAlignment=VerticalAlignment.Top;tag.Margin=new Thickness(12);
            overlay.Children.Add(tag);
        }
        var remove=ActionButton("delete","",()=>{
            if(live)throw new Exception("Завершите сеанс этой игры перед удалением.");
            db.Trash(g.Id);ShowPage(page);Toast("Карточка перемещена в корзину");
        },Panel,Quiet);remove.ToolTip="В корзину";
        var play=ActionButton(live?"stop":"play",live?(session!.Waiting?"Отменить":"Завершить"):"Играть",()=>Play(g),Raised,live?Mint:White,true);
        if(live&&!session!.Waiting)play.ToolTip="Закрыть приложение сразу, без сохранения";
        var edit=ActionButton("edit","",()=>{if(live)throw new Exception("Завершите сеанс этой игры перед изменением карточки.");EditGame(g);},Panel,Quiet);
        edit.ToolTip="Изменить карточку";
        var time=Digits(g.Seconds,16,live?Mint:White);
        if(live)counters[g.Id]=total=>{time.Text=Clock(total);elapsed!.Text=Clock(session!.SavedMs/1000);};
        var name=T(g.Title,18,White,true);name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;name.ToolTip=g.Title;
        var missing=steamId!=0?!installed.Contains(steamId):g.Path!=""&&!Shortcuts.Web(g.Path)&&(!File.Exists(g.Path)||!File.Exists(iconPath));
        var category=T(missing?(steamId!=0?"Проверьте Steam":"Файл не найден"):(info.rating>0?"★ "+info.rating+"   ":"")+(info.genre==""?g.Category:info.genre),13,missing?"#FFB08E":Quiet);
        if(missing)category.ToolTip="Проверьте установку или выберите новый путь через «Изменить карточку»";category.TextWrapping=TextWrapping.NoWrap;category.TextTrimming=TextTrimming.CharacterEllipsis;
        var header=new DockPanel();
        if(!compact&&icon!=null && art!=null)
            header.Children.Add(new Image{Source=icon,Width=32,Height=32,Margin=new Thickness(0,0,12,0)});
        header.Children.Add(Split(Stack(name,category),Row(Gap(8),Stack(T("Всего",12,Quiet),Gap(4),time))));
        cover.Cursor=System.Windows.Input.Cursors.Hand;
        cover.ToolTip="Подробнее об игре";
        cover.MouseLeftButtonUp+=(_,e)=>{if(!star.IsMouseOver)Safe(()=>GameDetails(g));};
        var details=Stack(header,Gap(12),Split(play,Row(Gap(8),edit,remove)));
        var b=Box(Stack(cover,Box(details,Panel,16)),Panel,0);b.Width=292;b.Margin=new Thickness(0,0,16,16);
        CardMenu(b,g,play,star,edit,remove);
        var zoom=new ScaleTransform();
        b.RenderTransformOrigin=new Point(.5,.5);b.RenderTransform=zoom;
        void Scale(double to){
            if(!SystemParameters.ClientAreaAnimation)return;
            double from=zoom.ScaleX;
            zoom.ScaleX=zoom.ScaleY=to;
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty,Motion(from,to,150));
            zoom.BeginAnimation(ScaleTransform.ScaleYProperty,Motion(from,to,150));
        }
        b.MouseEnter+=(_,_)=>Scale(1.015);b.MouseLeave+=(_,_)=>Scale(1);
        return b;
    }
    static string StorePath(DesktopItem item){
            var resolved=Shortcuts.Resolve(item.File);
            return item.Kind=="LNK"&&Steam.Id(resolved.Path)==0?item.File:resolved.Path;
        }
    void AddGame()=>EditGame(null);
    void EditGame(Game? game){
        var picked=game==null?PickGame(this):null;
        if(game==null&&picked==null)return;
        string path=game?.Path??StorePath(picked!);
        var title=Input(game?.Title??picked!.Title);
        var category=Input(game?.Category??(Steam.Id(path)>0?"Steam":"Без категории"));
        byte[]? cover=game?.HasCover==true?db.Cover(game.Id):null;
        var filePath=Line(path,13,Quiet);
        var win=new Window{Owner=this,Width=450,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Title=game==null?"Добавить игру":"Изменить карточку",Background=Paint(Ink),ResizeMode=ResizeMode.NoResize};
        string AutoCover()=>Shortcuts.Web(path)?"Откроется в браузере без учёта времени":Steam.Id(path)>0?"Обложка Steam":"Баннер из значка и названия приложения";
        var note=T(cover==null?AutoCover():"Своя обложка",13,Quiet);
        var form=Stack(T("Название"),Gap(8),title,Gap(),T("Категория"),Gap(8),category,Gap(),
            Btn("Выбрать обложку",()=>{
                var file=new OpenFileDialog{Filter="Изображение|*.png;*.jpg;*.jpeg"};
                if(file.ShowDialog(win)!=true)return;
                if(new FileInfo(file.FileName).Length>8000000)throw new Exception("Выберите изображение до 8 МБ.");
                var data=File.ReadAllBytes(file.FileName);Decode(data);cover=data;note.Text=file.SafeFileName;
            }),Gap(8),note,Gap(8),Btn("Сбросить обложку",()=>{cover=null;note.Text=AutoCover();},Ink,Quiet),
            Gap(),filePath,Gap(8),Btn("Выбрать другой файл или ярлык",()=>{
                var item=PickGame(win);
                if(item==null)return;
                filePath.Text=path=StorePath(item);filePath.ToolTip=path;
                if(cover==null)note.Text=AutoCover();
            }),Gap(),
            Btn(game==null?"Добавить":"Сохранить",()=>{
                string cat=string.IsNullOrWhiteSpace(category.Text)?"Без категории":category.Text;
                if(db.Games().Any(x=>x.Id!=game?.Id&&x.Path.Equals(path,Shortcuts.Web(path)?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase)))
                    throw new Exception("Этот файл или ярлык уже есть в библиотеке.");
                if(game==null)db.Add(title.Text,path,cat,cover);
                else db.Edit(game.Id,title.Text,path,cat,cover);
                if(game==null)selectedShelf=0;
                win.Close();query="";libraryPage=0;ShowPage(game==null?0:page);
            },Mint,Ink));
        form.Margin=new Thickness(24);win.Content=form;win.ShowDialog();
    }
}
