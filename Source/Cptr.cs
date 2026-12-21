using System;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Threading.Tasks;

[assembly:System.Reflection.AssemblyTitle("cptr")]
[assembly:System.Reflection.AssemblyProduct("cptr")]
[assembly:System.Reflection.AssemblyDescription("cptr screen capture and markup")]
class Prefs {
 public static string[] Names={"Show capture bar","Capture region","Capture display","Record region","Record display","Stop recording","Edit last (double-tap)","Delayed screenshot","Delayed recording"};
 public string[] KeysText={"Shift+Alt","Shift+Alt+4","","Shift+Alt+5","","Shift+Alt+S","Shift+Alt+E","Ctrl+Shift+Alt+4","Ctrl+Shift+Alt+5"};
 public const int EditIndex=6;
 public const int DelayedPhoto=7,DelayedVideo=8;
 public int Seconds=3,DelaySeconds=3;
 public bool AutoCopy=true;
 public bool CopyEdits=true;
 public string Appearance="cptr";
 public string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"cptr");
 public static string FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"cptr","settings.txt");
 public static Prefs Load(){
  Prefs p=new Prefs();
  try{var a=File.ReadAllLines(FileName);if(a.Length>=8){
   if(a.Length>=9)p.AutoCopy=a[8]!="off";
   if(a.Length>=10)p.Appearance=Theme.Find(a[9]).Name;
   p.CopyEdits=a.Length>=11?a[10]!="off":p.AutoCopy;
   p.Folder=a[0];p.Seconds=Math.Max(1,Math.Min(10,int.Parse(a[1])));
   Array.Copy(a,2,p.KeysText,0,6);
   bool taken=p.KeysText.Take(EditIndex).Any(IsEditDefault);
   if(a.Length>=12){
    // A later explicit rebinding to P must survive a restart.
    if(a.Length!=12||a[11]!="Shift+Alt+P"||taken)p.KeysText[EditIndex]=a[11];
   }else if(taken)p.KeysText[EditIndex]="";
   if(a.Length>=16){
    p.KeysText[DelayedPhoto]=a[13];p.KeysText[DelayedVideo]=a[14];
    int delay;if(int.TryParse(a[15],out delay)&&delay>=1&&delay<=60)p.DelaySeconds=delay;
   }else{
    // Keep custom shortcuts that predate delayed capture.
    var defaults=new Prefs().Parse();
    p.KeysText[DelayedPhoto]=p.KeysText[DelayedVideo]="";
    var used=p.Parse();
    for(int i=DelayedPhoto;i<=DelayedVideo;i++)if(!used.Contains(defaults[i]))p.KeysText[i]=new Prefs().KeysText[i];
   }
   p.Parse();
  }}catch{return new Prefs();}
  return p;
 }
 public void Save(){
  Directory.CreateDirectory(Path.GetDirectoryName(FileName));
  var a=new List<string>{Folder,Seconds.ToString()};a.AddRange(KeysText.Take(6));
  a.Add(AutoCopy?"on":"off");
  a.Add(Appearance);
  a.Add(CopyEdits?"on":"off");
  a.Add(KeysText[EditIndex]);
  a.Add("edit-binding-v2");
  a.Add(KeysText[DelayedPhoto]);a.Add(KeysText[DelayedVideo]);a.Add(DelaySeconds.ToString());
  File.WriteAllLines(FileName,a);
 }
 static bool IsEditDefault(string text){
  var parts=new HashSet<string>(text.Split('+').Select(x=>x.Trim()),StringComparer.OrdinalIgnoreCase);
  return parts.SetEquals(new[]{"Alt","Shift","E"});
 }
 public int[] Parse(){
  int[] result=new int[KeysText.Length];
  for(int i=0;i<KeysText.Length;i++){
   if(i>0 && KeysText[i].Trim()=="")continue;
   int m=0,k=0;
   foreach(string part in KeysText[i].Split('+')){
    string s=part.Trim().ToUpperInvariant();
    if(s=="ALT")m|=1;
    else if(s=="CTRL"||s=="CONTROL")m|=2;
    else if(s=="SHIFT")m|=4;
    else if(s=="WIN")m|=8;
    else{
     Keys key;
     if(s.Length==1 && char.IsDigit(s[0]))s="D"+s;
     if(k!=0||!Enum.TryParse<Keys>(s,true,out key)||!Enum.IsDefined(typeof(Keys),key)||
      !((key>=Keys.D0&&key<=Keys.D9)||(key>=Keys.A&&key<=Keys.Z)||(key>=Keys.F1&&key<=Keys.F24)||key==Keys.Space||key==Keys.PrintScreen))
      throw new Exception("Check the shortcut for "+Names[i]+".");
     k=(int)key;
    }
   }
   if((i==0&&m==0)||(i>0&&k==0)||(m==0&&k<112&&k!=44))throw new Exception("Use a modifier and key for "+Names[i]+".");
   result[i]=m|(k<<8);
   for(int j=0;j<i;j++)if(result[j]==result[i])throw new Exception("Duplicate shortcut for "+Names[i]+".");
  }
  return result;
 }
}

// Separate from the five-second plain P gesture. Unrelated typing resets only the pair.
sealed class RecentEdit {
 long until=-1,first=-1;
 Action open;
 public void Saved(long now,Action launch){until=now+60000;first=-1;open=launch;}
 public void ResetPair(){first=-1;}
 public bool Press(bool matches,long now){
  if(!matches||now>until||open==null){first=-1;return false;}
  if(first<0||now-first>600)first=now;
  else{first=-1;open();}
  return true;
 }
}

// One gesture per screenshot. The PNG writer and keyboard can finish in either order.
sealed class PaintGesture {
 readonly long start;
 readonly Action open;
 long first=-1;
 bool ready,requested,cancelled;
 public PaintGesture(long now,Action launch){start=now;open=launch;}
 public void Cancel(){cancelled=true;}
 public void Saved(){ready=true;if(requested)open();}
 public bool Press(bool plainP,long now){
  if(cancelled||requested)return false;
  if(!plainP||now-start>5000||(first>=0&&now-first>600)){Cancel();return false;}
  if(first<0)first=now;
  else{requested=true;if(ready)open();}
  return true;
 }
}

