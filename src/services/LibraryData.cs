using System;
using System.Collections.Generic;

sealed partial class Store
{
    public string Description(long game){
        using var c=Cmd("SELECT description FROM notes JOIN games ON games.id=notes.game WHERE game=$p0 AND owner=$p1",game,User);
        return c.ExecuteScalar() as string??"";
    }
    public void Describe(long game,string text)=>Run("INSERT OR REPLACE INTO notes SELECT id,$p0 FROM games WHERE id=$p1 AND owner=$p2",text.Trim(),game,User);
    public List<(long id,string name)> Shelves(){
        var items=new List<(long,string)>();
        using var c=Cmd("SELECT id,name FROM shelves WHERE owner=$p0 ORDER BY name",User);
        using var r=c.ExecuteReader();
        while(r.Read())items.Add((r.GetInt64(0),r.GetString(1)));
        return items;
    }
    public long CreateShelf(string name){
        name=name.Trim();
        if(name.Length is 0 or >40)throw new Exception("Введите название до 40 символов.");
        foreach(var shelf in Shelves())if(shelf.name.Equals(name,StringComparison.OrdinalIgnoreCase))throw new Exception("Такая коллекция уже есть.");
        Run("INSERT INTO shelves(owner,name) VALUES($p0,$p1)",User,name);
        return Number("SELECT last_insert_rowid()");
    }
    public HashSet<long> Members(long shelf){
        var ids=new HashSet<long>();
        using var c=Cmd("SELECT game FROM shelf_games JOIN shelves s ON s.id=shelf JOIN games g ON g.id=game WHERE shelf=$p0 AND s.owner=$p1 AND g.owner=$p1",shelf,User);
        using var r=c.ExecuteReader();
        while(r.Read())ids.Add(r.GetInt64(0));
        return ids;
    }
    public void Assign(long shelf,long game,bool add){
        const string allowed=" WHERE EXISTS(SELECT 1 FROM shelves WHERE id=$p0 AND owner=$p2) AND EXISTS(SELECT 1 FROM games WHERE id=$p1 AND owner=$p2)";
        Run(add?"INSERT OR IGNORE INTO shelf_games SELECT $p0,$p1"+allowed:"DELETE FROM shelf_games"+allowed+" AND shelf=$p0 AND game=$p1",shelf,game,User);
    }
    public void DropShelf(long shelf)=>Run("DELETE FROM shelves WHERE id=$p0 AND owner=$p1",shelf,User);
}
