using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using Microsoft.Win32;

partial class Hub : Window
{
    // These are the fixed theme colours, not user-provided strings.
    static readonly System.Collections.Generic.Dictionary<string,SolidColorBrush> brushes=new();
    static SolidColorBrush Paint(string hex){
        if(!brushes.TryGetValue(hex,out var brush)){
            brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();brushes[hex]=brush;
        }
        return brush;
    }
    BitmapSource? wallpaper;
    bool wallpaperLoaded;
    void ClearWallpaper(){wallpaper=null;wallpaperLoaded=false;}
    readonly Store db;
    static readonly string VersionLabel=typeof(Hub).Assembly.GetName().Version!.ToString(3);

    static readonly ControlTemplate ButtonSkin=(ControlTemplate)XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Button">
          <Border Name="box" Background="{TemplateBinding Background}" CornerRadius="8" BorderThickness="1" BorderBrush="Transparent" Padding="{TemplateBinding Padding}">
            <ContentPresenter VerticalAlignment="Center" HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}"/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="box" Property="BorderBrush" Value="#888C8E"/></Trigger>
            <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="box" Property="BorderBrush" Value="{DynamicResource MintBrush}"/></Trigger>
            <Trigger Property="IsPressed" Value="True"><Setter TargetName="box" Property="Opacity" Value=".56"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
        """);
    static TextBlock T(string s,double size=14,string color=White,bool bold=false)=>new(){
        Text=s,FontSize=size,Foreground=Paint(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
        VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
    static StackPanel Stack(params UIElement[] items){
        var box=new StackPanel();foreach(var i in items)box.Children.Add(i);return box;
    }
    static StackPanel Row(params UIElement[] items){var b=Stack(items);b.Orientation=Orientation.Horizontal;return b;}
    static FrameworkElement Gap(double n=16)=>new Border{Height=n,Width=n};
    static Border Box(UIElement content,string color=Panel,double pad=20)=>new(){Child=content,Background=Paint(color),CornerRadius=new CornerRadius(12),Padding=new Thickness(pad)};
    static DockPanel Split(UIElement left,UIElement right){
        var b=new DockPanel();DockPanel.SetDock(right,Dock.Right);b.Children.Add(right);b.Children.Add(left);return b;
    }
    static void Safe(Action a){try{a();}catch(Exception e){Prompt("GameHub",e.Message);}}
    static Button Btn(string label,Action action,string bg=Raised,string color=White){
        var b=new Button{Content=label,Template=ButtonSkin,Background=Paint(bg),Foreground=Paint(color),FontSize=14,
            FontWeight=FontWeights.SemiBold,Height=36,Padding=new Thickness(12,0,12,0),Cursor=System.Windows.Input.Cursors.Hand};
        b.MouseEnter+=(_,_)=>Fade(b,.86);
        b.MouseLeave+=(_,_)=>Fade(b,1);
        b.Click+=(_,_)=>Safe(action);return b;
    }
    static TBox Field<TBox>(TBox b) where TBox:Control{
        b.Template=FieldSkin(typeof(TBox));b.Height=40;b.Padding=new Thickness(4,0,4,0);
        b.Background=Paint(Panel);b.Foreground=Paint(White);b.FontSize=14;return b;
    }
    static TextBox Input(string value="")=>Field(new TextBox{Text=value,MaxLength=80,CaretBrush=Brushes.White});
    public Hub(Store store)
    {
        using(var stream=OpenIcon()){
            var frames=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames;
            Icon=frames.OrderByDescending(frame=>frame.PixelWidth).First();
        }
        UseLayoutRounding=true;SnapsToDevicePixels=true;db=store;Title="GameHub   /   "+VersionLabel;Width=1140;Height=740;MinWidth=960;MinHeight=640;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=Paint(Ink);FontFamily=new FontFamily("Segoe UI");
        pulse.Tick+=(_,_)=>Tick();
        InitShell();LoadSettings();if(!db.InMemory&&db.Resume())ShowPage(5);else Auth(db.First);
    }
    void Auth(bool register)
    {
        ClearWallpaper();sideScroll=null;
        carousel.Stop();rotate=null;lastNotice="";sessionHeading=null;timers.Clear();counters.Clear();refreshStats=null;renderSessions=null;
        var art=new Grid{Background=new ImageBrush(Art.Landscape(0,true)){Stretch=Stretch.UniformToFill}};
        var logo=Stack(Brand());logo.Margin=new Thickness(36);art.Children.Add(logo);
        var caption=Stack(T("Игры на этом ПК",28,White,true),Gap(8),T("Библиотека, время в играх и достижения",15,White));
        caption.VerticalAlignment=VerticalAlignment.Bottom;caption.Margin=new Thickness(36);
        art.Children.Add(caption);
        var name=Input();var pass=Field(new PasswordBox{MaxLength=128,CaretBrush=Brushes.White});
        var remember=new CheckBox{Content="Запомнить меня на этом компьютере",Foreground=Paint(Quiet),Height=28};
        var error=T("",13,"#FFAF99");error.Visibility=Visibility.Collapsed;
        var repeat=ProfilePassword();
        var go=Btn(register?"Создать профиль":"Войти",()=>{
            try{
                if(register&&repeat.Password!=pass.Password)throw new Exception("Пароли не совпадают");
                db.Enter(name.Text,pass.Password,register);
            }catch(Exception e){error.Text=e.Message;error.Visibility=Visibility.Visible;return;}
            if(remember.IsChecked==true)db.Remember();else db.Forget();ShowPage(5);},Mint,Ink);
        go.IsDefault=true;
        var form=Stack(Mark("pad",Mint,36),Gap(16),T(register?"Новый профиль":"Вход в GameHub",28,White,true),Gap(8),
            T(db.First?"Первый профиль получит права администратора":register?"Новый профиль получит роль пользователя":"Откройте свою библиотеку игр",14,Quiet),
            Gap(24),T("Имя пользователя"),Gap(8),name,Gap(),T(register?"Пароль · от 8 символов":"Пароль"),Gap(8),pass,register?Stack(Gap(12),T("Повторите пароль"),Gap(8),repeat):Stack(),Gap(12),remember,error,Gap(12),go,Gap(8));
        if(!db.First)form.Children.Add(Btn(register?"Уже есть профиль? Войти":"Создать профиль",()=>Auth(!register),Ink,Quiet));
        form.Width=340;form.VerticalAlignment=VerticalAlignment.Center;
        var right=new Border{Child=new ScrollViewer{Content=form,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalContentAlignment=VerticalAlignment.Center},Width=460,Padding=new Thickness(0,20,0,20)};
        Present(new Border{Child=Split(art,right),Background=Paint(Ink)});
    }
    Action? renderSessions;
    ScrollViewer? sideScroll;
    TextBlock? sessionHeading;
    void SessionsChanged(){
        // A stopped session changes the profile's stored totals and favourite.
        if(page is 7 or ProfileEditorPage){
            renderSessions?.Invoke();
            UpdateTime();
        }else ShowPage(page);
    }
    int page;
    StackPanel body=new();
    void ShowPage(int index){
        if(index is not (0 or 10))selectedShelf=0;
        if(page!=index){query="";libraryPage=0;}
        carousel.Stop();rotate=null;page=index;
        timers.Clear();counters.Clear();refreshStats=null;
        string[] labels=["Библиотека","Избранное","Календарь","Профиль","Управление","Главная","История","Настройки","О программе","","Об игре"];
        string[] icons=["games","star","stats","user","admin","home","history","settings","about","","games"];
        var nav=Stack();
        foreach(int to in new[]{5,0,1,6,2,3,7,4,8}){
            if(to==4&&!db.Admin)continue;
            var selected=to==index||(to==3&&index==ProfileEditorPage);
            var b=ActionButton(icons[to],labels[to],()=>ShowPage(to),selected?"#22342D":Rail,selected?Mint:Quiet);
            b.HorizontalContentAlignment=HorizontalAlignment.Left;nav.Children.Add(b);nav.Children.Add(Gap(4));
        }
        double sideOffset=sideScroll?.VerticalOffset??0;
        var side=new DockPanel();
        var exit=ActionButton("exit","",()=>{
            if(running&&!Prompt("Выйти из профиля?","Время всех сеансов сохранится. Игры останутся открыты.","Выйти"))return;
            Finish(false);
            counters.Clear();timers.Clear();refreshStats=null;renderSessions=null;
            db.Logout();query="";libraryPage=0;LoadSettings();Auth(db.First);
        },Rail,Quiet);
        exit.ToolTip="Выйти";
        var profile=Split(Stack(Line(db.Nick,15,White,true),T(db.Admin?"Администратор":"Игрок",12,Quiet)),exit);
        var identity=new DockPanel();
        identity.Children.Add(Avatar(db.Avatar(),34));identity.Children.Add(Gap(12));identity.Children.Add(profile);
        var footer=new Border{Child=identity,Background=Paint(Rail),BorderBrush=Paint(Panel),
            BorderThickness=new Thickness(0,1,0,0),Padding=new Thickness(0,12,0,0)};
        DockPanel.SetDock(footer,Dock.Bottom);side.Children.Add(footer);
        var live=Stack();
        var menu=Stack(nav,live);
        var scroll=new ScrollViewer{Content=menu,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        sideScroll=scroll;
        scroll.Loaded+=(_,_)=>scroll.ScrollToVerticalOffset(sideOffset);
        renderSessions=()=>{
            timers.Clear();live.Children.Clear();sessionHeading=null;
            if(!running)return;
            sessionHeading=T("Сеансы · "+sessions.Count,13,Mint,true);
            live.Children.Add(new Border{Height=1,Background=Paint(Raised),Margin=new Thickness(0,12,0,12)});
            live.Children.Add(sessionHeading);
            foreach(var s in sessions.Values){
                var timer=timers[s.Game.Id]=Digits(0,14,Mint);
                var stop=ActionButton("stop","",()=>EndSession(s),Raised,White,true);
                stop.ToolTip=(s.Waiting?"Отменить ожидание":"Закрыть без сохранения")+" · "+s.Game.Title;
                System.Windows.Automation.AutomationProperties.SetName(stop,(string)stop.ToolTip);
                live.Children.Add(Gap(8));live.Children.Add(Split(Stack(Line(s.Game.Title,14,White,true),timer),stop));
            }
            if(sessions.Count>1){
                live.Children.Add(Gap(12));live.Children.Add(Btn("Завершить все",EndAll));
            }
            live.Children.Add(Gap(12));
        };
        renderSessions();
        side.Children.Add(scroll);
        var shell=new DockPanel{Background=Paint(Ink)};
        if(!wallpaperLoaded){
            wallpaper=PictureOrDefault(db.Picture(false),1600);
            wallpaperLoaded=true;
        }
        if(wallpaper!=null){
            var surface=new Grid{Width=1200,Height=800};
            surface.Background=new ImageBrush(wallpaper){Stretch=Stretch.UniformToFill};
            surface.Children.Add(new Border{Background=Paint(Ink),Opacity=db.Details().shade/100d});
            shell.Background=new VisualBrush(surface){Stretch=Stretch.UniformToFill};
        }
        shell.Children.Add(new Border{Width=224,Child=side,Background=Paint(Rail),Padding=new Thickness(16,20,16,20)});
        body=Stack();body.Margin=new Thickness(24);body.MaxWidth=1600;
        if(index>=2&&index!=5&&index!=ProfileEditorPage){
            var heading=T(labels[index],28,White,true);
            body.Children.Add(index switch{
                10=>Split(heading,Btn("Назад",()=>ShowPage(gameOrigin))),
                2=>Split(heading,Btn("Экспорт за всё время · CSV",Export)),
                6=>Split(heading,ActionButton("delete","Очистить историю",ClearHistory)),
                _=>(UIElement)heading
            });
            body.Children.Add(Gap(20));
        }
        shell.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        Present(shell);
        refreshCalendar=null;
        PrepareAwards();
        switch(index){
            case 0:case 1:Library();break;
            case 2:Stats();break;
            case 3:Profile();break;
            case 4:Manage();break;
            case 5:Home();break;
            case 6:History();break;
            case 7:Settings();break;
            case 8:About();break;
            case 10:GamePage();break;
            case ProfileEditorPage:ProfileEditor();break;
        }
        UpdateTime();
        if(IsVisible&&SystemParameters.ClientAreaAnimation){
            body.RenderTransform=new TranslateTransform();
            body.RenderTransform.BeginAnimation(TranslateTransform.YProperty,Motion(8,0,220));
            body.BeginAnimation(OpacityProperty,Motion(.55,1,170));
        }
    }
}
