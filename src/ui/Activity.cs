using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

partial class Hub
{
    static Dictionary<DateTime,long> DayTotals(IEnumerable<Visit> visits){
        var totals=new Dictionary<DateTime,long>();
        foreach(var v in visits){
            long start=v.Start.ToUnixTimeMilliseconds(),end=start+v.Millis;
            for(var day=v.Start.LocalDateTime.Date;start<end;day=day.AddDays(1)){
                var next=new DateTimeOffset(day.AddDays(1)).ToUnixTimeMilliseconds();
                if(next<=start)break;
                totals[day]=totals.GetValueOrDefault(day)+Math.Min(next,end)-start;
                start=next;
            }
        }
        return totals;
    }
    static int Streak(Dictionary<DateTime,long> days,DateTime today){
        var last=days.ContainsKey(today)?today:today.AddDays(-1);
        int n=0;
        while(days.ContainsKey(last.AddDays(-n)))n++;
        return n;
    }
    Dictionary<DateTime,long> activity=new();
    DateTime activityDate;
    int streak;
    Action? refreshCalendar;
    void Calendar(){
        var today=DateTime.Today;
        var monday=today.AddDays(-((int)today.DayOfWeek+6)%7);
        var start=monday.AddDays(-25*7);
        var grid=new UniformGrid{Columns=27};
        string[] labels=["Пн","Вт","Ср","Чт","Пт","Сб","Вс"];
        string[] shades=[Raised,"#245541","#31815A","#47B47A","#70E8A6"];
        var culture=System.Globalization.CultureInfo.GetCultureInfo("ru-RU");
        grid.Children.Add(Gap(4));
        for(int w=0;w<26;w++){
            var date=start.AddDays(w*7);
            grid.Children.Add(T(date.Day<=7?date.ToString("MMM",culture).TrimEnd('.'):"",11,Quiet));
        }
        Border Tile(int index)=>new(){Background=Paint(shades[index]),CornerRadius=new CornerRadius(3),Margin=new Thickness(2),Height=16};
        var selected=T("Наведите на день, чтобы увидеть время",13,Quiet);
        var count=T("",14,Mint,true);
        var tiles=new Dictionary<DateTime,Border>();
        for(int d=0;d<7;d++){
            grid.Children.Add(T(d%2==0?labels[d]:"",12,Quiet));
            for(int w=0;w<26;w++){
                var date=start.AddDays(w*7+d);
                var tile=Tile(0);grid.Children.Add(tile);
                if(date>today){tile.Visibility=Visibility.Hidden;continue;}
                if(date==today){tile.BorderBrush=Paint(White);tile.BorderThickness=new Thickness(1);}
                tiles[date]=tile;
                tile.MouseEnter+=(_,_)=>selected.Text=(string)tile.ToolTip;
                tile.GotKeyboardFocus+=(_,_)=>selected.Text=(string)tile.ToolTip;
                tile.Focusable=true;
            }
        }
        void Draw(DateTime date){
            var tile=tiles[date];
            long ms=activity.GetValueOrDefault(date);
            tile.Background=Paint(shades[ms switch{0=>0,<1800000=>1,<3600000=>2,<10800000=>3,_=>4}]);
            var caption=date.ToString("dd MMMM yyyy",culture)+"   ·   "+(ms==0?"Нет сеансов":Clock(ms/1000));
            tile.ToolTip=caption;
            if(tile.IsMouseOver||tile.IsKeyboardFocused)selected.Text=caption;
            System.Windows.Automation.AutomationProperties.SetName(tile,caption);
        }
        foreach(var day in tiles.Keys)Draw(day);
        refreshCalendar=()=>{
            Draw(today);
            count.Text=$"Активных дней за 26 недель   {tiles.Keys.Count(activity.ContainsKey)}";
        };
        var legend=Row(T("0",12,Quiet));
        for(int i=0;i<5;i++){var tile=Tile(i);tile.Width=16;legend.Children.Add(tile);}
        legend.Children.Add(T("3 ч и больше",12,Quiet));
        body.Children.Add(Gap(16));
        body.Children.Add(Box(Stack(Split(T("Календарь активности",18,White,true),count),Gap(12),grid,Gap(12),Split(selected,legend))));
    }
}
