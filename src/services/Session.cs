using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Hub
{
    readonly DispatcherTimer pulse=new(){Interval=TimeSpan.FromMilliseconds(200)};
    sealed class Session(Game game,Process? process,bool waiting){
        public readonly Game Game=game;
        public readonly Process? Process=process;
        public readonly Stopwatch Clock=Stopwatch.StartNew();
        public bool Waiting=waiting;
        public DateTimeOffset Started;
        public long Visit, SavedMs, NextCheck;
        public long? Missing;
        public string? SteamFolder;
    }
    readonly Dictionary<long,Session> sessions=new();
    readonly Dictionary<long,TextBlock> timers=new();
    readonly Dictionary<long,Action<long>> counters=new();
    bool running=>sessions.Count>0;
    bool ticking;
    Action? refreshStats;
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
        if(sessions.TryGetValue(g.Id,out var live)){EndSession(live);return;}
        if(g.Path==""&&!db.InMemory)throw new Exception("Выберите файл игры в настройках карточки.");
        LaunchTarget? link=null;
        if(!Shortcuts.Web(g.Path)&&g.Path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)){
            link=Shortcuts.Resolve(g.Path);
            g=g with {Path=link.Path};
        }
        if(Shortcuts.Web(g.Path)||link?.External==true){
            if(!Prompt("Открыть "+g.Title+"?",g.Path+"\nWindows откроет ярлык без учёта времени.","Открыть"))return;
            using var external=Process.Start(new ProcessStartInfo(g.Path){UseShellExecute=true});
            return;
        }
        if(g.Path!=""&&sessions.Values.Any(x=>Matches(g.Path,x.Game.Path)))
            throw new Exception("Учёт этого приложения уже идёт. Откройте «Историю», чтобы посмотреть время.");
        bool waiting=false;
        Process? process=null;
        var appId=Steam.Id(g.Path);
        if(appId!=0){
            bool start=!Steam.Running(appId);
            if(start){
                using var steam=Process.Start(new ProcessStartInfo(g.Path){UseShellExecute=true});
            }
            waiting=start;
        }
        else if(g.Path!=""){
            if(!Path.GetExtension(g.Path).Equals(".exe",StringComparison.OrdinalIgnoreCase))throw new Exception("Выберите файл .exe в настройках карточки.");
            if(!Found(g.Path)||!string.IsNullOrWhiteSpace(link?.Arguments)){
                if(!File.Exists(g.Path))throw new Exception("Файл не найден. Нажмите карандаш и выберите новый путь.");
                if(!Prompt("Запустить "+g.Title+"?",link?.Description??g.Path,"Запустить"))return;
                if(sessions.ContainsKey(g.Id))return;
                var info=new ProcessStartInfo(g.Path){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(g.Path)!};
                if(Directory.Exists(link?.Directory))info.WorkingDirectory=link.Directory;
                if(!string.IsNullOrWhiteSpace(link?.Arguments))info.Arguments=link.Arguments;
                else if(DiscordRoot(g.Path) is string root && Path.GetFileName(g.Path).Equals("Update.exe",StringComparison.OrdinalIgnoreCase)){
                    info.ArgumentList.Add("--processStart");info.ArgumentList.Add(Path.GetFileName(root)+".exe");
                }
                process=Process.Start(info)??throw new Exception("Не удалось запустить приложение.");
            }
        }
        Begin(g,process,waiting);
    }
    void Begin(Game g,Process? process,bool waiting=false){
        var s=new Session(g,process,waiting);
        if(!waiting)StartTracking(s);
        sessions.Add(g.Id,s);
        pulse.Start();ShowPage(page);
    }
    void StartTracking(Session s){
        s.Clock.Restart();
        s.Started=DateTimeOffset.Now;
        s.Visit=db.StartVisit(s.Game.Id,s.Started);
        s.Waiting=false;s.NextCheck=1000;
        Notify("Начат сеанс",s.Game.Title);
    }
    void SaveTime(Session s,long ms){
        if(ms<=s.SavedMs)return;
        db.SaveVisit(s.Visit,ms);
        long previous=s.SavedMs;
        s.SavedMs=ms;
        RecordProgress(s,previous);
    }
    void UpdateTime(){
        foreach(var s in sessions.Values){
            var seconds=s.SavedMs/1000;
            if(timers.TryGetValue(s.Game.Id,out var t))t.Text=s.Waiting?"Запуск Steam":Clock(seconds);
            if(counters.TryGetValue(s.Game.Id,out var update))update(s.Game.Seconds+seconds);
        }

        refreshStats?.Invoke();
        refreshCalendar?.Invoke();
        Title=running?$"GameHub   /   Сеансов: {sessions.Count}":"GameHub   /   "+VersionLabel;
        if(tray!=null)tray.Text=running?$"GameHub · Сеансов: {sessions.Count}":"GameHub";
    }
    void Tick(){
        if(!running||ticking)return;
        ticking=true;
        try{
            bool redraw=false,changed=false;
            foreach(var s in sessions.Values.ToArray()){
                long now=s.Clock.ElapsedMilliseconds;
                if(now<s.NextCheck)continue;
                s.NextCheck=(now/1000+1)*1000;
                var id=Steam.Id(s.Game.Path);
                if(s.Waiting){
                    if(Steam.Running(id)){StartTracking(s);redraw=true;}
                    else if(now>=180000){Stop(s);Notify("Steam не подтвердил запуск",s.Game.Title);redraw=true;}
                    continue;
                }
                bool alive=id!=0?Steam.Running(id):s.Game.Path==""||s.Process is {HasExited:false}||Found(s.Game.Path);
                if(!alive){
                    s.Missing??=EndTime(s,now);
                    if(now-s.Missing>=5000){Stop(s);redraw=true;}
                    continue;
                }
                s.Missing=null;
                SaveTime(s,now);changed=true;
            }
            if(redraw)SessionsChanged();
            else if(changed)UpdateTime();
        }catch(Exception e){
            pulse.Stop();
            Prompt("Не удалось обновить время",e.Message);
            if(running)pulse.Start();
        }finally{ticking=false;}
    }
    static long EndTime(Session s,long now){
        if(s.Process is {HasExited:true} p){
            try{
                long end=now-(long)(DateTime.UtcNow-p.ExitTime.ToUniversalTime()).TotalMilliseconds;
                if(end>=s.SavedMs)return Math.Min(now,end);
            }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        }
        return now;
    }
    // Only manual session controls terminate processes. Logout and exit only save time.
    void EndSession(Session s)=>EndSelected(new[]{s});
    void EndAll()=>EndSelected(sessions.Values.ToArray());
    void EndSelected(Session[] selected){
        var failed=new List<string>();
        foreach(var s in selected){
            if(!sessions.TryGetValue(s.Game.Id,out var current)||current!=s)continue;
            bool closed=true;
            if(!s.Waiting&&s.Game.Path!=""){
                try{closed=TerminateSession(s);}
                catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException){
                    closed=false;
                }
            }
            Stop(s);
            if(!closed)failed.Add(s.Game.Title);
        }
        SessionsChanged();
        if(failed.Count>0)Notify("Учёт остановлен. Проверьте закрытие приложений",string.Join(", ",failed));
    }
    static bool TerminateSession(Session s){
        var path=s.Game.Path;
        uint app=Steam.Id(path);
        if(app!=0){
            if(!Steam.Running(app))return true;
            var folder=Steam.Scan(Steam.Root).FirstOrDefault(entry=>entry.Id==app)?.Folder;
            if(folder==null)return false;
            s.SteamFolder=Path.GetFullPath(folder)+Path.DirectorySeparatorChar;
        }
        // Never enumerate other instances of the launcher or its shared test host.
        if(path.Equals(Environment.ProcessPath,StringComparison.OrdinalIgnoreCase)){
            if(s.Process is not {HasExited:false} child||child.Id==Environment.ProcessId)return false;
            child.Kill();return true;
        }
        var targets=Remaining(s);
        try{
            if(targets.Count==0){
                if(s.Process is {HasExited:false} started)return started.CloseMainWindow();
                return app==0&&!Found(path);
            }
            var paths=targets.Select(t=>t.file).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            // A Steam installation can contain a separate launcher and tools.
            // If several executables match, only close the unique foreground app.
            if(paths.Length>1){
                paths=targets.Where(t=>!t.process.HasExited&&t.process.MainWindowHandle!=IntPtr.Zero)
                    .Select(t=>t.file).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                if(paths.Length!=1)return false;
            }
            bool ok=true;
            foreach(var (process,file) in targets){
                if(!file.Equals(paths[0],StringComparison.OrdinalIgnoreCase))continue;
                try{if(!process.HasExited)process.Kill();}
                catch(InvalidOperationException){}
                catch(System.ComponentModel.Win32Exception){ok=false;}
            }
            return ok;
        }finally{foreach(var t in targets)t.process.Dispose();}
    }
    static bool BelongsToSession(Session s,string file){
        if(Steam.Id(s.Game.Path)==0)return Matches(s.Game.Path,file);
        return s.SteamFolder!=null&&file.StartsWith(s.SteamFolder,StringComparison.OrdinalIgnoreCase)
            && !Path.GetFileName(file).Equals("steam.exe",StringComparison.OrdinalIgnoreCase);
    }
    // Hold handles during selection so a recycled PID cannot target a different app.
    static List<(Process process,string file)> Remaining(Session s){
        var result=new List<(Process,string)>();
        var processes=Steam.Id(s.Game.Path)!=0?Process.GetProcesses():Process.GetProcessesByName(
            Path.GetFileName(DiscordRoot(s.Game.Path))??Path.GetFileNameWithoutExtension(s.Game.Path));
        foreach(var p in processes){
            bool keep=false;
            try{
                if(p.Id==Environment.ProcessId||p.SessionId!=sessionId)continue;
                if(p.MainModule?.FileName is not string file||!BelongsToSession(s,file))continue;
                if(file.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))continue;
                if(p.Handle==IntPtr.Zero||p.HasExited)continue;
                result.Add((p,file));keep=true;
            }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            finally{if(!keep)p.Dispose();}
        }
        return result;
    }
    void Stop(Session s){
        if(!s.Waiting){
            SaveTime(s,s.Missing??EndTime(s,s.Clock.ElapsedMilliseconds));
            Notify("Сеанс завершён",s.Game.Title+"  ·  "+Clock(s.SavedMs/1000));
        }
        s.Process?.Dispose();sessions.Remove(s.Game.Id);
        if(!running)pulse.Stop();
    }
    void Finish(bool redraw){
        foreach(var s in sessions.Values.ToArray())Stop(s);
        UpdateTime();
        if(redraw)SessionsChanged();
    }
}
