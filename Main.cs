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
    static SolidColorBrush Paint(string hex)=>new((Color)ColorConverter.ConvertFromString(hex));
    readonly Store local;
    Store db;
    bool Demo=>db!=local;

    static readonly ControlTemplate ButtonSkin=(ControlTemplate)XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Button">
          <Border Name="box" Background="{TemplateBinding Background}" CornerRadius="8" BorderThickness="1" BorderBrush="Transparent" Padding="{TemplateBinding Padding}">
            <ContentPresenter VerticalAlignment="Center" HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}"/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="box" Property="BorderBrush" Value="#888C8E"/></Trigger>
            <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="box" Property="BorderBrush" Value="#80E7C1"/></Trigger>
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
    static void Safe(Action a){try{a();}catch(Exception e){MessageBox.Show(e.Message,"GameHub",MessageBoxButton.OK,MessageBoxImage.Warning);}}
    static Button Btn(string label,Action action,string bg=Raised,string color=White){
        var b=new Button{Content=label,Template=ButtonSkin,Background=Paint(bg),Foreground=Paint(color),FontSize=14,
            FontWeight=FontWeights.SemiBold,Height=36,Padding=new Thickness(12,0,12,0),Cursor=System.Windows.Input.Cursors.Hand};
        b.Click+=(_,_)=>Safe(action);return b;
    }
    static TBox Field<TBox>(TBox b) where TBox:Control{
        b.Template=FieldSkin(typeof(TBox));b.Height=40;b.Padding=new Thickness(4,0,4,0);
        b.Background=Paint(Panel);b.Foreground=Paint(White);b.FontSize=14;return b;
    }
    static TextBox Input(string value="")=>Field(new TextBox{Text=value,MaxLength=80,CaretBrush=Brushes.White});
    public Hub(Store store)
    {
        UseLayoutRounding=true;SnapsToDevicePixels=true;local=db=store;Title="GameHub   /   0.3";Width=1140;Height=740;MinWidth=960;MinHeight=640;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=Paint(Ink);FontFamily=new FontFamily("Segoe UI");
        pulse.Tick+=(_,_)=>Tick();
        Closing+=(_,e)=>{
            if(!running)return;
            e.Cancel=true;
            if(MessageBox.Show("Сохранить время и закрыть GameHub? Приложение продолжит работу.","GameHub",MessageBoxButton.YesNo)==MessageBoxResult.Yes)
                Safe(()=>{Finish(false);e.Cancel=false;});
        };
        Auth(db.First);
    }
    void Auth(bool register)
    {
        var art=new Grid{Background=new ImageBrush(Art.Landscape(0,true)){Stretch=Stretch.UniformToFill}};
        var logo=Stack(Brand());logo.Margin=new Thickness(40);art.Children.Add(logo);
        var name=Input();var pass=Field(new PasswordBox{MaxLength=128,CaretBrush=Brushes.White});
        var go=Btn(register?"Создать профиль":"Войти",()=>{db.Enter(name.Text,pass.Password,register);ShowPage(0);},White,Ink);
        go.IsDefault=true;
        var form=Stack(T(register?"Новый профиль":"Вход в GameHub",28,White,true),Gap(8),
            T(db.First?"Первый профиль получит права администратора":register?"Новый профиль получит роль пользователя":"Откройте свою библиотеку игр",14,Quiet),
            Gap(24),T("Имя пользователя"),Gap(8),name,Gap(),T(register?"Пароль · от 8 символов":"Пароль"),Gap(8),pass,Gap(24),go,Gap(8));
        if(!db.First)form.Children.Add(Btn(register?"Уже есть профиль? Войти":"Создать профиль",()=>Auth(!register),Ink,Quiet));
        form.Children.Add(Gap(8));form.Children.Add(Btn("Открыть деморежим",DemoStart));
        form.Width=340;form.VerticalAlignment=VerticalAlignment.Center;
        var right=new Border{Child=form,Width=460};
        Content=new Border{Child=Split(art,right),Background=Paint(Ink)};
    }
    void DemoStart(){
        db=new Store(":memory:");
        var password=Guid.NewGuid().ToString();
        db.Enter("Алекс",password,true);
        string[] titles=["Polar Drift","Ember Valley","Blue Horizon","Neon Ridge"];
        string[] genres=["Гонки","Приключения","Симулятор","Аркада"];
        for(int i=0;i<4;i++){db.Add(titles[i],"",genres[i]);db.Track(i+1,new[]{3120,6210,1490,9610}[i]);}
        db.Toggle(2);db.Toggle(4);
        db.Enter("Мира",password,true);db.Add("Blue Horizon","","Симулятор");db.Track(5,1920);
        db.Enter("Алекс",password,false);ShowPage(0);
    }
    int page;
    StackPanel body=new();
    void ShowPage(int index){
        if(page!=index)query="";
        page=index;
        refreshTime=null;
        string[] labels=["Библиотека","Избранное","Статистика","Профиль","Управление"];
        string[] icons=["games","star","stats","user","admin"];
        var nav=Stack(Brand(),Gap(32));
        for(int i=0;i<(db.Admin?5:4);i++){
            int to=i;
            var b=ActionButton(icons[i],labels[i],()=>ShowPage(to),i==index?"#252A29":Rail,i==index?Mint:Quiet);
            b.HorizontalContentAlignment=HorizontalAlignment.Left;nav.Children.Add(b);nav.Children.Add(Gap(4));
        }
        var side=new DockPanel();
        var exit=ActionButton("exit","",()=>{
            if(running)throw new Exception("Сначала остановите учёт времени.");
            if(Demo){db.Dispose();db=local;}db.Logout();query="";Auth(db.First);
        },Rail,Quiet);
        exit.ToolTip=Demo?"Выйти из демо":"Выйти";
        var profile=Stack(Split(Stack(Line(db.Name,16,White,true),T(db.Admin?"Администратор":"Пользователь",13,Quiet)),exit));
        if(Demo)profile.Children.Insert(0,Stack(T("Деморежим",14,White,true),Gap(4),T("Изменения сохраняются до выхода",13,Quiet),Gap(16)));
        if(active!=null){
            sessionLabel=Digits(0,24,Mint);
            var stop=ActionButton("stop","Остановить учёт",()=>Finish(true),Raised,White,true);
            stop.ToolTip="Приложение останется открытым";
            profile.Children.Insert(0,Stack(T("Текущий сеанс",13,Quiet),Gap(4),Line(active.Title,16,White,true),Gap(4),sessionLabel,Gap(8),stop,Gap(24)));
            UpdateTime();
        }
        DockPanel.SetDock(profile,Dock.Bottom);side.Children.Add(profile);side.Children.Add(nav);
        var shell=new DockPanel{Background=Paint(Ink)};
        shell.Children.Add(new Border{Width=240,Child=side,Background=Paint(Rail),Padding=new Thickness(20,24,20,24)});
        body=Stack();body.Margin=new Thickness(24);body.MaxWidth=1600;
        if(index>=2){body.Children.Add(T(labels[index],28,White,true));body.Children.Add(Gap(24));}
        shell.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        Content=shell;
        switch(index){
            case 0:case 1:Library();break;
            case 2:Stats();break;
            case 3:body.Children.Add(Box(Stack(T(db.Name,24,White,true),Gap(),T(db.Admin?"Администратор":"Пользователь",14,Quiet),Gap(),Split(T("Игр в библиотеке"),T(db.Games().Count.ToString())),Gap(12),Split(T("Всего в играх"),Digits(db.Games().Sum(g=>g.Seconds))))));break;
            case 4:Manage();break;
        }
    }
}
