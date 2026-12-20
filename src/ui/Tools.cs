using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Controls.Primitives;
using System.Collections.Generic;

partial class Hub
{
    static readonly ControlTemplate OptionSkin=(ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="MenuItem">
          <Border Name="item" Padding="12,8" Background="Transparent" CornerRadius="6">
            <TextBlock Text="{Binding Header, RelativeSource={RelativeSource TemplatedParent}}" Foreground="{TemplateBinding Foreground}" TextTrimming="CharacterEllipsis" FontSize="14"/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsHighlighted" Value="True"><Setter TargetName="item" Property="Background" Value="#304139"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
        """);
    static readonly ControlTemplate MenuSkin=(ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="ContextMenu">
          <Border Background="{TemplateBinding Background}" Padding="4" CornerRadius="10"
                  BorderBrush="#394541" BorderThickness="1" SnapsToDevicePixels="True">
            <ScrollViewer MaxHeight="320" HorizontalScrollBarVisibility="Disabled" VerticalScrollBarVisibility="Auto">
              <ItemsPresenter KeyboardNavigation.DirectionalNavigation="Cycle"/>
            </ScrollViewer>
          </Border>
        </ControlTemplate>
        """);
    static ContextMenu Menu(){
        var menu=new ContextMenu{Template=MenuSkin,MinWidth=164,MaxWidth=360,HasDropShadow=false,Background=Paint(Panel),Foreground=Paint(White),BorderBrush=Paint(Raised),Padding=new Thickness(4)};
        return menu;
    }
    static void Option(ContextMenu menu,string name,Action action){
        var option=new MenuItem{Header=name,Foreground=Paint(White),Template=OptionSkin};
        option.Click+=(_,_)=>{menu.IsOpen=false;Safe(action);};
        menu.Items.Add(option);
    }
    static Button Selector(string label,IEnumerable<string> options,Action<string> select){
        var menu=Menu();
        foreach(var value in options){
            Option(menu,value,()=>select(value));
            if(value==label)((MenuItem)menu.Items[^1]).Foreground=Paint(Mint);
        }
        Button button=null!;
        button=Btn("",()=>{
            menu.PlacementTarget=button;menu.MinWidth=Math.Max(164,button.ActualWidth);
            menu.Placement=PlacementMode.Bottom;menu.VerticalOffset=4;menu.IsOpen=true;
        },Panel);
        button.Tag=menu;
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        button.Content=Split(Line(label,14,White,true),Mark("down",Quiet,16));
        System.Windows.Automation.AutomationProperties.SetName(button,label);
        button.ToolTip=label;return button;
    }
    static string Platform(Game g)=>Steam.Id(g.Path)>0?"Steam":g.Category=="Epic Games"?"Epic Games":Shortcuts.Web(g.Path)?"Веб":g.Path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)?"Ярлык":"Windows";
    void Recycle(){
        var items=db.Games(true);
        var win=Dialog("Корзина","Восстановление вернёт время, историю и коллекции.",null);
        win.Width=620;
        var panel=(StackPanel)((Border)win.Content).Child;
        var rows=Stack();
        if(items.Count==0)rows.Children.Add(T("Корзина пуста",15,Quiet));
        foreach(var game in items){
            void Done(){win.Close();selectedShelf=0;query="";libraryPage=0;ShowPage(0);}
            rows.Children.Add(Split(Stack(Line(game.Title,15,White,true),Digits(game.Seconds,13,Quiet)),Row(
                Btn("Восстановить",()=>{db.Recover(game.Id);Done();},Raised,Mint),Gap(8),
                Btn("Удалить навсегда",()=>{
                    if(Prompt("Удалить навсегда?",game.Title+" и история её сеансов будут удалены из GameHub. Файлы останутся на диске.","Удалить")){
                        db.Remove(game.Id);Done();
                    }
                },Panel,"#FFAF99"))));
            rows.Children.Add(Gap(12));
        }
        panel.Children.Insert(panel.Children.Count-1,new ScrollViewer{Content=rows,MaxHeight=320,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        win.ShowDialog();
    }
    void ShelfBanner(){
        var bytes=db.ShelfArt(selectedShelf);
        if(PictureOrDefault(bytes,1080) is ImageSource image){
            body.Children.Add(new Border{Height=132,CornerRadius=new CornerRadius(12),Background=new ImageBrush(image){Stretch=Stretch.UniformToFill}});
            body.Children.Add(Gap(12));
        }
        void Apply(byte[]? picture){db.ShelfArt(selectedShelf,picture);ShowPage(0);}
        var buttons=Row(Btn("Обложка коллекции",()=>{if(SelectPicture(this,1280) is byte[] data)Apply(data);}));
        if(bytes!=null)buttons.Children.Add(Btn("Снять обложку",()=>Apply(null),Ink,Quiet));
        body.Children.Add(buttons);body.Children.Add(Gap(8));
    }
    void CardMenu(Border card,Game game,params Button[] actions){
        var menu=Menu();
        Option(menu,"Об игре",()=>GameDetails(game));
        var names=new[]{sessions.ContainsKey(game.Id)?"Завершить":"Играть",game.Star?"Из избранного":"В избранное","Изменить карточку","В корзину"};
        for(int i=0;i<actions.Length;i++){
            var button=actions[i];
            Option(menu,names[i],()=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)));
        }
        card.ContextMenu=menu;
        if(IsVisible&&SystemParameters.ClientAreaAnimation)card.BeginAnimation(OpacityProperty,Motion(0,1,180));
    }
    void Score(Game game){
        var info=db.Info(game.Id);
        var genre=Input(info.genre);genre.MaxLength=36;genre.Width=160;
        var stars=Row();var value=info.rating;
        void Draw(){
            stars.Children.Clear();
            for(int i=1;i<=5;i++){
                int level=i;
                var b=Btn("",()=>{value=value==level?0:level;db.Info(game.Id,info.genre,value);Draw();},Panel);
                b.Content=Mark("star",level<=value?"#F3CF82":Quiet,20,level<=value);
                b.ToolTip=level+" из 5 · повторное нажатие снимает оценку";b.Width=36;b.Padding=new Thickness(0);
                stars.Children.Add(b);
            }
        }
        Draw();
        body.Children.Add(Box(Split(Row(T("Жанр",14,Quiet),Gap(8),genre,Gap(8),Btn("Сохранить",()=>{
            db.Info(game.Id,genre.Text,value);info=db.Info(game.Id);Toast("Жанр сохранён");
        })),Row(T("Моя оценка",14,Quiet),Gap(8),stars)),Panel,12));
        body.Children.Add(Gap(12));
    }
    static IEnumerable<DesktopItem> StartGames(){
        foreach(var key in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms}){
            var root=Environment.GetFolderPath(key);
            if(!Directory.Exists(root))continue;
            var options=new EnumerationOptions{RecurseSubdirectories=true,MaxRecursionDepth=4,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint};
            foreach(var path in Directory.EnumerateFiles(root,"*.lnk",options)){
                if(path.Contains(@"\Games\",StringComparison.OrdinalIgnoreCase)||path.Contains(@"\Игры\",StringComparison.OrdinalIgnoreCase))
                    yield return new DesktopItem(path,"Меню Пуск");
            }
        }
    }
    List<(string name,string path,string source)> Discover(){
        var results=new List<(string,string,string)>();
        var paths=db.Games().Select(g=>g.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var library=db.Games();
        foreach(var entry in Steam.Scan(Steam.Root))
            if(!entry.Exists(library)&&paths.Add(entry.Link))results.Add((entry.Name,entry.Link,"Steam"));
        var epic=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),@"Epic\EpicGamesLauncher\Data\Manifests");
        if(Directory.Exists(epic))foreach(var file in Directory.EnumerateFiles(epic,"*.item")){
            try{
                using var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
                var item=doc.RootElement;
                if(!item.TryGetProperty("LaunchExecutable",out var exe)||!item.TryGetProperty("InstallLocation",out var dir)||!item.TryGetProperty("DisplayName",out var name))continue;
                var path=Path.GetFullPath(Path.Combine(dir.GetString()!,exe.GetString()!));
                if(path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(path)&&paths.Add(path))results.Add((name.GetString()!,path,"Epic Games"));
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException or ArgumentException){}
        }
        foreach(var item in Shortcuts.List().Concat(StartGames())){
            try{
                var path=StorePath(item);
                if(!Shortcuts.Web(path)&&paths.Add(path))results.Add((item.Title,path,item.Source));
            }catch(Exception e)when(e is IOException or InvalidDataException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException){}
        }
        return results;
    }
    void DiscoverGames(){
        var found=Discover();
        var dialog=Dialog("Автопоиск","Steam, Epic Games, ярлыки рабочего стола и папки игр в меню «Пуск». Отметьте нужные игры и программы.","Добавить");
        dialog.Width=600;
        var panel=(StackPanel)((Border)dialog.Content).Child;
        var rows=Stack();
        var selected=new HashSet<string>();
        foreach(var item in found){
            var box=new CheckBox{Content=Line(item.name+"   ·   "+item.source,14),ToolTip=item.path,Padding=new Thickness(8,0,0,0),Height=32,VerticalContentAlignment=VerticalAlignment.Center};
            box.Checked+=(_,_)=>selected.Add(item.path);box.Unchecked+=(_,_)=>selected.Remove(item.path);
            rows.Children.Add(box);
        }
        if(found.Count==0)rows.Children.Add(T("Новых игр и ярлыков нет",14,Quiet));
        panel.Children.Insert(panel.Children.Count-1,new ScrollViewer{Content=rows,MaxHeight=300,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        if(dialog.ShowDialog()!=true||selected.Count==0)return;
        foreach(var item in found.Where(x=>selected.Contains(x.path)))db.Add(item.name,item.path,item.source);
        selectedShelf=0;query="";libraryPage=0;ShowPage(0);Toast("Добавлено игр и программ   ·   "+selected.Count);
    }
}
