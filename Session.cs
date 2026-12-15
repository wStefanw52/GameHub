using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Hub
{
    readonly DispatcherTimer pulse=new(){Interval=TimeSpan.FromMilliseconds(200)};
    readonly Stopwatch clock=new();
    Game? active;
    Process? launched;
    bool waitingSteam;
    long nextSteamCheck;
    bool running=>active!=null;
    long saved,initial;
    long? missingAt;
    TextBlock? sessionLabel;
    Action<long>? refreshTime;
    static readonly int sessionId=Process.GetCurrentProcess().SessionId;
    static string Clock(long seconds)=>$"{seconds/3600:00}:{seconds/60%60:00}:{seconds%60:00}";

    // Match the exact executable, including an already running single-instance app.
    // Discord can switch between versioned app-* folders on update.
    static string? DiscordRoot(string file){
        var parent=Path.GetDirectoryName(file);
        if(parent==null)return null;
        if(Path.GetFileName(parent).StartsWith("app-",StringComparison.OrdinalIgnoreCase))
            parent=Path.GetDirectoryName(parent);
        var folder=Path.GetFileName(parent);
        return folder?.ToLowerInvariant() is "discord" or "discordptb" or "discordcanary" ? parent:null;
    }
    static bool Matches(string path,string candidate){
        if(path.Equals(candidate,StringComparison.OrdinalIgnoreCase))return true;
        var root=DiscordRoot(path);
        return root!=null && root.Equals(DiscordRoot(candidate),StringComparison.OrdinalIgnoreCase)
            && Path.GetFileNameWithoutExtension(candidate).Equals(Path.GetFileName(root),StringComparison.OrdinalIgnoreCase);
    }
    static bool Found(string path){
        string name=Path.GetFileNameWithoutExtension(path);
        var root=DiscordRoot(path);
        if(root!=null)name=Path.GetFileName(root);
        bool found=false;
        foreach(var p in Process.GetProcessesByName(name)){
            using(p){
                try{
                    if(!found && p.Id!=Environment.ProcessId && p.SessionId==sessionId &&
                       p.MainModule?.FileName is string file && Matches(path,file))found=true;
                }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            }
        }
        return found;
    }
    void Play(Game g){
        if(active?.Id==g.Id){Finish(true);return;}
        if(running)throw new Exception("Сначала остановите учёт текущего сеанса.");
        Process? process=null;
        var appId=Steam.Id(g.Path);
        if(appId!=0){
            bool start=!Steam.Running(appId);
            if(start){
                using var steam=Process.Start(new ProcessStartInfo(g.Path){UseShellExecute=true});
            }
            waitingSteam=start;nextSteamCheck=1;
        }
        else if(g.Path!=""){
            if(!Path.GetExtension(g.Path).Equals(".exe",StringComparison.OrdinalIgnoreCase))throw new Exception("Выберите файл .exe в настройках карточки.");
            if(!Found(g.Path)){
                if(!File.Exists(g.Path))throw new Exception("Файл не найден. Нажмите карандаш и выберите новый путь.");
                if(MessageBox.Show("Запустить выбранный файл?\n"+g.Path,g.Title,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                var info=new ProcessStartInfo(g.Path){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(g.Path)!};
                if(DiscordRoot(g.Path) is string root && Path.GetFileName(g.Path).Equals("Update.exe",StringComparison.OrdinalIgnoreCase)){
                    info.ArgumentList.Add("--processStart");info.ArgumentList.Add(Path.GetFileName(root)+".exe");
                }
                process=Process.Start(info)??throw new Exception("Не удалось запустить приложение.");
            }
        }
        Begin(g,process);
    }
    void Begin(Game g,Process? process){
        active=g;launched=process;initial=g.Seconds;saved=0;missingAt=null;
        clock.Restart();pulse.Start();ShowPage(page);
    }
    void SaveTime(long elapsed){
        if(active==null||elapsed<=saved)return;
        db.Track(active.Id,elapsed-saved);
        saved=elapsed;
    }
    void UpdateTime(){
        if(active==null)return;
        if(waitingSteam){
            if(sessionLabel!=null)sessionLabel.Text="Запуск Steam";
            return;
        }
        string time=Clock(saved);
        if(tray!=null)tray.Text="GameHub · Сеанс "+time;
        if(sessionLabel!=null)sessionLabel.Text=time;
        Title="GameHub   /   "+active.Title+"   ·   "+time;
        refreshTime?.Invoke(initial+saved);
    }
    void Tick(){
        if(active==null)return;
        try{
            long now=clock.ElapsedMilliseconds/1000;
            if(now<=saved)return;
            uint id=Steam.Id(active.Path);
            bool steamAlive=false;
            if(id!=0){
                if(now<nextSteamCheck)return;
                nextSteamCheck=now+1;
                steamAlive=Steam.Running(id);
                if(waitingSteam){
                    if(steamAlive){waitingSteam=false;clock.Restart();nextSteamCheck=1;ShowPage(page);}
                    else if(now>=180){Finish(true);MessageBox.Show("Steam не подтвердил запуск игры. Проверьте клиент и повторите запуск из библиотеки.","GameHub");}
                    return;
                }
            }
            if(id!=0?!steamAlive:active.Path!="" && launched is not {HasExited:false} && !Found(active.Path)){
                missingAt??=now;
                // Allow a launcher to hand off without charging the waiting period.
                if(now-missingAt>=5)Finish(true);
                return;
            }
            missingAt=null;
            SaveTime(now);UpdateTime();
        }catch(Exception e){
            pulse.Stop();
            MessageBox.Show("Учёт приостановлен. "+e.Message,"GameHub");
            if(active!=null)pulse.Start();
        }
    }
    void Finish(bool redraw){
        if(active==null)return;
        if(!waitingSteam)SaveTime(missingAt??clock.ElapsedMilliseconds/1000);
        waitingSteam=false;
        pulse.Stop();clock.Stop();launched?.Dispose();launched=null;
        active=null;sessionLabel=null;refreshTime=null;Title="GameHub   /   0.4.3";
        if(tray!=null)tray.Text="GameHub";
        if(redraw)ShowPage(page);
    }
}
