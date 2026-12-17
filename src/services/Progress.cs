using System;
using System.Collections.Generic;
using System.Security.Cryptography;

sealed partial class Store
{
    public Dictionary<string,DateTime> Awards(){
        var result=new Dictionary<string,DateTime>();
        using var c=Cmd("SELECT medal,stamp FROM awards WHERE owner=$p0 ORDER BY stamp DESC",User);
        using var r=c.ExecuteReader();
        while(r.Read())result[r.GetString(0)]=DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(1)).LocalDateTime;
        return result;
    }
    public void Award(string medal,DateTimeOffset when)=>Run("INSERT OR IGNORE INTO awards VALUES($p0,$p1,$p2)",User,medal,when.ToUnixTimeMilliseconds());
    public DateTime? Suspended(long id){
        var end=Number("SELECT coalesce(max(until),0) FROM suspensions WHERE owner=$p0",id);
        return end>DateTimeOffset.UtcNow.ToUnixTimeSeconds()?DateTimeOffset.FromUnixTimeSeconds(end).LocalDateTime:null;
    }
    string PlayerTarget(long id){
        RequireAdmin();
        using var c=Cmd("SELECT name FROM users WHERE id=$p0 AND admin=0",id);
        return c.ExecuteScalar() as string??throw new InvalidOperationException("Выберите профиль игрока.");
    }
    void InvalidateLogin(long id){
        if(Preference("remember.id","")==id.ToString())Forget();
    }
    public void Suspend(long id,DateTimeOffset end){
        var player=PlayerTarget(id);
        if(end<=DateTimeOffset.UtcNow||Number("SELECT locked FROM users WHERE id=$p0",id)!=0)
            throw new InvalidOperationException("Проверьте срок и статус профиля.");
        Atomic(()=>{
            Run("INSERT OR REPLACE INTO suspensions VALUES($p0,$p1)",id,end.ToUnixTimeSeconds());
            InvalidateLogin(id);
            Audit($"Блокировка до {end.LocalDateTime:dd.MM.yyyy HH:mm}",player);
        });
    }
    public void ResetPassword(long id,string password){
        var player=PlayerTarget(id);
        if(password.Length is <8 or >128||string.IsNullOrWhiteSpace(password))throw new Exception("Введите от 8 до 128 символов.");
        var salt=RandomNumberGenerator.GetBytes(16);
        Atomic(()=>{
            Run("UPDATE users SET salt=$p0,hash=$p1 WHERE id=$p2",salt,Hash(password,salt),id);
            InvalidateLogin(id);Audit("Сброс пароля",player);
        });
    }
}