class Cptr : Form {
 [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,int mods,int key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
 delegate IntPtr Callback(int n,IntPtr w,IntPtr l);
 [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int type,Callback cb,IntPtr module,int tid);
 [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
 [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
 [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int n,IntPtr w,IntPtr l);
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
 [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h,int flags);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

 [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
 public static Icon Logo(bool active){
  using(var b=new Bitmap(32,32)){
   using(var g=Graphics.FromImage(b)){
    g.SmoothingMode=SmoothingMode.AntiAlias;
    g.FillEllipse(active?Brushes.Crimson:Brushes.MediumTurquoise,1,1,30,30);
    if(active)g.FillRectangle(Brushes.White,10,10,12,12);
    else using(var pen=new Pen(Color.FromArgb(20,30,42),3))g.DrawRectangle(pen,9,10,14,12);
   }
   var ptr=b.GetHicon();var icon=(Icon)Icon.FromHandle(ptr).Clone();DestroyIcon(ptr);return icon;
  }
 }
 [STAThread] public static void Main(string[] args){
  if(args.Length==1&&args[0]=="icon"){using(var f=File.Create("cptr.ico"))using(var i=Logo(false))i.Save(f);return;}
  bool first;
  using(var open=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,"Local\\cptr.OpenSettings.2",out first)){
   if(!first){open.Set();return;}
   try{SetProcessDpiAwarenessContext(new IntPtr(-4));}catch{}
   Application.EnableVisualStyles();
   var app=new Cptr();
   var listener=System.Threading.ThreadPool.RegisterWaitForSingleObject(open,(state,timeout)=>{
    try{app.BeginInvoke((Action)app.Settings);}catch(InvalidOperationException){}
   },null,-1,false);
   if(Array.IndexOf(args,"--settings")>=0)app.BeginInvoke((Action)app.Settings);
   Application.Run();
   listener.Unregister(null);
   app.Dispose();
  }
 }
 Prefs prefs=Prefs.Load();
 int[] combos;
 Callback callback; IntPtr hook;
 Timer hold=new Timer();
 HashSet<int> down=new HashSet<int>();
 bool fired,blocked,quitting;
 NotifyIcon tray=new NotifyIcon();
 string notificationPath;
 Icon normal=Logo(false),red=Logo(true);
 Overlay overlay; Form settings; Process recorder; RecordingBar stop;
 ToolStripMenuItem end;
 public Cptr(){
  Theme.Current=Theme.Find(prefs.Appearance);
  var menu=new ContextMenuStrip();
  Theme.Current.Menu(menu);
  end=(ToolStripMenuItem)menu.Items.Add("Stop recording",null,(s,e)=>Stop());end.Visible=false;
  for(int i=0;i<5;i++){int j=i;menu.Items.Add(Prefs.Names[i],null,(s,e)=>Run(j));}
  menu.Items.Add(new ToolStripSeparator());
  var editItem=menu.Items.Add("Edit last screenshot",null,(s,e)=>BeginInvoke((Action)(()=>OpenEditor(lastScreenshot))));
  menu.Opening+=(s,e)=>editItem.Enabled=lastScreenshot!=null&&recorder==null&&overlay==null;
  var lastVideo=menu.Items.Add("Edit last recording",null,(s,e)=>OpenVideo(lastMovie));
  var import=menu.Items.Add("Open video…",null,(s,e)=>BeginInvoke((Action)PickVideo));
  menu.Opening+=(s,e)=>{
   import.Enabled=recorder==null&&overlay==null&&!loading;
   lastVideo.Enabled=import.Enabled&&lastMovie!=null;
  };
  menu.Items.Add("Open captures",null,(s,e)=>{try{Directory.CreateDirectory(prefs.Folder);Process.Start("explorer.exe","\""+prefs.Folder+"\"");}catch(Exception ex){Error(ex.Message);}});
  menu.Items.Add("Settings…",null,(s,e)=>BeginInvoke((Action)Settings));
  menu.Items.Add("Quit cptr",null,(s,e)=>{
   foreach(var form in editors.Values.ToArray()){form.Close();if(!form.IsDisposed)return;}
   quitting=true;if(recorder!=null)Stop();else Quit();
  });
  tray.ContextMenuStrip=menu;tray.Icon=normal;tray.Text="cptr  |  Screen capture";tray.Visible=true;
  tray.BalloonTipClicked+=(s,e)=>RevealSaved();
  tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Run(recorder==null?0:5);};
  hold.Tick+=(s,e)=>{hold.Stop();fired=true;if(Matches(true))Run(0);};
  callback=Keyboard;hook=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
  string conflicts=Bind(prefs);
  if(hook==IntPtr.Zero)conflicts+=" Hold shortcut unavailable.";
  if(conflicts!="")Error(conflicts);
  else tray.ShowBalloonTip(2500,"cptr is ready","Hold "+prefs.KeysText[0]+" for "+prefs.Seconds+" seconds. Right-click the tray icon for settings.",ToolTipIcon.Info);
 }
 int pending;
 void Quit(){
  CancelDelay();
  if(pending>0)return;
  UnhookWindowsHookEx(hook);hold.Dispose();tray.Visible=false;tray.Dispose();normal.Dispose();red.Dispose();Application.ExitThread();
 }
 void Error(string msg){MessageBox.Show(msg,"cptr",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 string Bind(Prefs p){
  combos=p.Parse();recentEdit.ResetPair();hold.Stop();down.Clear();fired=false;blocked=false;hold.Interval=p.Seconds*1000;
  string errors="";
  // The edit gesture uses the keyboard hook so other apps get the key after expiry.
  for(int i=1;i<combos.Length;i++)if(i!=Prefs.EditIndex)UnregisterHotKey(Handle,i);
  for(int i=1;i<combos.Length;i++){
   if(i==Prefs.EditIndex)continue;
   if(combos[i]!=0&&!RegisterHotKey(Handle,i,0x4000|(combos[i]&15),combos[i]>>8))errors+="Shortcut in use: "+p.KeysText[i]+"\n";
  }
  return errors;
 }
 static int Mod(int k){return k==164||k==165||k==18?1:k==162||k==163||k==17?2:k==160||k==161||k==16?4:k==91||k==92?8:0;}
 bool Matches(bool verify){
  int code=0;
  foreach(int k in down){
   if(verify&&GetAsyncKeyState(k)>=0)return false;
   if(Mod(k)==0&&k!=(combos[0]>>8))return false;
   code|=Mod(k)!=0?Mod(k):k<<8;
  }
  return code==combos[0];
 }
 readonly Stopwatch inputClock=Stopwatch.StartNew();
 PaintGesture paint;
 readonly RecentEdit recentEdit=new RecentEdit();
 readonly HashSet<int> swallowed=new HashSet<int>();
 static int CurrentChord(int key){
  return (key<<8)|(GetAsyncKeyState(18)<0?1:0)|(GetAsyncKeyState(17)<0?2:0)|
   (GetAsyncKeyState(16)<0?4:0)|(GetAsyncKeyState(91)<0||GetAsyncKeyState(92)<0?8:0);
 }
 static bool PlainP(){
  return GetAsyncKeyState(16)>=0&&GetAsyncKeyState(17)>=0&&GetAsyncKeyState(18)>=0&&GetAsyncKeyState(91)>=0&&GetAsyncKeyState(92)>=0;
 }
 readonly Dictionary<string,Form> editors=new Dictionary<string,Form>(StringComparer.OrdinalIgnoreCase);
 void PresentEditor(string path,Form window){
  if(!editors.ContainsKey(path)){
   window.Icon=normal;
   window.FormClosed+=(s,e)=>editors.Remove(path);
   editors.Add(path,window);
   try{window.Show();}catch{editors.Remove(path);window.Dispose();throw;}
  }
  ShowWindow(window.Handle,window.WindowState==FormWindowState.Minimized?9:5);
  SetForegroundWindow(window.Handle);window.Activate();
 }
 bool loading;
 bool setupOpen;
 bool VideoReady(){
  if(setupOpen||installingVideo)return false;
  if(Movie.Tool("ffmpeg")!=null&&Movie.Tool("ffprobe")!=null)return true;
  setupOpen=true;
  try{
   string winget=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","WindowsApps","winget.exe");
   if(!File.Exists(winget)){
    Error("Video needs FFmpeg. Install a recent Windows build from ffmpeg.org and put ffmpeg.exe and ffprobe.exe beside cptr.exe. Screenshots work without it.");
   }else if(MessageBox.Show("Recording and video editing need FFmpeg. Install Gyan.FFmpeg with Windows Package Manager?\n\nA terminal will show installation progress. Try your video action again after it finishes.","cptr  /  Video setup",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes){
    var p=Process.Start(new ProcessStartInfo(winget,"install --id Gyan.FFmpeg --exact --source winget"){UseShellExecute=true});
    if(p!=null)MonitorSetup(p);
   }
  }catch(Exception ex){Error("Could not start WinGet. "+ex.Message);}
  finally{setupOpen=false;}
  return false;
 }
 bool installingVideo;
 async void MonitorSetup(Process installer){
  installingVideo=true;
  try{
   using(installer)await Task.Run(()=>installer.WaitForExit());
   if(quitting)return;
   if(Movie.Tool("ffmpeg")==null||Movie.Tool("ffprobe")==null)
    Error("FFmpeg was not found. Check the installation or place ffmpeg.exe and ffprobe.exe beside cptr.exe.");
   else MessageBox.Show("Video is ready. You can now record or open a clip.","cptr");
  }catch(Exception ex){if(!quitting)Error(ex.Message);}
  finally{installingVideo=false;}
 }
 string lastMovie;
 const string VideoPatterns="*.mp4;*.mkv;*.mov;*.avi;*.webm;*.m4v;*.wmv";
 internal static OpenFileDialog CapturePicker(string folder){
  Directory.CreateDirectory(folder);
  const string images="*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff";
  return new OpenFileDialog{
   Title="Open an image or video in cptr",InitialDirectory=folder,RestoreDirectory=true,
   Filter="Images and videos|"+images+";"+VideoPatterns+"|Images|"+images+"|Videos|"+VideoPatterns
  };
 }
 void PickCapture(Form owner){
  paint=null;
  if(quitting)return;
  if(loading||recorder!=null||overlay!=null){
   Error("Finish the current capture or video load before opening another file.");return;
  }
  try{
   using(var dialog=CapturePicker(prefs.Folder)){
    if(dialog.ShowDialog(owner)!=DialogResult.OK)return;
    if(StickerLibrary.IsPicture(dialog.FileName))OpenEditor(dialog.FileName);
    else OpenVideo(dialog.FileName);
   }
  }catch(Exception ex){Error("Could not open the file picker.\n"+ex.Message);}
 }
 void PickVideo(){
  paint=null;
  using(var d=new OpenFileDialog{Title="Open a video in cptr",InitialDirectory=prefs.Folder,Filter="Video files|"+VideoPatterns+"|All files|*.*"}){
   if(d.ShowDialog()==DialogResult.OK)OpenVideo(d.FileName);
  }
 }
 void AcceptVideoDrop(Form window){
  window.AllowDrop=true;
  window.DragEnter+=(s,e)=>{
   if(e.Data.GetDataPresent(DataFormats.FileDrop)&&!loading&&recorder==null)
    e.Effect=DragDropEffects.Copy;
  };
  window.DragDrop+=(s,e)=>{
   var files=e.Data.GetData(DataFormats.FileDrop) as string[];
   if(window is VideoEditor&&files!=null&&files.Any(StickerLibrary.IsPicture))return;
   if(files!=null&&files.Length>0&&File.Exists(files[0]))BeginInvoke((Action)(()=>OpenVideo(files[0])));
  };
 }
 async void OpenVideo(string path){
  paint=null;
  if(quitting||loading||overlay!=null||recorder!=null||path==null)return;
  if(!VideoReady())return;
  loading=true;
  try{
   path=Path.GetFullPath(path);
   Form videoEditor;
   if(!editors.TryGetValue(path,out videoEditor)){
    var movie=await Task.Run(()=>Movie.Open(path));
    if(quitting)return;
    videoEditor=new VideoEditor(movie,prefs.Folder,p=>Edited(p,null),PickCapture);
    ((StudioWindow)videoEditor).ShowPreferences=Settings;
    AcceptVideoDrop(videoEditor);
   }
   PresentEditor(path,videoEditor);
  }catch(Exception ex){Error("Could not open this video.\n"+ex.Message);}
  finally{loading=false;}
 }
 string lastScreenshot;
 void OpenEditor(string path){
  if(quitting||recorder!=null||overlay!=null)return;
  paint=null;
  try{
   path=Path.GetFullPath(path);
   Form editor;
   if(!editors.TryGetValue(path,out editor)){
    editor=new Markup(path,Edited,PickCapture);
    ((StudioWindow)editor).ShowPreferences=Settings;
    editor.Text+="   ·   "+Path.GetFileName(path);
   }
   PresentEditor(path,editor);
  }catch(Exception ex){Error("Could not open the screenshot.\n"+ex.Message);}
 }
 IntPtr Keyboard(int n,IntPtr w,IntPtr l){
  if(n>=0){
   int k=Marshal.ReadInt32(l);bool press=w.ToInt32()==256||w.ToInt32()==260;
   if(swallowed.Contains(k)){
    if(!press)swallowed.Remove(k);
    return new IntPtr(1);
   }
   if(press&&k==(int)Keys.Escape&&countdown!=null){
    swallowed.Add(k);BeginInvoke((Action)CancelDelay);return new IntPtr(1);
   }
   if(press&&Mod(k)==0){
    int chord=combos[Prefs.EditIndex];
    bool match=chord!=0&&k==(chord>>8)&&!quitting&&!loading&&overlay==null&&recorder==null&&
     pending==0&&GetAsyncKeyState(k)>=0&&CurrentChord(k)==chord;
    if(recentEdit.Press(match,inputClock.ElapsedMilliseconds)){
     paint=null;blocked=true;hold.Stop();swallowed.Add(k);return new IntPtr(1);
    }
   }
   if(press&&paint!=null){
    if(paint.Press(k==80&&PlainP()&&GetAsyncKeyState(80)>=0,inputClock.ElapsedMilliseconds)){
     swallowed.Add(k);return new IntPtr(1);
    }
    paint=null;
   }
   if(Mod(k)==0&&k!=(combos[0]>>8)){if(press&&down.Count>0){blocked=true;hold.Stop();}return CallNextHookEx(hook,n,w,l);}
   if(press&&down.Count==0)blocked=fired=false;
   if(press&&down.Count>0&&!down.Contains(k)){down.RemoveWhere(key=>GetAsyncKeyState(key)>=0);if(down.Count==0)blocked=fired=false;}
   if(press?down.Add(k):down.Remove(k)){
    if(down.Count==0)blocked=fired=false;

    if(!Matches(false))hold.Stop();
    else if(!blocked&&!fired&&!hold.Enabled)hold.Start();
   }
  }
  return CallNextHookEx(hook,n,w,l);
 }
 protected override void WndProc(ref Message msg){
  if(msg.Msg==0x312){hold.Stop();blocked=true;int id=ShortcutAction(msg.WParam.ToInt32(),recorder!=null);BeginInvoke((Action)(()=>Run(id)));return;}
  base.WndProc(ref msg);
 }
 internal static int ShortcutAction(int id,bool recording){return recording&&id==1?5:id;}
 Countdown countdown;
 void CancelDelay(){
  var old=countdown;countdown=null;
  if(old!=null)old.Close();
 }
 void ScheduleCapture(Rectangle area,bool video,Bitmap unused){
  countdown=new Countdown(area,video,prefs.DelaySeconds,()=>{
   CancelDelay();
   Overlay.DwmFlush();
   if(!quitting&&recorder==null)CaptureArea(area,video,null);
  });
  countdown.Show();
 }
 void Run(int id){
  paint=null;
  if(quitting)return;CancelDelay();if(id==5){Stop();return;}
  if(recorder!=null||loading)return;
  if(overlay!=null){overlay.Close();if(id==0)return;}
  Rectangle bounds=Screen.FromPoint(Cursor.Position).Bounds;
  if(id==2||id==4){CaptureArea(bounds,id==4,null);return;}
  bool delayed=id==Prefs.DelayedPhoto||id==Prefs.DelayedVideo;
  if(delayed)id=id==Prefs.DelayedPhoto?1:3;
  try{overlay=new Overlay(bounds,id,delayed?(Action<Rectangle,bool,Bitmap>)ScheduleCapture:CaptureArea,()=>BeginInvoke((Action)Settings),null,delayed);}catch(Exception ex){Error(ex.Message);return;}
  overlay.FormClosed+=(s,e)=>overlay=null;
  overlay.Show();ShowWindow(overlay.Handle,5);SetForegroundWindow(overlay.Handle);overlay.Activate();
 }
 public static Bitmap Grab(Rectangle r){
  var b=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppRgb);
  try{using(var g=Graphics.FromImage(b))g.CopyFromScreen(r.Location,Point.Empty,r.Size);return b;}
  catch{b.Dispose();throw;}
 }
 internal static DataObject ClipboardData(Bitmap image,string path){
  var data=new DataObject();
  if(image!=null)data.SetImage(image);
  else data.SetFileDropList(new System.Collections.Specialized.StringCollection{path});
  return data;
 }
 internal static void WriteClipboard(Bitmap image,string path){
  Clipboard.SetDataObject(ClipboardData(image,path),true,5,40);
 }
 enum CopyResult {Disabled,Copied,Failed}
 void Edited(string path,Bitmap image){
  Saved(image==null?"Edited video":"Edited screenshot",path,CopyCapture(image,path,true));
 }
 CopyResult CopyCapture(Bitmap image,string path,bool edited=false){
  if(!(edited?prefs.CopyEdits:prefs.AutoCopy))return CopyResult.Disabled;
  try{
   WriteClipboard(image,path);
   return CopyResult.Copied;
  }catch(Exception){return CopyResult.Failed;}
 }
 void Saved(string type,string path,CopyResult result){
  string title=type+" saved";
  if(result==CopyResult.Copied)title+=" and copied";
  if(result==CopyResult.Failed)title+=" — clipboard unavailable";
  notificationPath=path;
  tray.ShowBalloonTip(1800,title,Path.GetFileName(path)+"\nClick to show in File Explorer",result==CopyResult.Failed?ToolTipIcon.Warning:ToolTipIcon.Info);
 }
 internal static string RevealArguments(string path){
  string full=Path.GetFullPath(path);
  if(File.Exists(full))return "/select,\""+full+"\"";
  string folder=Path.GetDirectoryName(full);
  if(!Directory.Exists(folder))throw new DirectoryNotFoundException("The save folder is no longer available.");
  return "\""+folder+"\"";
 }
 void RevealSaved(){
  if(notificationPath==null)return;
  try{Process.Start("explorer.exe",RevealArguments(notificationPath));}
  catch(Exception ex){Error(ex.Message);}
 }
 void CaptureArea(Rectangle r,bool video,Bitmap snapshot){
  try{
   Directory.CreateDirectory(prefs.Folder);
   string path=Path.Combine(prefs.Folder,(video?"Recording ":"Screenshot ")+DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss.fff")+(video?".mp4":".png"));
   if(video){if(VideoReady())Record(r,path,true);return;}
   var b=snapshot??Grab(r);
   var gesture=new PaintGesture(inputClock.ElapsedMilliseconds,()=>BeginInvoke((Action)(()=>OpenEditor(path))));
   paint=gesture;
   var copied=CopyCapture(b,path);
   pending++;Task.Run(()=>{using(b)b.Save(path,ImageFormat.Png);}).ContinueWith(t=>{
    pending--;if(t.IsFaulted){gesture.Cancel();Error(t.Exception.GetBaseException().Message);}
    else{
     lastScreenshot=path;
     recentEdit.Saved(inputClock.ElapsedMilliseconds,()=>BeginInvoke((Action)(()=>OpenEditor(path))));
     gesture.Saved();Saved("Screenshot",path,copied);
    }
    if(quitting&&pending==0&&recorder==null)Quit();
   },TaskScheduler.FromCurrentSynchronizationContext());
  }catch(Exception ex){Error(ex.Message);}
 }
 bool stopping; PaintGesture recordGesture; string recordingPath;
 internal static string Encoder(){
  using(var key=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")){
   if(key!=null)foreach(string n in key.GetSubKeyNames()){
    int x;if(!int.TryParse(n,out x))continue;
    using(var card=key.OpenSubKey(n))if(card!=null&&(""+card.GetValue("DriverDesc")).Contains("NVIDIA"))return "h264_nvenc";
   }
  }
  return "libx264";
 }
 public static string Options(string enc){
  return " -an -vf pad=ceil(iw/2)*2:ceil(ih/2)*2 -pix_fmt yuv420p -c:v "+enc+
   (enc=="libx264"?" -preset ultrafast -crf 19 -threads 4":" -preset p3 -cq 20")+" -movflags +frag_keyframe+empty_moov+default_base_moof -g 60 -f mp4 ";
 }
 void Record(Rectangle r,string path,bool gpu){
  string enc="libx264";if(gpu)try{enc=Encoder();}catch{}
  string exe=Movie.Tool("ffmpeg");
  if(exe==null)throw new Exception("FFmpeg is missing. Please try again.");
  bool direct=enc=="h264_nvenc" && Screen.AllScreens.Length==1 && (r.Width%2+r.Height%2)==0;
  string args="-hide_banner -loglevel error -nostats -n -f gdigrab -framerate 30 -offset_x "+r.X+" -offset_y "+r.Y+" -video_size "+r.Width+"x"+r.Height+" -i desktop"+Options(enc)+"\""+path+"\"";
  if(direct)args="-hide_banner -loglevel error -nostats -n -filter_complex ddagrab=framerate=30:offset_x="+r.X+":offset_y="+r.Y+":video_size="+r.Width+"x"+r.Height+" -an -c:v h264_nvenc -preset p3 -cq 20 -movflags +frag_keyframe+empty_moov+default_base_moof -g 60 -f mp4 \""+path+"\"";
  var p=new Process{StartInfo=new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true}};
  p.Start();recorder=p;stopping=false;recordingPath=path;recordGesture=null;
  tray.Icon=red;tray.Text="cptr  |  Click to stop recording";end.Visible=true;
  Task.Run(()=>{
   string error="",line;
   while((line=p.StandardError.ReadLine())!=null)if(error.Length<700)error+=line+"\n";
   p.WaitForExit();return error;
  }).ContinueWith(t=>{
   bool failed=t.IsFaulted||p.ExitCode!=0||!File.Exists(path)||new FileInfo(path).Length<1000;
   p.Dispose();recorder=null;tray.Icon=normal;end.Visible=false;tray.Text="cptr  |  Screen capture";
   if(stop!=null){stop.Close();stop=null;}
   if(failed&&enc!="libx264"&&!stopping&&(!File.Exists(path)||new FileInfo(path).Length<1000)){
    try{Record(r,Path.ChangeExtension(path,"cpu.mp4"),false);return;}catch(Exception ex){Error(ex.Message);}
   }else if(failed){if(recordGesture!=null)recordGesture.Cancel();Error("Recording failed or stopped too soon.\n"+(t.IsFaulted?t.Exception.GetBaseException().Message:t.Result));}
   else{
    lastMovie=path;
    recentEdit.Saved(inputClock.ElapsedMilliseconds,()=>BeginInvoke((Action)(()=>OpenVideo(path))));
    if(!quitting){
     if(recordGesture==null)recordGesture=new PaintGesture(inputClock.ElapsedMilliseconds,()=>BeginInvoke((Action)(()=>OpenVideo(path))));
     paint=recordGesture;recordGesture.Saved();
    }
    Saved("Recording",path,CopyCapture(null,path));
   }
   recordGesture=null;
   if(quitting)Quit();
  },TaskScheduler.FromCurrentSynchronizationContext());
  stop=new RecordingBar(r,Stop);
  stop.FormClosing+=(s,e)=>{if(recorder!=null&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Stop();}};
  SetWindowDisplayAffinity(stop.Handle,17);
  stop.Show();ShowWindow(stop.Handle,8);
 }
 void Stop(){
  if(recorder==null||stopping)return;
  stopping=true;if(stop!=null)stop.Saving();
  string file=recordingPath;
  paint=recordGesture=new PaintGesture(inputClock.ElapsedMilliseconds,()=>BeginInvoke((Action)(()=>OpenVideo(file))));
  try{recorder.StandardInput.WriteLine("q");recorder.StandardInput.Flush();}catch(IOException){}
 }
 const string RunPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
 void Appearance(Theme t){
  Theme.Current=t;
  t.Menu(tray.ContextMenuStrip);
  foreach(var editor in editors.Values){
   if(editor is Markup)((Markup)editor).ApplyTheme();
   if(editor is VideoEditor)((VideoEditor)editor).ApplyTheme();
  }
  if(stop!=null)stop.ApplyTheme();
  if(countdown!=null)countdown.ApplyTheme();
  if(overlay!=null)overlay.Invalidate();
  if(settings==null)return;
  settings.SuspendLayout();
  settings.BackColor=t.Surface;settings.ForeColor=t.Text;t.Caption(settings);
  foreach(Control c in settings.Controls){
   if(c is Button)t.StyleButton((Button)c,c.Text=="Save");
   else{
    c.ForeColor=t.Text;
    c.BackColor=c is TextBox||c is NumericUpDown||c is ComboBox?t.Field:t.Surface;
   }
  }
  settings.ResumeLayout();settings.Invalidate(true);
 }
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int cmd);
 void FocusSettings(){
  if(settings.WindowState==FormWindowState.Minimized)settings.WindowState=FormWindowState.Normal;
  if(!Screen.AllScreens.Any(s=>s.WorkingArea.IntersectsWith(new Rectangle(settings.Location,new Size(80,32))))){
   var area=Screen.FromPoint(Cursor.Position).WorkingArea;
   settings.Location=new Point(area.X+Math.Max(0,(area.Width-settings.Width)/2),area.Y+Math.Max(0,(area.Height-settings.Height)/2));
  }
  if(!settings.Visible)settings.Show();ShowWindow(settings.Handle,5);settings.TopMost=true;settings.BringToFront();SetForegroundWindow(settings.Handle);settings.Activate();
  settings.TopMost=editors.Values.Any(editor=>editor.Visible&&editor.TopMost);
 }
 void Settings(){
  paint=null;
  if(quitting)return;
  if(overlay!=null)overlay.Close();
  if(settings!=null&&!settings.IsDisposed){FocusSettings();return;}
  var f=settings=new StudioWindow{Text="cptr   /   Settings",Icon=normal,StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Font=new Font("Segoe UI",10),BackColor=Color.White,ClientSize=new Size(510,535),AutoScaleMode=AutoScaleMode.None};
  Action<string,int,int,int> label=(s,x,y,w)=>f.Controls.Add(new Label{Text=s,Bounds=new Rectangle(x,y,w,26),ForeColor=Color.FromArgb(38,49,65)});
  AcceptVideoDrop(f);
  label("Save screenshots and recordings to",24,19,450);
  var folder=new TextBox{Text=prefs.Folder,Bounds=new Rectangle(24,47,350,28)};
  var browse=new Button{Text="Browse…",Bounds=new Rectangle(385,45,100,30)};
  browse.Click+=(s,e)=>{using(var d=new FolderBrowserDialog{SelectedPath=folder.Text})if(d.ShowDialog(f)==DialogResult.OK)folder.Text=d.SelectedPath;};
  f.Controls.AddRange(new Control[]{folder,browse});
  label("Hold bar for",24,97,100);
  label("Capture delay",256,97,114);
  var sec=new NumericUpDown{Minimum=1,Maximum=10,Value=prefs.Seconds,Bounds=new Rectangle(125,94,51,26)};
  var delay=new NumericUpDown{AccessibleName="Capture delay",Minimum=1,Maximum=60,Value=prefs.DelaySeconds,Bounds=new Rectangle(375,94,55,26)};
  f.Controls.Add(delay);f.Controls.Add(sec);label("sec",182,97,45);label("sec",435,97,50);
  TextBox[] boxes=new TextBox[Prefs.Names.Length];
  for(int i=0;i<boxes.Length;i++){
   label(Prefs.Names[i],24,134+i*31,190);
   boxes[i]=new TextBox{Text=prefs.KeysText[i],Bounds=new Rectangle(224,131+i*31,261,26)};
   f.Controls.Add(boxes[i]);
  }
  label("Double-tap the edit key within a minute of saving a capture.",24,414,475);
  label("Capture region also stops recording. Leave optional rows blank.",24,436,475);
  var login=new CheckBox{Text="Start cptr when I sign in",Bounds=new Rectangle(24,434,410,26),Checked=Registry.GetValue(@"HKEY_CURRENT_USER\"+RunPath,"cptr",null)!=null};
  login.Width=226;
  var autoCopy=new CheckBox{Text="Copy captures to clipboard",Bounds=new Rectangle(252,434,245,26),Checked=prefs.AutoCopy};
  var copyEdits=new CheckBox{Text="Copy edited images and videos to clipboard",Bounds=new Rectangle(24,465,465,26),Checked=prefs.CopyEdits};
  f.Controls.AddRange(new Control[]{autoCopy,copyEdits});
  var save=new Button{Text="Save",Bounds=new Rectangle(375,479,110,36),BackColor=Color.Teal,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
  var reset=new Button{Text="Restore defaults",Bounds=new Rectangle(24,479,145,36)};
  var cancel=new Button{Text="Cancel",Bounds=new Rectangle(260,479,105,36)};
  autoCopy.Top+=39;copyEdits.Top+=39;
  foreach(Control c in f.Controls)c.Top+=52;
  f.ClientSize=new Size(510,657);
  foreach(var b in new[]{save,reset,cancel})b.Top+=122;
  login.Top+=91;
  label("Appearance",24,22,155);
  var appearance=new ComboBox{AccessibleName="Appearance",DropDownStyle=ComboBoxStyle.DropDownList,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=28,Bounds=new Rectangle(196,15,289,34),IntegralHeight=true,MaxDropDownItems=9};
  appearance.Items.AddRange(Theme.All);appearance.DrawItem+=Theme.DrawChoice;
  appearance.SelectedItem=Theme.Find(prefs.Appearance);
  f.Controls.Add(appearance);
  appearance.SelectedIndexChanged+=(s,e)=>Appearance((Theme)appearance.SelectedItem);
  reset.Click+=(s,e)=>appearance.SelectedIndex=0;
  cancel.Click+=(s,e)=>f.Close();
  reset.Click+=(s,e)=>{var d=new Prefs();for(int i=0;i<boxes.Length;i++)boxes[i].Text=d.KeysText[i];sec.Value=d.Seconds;delay.Value=d.DelaySeconds;folder.Text=d.Folder;autoCopy.Checked=d.AutoCopy;copyEdits.Checked=d.CopyEdits;};
  save.Click+=(s,e)=>{
   try{
    var p=new Prefs{Folder=Path.GetFullPath(folder.Text.Trim()),Seconds=(int)sec.Value,DelaySeconds=(int)delay.Value};
    p.AutoCopy=autoCopy.Checked;
    p.CopyEdits=copyEdits.Checked;
    p.Appearance=((Theme)appearance.SelectedItem).Name;
    if(!Path.IsPathRooted(folder.Text.Trim()))throw new Exception("Choose an absolute folder path.");
    for(int i=0;i<boxes.Length;i++)p.KeysText[i]=boxes[i].Text.Trim();
    p.Parse();Directory.CreateDirectory(p.Folder);
    string errors=Bind(p);if(errors!="")throw new Exception(errors);
    using(var key=Registry.CurrentUser.CreateSubKey(RunPath)){
     if(login.Checked)key.SetValue("cptr","\""+Application.ExecutablePath+"\"");
     else key.DeleteValue("cptr",false);
    }
    p.Save();prefs=p;f.Close();
   }catch(Exception ex){Bind(prefs);Error(ex.Message);}
  };
  f.Controls.AddRange(new Control[]{login,save,reset,cancel});f.AcceptButton=save;f.CancelButton=cancel;
  f.FormClosed+=(s,e)=>{settings=null;if(Theme.Current.Name!=prefs.Appearance)Appearance(Theme.Find(prefs.Appearance));};
  float scale;using(var g=f.CreateGraphics())scale=g.DpiX/96f;
  if(scale>1)f.Scale(new SizeF(scale,scale));
  ((StudioWindow)f).InstallDialogCaption(scale);
  appearance.ItemHeight=(int)(28*scale);
  var available=Screen.FromPoint(Cursor.Position).WorkingArea;
  if(f.Height>available.Height){f.AutoScroll=true;f.Height=available.Height-12;f.Width+=SystemInformation.VerticalScrollBarWidth;}
  Appearance(Theme.Current);
  FocusSettings();
 }
}

// Shared chrome for the recording controls and the non-activating delay notice.
abstract class FloatingBar:Form {
 protected readonly Rectangle area;
 readonly float scale;
 protected override bool ShowWithoutActivation{get{return true;}}
 protected int U(int n){return (int)Math.Round(n*scale);}
 protected FloatingBar(Rectangle capture,int width,int height){
  area=Screen.FromRectangle(capture).WorkingArea;
  FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
  StartPosition=FormStartPosition.Manual;Location=area.Location;DoubleBuffered=true;
  using(var g=CreateGraphics())scale=g.DpiX/96f;
  Size=new Size(U(width),U(height));
 }
 protected static GraphicsPath Outline(Rectangle r,int radius){
  var path=new GraphicsPath();int d=radius*2;
  path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);
  path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
  path.CloseFigure();return path;
 }
 protected Color Ink{get{return Theme.Current.XP?Theme.Current.TitleText:Theme.Current.Text;}}
 public virtual void ApplyTheme(){
  var t=Theme.Current;BackColor=t.XP?t.Title:t.Surface;
  if(t.Retro||t.Fantasy)Region=null;
  else using(var path=Outline(ClientRectangle,U(t.XP?8:14)))Region=new Region(path);
  Invalidate(true);
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);
  var g=e.Graphics;var t=Theme.Current;
  if(t.Retro||t.Fantasy){t.Edge(g,ClientRectangle);return;}
  g.SmoothingMode=SmoothingMode.AntiAlias;
  if(t.XP){
   using(var b=new LinearGradientBrush(ClientRectangle,Theme.Mix(t.Title,Color.White,22),Theme.Mix(t.Title,Color.Black,20),90f))
    g.FillRectangle(b,ClientRectangle);
  }
  using(var path=Outline(new Rectangle(0,0,Width-1,Height-1),U(t.XP?8:14)))
  using(var rim=new Pen(Theme.Mix(BackColor,Ink,t.XP?45:22)))g.DrawPath(rim,path);
 }
 protected void LabelText(Graphics g,string text,Rectangle box,Color ink,int size){
  using(var font=new Font(Theme.Current.Face,U(size),FontStyle.Bold,GraphicsUnit.Pixel))
   TextRenderer.DrawText(g,text,font,box,ink,TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.SingleLine);
 }
}

class Countdown:FloatingBar {
 readonly Timer tick=new Timer{Interval=100};
 protected override CreateParams CreateParams{
  get{var cp=base.CreateParams;cp.ExStyle|=0x08080020;return cp;} // nonactivating, layered, click-through
 }
 public Countdown(Rectangle capture,bool video,int seconds,Action finish):base(capture,334,48){
  Opacity=.99;Location=new Point(area.Left+(area.Width-Width)/2,area.Top+U(12));
  ApplyTheme();
  var clock=Stopwatch.StartNew();
  int previous=0;
  Action update=()=>{
   int left=seconds-(int)clock.Elapsed.TotalSeconds;
   if(left<=0){tick.Stop();finish();return;}
   if(left==previous)return;
   previous=left;
   Text=(video?"Recording":"Screenshot")+" in "+left+"s";
   Invalidate();
  };
  tick.Tick+=(s,e)=>update();update();tick.Start();
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);
  var g=e.Graphics;var t=Theme.Current;
  var notice=new Rectangle(U(5),U(5),U(188),Height-U(10));
  if(t.Retro)using(var b=new SolidBrush(t.Title))g.FillRectangle(b,notice);
  var color=t.Retro||t.XP||t.Fantasy?t.TitleText:t.Accent;
  g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var p=new Pen(color,U(2))){
   g.DrawEllipse(p,U(17),U(15),U(18),U(18));
   g.DrawLines(p,new[]{new Point(U(26),U(18)),new Point(U(26),U(24)),new Point(U(30),U(26))});
  }
  LabelText(g,Text,new Rectangle(U(39),0,U(150),Height),color,15);
  LabelText(g,"Esc to cancel",new Rectangle(U(195),0,U(132),Height),Ink,14);
 }
 protected override void Dispose(bool disposing){if(disposing)tick.Dispose();base.Dispose(disposing);}
}

class RecordingBar:FloatingBar {
 readonly Stopwatch elapsed=Stopwatch.StartNew();
 readonly Timer timer=new Timer{Interval=1000};
 readonly Button button=new Button();
 Point grab;
 bool saving;
 public RecordingBar(Rectangle capture,Action stop):base(capture,334,62){
  Cursor=Cursors.SizeAll;
  int x=area.Left+(area.Width-Width)/2,y=area.Bottom-Height-U(24);
  Location=new Point(x,y);
  foreach(var point in new[]{Location,new Point(x,area.Top+U(16)),new Point(area.Left+U(12),y),new Point(area.Right-Width-U(12),y)}){
   if(!capture.IntersectsWith(new Rectangle(point,Size))){Location=point;break;}
  }
  button.Bounds=new Rectangle(U(210),U(9),U(114),U(44));
  button.Text="Stop";button.AccessibleName="Stop recording";button.Cursor=Cursors.Hand;
  button.Click+=(s,e)=>stop();Controls.Add(button);
  MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){grab=e.Location;Capture=true;}};
  MouseMove+=(s,e)=>{if(Capture&&e.Button==MouseButtons.Left)
   Location=new Point(Math.Max(area.Left,Math.Min(area.Right-Width,Left+e.X-grab.X)),Math.Max(area.Top,Math.Min(area.Bottom-Height,Top+e.Y-grab.Y)));};
  MouseUp+=(s,e)=>Capture=false;
  timer.Tick+=(s,e)=>Invalidate();timer.Start();ApplyTheme();
 }
 Font actionFont;
 public override void ApplyTheme(){
  base.ApplyTheme();
  var t=Theme.Current;
  var font=new Font(t.Face,U(saving?15:17),FontStyle.Bold,GraphicsUnit.Pixel);
  if(font.Equals(actionFont))font.Dispose();
  else{
   button.Font=font;
   if(actionFont!=null)actionFont.Dispose();
   actionFont=font;
  }
  t.StyleButton(button,!saving&&!t.XP);
  if(t.Retro||t.XP||t.Fantasy)button.Region=null;
  else using(var path=Outline(button.ClientRectangle,U(9)))button.Region=new Region(path);
 }
 public void Saving(){
  saving=true;elapsed.Stop();timer.Stop();button.Enabled=false;
  button.Text=button.AccessibleName="Saving…";ApplyTheme();
 }
 protected override void Dispose(bool disposing){
  if(disposing){timer.Dispose();if(actionFont!=null)actionFont.Dispose();}
  base.Dispose(disposing);
 }
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);
  var g=e.Graphics;var t=Theme.Current;
  var badge=new Rectangle(U(9),U(9),U(83),U(44));
  var clock=new Rectangle(U(98),U(9),U(105),U(44));
  var color=t.Retro||t.XP||t.Fantasy?t.TitleText:t.Accent;
  if(t.Retro){
   using(var b=new SolidBrush(t.Title))g.FillRectangle(b,badge);
   using(var b=new SolidBrush(t.Field))g.FillRectangle(b,clock);
   t.Edge(g,clock,true);
  }else if(!t.XP){
   using(var path=Outline(badge,U(9)))
   using(var b=new SolidBrush(Theme.Mix(t.Surface,t.Accent,12)))g.FillPath(b,path);
  }
  g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var b=new SolidBrush(Color.FromArgb(160,color)))
   for(int i=0;i<6;i++)g.FillEllipse(b,U(16+i%2*5),U(23+i/2*7),U(3),U(3));
  using(var b=new SolidBrush(saving?color:t.Retro||t.XP||t.Fantasy?Color.FromArgb(255,111,107):t.Accent))
   g.FillEllipse(b,U(32),U(26),U(10),U(10));
  LabelText(g,saving?"END":"REC",new Rectangle(U(43),0,U(47),Height),color,15);
  var span=elapsed.Elapsed;
  string time=String.Format("{0:00}:{1:00}:{2:00}",(int)span.TotalHours,span.Minutes,span.Seconds);
  LabelText(g,time,clock,Ink,17);
 }
}

