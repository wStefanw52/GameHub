using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class Hub
{
    long selectedShelf,detailId;
    int gameOrigin;
    void EditShelf(long id){
        var create=id==0;
        var title=Input();title.MaxLength=40;
        var games=db.Games().OrderBy(g=>g.Title).ToArray();
        var members=db.Members(id);
        var window=Dialog(create?"Новая коллекция":"Выбрать игры",create?"Название":db.Shelves().First(s=>s.id==id).name,"Сохранить");
        var panel=(StackPanel)((Border)window.Content).Child;
        var list=Stack();
        foreach(var g in games){
            Button b=null!;
            void Draw(){
                var added=members.Contains(g.Id);
                b.Content=Line((added?"✓    ":"+    ")+g.Title,14,added?Mint:White);
            }
            b=Btn("",()=>{if(!members.Remove(g.Id))members.Add(g.Id);Draw();},Panel);
            b.HorizontalContentAlignment=HorizontalAlignment.Left;Draw();list.Children.Add(b);
        }
        var editor=Stack();
        if(create){editor.Children.Add(title);editor.Children.Add(Gap(12));}
        editor.Children.Add(new ScrollViewer{Content=list,MaxHeight=260,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        panel.Children.Insert(panel.Children.Count-1,editor);
        if(window.ShowDialog()!=true)return;
        if(create)id=db.CreateShelf(title.Text);
        var before=db.Members(id);
        foreach(var game in games)if(before.Contains(game.Id)!=members.Contains(game.Id))db.Assign(id,game.Id,members.Contains(game.Id));
        selectedShelf=id;libraryPage=0;query="";ShowPage(0);
    }

    void GameDetails(Game item){
        if(page!=10)gameOrigin=page;
        detailId=item.Id;ShowPage(10);
    }
    void GamePage(){
        var game=db.Games().FirstOrDefault(g=>g.Id==detailId);
        if(game==null){body.Children.Add(T("Игра удалена из библиотеки"));return;}
        body.Children.Add(Poster(game,208));body.Children.Add(Gap(16));
        var buttons=Row(Btn("Изменить",()=>EditGame(game)));
        if(!sessions.ContainsKey(game.Id)){
            buttons.Children.Add(Gap(8));buttons.Children.Add(Btn("Играть",()=>Play(game),Mint,Ink));
        }else buttons.Children.Add(T("    Сеанс активен",14,Mint));
        body.Children.Add(Split(Stack(Line(game.Title,24,White,true),T(game.Category,14,Quiet)),buttons));
        body.Children.Add(Gap(16));
        var total=Digits(game.Seconds,20,Mint);
        Metrics(("Всего в игре",total),("Запусков",T(db.Starts(game.Id).ToString(),20,White,true)),
            ("Последний запуск",T(game.Last==0?"—":DateTimeOffset.FromUnixTimeMilliseconds(game.Last).LocalDateTime.ToString("dd.MM.yy   HH:mm"),16,White,true)));
        Score(game);
        string description=db.Description(game.Id);
        void Edit(){
            var window=Dialog("Описание игры",game.Title,"Сохранить");
            var panel=(StackPanel)((Border)window.Content).Child;
            var input=Input(description);input.MaxLength=1200;input.Height=156;input.AcceptsReturn=true;
            input.TextWrapping=TextWrapping.Wrap;input.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            panel.Children.Insert(panel.Children.Count-1,input);
            if(window.ShowDialog()==true){db.Describe(game.Id,input.Text);ShowPage(10);}
        }
        body.Children.Add(Split(T("Описание",18,White,true),Btn(description==""?"Добавить описание":"Редактировать",Edit)));
        if(description!="")body.Children.Add(Stack(Gap(8),T(description,15,Quiet)));
        body.Children.Add(Gap(12));body.Children.Add(Line(game.Path,13,Quiet));
        body.Children.Add(Gap(20));body.Children.Add(T("История запусков",18,White,true));
        var history=db.Visits(history:true).Where(v=>v.GameId==game.Id).ToArray();
        if(history.Length==0)body.Children.Add(Stack(Gap(8),T("Нет записей",14,Quiet)));
        var list=Stack();body.Children.Add(list);
        int limit=0;
        TextBlock? live=null;
        void More(){
            list.Children.Clear();limit+=20;
            foreach(var v in history.Take(limit)){
                var time=Digits(v.Millis/1000,15,Mint);
                if(sessions.TryGetValue(game.Id,out var session)&&session.Visit==v.Id)live=time;
                list.Children.Add(Gap(8));
                list.Children.Add(Box(Split(T(v.Start.LocalDateTime.ToString("dd.MM.yyyy   HH:mm:ss")),time),Panel,12));
            }
            if(limit<history.Length)list.Children.Add(Btn("Показать ещё",More));
        }
        More();
        refreshStats=()=>{
            if(!sessions.TryGetValue(game.Id,out var current))return;
            total.Text=Clock(current.Game.Seconds+current.SavedMs/1000);
            if(live!=null)live.Text=Clock(current.SavedMs/1000);
        };
    }
}
