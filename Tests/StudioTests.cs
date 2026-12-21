using System;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;

class StudioTests {
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr window,int message,IntPtr w,IntPtr l);
 [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point p);
 static void ScrollCheck(bool vertical){
  using(var rail=new TimelineScroll(vertical){Width=vertical?20:240,Height=vertical?240:20,Maximum=99,LargeChange=20,SmallChange=2}){
   int last=-1;rail.Scroll+=(s,e)=>last=e.NewValue;
   Action<string,int> pointer=(name,n)=>typeof(TimelineScroll).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(rail,new object[]{new MouseEventArgs(MouseButtons.Left,1,vertical?10:n,vertical?n:10,0)});
   pointer("OnMouseDown",230);rail.Capture=false;Check(last==2,"step");
   pointer("OnMouseDown",153);rail.Capture=false;Check(last==22,"page");
   pointer("OnMouseDown",75);pointer("OnMouseMove",235);Check(last==80,"drag limit");
   pointer("OnMouseMove",0);Check(last==0,"reverse drag");rail.Capture=false;
  }
 }
 static void Check(bool ok,string what){if(!ok)throw new Exception(what);}
 static void Draw(Form f,string path){
  using(var bitmap=new Bitmap(f.Width,f.Height)){
   f.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));bitmap.Save(path);
  }
 }
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr window,int index);
 static void Layout(StudioWindow f){
  Check((GetWindowLong(f.Handle,-16)&0x00C00000)==0,"native caption present");
  var start=f.PointToScreen(Point.Empty);
  Check(start.Y-f.Top<=start.X-f.Left+1,"extra top bar");
  var caption=f.Controls.Cast<Control>().First(c=>c.GetType().Name=="CaptionStrip");
  Check(caption.Width==f.ClientSize.Width,"caption width");
  var p=caption.PointToScreen(new Point(200,caption.Height/2));
  Check(SendMessage(f.Handle,132,IntPtr.Zero,(IntPtr)((p.Y<<16)|(p.X&65535))).ToInt32()==2,"drag region");
  var buttons=caption.Controls.Cast<Button>().ToArray();
  bool called=false;f.ShowPreferences=()=>called=true;
  buttons.Single(b=>b.AccessibleName=="Settings").PerformClick();Check(called,"settings");
  var pin=buttons.Single(b=>b.AccessibleName=="Always on top");
  pin.PerformClick();Check(f.TopMost,"pin");pin.PerformClick();Check(!f.TopMost,"unpin");
  var bar=f.Controls.Cast<Control>().FirstOrDefault(c=>c is Panel&&c!=caption);
  var controls=(bar??f).Controls.Cast<Control>().OfType<Button>().Where(b=>b.Visible).ToArray();
  foreach(var b in controls){
   Check(b.Left>=0&&b.Right<=b.Parent.Width&&b.Top>=(bar==null?caption.Height:0),"clipped "+b.Text+" "+b.Bounds);
   foreach(var other in controls)if(other!=b)Check(!b.Bounds.IntersectsWith(other.Bounds),"overlap "+b.Text+" "+other.Text);
  }
 }
 const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
 static object Invoke(Form f,string method,params object[] args){
  return f.GetType().GetMethod(method,Private).Invoke(f,args);
 }
 static bool Press(Form f,Keys key=Keys.D,bool repeat=false){
  var msg=Message.Create(f.Handle,0x100,(IntPtr)(int)key,(IntPtr)(repeat?1<<30:0));
  return key==Keys.D?f.PreProcessMessage(ref msg):(bool)Invoke(f,"ProcessCmdKey",msg,key);
 }
 static void ClipChecks(VideoEditor editor,string folder){
  Func<string,object> read=k=>typeof(VideoEditor).GetField(k,Private).GetValue(editor);
  Func<Cut> current=()=>(Cut)read("cut");
  Func<double,int> at=t=>(int)Invoke(editor,"At",t);
  Action<string,Point> mouse=(name,p)=>Invoke(editor,name,new MouseEventArgs(MouseButtons.Left,1,p.X,p.Y,0));
  Action<Point,Point> drag=(a,b)=>{
   mouse("OnMouseDown",a);mouse("OnMouseMove",b);mouse("OnMouseUp",b);
  };
  Action<string> click=title=>editor.Controls.OfType<Button>().Single(b=>b.Text==title).PerformClick();
  Theme.Current=Theme.Find("Windows XP Dark");editor.ApplyTheme();
  click("Crop");
  var r=(Rectangle)read("canvas");
  drag(new Point(r.Left+r.Width/4,r.Top+r.Height/4),new Point(r.Right-r.Width/4,r.Bottom-r.Height/4));
  Check(Math.Abs(current().crop.Width-640)<10&&current().cues.Count==0,"video crop");
  int y=(int)typeof(VideoEditor).GetProperty("Y",Private).GetValue(editor,null)+(int)Invoke(editor,"U",84);
  drag(new Point(at(0),y),new Point(at(2),y));
  drag(new Point(at(32),y),new Point(at(30),y));
  Check(Math.Abs(current().Length-28)<.1,"trim handles");
  drag(new Point(at(18),y),new Point(at(10),y));
  Check(((Button)read("cutSelection")).Enabled,"reverse selection");
  Draw(editor,Path.Combine(folder,"video-selection.png"));
  click("Cut selection");
  Check(Math.Abs(current().Length-20)<.1&&Math.Abs(current().Next(12)-18)<.1,"cut and skip");
  Press(editor,Keys.Control|Keys.Z);Check(Math.Abs(current().Length-28)<.1,"undo cut");
  Press(editor,Keys.Control|Keys.Y);Check(Math.Abs(current().Length-20)<.1,"redo cut");
  click("Reset trim");Check(current().Length==32&&!current().crop.IsEmpty,"reset trim only");
  click("Reset crop");Check(current().crop.IsEmpty,"reset crop");
  Console.WriteLine("Crop, handles, reverse selection, splice, undo, redo and resets passed");
 }
 static void DeleteChecks(Markup photo,VideoEditor video){
  var doc=(CanvasHistory)typeof(Markup).GetField("doc",Private).GetValue(photo);
  var selected=typeof(Markup).GetField("selected",Private);
  var mark=new Stroke{tool=Mark.Box,color=Color.Red,width=2};
  mark.points.Add(new Point(20,20));mark.points.Add(new Point(60,60));
  doc.Add(mark);
  Press(photo);Press(photo);Check(doc.Items.Count==1,"no selection");
  selected.SetValue(photo,0);
  Press(photo);Press(photo,Keys.D,true);Check(doc.Items.Count==1,"held D");
  Press(photo);System.Threading.Thread.Sleep(660);Press(photo);Check(doc.Items.Count==1,"slow pair");
  Press(photo,Keys.X);Press(photo);Check(doc.Items.Count==1,"intervening key");
  Press(photo,Keys.Control|Keys.D);Press(photo);Check(doc.Items.Count==1,"modified D");
  Invoke(photo,"OnDeactivate",EventArgs.Empty);
  Press(photo);Check(doc.Items.Count==1,"lost focus");
  Press(photo);Check(doc.Items.Count==0,"delete photo mark");
  Press(photo,Keys.Control|Keys.Z);Check(doc.Items.Count==1,"undo dd");
  selected.SetValue(photo,0);Press(photo,Keys.Delete);Check(doc.Items.Count==0,"Delete key");
  Invoke(photo,"SelectMode",Mark.Text);Invoke(photo,"BeginStroke",new Point(10,10));
  Check(!Press(photo)&&!Press(photo),"text entry");Press(photo,Keys.Escape);
  var cutField=typeof(VideoEditor).GetField("cut",Private);
  var cut=(Cut)cutField.GetValue(video);
  for(int i=0;i<4;i++)cut.cues.Add(new Cue{art=mark,start=i,end=i+2});
  Invoke(video,"SelectRow",0,false);Press(video);
  Invoke(video,"SelectRow",1,false);Invoke(video,"SelectRow",3,true);Press(video);
  Check(cut.cues.Count==4,"new selection cancels first D");
  Press(video);Check(cut.cues.Count==1&&cut.cues[0].start==0,"delete track range");
  Press(video,Keys.Control|Keys.Z);Check(((Cut)cutField.GetValue(video)).cues.Count==4,"undo range");
  Invoke(video,"SelectRow",2,false);Press(video);Press(video);
  Check(((Cut)cutField.GetValue(video)).cues.Count==3,"single video mark");
  Console.WriteLine("Double D, repeat, timeout, focus, text, selection, group deletion and undo passed");
 }
 [STAThread] static void Main(string[] args){
  Application.EnableVisualStyles();
  Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
  ScrollCheck(false);ScrollCheck(true);
  using(var photo=new Markup(args[0],(p,b)=>{},f=>{}))
  using(var movie=new VideoEditor(new Movie{w=1280,h=800,pw=1280,ph=800,duration=32,file="Sunset.mp4"},args[1],p=>{},f=>{})){
   typeof(VideoEditor).GetField("frame",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(movie,new Bitmap(args[0]));
   typeof(VideoEditor).GetField("closing",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(movie,true);
   photo.Text+="   ·   Sunset.png";
   foreach(StudioWindow window in new StudioWindow[]{photo,movie}){
    window.Icon=new Icon("Source/cptr.ico");
    window.StartPosition=FormStartPosition.Manual;window.Location=new Point(-16000,0);
    window.Show();Application.DoEvents();
    foreach(var t in Theme.All){
     Theme.Current=t;if(window==photo)photo.ApplyTheme();else movie.ApplyTheme();
     window.Size=window.MinimumSize;Layout(window);
     window.Size=new Size(1176,814);Layout(window);
     if(t.DarkXP||t.Name=="Windows 95 Dark"||t.Name=="Moonwell")Draw(window,Path.Combine(args[1],window.GetType().Name+t.Name+".png"));
    }
    var title=window.Controls.Cast<Control>().First(c=>c.GetType().Name=="CaptionStrip");
    var maximize=title.Controls.Cast<Button>().Single(b=>b.AccessibleName=="Maximize");
    maximize.PerformClick();Application.DoEvents();
    Check(window.WindowState==FormWindowState.Maximized,"maximize");Layout(window);
    maximize.PerformClick();Application.DoEvents();
    Check(window.WindowState==FormWindowState.Normal,"restore");Layout(window);
    var top=window.PointToScreen(new Point(200,-1));
    Check(SendMessage(window.Handle,132,IntPtr.Zero,(IntPtr)((top.Y<<16)|(top.X&65535))).ToInt32()==12,"top resize");
    if(args.Length>2){
     Theme.Current=Theme.Find("Midnight 95");
     if(window==photo)photo.ApplyTheme();else movie.ApplyTheme();
     window.Location=new Point(50,50);window.TopMost=true;window.Activate();
     window.Refresh();Application.DoEvents();System.Threading.Thread.Sleep(350);
     var caption=window.Controls.Cast<Control>().First(c=>c.GetType().Name=="CaptionStrip");
     foreach(Button button in caption.Controls){
      var pt=button.PointToScreen(new Point(button.Width/2,button.Height/2));
      Check(WindowFromPoint(pt)==button.Handle,"live hit test "+button.AccessibleName);
     }
     using(var image=new Bitmap(window.Width,125)){
      using(var g=Graphics.FromImage(image))g.CopyFromScreen(window.Location,Point.Empty,image.Size);
      image.Save(Path.Combine(args[1],"live"+window.GetType().Name+".png"));
     }
    }
    if(window==movie)ClipChecks(movie,args[1]);
    window.Hide();
   }
   DeleteChecks(photo,movie);
  }
  Console.WriteLine("Studio caption actions, theme changes and toolbar layout passed");
 }
}
