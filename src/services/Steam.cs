using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

record SteamEntry(uint Id,string Name,string Folder){
    public string Link=>"steam://rungameid/"+Id;
    public bool Exists(IEnumerable<Game> games)=>games.Any(g=>g.Path==Link ||
        g.Path.StartsWith(Folder+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase));
}

static class Steam
{
    static readonly Regex Pair=new(@"""([^""]+)""\s+""([^""]*)""",RegexOptions.CultureInvariant);
    static string? Value(string file,string key){
        foreach(var line in File.ReadLines(file)){
            var match=Pair.Match(line);
            if(match.Success&&match.Groups[1].Value.Equals(key,StringComparison.OrdinalIgnoreCase))
                return match.Groups[2].Value.Replace(@"\\",@"\");
        }
        return null;
    }
    static object? ReadSetting(string key,string name,object? fallback){
        try{return Registry.GetValue(key,name,fallback);}
        catch(Exception e)when(e is System.Security.SecurityException or IOException or UnauthorizedAccessException){return fallback;}
    }
    public static string Root {get;}=new[]{
        ReadSetting(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string,
        ReadSetting(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam","InstallPath",null) as string,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam")
    }.FirstOrDefault(p=>p!=null&&Directory.Exists(Path.Combine(p,"steamapps")))??"";

    public static uint Id(string path){
        const string prefix="steam://rungameid/";
        return path.StartsWith(prefix,StringComparison.Ordinal)&&uint.TryParse(path[prefix.Length..],out var id)
            &&path==prefix+id?id:0;
    }
    public static bool Running(uint id)=>ReadSetting(
        @"HKEY_CURRENT_USER\Software\Valve\Steam\Apps\"+id,"Running",0) is int value && value==1;

    public static SteamEntry[] Scan(string root){
        if(root=="")return [];
        var folders=new HashSet<string>(StringComparer.OrdinalIgnoreCase){Path.GetFullPath(root)};
        var config=Path.Combine(root,"steamapps","libraryfolders.vdf");
        if(File.Exists(config)){
            foreach(var line in File.ReadLines(config)){
                var match=Pair.Match(line);
                if(match.Groups[1].Value!="path")continue;
                var path=match.Groups[2].Value.Replace(@"\\",@"\");
                if(Path.IsPathFullyQualified(path)&&!path.StartsWith(@"\\",StringComparison.Ordinal))folders.Add(path);
            }
        }
        var entries=new Dictionary<uint,SteamEntry>();
        foreach(var folder in folders){
            string apps=Path.Combine(folder,"steamapps");
            if(!Directory.Exists(apps))continue;
            string[] files;
            try{files=Directory.GetFiles(apps,"appmanifest_*.acf");}
            catch(Exception e)when(e is IOException or UnauthorizedAccessException){continue;}
            foreach(var file in files){
                try{
                    if(!uint.TryParse(Value(file,"appid"),out var id)||id is 0 or 228980 ||
                       Path.GetFileName(file)!=$"appmanifest_{id}.acf")continue;
                    var name=Value(file,"name");var dir=Value(file,"installdir");
                    if(string.IsNullOrWhiteSpace(name)||string.IsNullOrWhiteSpace(dir)||dir is "." or ".."||
                       dir.IndexOfAny(Path.GetInvalidFileNameChars())>=0)continue;
                    var installed=Path.Combine(apps,"common",dir);
                    if(!Directory.Exists(installed))continue;
                    if(uint.TryParse(Value(file,"StateFlags"),out var flags)&&(flags&4)==0)continue;
                    entries.TryAdd(id,new SteamEntry(id,name,installed));
                }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException){}
            }
        }
        return entries.Values.OrderBy(e=>e.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
    public static byte[]? Cover(uint id){
        if(id==0||Root=="")return null;
        var cache=Path.Combine(Root,"appcache","librarycache");
        foreach(var name in new[]{"library_header.jpg","header.jpg","library_hero.jpg","library_600x900.jpg"}){
            foreach(var path in new[]{Path.Combine(cache,id.ToString(),name),Path.Combine(cache,id+"_"+name)}){
                try{if(File.Exists(path)&&new FileInfo(path).Length is >0 and <8000000)return File.ReadAllBytes(path);}
                catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
            }
        }
        return null;
    }
}

partial class Hub{
    void ImportSteam()=>SteamDialog().ShowDialog();
    Window SteamDialog(){
        var dialog=new Window{Owner=IsLoaded?this:null,Title="Игры Steam",Width=560,Height=560,ResizeMode=ResizeMode.NoResize,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Paint(Ink)};
        var list=Stack();
        var status=T("",14,Quiet);
        var search=Input();search.ToolTip="Поиск по названию";
        var existing=db.Games();
        var selected=new Dictionary<uint,SteamEntry>();
        var submit=Btn("Добавить выбранные",()=>{
            foreach(var entry in selected.Values){
                if(!entry.Exists(existing))db.Add(entry.Name,entry.Link,"Steam");
            }
            dialog.Close();selectedShelf=0;query="";ShowPage(0);
        },White,Ink);
        void Count(){
            submit.IsEnabled=selected.Count>0;
            submit.Opacity=submit.IsEnabled?1:.5;
            submit.Content=selected.Count==0?"Добавить выбранные":$"Добавить ({selected.Count})";
        }
        SteamEntry[] entries=[];
        void Filter(){
            list.Children.Clear();
            foreach(var entry in entries.Where(x=>x.Name.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase))){
                bool added=entry.Exists(existing);
                var tick=new CheckBox{IsEnabled=!added,IsChecked=added||selected.ContainsKey(entry.Id),
                    Content=Line(entry.Name+(added?"  ·  Уже добавлено":""),14,added?Quiet:White),
                    Height=36,VerticalContentAlignment=VerticalAlignment.Center,ToolTip=entry.Folder,Padding=new Thickness(8,0,0,0)};
                tick.Checked+=(_,_)=>{selected[entry.Id]=entry;Count();};
                tick.Unchecked+=(_,_)=>{selected.Remove(entry.Id);Count();};
                list.Children.Add(tick);
            }
            if(list.Children.Count==0)list.Children.Add(T(entries.Length==0?"Выберите папку Steam или SteamLibrary, внутри которой есть steamapps.":"Совпадений нет",14,Quiet));
        }
        void Load(string root){
            entries=Steam.Scan(root);selected.Clear();Count();
            status.Text=$"Установлено приложений Steam · {entries.Length}";
            search.Text="";Filter();
        }
        var browse=Btn("Выбрать папку",()=>{
            var picker=new OpenFolderDialog{Title="Выберите папку Steam или SteamLibrary"};
            if(picker.ShowDialog(dialog)==true)Load(picker.FolderName);
        });
        search.TextChanged+=(_,_)=>Filter();
        var view=new ScrollViewer{Content=list,Height=264,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var form=Stack(Split(T("Игры Steam",24,White,true),browse),Gap(8),status,Gap(),T("Поиск по названию",13,Quiet),Gap(4),search,Gap(12),view,Gap(),submit);
        form.Margin=new Thickness(24);dialog.Content=form;
        Load(Steam.Root);return dialog;
    }
}
