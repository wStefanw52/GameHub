using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;

partial class Hub
{
    const int ProfileEditorPage=9;
    static ImageBrush ProfileBackdrop(byte[]? banner)=>new(PictureOrDefault(banner,1080)??Art.Landscape(0,true)){Stretch=Stretch.UniformToFill};
    static PasswordBox ProfilePassword()=>Field(new PasswordBox{MaxLength=128,CaretBrush=Brushes.White});
    void Profile(){
        var info=db.Details();
        var games=db.Games();
        long sum=games.Sum(g=>g.Seconds),starts=db.Starts();
        var progress=new Border{Height=5,HorizontalAlignment=HorizontalAlignment.Left,Background=Paint(Mint),CornerRadius=new CornerRadius(3)};
        var track=new Border{Width=156,Height=5,Background=Paint("#665E706E"),CornerRadius=new CornerRadius(3),Child=progress};
        var remaining=T("",13,White);
        var banner=new Border{Height=144,CornerRadius=new CornerRadius(12),
            Background=ProfileBackdrop(db.Picture(true))};
        var status=Line("",14,Mint,true);
        var level=T("",19,White,true);
        var name=Stack(Line(db.Nick,26,White,true),Gap(4),T(db.Admin?"Администратор":"Игрок",14,White),Gap(6),status);
        var identity=new DockPanel();
        identity.Children.Add(FramedAvatar());identity.Children.Add(Gap(20));
        var rank=Stack(level,Gap(8),track,Gap(6),remaining);
        rank.VerticalAlignment=VerticalAlignment.Center;rank.Margin=new Thickness(16,0,0,0);
        rank.ToolTip="Новый уровень за каждые 5 часов игры";
        identity.Children.Add(Split(name,rank));
        banner.Child=Box(identity,"#B5081211",24);
        body.Children.Add(banner);body.Children.Add(Gap(12));
        var away=info.away;
        Button statusButton=null!;
        statusButton=Btn("",()=>{
            db.SetAway(!away);away=!away;
            UpdateStatusButton();
            refreshStats?.Invoke();
        },Raised);
        void UpdateStatusButton(){
            var current=away?"Отошёл":"В сети";
            var next=away?"В сети":"Отошёл";
            var dot=new Border{Width=7,Height=7,CornerRadius=new CornerRadius(4),Background=Paint(away?Quiet:Mint),VerticalAlignment=VerticalAlignment.Center};
            statusButton.Content=Row(dot,Gap(8),T(current,13,White,true));
            statusButton.ToolTip=$"Установить статус «{next}»";
            System.Windows.Automation.AutomationProperties.SetName(statusButton,$"Статус: {current}. Переключить на «{next}»");
        }
        statusButton.Width=94;
        UpdateStatusButton();
        var buttons=Row(statusButton,Gap(8),Btn("Редактировать профиль",()=>ShowPage(ProfileEditorPage)));
        body.Children.Add(Split(T(info.created==""?"Профиль создан до учёта дат":"Регистрация   "+info.created,13,Quiet),buttons));
        if(info.bio!="")body.Children.Add(Stack(Gap(12),T(info.bio,15)));
        body.Children.Add(Gap(16));
        var total=Digits(sum,22,Mint);
        Metrics(("Игр",T(games.Count.ToString(),22,White,true)),("Общее время",total),("Запусков",T(starts.ToString(),22,White,true)));
        var series=T("",14,Quiet);
        var score=T("",15,Mint,true);
        var shelf=new UniformGrid{Margin=new Thickness(-4,8,-4,12)};
        body.Children.Add(Split(Row(T("Витрина достижений",19,White,true),Gap(12),score),series));
        body.Children.Add(shelf);
        int shown=-1;
        var leader=Line("",17,White,true);var best=Digits(0,17,Mint);
        body.Children.Add(Box(Split(Stack(T("Любимая игра",13,Quiet),Gap(4),leader),best),Panel,16));
        refreshStats=()=>{
            long Seconds(Game g)=>sessions.TryGetValue(g.Id,out var current)?current.Game.Seconds+current.SavedMs/1000:g.Seconds;
            sum=games.Sum(Seconds);total.Text=Clock(sum);level.Text="Уровень "+(1+sum/18000);
            progress.Width=track.Width*(sum%18000)/18000d;
            var minutes=(18000-sum%18000+59)/60;
            remaining.Text=$"До уровня {2+sum/18000}: {minutes/60} ч {minutes%60:00} мин";
            status.Text=sessions.Count switch{
                0=>away?"Отошёл":"В сети",
                1=>sessions.Values.First().Waiting?"Запуск Steam":"В игре   ·   "+sessions.Values.First().Game.Title,
                _=>"Активных сеансов: "+sessions.Count
            };
            status.ToolTip=status.Text;
            var favorite=games.MaxBy(Seconds);
            bool played=favorite!=null&&Seconds(favorite)>0;
            leader.Text=played?favorite!.Title:"Запустите первую игру";leader.ToolTip=leader.Text;
            best.Text=played?Clock(Seconds(favorite!)):"";
            series.Text=$"Дней подряд в игре   {streak}";
            score.Text=$"{awards.Count} из {MedalSet.Length}";
            if(shown!=awards.Count){Showcase(shelf);shown=awards.Count;}
        };
    }
    static StackPanel ProfileField(string caption,Control field){
        System.Windows.Automation.AutomationProperties.SetName(field,caption);
        return Stack(T(caption,14,White,true),Gap(8),field);
    }
    void ProfileEditor(){
        var values=db.Details();
        byte[]? image=db.Avatar(),banner=db.Picture(true);
        var login=Input(db.Name);login.MaxLength=24;
        var nick=Input(values.nick);nick.MaxLength=24;
        var bio=Input(values.bio);bio.MaxLength=160;bio.Height=72;bio.TextWrapping=TextWrapping.Wrap;
        bio.AcceptsReturn=true;bio.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        var password=ProfilePassword();
        var confirm=ProfileField("Текущий пароль для смены логина",password);
        confirm.Visibility=Visibility.Collapsed;
        login.TextChanged+=(_,_)=>{
            bool changed=login.Text.Trim()!=db.Name;
            confirm.Visibility=changed?Visibility.Visible:Visibility.Collapsed;
            if(!changed)password.Clear();
        };
        var onlinePreview=new Border{Child=Avatar(image,96),HorizontalAlignment=HorizontalAlignment.Center,
            Margin=new Thickness(12,0,20,0)};
        var bannerPreview=new Border{Height=156,CornerRadius=new CornerRadius(8),Background=ProfileBackdrop(banner)};
        var alert=T("",14,"#FDB4A1");
        alert.Visibility=Visibility.Collapsed;
        void TryEdit(Action edit){
            try{edit();alert.Visibility=Visibility.Collapsed;}
            catch(Exception e){alert.Text=e.Message;alert.Visibility=Visibility.Visible;}
        }
        var images="PNG или JPG, до 8 МБ.";
        var avatarText=Stack(T("Изображение видно в профиле и в меню слева.",14,Quiet),Gap(4),T(images,13,Quiet),
            Gap(12),Row(Btn("Выбрать аватар",()=>TryEdit(()=>{
                if(SelectPicture(this,192) is byte[] newAvatar){image=newAvatar;onlinePreview.Child=Avatar(image,96);}
            })),Gap(8),Btn("Убрать аватар",()=>{image=null;onlinePreview.Child=Avatar(null,96);},Ink,Quiet)));
        var avatarLayout=new DockPanel();avatarLayout.Children.Add(onlinePreview);avatarLayout.Children.Add(avatarText);
        var main=Stack(T("Основное",21,White,true),Gap(16),
            ProfileField("Никнейм",nick),Gap(6),T("Если никнейм пустой, в профиле виден логин.",13,Quiet),Gap(16),
            ProfileField("О себе",bio),Gap(16),ProfileField("Логин",login),Gap(12),confirm);
        var avatar=Stack(T("Аватар",21,White,true),Gap(24),avatarLayout);
        var wallpaper=Stack(T("Фон профиля",21,White,true),Gap(8),
            T("Баннер за аватаром. Меняет только профиль, не фон приложения.",14,Quiet),Gap(16),bannerPreview,Gap(12),
            Row(Btn("Выбрать фон",()=>TryEdit(()=>{
                if(SelectPicture(this,1280) is byte[] newBanner){banner=newBanner;bannerPreview.Background=ProfileBackdrop(banner);}
            })),Gap(8),Btn("Вернуть стандартный",()=>{banner=null;bannerPreview.Background=ProfileBackdrop(null);},Ink,Quiet)),
            Gap(8),T(images,13,Quiet));
        var current=ProfilePassword();var fresh=ProfilePassword();var repeat=ProfilePassword();
        var security=Stack(T("Смена пароля",21,White,true),Gap(8),
            T("После смены пароля автоматический вход отключится",14,Quiet),Gap(20),
            ProfileField("Текущий пароль",current),Gap(16),ProfileField("Новый пароль · от 8 символов",fresh),
            Gap(16),ProfileField("Повторите пароль",repeat));
        var draft=pins.ToList();
        var counter=T("",14,Mint,true);
        var instruction=T("",13,Quiet);
        MedalDisplay display=null!;
        void RefreshMedals(){
            counter.Text=display.Refresh();
            instruction.Text=draft.Count==0?"Показаны последние награды. Выберите до трёх медалей для витрины.":
                $"Выбрано {draft.Count} из 3. Нажмите медаль повторно, чтобы снять её.";
        }
        display=new MedalDisplay(this,false,draft,m=>{
            if(!awards.ContainsKey(m.Id)){Toast(m.Hint);return;}
            if(!draft.Remove(m.Id)){
                if(draft.Count==3){Toast("Сначала снимите одну из трёх медалей");return;}
                draft.Add(m.Id);
            }
            RefreshMedals();
        });
        var collection=Stack(Split(Row(T("Достижения",20,White,true),Gap(8),counter),Btn("История наград",AwardHistory)),
            Gap(12),instruction,Gap(12),new ScrollViewer{Content=display.Grid,MaxHeight=264,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var sections=new[]{main,avatar,wallpaper,collection,security};
        refreshStats=()=>{if(collection.Visibility==Visibility.Visible)RefreshMedals();};
        var pageTabs=Stack();
        string[] labels=["Основное","Аватар","Фон","Достижения","Пароль"];
        string[] icons=["edit","user","picture","medal","lock"];
        var selectors=new Button[labels.Length];
        void SelectSection(int selected){
            for(int i=0;i<sections.Length;i++){
                bool on=i==selected;
                sections[i].Visibility=on?Visibility.Visible:Visibility.Collapsed;
                var color=on?Mint:Quiet;
                selectors[i].Content=Row(Mark(icons[i],color),Gap(8),T(labels[i],14,color,true));
                selectors[i].Background=Paint(on?"#22342D":Panel);
            }
            if(selected==3)RefreshMedals();
            alert.Visibility=Visibility.Collapsed;
        }
        for(int i=0;i<labels.Length;i++){
            int next=i;
            var button=selectors[i]=Btn(labels[i],()=>SelectSection(next),Panel,Quiet);
            System.Windows.Automation.AutomationProperties.SetName(button,labels[i]);
            button.HorizontalContentAlignment=HorizontalAlignment.Left;
            pageTabs.Children.Add(button);if(i+1<labels.Length)pageTabs.Children.Add(Gap(4));
        }
        void Cancel(){password.Clear();ShowPage(3);}
        var layout=new DockPanel();
        var menu=Box(pageTabs,Panel,8);menu.Width=172;menu.VerticalAlignment=VerticalAlignment.Top;
        menu.Margin=new Thickness(0,0,16,0);layout.Children.Add(menu);
        var editors=new Grid();
        foreach(var section in sections)editors.Children.Add(section);
        var actions=Row(Btn("Отмена",Cancel),Gap(8),Btn("Сохранить",()=>TryEdit(()=>{
            bool changing=current.Password.Length+fresh.Password.Length+repeat.Password.Length>0;
            if(changing&&(fresh.Password.Length<8||fresh.Password!=repeat.Password||string.IsNullOrWhiteSpace(fresh.Password))){
                SelectSection(4);throw new Exception("Пароли должны совпадать и содержать не менее 8 символов.");
            }
            db.EditProfile(login.Text,changing?current.Password:password.Password,image,nick.Text,bio.Text,banner,
                fresh.Password,string.Join(",",draft));
            password.Clear();ShowPage(3);Toast("Профиль сохранён");
        }),Mint,Ink));
        actions.HorizontalAlignment=HorizontalAlignment.Right;
        layout.Children.Add(Stack(Box(editors,Panel,20),Gap(10),alert,Gap(6),actions));
        SelectSection(0);
        body.Children.Add(Split(T("Редактирование профиля",26,White,true),Btn("‹  К профилю",Cancel,Ink,Quiet)));
        body.Children.Add(Gap(16));body.Children.Add(layout);
        body.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;Cancel();}};
    }
    void Export(){
        var file=new SaveFileDialog{FileName="GameHub-"+DateTime.Now.ToString("yyyy-MM-dd")+".csv",Filter="CSV|*.csv"};
        if(file.ShowDialog(this)!=true)return;
        using(var writer=new StreamWriter(file.FileName,false,new System.Text.UTF8Encoding(true)))WriteCsv(writer);
        Toast("Статистика за всё время сохранена");
    }
    void WriteCsv(TextWriter writer){
        static string Cell(string value){
            if(value.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@')value="'"+value;
            return "\""+value.Replace("\"","\"\"")+"\"";
        }
        writer.WriteLine("Игра;Категория;Время в секундах;Запуски;Последний запуск");
        foreach(var g in db.Games()){
            string last=g.Last==0?"":DateTimeOffset.FromUnixTimeMilliseconds(g.Last).LocalDateTime.ToString("dd.MM.yyyy HH:mm");
            writer.WriteLine($"{Cell(g.Title)};{Cell(g.Category)};{g.Seconds};{db.Starts(g.Id)};{last}");
        }
    }
}
