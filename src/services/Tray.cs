using System;
using System.Threading;
using System.Windows;
using Drawing=System.Drawing;
using Forms=System.Windows.Forms;

partial class Hub
{
    sealed class TrayRenderer : Forms.ToolStripRenderer
    {
        static Drawing.Color ColorOf(string hex)=>Drawing.ColorTranslator.FromHtml(hex);
        public static Forms.ContextMenuStrip Create(){
            var menu=new Forms.ContextMenuStrip{
                BackColor=ColorOf(Panel),ForeColor=ColorOf(White),ShowImageMargin=false,
                Renderer=new TrayRenderer(),Padding=new Forms.Padding(4),DropShadowEnabled=true
            };
            menu.ItemAdded+=(_,e)=>{
                if(e.Item is Forms.ToolStripMenuItem item)item.Padding=new Forms.Padding(12,8,12,8);
            };
            return menu;
        }
        protected override void OnRenderToolStripBackground(Forms.ToolStripRenderEventArgs e)
            =>e.Graphics.Clear(ColorOf(Panel));
        protected override void OnRenderToolStripBorder(Forms.ToolStripRenderEventArgs e){
            using var pen=new Drawing.Pen(ColorOf("#46494D"));
            e.Graphics.DrawRectangle(pen,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
        }
        protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e){
            if(!e.Item.Selected)return;
            using var brush=new Drawing.SolidBrush(ColorOf("#253D35"));
            e.Graphics.FillRectangle(brush,0,0,e.Item.Width,e.Item.Height);
        }
        protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e){
            e.TextColor=ColorOf(e.Item.Selected?Mint:White);
            base.OnRenderItemText(e);
        }
        protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e){
            using var line=new Drawing.Pen(ColorOf("#393C40"));
            int y=e.Item.Height/2;
            e.Graphics.DrawLine(line,8,y,e.Item.Width-8,y);
        }
    }

    Forms.NotifyIcon? tray;
    bool exiting;

    static System.IO.Stream OpenIcon()=>typeof(Hub).Assembly.GetManifestResourceStream("GameHub.ico")
        ?? throw new InvalidOperationException("Не удалось загрузить значок GameHub.");

    public void EnableTray(Application app,EventWaitHandle wake){
        var iconStream=OpenIcon();
        var icon=new System.Drawing.Icon(iconStream,Forms.SystemInformation.SmallIconSize);
        var menu=TrayRenderer.Create();
        menu.Items.Add("Открыть GameHub",null,(_,_)=>RestoreWindow());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Выйти из GameHub",null,(_,_)=>Safe(ExitLauncher));
        tray=new Forms.NotifyIcon{Icon=icon,Text="GameHub",ContextMenuStrip=menu,Visible=true};
        tray.MouseClick+=(_,e)=>{if(e.Button==Forms.MouseButtons.Left)RestoreWindow();};
        var listener=ThreadPool.RegisterWaitForSingleObject(wake,(_,_)=>{
            if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(new Action(RestoreWindow));
        },null,Timeout.Infinite,false);
        Closing+=(_,e)=>{
            if(exiting||Dispatcher.HasShutdownStarted)return;
            if(!hideOnClose){
                try{Finish(false);exiting=true;}catch(Exception error){e.Cancel=true;Prompt("Ошибка сохранения",error.Message);}
                return;
            }
            e.Cancel=true;
            Hide();
        };
        app.SessionEnding+=(_,_)=>{
            exiting=true;
            try{Finish(false);}catch(Microsoft.Data.Sqlite.SqliteException){pulse.Stop();}
        };
        app.Exit+=(_,_)=>{
            try{db.AutoBackup();}
            catch(Exception e){MessageBox.Show("Не удалось сохранить автоматическую копию. "+e.Message,"GameHub");}
            listener.Unregister(null);
            tray.Visible=false;tray.Dispose();tray=null;
            menu.Dispose();icon.Dispose();iconStream.Dispose();

        };
    }

    void RestoreWindow(){
        if(exiting)return;
        if(!IsVisible)Show();
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        if(ShowActivated)Activate();
    }

    void ExitLauncher(){
        if(exiting)return;
        Finish(false);
        exiting=true;
        Application.Current.Shutdown();
    }

    public static void TestTray(Application app){
        using var sample=new Store(":memory:");
        using var wake=new AutoResetEvent(false);
        var hub=new Hub(sample){Opacity=0,ShowActivated=false,ShowInTaskbar=false};
        hub.EnableTray(app,wake);
        using(var bitmap=hub.tray!.Icon!.ToBitmap()){
            var pixel=bitmap.GetPixel(bitmap.Width/2,bitmap.Height/5);
            if(pixel.G<=pixel.B||pixel.G<=pixel.R||hub.Icon==null)throw new Exception("Green tray icon");
        }
        var menu=hub.tray.ContextMenuStrip!;
        menu.PerformLayout();
        menu.Items[0].Select();
        using(var snapshot=new Drawing.Bitmap(menu.Width,menu.Height)){
            menu.DrawToBitmap(snapshot,new Drawing.Rectangle(0,0,menu.Width,menu.Height));
            snapshot.Save("tray-menu.png",Drawing.Imaging.ImageFormat.Png);
        }
        hub.SeedTestLibrary();
        var game=hub.db.Games()[0];
        Exception? error=null;
        hub.Loaded+=async (_,_)=>{
            try{
                await System.Threading.Tasks.Task.Yield();
                hub.Play(game);
                hub.Close();
                if(hub.IsVisible||hub.tray?.Visible!=true)throw new Exception("Tray hide");
                await System.Threading.Tasks.Task.Delay(1600);
                if(hub.sessions[game.Id].SavedMs<1||hub.db.Games()[0].Seconds<=game.Seconds)throw new Exception("Background timer");
                wake.Set();
                await System.Threading.Tasks.Task.Delay(500);
                if(!hub.IsVisible)throw new Exception("Tray restore");
                hub.Close();
                hub.ExitLauncher();
            }catch(Exception e){error=e;hub.exiting=true;app.Shutdown();}
        };
        app.Run(hub);
        if(error!=null)throw error;
        if(hub.tray!=null||hub.running)throw new Exception("Tray shutdown");
    }
}
