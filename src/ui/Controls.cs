using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using System.Windows.Markup;

partial class Hub
{
    const string Ink="#121515",Panel="#1C2020",Quiet="#A7B9B0",White="#F2F7F4",Rail="#0E1111",Raised="#2B3131";
    static string Mint="#61E59F";
    static TextBlock Digits(long seconds,double size=16,string color=White){
        var label=T(Clock(seconds),size,color);
        label.FontFamily=new FontFamily("Consolas");
        return label;
    }
    static TextBlock Line(string value,double size=14,string color=White,bool bold=false){
        var t=T(value,size,color,bold);
        t.TextWrapping=TextWrapping.NoWrap;t.TextTrimming=TextTrimming.CharacterEllipsis;t.ToolTip=value;
        return t;
    }
    static FrameworkElement Mark(string key,string color,double size=18,bool solid=false){
        string path=key switch{
            "about"=>"M12 2A10 10 0 1 1 11.99 2 M12 11V17 M12 7V7.5",
            "down"=>"M6 9L12 15 18 9",
            "smallgrid"=>"M3 3H7V7H3Z M10 3H14V7H10Z M17 3H21V7H17Z M3 10H7V14H3Z M10 10H14V14H10Z M17 10H21V14H17Z M3 17H7V21H3Z M10 17H14V21H10Z M17 17H21V21H17Z",
            "previous"=>"M15 5L8 12 15 19",
            "next"=>"M9 5L16 12 9 19",
            "home"=>"M3 11L12 3 21 11V21H15V14H9V21H3Z",
            "history"=>"M3 4V10H9 M3 10A9 9 0 1 1 4 17 M12 7V12L16 14",
            "settings"=>"M3 6H8 M12 6H21 M3 17H13 M17 17H21 M8 4H12V8H8Z M13 15H17V19H13Z",
            "games"=>"M3 3H10V10H3Z M14 3H21V10H14Z M3 14H10V21H3Z M14 14H21V21H14Z",
            "star"=>"M12 2L15.2 8.6 22 9.5 17 14.4 18.3 21.5 12 18 5.7 21.5 7 14.4 2 9.5 8.8 8.6Z",
            "stats"=>"M3 5H21V21H3Z M3 10H21 M8 3V7 M16 3V7 M8 15H10 M14 15H16",
            "lock"=>"M5 10H19V21H5Z M8 10V7A4 4 0 0 1 16 7V10 M12 14V17",
            "medal"=>"M7 3H17L15 10H9Z M12 10A6 6 0 1 0 12.01 10 M10 16L12 14 14 16 12 18Z",
            "user"=>"M16 7A4 4 0 1 1 8 7A4 4 0 1 1 16 7 M4 21V19Q4 14 12 14Q20 14 20 19V21",
            "admin"=>"M12 2L21 6V11Q21 18 12 22Q3 18 3 11V6Z M8 12L11 15 16 9",
            "search"=>"M17 10A7 7 0 1 1 3 10A7 7 0 1 1 17 10 M15 15L21 21",
            "add"=>"M5 12H19 M12 5V19",
            "edit"=>"M4 16L17 3Q18 2 19 3L21 5Q22 6 21 7L8 20 3 21Z M15 5L19 9",
            "delete"=>"M3 6H21 M9 6V3H15V6 M5 6L6 21H18L19 6 M10 10V17 M14 10V17",
            "play"=>"M6 4L20 12 6 20Z",
            "stop"=>"M5 5H19V19H5Z",
            "exit"=>"M10 3H4V21H10 M10 12H22 M17 7L22 12 17 17",
            "picture"=>"M3 4H21V20H3Z M3 16L9 10 14 15 17 12 21 16 M17 8H17.2",
            "pad"=>"M8 5H16Q20 5 21 10L23 18Q22 22 17 16H7Q2 22 1 18L3 10Q4 5 8 5Z M5 11H9 M7 9V13 M15 12H15.5 M18 10H18.5",
            _=>throw new ArgumentException(key)};
        var canvas=new Canvas{Width=24,Height=24};
        canvas.Children.Add(new System.Windows.Shapes.Path{
            Data=Geometry.Parse(path),Stroke=Paint(color),StrokeThickness=2,Fill=solid?Paint(color):null,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round});
        return new Viewbox{Child=canvas,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
    }
    static Button ActionButton(string icon,string text,Action action,string bg=Raised,string color=White,bool fill=false){
        var b=Btn(text,action,bg,color);
        var glyph=Mark(icon,color,18,fill);
        b.Content=text==""?glyph:Row(glyph,Gap(8),T(text,14,color,true));
        if(text==""){b.Width=36;b.Padding=new Thickness(0);}
        AutomationProperties.SetName(b,text!=""?text:icon switch{"star"=>"Избранное","delete"=>"Убрать из библиотеки","edit"=>"Изменить карточку","previous"=>"Предыдущая игра","next"=>"Следующая игра","stop"=>"Завершить сеанс",_=>"Выйти"});
        return b;
    }
    static ControlTemplate FieldSkin(Type type)=>(ControlTemplate)XamlReader.Parse($$"""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="{{type.Name}}">
          <Border Name="edge" Background="{TemplateBinding Background}" BorderThickness="1" BorderBrush="#3B3D40" CornerRadius="8">
            <ScrollViewer Name="PART_ContentHost" VerticalAlignment="Center" Margin="8,0"/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="edge" Property="BorderBrush" Value="{DynamicResource MintBrush}"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
        """);
    static UIElement Brand()=>Row(Mark("pad",Mint,32),Gap(12),T("GameHub",22,White,true));
}
