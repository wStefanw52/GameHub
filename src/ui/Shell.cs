using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;

partial class Hub
{
    readonly DispatcherTimer carousel=new(){Interval=TimeSpan.FromSeconds(5)};
    readonly DispatcherTimer toastTimer=new(){Interval=TimeSpan.FromSeconds(4)};
    Action? rotate;
    Border? toast;
    string lastNotice="";
    bool fullScreen;
    WindowState priorState;
    Border? titleBar;
    void FullScreen(bool on){
        if(fullScreen==on)return;
        fullScreen=on;
        if(on)priorState=WindowState;
        WindowState=WindowState.Normal;
        WindowStyle=on?WindowStyle.None:WindowStyle.SingleBorderWindow;
        ResizeMode=on?ResizeMode.NoResize:ResizeMode.CanResize;
        if(titleBar!=null)titleBar.Visibility=on?Visibility.Collapsed:Visibility.Visible;
        WindowState=on?WindowState.Maximized:priorState;
        if(on)Toast("Полный экран   ·   Esc или F11 для выхода");
    }
    void InitShell(){
        PreviewKeyDown+=(_,e)=>{
            if(!e.IsRepeat&&(e.Key==System.Windows.Input.Key.F11||fullScreen&&e.Key==System.Windows.Input.Key.Escape)){
                e.Handled=true;FullScreen(!fullScreen);
            }
        };
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=36,ResizeBorderThickness=new Thickness(6),
            GlassFrameThickness=new Thickness(0),UseAeroCaptionButtons=false,CornerRadius=new CornerRadius(0)});
        StateChanged+=(_,_)=>UpdateWindowButton();
        carousel.Tick+=(_,_)=>{if(IsActive&&IsVisible&&WindowState!=WindowState.Minimized)rotate?.Invoke();};
        toastTimer.Tick+=(_,_)=>{toastTimer.Stop();lastNotice="";if(toast!=null)toast.Visibility=Visibility.Collapsed;};
        AllowDrop=true;
        PreviewDragOver+=(_,e)=>{
            e.Effects=db.User!=0&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
            e.Handled=true;
        };
        PreviewDrop+=(_,e)=>{
            e.Handled=true;
            if(db.User!=0&&e.Data.GetData(DataFormats.FileDrop) is string[] files)Safe(()=>ImportFiles(files));
        };
    }
    Button? maximize;
    void UpdateWindowButton(){
        if(maximize==null)return;
        var expanded=WindowState==WindowState.Maximized;
        maximize.Content=expanded?"❐":"□";
        maximize.ToolTip=expanded?"Восстановить":"Развернуть";
        System.Windows.Automation.AutomationProperties.SetName(maximize,(string)maximize.ToolTip);
    }
    void Present(FrameworkElement screen){
        var host=new DockPanel();
        maximize=Btn("□",()=>{
            WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
        },Rail);
        var buttons=Row(Btn("─",()=>WindowState=WindowState.Minimized,Rail),maximize,Btn("×",Close,Rail));
        int i=0;
        foreach(Button b in buttons.Children){
            b.Width=48;b.FontSize=17;b.ToolTip=new[]{"Свернуть","Размер окна","Закрыть"}[i++];
        }
        UpdateWindowButton();
        WindowChrome.SetIsHitTestVisibleInChrome(buttons,true);
        var logo=Row(Gap(16),Mark("pad",Mint,20),Gap(8),T("GameHub",14,White,true),Gap(12),T(VersionLabel,12,Quiet));
        var title=new Border{Child=Split(logo,buttons),Height=36,Background=Paint(Rail)};
        titleBar=title;if(fullScreen)title.Visibility=Visibility.Collapsed;
        DockPanel.SetDock(title,Dock.Top);host.Children.Add(title);
        var layer=new Grid();
        layer.Children.Add(screen);
        toast=Box(Line(lastNotice,14,White,true),Raised,16);
        toast.HorizontalAlignment=HorizontalAlignment.Right;toast.VerticalAlignment=VerticalAlignment.Bottom;
        toast.Margin=new Thickness(20);toast.MaxWidth=520;toast.IsHitTestVisible=false;
        toast.Visibility=lastNotice==""?Visibility.Collapsed:Visibility.Visible;
        layer.Children.Add(toast);host.Children.Add(layer);
        Content=host;
    }
    void Toast(string message){
        lastNotice=message;
        if(toast!=null){
            toast.Child=Line(message,14,White,true);toast.Visibility=Visibility.Visible;
            if(IsVisible&&SystemParameters.ClientAreaAnimation)toast.BeginAnimation(OpacityProperty,Motion(0,1,160));
        }
        toastTimer.Stop();toastTimer.Start();
    }
    void ImportFiles(string[] files){
        var seen=db.Games().Select(g=>g.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int added=0;
        foreach(var file in files){
            try{
                var item=new DesktopItem(file,"Файл");
                var path=StorePath(item);
                if(!seen.Add(path)||string.IsNullOrWhiteSpace(item.Title))continue;
                db.Add(item.Title,path,Steam.Id(path)>0?"Steam":"Без категории");
                added++;
            }catch(Exception e)when(e is IOException or InvalidDataException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException){}
        }
        if(added>0){selectedShelf=0;query="";libraryPage=0;ShowPage(0);}
        Toast($"Добавлено игр: {added}   ·   Пропущено: {files.Length-added}");
    }
    void About(){
        body.Children.Add(Box(Stack(Brand(),Gap(16),
            T("GameHub собирает игры и приложения с компьютера и из Steam в одной библиотеке. Он учитывает активные сеансы и время игры, а прогресс достижений показывает на главной и в профиле.",16),
            Gap(20),T("Разработчик",13,Quiet),Gap(4),T("wStefanw52",18,White,true),Gap(16),
            T("Учебный проект   ·   ПМ.03",14,Quiet),Gap(8),T("C#   /   WPF   /   SQLite",14,Quiet))));
        body.Children.Add(Gap(16));
        body.Children.Add(Box(Split(T("Версия "+VersionLabel+"   ·   Windows x64",16,White,true),
            Btn("Проверить обновления",()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                "https://github.com/wStefanw52/GameHub/releases"){UseShellExecute=true}),Mint,Ink))));
        body.Children.Add(Gap(16));body.Children.Add(T("Перетащите EXE, LNK или URL в окно GameHub, чтобы добавить игры. Кнопка «Завершить» закрывает игру без запроса на сохранение. Выход из GameHub только останавливает таймеры.",14,Quiet));
    }
    static byte[]? SelectPicture(Window owner,int size){
        var picker=new OpenFileDialog{Filter="Изображение|*.jpg;*.jpeg;*.png"};
        if(picker.ShowDialog(owner)!=true)return null;
        if(new FileInfo(picker.FileName).Length>8000000)throw new Exception("Выберите изображение до 8 МБ.");
        var bitmap=Decode(File.ReadAllBytes(picker.FileName),size);
        var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var stream=new MemoryStream();encoder.Save(stream);return stream.ToArray();
    }
    void WallpaperOptions(){
        var shade=new Slider{Minimum=25,Maximum=95,Value=db.Details().shade,Width=192,VerticalAlignment=VerticalAlignment.Center,
            Style=(Style)FindResource("ShadeSlider"),SmallChange=1,LargeChange=5,IsMoveToPointEnabled=true};
        System.Windows.Automation.AutomationProperties.SetName(shade,"Затемнение фона, проценты");
        var percent=T(shade.Value+"%",14,Mint);
        shade.ValueChanged+=(_,_)=>percent.Text=$"{shade.Value:0}%";
        void Apply(byte[]? image){db.Wallpaper(image,(int)Math.Round(shade.Value));ClearWallpaper();ShowPage(7);}
        body.Children.Add(Gap(16));
        body.Children.Add(Box(Stack(T("Фон приложения",18,White,true),Gap(12),
            Row(Btn("Выбрать фон",()=>{if(SelectPicture(this,1600) is byte[] data)Apply(data);}),Gap(8),Btn("Убрать фон",()=>Apply(null))),
            Gap(12),Row(T("Затемнение"),Gap(12),shade,Gap(12),percent,Gap(16),Btn("Применить",()=>Apply(db.Picture(false)))))));
    }
}
