using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

record Game(long Id,string Title,string Path,string Category,bool Star,long Seconds,bool HasCover,long Last);
record Visit(long Id,long GameId,string Title,DateTimeOffset Start,long Millis);
sealed partial class Store : IDisposable
{
    readonly SqliteConnection db;
    public long User {get; private set;}
    public string Name {get; private set;}="";
    public bool Admin => User>0 && Number("SELECT count(*) FROM users WHERE id=$p0 AND admin=1 AND locked=0",User)>0;
    public bool First => Number("SELECT count(*) FROM users")==0;

    public bool InMemory {get;}
    public Store(string file)
    {
        InMemory=file==":memory:";
        db=new(new SqliteConnectionStringBuilder{DataSource=file,Pooling=false}.ToString());
        db.Open();
        Initialize();
    }
    void Initialize(){
        Run("""
            PRAGMA foreign_keys=ON;
            PRAGMA trusted_schema=OFF;
            PRAGMA cache_size=-2048;
            CREATE TABLE IF NOT EXISTS users(id INTEGER PRIMARY KEY,name TEXT,login TEXT UNIQUE,salt BLOB,hash BLOB,admin INTEGER,locked INTEGER DEFAULT 0);
            CREATE TABLE IF NOT EXISTS games(id INTEGER PRIMARY KEY,owner INTEGER REFERENCES users(id),title TEXT,path TEXT,category TEXT,star INTEGER DEFAULT 0,seconds INTEGER DEFAULT 0,cover BLOB);
            CREATE TABLE IF NOT EXISTS avatars(owner INTEGER PRIMARY KEY REFERENCES users(id),image BLOB);
            CREATE TABLE IF NOT EXISTS visits(id INTEGER PRIMARY KEY, game INTEGER NOT NULL REFERENCES games(id) ON DELETE CASCADE, started INTEGER NOT NULL, ms INTEGER NOT NULL DEFAULT 0);
            CREATE TABLE IF NOT EXISTS hidden_visits(visit INTEGER PRIMARY KEY REFERENCES visits(id) ON DELETE CASCADE);
            CREATE INDEX IF NOT EXISTS recent ON visits(game,started DESC);
            CREATE TABLE IF NOT EXISTS profiles(owner INTEGER PRIMARY KEY REFERENCES users(id),created TEXT,nick TEXT DEFAULT '',bio TEXT DEFAULT '',away INTEGER DEFAULT 0,banner BLOB,wall BLOB,shade INTEGER DEFAULT 70);
            CREATE TABLE IF NOT EXISTS trash(game INTEGER PRIMARY KEY REFERENCES games(id) ON DELETE CASCADE);
            CREATE TABLE IF NOT EXISTS card_info(game INTEGER PRIMARY KEY REFERENCES games(id) ON DELETE CASCADE,genre TEXT DEFAULT '',rating INTEGER DEFAULT 0);
            CREATE TABLE IF NOT EXISTS shelf_art(shelf INTEGER PRIMARY KEY REFERENCES shelves(id) ON DELETE CASCADE,image BLOB);
            CREATE TABLE IF NOT EXISTS logins(owner INTEGER PRIMARY KEY REFERENCES users(id),stamp TEXT);
            CREATE TABLE IF NOT EXISTS notes(game INTEGER PRIMARY KEY REFERENCES games(id) ON DELETE CASCADE,description TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS shelves(id INTEGER PRIMARY KEY,owner INTEGER REFERENCES users(id),name TEXT NOT NULL,UNIQUE(owner,name));
            CREATE TABLE IF NOT EXISTS shelf_games(shelf INTEGER REFERENCES shelves(id) ON DELETE CASCADE,game INTEGER REFERENCES games(id) ON DELETE CASCADE,PRIMARY KEY(shelf,game));
            CREATE TABLE IF NOT EXISTS awards(owner INTEGER REFERENCES users(id), medal TEXT, stamp INTEGER, PRIMARY KEY(owner,medal));
            CREATE TABLE IF NOT EXISTS suspensions(owner INTEGER PRIMARY KEY REFERENCES users(id), until INTEGER);
            CREATE TABLE IF NOT EXISTS journal(id INTEGER PRIMARY KEY,stamp TEXT,actor TEXT,event TEXT,subject TEXT);
            CREATE TABLE IF NOT EXISTS preferences(key TEXT PRIMARY KEY,value TEXT);
            """);
    }
    SqliteTransaction? transaction;
    void Atomic(Action write){
        using var tx=db.BeginTransaction();
        transaction=tx;
        try{write();tx.Commit();}finally{transaction=null;}
    }
    SqliteCommand Cmd(string sql,params object?[] args)
    {
        var c=db.CreateCommand();
        c.CommandText=sql;
        c.Transaction=transaction;
        for(int i=0;i<args.Length;i++) c.Parameters.AddWithValue("$p"+i,args[i]??DBNull.Value);
        return c;
    }
    void Run(string sql,params object?[] args){using var c=Cmd(sql,args); c.ExecuteNonQuery();}
    long Number(string sql,params object[] args){using var c=Cmd(sql,args);return Convert.ToInt64(c.ExecuteScalar());}
    static byte[] Hash(string pass,byte[] salt)=>Rfc2898DeriveBytes.Pbkdf2(pass,salt,300000,HashAlgorithmName.SHA256,32);
    public void Enter(string name,string pass,bool register,bool log=true)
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
        if(r.GetBoolean(4)||Suspended(r.GetInt64(0))!=null)throw new Exception("Профиль заблокирован.");
        User=r.GetInt64(0);Name=r.GetString(1);
        r.Close();
        Run("INSERT OR IGNORE INTO profiles(owner,created) VALUES($p0,$p1)",User,register?DateTime.Now.ToString("dd.MM.yyyy"):null);
        if(log){Audit(register?"Регистрация":"Вход");RecordLogin();}
    }
    public void Logout(){Forget();User=0;Name="";}
    public List<Game> Games(bool archived=false)
    {
        using var c=Cmd("SELECT id,title,path,category,star,seconds,cover IS NOT NULL,COALESCE((SELECT max(started) FROM visits WHERE game=games.id AND visits.id NOT IN (SELECT visit FROM hidden_visits)),0) FROM games WHERE owner=$p0 AND (id IN (SELECT game FROM trash))=$p1 ORDER BY id DESC",User,archived);
        using var r=c.ExecuteReader();
        var list=new List<Game>();
        while(r.Read())list.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetBoolean(4),r.GetInt64(5),r.GetBoolean(6),r.GetInt64(7)));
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
        using var c=Cmd("SELECT id,name,admin,locked,(SELECT coalesce(sum(seconds),0) FROM games WHERE owner=users.id AND id NOT IN (SELECT game FROM trash)) FROM users");
        using var r=c.ExecuteReader();
        var list=new List<(long,string,bool,bool,long)>();
        while(r.Read())list.Add((r.GetInt64(0),r.GetString(1),r.GetBoolean(2),r.GetBoolean(3),r.GetInt64(4)));
        return list;
    }
    public void Change(long id,bool role)
    {
        RequireAdmin();
        if(id==User)throw new Exception("Нельзя менять свои права.");
        using var target=Cmd("SELECT name FROM users WHERE id=$p0",id);
        var who=target.ExecuteScalar() as string??throw new Exception("Нет профиля.");
        Atomic(()=>{
        if(!role&&Suspended(id)!=null){
            Run("DELETE FROM suspensions WHERE owner=$p0",id);
            Audit("Разблокировка",who);return;
        }
        Run(role?"UPDATE users SET admin=1-admin WHERE id=$p0":"UPDATE users SET locked=1-locked WHERE id=$p0",id);
        var on=Number(role?"SELECT admin FROM users WHERE id=$p0":"SELECT locked FROM users WHERE id=$p0",id)>0;
        Audit(role?(on?"Назначен администратор":"Сняты права"):(on?"Блокировка":"Разблокировка"),who);
        if(Preference("remember.id","")==id.ToString())Forget();
        });
    }
    public void Backup(string path){
        RequireAdmin();CopyDatabase(path);
    }
    void CopyDatabase(string path){
        using var copy=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=path,Pooling=false}.ToString());
        copy.Open();db.BackupDatabase(copy);
    }
    public byte[]? Cover(long id){
        using var c=Cmd("SELECT cover FROM games WHERE id=$p0 AND owner=$p1",id,User);
        return c.ExecuteScalar() as byte[];
    }
    public byte[]? Avatar(){
        using var c=Cmd("SELECT image FROM avatars WHERE owner=$p0",User);
        return c.ExecuteScalar() as byte[];
    }
    public void Profile(string name,string current,string password,byte[]? image)=>UpdateProfile(name,current,password,image,null);
    public void EditProfile(string name,string current,byte[]? image,string nick,string bio,byte[]? banner,string password="",string? showcase=null)=>
        UpdateProfile(name,current,password,image,()=>{
            Run("UPDATE profiles SET nick=$p0,bio=$p1,banner=$p2 WHERE owner=$p3",nick.Trim(),bio.Trim(),banner,User);
            if(showcase!=null)SetPreference("pins."+User,showcase);
        });
    void UpdateProfile(string name,string current,string password,byte[]? image,Action? additional){
        name=name.Trim();
        if(User==0||name.Length is <2 or >24)throw new Exception("Имя должно содержать от 2 до 24 символов.");
        if(Number("SELECT count(*) FROM users WHERE login=$p0 AND id<>$p1",name.ToUpperInvariant(),User)>0)
            throw new Exception("Это имя уже занято.");
        if(password.Length>0&&(password.Length<8||string.IsNullOrWhiteSpace(password)))throw new Exception("Пароль должен содержать от 8 символов.");
        Atomic(()=>{
        if(name!=Name||password.Length>0){
            Enter(Name,current,false,false);
            var salt=RandomNumberGenerator.GetBytes(16);
            Run("UPDATE users SET name=$p0,login=$p1,salt=$p2,hash=$p3 WHERE id=$p4",name,name.ToUpperInvariant(),salt,Hash(password==""?current:password,salt),User);
            Forget();
        }
        Run("INSERT OR REPLACE INTO avatars VALUES($p0,$p1)",User,image);
        additional?.Invoke();
        });
        Name=name;
    }
    public string Preference(string key,string fallback){
        using var c=Cmd("SELECT value FROM preferences WHERE key=$p0",key);
        return c.ExecuteScalar() as string??fallback;
    }
    public void SetPreference(string key,string value)=>Run("INSERT OR REPLACE INTO preferences VALUES($p0,$p1)",key,value);
    public long StartVisit(long game,DateTimeOffset start){
        using var c=Cmd("INSERT INTO visits(game,started) SELECT id,$p1 FROM games WHERE id=$p0 AND owner=$p2 RETURNING id",game,start.ToUnixTimeMilliseconds(),User);
        return (long)(c.ExecuteScalar()??throw new UnauthorizedAccessException());
    }
    public void SaveVisit(long visit,long ms){
        Atomic(()=>{
        Run("""
            UPDATE games SET seconds=seconds+(SELECT $p1/1000-ms/1000 FROM visits WHERE id=$p0)
            WHERE owner=$p2 AND id=(SELECT game FROM visits WHERE id=$p0 AND ms<$p1);
            UPDATE visits SET ms=$p1 WHERE id=$p0 AND ms<$p1 AND game IN (SELECT id FROM games WHERE owner=$p2);
            """,visit,ms,User);
        });
    }
    public void ClearHistory(IEnumerable<long> active){
        // Keep the source rows for daily totals, including visits crossing midnight.
        Run("""
            INSERT OR IGNORE INTO hidden_visits(visit)
            SELECT v.id FROM visits v JOIN games g ON g.id=v.game
            WHERE g.owner=$p0 AND g.id NOT IN (SELECT game FROM trash) AND v.id NOT IN (SELECT value FROM json_each($p1))
            """,User,System.Text.Json.JsonSerializer.Serialize(active));
    }
    public List<Visit> Visits(long since=0,int limit=-1,long before=long.MaxValue,bool history=false){
        using var c=Cmd("""
            SELECT v.id,g.id,g.title,v.started,v.ms FROM visits v JOIN games g ON g.id=v.game
            WHERE g.owner=$p0 AND g.id NOT IN (SELECT game FROM trash) AND v.started+v.ms>=$p1 AND v.id<$p3
              AND ($p4=0 OR v.id NOT IN (SELECT visit FROM hidden_visits))
            ORDER BY v.id DESC LIMIT $p2
            """,User,since,limit,before,history);
        using var r=c.ExecuteReader();
        var rows=new List<Visit>();
        while(r.Read())rows.Add(new(r.GetInt64(0),r.GetInt64(1),r.GetString(2),DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(3)),r.GetInt64(4)));
        return rows;
    }
    public long GameCount(){RequireAdmin();return Number("SELECT count(*) FROM games WHERE id NOT IN (SELECT game FROM trash)");}
    public string? Restore(string file){
        RequireAdmin();
        if(string.Equals(Path.GetFullPath(file),db.DataSource,StringComparison.OrdinalIgnoreCase))throw new Exception("Выберите отдельную копию.");
        using var source=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=file,Mode=SqliteOpenMode.ReadOnly,Pooling=false}.ToString());
        source.Open();
        using var stage=new Store(":memory:");
        source.BackupDatabase(stage.db);
        using var check=stage.Cmd("PRAGMA integrity_check");
        if((string?)check.ExecuteScalar()!="ok"||stage.Number("SELECT count(*) FROM sqlite_master WHERE type IN ('trigger','view')")!=0
           ||stage.Number("SELECT count(*) FROM sqlite_master WHERE type='table' AND name IN ('users','games')")!=2)
            throw new InvalidDataException("Выберите исправную копию GameHub.");
        stage.Initialize();
        if(stage.Number("SELECT count(*) FROM pragma_foreign_key_check")!=0||
           stage.Number("SELECT count(*) FROM users WHERE admin=1 AND locked=0 AND length(hash)=32 AND length(salt)=16")==0)
            throw new InvalidDataException("В копии нет доступного администратора или нарушены связи.");
        // Require the same columns, including optional tables added by migration.
        foreach(var table in new[]{"games","users","visits","avatars","preferences","hidden_visits","profiles","journal","awards","suspensions","notes","shelves","shelf_games","trash","card_info","shelf_art","logins"}){
            using var a=Cmd($"SELECT group_concat(name) FROM pragma_table_info('{table}')");
            using var b=stage.Cmd($"SELECT group_concat(name) FROM pragma_table_info('{table}')");
            if(!Equals(a.ExecuteScalar(),b.ExecuteScalar()))throw new InvalidDataException("Несовместимая версия базы.");
        }
        string? prior=null;
        if(!InMemory){
            prior=Path.Combine(Path.GetDirectoryName(db.DataSource)!,$"before-restore-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.sqlite");
            Backup(prior);
        }
        stage.db.BackupDatabase(db);
        Logout();
        return prior;
    }
    public void Dispose()=>db.Dispose();
}
