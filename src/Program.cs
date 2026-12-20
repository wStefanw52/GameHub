using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Program
{
    [STAThread]
    static int Main(string[] args){
        if(args.Length==1&&args[0]=="--timer-test-child"){System.Threading.Thread.Sleep(3800);return 0;}
        if(args.Length==1&&args[0]=="--close-test-child"){
            using var form=new System.Windows.Forms.Form{Text="GameHub close test",Opacity=0,ShowInTaskbar=true,ShowIcon=false};
            using var timeout=new System.Windows.Forms.Timer{Interval=15000};
            timeout.Tick+=(_,_)=>form.Close();timeout.Start();
            System.Windows.Forms.Application.Run(form);
            return 0;
        }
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
        // Backup rotation must never inspect or prune anyone else's temp/Backups folder.
        var scratch=Directory.CreateTempSubdirectory("GameHub-test-");
        var path=Path.Combine(scratch.FullName,"library.sqlite");
        var pass=Guid.NewGuid().ToString();
        using(var db=new Store(":memory:")){
            db.Enter("Admin",pass,true);Check(db.Admin);
            db.Customize("Player","Bio",true,null);
            Check(db.Nick=="Player"&&db.Details().away&&db.Details().created!="");
            db.Remember();Check(db.Resume()&&db.Journal().Count==2);
            db.Logout();Check(!db.Resume());db.Enter("Admin",pass,false);
            var shelf=db.CreateShelf("Любимые");
            db.Add("Test","","Arcade");db.Assign(shelf,1,true);db.Describe(1,"Текст");db.Track(1,63);db.Toggle(1);db.Logout();
            db.Enter("User",pass,true);Check(!db.Admin&&db.Games().Count==0);
            Check(db.Shelves().Count==0&&db.Description(1)==""&&db.Members(shelf).Count==0);
            db.Assign(shelf,1,false);db.Describe(1,"Other");db.DropShelf(shelf);
            try{db.ResetPassword(1,pass);throw new Exception("Reset access");}catch(UnauthorizedAccessException){}
            try{db.Change(2,true);throw new Exception("Access");}catch(UnauthorizedAccessException){}
            db.Edit(1,"Other","","",null);db.Toggle(1);db.Remove(1);db.Logout();db.Enter("admin",pass,false);db.Change(2,false);Check(db.Journal()[0].action=="Блокировка");
            var visit=db.StartVisit(1,DateTimeOffset.Now);
            db.SaveVisit(visit,650);db.SaveVisit(visit,650);
            db.Enter("Second",pass,true);
            db.ClearHistory(Array.Empty<long>());
            db.Enter("Admin",pass,false);
            Check(db.Visits(history:true).Count==1);
            db.Info(1,"Аркада",5);db.ShelfArt(shelf,new byte[]{1,2});
            Check(db.RegisteredSince(DateTime.Today)==3&&db.LastLogin(1)!="нет данных");
            db.Trash(1);
            Check(db.Games().Count==0&&db.Games(true).Count==1&&db.GameCount()==0&&db.Visits().Count==0&&db.Starts()==0);
            db.Enter("Second",pass,false);Check(db.Games(true).Count==0&&db.ShelfArt(shelf)==null);
            db.Enter("Admin",pass,false);db.Recover(1);
            Check(db.Games().Single().Seconds==63&&db.Visits().Count==1&&db.Info(1)==("Аркада",5)&&db.Members(shelf).Contains(1));
            db.ClearHistory(Array.Empty<long>());
            Check(db.Visits(history:true).Count==0&&db.Games().Single().Seconds==63);
            db.Backup(path);
            db.Remember();
            db.EditProfile("NewName",pass,null,"Другой ник","О себе",null);
            Check(db.Name=="NewName"&&db.Nick=="Другой ник"&&db.Details().bio=="О себе"&&!db.Remembered);
            db.Profile("NewName",pass,"new-password",null);
            db.Enter("NewName","new-password",false);
            db.Remove(1);Check(db.Visits().Count==0);
            db.Restore(path);Check(db.User==0);
            db.Enter("Admin",pass,false);Check(db.Visits().Single().Millis==650);
            Check(db.Members(shelf).Contains(1)&&db.Description(1)=="Текст");
            db.Logout();
            try{db.Enter("User",pass,false);throw new Exception("Blocked user");}catch(Exception e)when(e.Message.Contains("заблокирован")){}
        }
        using(var copy=new Store(path)){
            copy.Enter("Admin",pass,false);Check(copy.Games()[0] is {Title:"Test",Star:true,Seconds:63});
            copy.Change(2,false);copy.Suspend(2,DateTimeOffset.Now.AddHours(1));
            Check(copy.Suspended(2)!=null);
            try{copy.Enter("User",pass,false);throw new Exception("Suspension");}catch(Exception e)when(e.Message.Contains("заблокирован")){}
            copy.ResetPassword(2,"changed-password");
            copy.ResetPassword(2,pass);
            using(var report=new MemoryStream()){
                copy.ExportPlayers(report);report.Position=0;
                using var book=new System.IO.Compression.ZipArchive(report);
                Check(book.Entries.Count==5);
                foreach(var entry in book.Entries){using var stream=entry.Open();System.Xml.Linq.XDocument.Load(stream);}
            }
            copy.Change(2,false);copy.Change(2,true);
            Check(copy.Journal().Take(2).Select(e=>e.action).SequenceEqual(new[]{"Назначен администратор","Разблокировка"}));
            copy.Enter("User",pass,false);Check(copy.Admin);
            copy.Remember();
        }
        try{
            using var disk=new Store(path);
            var startup=new Hub(disk);
            Check(disk.Name=="User"&&disk.Admin&&disk.Remembered);

            disk.Logout();Check(!disk.Resume());
            disk.Enter("Admin",pass,false);
            var copies=Enumerable.Range(0,7).Select(_=>disk.AutoBackup()!).ToArray();
            Check(!File.Exists(copies[0])&&!File.Exists(copies[1])&&copies.Skip(2).All(File.Exists));
            disk.SetPreference("autoBackup","0");Check(disk.AutoBackup()==null);disk.SetPreference("autoBackup","1");
            using(var checkCopy=new Store(copies[^1])){checkCopy.Enter("Admin",pass,false);Check(checkCopy.Nick=="Player");}
            foreach(var file in copies)File.Delete(file);
            Directory.Delete(Path.Combine(scratch.FullName,"Backups"));
            var snapshot=path+".copy";
            disk.Backup(snapshot);
            using(var legacy=new Microsoft.Data.Sqlite.SqliteConnection("Pooling=False;Data Source="+snapshot)){
                legacy.Open();
                using var cmd=legacy.CreateCommand();
                cmd.CommandText="DROP TABLE profiles;DROP TABLE journal;DROP TABLE avatars;DROP TABLE hidden_visits;DROP TABLE visits;DROP TABLE preferences;";
                cmd.ExecuteNonQuery();
            }
            disk.Remove(1);
            var prior=disk.Restore(snapshot);
            using(var previous=new Store(prior!)){
                previous.Enter("Admin",pass,false);Check(previous.Games().Count==0);
            }
            File.Delete(prior!);
            disk.Enter("Admin",pass,false);Check(disk.Games().Single().Seconds==63&&disk.Visits().Count==0);
            File.Delete(snapshot);
        }finally{File.Delete(path);}
        scratch.Delete();
        using var sample=new Store(":memory:");
        var ui=new Hub(sample);ui.RenderTests();
    }
}
partial class Hub{
    void SeedTestLibrary(){
        if(!db.InMemory)throw new InvalidOperationException("Tests require an isolated database.");
        var password=Guid.NewGuid().ToString();
        db.Enter("Алекс",password,true);
        string[] titles=["Polar Drift","Ember Valley","Blue Horizon","Neon Ridge"];
        string[] genres=["Гонки","Приключения","Симулятор","Аркада"];
        for(int i=0;i<4;i++){db.Add(titles[i],"",genres[i]);var duration=new[]{3120,6210,1490,9610}[i];
            for(int j=0;j<4;j++){
                var visit=db.StartVisit(i+1,DateTimeOffset.Now.AddDays(-((3-j)*4+3-i)).AddSeconds(-duration));
                db.SaveVisit(visit,(j==3?duration-3*(duration/4):duration/4)*1000);
            }}
        db.Toggle(2);db.Toggle(4);
        db.Enter("Мира",password,true);db.Add("Blue Horizon","","Симулятор");db.Track(5,1920);
        db.Enter("Алекс",password,false);ShowPage(5);
    }
    public void RenderTests(){
        static System.Collections.Generic.IEnumerable<T> Find<T>(DependencyObject root) where T:DependencyObject{
            if(root is T match)yield return match;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
                foreach(var element in Find<T>(VisualTreeHelper.GetChild(root,i)))yield return element;
        }
        bool HasText(string text)=>Find<System.Windows.Controls.TextBlock>(body).Any(label=>label.Text==text);
        void CheckMedals(int earned){
            var cells=Find<MedalCell>(body).ToArray();
            if(cells.Length!=(page==ProfileEditorPage?21:6)||!HasText($"{earned} из 21")||cells.Count(c=>System.Windows.Automation.AutomationProperties.GetName(c).EndsWith(" · Получено",StringComparison.Ordinal))!=Math.Min(earned,cells.Length))
                throw new Exception($"Expected {earned} awards, got {awards.Count}");
            var figures=cells.Select(c=>Find<System.Windows.Shapes.Path>(c).Select(p=>p.Data.ToString()).ToArray()).ToArray();
            if(figures.Any(paths=>paths.Length!=3)||figures.Select(paths=>paths[1]).Distinct().Count()<2||figures.Select(paths=>paths[2]).Distinct().Count()<2)
                throw new Exception("Missing medal artwork");
            foreach(var cell in cells){
                if(cell.ActualWidth<24||cell.ActualHeight<30||System.Windows.Automation.AutomationProperties.GetHelpText(cell).Length==0)
                    throw new Exception("Clipped or unnamed medal");
            }
        }
        void Render(string name,int width=1100,int height=680){
            var root=(FrameworkElement)Content;
            root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
            var target=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            target.Render(root);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(target));
            using var file=File.Create(name+".png");encoder.Save(file);
        }
        Render("start");
        Auth(false);Render("login",960,604);
        Auth(true);Render("register",960,604);
        var dialog=Dialog("Запустить игру?",@"D:\Games\Example\Game.exe","Запустить");
        var panel=(FrameworkElement)dialog.Content;dialog.Content=null;
        panel.Width=428;panel.VerticalAlignment=VerticalAlignment.Center;
        Content=new System.Windows.Controls.Border{Background=Paint(Ink),Child=panel};Render("dialog");
        var avatar=File.ReadAllBytes("start.png");
        if(Decode(avatar,192).PixelWidth!=192)throw new Exception("Resize");
        SeedTestLibrary();
        db.Profile(db.Name,"","",avatar);
        db.SetPreference("accent",palette[1]);LoadSettings();
        if(Mint!=palette[1])throw new Exception("Accent");
        db.SetPreference("accent",palette[0]);LoadSettings();db.Profile(db.Name,"","",null);
        if(Core.Select(m=>m.Edge).Distinct().Count()!=6||Core.Select(m=>m.Symbol).Distinct().Count()!=6)throw new Exception("Core artwork");
        int seeded=4+new[]{3,7,30}.Count(n=>streak>=n);
        Render("home");CheckMedals(seeded);
        Render("home-medals",960,604);CheckMedals(seeded);
        if(!carousel.IsEnabled||carousel.Interval!=TimeSpan.FromSeconds(5)||rotate==null)throw new Exception("Carousel timer");
        var hero=body.Children.OfType<System.Windows.Controls.Grid>().First();
        string HeroTitle()=>Find<System.Windows.Controls.TextBlock>(hero).Single(label=>label.FontSize==29).Text;
        var recent=db.Games().OrderByDescending(g=>g.Last).ToArray();
        if(HeroTitle()!=recent[0].Title)throw new Exception("Last game");
        rotate();Render("next");
        if(HeroTitle()!=recent[1].Title)throw new Exception("Auto rotation");
        var jump=Find<System.Windows.Controls.Button>(hero).Single(b=>b.ToolTip as string==recent[3].Title);
        jump.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));hero.UpdateLayout();
        if(HeroTitle()!=recent[3].Title)throw new Exception("Carousel choice");
        db.Add("=1+1","","Стратегия; \"Игра\"");
        using(var export=new StringWriter()){
            WriteCsv(export);
            if(!export.ToString().Contains("\"'=1+1\";\"Стратегия; \"\"Игра\"\"\";0;0;")||export.ToString().Contains("Мира"))
                throw new Exception("CSV escaping");
        }
        db.Remove(db.Games()[0].Id);
        db.Wallpaper(avatar,55);ClearWallpaper();ShowPage(7);Render("wallpaper");
        var loaded=wallpaper;
        ShowPage(3);
        if(loaded==null||wallpaper!=loaded||db.Details().shade!=55)throw new Exception("Profile background");
        db.Wallpaper(null,70);ClearWallpaper();
        ShowPage(8);Render("about");
        if(Find<System.Windows.Controls.PasswordBox>(body).Any()||!Find<System.Windows.Controls.Button>(body).Any(b=>b.Content as string=="Проверить обновления"))throw new Exception("Update controls");
        ShowPage(5);GameDetails(db.Games().First());Render("game-page");
        if(page!=10||running)throw new Exception("Game preview");
        var collection=db.CreateShelf("На выходные");db.Assign(collection,detailId,true);selectedShelf=collection;
        ShowPage(0);Render("collection",960,640);
        db.DropShelf(collection);ShowPage(8);
        if(MedalSet.Length!=21||MedalSet.Select(m=>m.Id).Distinct().Count()!=21||MedalSet.Any(m=>m.Goal<=0))
            throw new Exception("Medal thresholds");
        if(!HasText("GameHub собирает игры и приложения с компьютера и из Steam в одной библиотеке. Он учитывает активные сеансы и время игры, а прогресс достижений показывает на главной и в профиле."))
            throw new Exception("About copy");
        ShowPage(0);Render("library");
        Click("Крупные карточки");Render("compact",960,640);
        Click("Мелкие карточки");Render("large");
        FullScreen(true);
        if(!fullScreen||titleBar?.Visibility!=Visibility.Collapsed)throw new Exception("Fullscreen");
        FullScreen(false);
        if(fullScreen||titleBar?.Visibility!=Visibility.Visible)throw new Exception("Restore window");
        var oldCards=db.Games();
        var card=oldCards[0];
        db.Info(card.Id,"Тестовый жанр",4);
        ShowPage(0);Render("genre-set");
        var genreButton=Find<System.Windows.Controls.Button>(body).First(b=>b.ToolTip as string=="Все жанры");
        if(genreButton.Content==null)throw new Exception("Genre filter");
        foreach(var label in new[]{"Все жанры","Все платформы","Все категории"}){
            var selector=Find<System.Windows.Controls.Button>(body).Single(b=>b.ToolTip as string==label);
            var menu=(System.Windows.Controls.ContextMenu)selector.Tag;
            menu.IsOpen=true;
            try{
                menu.UpdateLayout();
                if(menu.ActualWidth<150||!Find<System.Windows.Controls.TextBlock>(menu).Any(t=>t.Text==label))
                    throw new Exception("Dropdown layout: "+label);
                var pixels=new RenderTargetBitmap((int)Math.Ceiling(menu.ActualWidth),(int)Math.Ceiling(menu.ActualHeight),96,96,PixelFormats.Pbgra32);
                pixels.Render(menu);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(pixels));
                using var output=File.Create("dropdown-"+label+".png");png.Save(output);
            }finally{menu.IsOpen=false;}
        }
        var genres=(System.Windows.Controls.ContextMenu)genreButton.Tag;
        ((System.Windows.Controls.MenuItem)genres.Items[1]).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        Render("filtered",960,640);
        if(Find<System.Windows.Controls.Border>(body).Count(b=>b.ContextMenu!=null)!=1)throw new Exception("Genre selection");
        ShowPage(0);Render("clear-filter");
        db.Info(card.Id,"",0);
        if(!Find<System.Windows.Controls.Border>(body).Any(b=>b.ContextMenu?.Items.Count==5))throw new Exception("Card menu");
        File.WriteAllText("search-result.txt",Discover().Count.ToString());
        var game=db.Games()[0];
        var other=db.Games()[1];Play(game);Play(other);
        System.Threading.Thread.Sleep(1100);Tick();
        long saved=sessions[game.Id].SavedMs/1000;
        if(sessions.Count!=2||sessions[other.Id].SavedMs<1000||saved<1||db.Games()[0].Seconds!=game.Seconds+saved)throw new Exception("Live save");
        ShowPage(0);Render("live");
        if(Find<System.Windows.Controls.TextBlock>(body).Count(t=>t.Text==Clock(saved))<1)
            throw new Exception("Live time on returning to library");
        ShowPage(6);Render("history");
        var beforeClear=db.Visits().Count;
        db.ClearHistory(sessions.Values.Select(s=>s.Visit));
        if(db.Visits(history:true).Count!=2||db.Visits().Count!=beforeClear)throw new Exception("History and active sessions");
        ShowPage(7);Render("settings");
        Play(other);
        if(sessions.Count!=1||!sessions.ContainsKey(game.Id)||db.Games()[1].Seconds<=other.Seconds)throw new Exception("Separate stop");
        if(Overlap(900,200,1000,2000)!=100)throw new Exception("Midnight");
        var menuNames=Find<System.Windows.Controls.Button>((FrameworkElement)Content)
            .Select(b=>System.Windows.Automation.AutomationProperties.GetName(b)).ToArray();
        if(menuNames.Contains("Уведомления")||!menuNames.Contains("История"))throw new Exception("History navigation");
        ShowPage(2);Render("stats");
        ((System.Windows.Controls.ScrollViewer)body.Parent).ScrollToBottom();Render("calendar");
        period=1;ShowPage(2);Render("month");ShowPage(4);Render("admin");
        using(var report=File.Create("players.xlsx"))db.ExportPlayers(report);
        ShowPage(3);Render("profile");
        Render("profile-medals",960,680);
        if(!HasText("Витрина достижений"))throw new Exception("Profile showcase");
        if(!HasText("В игре   ·   "+game.Title))throw new Exception("Profile status");
        System.Threading.Thread.Sleep(1100);Tick();Play(game);Render("profile-ended");
        if(running||!HasText("В сети")||!HasText(Clock(db.Games().Sum(g=>g.Seconds))))
            throw new Exception("Final profile total");
        db.ClearHistory(Array.Empty<long>());
        db.StartVisit(game.Id,DateTimeOffset.Now);
        ShowPage(5);Render("single");
        if(rotate!=null||carousel.IsEnabled)throw new Exception("Single game must not rotate");
        ShowPage(1);Render("favorites");Finish(false);
        var exe=Environment.ProcessPath!;
        if(IconReader.Read(exe)==null)throw new Exception("Icon");
        if(!Matches(@"C:\Discord\app-1\Discord.exe",@"C:\Discord\app-2\Discord.exe"))throw new Exception("Discord");
        var discord=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Discord","Discord.exe");
        if(File.Exists(discord))db.Add("Discord",discord,"Общение");
        db.Add("GameHub",exe,"Приложение");
        var probe=db.Games()[0];
        using var child=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe,(Path.GetFileNameWithoutExtension(exe)=="dotnet"?"\""+Environment.GetCommandLineArgs()[0]+"\" ":"")+"--timer-test-child"){UseShellExecute=false})!;
        ShowPage(0);
        Begin(probe,child);
        System.Threading.Thread.Sleep(1200);Tick();
        if(sessions[probe.Id].SavedMs<1000)throw new Exception("Process detection");
        Render("probe");child.WaitForExit();Tick();
        System.Threading.Thread.Sleep(1100);Tick();
        System.Threading.Thread.Sleep(5100);Tick();
        if(running||db.Games()[0].Seconds is <1 or >6)throw new Exception("Auto stop");
        var prefix=Path.GetFileNameWithoutExtension(exe)=="dotnet"?"\""+Environment.GetCommandLineArgs()[0]+"\" ":"";
        using(var window=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe,prefix+"--close-test-child"){UseShellExecute=false})!){
            if(!System.Threading.SpinWait.SpinUntil(()=>{window.Refresh();return window.MainWindowHandle!=IntPtr.Zero;},6000))throw new Exception("Test window missing");
            Play(game);
            Begin(db.Games().Single(x=>x.Id==probe.Id),System.Diagnostics.Process.GetProcessById(window.Id));
            Play(probe);
            if(sessions.ContainsKey(probe.Id)||!window.WaitForExit(4000)||window.ExitCode==0)throw new Exception("Window did not close");
            Tick();
            if(sessions.ContainsKey(probe.Id)||!sessions.ContainsKey(game.Id))throw new Exception("Independent close");
            Finish(false);
        }
        var steamSession=new Session(probe with {Path="steam://rungameid/100"},null,false){SteamFolder=@"C:\Games\Test\"};
        if(!BelongsToSession(steamSession,@"C:\Games\Test\Game.exe")||
            BelongsToSession(steamSession,@"C:\Games\Test2\Game.exe")||
            BelongsToSession(steamSession,@"C:\Games\Test\steam.exe"))throw new Exception("Steam isolation");
        var tracked=TrackedIds(730,new StringReader("AppID 730 adding PID 1 as a tracked process\nAppID 730 no longer tracking PID 1\nAppID 730 adding PID 2 as a tracked process\nAppID 7300 adding PID 9"));
        if(!tracked.SetEquals(new[]{2}))throw new Exception("Steam PID handoff");
        if(prefix==""){
            var sandbox=Directory.CreateTempSubdirectory("GameHub-Steam-");
            var bin=Directory.CreateDirectory(Path.Combine(sandbox.FullName,"game","bin","win64"));
            var probeFiles=new[]{"game-test.exe","helper-test.exe","steam.exe"}.Select(n=>Path.Combine(bin.FullName,n)).ToArray();
            var children=new System.Collections.Generic.List<System.Diagnostics.Process>();
            try{
                foreach(var file in probeFiles)File.Copy(exe,file);
                foreach(var file in probeFiles)children.Add(System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file,"--close-test-child"){UseShellExecute=false})!);
                steamSession.SteamFolder=sandbox.FullName+Path.DirectorySeparatorChar;
                if(!System.Threading.SpinWait.SpinUntil(()=>GameImages(steamSession).Count==2,5000))throw new Exception("Steam path discovery");
                if(!TerminateSession(steamSession)||children[2].HasExited||children.Take(2).Any(p=>!p.WaitForExit(2000)||p.ExitCode==0))
                    throw new Exception("Steam game processes and client isolation");
            }finally{
                foreach(var childProcess in children){
                    if(!childProcess.HasExited)childProcess.Kill();
                    childProcess.WaitForExit();childProcess.Dispose();
                }
                foreach(var file in probeFiles)File.Delete(file);
                bin.Delete();bin.Parent!.Delete();bin.Parent!.Parent!.Delete();sandbox.Delete();
            }
        }
        if(prefix==""){
            var dir=Directory.CreateTempSubdirectory("GameHub-close-");
            var copy=Path.Combine(dir.FullName,"TrayProbe.exe");
            try{
                File.Copy(exe,copy);
                using var background=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(copy,"--timer-test-child"){UseShellExecute=false})!;
                var fixture=probe with {Path=copy};
                Play(game);
                Begin(fixture,null);
                EndAll();
                if(running||!background.WaitForExit(2000)||background.ExitCode==0)throw new Exception("Background close failed");
            }finally{File.Delete(copy);dir.Delete();}
        }
        var desktop=Shortcuts.List();
        var resolved=0;
        foreach(var item in desktop){
            try{
                var target=Shortcuts.Resolve(item.File);
                if(target.Path.Length>0)resolved++;
            }catch(Exception e){File.AppendAllText("shortcut-errors.txt",item.Title+" "+e.Message+Environment.NewLine);}
        }
        File.WriteAllText("desktop-test.txt",$"{desktop.Length} entries, {resolved} resolved, {desktop.Count(x=>x.Source=="Общий")} shared");
        var chooser=GamePicker();
        if(chooser.InitialDirectory!="shell:Desktop"||chooser.DereferenceLinks||
            !chooser.Filter.Contains("*.exe;*.lnk;*.url"))throw new Exception("Native desktop picker");
        File.WriteAllText("example.url","[InternetShortcut]\nURL=steam://rungameid/588650");
        if(Steam.Id(Shortcuts.Resolve("example.url").Path)!=588650)throw new Exception("Steam shortcut");
        File.WriteAllText("example.url","[InternetShortcut]\nURL=https://example.com/game");
        if(!Shortcuts.Resolve("example.url").External)throw new Exception("Web shortcut");
        var originalCount=db.Games().Count;
        File.WriteAllText("example-steam.url","[InternetShortcut]\nURL=steam://rungameid/123456789");
        ImportFiles(new[]{Path.GetFullPath("example.url"),Path.GetFullPath("example.url"),
            Path.GetFullPath("example-steam.url"),Path.GetFullPath("missing.exe"),Path.GetFullPath("start.png")});
        if(db.Games().Count!=originalCount+2||Steam.Id(db.Games()[0].Path)!=123456789)throw new Exception("Multi drop");
        foreach(var added in db.Games().Take(2))db.Remove(added.Id);
        File.Delete("example-steam.url");
        File.Delete("example.url");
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
        if(db.Games().Count>12){
            libraryPage=1;ShowPage(0);
            if(libraryPage!=1)throw new Exception("Pagination");
        }
        Finish(false);
        toastTimer.Stop();lastNotice="";
        foreach(var fixture in db.Games())db.Remove(fixture.Id);
        var windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string[] names=["Файловый менеджер","Блокнот","Терминал","Игра «Аркада»","Песочница","Шестой сеанс"];
        string[] paths=[Path.Combine(windows,"explorer.exe"),Path.Combine(windows,"System32","notepad.exe"),
            Path.Combine(windows,"System32","cmd.exe"),"",exe,Path.Combine(windows,"System32","mspaint.exe")];
        for(int i=0;i<names.Length;i++)db.Add(names[i],paths[i],"Приложение");
        foreach(var fixture in db.Games().OrderBy(g=>g.Id))Begin(fixture with {Path=""},null);
        ShowPage(5);Render("six-sessions",960,604);
        var sessionPanel=sideScroll!;
        if(sessionHeading?.Text!="Сеансы · 6"||!Find<System.Windows.Controls.Button>(body).Any(b=>b.Content as string=="Сейчас запущено: 6"))
            throw new Exception("Six-session count");
        var cards=body.Children.OfType<System.Windows.Controls.Grid>().First();
        if(Find<System.Windows.Controls.Button>(cards).Count(b=>System.Windows.Automation.AutomationProperties.GetName(b).StartsWith("Игра "))!=5)
            throw new Exception("Carousel must remain five slides");
        var last=Find<System.Windows.Controls.TextBlock>(sessionPanel).Single(t=>t.Text==names[^1]);
        var endAll=Find<System.Windows.Controls.Button>(sessionPanel).Single(b=>b.Content as string=="Завершить все");
        if(sessionPanel.ScrollableHeight<=0)throw new Exception("Sidebar did not scroll");
        sessionPanel.ScrollToBottom();Render("six-scrolled",960,604);
        double y=last.TransformToAncestor(sessionPanel).Transform(new Point(0,last.ActualHeight)).Y;
        double end=endAll.TransformToAncestor(sessionPanel).Transform(new Point(0,endAll.ActualHeight)).Y;
        if(sessionPanel.VerticalOffset<=0||y<0||y>sessionPanel.ActualHeight||end>sessionPanel.ActualHeight)
            throw new Exception("Last session clipped by footer");
        EndSession(sessions.Values.Last());Render("five-sessions",960,604);
        if(sessionHeading?.Text!="Сеансы · 5"||!Find<System.Windows.Controls.Button>(body).Any(b=>b.Content as string=="Сейчас запущено: 5"))
            throw new Exception("Session count updates");
        EndAll();ShowPage(3);Render("status");
        var status=Find<System.Windows.Controls.Button>(body).Single(b=>System.Windows.Automation.AutomationProperties.GetName(b).StartsWith("Статус: "));
        status.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        if(!db.Details().away||!HasText("Отошёл"))throw new Exception("Profile away status");
        status.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        if(db.Details().away||!HasText("В сети"))throw new Exception("Profile online status");
        void Click(string caption){
            var button=Find<System.Windows.Controls.Button>(body).Single(b=>(b.Content as string==caption
                ||System.Windows.Automation.AutomationProperties.GetName(b)==caption));
            button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        }
        System.Windows.Controls.TextBox FieldNamed(string name)=>Find<System.Windows.Controls.TextBox>(body)
            .Single(field=>System.Windows.Automation.AutomationProperties.GetName(field)==name);
        int windowsBefore=Application.Current.Windows.Count;
        var prior=db.Details();var originalLogin=db.Name;
        db.Profile(db.Name,"","",avatar);
        db.Customize(prior.nick,prior.bio,prior.away,avatar);
        ShowPage(3);Render("profile-original");
        Click("Редактировать профиль");Render("editor-basic",960,604);
        if(page!=ProfileEditorPage||Application.Current.Windows.Count!=windowsBefore)throw new Exception("Profile editor opened a second window");
        FieldNamed("Никнейм").Text="Черновик";
        Click("Аватар");Render("editor-avatar",960,604);Click("Убрать аватар");
        Click("Фон");Render("editor-banner",960,604);Click("Вернуть стандартный");
        Click("Достижения");Render("all-medals",1100,740);CheckMedals(awards.Count);
        Click("Пароль");Render("editor-password",960,640);
        if(Application.Current.Windows.Count!=windowsBefore)throw new Exception("Unexpected password window");
        Click("Основное");
        if(FieldNamed("Никнейм").Text!="Черновик")throw new Exception("Draft lost on section change");
        Click("Отмена");
        if(page!=3||db.Details()!=prior||!db.Picture(true)!.SequenceEqual(avatar)||!db.Avatar()!.SequenceEqual(avatar))
            throw new Exception("Cancelled profile saved");
        Render("profile-cancelled");Click("Редактировать профиль");Render("editor-again");
        FieldNamed("Никнейм").Text="Новый ник";
        FieldNamed("О себе").Text="Игрок в GameHub";
        FieldNamed("Логин").Text="Новый логин";
        Click("Сохранить");
        if(page!=ProfileEditorPage||db.Name!=originalLogin||db.Details()!=prior||!HasText("Проверьте имя и пароль."))
            throw new Exception("Login changed without current password");
        FieldNamed("Логин").Text=originalLogin;
        Click("Аватар");Click("Убрать аватар");
        Click("Фон");Click("Вернуть стандартный");
        Click("Сохранить");Render("profile-saved");
        if(page!=3||db.Nick!="Новый ник"||db.Details().bio!="Игрок в GameHub"||db.Name!=originalLogin||db.Avatar()!=null||db.Picture(true)!=null
            ||Application.Current.Windows.Count!=windowsBefore)
            throw new Exception("Save profile and return");
        Click("Редактировать профиль");Render("editor-back");
        FieldNamed("Никнейм").Text="Не сохранять";
        Click("‹  К профилю");
        if(page!=3||db.Nick!="Новый ник")throw new Exception("Back button saved draft");
        toastTimer.Stop();lastNotice="";
        ShowPage(7);Render("settings-before");
        var settings=Find<System.Windows.Controls.ScrollViewer>((DependencyObject)Content).Single(s=>ReferenceEquals(s.Content,body));
        settings.ScrollToBottom();Render("settings-slider");
        var slider=Find<System.Windows.Controls.Slider>(body).Single();
        var track=slider.Template.FindName("PART_Track",slider) as System.Windows.Controls.Primitives.Track;
        if(track==null||track.Thumb.Width!=18||track.Thumb.Height!=18||track.ValueFromDistance(12,0)<=0)
            throw new Exception("Slider layout or pointer");
        double initial=slider.Value;
        System.Windows.Controls.Slider.IncreaseSmall.Execute(null,slider);
        if(slider.Value!=initial+slider.SmallChange)throw new Exception("Slider key command");
        track.Thumb.RaiseEvent(new System.Windows.Controls.Primitives.DragDeltaEventArgs(12,0));
        if(slider.Value<=initial+slider.SmallChange)throw new Exception("Slider drag command");
        var playerPass=Guid.NewGuid().ToString();db.Enter("Проверка медалей",playerPass,true);
        ShowPage(5);Render("empty-medals",960,604);CheckMedals(0);
        ShowPage(0);Render("empty-library");
        if(page!=0||running)throw new Exception("Empty library");
        ShowPage(3);Render("empty-profile-medals",960,680);if(!HasText("0 из 21"))throw new Exception("Empty showcase");
        db.Add("Проверка времени","","Игра");
        var threshold=db.Games().Single();db.Track(threshold.Id,3599);
        ShowPage(5);Begin(db.Games().Single(),null);
        Render("before-live-medal",960,604);CheckMedals(1);
        var progressing=sessions[threshold.Id];
        SaveTime(progressing,1000);UpdateTime();
        if(activity.Values.Sum()!=1000||!lastNotice.Contains("1 час")||toast?.Visibility!=Visibility.Visible)throw new Exception("Live calendar or notification");
        Render("after-live-medal",960,604);CheckMedals(2);
        ShowPage(3);Render("profile-live-medal",960,680);
        Click("Редактировать профиль");Click("Достижения");Render("editor-live",960,680);CheckMedals(2);
        void PinFirst()=>Find<MedalCell>(body).First().RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(
            System.Windows.Input.Mouse.PrimaryDevice,0,System.Windows.Input.MouseButton.Left){RoutedEvent=UIElement.MouseLeftButtonUpEvent});
        PinFirst();Click("Отмена");
        if(pins.Count!=0)throw new Exception("Draft saved on cancel");
        Click("Редактировать профиль");Click("Достижения");Render("select-medal");PinFirst();Click("Пароль");Render("password-input");
        var fields=Find<System.Windows.Controls.PasswordBox>(body).Where(f=>System.Windows.Automation.AutomationProperties.GetName(f)!="Текущий пароль для смены логина").ToArray();
        fields[0].Password=playerPass;fields[1].Password="new-password";fields[2].Password="wrong";
        Click("Сохранить");
        if(page!=ProfileEditorPage||pins.Count!=0)throw new Exception("Password mismatch");
        fields[2].Password="new-password";Click("Сохранить");Render("pinned");
        if(page!=3||!HasText("Первый запуск"))throw new Exception("Showcase not saved");
        EndAll();db.Logout();db.Enter("Проверка медалей","new-password",false);ShowPage(5);
        if(!pins.Contains("launch")||db.Awards().Count!=2)throw new Exception("Saved awards");
        var midnight=new DateTimeOffset(DateTime.Today);
        var split=DayTotals([new Visit(1,1,"",midnight.AddSeconds(-5),12000)]);
        if(split[DateTime.Today]!=7000||split[DateTime.Today.AddDays(-1)]!=5000||Streak(split,DateTime.Today)!=2)throw new Exception("Calendar split");
        EndAll();
        db.Dispose();
    }
}
