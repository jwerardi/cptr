using System;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;

class OverlayThemes {
 static void Draw(Form f,Graphics g,int x,int y){
  using(var image=new Bitmap(f.Width,f.Height,System.Drawing.Imaging.PixelFormat.Format24bppRgb)){
   foreach(Control child in f.Controls)child.Visible=false;
   f.DrawToBitmap(image,f.ClientRectangle);
   foreach(Control child in f.Controls)child.Visible=true;
   foreach(Control child in f.Controls){
    using(var layer=new Bitmap(child.Width,child.Height))
    using(var parent=Graphics.FromImage(image)){
     child.DrawToBitmap(layer,child.ClientRectangle);
     parent.TranslateTransform(child.Left,child.Top);
     if(child.Region!=null)parent.Clip=child.Region;
     parent.DrawImageUnscaled(layer,0,0);
    }
   }
   var state=g.Save();
   g.TranslateTransform(x,y);
   if(f.Region!=null)g.Clip=f.Region;
   g.DrawImageUnscaled(image,0,0);
   g.Restore(state);
  }
 }
 [STAThread] static void Main(string[] args){
  Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
  Application.EnableVisualStyles();
  var capture=new Rectangle(10,10,320,240);
  int calls=0;
  using(var bar=new RecordingBar(capture,()=>calls++))
  using(var countdown=new Countdown(capture,true,3,()=>{}))
  using(var bitmap=new Bitmap(bar.Width*3+242,64+Theme.All.Length*(bar.Height+20)))
  using(var g=Graphics.FromImage(bitmap))
  using(var font=new Font("Segoe UI",16,FontStyle.Bold,GraphicsUnit.Pixel)){
   g.Clear(Color.FromArgb(213,220,229));
   g.DrawString("Appearance",font,Brushes.MidnightBlue,18,22);
   g.DrawString("Countdown",font,Brushes.MidnightBlue,180,22);
   g.DrawString("Recording",font,Brushes.MidnightBlue,200+bar.Width,22);
   g.DrawString("Saving",font,Brushes.MidnightBlue,220+bar.Width*2,22);
   int y=60;
   foreach(var theme in Theme.All){
    Theme.Current=theme;
    bar.ApplyTheme();countdown.ApplyTheme();
    var stop=(Button)bar.Controls[0];
    if(!stop.Enabled||stop.Text!="Stop"||bar.BackColor!=(theme.XP?theme.Title:theme.Surface)||countdown.BackColor!=bar.BackColor)throw new Exception(theme.Name);
    g.DrawString(theme.Name,font,Brushes.MidnightBlue,18,y+bar.Height/2-10);
    Draw(countdown,g,180,y+(bar.Height-countdown.Height)/2);
    Draw(bar,g,200+bar.Width,y);
    typeof(Button).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(stop,new object[]{EventArgs.Empty});
    using(var saving=new RecordingBar(capture,()=>{})){
     saving.Saving();saving.ApplyTheme();
     if(saving.Controls[0].Enabled)throw new Exception("Stop still enabled");
     Draw(saving,g,220+bar.Width*2,y);
    }
    y+=bar.Height+20;
   }
   if(calls!=Theme.All.Length)throw new Exception("Stop callback count");
   if(args.Length==1)bitmap.Save(args[0],System.Drawing.Imaging.ImageFormat.Png);
   Console.WriteLine("Passed "+calls+" appearances and Stop callbacks");
  }
 }
}
