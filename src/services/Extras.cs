using System;
using System.Collections.Generic;
using System.Linq;

sealed partial class Store
{
    void RecordLogin()=>Run("INSERT OR REPLACE INTO logins VALUES($p0,$p1)",User,DateTime.Now.ToString("dd.MM.yyyy HH:mm"));
    public string LastLogin(long id){
        RequireAdmin();
        using var c=Cmd("SELECT stamp FROM logins WHERE owner=$p0",id);
        return c.ExecuteScalar() as string??"нет данных";
    }
    public int RegisteredSince(DateTime since){
        RequireAdmin();
        using var c=Cmd("SELECT created FROM profiles WHERE created IS NOT NULL");
        using var r=c.ExecuteReader();int count=0;
        while(r.Read())if(DateTime.TryParseExact(r.GetString(0),"dd.MM.yyyy",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var date)&&date>=since)count++;
        return count;
    }
    public void Trash(long id)=>Run("INSERT OR IGNORE INTO trash SELECT id FROM games WHERE owner=$p0 AND id=$p1",User,id);
    public void Recover(long id){
        var game=Games(true).Single(g=>g.Id==id);
        if(Games().Any(g=>g.Path.Equals(game.Path,StringComparison.OrdinalIgnoreCase)))throw new Exception("Сначала уберите из библиотеки карточку с таким же путём.");
        Run("DELETE FROM trash WHERE game=$p0 AND game IN (SELECT id FROM games WHERE owner=$p1)",id,User);
    }
    public (string genre,int rating) Info(long id){
        using var c=Cmd("SELECT genre,rating FROM card_info JOIN games ON id=game WHERE owner=$p0 AND id=$p1",User,id);
        using var r=c.ExecuteReader();
        return r.Read()?(r.GetString(0),r.GetInt32(1)):("",0);
    }
    public void Info(long id,string genre,int rating)=>Run("INSERT OR REPLACE INTO card_info SELECT id,$p0,$p1 FROM games WHERE owner=$p2 AND id=$p3",genre.Trim(),Math.Clamp(rating,0,5),User,id);
    public byte[]? ShelfArt(long id){
        using var c=Cmd("SELECT image FROM shelf_art JOIN shelves ON id=shelf WHERE owner=$p0 AND id=$p1",User,id);
        return c.ExecuteScalar() as byte[];
    }
    public void ShelfArt(long id,byte[]? image)=>Run("INSERT OR REPLACE INTO shelf_art SELECT id,$p0 FROM shelves WHERE owner=$p1 AND id=$p2",image,User,id);
}
