using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

record Game(long Id,string Title,string Path,string Category,bool Star,long Seconds,byte[]? Cover);
sealed class Store : IDisposable
{
    readonly SqliteConnection db;
    public long User {get; private set;}
    public string Name {get; private set;}="";
    public bool Admin => User>0 && Number("SELECT count(*) FROM users WHERE id=$p0 AND admin=1 AND locked=0",User)>0;
    public bool First => Number("SELECT count(*) FROM users")==0;

    public Store(string file)
    {
        db=new(new SqliteConnectionStringBuilder{DataSource=file,Pooling=false}.ToString());
        db.Open();
        Run("""
            PRAGMA foreign_keys=ON;
            CREATE TABLE IF NOT EXISTS users(id INTEGER PRIMARY KEY,name TEXT,login TEXT UNIQUE,salt BLOB,hash BLOB,admin INTEGER,locked INTEGER DEFAULT 0);
            CREATE TABLE IF NOT EXISTS games(id INTEGER PRIMARY KEY,owner INTEGER REFERENCES users(id),title TEXT,path TEXT,category TEXT,star INTEGER DEFAULT 0,seconds INTEGER DEFAULT 0,cover BLOB);
            """);
    }
    SqliteCommand Cmd(string sql,params object?[] args)
    {
        var c=db.CreateCommand();
        c.CommandText=sql;
        for(int i=0;i<args.Length;i++) c.Parameters.AddWithValue("$p"+i,args[i]??DBNull.Value);
        return c;
    }
    void Run(string sql,params object?[] args){using var c=Cmd(sql,args); c.ExecuteNonQuery();}
    long Number(string sql,params object[] args){using var c=Cmd(sql,args);return Convert.ToInt64(c.ExecuteScalar());}
    static byte[] Hash(string pass,byte[] salt)=>Rfc2898DeriveBytes.Pbkdf2(pass,salt,300000,HashAlgorithmName.SHA256,32);
    public void Enter(string name,string pass,bool register)
    {
        name=name.Trim();
        var login=name.ToUpperInvariant();
        if(register){
            if(name.Length<2||name.Length>24||pass.Length<8||string.IsNullOrWhiteSpace(pass))
                throw new Exception("Имя от 2 до 24 символов, пароль от 8.");
            if(Number("SELECT count(*) FROM users WHERE login=$p0",login)>0) throw new Exception("Имя уже занято.");
            var salt=RandomNumberGenerator.GetBytes(16);
            Run("INSERT INTO users(name,login,salt,hash,admin) VALUES($p0,$p1,$p2,$p3,NOT EXISTS(SELECT 1 FROM users))",name,login,salt,Hash(pass,salt));
        }
        using var c=Cmd("SELECT id,name,salt,hash,locked FROM users WHERE login=$p0",login);
        using var r=c.ExecuteReader();
        if(!r.Read()||!CryptographicOperations.FixedTimeEquals(Hash(pass,(byte[])r[2]),(byte[])r[3])) throw new Exception("Проверьте имя и пароль.");
        if(r.GetBoolean(4))throw new Exception("Профиль заблокирован.");
        User=r.GetInt64(0);Name=r.GetString(1);
    }
    public void Logout(){User=0;Name="";}
    public List<Game> Games()
    {
        using var c=Cmd("SELECT id,title,path,category,star,seconds,cover FROM games WHERE owner=$p0 ORDER BY id DESC",User);
        using var r=c.ExecuteReader();
        var list=new List<Game>();
        while(r.Read())list.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetBoolean(4),r.GetInt64(5),r.IsDBNull(6)?null:(byte[])r[6]));
        return list;
    }
    public void Add(string title,string path,string cat,byte[]? cover=null)
    {
        if(string.IsNullOrWhiteSpace(title))throw new Exception("Укажите название.");
        Run("INSERT INTO games(owner,title,path,category,cover) VALUES($p0,$p1,$p2,$p3,$p4)",User,title.Trim(),path,cat.Trim(),cover);
    }
    public void Edit(long id,string title,string path,string cat,byte[]? cover)
    {
        if(string.IsNullOrWhiteSpace(title))throw new Exception("Укажите название.");
        Run("UPDATE games SET title=$p0,path=$p1,category=$p2,cover=$p3 WHERE id=$p4 AND owner=$p5",title.Trim(),path,cat.Trim(),cover,id,User);
    }
    public void Toggle(long id)=>Run("UPDATE games SET star=1-star WHERE id=$p0 AND owner=$p1",id,User);
    public void Remove(long id)=>Run("DELETE FROM games WHERE id=$p0 AND owner=$p1",id,User);
    public void Track(long id,long seconds)=>Run("UPDATE games SET seconds=seconds+$p0 WHERE id=$p1 AND owner=$p2",seconds,id,User);
    void RequireAdmin(){if(!Admin)throw new UnauthorizedAccessException("Нужны права администратора.");}
    public List<(long id,string name,bool admin,bool locked,long seconds)> Accounts()
    {
        RequireAdmin();
        using var c=Cmd("SELECT id,name,admin,locked,(SELECT coalesce(sum(seconds),0) FROM games WHERE owner=users.id) FROM users");
        using var r=c.ExecuteReader();
        var list=new List<(long,string,bool,bool,long)>();
        while(r.Read())list.Add((r.GetInt64(0),r.GetString(1),r.GetBoolean(2),r.GetBoolean(3),r.GetInt64(4)));
        return list;
    }
    public void Change(long id,bool role)
    {
        RequireAdmin();
        if(id==User)throw new Exception("Нельзя менять свои права.");
        Run(role?"UPDATE users SET admin=1-admin WHERE id=$p0":"UPDATE users SET locked=1-locked WHERE id=$p0",id);
    }
    public void Backup(string path){
        RequireAdmin();
        using var copy=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=path,Pooling=false}.ToString());
        copy.Open();db.BackupDatabase(copy);
    }
    public void Dispose()=>db.Dispose();
}
