using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;

partial class Hub
{
    static StackPanel Choices(string[] names,int selected,Action<int> change){
        var row=Row();
        for(int i=0;i<names.Length;i++){
            int n=i;
            row.Children.Add(Btn(names[i],()=>change(n),i==selected?Raised:Ink,i==selected?Mint:Quiet));
            row.Children.Add(Gap(8));
        }
        return row;
    }
    void Metrics(params (string label,UIElement value)[] items){
        var grid=new UniformGrid{Rows=1,Margin=new Thickness(-6,0,-6,16)};
        foreach(var item in items){
            var cell=Box(Stack(T(item.label,13,Quiet),Gap(8),item.value),Panel,16);
            cell.Margin=new Thickness(6,0,6,0);grid.Children.Add(cell);
        }
        body.Children.Add(grid);
    }
    void ClearHistory(){
        if(!Prompt("Очистить историю?", "Завершённые сеансы этого профиля исчезнут из истории и недавних запусков. Данные для статистики и активные таймеры сохранятся.","Очистить"))return;
        db.ClearHistory(sessions.Values.Select(s=>s.Visit));
        ShowPage(6);
    }
    void History(long before=long.MaxValue){
        var visits=db.Visits(limit:31,before:before,history:true);
        var list=Stack();
        body.Children.Add(list);
        if(visits.Count==0)list.Children.Add(T("Здесь появятся запуски игр и длительность каждого сеанса.",15,Quiet));
        foreach(var v in visits.Take(30)){
            var time=Digits(v.Millis/1000,16,Quiet);
            bool live=sessions.TryGetValue(v.GameId,out var session)&&session.Visit==v.Id;
            if(live){
                time.Foreground=Paint(Mint);
                counters[v.GameId]=_=>time.Text=Clock(session!.SavedMs/1000);
            }
            list.Children.Add(Box(Split(Stack(Line(v.Title,16,White,true),Gap(4),
                T(v.Start.LocalDateTime.ToString("dd.MM.yyyy   HH:mm:ss")+(live?"   ·   Идёт сеанс":""),13,live?Mint:Quiet)),time),Panel,14));
            list.Children.Add(Gap(8));
        }
        if(before!=long.MaxValue)list.Children.Add(Btn("К последним запускам",()=>ShowPage(6)));
        if(visits.Count>30)list.Children.Add(Btn("Более ранние запуски",()=>{
            body.Children.Remove(list);counters.Clear();History(visits[29].Id);
            if(body.Parent is ScrollViewer scroll)scroll.ScrollToTop();
        }));
    }
    int period;
    // Intersect each session with local calendar days, including midnight and DST.
    static long Overlap(long start,long duration,long left,long right)=>
        Math.Max(0,Math.Min(start+duration,right)-Math.Max(start,left));
    void Stats(){
        var games=db.Games();
        int days=period==0?7:30;
        var dates=Enumerable.Range(1-days,days+1).Select(i=>DateTime.Today.AddDays(i)).ToArray();
        var edges=dates.Select(d=>new DateTimeOffset(d).ToUnixTimeMilliseconds()).ToArray();
        var visits=db.Visits(edges[0]);
        var all=Digits(0,24,Mint);
        var sum=Digits(0,24,White);
        Metrics(("Общее время",all),($"За последние {days} дней",sum));
        Calendar();
        body.Children.Add(Gap(20));
        body.Children.Add(Split(T("Топ игр за период",20,White,true),Choices(["7 дней","30 дней"],period,i=>{period=i;ShowPage(2);})));
        body.Children.Add(Gap(12));
        var top=Stack();body.Children.Add(top);
        // Closed visits do not change between ticks. Recompute just the live rows.
        var fixedTotals=games.ToDictionary(g=>g.Id,g=>0L);
        var liveVisits=new System.Collections.Generic.List<Visit>();
        void Add(Visit visit,long ms,System.Collections.Generic.Dictionary<long,long> totals){
            totals[visit.GameId]+=Overlap(visit.Start.ToUnixTimeMilliseconds(),ms,edges[0],edges[^1]);
        }
        foreach(var visit in visits){
            if(sessions.TryGetValue(visit.GameId,out var live)&&live.Visit==visit.Id)liveVisits.Add(visit);
            else Add(visit,visit.Millis,fixedTotals);
        }

        var totals=new System.Collections.Generic.Dictionary<long,long>(fixedTotals);
        var rows=Enumerable.Range(0,5).Select(_=>{
            var name=Line("",15);
            var time=Digits(0,15,Mint);
            var track=new Grid{Height=8,Background=Paint(Raised)};
            track.ColumnDefinitions.Add(new ColumnDefinition());
            track.ColumnDefinitions.Add(new ColumnDefinition());
            track.Children.Add(new Border{Background=Paint(Mint),CornerRadius=new CornerRadius(4)});
            var row=Stack(Split(name,time),Gap(4),track,Gap(12));
            top.Children.Add(row);
            return (name,time,track,row);
        }).ToArray();
        var empty=T("За этот период запусков нет. Старое время без дат входит только в общий итог.",14,Quiet);
        top.Children.Add(empty);
        refreshStats=()=>{
            if(DateTime.Today!=dates[^2]){ShowPage(2);return;}

            foreach(var visit in liveVisits)totals[visit.GameId]=fixedTotals[visit.GameId];
            foreach(var visit in liveVisits){
                long ms=sessions.TryGetValue(visit.GameId,out var s)&&s.Visit==visit.Id?s.SavedMs:visit.Millis;
                Add(visit,ms,totals);
            }
            sum.Text=Clock(totals.Values.Sum()/1000);
            all.Text=Clock(games.Sum(g=>sessions.TryGetValue(g.Id,out var s)?s.Game.Seconds+s.SavedMs/1000:g.Seconds));
            double longest=Math.Max(1,totals.Values.DefaultIfEmpty().Max());
            int rank=0;
            foreach(var g in games.Where(g=>totals[g.Id]>0).OrderByDescending(g=>totals[g.Id]).Take(rows.Length)){
                var (name,time,track,row)=rows[rank++];
                name.Text=rank+"    "+g.Title;name.ToolTip=g.Title;time.Text=Clock(totals[g.Id]/1000);
                double ratio=totals[g.Id]/longest;
                track.ColumnDefinitions[0].Width=new GridLength(ratio,GridUnitType.Star);
                track.ColumnDefinitions[1].Width=new GridLength(1-ratio,GridUnitType.Star);
                row.Visibility=Visibility.Visible;
            }
            empty.Visibility=rank==0?Visibility.Visible:Visibility.Collapsed;
            for(int i=rank;i<rows.Length;i++)rows[i].row.Visibility=Visibility.Collapsed;
        };
    }
    void Manage(){
        var users=db.Accounts();
        Metrics(("Профили",T(users.Count.ToString(),22,White,true)),("Игры",T(db.GameCount().ToString(),22,White,true)),("Общее время",Digits(users.Sum(u=>u.seconds),22,Mint)));
        body.Children.Add(Split(T("Топ игроков по времени",18,White,true),Btn("Экспорт в Excel",SavePlayers)));
        int rank=0;
        foreach(var player in users.Where(u=>u.seconds>0).OrderByDescending(u=>u.seconds).Take(5)){
            body.Children.Add(Gap(8));
            body.Children.Add(Split(Line($"{++rank}    {player.name}",15),Digits(player.seconds,15,Mint)));
        }
        if(rank==0)body.Children.Add(T("Пока нет игрового времени",14,Quiet));
        body.Children.Add(Gap(24));
        body.Children.Add(Split(T("Регистрации за последние 7 дней",15,Quiet),T(db.RegisteredSince(DateTime.Today.AddDays(-6)).ToString(),19,Mint,true)));
        body.Children.Add(Gap(16));
        int roleIndex=0;
        var roles=Stack();body.Children.Add(roles);body.Children.Add(Gap(12));
        var search=Input();search.Width=220;
        body.Children.Add(Split(T("Поиск по имени",16,White,true),search));body.Children.Add(Gap());
        var list=Stack();body.Children.Add(list);
        void Filter(){
            list.Children.Clear();
            foreach(var u in users.Where(u=>roleIndex==0||u.admin==(roleIndex==2)).Where(u=>u.name.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase))){
                var until=db.Suspended(u.id);
                bool blocked=u.locked||until!=null;
                var actions=Row();
                void Change(bool role){
                    string action=role?(u.admin?"Снять права администратора":"Дать права администратора"):(blocked?"Разблокировать":"Заблокировать");
                    if(Prompt(action+"?",u.name,"Подтвердить")){db.Change(u.id,role);ShowPage(4);}
                }
                if(u.id!=db.User){
                    actions.Children.Add(Btn(u.admin?"Снять права":"Дать права админа",()=>Change(true)));
                    actions.Children.Add(Gap(8));actions.Children.Add(Btn(blocked?"Разблокировать":"Заблокировать",()=>Change(false)));
                }
                var state=until?.ToString(" · до dd.MM.yyyy HH:mm")??(u.locked?" · Блокировка":"");
                var card=Stack(Split(Stack(Line(u.name+(u.id==db.User?"  ·  Вы":""),17,White,true),
                    T((u.admin?"Администратор":"Игрок")+state+" · "+Clock(u.seconds),13,blocked?"#FFAA91":Quiet)),actions));
                card.Children.Add(Gap(8));
                card.Children.Add(T("Последний вход   "+db.LastLogin(u.id),13,Quiet));
                if(!u.admin){
                    void Suspend(int hours){
                        if(Prompt("Временно закрыть вход?",u.name+"   ·   "+hours+" ч","Закрыть вход")){
                            db.Suspend(u.id,DateTimeOffset.Now.AddHours(hours));ShowPage(4);
                        }
                    }
                    var tools=Row(Btn("Сбросить пароль",()=>ResetPlayer(u.id,u.name),Panel,Mint));
                    if(!blocked){
                        tools.Children.Add(Gap(8));tools.Children.Add(Btn("Блок на 1 ч",()=>Suspend(1)));
                        tools.Children.Add(Gap(8));tools.Children.Add(Btn("Блок на сутки",()=>Suspend(24)));
                    }
                    card.Children.Add(Gap(12));card.Children.Add(tools);
                }
                list.Children.Add(Box(card));
                list.Children.Add(Gap(12));
            }
            if(list.Children.Count==0)list.Children.Add(T("Профиль не найден",14,Quiet));
        }
        void Roles(){
            roles.Children.Clear();
            roles.Children.Add(Choices(["Все профили","Игроки","Администраторы"],roleIndex,i=>{roleIndex=i;Roles();Filter();}));
        }
        Roles();search.TextChanged+=(_,_)=>Filter();Filter();
        body.Children.Add(Gap());body.Children.Add(T("Резервные копии",18,White,true));body.Children.Add(Gap(12));
        var save=Btn("Сохранить копию",()=>{
            var f=new SaveFileDialog{Filter="База GameHub|*.sqlite",FileName=$"GameHub-{DateTime.Now:yyyyMMdd-HHmmss}.sqlite"};
            if(f.ShowDialog(this)==true){if(System.IO.File.Exists(f.FileName))throw new Exception("Выберите новое имя файла.");db.Backup(f.FileName);Prompt("Копия сохранена",f.FileName);}
        },Mint,Ink);
        body.Children.Add(Row(save,Gap(12),Btn("Восстановить из файла",()=>{
            if(running)throw new Exception("Для восстановления остановите все сеансы в боковом меню.");
            var f=new OpenFileDialog{Filter="База GameHub|*.sqlite"};
            if(f.ShowDialog(this)!=true||!Prompt("Восстановить данные?",f.SafeFileName+" заменит все профили и игры. Используйте только свою копию. Текущая база сохранится рядом с библиотекой. Понадобится пароль из копии.","Восстановить"))return;
            var prior=db.Restore(f.FileName);query="";LoadSettings();Auth(false);Prompt("Библиотека восстановлена","Войдите с данными из копии. Предыдущая база сохранена в файле "+prior);
        })));
        body.Children.Add(Gap(20));body.Children.Add(T("Журнал действий",19,White,true));body.Children.Add(Gap(12));
        var journalQuery=Input();journalQuery.ToolTip="Имя, действие или дата";
        var entries=Stack();
        body.Children.Add(Split(T("Поиск по журналу",14,Quiet),journalQuery));body.Children.Add(Gap(12));body.Children.Add(entries);
        var journal=db.Journal();
        void SearchJournal(){
            entries.Children.Clear();
            for(int i=0;i<journal.Count;i++){
                var entry=journal[i];int count=1;
                if(entry.action=="Автоматический вход"){
                    while(i+1<journal.Count&&journal[i+1].actor==entry.actor&&journal[i+1].action==entry.action&&journal[i+1].date[..10]==entry.date[..10]){
                        count++;i++;
                    }
                }
                string title=entry.actor+"   ·   "+entry.action+(entry.target==""?"":"   ·   "+entry.target)+(count>1?"   × "+count:"");
                if(!(title+" "+entry.date).Contains(journalQuery.Text.Trim(),StringComparison.OrdinalIgnoreCase))continue;
                entries.Children.Add(Split(Line(title),T(entry.date,13,Quiet)));entries.Children.Add(Gap(8));
            }
            if(entries.Children.Count==0)entries.Children.Add(T("Записей нет",14,Quiet));
        }
        journalQuery.TextChanged+=(_,_)=>SearchJournal();SearchJournal();
    }
}
