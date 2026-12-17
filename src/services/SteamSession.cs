using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Text.RegularExpressions;

partial class Hub
{
    static bool SteamClientFile(string path)=>Path.GetFileName(path).ToLowerInvariant() is
        "steam.exe" or "steamwebhelper.exe" or "steamservice.exe" or "gameoverlayui.exe" or
        "steamerrorreporter.exe" or "steamerrorreporter64.exe" or "steam_monitor.exe";

    static string? SteamDirectory(uint app){
        try{
            var entries=Steam.Scan(Steam.Root);
            var folder=entries.FirstOrDefault(e=>e.Id==app)?.Folder;
            if(folder==null||entries.Any(e=>e.Id!=app&&e.Folder.Equals(folder,StringComparison.OrdinalIgnoreCase)))return null;
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder))+Path.DirectorySeparatorChar;
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException){return null;}
    }
    // Read only tracking events. Never use a PID from the log without checking its current image.
    static HashSet<int> TrackedIds(uint app,TextReader reader){
        var ids=new HashSet<int>();
        string prefix="AppID "+app+" ";
        while(reader.ReadLine() is string line){
            int pos=line.IndexOf(prefix,StringComparison.Ordinal);
            if(pos<0)continue;
            var match=Regex.Match(line[(pos+prefix.Length)..],@"^(adding|no longer tracking) PID (\d+)\b");
            if(!match.Success||!int.TryParse(match.Groups[2].Value,out int pid))continue;
            if(match.Groups[1].Value=="adding")ids.Add(pid);else ids.Remove(pid);
        }
        return ids;
    }
    static HashSet<int> TrackedIds(uint app){
        try{
            if(Steam.Root=="")return new();
            using var log=new FileStream(Path.Combine(Steam.Root,"logs","gameprocess_log.txt"),FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            if(log.Length>524288)log.Seek(-524288,SeekOrigin.End);
            using var reader=new StreamReader(log);
            return TrackedIds(app,reader);
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){return new();}
    }

    [DllImport("kernel32.dll")]
    static extern SafeProcessHandle OpenProcess(uint rights,bool inherit,int id);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(SafeProcessHandle process,uint flags,StringBuilder image,ref int length);
    [DllImport("kernel32.dll")]
    static extern bool TerminateProcess(SafeProcessHandle process,uint code);
    [DllImport("kernel32.dll")]
    static extern uint WaitForSingleObject(SafeProcessHandle process,uint timeout);
    static string? ImagePath(SafeProcessHandle handle){
        int length=32768;
        var buffer=new StringBuilder(length);
        return QueryFullProcessImageName(handle,0,buffer,ref length)?buffer.ToString():null;
    }
    static List<(int pid,string path)> GameImages(Session session){
        var matches=new List<(int,string)>();
        if(session.SteamFolder==null)return matches;
        foreach(var proc in Process.GetProcesses()){
            using(proc){
                try{
                    if(proc.Id==Environment.ProcessId||proc.SessionId!=sessionId)continue;
                    using var handle=OpenProcess(0x1000,false,proc.Id); // Query limited information only.
                    if(handle.IsInvalid||ImagePath(handle) is not string path||!BelongsToSession(session,path))continue;
                    matches.Add((proc.Id,path));
                }catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
            }
        }
        return matches;
    }
    static bool HasSteamGame(Session s)=>GameImages(s).Count>0;
    static bool CloseSteamGame(Session s,uint app){
        s.SteamFolder??=SteamDirectory(app);
        if(s.SteamFolder==null)return false;
        bool found=false;

        for(int pass=0;pass<5;pass++){
            if(pass>0)System.Threading.Thread.Sleep(180);
            var targets=GameImages(s);
            if(targets.Count==0){
                if(found&&pass>=2)return true;
                continue;
            }
            var tracked=TrackedIds(app);
            // Steam may track only the launcher. Include game helpers from the same dedicated directory.
            foreach(var target in targets.OrderByDescending(t=>tracked.Contains(t.pid))){
                found=true;
                // Query, terminate and wait on the same handle. Never kill a process tree or the Steam client.
                using var handle=OpenProcess(0x00101001,false,target.pid);
                if(handle.IsInvalid||ImagePath(handle) is not string path||
                    !path.Equals(target.path,StringComparison.OrdinalIgnoreCase)||!BelongsToSession(s,path))continue;
                if(TerminateProcess(handle,1))WaitForSingleObject(handle,250);
            }
        }
        return found&&!HasSteamGame(s);
    }
}
