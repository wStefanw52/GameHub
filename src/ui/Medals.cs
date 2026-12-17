using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Input;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

partial class Hub
{
    sealed record Medal(string Id,string Label,string Hint,string Color,string Back,string Edge,string Symbol,string Metric,long Goal){
        public readonly Geometry Shape=Geometry.Parse(Edge);
        public readonly Geometry Icon=Geometry.Parse(Symbol);
    }

    // One set of conditions and artwork for both screens. Keep the existing thresholds.
    static readonly Medal[] Core=[
        new("launch","Первый запуск","Запустите первую игру","#78E3A4","#25473B",
            "M16 4L29 18 16 32 3 18Z","M13 13L21 18 13 23Z","starts",1),
        new("library","10 игр","Добавьте 10 игр в библиотеку","#82C5FE","#263E58",
            "M8 5H24L29 10V25L24 30H8L3 25V10Z",
            "M11 13H21Q25 13 25 22Q25 25 21 21H11Q7 25 7 22Q7 13 11 13Z M10 17H14 M12 15V19 M19.5 18H20 M22.5 16H23","games",10),
        new("hour01","1 час","Проведите в играх 1 час","#F3CF82","#4D3D25",
            "M29 18A13 13 0 1 1 3 18A13 13 0 1 1 29 18Z",
            "M23 18A7 7 0 1 1 9 18A7 7 0 1 1 23 18Z M16 13V18L19 20","time",3600),
        new("hour10","10 часов","Проведите в играх 10 часов","#F1AB88","#51362E",
            "M16 4L27 10V26L16 32 5 26V10Z","M18 10L10 19H15L14 26 22 16H17Z","time",36000),
        new("hour50","50 часов","Проведите в играх 50 часов","#CAABF5","#453556",
            "M4 6H28V17Q28 25 16 32Q4 25 4 17Z",
            "M16 10L18.6 15.3 24.5 16.2 20.2 20.2 21.3 26 16 23.2 10.7 26 11.8 20.2 7.5 16.2 13.4 15.3Z","time",180000),
        new("hour100","100 часов","Проведите в играх 100 часов","#FFE0A1","#564221",
            "M4 8L10 9 16 4 22 9 28 8 30 18 26 27 16 33 6 27 2 18Z",
            "M12 12H20V16Q20 21 16 21Q12 21 12 16Z M12 14H8Q8 19 13 19 M20 14H24Q24 19 19 19 M16 21V25 M12 25H20","time",360000)
    ];
    static Medal Extra(string metric,int goal,string title,int template,int tier){
        var shape=Core[template];
        var color=Core[new[]{0,1,4,5}[tier]];
        string emblem=metric switch{
            "starts"=>"M10 13L16 18 10 23Z M17 13L23 18 17 23Z",
            "days"=>"M9 13H23V24H9Z M9 16H23 M13 11V14 M19 11V14 M13 20H15",
            "games"=>"M10 14H13V23H10Z M16 14V23 M19 14L22 23",
            "stars"=>"M16 23L11 18Q8 12 16 15Q24 12 21 18Z",
            _=>"M11 20L16 12 21 20 M11 24L16 16 21 24"
        };
        return new(metric+goal,title,title,color.Color,color.Back,shape.Edge,emblem,metric,goal);
    }
    static readonly Medal[] MedalSet=[..Core,
        Extra("games",5,"5 игр",1,0),
        Extra("games",25,"25 игр",1,1),
        Extra("games",50,"50 игр",1,2),
        Extra("starts",5,"5 запусков",0,0),
        Extra("starts",20,"20 запусков",0,1),
        Extra("starts",100,"100 запусков",0,2),
        Extra("starts",500,"500 запусков",0,3),
        Extra("stars",3,"3 в избранном",4,0),
        Extra("stars",10,"10 в избранном",4,1),
        Extra("days",7,"7 активных дней",2,0),
        Extra("days",30,"30 активных дней",2,1),
        Extra("days",100,"100 активных дней",2,2),
        Extra("streak",3,"3 дня подряд",3,0),
        Extra("streak",7,"7 дней подряд",3,1),
        Extra("streak",30,"30 дней подряд",3,2)
    ];
    static readonly Geometry MedalTails=Geometry.Parse("M10 24H16L14 36 10 34 6 36Z M16 24H22L26 36 22 34 18 36Z");

