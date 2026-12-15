using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Program
{
    [STAThread]
    static int Main(string[] args){
        if(args.Length==1&&args[0]=="--timer-test-child"){System.Threading.Thread.Sleep(3800);return 0;}
        bool test=args.Length==1&&args[0]=="--test";
        try{
            var app=new Application();
            app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("pack://application:,,,/GameHub;component/Theme.xaml")});
            if(test){Test();Hub.TestTray(app);File.WriteAllText("test-result.txt","PASS");return 0;}
            var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GameHub-Practice");
            Directory.CreateDirectory(folder);
            using var wake=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\GameHubPractice.Show");
            using var mutex=new System.Threading.Mutex(true,"Local\\GameHubPractice",out var first);
            if(!first){wake.Set();return 0;}
            using var db=new Store(Path.Combine(folder,"library.sqlite"));
            var hub=new Hub(db);
            hub.EnableTray(app,wake);
            app.Run(hub);return 0;
        }catch(Exception e){
            if(test)File.WriteAllText("test-error.txt",e.ToString());else MessageBox.Show(e.Message,"GameHub");
            return 1;
        }
    }
    static void Test(){
        static void Check(bool ok){if(!ok)throw new Exception("Test failed");}
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".sqlite");
        var pass=Guid.NewGuid().ToString();
        using(var db=new Store(":memory:")){
            db.Enter("Admin",pass,true);Check(db.Admin);
            db.Add("Test","","Arcade");db.Track(1,63);db.Toggle(1);db.Logout();
            db.Enter("User",pass,true);Check(!db.Admin&&db.Games().Count==0);
            try{db.Change(2,true);throw new Exception("Access");}catch(UnauthorizedAccessException){}
            db.Edit(1,"Other","","",null);db.Toggle(1);db.Remove(1);db.Logout();db.Enter("admin",pass,false);db.Change(2,false);
            db.Backup(path);db.Logout();
            try{db.Enter("User",pass,false);throw new Exception("Blocked user");}catch(Exception e)when(e.Message.Contains("заблокирован")){}
        }
        using(var copy=new Store(path)){
            copy.Enter("Admin",pass,false);Check(copy.Games()[0] is {Title:"Test",Star:true,Seconds:63});
            copy.Change(2,false);copy.Change(2,true);copy.Enter("User",pass,false);Check(copy.Admin);
        }
        File.Delete(path);
        using var sample=new Store(":memory:");
        var ui=new Hub(sample);ui.RenderTests();
    }
}
partial class Hub{
    public void RenderTests(){
        void Render(string name){
            var root=(FrameworkElement)Content;
            root.Measure(new Size(1100,680));root.Arrange(new Rect(0,0,1100,680));root.UpdateLayout();
            var target=new RenderTargetBitmap(1100,680,96,96,PixelFormats.Pbgra32);
            target.Render(root);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(target));
            using var file=File.Create(name+".png");encoder.Save(file);
        }
        Render("start");DemoStart();Render("demo");
        var game=db.Games()[0];
        Play(game);
        System.Threading.Thread.Sleep(1100);Tick();
        if(saved<1||db.Games()[0].Seconds!=game.Seconds+saved)throw new Exception("Live save");
        Render("live");ShowPage(2);Render("stats");ShowPage(4);Render("admin");ShowPage(3);Render("profile");ShowPage(1);Render("favorites");Finish(false);
        var exe=Environment.ProcessPath!;
        if(IconReader.Read(exe)==null)throw new Exception("Icon");
        if(!Matches(@"C:\Discord\app-1\Discord.exe",@"C:\Discord\app-2\Discord.exe"))throw new Exception("Discord");
        var discord=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Discord","Discord.exe");
        if(File.Exists(discord))db.Add("Discord",discord,"Общение");
        db.Add("GameHub",exe,"Приложение");
        var probe=db.Games()[0];
        using var child=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe,"--timer-test-child"){UseShellExecute=false})!;
        ShowPage(0);
        Begin(probe,null);
        System.Threading.Thread.Sleep(1200);Tick();
        if(saved<1)throw new Exception("Process detection");
        Render("probe");child.WaitForExit();Tick();
        System.Threading.Thread.Sleep(1100);Tick();
        System.Threading.Thread.Sleep(5100);Tick();
        if(running||db.Games()[0].Seconds is <1 or >6)throw new Exception("Auto stop");
        var picker=SteamDialog();
        var layout=picker.Content;picker.Content=null;
        Content=new System.Windows.Controls.Border{Background=Paint(Ink),Child=(FrameworkElement)layout};Render("picker");
        var sampleList=Stack();
        for(int i=0;i<12;i++)sampleList.Children.Add(new System.Windows.Controls.CheckBox{
            Content="GameHub "+(i+1),Height=36,IsChecked=i%2==0,IsEnabled=i!=2});
        var scroll=new System.Windows.Controls.ScrollViewer{Height=168,Content=sampleList,VerticalScrollBarVisibility=System.Windows.Controls.ScrollBarVisibility.Auto};
        var tip=new System.Windows.Controls.ToolTip{Content="Поиск по названию",HorizontalAlignment=HorizontalAlignment.Left};
        Content=new System.Windows.Controls.Border{Background=Paint(Ink),Padding=new Thickness(24),Child=scroll};
        Render("theme");tip.Style=(Style)Application.Current.FindResource(typeof(System.Windows.Controls.ToolTip));tip.ApplyTemplate();if(tip.Template==null)throw new Exception("Tooltip template");scroll.PageDown();scroll.UpdateLayout();
        if(scroll.VerticalOffset<=0)throw new Exception("Scrolling failed");
        var found=Steam.Scan(Steam.Root);
        if(Steam.Id("steam://rungameid/123 extra")!=0||Steam.Id("steam://rungameid/123")!=123)throw new Exception("Invalid Steam URI");
        foreach(var entry in found){
            if(entry.Exists(db.Games()))throw new Exception("Duplicate Steam ID");
            db.Add(entry.Name,entry.Link,"Steam");
            if(!entry.Exists(db.Games()))throw new Exception("Steam import");
        }
        File.WriteAllText("steam-test.txt","Found "+found.Length+" / banners "+System.Linq.Enumerable.Count(found,e=>Steam.Cover(e.Id)!=null));
        ShowPage(0);Render("steam");
        db.Dispose();
    }
}

