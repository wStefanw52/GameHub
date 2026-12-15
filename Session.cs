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
        if(g.Path!=""){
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
        string time=Clock(saved);
        if(sessionLabel!=null)sessionLabel.Text=time;
        Title="GameHub   /   "+active.Title+"   ·   "+time;
        refreshTime?.Invoke(initial+saved);
    }
    void Tick(){
        if(active==null)return;
        try{
            long now=clock.ElapsedMilliseconds/1000;
            if(now<=saved)return;
            if(active.Path!="" && launched is not {HasExited:false} && !Found(active.Path)){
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
        SaveTime(missingAt??clock.ElapsedMilliseconds/1000);
        pulse.Stop();clock.Stop();launched?.Dispose();launched=null;
        active=null;sessionLabel=null;refreshTime=null;Title="GameHub   /   0.3";
        if(redraw)ShowPage(page);
    }
}
