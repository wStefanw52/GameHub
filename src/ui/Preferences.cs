using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;

partial class Hub
{
    static DoubleAnimation Motion(double from,double to,int duration)=>new(from,to,TimeSpan.FromMilliseconds(duration)){
        EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
    static void Fade(UIElement element,double target){
        var from=element.Opacity;
        element.Opacity=target;
        if(SystemParameters.ClientAreaAnimation)element.BeginAnimation(OpacityProperty,Motion(from,target,130));
    }
    static bool Prompt(string title,string message,string? accept=null){
        return Dialog(title,message,accept).ShowDialog()==true;
    }
    static Window Dialog(string title,string message,string? accept){
        var owner=Application.Current.Windows.OfType<Window>().FirstOrDefault(w=>w.IsActive);
        var win=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Width=428,
            Background=Paint(Raised),SizeToContent=SizeToContent.Height,Title="GameHub",ShowInTaskbar=false,
            WindowStartupLocation=owner==null?WindowStartupLocation.CenterScreen:WindowStartupLocation.CenterOwner,Owner=owner};
        var ok=Btn(accept??"Понятно",()=>win.DialogResult=true,Mint,Ink);
        ok.IsDefault=accept==null;ok.MinWidth=106;
        var buttons=Row();buttons.HorizontalAlignment=HorizontalAlignment.Right;
        if(accept!=null){
            var cancel=Btn("Отмена",()=>win.DialogResult=false);cancel.IsCancel=true;cancel.IsDefault=true;
            buttons.Children.Add(cancel);buttons.Children.Add(Gap(12));
        }
        buttons.Children.Add(ok);
        var text=T(message,15,Quiet);
        win.Content=new Border{Margin=new Thickness(1),Padding=new Thickness(24),Background=Paint(Panel),
            Child=Stack(Row(Mark("pad",Mint,22),Gap(8),T("GameHub",15,Mint,true)),Gap(20),T(title,21,White,true),Gap(12),
                new ScrollViewer{Content=text,MaxHeight=220,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Gap(24),buttons)};
        win.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape)win.DialogResult=false;};
        return win;
    }
    static readonly string[] palette=["#61E59F","#79C6FF","#C1A6FF","#FFBC75"];
    bool hideOnClose,notifications;
    void LoadSettings(){
        var accent=db.Preference("accent",palette[0]);
        Mint=palette.Contains(accent)?accent:palette[0];
        hideOnClose=db.Preference("tray","1")=="1";
        notifications=db.Preference("notify","1")=="1";
        Application.Current.Resources["MintBrush"]=Paint(Mint);
    }
    void Notify(string title,string text){
        if(notifications&&IsActive&&IsVisible&&Opacity>0){Toast(title+"   ·   "+text);return;}
        if(tray!=null&&notifications&&IsLoaded&&Opacity>0)
            tray.ShowBalloonTip(2500,"GameHub · "+title,text,System.Windows.Forms.ToolTipIcon.Info);
    }
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static string StartupCommand(){
        string file=Environment.ProcessPath!;
        return "\""+file+"\""+(Path.GetFileNameWithoutExtension(file).Equals("dotnet",StringComparison.OrdinalIgnoreCase)
            ?" \""+Environment.GetCommandLineArgs()[0]+"\"":"");
    }
    void Settings(){
        var colors=Row();
        string[] labels=["Мята","Небо","Сирень","Персик"];
        for(int i=0;i<palette.Length;i++){
            string color=palette[i];
            var swatch=Btn("",()=>{
                db.SetPreference("accent",color);LoadSettings();ShowPage(7);
            },Mint==color?Raised:Panel);
            swatch.Content=Row(new Border{Background=Paint(color),Width=16,Height=16,CornerRadius=new CornerRadius(8)},Gap(8),T(labels[i]+(Mint==color?"  ✓":""),14,White,true));
            colors.Children.Add(swatch);
            colors.Children.Add(Gap(12));
        }
        body.Children.Add(Box(Stack(T("Цвет интерфейса",18,White,true),Gap(),colors)));
        body.Children.Add(Gap());
        var options=Stack(T("Запуск и поведение",18,White,true),Gap(8),Split(T("Полный экран",16,White,true),Btn("F11",()=>FullScreen(!fullScreen))));
        void Toggle(string name,string hint,bool enabled,Action<bool> apply){
            var button=Btn(enabled?"Включено":"Выключено",()=>{apply(!enabled);LoadSettings();ShowPage(7);},enabled?Mint:Raised,enabled?Ink:White);
            button.Background=Paint(Panel);
            button.Content=Row(T(enabled?"Вкл":"Выкл",13,enabled?Mint:Quiet),Gap(12),
                new Border{Width=40,Height=22,CornerRadius=new CornerRadius(11),Background=Paint(enabled?Mint:Raised),Padding=new Thickness(3),
                    Child=new Border{Width=16,Height=16,HorizontalAlignment=enabled?HorizontalAlignment.Right:HorizontalAlignment.Left,CornerRadius=new CornerRadius(8),Background=Paint(enabled?Ink:Quiet)}});
            System.Windows.Automation.AutomationProperties.SetName(button,name+(enabled?" включено":" выключено"));
            button.Width=116;
            options.Children.Add(new Border{Height=1,Background=Paint(Raised),Margin=new Thickness(0,12,0,0)});
            options.Children.Add(Gap(12));options.Children.Add(Split(Stack(T(name,16,White,true),Gap(4),T(hint,13,Quiet)),button));
        }
        try{
        using var key=Registry.CurrentUser.OpenSubKey(RunKey);
        Toggle("Автозапуск","Открывать GameHub при входе в Windows.",key?.GetValue("GameHub") as string==StartupCommand(),on=>{
            using var run=Registry.CurrentUser.CreateSubKey(RunKey);
            if(on)run.SetValue("GameHub",StartupCommand());else run.DeleteValue("GameHub",false);
        });
        }catch(Exception e)when(e is System.Security.SecurityException or UnauthorizedAccessException){
            options.Children.Add(T("Автозапуск недоступен. Windows ограничила доступ к настройкам.",14,Quiet));
        }
        Toggle("Сворачивать в трей","При закрытии окна продолжать учёт времени.",hideOnClose,on=>db.SetPreference("tray",on?"1":"0"));
        Toggle("Всплывающие уведомления","Сообщать о начале и завершении сеансов.",notifications,on=>db.SetPreference("notify",on?"1":"0"));
        Toggle("Автоматический вход","Вход в текущий профиль при запуске GameHub.",db.Remembered,on=>{if(on)db.Remember();else db.Forget();});
        if(db.Admin)Toggle("Копия при выходе","Хранить пять последних копий в папке Backups.",db.Preference("autoBackup","1")=="1",on=>db.SetPreference("autoBackup",on?"1":"0"));
        body.Children.Add(Box(options));WallpaperOptions();
    }
    static Border Avatar(byte[]? image,double size){
        var circle=new Border{Width=size,Height=size,CornerRadius=new CornerRadius(size/2),Background=Paint(Raised)};
        if(image!=null){
            try{circle.Background=new ImageBrush(Decode(image,192)){Stretch=Stretch.UniformToFill};return circle;}
            catch(Exception){ /* Keep a placeholder for damaged images. */ }
        }
        circle.Child=Mark("user",Mint,size*.55);return circle;
    }
}
