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
    static BitmapImage Decode(byte[] data){
        using var stream=new MemoryStream(data);
        var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=680;b.StreamSource=stream;b.EndInit();b.Freeze();return b;
    }
    string query="";
    void Library(){
        var games=db.Games().Where(g=>page==0||g.Star).ToList();
        var search=Input(query);search.ToolTip="Поиск по названию или категории";
        search.Padding=new Thickness(28,0,4,0);search.Height=36;
        var field=new Grid{Width=184};
        var hint=T("Поиск игр",13,Quiet);hint.Margin=new Thickness(36,0,0,0);hint.IsHitTestVisible=false;
        var lens=Mark("search",Quiet);lens.Margin=new Thickness(12,0,0,0);lens.HorizontalAlignment=HorizontalAlignment.Left;lens.IsHitTestVisible=false;
        field.Children.Add(search);field.Children.Add(lens);field.Children.Add(hint);
        hint.Visibility=query.Length>0?Visibility.Hidden:Visibility.Visible;
        if(games.Count==0)field.Visibility=Visibility.Collapsed;
        var header=Row(T(page==0?"Библиотека":"Избранное",28,White,true),Gap(12),T(games.Count.ToString(),16,Quiet));
        body.Children.Add(Split(header,Row(field,Gap(8),Btn("Steam",ImportSteam),Gap(8),ActionButton("add","Добавить игру",AddGame,White,Ink))));
        body.Children.Add(Gap(24));
        if(games.Count==0){
            var empty=Stack(T(page==0?"Первая игра":"Здесь появятся любимые игры",22,"#FFFFFF",true),Gap(),
                T(page==0?"Выберите «Steam» для импорта или «Добавить игру» для файла .exe.":"Нажмите звезду на обложке игры.",15,Quiet));
            body.Children.Add(Box(empty));return;
        }
        var wrap=new WrapPanel{Margin=new Thickness(0,0,-16,-16)};body.Children.Add(wrap);
        var cards=games.Select(g=>(game:g,card:Card(g))).ToArray();
        void Filter(){
            query=search.Text;
            hint.Visibility=query.Length>0?Visibility.Hidden:Visibility.Visible;
            wrap.Children.Clear();
            foreach(var pair in cards)
                if((pair.game.Title+" "+pair.game.Category).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase))wrap.Children.Add(pair.card);
            if(wrap.Children.Count==0)wrap.Children.Add(T("Ничего не найдено",15,Quiet));
        }
        wrap.SizeChanged+=(_,_)=>{foreach(var pair in cards)pair.card.Width=Math.Max(260,Math.Floor(wrap.ActualWidth/Math.Max(2,Math.Floor(wrap.ActualWidth/344)))-16);};
        search.TextChanged+=(_,_)=>Filter();Filter();
    }
    Border Card(Game g){
        var overlay=new Grid();
        var cover=new Border{Child=overlay,Height=148,CornerRadius=new CornerRadius(12,12,0,0),Background=Paint("#292C30")};
        var iconPath=g.Path;
        if(DiscordRoot(g.Path) is string root &&
           (Path.GetFileName(g.Path).Equals("Update.exe",StringComparison.OrdinalIgnoreCase)||!File.Exists(g.Path))){
            var main=Path.Combine(root,Path.GetFileName(root)+".exe");
            if(File.Exists(main))iconPath=main;
        }
        var steamId=Steam.Id(g.Path);
        var icon=steamId==0?IconReader.Read(iconPath,g.Cover==null?128:32):null;
        ImageSource? art=g.Path==""?Art.Poster(g.Title,g.Id):null;
        var bytes=g.Cover??Steam.Cover(steamId);
        if(bytes!=null){
            try{art=Decode(bytes);}
            catch(Exception e)when(e is IOException or NotSupportedException or ArgumentException or FormatException){}
        }
        if(art==null)AppBanner(cover,overlay,icon,g.Title);
        else cover.Background=new ImageBrush(art){Stretch=Stretch.UniformToFill};
        var star=ActionButton("star","",()=>{db.Toggle(g.Id);ShowPage(page);},"#DC121416",White,g.Star);
        star.ToolTip=g.Star?"Убрать из избранного":"В избранное";
        star.HorizontalAlignment=HorizontalAlignment.Right;star.VerticalAlignment=VerticalAlignment.Top;
        star.Margin=new Thickness(12);overlay.Children.Add(star);
        bool live=active?.Id==g.Id;
        if(live){
            var tag=Box(T(waitingSteam?"Запуск Steam":"Запущено",13,Mint,true),"#EE121416",8);tag.CornerRadius=new CornerRadius(8);
            tag.HorizontalAlignment=HorizontalAlignment.Left;tag.VerticalAlignment=VerticalAlignment.Top;tag.Margin=new Thickness(12);
            overlay.Children.Add(tag);
        }
        var remove=ActionButton("delete","",()=>{
            if(live)throw new Exception("Сначала завершите сеанс.");
            if(MessageBox.Show("Убрать игру и её статистику из библиотеки? Файлы останутся на диске.",g.Title,MessageBoxButton.YesNo)==MessageBoxResult.Yes){db.Remove(g.Id);ShowPage(page);}
        },Panel,Quiet);remove.ToolTip="Убрать из библиотеки";
        var play=ActionButton(live?"stop":"play",live?"Остановить учёт":g.Path==""?"Демо-сеанс":"Играть",()=>Play(g),live?"#233D35":Raised,live?Mint:White,true);
        var edit=ActionButton("edit","",()=>{if(live)throw new Exception("Сначала остановите учёт.");EditGame(g);},Panel,Quiet);
        edit.ToolTip="Изменить карточку";
        var time=Digits(g.Seconds,16,live?Mint:White);
        if(live)refreshTime=total=>time.Text=Clock(total);
        var name=T(g.Title,18,White,true);name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;name.ToolTip=g.Title;
        var category=T(g.Category,13,Quiet);category.TextWrapping=TextWrapping.NoWrap;category.TextTrimming=TextTrimming.CharacterEllipsis;
        var header=new DockPanel();
        if(icon!=null && art!=null)
            header.Children.Add(new Image{Source=icon,Width=32,Height=32,Margin=new Thickness(0,0,12,0)});
        header.Children.Add(Split(Stack(name,category),Row(Gap(8),Stack(T("Всего",12,Quiet),Gap(4),time))));
        var details=Stack(header,Gap(12),Split(play,Row(Gap(8),edit,remove)));
        var b=Box(Stack(cover,Box(details,Panel,16)),Panel,0);b.Width=292;b.Margin=new Thickness(0,0,16,16);return b;
    }
    void AddGame()=>EditGame(null);
    void EditGame(Game? game){
        var exe=new OpenFileDialog{Filter="Приложение Windows|*.exe",Title="Выберите исполняемый файл игры"};
        if(game==null&&exe.ShowDialog(this)!=true)return;
        string path=game?.Path??exe.FileName;
        var title=Input(game?.Title??Path.GetFileNameWithoutExtension(path));var category=Input(game?.Category??"Без категории");
        byte[]? cover=game?.Cover;
        var filePath=T(path,13,Quiet);
        var win=new Window{Owner=this,Width=450,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Title=game==null?"Добавить игру":"Изменить карточку",Background=Paint(Ink),ResizeMode=ResizeMode.NoResize};
        string AutoCover()=>Steam.Id(path)>0?"Обложка Steam":path==""?"Демо-обложка":"Баннер из значка и названия приложения";
        var note=T(cover==null?AutoCover():"Своя обложка",13,Quiet);
        var form=Stack(T("Название"),Gap(8),title,Gap(),T("Категория"),Gap(8),category,Gap(),
            Btn("Выбрать обложку",()=>{
                var file=new OpenFileDialog{Filter="Изображение|*.png;*.jpg;*.jpeg"};
                if(file.ShowDialog(win)!=true)return;
                if(new FileInfo(file.FileName).Length>8000000)throw new Exception("Выберите изображение до 8 МБ.");
                var data=File.ReadAllBytes(file.FileName);Decode(data);cover=data;note.Text=file.SafeFileName;
            }),Gap(8),note,Gap(8),Btn("Сбросить обложку",()=>{cover=null;note.Text=AutoCover();},Ink,Quiet),
            Gap(),filePath,Gap(8),Btn("Выбрать другой .exe",()=>{if(exe.ShowDialog(win)==true){filePath.Text=path=exe.FileName;if(cover==null)note.Text=AutoCover();}}),Gap(),
            Btn(game==null?"Добавить":"Сохранить",()=>{
                string cat=string.IsNullOrWhiteSpace(category.Text)?"Без категории":category.Text;
                if(game==null)db.Add(title.Text,path,cat,cover);
                else db.Edit(game.Id,title.Text,path,cat,cover);
                win.Close();query="";ShowPage(game==null?0:page);
            },White,Ink));
        form.Margin=new Thickness(24);win.Content=form;win.ShowDialog();
    }
    void Stats(){
        var games=db.Games().OrderByDescending(g=>g.Seconds).ToList();
        var total=Digits(games.Sum(g=>g.Seconds),36);
        body.Children.Add(Stack(T("Всего в играх",14,Quiet),Gap(8),total,Gap(32)));
        var list=Stack();
        var values=games.ToDictionary(g=>g.Id,g=>g.Seconds);
        var bars=new System.Collections.Generic.Dictionary<long,Grid>();
        void Draw(){
            double max=Math.Max(1,values.Values.Max());
            foreach(var pair in bars){
                double ratio=values[pair.Key]/max;
                var grid=pair.Value;
                grid.ColumnDefinitions[0].Width=new GridLength(ratio,GridUnitType.Star);
                grid.ColumnDefinitions[1].Width=new GridLength(1-ratio,GridUnitType.Star);
                ((Border)grid.Children[0]).Background=Paint((active?.Id==pair.Key||active==null&&ratio==1)?Mint:"#777E82");
            }
        }
        foreach(var g in games){
            var time=Digits(g.Seconds,16,g.Id==active?.Id?Mint:Quiet);
            if(list.Children.Count>0)list.Children.Add(Gap(24));
            list.Children.Add(Split(Line(g.Title,16),time));list.Children.Add(Gap(8));
            var grid=new Grid{Height=8,Background=Paint(Raised)};
            grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.Children.Add(new Border{CornerRadius=new CornerRadius(2)});
            bars.Add(g.Id,grid);list.Children.Add(grid);
            if(g.Id==active?.Id)refreshTime=value=>{
                time.Text=Clock(value);values[g.Id]=value;total.Text=Clock(values.Values.Sum());Draw();
            };
        }
        if(games.Count==0)body.Children.Add(T("Добавьте игру, чтобы увидеть статистику",14,Quiet));
        else{Draw();body.Children.Add(Box(list,Panel,24));}
    }
    void Manage(){
        var users=db.Accounts();
        body.Children.Add(T("Все профили   ·   "+Clock(users.Sum(u=>u.seconds)),18,White,true));body.Children.Add(Gap());
        foreach(var u in users){
            var actions=Row();
            if(u.id!=db.User){
                actions.Children.Add(Btn(u.admin?"Снять права":"Дать права админа",()=>{db.Change(u.id,true);ShowPage(4);}));
                actions.Children.Add(Gap(8));actions.Children.Add(Btn(u.locked?"Разблокировать":"Заблокировать",()=>{db.Change(u.id,false);ShowPage(4);}));
            }
            body.Children.Add(Box(Split(Stack(T(u.name+(u.id==db.User?"  ·  Вы":""),17,"#FFFFFF",true),
                T((u.admin?"Администратор":"Пользователь")+(u.locked?" · Блокировка":"")+" · "+Clock(u.seconds),13,Quiet)),actions)));
            body.Children.Add(Gap());
        }
        body.Children.Add(Btn("Сохранить резервную копию",()=>{
            var f=new SaveFileDialog{Filter="База GameHub|*.sqlite",FileName=$"GameHub-{DateTime.Now:yyyyMMdd-HHmmss}.sqlite"};
            if(f.ShowDialog(this)==true){if(File.Exists(f.FileName))throw new Exception("Выберите новое имя файла.");db.Backup(f.FileName);MessageBox.Show("Копия сохранена.");}
        },White,Ink));
    }
}
