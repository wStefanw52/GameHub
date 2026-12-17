using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

partial class Hub
{
    void SavePlayers(){
        var dialog=new SaveFileDialog{Filter="Книга Excel|*.xlsx",FileName=$"GameHub-{DateTime.Now:yyyyMMdd-HHmmss}.xlsx"};
        if(dialog.ShowDialog(this)!=true)return;
        using var data=new MemoryStream();
        db.ExportPlayers(data);
        using(var file=File.Create(dialog.FileName)){data.Position=0;data.CopyTo(file);}
        Toast("Статистика сохранена в Excel");
    }
    void ResetPlayer(long id,string login){
        var window=Dialog("Сброс пароля",login+"   ·   От 8 до 128 символов","Сохранить");
        var panel=(StackPanel)((Border)window.Content).Child;
        var password=ProfilePassword();var repeat=ProfilePassword();
        panel.Children.Insert(panel.Children.Count-1,Stack(ProfileField("Новый пароль",password),Gap(12),
            ProfileField("Повторите пароль",repeat),Gap(20)));
        if(window.ShowDialog()!=true)return;
        if(password.Password!=repeat.Password)throw new Exception("Пароли не совпадают.");
        db.ResetPassword(id,password.Password);
        ShowPage(4);Toast("Пароль изменён");
    }
}
