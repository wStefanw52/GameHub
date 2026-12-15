using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class IconReader
{
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern uint ExtractIconEx(string path,int index,out IntPtr large,IntPtr small,uint count);
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr handle);

    public static ImageSource? Read(string path){
        if(!File.Exists(path))return null;
        ExtractIconEx(path,0,out var handle,IntPtr.Zero,1);
        if(handle==IntPtr.Zero)return null;
        try{
            var icon=Imaging.CreateBitmapSourceFromHIcon(handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            icon.Freeze();return icon;
        }catch(ArgumentException){return null;}
        finally{DestroyIcon(handle);}
    }
}
