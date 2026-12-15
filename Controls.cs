using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using System.Windows.Markup;

partial class Hub
{
    const string Ink="#161719",Panel="#202123",Quiet="#B3B6B9",Mint="#80E7C1",White="#F2F4F4",Rail="#101113",Raised="#303235";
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
            "games"=>"M3 3H10V10H3Z M14 3H21V10H14Z M3 14H10V21H3Z M14 14H21V21H14Z",
            "star"=>"M12 2L15.2 8.6 22 9.5 17 14.4 18.3 21.5 12 18 5.7 21.5 7 14.4 2 9.5 8.8 8.6Z",
            "stats"=>"M3 3V21H22 M8 16V10 M13 16V5 M18 16V8",
            "user"=>"M16 7A4 4 0 1 1 8 7A4 4 0 1 1 16 7 M4 21V19Q4 14 12 14Q20 14 20 19V21",
            "admin"=>"M12 2L21 6V11Q21 18 12 22Q3 18 3 11V6Z M8 12L11 15 16 9",
            "search"=>"M17 10A7 7 0 1 1 3 10A7 7 0 1 1 17 10 M15 15L21 21",
            "add"=>"M5 12H19 M12 5V19",
            "edit"=>"M4 16L17 3Q18 2 19 3L21 5Q22 6 21 7L8 20 3 21Z M15 5L19 9",
            "delete"=>"M3 6H21 M9 6V3H15V6 M5 6L6 21H18L19 6 M10 10V17 M14 10V17",
            "play"=>"M6 4L20 12 6 20Z",
            "stop"=>"M5 5H19V19H5Z",
            "exit"=>"M10 3H4V21H10 M10 12H22 M17 7L22 12 17 17",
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
        AutomationProperties.SetName(b,text!=""?text:icon switch{"star"=>"Избранное","delete"=>"Убрать из библиотеки","edit"=>"Изменить карточку",_=>"Выйти"});
        return b;
    }
    static ControlTemplate FieldSkin(Type type)=>(ControlTemplate)XamlReader.Parse($$"""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="{{type.Name}}">
          <Border Name="edge" Background="{TemplateBinding Background}" BorderThickness="1" BorderBrush="#3B3D40" CornerRadius="8">
            <ScrollViewer Name="PART_ContentHost" VerticalAlignment="Center" Margin="8,0"/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="edge" Property="BorderBrush" Value="#80E7C1"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
        """);
    static UIElement Brand()=>Row(Mark("pad",Mint,32),Gap(12),T("GameHub",22,White,true));
}