class Overlay:Form {
 [DllImport("dwmapi.dll")] internal static extern int DwmFlush();
 Rectangle screen,old,bar; protected Rectangle box;
 Point anchor;
 int mode,drag,hover=-1;
 bool quick,delayed;
 Bitmap backdrop;
 Action<Rectangle,bool,Bitmap> capture;
 Action settings;
 protected float scale;
 string[] labels={"Close","Capture region","Capture display","Record region","Record display","Settings  ·  F2",""};
 Rectangle[] cells=new Rectangle[7];
 static Color mint{get{return Theme.Current.Accent;}}
 static Color ink{get{return Theme.Current.Surface;}}
 public Overlay(Rectangle bounds,int id,Action<Rectangle,bool,Bitmap> cb,Action options,Bitmap preview=null,bool delayed=false){
  this.delayed=delayed;screen=bounds;capture=cb;settings=options;mode=id==0?1:id;quick=id!=0;
  FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;Bounds=bounds;
  ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;KeyPreview=true;
  backdrop=preview??Cptr.Grab(bounds);
  if(!quick)box=new Rectangle(Width/4,Height/4,Width/2,Height/2);
 }
 protected override void OnShown(EventArgs e){
  base.OnShown(e);Bounds=screen;
  using(var g=CreateGraphics())scale=Math.Min(g.DpiX/96f,Width/540f);
  LayoutBar();Invalidate();
 }
 protected void LayoutBar(){
  bar=new Rectangle((Width-U(508))/2,Height-U(111),U(508),U(68));
  int[] x={10,66,124,192,250,316,374};
  for(int i=0;i<7;i++)cells[i]=new Rectangle(bar.X+U(x[i]),bar.Y+U(10),U(i==6?123:48),U(48));
  Cursor=Cursors.Cross;Invalidate();
 }
 protected override void Dispose(bool disposing){if(disposing&&backdrop!=null)backdrop.Dispose();base.Dispose(disposing);}
 int U(float x){return (int)Math.Round(x*scale);}
 bool RegionMode{get{return mode%2==1;}}
 static void Round(Graphics g,Color c,Rectangle r,int radius){
  if(Theme.Current.Retro||Theme.Current.Fantasy){using(var brush=new SolidBrush(c))g.FillRectangle(brush,r);if(c.A==255)Theme.Current.Edge(g,r,c==mint);return;}
  int d=radius*2;
  using(var path=new GraphicsPath()){
   path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);
   path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);path.CloseFigure();
   using(var b=new SolidBrush(c))g.FillPath(b,path);
  }
 }
 void Caption(Graphics g,string s,Rectangle r,Color c){
  using(var font=new Font(Theme.Current.Face,U(14),FontStyle.Bold,GraphicsUnit.Pixel))
   TextRenderer.DrawText(g,s,font,r,c,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.DrawImageUnscaled(backdrop,0,0);
  if(scale<=0)return;
  g.SmoothingMode=SmoothingMode.AntiAlias;
  if(RegionMode){
   var state=g.Save();if(!box.IsEmpty)g.ExcludeClip(box);
   using(var b=new SolidBrush(Color.FromArgb(110,4,10,20)))g.FillRectangle(b,ClientRectangle);
   g.Restore(state);
   if(box.Width>0&&box.Height>0){
    using(var p=new Pen(Color.White,2))g.DrawRectangle(p,box);
    foreach(int x in new[]{box.Left,box.Left+box.Width/2,box.Right})
     foreach(int y in new[]{box.Top,box.Top+box.Height/2,box.Bottom})
      if(x==box.Left||x==box.Right||y==box.Top||y==box.Bottom){
       g.FillEllipse(Brushes.Black,x-U(5),y-U(5),U(10),U(10));
       g.FillEllipse(Brushes.White,x-U(4),y-U(4),U(8),U(8));
      }
    var dim=new Rectangle(Math.Min(Width-U(136),Math.Max(0,box.Left+box.Width/2-U(68))),box.Top>U(40)?box.Top-U(36):box.Top+U(8),U(136),U(28));
    Round(g,ink,dim,U(7));Caption(g,box.Width+" × "+box.Height,dim,Theme.Current.Text);
   }
  }else using(var p=new Pen(mint,6))g.DrawRectangle(p,ClientRectangle);
  if(quick&&drag!=0)return;
  var hint=new Rectangle((Width-U(360))/2,bar.Y-U(44),U(360),U(34));
  string title=quick?"Drag to "+(mode==1?"capture":"record")+" a region   ·   Esc to cancel":hover>=0&&hover<6?labels[hover]:labels[mode]+"    ·    Enter to "+(mode>2?"record":"capture");
  var current=Theme.Current;
  if(current.XP)Theme.Luna(g,hint,current.Title,false,false);
  else Round(g,current.Retro?current.Title:ink,hint,U(12));
  Caption(g,title,hint,current.Retro||current.XP?current.TitleText:current.Text);
  if(quick)return;
  Round(g,Color.FromArgb(95,0,0,0),new Rectangle(bar.X-2,bar.Y+3,bar.Width+4,bar.Height+3),U(19));
  Round(g,ink,bar,U(18));
  using(var divider=new Pen(Theme.Mix(ink,current.Text,32)))
  foreach(int x in new[]{58,182,307})g.DrawLine(divider,bar.X+U(x),bar.Y+U(17),bar.X+U(x),bar.Bottom-U(17));
  for(int i=0;i<7;i++){
   var r=cells[i];int x=r.X+r.Width/2,y=r.Y+r.Height/2;
   var theme=Theme.Current;
   if(i==6){
    if(theme.XP)Theme.Luna(g,r,theme.DarkXP?theme.Accent:theme.Trim,hover==6,false);
    else Round(g,hover==6?Theme.Mix(mint,theme.OnAccent,12):mint,r,U(12));
    string action=mode>2?"Record":"Capture";
    Icons.Draw(g,action,theme.OnAccent,r.Left+U(17),y-U(10),U(20));
    r.X+=U(22);r.Width-=U(22);Caption(g,action,r,theme.OnAccent);continue;
   }
   if(theme.XP)Theme.Luna(g,r,mode==i?mint:Color.Empty,hover==i,false);
   else if(mode==i||hover==i||theme.Retro)Round(g,mode==i?mint:hover==i?Theme.Mix(theme.Button,theme.Text,12):theme.Button,r,U(11));
   using(var p=new Pen(i==mode?theme.OnAccent:theme.Text,Math.Max(1,U(2)))){
    if(i==0){int a=U(6);g.DrawLine(p,x-a,y-a,x+a,y+a);g.DrawLine(p,x-a,y+a,x+a,y-a);}
    else if(i==5){

     for(int j=-1;j<=1;j++){
      int yy=y+j*U(8),xx=x+(j==0?U(5):-U(5));
      g.DrawLine(p,x-U(11),yy,xx-U(3),yy);g.DrawLine(p,xx+U(3),yy,x+U(11),yy);
      g.DrawEllipse(p,xx-U(3),yy-U(3),U(6),U(6));
     }
    }else{
     if(i%2==1)p.DashStyle=DashStyle.Dash;
     g.DrawRectangle(p,x-U(13),y-U(10),U(26),U(19));
     if(i%2==0)g.DrawLine(p,x-U(6),y+U(13),x+U(6),y+U(13));
     if(i>=3){g.FillEllipse(Brushes.Black,x+U(3),y,U(15),U(15));g.FillEllipse(Brushes.Salmon,x+U(5),y+U(2),U(11),U(11));}
    }
   }
  }
 }
 void Commit(){
  Rectangle r=RegionMode?box:ClientRectangle;
  if(r.Width<2||r.Height<2)return;
  Bitmap shot=delayed||mode>2?null:backdrop.Clone(r,PixelFormat.Format32bppRgb);r.Offset(screen.Location);Hide();DwmFlush();Close();capture(r,mode>2,shot);
 }
 protected override void OnKeyDown(KeyEventArgs e){
  if(e.KeyCode==Keys.F2){Close();settings();}
  else if(e.KeyCode==Keys.Escape)Close();
  else if(e.KeyCode==Keys.Enter)Commit();
  else if(e.KeyCode>=Keys.D1&&e.KeyCode<=Keys.D4){mode=e.KeyValue-48;quick=false;Invalidate();}
 }
 int Hit(Point pt){
  if(quick||!bar.Contains(pt))return -1;
  for(int i=0;i<7;i++)if(cells[i].Contains(pt))return i;
  return 7;
 }
 int Edge(Point pt){
  int n=U(8);var r=box;r.Inflate(n,n);
  if(box.IsEmpty||!r.Contains(pt))return 32;
  int a=Math.Abs(pt.X-box.Left)<=n?1:Math.Abs(pt.X-box.Right)<=n?2:0;
  a|=Math.Abs(pt.Y-box.Top)<=n?4:Math.Abs(pt.Y-box.Bottom)<=n?8:0;
  return a==0?16:a;
 }
 protected override void OnMouseDown(MouseEventArgs e){
  if(e.Button==MouseButtons.Right){Close();return;}
  int h=Hit(e.Location);
  if(h==0)Close();
  else if(h==5){Close();settings();}
  else if(h==6)Commit();
  else if(h>=1&&h<=4){mode=h;Invalidate();}
  else if(h<0&&RegionMode){
   anchor=e.Location;old=box;drag=Edge(anchor);Capture=true;
   if(drag==32)box=Rectangle.Empty;
  }
 }
 protected override void OnMouseMove(MouseEventArgs e){
  int h=Hit(e.Location);if(h!=hover){hover=h;Invalidate();}
  if(drag==0){
   int a=Edge(e.Location);
   Cursor=h>=0?Cursors.Hand:!RegionMode?Cursors.Default:a==16?Cursors.SizeAll:a==32?Cursors.Cross:a<4?Cursors.SizeWE:a==4||a==8?Cursors.SizeNS:a==5||a==10?Cursors.SizeNWSE:Cursors.SizeNESW;return;
  }
  int x=Math.Max(0,Math.Min(Width,e.X)),y=Math.Max(0,Math.Min(Height,e.Y));
  if(drag==16)box=new Rectangle(Math.Max(0,Math.Min(Width-old.Width,old.X+x-anchor.X)),Math.Max(0,Math.Min(Height-old.Height,old.Y+y-anchor.Y)),old.Width,old.Height);
  else{
   int l=drag==32?anchor.X:(drag&1)!=0?x:old.Left,t=drag==32?anchor.Y:(drag&4)!=0?y:old.Top;
   int r=drag==32||(drag&2)!=0?x:old.Right,b=drag==32||(drag&8)!=0?y:old.Bottom;
   box=Rectangle.FromLTRB(Math.Min(l,r),Math.Min(t,b),Math.Max(l,r),Math.Max(t,b));
  }
  Invalidate();
 }
 protected override void OnMouseUp(MouseEventArgs e){
  if(drag==0)return;
  OnMouseMove(e);drag=0;Capture=false;if(quick)Commit();else Invalidate();
 }
}