    static FrameworkElement MedalMark(Medal medal,bool earned,bool compact){
        var bright=Paint(earned?medal.Color:"#91A09A");
        var shade=Paint(earned?medal.Back:"#282F2F");
        var rim=Paint(earned?medal.Color:"#62716B");
        var face=new Canvas{Width=32,Height=38,IsHitTestVisible=false};
        face.Children.Add(new Path{Data=MedalTails,Fill=shade,Stroke=rim,StrokeThickness=1,StrokeLineJoin=PenLineJoin.Round});
        face.Children.Add(new Path{Data=medal.Shape,Fill=shade,Stroke=rim,StrokeThickness=1.5,StrokeLineJoin=PenLineJoin.Round});
        face.Children.Add(new Path{Data=medal.Icon,Stroke=bright,StrokeThickness=1.9,StrokeLineJoin=PenLineJoin.Round,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
            Fill=medal.Id is "launch" or "hour10" or "hour50"?bright:null});
        return new Viewbox{Child=face,Height=compact?30:42,Stretch=Stretch.Uniform,
            StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    }

    sealed class MedalCell : ContentControl
    {
        protected override AutomationPeer OnCreateAutomationPeer()=>new MedalPeer(this);
        sealed class MedalPeer(FrameworkElement owner) : FrameworkElementAutomationPeer(owner)
        {
            protected override AutomationControlType GetAutomationControlTypeCore()=>AutomationControlType.Group;
            protected override string GetClassNameCore()=>nameof(MedalCell);
        }
    }

    static readonly ControlTemplate MedalSkin=(ControlTemplate)XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="ContentControl">
          <Border Name="Ring" CornerRadius="8" Padding="{TemplateBinding Padding}"
                  Background="{TemplateBinding Background}" BorderBrush="Transparent" BorderThickness="1">
            <ContentPresenter VerticalAlignment="Center" HorizontalAlignment="Stretch"/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsKeyboardFocused" Value="True">
              <Setter TargetName="Ring" Property="BorderBrush" Value="{DynamicResource MintBrush}"/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
        """);

    Dictionary<string,DateTime> awards=new();
    List<string> pins=new();
    long played,launches;
    int librarySize,stars;
    long Value(Medal m)=>m.Metric switch{
        "starts"=>launches,"games"=>librarySize,"stars"=>stars,"days"=>activity.Count,"streak"=>streak,_=>played
    };
    static string Rarity(Medal m)=>m.Color switch{
        "#FFE0A1"=>"Легендарная","#CAABF5" or "#F1AB88"=>"Эпическая","#82C5FE" or "#F3CF82"=>"Редкая",_=>"Обычная"
    };
    void PrepareAwards(){
        var games=db.Games();
        librarySize=games.Count;stars=games.Count(g=>g.Star);
        played=games.Sum(g=>g.Seconds);

        var visits=db.Visits();launches=visits.Count;
        activity=DayTotals(visits);activityDate=DateTime.Today;
        streak=Streak(activity,activityDate);
        awards=db.Awards();
        pins=db.Preference("pins."+db.User,"").Split(',').Where(awards.ContainsKey).Distinct().Take(3).ToList();
        string key="awards.init."+db.User;
        bool first=db.Preference(key,"")=="";
        Grant(first);
        if(first)db.SetPreference(key,"1");
    }
    void RecordProgress(Session session,long previous){
        if(activityDate!=DateTime.Today){PrepareAwards();return;}
        played+=session.SavedMs/1000-previous/1000;
        var extra=new Visit(session.Visit,session.Game.Id,"",session.Started.AddMilliseconds(previous),session.SavedMs-previous);
        foreach(var part in DayTotals([extra]))activity[part.Key]=activity.GetValueOrDefault(part.Key)+part.Value;
        streak=Streak(activity,activityDate);
        Grant(false);
    }
    void Grant(bool imported){
        var unlocked=MedalSet.Where(m=>!awards.ContainsKey(m.Id)&&
            (Value(m)>=m.Goal||m.Id=="launch"&&played>0)).ToArray();
        foreach(var m in unlocked){
            var when=imported?DateTimeOffset.UnixEpoch:DateTimeOffset.Now;
            db.Award(m.Id,when);awards[m.Id]=when.LocalDateTime;
        }
        if(!imported&&unlocked.Length>0&&toast!=null&&notifications){
            var medal=unlocked[0];
            Toast("Награда   ·   "+string.Join(", ",unlocked.Select(m=>m.Label)));
            var icon=MedalMark(medal,true,false);
            toast.Child=Row(icon,Gap(12),Stack(T("Получено достижение",13,Mint,true),Line(string.Join(", ",unlocked.Select(m=>m.Label)),16,White,true)));
            if(IsVisible&&SystemParameters.ClientAreaAnimation){
                icon.RenderTransformOrigin=new Point(.5,.5);
                var zoom=new ScaleTransform();icon.RenderTransform=zoom;
                zoom.BeginAnimation(ScaleTransform.ScaleXProperty,Motion(.5,1,360));
                zoom.BeginAnimation(ScaleTransform.ScaleYProperty,Motion(.5,1,360));
            }
        }
    }
    Border FramedAvatar(){
        var frame=new Border{Child=Avatar(db.Avatar(),80),Padding=new Thickness(4),CornerRadius=new CornerRadius(48),
            BorderBrush=Paint(Mint),BorderThickness=new Thickness(2),VerticalAlignment=VerticalAlignment.Center};
        if(SystemParameters.ClientAreaAnimation){
            frame.RenderTransformOrigin=new Point(.5,.5);
            frame.RenderTransform=new ScaleTransform();
            foreach(var axis in new[]{ScaleTransform.ScaleXProperty,ScaleTransform.ScaleYProperty})
                frame.RenderTransform.BeginAnimation(axis,Motion(.86,1,360));
        }
        return frame;
    }
    void AwardHistory(){
        var rows=awards.OrderByDescending(p=>p.Value).Select(p=>
            (p.Value.ToUniversalTime()==DateTime.UnixEpoch?"При обновлении":p.Value.ToString("dd.MM.yyyy   HH:mm"))+
            "    "+MedalSet.FirstOrDefault(m=>m.Id==p.Key)?.Label);
        Prompt("История наград",awards.Count==0?"Пока нет наград":string.Join(Environment.NewLine,rows));
    }
    // Show the player's selection first. Until they choose, feature recent awards.
    void Showcase(UniformGrid shelf){
        shelf.Children.Clear();
        var featured=pins.Count>0?pins:awards.OrderByDescending(a=>a.Value).Take(3).Select(a=>a.Key).ToList();
        foreach(var id in featured){
            var medal=MedalSet.FirstOrDefault(m=>m.Id==id);
            if(medal==null)continue;
            var mark=MedalMark(medal,true,false);
            var view=(Viewbox)mark;view.Height=60;view.StretchDirection=StretchDirection.Both;
            var label=Line(medal.Label,15,White,true);label.HorizontalAlignment=HorizontalAlignment.Center;
            var rarity=T(Rarity(medal),12,medal.Color);rarity.HorizontalAlignment=HorizontalAlignment.Center;
            var card=Box(Stack(mark,Gap(8),label,Gap(4),rarity),Panel,12);
            card.ToolTip=medal.Hint;card.Margin=new Thickness(4);
            shelf.Children.Add(card);
        }
        if(featured.Count==0)shelf.Children.Add(Box(T("Запустите игру, чтобы получить первую медаль",14,Quiet),Panel,12));
        shelf.Columns=Math.Max(1,shelf.Children.Count);
    }
    sealed class MedalDisplay
    {
        public readonly UniformGrid Grid;
        readonly Hub hub;
        readonly bool compact;
        readonly MedalCell[] cells;
        readonly Dictionary<string,string> previous=new();
        readonly List<string> selection;
        public MedalDisplay(Hub hub,bool compact,List<string>? draft=null,Action<Medal>? choose=null){
            selection=draft??hub.pins;
            this.hub=hub;this.compact=compact;
            Grid=new UniformGrid{Columns=compact?6:2,Margin=compact?new Thickness(0):new Thickness(-4)};
            if(compact){Grid.MaxWidth=204;Grid.HorizontalAlignment=HorizontalAlignment.Left;}
            cells=Enumerable.Range(0,compact?6:MedalSet.Length).Select(i=>{
                var cell=new MedalCell{Template=MedalSkin,Focusable=true,FocusVisualStyle=null,
                    Background=Paint(compact?"Transparent":Ink),Margin=compact?new Thickness(0):new Thickness(4),
                    Padding=compact?new Thickness(1,2,1,2):new Thickness(8,12,8,12)};
                ToolTipService.SetShowsToolTipOnKeyboardFocus(cell,true);
                void Click(){if(compact)hub.ShowPage(3);else choose?.Invoke(MedalSet[i]);}
                cell.MouseLeftButtonUp+=(_,_)=>Safe(Click);
                cell.KeyDown+=(_,e)=>{if(e.Key is Key.Enter or Key.Space){e.Handled=true;Safe(Click);}};
                Grid.Children.Add(cell);return cell;
            }).ToArray();
        }
        public string Refresh(){
            var medals=compact?MedalSet.OrderBy(m=>hub.pins.Contains(m.Id)?hub.pins.IndexOf(m.Id):hub.awards.ContainsKey(m.Id)?3:4).Take(6).ToArray():MedalSet;
            for(int i=0;i<medals.Length;i++){
                var m=medals[i];var cell=cells[i];
                bool earned=hub.awards.ContainsKey(m.Id),pin=selection.Contains(m.Id);
                long value=earned?m.Goal:hub.Value(m);
                var state=$"{i}/{value}/{earned}/{selection.IndexOf(m.Id)}";
                if(previous.GetValueOrDefault(m.Id)==state&&cell.Tag as string==m.Id)continue;
                previous[m.Id]=state;cell.Tag=m.Id;
                var status=earned?"Получено":"Не получено";
                var progress=m.Metric=="time"?Clock(value)+" / "+Clock(m.Goal):value+" / "+m.Goal;
                var hint=m.Label+"   ·   "+Rarity(m)+"\n"+m.Hint+"   ·   "+(earned?status:progress);
                cell.ToolTip=hint;
                if(!compact)cell.Background=Paint(pin?"#223C31":Ink);
                cell.Cursor=earned||compact?Cursors.Hand:Cursors.Arrow;
                AutomationProperties.SetAutomationId(cell,"medal-"+m.Id);
                AutomationProperties.SetName(cell,m.Label+" · "+status);
                AutomationProperties.SetHelpText(cell,hint);
                var icon=MedalMark(m,earned,compact);
                if(compact){cell.Content=icon;continue;}
                var fill=new Border{Height=4,CornerRadius=new CornerRadius(2),Background=Paint(earned?m.Color:Mint),
                    RenderTransform=new ScaleTransform(Math.Clamp((double)value/m.Goal,0,1),1)};
                var track=new Grid{Background=Paint(Raised)};track.Children.Add(fill);
                var text=Stack(Line(m.Label,14,White,true),Gap(4),Line(earned?(pin?"На витрине · "+(selection.IndexOf(m.Id)+1):Rarity(m)):progress,12,earned?m.Color:Quiet),Gap(8),track);
                var layout=new DockPanel();
                layout.Children.Add(new Border{Child=icon,Width=36,Margin=new Thickness(0,0,8,0)});
                layout.Children.Add(text);cell.Content=layout;
            }
            return $"{hub.awards.Count} из {MedalSet.Length}";
        }
    }
}
