using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Win32;

record DesktopItem(string File,string Source){
    public string Title=>Path.GetFileNameWithoutExtension(File);
    public string Kind=>Path.GetExtension(File).ToUpperInvariant().TrimStart('.');
}
record LaunchTarget(string Path,string Arguments="",string Directory="",bool External=false){
    public string Description=>Path+(Arguments.Length==0?"":" "+Arguments);
}

static class Shortcuts
{
    static bool Supported(string file)=>Path.GetExtension(file).ToLowerInvariant() is ".exe" or ".lnk" or ".url";
    public static DesktopItem[] List(){
        var items=new List<DesktopItem>();
        foreach(var (folder,label) in new[]{
            (Environment.SpecialFolder.DesktopDirectory,"Личный"),
            (Environment.SpecialFolder.CommonDesktopDirectory,"Общий")}){
            var dir=Environment.GetFolderPath(folder);
            if(string.IsNullOrEmpty(dir))continue;
            try{
                foreach(var file in System.IO.Directory.EnumerateFiles(dir).Where(Supported))
                    items.Add(new DesktopItem(file,label));
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
        }
        return items.DistinctBy(x=>x.File,StringComparer.OrdinalIgnoreCase)
            .OrderBy(x=>x.Title,StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
    static LaunchTarget Internet(string file){
        if(new FileInfo(file).Length>1048576)throw new InvalidDataException("Слишком большой файл ярлыка.");
        foreach(var line in File.ReadLines(file)){
            var pair=line.Split('=',2);
            if(pair.Length==2&&pair[0].Trim().Equals("URL",StringComparison.OrdinalIgnoreCase)){
                var value=pair[1].Trim();
                if(Uri.TryCreate(value,UriKind.Absolute,out var uri)){
                    if(uri.Scheme=="steam"&&uri.Host is "rungameid" or "run"&&
                       uint.TryParse(uri.AbsolutePath.Trim('/'),out var id)&&id>0)
                        return new("steam://rungameid/"+id);
                    if(uri.Scheme is "https" or "http"&&uri.Host.Length>0)return new(uri.AbsoluteUri,External:true);
                }
                break;
            }
        }
        throw new InvalidDataException("Выберите ярлык игры Steam или ссылку HTTP/HTTPS.");
    }
    public static LaunchTarget Resolve(string file){
        if(!System.IO.File.Exists(file))throw new FileNotFoundException("Файл не найден. Выберите другой ярлык или EXE.");
        switch(Path.GetExtension(file).ToLowerInvariant()){
            case ".exe":return new(file);
            case ".url":return Internet(file);
            case ".lnk":break;
            default:throw new InvalidDataException("Поддерживаются EXE, LNK и URL.");
        }
        object? shell=null,link=null;
        try{
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true)!)!;
            link=((dynamic)shell).CreateShortcut(file);
            dynamic shortcut=link!;
            string target=Environment.ExpandEnvironmentVariables((string)shortcut.TargetPath);
            string args=shortcut.Arguments??"";
            string work=Environment.ExpandEnvironmentVariables((string)shortcut.WorkingDirectory);
            // Windows Installer and packaged applications can have no ordinary EXE target.
            if(string.IsNullOrWhiteSpace(target))return new(file,External:true);
            if(target.EndsWith(".url",StringComparison.OrdinalIgnoreCase))return Internet(target);
            if(!target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||!Path.IsPathFullyQualified(target))
                throw new InvalidDataException("Ярлык не ведёт к приложению. Выберите файл игры.");
            return new(target,args,work);
        }finally{
            if(link!=null)Marshal.FinalReleaseComObject(link);
            if(shell!=null)Marshal.FinalReleaseComObject(shell);
        }
    }
    public static bool Web(string path)=>path.StartsWith("https://",StringComparison.OrdinalIgnoreCase)||path.StartsWith("http://",StringComparison.OrdinalIgnoreCase);
    public static string IconPath(string path){
        if(!path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)||Web(path))return path;
        try{return Resolve(path).Path;}
        catch(Exception){return "";}
    }
}

partial class Hub
{
    // The shell desktop merges the current and public desktops. A filesystem
    // path would restrict the dialog to a single folder (often OneDrive).
    static OpenFileDialog GamePicker()=>new(){
        Title="Выберите программу или ярлык",
        InitialDirectory="shell:Desktop",
        DereferenceLinks=false,
        RestoreDirectory=true,
        Filter="Игры и ярлыки|*.exe;*.lnk;*.url|Программы|*.exe|Ярлыки Windows|*.lnk|Интернет-ярлыки|*.url|Все файлы|*.*"
    };
    static DesktopItem? PickGame(Window owner){
        var picker=GamePicker();
        return picker.ShowDialog(owner)==true?new DesktopItem(picker.FileName,"Файл"):null;
    }
}
