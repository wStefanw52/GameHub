using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Collections.Generic;

sealed partial class Store
{
    void Audit(string action,string target="")=>Run("INSERT INTO journal(stamp,actor,event,subject) VALUES($p0,$p1,$p2,$p3)",
        DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss"),Name,action,target);
    public List<(string date,string actor,string action,string target)> Journal(){
        RequireAdmin();
        using var c=Cmd("SELECT stamp,actor,event,subject FROM journal ORDER BY id DESC LIMIT 100");
        using var r=c.ExecuteReader();
        var rows=new List<(string,string,string,string)>();
        while(r.Read())rows.Add((r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3)));
        return rows;
    }
    public (string nick,string bio,bool away,string created,int shade) Details(){
        using var c=Cmd("SELECT nick,bio,away,created,shade FROM profiles WHERE owner=$p0",User);
        using var r=c.ExecuteReader();
        if(!r.Read())return ("","",false,"",70);
        return (r.GetString(0),r.GetString(1),r.GetBoolean(2),r.IsDBNull(3)?"":r.GetString(3),r.GetInt32(4));
    }
    public string Nick=>Details().nick is {Length:>0} nickname?nickname:Name;
    public void Customize(string nick,string bio,bool away,byte[]? banner){
        Run("UPDATE profiles SET nick=$p0,bio=$p1,away=$p2,banner=$p3 WHERE owner=$p4",nick.Trim(),bio.Trim(),away,banner,User);
    }
    public void SetAway(bool away)=>Run("UPDATE profiles SET away=$p0 WHERE owner=$p1",away,User);
    public void Wallpaper(byte[]? wall,int shade)=>Run("UPDATE profiles SET wall=$p0,shade=$p1 WHERE owner=$p2",wall,Math.Clamp(shade,25,95),User);
    public byte[]? Picture(bool banner){
        using var c=Cmd(banner?"SELECT banner FROM profiles WHERE owner=$p0":"SELECT wall FROM profiles WHERE owner=$p0",User);
        return c.ExecuteScalar() as byte[];
    }
    public long Starts(long game=0)=>Number("SELECT count(*) FROM visits v JOIN games g ON g.id=v.game WHERE g.owner=$p0 AND g.id NOT IN (SELECT game FROM trash) AND ($p1=0 OR g.id=$p1)",User,game);
    public bool Remembered=>User!=0&&Preference("remember.id","")==User.ToString();
    public void Forget()=>Run("DELETE FROM preferences WHERE key LIKE 'remember.%'");
    public void Remember(){
        if(User==0)return;
        var proof=ProtectedData.Protect(BitConverter.GetBytes(User),Salt(),DataProtectionScope.CurrentUser);
        Atomic(()=>{
            SetPreference("remember.id",User.ToString());
            SetPreference("remember.token",Convert.ToBase64String(proof));
        });
    }
    byte[] Salt(){
        using var c=Cmd("SELECT salt FROM users WHERE id=$p0 AND locked=0",User);
        return c.ExecuteScalar() as byte[]??throw new CryptographicException();
    }
    public bool Resume(){
        if(!long.TryParse(Preference("remember.id",""),out var id)||id<=0)return false;
        try{
            if(Suspended(id)!=null)throw new CryptographicException();
            User=id;
            var bytes=ProtectedData.Unprotect(Convert.FromBase64String(Preference("remember.token","")),Salt(),DataProtectionScope.CurrentUser);
            if(!bytes.AsSpan().SequenceEqual(BitConverter.GetBytes(id)))throw new CryptographicException();
            using var c=Cmd("SELECT name FROM users WHERE id=$p0",id);
            Name=(string)c.ExecuteScalar()!;
            Audit("Автоматический вход");RecordLogin();return true;
        }catch(Exception e)when(e is CryptographicException or FormatException){Logout();return false;}
    }
    public string? AutoBackup(){
        if(InMemory||First||Preference("autoBackup","1")!="1")return null;
        var dir=Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(db.DataSource)!,"Backups"));
        var file=Path.Combine(dir.FullName,$"GameHub-auto-{DateTime.Now:yyyyMMdd-HHmmss-fffffff}.sqlite");
        CopyDatabase(file);
        foreach(var old in dir.GetFiles("GameHub-auto-????????-??????-???????.sqlite").OrderByDescending(x=>x.Name).Skip(5))
            old.Delete();
        return file;
    }
}
