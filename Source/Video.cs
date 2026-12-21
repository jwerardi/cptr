using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Linq;

sealed class Cue {
 public Stroke art;
 public long order;
 public double start,end;
 public Cue Clone(){return (Cue)MemberwiseClone();}
}
struct Interval {
 public readonly double start,end;
 public Interval(double a,double b){start=a;end=b;}
 public double Length{get{return end-start;}}
}
sealed class Cut {
 public Rectangle crop;
 public List<Interval> removed=new List<Interval>();
 // All coordinates remain in source time, even across overlapping cuts.
 public IEnumerable<Interval> Kept(){
  double at=left;
  foreach(var gap in removed){
   if(gap.start>=right)break;
   if(gap.start>at)yield return new Interval(at,gap.start);
   at=Math.Max(at,gap.end);
  }
  if(at<right)yield return new Interval(at,right);
 }
 public double Length{get{return Kept().Sum(r=>r.Length);}}
 public double Next(double at){
  foreach(var r in Kept())if(at<r.end)return Math.Max(at,r.start);
  return right;
 }
 public void Exclude(Interval range){
  removed.Add(range);removed.Sort((a,b)=>a.start.CompareTo(b.start));
 }
 public double left,right;
 public List<Cue> cues=new List<Cue>();
 public IEnumerable<Cue> Ordered{get{return cues.OrderBy(c=>c.order);}}
 public long NextOrder{get{return cues.Count==0?0:cues.Max(c=>c.order)+1;}}
 public Cut Clone(){return new Cut{left=left,right=right,crop=crop,removed=new List<Interval>(removed),cues=cues.Select(c=>c.Clone()).ToList()};}
}
sealed class Movie {
 public string file;
 public int w,h,pw,ph;
 public double duration;
 static string N(double d){return d.ToString("0.######",CultureInfo.InvariantCulture);}
 static string Q(string s){return "\""+s+"\"";}
 internal static string Tool(string tool){
  string name=tool+".exe";
  var roots=new[]{Application.StartupPath,Environment.GetEnvironmentVariable("PATH"),
   Environment.GetEnvironmentVariable("PATH",EnvironmentVariableTarget.User),
   Environment.GetEnvironmentVariable("PATH",EnvironmentVariableTarget.Machine)};
  foreach(var paths in roots){
   if(string.IsNullOrEmpty(paths))continue;
   foreach(string raw in paths.Split(';')){
    string dir=raw.Trim().Trim('"');
    if(dir.Length<3||dir[1]!=':'||(dir[2]!='\\'&&dir[2]!='/'))continue;
    try{
     string candidate=Path.Combine(dir,name);
     if(File.Exists(candidate))return candidate;
    }catch(ArgumentException){}
   }
  }
  return null;
 }
 static ProcessStartInfo Info(string tool,string args){
  string exe=Tool(tool);
  if(exe==null)throw new IOException("Install "+tool+".exe beside cptr or on PATH.");
  return new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
 }
 static string Run(ProcessStartInfo info){
  using(var p=Process.Start(info)){
   var errors=p.StandardError.ReadToEndAsync();string output=p.StandardOutput.ReadToEnd();p.WaitForExit();
   if(p.ExitCode!=0)throw new IOException(errors.Result.Length>0?errors.Result.Substring(0,Math.Min(600,errors.Result.Length)):"Unable to process this video.");
   return output;
  }
 }
 public static void AttachVoice(string path,string sound,double offset){
  string joined=Path.Combine(Path.GetDirectoryName(path),".cptr-"+Guid.NewGuid().ToString("N")+".mp4");
  try{
   Run(Info("ffmpeg","-v error -nostdin -n -i "+Q(path)+" -itsoffset "+N(offset)+" -i "+Q(sound)+
    " -map 0:v:0 -map 1:a:0 -c copy "+Q(joined)));
   if(!HasAudio(joined))throw new IOException("No microphone audio in the combined recording.");
   File.Replace(joined,path,null);
  }finally{
   try{File.Delete(joined);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
 public static bool HasAudio(string path){
  return !string.IsNullOrWhiteSpace(Run(Info("ffprobe","-v error -select_streams a:0 -read_intervals %+#1 -show_entries packet=stream_index -of csv=p=0 "+Q(path))));
 }
 public static Movie Open(string path){
  var m=new Movie{file=Path.GetFullPath(path)};
  var result=Run(Info("ffprobe","-v error -select_streams V:0 -show_entries stream=width,height:stream_side_data=rotation:format=duration -of default=noprint_wrappers=1 "+Q(m.file)));
  int rotation=0;
  foreach(string line in result.Split('\n')){
   var a=line.Trim().Split('=');if(a.Length!=2)continue;
   if(a[0]=="width")int.TryParse(a[1],out m.w);
   if(a[0]=="height")int.TryParse(a[1],out m.h);
   if(a[0]=="rotation")int.TryParse(a[1],out rotation);
   if(a[0]=="duration")double.TryParse(a[1],NumberStyles.Float,CultureInfo.InvariantCulture,out m.duration);
  }
  if(Math.Abs(rotation)%180==90){int t=m.w;m.w=m.h;m.h=t;}
  if(m.w<=0||m.h<=0||m.duration<=0||!File.Exists(m.file))throw new IOException("No video with a known duration was found.");
  double factor=Math.Min(1,Math.Min(1280.0/m.w,800.0/m.h));
  m.pw=Math.Max(1,(int)(m.w*factor));m.ph=Math.Max(1,(int)(m.h*factor));return m;
 }
 public Process Preview(double time,bool play){
  string args="-v error -nostdin -ss "+N(Math.Max(0,Math.Min(time,duration-.08)))+" -i "+Q(file)+" -map 0:V:0 -an -vf "+(play?"fps=24,":"")+"scale="+pw+":"+ph+":flags=bilinear -pix_fmt bgra "+(play?"":"-frames:v 1 ")+"-f rawvideo pipe:1";
  return Process.Start(Info("ffmpeg",args));
 }
 public static async Task<Bitmap> Read(Process process,byte[] bytes,int width,int height){
  var stream=process.StandardOutput.BaseStream;
  int pos=0;
  while(pos<bytes.Length){
   int count=await stream.ReadAsync(bytes,pos,bytes.Length-pos).ConfigureAwait(false);
   if(count==0)return null;pos+=count;
  }
  var b=new Bitmap(width,height,PixelFormat.Format32bppRgb);
  var data=b.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,b.PixelFormat);
  Marshal.Copy(bytes,0,data.Scan0,bytes.Length);b.UnlockBits(data);return b;
 }
 // Pasting a video uses a file reference. Keep it usable after the editor closes.
 internal static readonly string ClipboardFolder=Path.Combine(Path.GetTempPath(),"cptr-clipboard");
 internal static void PruneClipboardVideos(string current){
  try{
   foreach(var file in new DirectoryInfo(ClipboardFolder).EnumerateFiles("*.mp4")){
    Guid id;
    if(file.FullName!=current&&Guid.TryParseExact(Path.GetFileNameWithoutExtension(file.Name),"N",out id)
       &&file.LastWriteTimeUtc<DateTime.UtcNow.AddDays(-1))file.Delete();
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 public string Export(Cut cut,string folder,bool gpu,bool temporary=false){
  Directory.CreateDirectory(folder);
  string name=temporary?Guid.NewGuid().ToString("N"):Path.GetFileNameWithoutExtension(file)+" - edited";
  string output=Path.Combine(folder,name+".mp4");
  for(int i=2;File.Exists(output);i++)output=Path.Combine(folder,name+" "+i+".mp4");
  var tmp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"cptr-"+Guid.NewGuid().ToString("N")));
  string partial=Path.Combine(folder,"."+Guid.NewGuid().ToString("N")+".mp4");
  try{
   var inputs=new StringBuilder("-v error -nostdin -n -ss "+N(cut.left)+" -t "+N(cut.right-cut.left)+" -i "+Q(file));
   var graph=new StringBuilder("[0:V:0]setpts=PTS-STARTPTS,format=yuv444p[v0];");
   int index=0,input=0;
   foreach(var c in cut.Ordered){
    if(c.end<=cut.left||c.start>=cut.right)continue;
    var s=c.art;var r=s.Bounds;
    string on="enable='gte(t,"+N(c.start-cut.left)+")*lt(t,"+N(c.end-cut.left)+")'";
    string prev="[v"+index+"]",next="[v"+(++index)+"]";
    if(s.tool==Mark.Blur||s.tool==Mark.Pixelate){
     int block=Math.Max(4,s.width*4);
     string fx=s.tool==Mark.Blur?"gblur=sigma="+s.width:"scale="+Math.Max(1,r.Width/block)+":"+Math.Max(1,r.Height/block)+":flags=area,scale="+r.Width+":"+r.Height+":flags=neighbor";
     graph.Append(prev+"split[base"+index+"][region"+index+"];[region"+index+"]crop="+r.Width+":"+r.Height+":"+r.X+":"+r.Y+","+fx+"[fx"+index+"];[base"+index+"][fx"+index+"]overlay="+r.X+":"+r.Y+":format=yuv444:"+on+next+";");
    }else{
     string png=Path.Combine(tmp.FullName,index+".png");
     using(var b=new Bitmap(w,h,PixelFormat.Format32bppArgb)){
      using(var g=Graphics.FromImage(b))s.Draw(g);
      b.Save(png,ImageFormat.Png);
     }
     inputs.Append(" -i "+Q(png));
     graph.Append(prev+"["+(++input)+":v]overlay=format=yuv444:"+on+next+";");
    }
   }
   graph.Append("[v"+index+"]");
   var region=cut.crop;
   if(!region.IsEmpty)graph.Append("crop="+region.Width+":"+region.Height+":"+region.X+":"+region.Y+",");
   string audioMap="0:a:0?";
   if(cut.removed.Count>0){
    // Apply timed marks in source time, then close gaps without changing frame cadence.
    var spans=cut.Kept().ToArray();
    if(spans.Length==0)throw new IOException("Keep a section of the video before exporting.");
    string keep=string.Join("+",spans.Select(s=>"gte(t,"+N(s.start-cut.left)+")*lt(t,"+N(s.end-cut.left)+")"));
    double last=cut.left;
    graph.Append("select='"+keep+"',setpts='PTS");
    foreach(var span in spans){
     if(span.start>last)graph.Append("-gte(T,"+N(span.start-cut.left)+")*"+N(span.start-last)+"/TB");
     last=span.end;
    }
    graph.Append("',");
    if(HasAudio(file)){
     audioMap="[sound]";
     graph.Append("null[joined];[0:a:0]aresample=async=1:first_pts=0,apad=whole_dur="+N(cut.right-cut.left)+",asplit="+spans.Length);
     for(int i=0;i<spans.Length;i++)graph.Append("[a"+i+"]");
     for(int i=0;i<spans.Length;i++){
      var s=spans[i];
      graph.Append(";[a"+i+"]atrim=start="+N(s.start-cut.left)+":end="+N(s.end-cut.left)+",asetpts=PTS-STARTPTS[part"+i+"]");
     }
     graph.Append(";");
     for(int i=0;i<spans.Length;i++)graph.Append("[part"+i+"]");
     graph.Append("concat=n="+spans.Length+":v=0:a=1[sound];[joined]");
    }
   }
   graph.Append("pad=ceil(iw/2)*2:ceil(ih/2)*2,format=yuv420p[out]");
   string script=Path.Combine(tmp.FullName,"render.txt");File.WriteAllText(script,graph.ToString());
   string args=inputs+" -filter_complex_threads 3 -/filter_complex "+Q(script)+" -map [out] -map "+audioMap+" -c:a aac -aac_coder fast -b:a 192k -movflags +faststart -t "+N(cut.Length);
   bool encoded=false;
   if(gpu)try{
    if(Cptr.Encoder()=="h264_nvenc"){Run(Info("ffmpeg",args+" -c:v h264_nvenc -preset p4 -cq 19 "+Q(partial)));encoded=true;}
   }catch(Exception){if(File.Exists(partial))File.Delete(partial);}
   if(!encoded)Run(Info("ffmpeg",args+" -c:v libx264 -preset veryfast -crf 18 -threads 4 "+Q(partial)));
   if(!File.Exists(partial)||new FileInfo(partial).Length<900)throw new IOException("No frames exported. Try a longer selection.");
   File.Move(partial,output);return output;
  }finally{
   try{if(File.Exists(partial))File.Delete(partial);tmp.Delete(true);}catch(IOException){}
  }
 }
}

sealed class VideoEditor:StudioWindow {
 readonly Movie movie;
 public string SourcePath{get{return movie.file;}}
 readonly string folder;
 readonly Action<string> saved;
 Cut cut;
 readonly Stack<Cut> undo=new Stack<Cut>(),redo=new Stack<Cut>();
 Color mint{get{return Theme.Current.Accent;}}
 Color ink{get{return Theme.Current.Surface;}}
 Color panel{get{return Theme.Current.Button;}}
 public void ApplyTheme(){
  var t=Theme.Current;BackColor=t.Canvas;t.Caption(this);
  if(Font.Name!=t.Face)Font=new Font(t.Face,Math.Max(10,U(13)),FontStyle.Regular,GraphicsUnit.Pixel);
  foreach(Control c in Controls){
   var button=c as Button;
   if(button!=null&&button!=swatch&&!palette.Contains(button))t.StyleButton(button,button==export||button==modes[mode]);
  }
  Invalidate(true);
 }
 readonly List<Button> modes=new List<Button>();
 readonly StickerLibrary stickers=new StickerLibrary();
 const int StickerMode=(int)Mark.Sticker,CropMode=(int)Mark.Crop;
 Button cutSelection,fullFrame;
 Interval selection;
 Rectangle canvas;
 bool HasSelection{get{return selection.Length>=MinLen;}}
 void ChangeTrim(double a,double b,bool reset=false){
  var next=cut.Clone();next.left=a;next.right=b;
  if(reset)next.removed.Clear();
  if(next.Length<MinLen){status="Keep a little more of the clip.";Invalidate();return;}
  SaveState();cut=next;selection=default(Interval);RefreshUi();
 }
 void CutSelection(){
  if(!HasSelection)return;
  var next=cut.Clone();next.Exclude(selection);
  if(next.Length<MinLen||next.Length>=cut.Length){status="Select part of the remaining clip.";Invalidate();return;}
  SaveState();cut=next;
  double target=cut.Next(selection.start);
  selection=default(Interval);Jump(target<cut.right?target:cut.Kept().Last().end-.04);RefreshUi();
 }
 Button play,export,copy,size,back,forward,delete,swatch;
 readonly List<Button> controls=new List<Button>();
 int width=4,selected=-1,firstRow,drag=-1;
 int rangeAnchor=-1,dragRow=-1,downX;
 bool moved,extendDrag;
 int dragX;
 readonly Timer edgePan=new Timer{Interval=32};
 int Low{get{return Math.Min(rangeAnchor,selected);}}
 int High{get{return Math.Max(rangeAnchor,selected);}}
 bool Chosen(int i){return i>=Low&&i<=High;}
 void SelectRow(int i,bool extend){
  CancelDoubleD();
  if(!extend||rangeAnchor<0)rangeAnchor=i;
  selected=i;RefreshUi();
 }
 double time,anchor,oldStart,oldEnd;
 int mode;
 Color color=EditorBar.Palette[0];
 Stroke draft;
 ElementDrag manipulation;
 Stroke preview;
 void EndManipulation(){manipulation=null;preview=null;}
 void FocusCue(int index,Stroke item){
  var cue=cut.cues[index];
  if(cue.art!=item||cut.Ordered.Last()!=cue){
   SaveState();cue.order=cut.NextOrder;cue.art=item;
  }
  if(index<firstRow||index>=firstRow+Rows)firstRow=Math.Max(0,index-Rows+1);
  SelectRow(index,false);
 }
 bool VisibleNow(Cue cue){return time>=cue.start&&time<cue.end;}
 IEnumerable<Stroke> VisibleArt(){
  foreach(var cue in cut.Ordered)
   if(VisibleNow(cue)&&(manipulation==null||cue!=cut.cues[manipulation.index]))yield return cue.art;
  if(preview!=null)yield return preview;
 }
 float ViewScale{get{return (float)view.Width/movie.w;}}
 TextBox text;
 Bitmap frame;
 Process reader;
 bool playing,busy,dirty,closing;
 string status="Loading video…";
 Rectangle view;
 readonly Timer seek=new Timer{Interval=40};
 readonly float dpi;
 int U(int n){return (int)Math.Round(n*dpi);}
 readonly TimelineScroll horizontal=new TimelineScroll(false){TabStop=false,AccessibleName="Scroll through time"};
 readonly TimelineScroll vertical=new TimelineScroll(true){TabStop=false,AccessibleName="Scroll annotation tracks"};
 readonly List<Button> palette=new List<Button>();
 int barBottom;
 void UpdateColor(){
  swatch.BackColor=color;
  foreach(var b in palette){
   b.Enabled=!busy&&mode!=StickerMode;
   b.FlatAppearance.BorderColor=b.BackColor==Color.White?Color.SlateGray:Color.White;
   b.FlatAppearance.BorderSize=b.BackColor.ToArgb()==color.ToArgb()?3:0;
  }
 }
 Button match,zoomIn,zoomOut,fit;
 double fraction=.38,zoom=1,origin;
 bool splitting;
 int gripOffset;
 int Y{get{return Math.Max(barBottom+U(102),Math.Min(ClientSize.Height-U(213),(int)Math.Round(ClientSize.Height*(1-fraction))));}}
 int RowHeight{get{return Math.Max(1,U(26));}}
 int Rows{get{return Math.Max(1,(ClientSize.Height-Y-U(160))/RowHeight);}}
 int ScrollY{get{return ClientSize.Height-U(54);}}
 int X{get{return U(134);}}
 int Span{get{return Math.Max(1,ClientSize.Width-X-U(42));}}
 double Duration{get{return movie.duration/zoom;}}
 int At(double t){return X+(int)Math.Round(Span*(t-origin)/Duration);}
 double Limit(double x,double lo,double hi){return Math.Max(lo,Math.Min(x,hi));}
 double When(int x){return origin+Limit((x-X)/(double)Span,0,1)*Duration;}
 void Pan(double start){
  origin=Limit(start,0,Math.Max(0,movie.duration-Duration));
  horizontal.Value=Math.Min(horizontal.Maximum-horizontal.LargeChange+1,(int)Math.Round(origin/movie.duration*1000000));
  Invalidate(new Rectangle(0,Y,ClientSize.Width,ClientSize.Height-Y));
 }
 void ZoomTo(double next,double pivot){
  double relative=Limit((pivot-origin)/Duration,0,1);
  zoom=Limit(next,1,128);
  horizontal.LargeChange=(int)Math.Round(1000000/zoom);
  horizontal.SmallChange=horizontal.LargeChange/12;
  horizontal.Enabled=!busy&&zoom>1;
  zoomOut.Enabled=fit.Enabled=!busy&&zoom>1;zoomIn.Enabled=!busy&&zoom<128;
  Pan(pivot-relative*Duration);
 }
 void Follow(){
  if(time<origin||time>origin+Duration)Pan(time-Duration*.15);
 }
 void SyncRows(){
  int count=cut.cues.Count;
  firstRow=Math.Max(0,Math.Min(firstRow,count-Rows));
  vertical.Maximum=Math.Max(0,count-1);vertical.LargeChange=Rows;vertical.SmallChange=1;
  vertical.Value=firstRow;vertical.Enabled=!busy&&count>Rows;
 }
 double MinLen{get{return Math.Min(.08,movie.duration/2);}}
 static string Clock(double t){return TimeSpan.FromSeconds(t).ToString(t>=3600?@"hh\:mm\:ss\.ff":@"mm\:ss\.ff");}
 readonly Button open;
 public VideoEditor(Movie m,string output,Action<string> callback,Action<Form> openFile=null){
  movie=m;folder=output;saved=callback;cut=new Cut{right=m.duration};
  Text="cptr   /   Video markup     ·     "+Path.GetFileName(m.file);
  BackColor=Color.FromArgb(13,17,24);DoubleBuffered=true;KeyPreview=true;AutoScaleMode=AutoScaleMode.None;
  var area=Screen.FromPoint(Cursor.Position).WorkingArea;
  using(var g=CreateGraphics())dpi=Math.Min(g.DpiX/96f,Math.Min((area.Width-32)/1050f,(area.Height-55)/590f));
  StartPosition=FormStartPosition.Manual;
  MinimumSize=new Size(U(1040),U(580));
  Size=new Size(Math.Min(area.Width,U(1240)),Math.Min(area.Height,U(840)));
  Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
  Font=new Font("Segoe UI",Math.Max(10,U(13)),FontStyle.Regular,GraphicsUnit.Pixel);
  InstallCaption(dpi,true);
  int left=12;
  int[] widths={58,87,70,60,63,61,60,76,85};
  for(int i=0;i<8;i++){
   int index=i;
   modes.Add(Btn(((Mark)i).ToString(),left,12,widths[i],()=>Choose(index)));
   left+=widths[i]+3;
  }
  modes.Add(Btn("Crop",left,12,68,()=>Choose(CropMode)));
  modes.Add(Btn("Stickers",left,12,widths[8],()=>{if(stickers.Pick(this))Choose(StickerMode);}));
  StickerLibrary.Drops(this,(files,at)=>{
   if(busy)return;
   Stop();CommitText();
   if(draft!=null||!stickers.Import(this,files))return;
   Choose(StickerMode);
   if(canvas.Contains(at)&&frame!=null){
    draft=new Stroke{tool=Mark.Sticker,sticker=stickers.Current,page=new Size(movie.w,movie.h)};
    draft.points.Add(Map(at));Add();
   }
  });
  swatch=Btn("Color…",660,12,36,()=>{
   using(var d=new ColorDialog{Color=color,FullOpen=true})if(d.ShowDialog(this)==DialogResult.OK)color=d.Color;
   UpdateColor();
  });
  foreach(var c in EditorBar.Palette){
   var chip=Btn("",0,0,22,()=>{color=c;UpdateColor();});
   chip.BackColor=c;chip.AccessibleName=ColorTranslator.ToHtml(c);
   chip.Paint+=(s,e)=>{
    if(chip.FlatAppearance.BorderSize>0)Icons.Draw(e.Graphics,"Done",c.GetBrightness()>.65?Color.Black:Color.White,U(4),U(4),U(14));
   };
   palette.Add(chip);
  }
  swatch.AccessibleName="Choose color";swatch.Paint+=Icons.Paint;
  size=Btn("4 px  ▾",702,12,60,()=>{
   var menu=new ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=true};
   Theme.Current.Menu(menu);
   foreach(int n in EditorBar.Widths){
    var item=new ToolStripMenuItem(n+" px"){Checked=n==width};
    item.Click+=(s,e)=>{width=n;size.Text=n+" px  ▾";};
    menu.Items.Add(item);
   }
   menu.Closed+=(s,e)=>menu.Dispose();
   menu.Show(size,new Point(0,size.Height));
  });
  back=Btn("Undo",779,12,64,()=>History(undo,redo));
  forward=Btn("Redo",847,12,64,()=>History(redo,undo));
  delete=Btn("Delete",915,12,84,Remove);
  delete.AccessibleDescription="Delete selection (Delete or D twice)";
  open=Btn("Open…",0,0,78,()=>openFile(this),false);
  open.Enabled=openFile!=null;
  open.AccessibleDescription="Open an image or video (Ctrl+O)";
  fullFrame=Btn("Reset crop",0,0,112,()=>{SaveState();cut.crop=Rectangle.Empty;Choose(0);RefreshUi();});
  play=Btn("Play",-1,0,86,Toggle);
  Btn("Trim start",-1,0,105,()=>ChangeTrim(Math.Min(time,cut.right-MinLen),cut.right));
  Btn("Trim end",-1,0,99,()=>ChangeTrim(cut.left,Math.Max(time,cut.left+MinLen)));
  cutSelection=Btn("Cut selection",-1,0,129,CutSelection);
  Btn("Reset trim",-1,0,106,()=>ChangeTrim(0,movie.duration,true));
  copy=Btn("Copy",0,0,84,()=>Export(true));
  copy.AccessibleDescription="Copy edited MP4 without saving to captures (Ctrl+C)";
  export=Btn("Export MP4",0,0,144,()=>Export());export.BackColor=mint;export.ForeColor=ink;
  match=Btn("Match longest",0,0,120,MatchLongest);
  zoomOut=Btn("−",0,0,33,()=>ZoomTo(zoom/2,time));
  zoomIn=Btn("+",0,0,33,()=>ZoomTo(zoom*2,time));
  zoomIn.AccessibleName="Zoom in";zoomOut.AccessibleName="Zoom out";
  fit=Btn("Fit",0,0,45,()=>ZoomTo(1,0));
  horizontal.Maximum=999999;
  horizontal.Scroll+=(s,e)=>Pan(e.NewValue*movie.duration/1000000);
  vertical.Scroll+=(s,e)=>{firstRow=e.NewValue;Invalidate();};
  Controls.AddRange(new Control[]{horizontal,vertical});
  ZoomTo(1,0);
  // Coalesce rapid moves into one pending seek without starving the active frame.
  seek.Tick+=(s,e)=>{if(reader==null)Decode(false);};
  edgePan.Tick+=(s,e)=>PanDrag();
  Shown+=(s,e)=>Decode(false);
  Resize+=(s,e)=>LayoutVideo();LayoutVideo();Choose(0);RefreshUi();ApplyTheme();
 }
 Button Btn(string title,int x,int y,int w,Action action,bool commit=true){
  var b=new Button{Text=title,FlatStyle=FlatStyle.Flat,BackColor=panel,ForeColor=Theme.Current.Text,TabStop=false,Cursor=Cursors.Hand,Bounds=new Rectangle(U(x),U(y),U(w),U(34))};
  b.FlatAppearance.BorderSize=0;
  b.Click+=(s,e)=>{CancelDoubleD();if(commit)CommitText();if(b!=play&&(commit||playing))Stop();ActiveControl=null;action();};
  Controls.Add(b);if(x<0)controls.Add(b);return b;
 }
 void LayoutVideo(){
  if(ClientSize.Height<=0||ClientSize.Width<=0||WindowState==FormWindowState.Minimized)return;
  barBottom=TitleHeight+EditorBar.Arrange(dpi,ClientSize.Width,TitleHeight,modes,swatch,palette,null,size,open,back,forward,delete,null,null,copy,export);
  int x=U(12);
  foreach(var b in controls){b.Location=new Point(x,Y+U(8));x+=b.Width+U(6);}
  match.Location=new Point(ClientSize.Width-U(134),Y+U(8));
  horizontal.Bounds=new Rectangle(X,ScrollY,Span,U(20));
  vertical.Bounds=new Rectangle(X+Span+U(10),Y+U(100),U(21),ScrollY-Y-U(104));
  zoomOut.Bounds=new Rectangle(U(7),ScrollY-U(3),U(34),U(26));
  zoomIn.Bounds=new Rectangle(U(45),ScrollY-U(3),U(34),U(26));
  fit.Bounds=new Rectangle(U(83),ScrollY-U(3),U(44),U(26));
  SyncRows();
  fullFrame.Location=new Point(delete.Right+U(10),delete.Top);fullFrame.Height=delete.Height;
  var area=mode==CropMode||cut.crop.IsEmpty?new Rectangle(0,0,movie.w,movie.h):cut.crop;
  double factor=Math.Min((ClientSize.Width-U(32))/(double)area.Width,Math.Max(1,Y-barBottom-U(32))/(double)area.Height);
  int w=Math.Max(1,(int)(area.Width*factor)),h=Math.Max(1,(int)(area.Height*factor));
  canvas=new Rectangle((ClientSize.Width-w)/2,barBottom+U(4)+(Y-barBottom-U(32)-h)/2,w,h);
  view=new Rectangle(canvas.X-(int)(area.Left*factor),canvas.Y-(int)(area.Top*factor),(int)(movie.w*factor),(int)(movie.h*factor));Invalidate();
 }
 void Choose(int i){
  bool layout=mode==CropMode||i==CropMode;
  mode=i;
  if(layout){SelectRow(-1,false);LayoutVideo();}
  size.Enabled=swatch.Enabled=mode!=StickerMode&&mode!=CropMode;
  for(int j=0;j<modes.Count;j++)Theme.Current.StyleButton(modes[j],i==j);
  if(mode==1)color=EditorBar.Palette[1];UpdateColor();Invalidate();
 }
 void SaveState(){undo.Push(cut.Clone());redo.Clear();dirty=true;status="";}
 void History(Stack<Cut> from,Stack<Cut> to){
  if(from.Count==0)return;Stop();selection=default(Interval);to.Push(cut);cut=from.Pop();LayoutVideo();dirty=true;status="";SelectRow(-1,false);
 }
 void Remove(){if(selected<0)return;SaveState();cut.cues.RemoveRange(Low,High-Low+1);SelectRow(-1,false);}
 void RefreshUi(){
  size.Enabled=swatch.Enabled=mode!=StickerMode&&mode!=CropMode;
  fullFrame.Visible=!cut.crop.IsEmpty;cutSelection.Enabled=HasSelection;
  UpdateColor();SyncRows();match.Enabled=High>Low;
  back.Enabled=undo.Count>0;forward.Enabled=redo.Count>0;delete.Enabled=selected>=0;Invalidate();
 }
 void Stop(){
  seek.Stop();playing=false;play.Text="Play";var p=reader;reader=null;
  if(p!=null)try{if(!p.HasExited)p.Kill();}catch(InvalidOperationException){}
 }
 void Toggle(){
  if(playing){Stop();Invalidate();return;}
  time=cut.Next(time);
  if(time>=cut.right-.02)time=cut.Next(cut.left);
  Decode(true);
 }
 void Jump(double t){
  if(playing)Stop();
  time=Limit(t,0,movie.duration);
  if(drag<0)Follow();
  if(!seek.Enabled)seek.Start();
  Invalidate();
 }
 async void Decode(bool run){
  Stop();if(closing)return;
  Process p=null;
  try{
   double start=time;
   p=reader=movie.Preview(start,run);var errors=p.StandardError.ReadToEndAsync();
   playing=run;play.Text=run?"Pause":"Play";
   byte[] bytes=new byte[movie.pw*movie.ph*4];int count=0;
   var clock=new Stopwatch();
   while(p==reader){
    var next=await Movie.Read(p,bytes,movie.pw,movie.ph);
    if(next==null){
     if(reader==p&&count==0){string error=await errors;throw new IOException(error.Length>0?error:"Could not decode this frame.");}
     break;
    }
    if(!clock.IsRunning)clock.Start();
    double offset=count++/24.0;
    int delay=(int)(offset*1000-clock.ElapsedMilliseconds);
    if(delay>0)await Task.Delay(delay);
    if(reader!=p||run&&start+offset>=cut.right){next.Dispose();break;}
    if(run&&cut.removed.Count>0){
     double target=cut.Next(start+offset);
     if(target>start+offset){
      next.Dispose();time=target;
      if(target<cut.right){Decode(true);return;}
      break;
     }
    }
    if(frame!=null)frame.Dispose();frame=next;if(run){time=start+offset;Follow();}status="";Invalidate();
    if(!run)break;
   }
   if(run&&reader==p)time=cut.right;
  }catch(Exception ex){if(reader==p&&!closing)status=ex.Message.Split('\n')[0];}
  finally{
   if(p==reader&&!closing){
    // A newer scrub target may already be queued. Only playback owns the clock.
    if(run)Stop();else reader=null;
    Invalidate();
   }
   if(p!=null)p.Dispose();
  }
 }
 void LabelAt(Graphics g,string label,int x,int y,int w,Color c){
  TextRenderer.DrawText(g,label,Font,new Rectangle(x,y,w,U(22)),c,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
 }
 void Fill(Graphics g,Color c,int x,int y,int w,int h){using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,Math.Max(1,w),h);}
 void Track(Graphics g,string name,double a,double b,int y,Color c,bool active){
  int l=At(a),r=At(b);
  LabelAt(g,name,U(14),y,X-U(19),active?Theme.Current.OnAccent:Theme.Current.Text);
  Fill(g,panel,X,y,Span,U(21));
  Theme.Current.Edge(g,new Rectangle(X,y,Span,U(21)),true);
  if(l>=X+Span||r<=X){
   LabelAt(g,r<=X?"◀ Earlier":"Later ▶",r<=X?X+U(7):X+Span-U(74),y,U(70),Theme.Current.Muted);return;
  }
  var state=g.Save();g.SetClip(new Rectangle(X,y,Span,U(21)));
  Fill(g,c,l,y,r-l,U(21));
  Color handle=c.GetBrightness()>.60?Color.FromArgb(29,29,37):Color.White;
  Fill(g,handle,l,y,U(3),U(21));Fill(g,handle,r-U(3),y,U(3),U(21));
  Theme.Current.Edge(g,new Rectangle(l,y,r-l,U(21)));
  g.Restore(state);
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;
  Fill(g,ink,0,0,ClientSize.Width,barBottom);Fill(g,ink,0,Y,ClientSize.Width,ClientSize.Height-Y);
  Fill(g,panel,0,Y-U(24),ClientSize.Width,U(24));
  var theme=Theme.Current;
  theme.Edge(g,new Rectangle(0,0,ClientSize.Width,barBottom));
  theme.Edge(g,new Rectangle(0,Y,ClientSize.Width,ClientSize.Height-Y));
  if((theme.Retro||theme.XP)){
   using(var gradient=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0,Y-U(24),ClientSize.Width,U(24)),theme.XP&&!theme.DarkXP?Color.CornflowerBlue:theme.Title,Theme.Mix(theme.Title,theme.Accent,28),theme.XP?90f:0f))
    g.FillRectangle(gradient,0,Y-U(24),ClientSize.Width,U(24));
  }
  Color band=(theme.Retro||theme.XP)?theme.TitleText:theme.Muted;
  Fill(g,splitting?mint:band,ClientSize.Width/2-U(38),Y-U(14),U(76),U(4));
  string rows=cut.cues.Count==0?"No annotations":"Tracks "+(firstRow+1)+"–"+Math.Min(firstRow+Rows,cut.cues.Count)+" of "+cut.cues.Count;
  LabelAt(g,rows+(cut.cues.Count>Rows?"   ·   Scroll for more":""),U(14),Y-U(23),U(340),(theme.Retro||theme.XP)?theme.TitleText:mint);
  LabelAt(g,"Drag to resize",ClientSize.Width/2+U(53),Y-U(23),U(125),band);
  LabelAt(g,"Zoom  "+zoom+"×    "+Clock(origin)+" – "+Clock(origin+Duration),ClientSize.Width-U(289),Y-U(23),U(285),band);
  if(frame!=null){
   Bitmap composed=null;
   var visible=VisibleArt().ToArray();
   bool filter=visible.Any(a=>a.tool==Mark.Blur||a.tool==Mark.Pixelate);
   if(filter)foreach(var s in visible){
    if(composed==null)composed=new Bitmap(frame);
    if(s.tool!=Mark.Blur&&s.tool!=Mark.Pixelate){using(var layer=Graphics.FromImage(composed)){layer.ScaleTransform((float)movie.pw/movie.w,(float)movie.ph/movie.h);s.Draw(layer);}continue;}
    var art=new Stroke{tool=s.tool,color=s.color,width=Math.Max(1,s.width*movie.pw/movie.w),text=s.text};
    foreach(var pt in s.points)art.points.Add(new Point(pt.X*movie.pw/movie.w,pt.Y*movie.ph/movie.h));
    art.Apply(ref composed);

   }
   var clip=g.Save();g.SetClip(canvas);
   g.DrawImage(composed??frame,view);if(composed!=null)composed.Dispose();
   if(!filter||draft!=null&&text==null||preview!=null||selected>=0){
    var state=g.Save();g.SetClip(canvas);g.TranslateTransform(view.X,view.Y);g.ScaleTransform((float)view.Width/movie.w,(float)view.Height/movie.h);
    if(!filter)foreach(var art in visible)art.Draw(g);
    if(draft!=null&&text==null&&mode!=CropMode)draft.Draw(g);
    if(preview!=null)preview.Selection(g,ViewScale,mint);
    else if(selected>=0&&!playing&&draft==null&&Low==High&&VisibleNow(cut.cues[selected]))
     cut.cues[selected].art.Selection(g,ViewScale,mint);
    g.Restore(state);
   }
   g.Restore(clip);
   if(mode==CropMode){
    var box=draft==null?cut.crop:draft.Bounds;
    if(!box.IsEmpty){
     var rect=Rectangle.Round(new RectangleF(view.X+box.X*ViewScale,view.Y+box.Y*ViewScale,box.Width*ViewScale,box.Height*ViewScale));
     var shade=g.Save();g.ExcludeClip(rect);Fill(g,Color.FromArgb(165,Color.Black),view.X,view.Y,view.Width,view.Height);g.Restore(shade);
     g.DrawRectangle(Pens.White,rect);
    }
   }
  }
  int info=controls.Last().Right+U(10);
  LabelAt(g,Clock(time)+"  ·  "+(HasSelection?"Cut "+Clock(selection.Length):"Output "+Clock(cut.Length)),info,Y+U(14),match.Left-info,Theme.Current.Text);
  LabelAt(g,"Seek",U(14),Y+U(50),X,Theme.Current.Muted);
  Fill(g,panel,X,Y+U(59),Span,U(4));Fill(g,mint,X,Y+U(59),(int)Limit(At(time)-X,0,Span),U(4));
  Track(g,"Trim",cut.left,cut.right,Y+U(74),Theme.Current.Trim,false);
  if(!HasSelection&&cut.removed.Count==0&&Math.Min(X+Span,At(cut.right))-Math.Max(X,At(cut.left))>U(350)){
   int center=(Math.Min(X+Span,At(cut.right))+Math.Max(X,At(cut.left)))/2;
   TextRenderer.DrawText(g,"Drag here to select a section to cut",Font,new Rectangle(center-U(155),Y+U(74),U(310),U(21)),
    theme.Trim.GetBrightness()>.56?Color.Black:Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
  }
  foreach(var gap in cut.removed)ShadeRange(g,gap,Color.FromArgb(205,15,15,20));
  if(HasSelection)ShadeRange(g,selection,Color.Crimson);
  foreach(int edge in new[]{At(cut.left),At(cut.right)}){
   if(edge<X||edge>X+Span)continue;
   Fill(g,theme.Text,edge-U(5),Y+U(73),U(10),U(23));
   Fill(g,theme.Surface,edge-U(1),Y+U(78),U(2),U(13));
  }
  for(int i=firstRow;i<Math.Min(firstRow+Rows,cut.cues.Count);i++){
   var c=cut.cues[i];int y=Y+U(100)+(i-firstRow)*RowHeight;
   if(Chosen(i))Fill(g,mint,U(6),y,X-U(10),U(21));
   Track(g,(i+1)+"   "+c.art.tool,c.start,c.end,y,Chosen(i)?Theme.Current.Lane(i):Theme.Current.Track,Chosen(i));
  }
  if(time>=origin&&time<=origin+Duration){
   var needle=theme.Fantasy?theme.Text:theme.DarkXP?Color.Orange:theme.Name=="Classic 95"?Color.Maroon:theme.Name=="Porcelain"?Color.Crimson:mint;
   Fill(g,Color.FromArgb(132,needle.GetBrightness()<.5?Color.White:Color.Black),At(time)-U(2),Y+U(53),U(4),ScrollY-Y-U(60));
   Fill(g,needle,At(time)-U(1),Y+U(53),U(2),ScrollY-Y-U(60));using(var brush=new SolidBrush(needle))g.FillEllipse(brush,At(time)-U(5),Y+U(56),U(10),U(10));
  }
  string hint="Trim   ·   Drag either edge to shorten   ·   Drag across the middle, then Cut selection   ·   Space plays a muted preview";
  if(selected>=0)hint="Shift-click to select a range   ·   Ctrl+A selects all   ·   "+Clock(cut.cues[selected].start)+" – "+Clock(cut.cues[selected].end);
  if(High>Low)hint=(High-Low+1)+" selected   ·   Tracks "+(Low+1)+"–"+(High+1)+"   ·   Longest "+Clock(Longest(cut))+"   ·   Drag edges for equal lengths   ·   Esc clears";
  if(mode==StickerMode&&High<=Low)hint="Stickers   ·   Click to place   ·   Shift-drag to rotate and scale   ·   S to choose another";
  if(preview!=null||selected>=0&&Low==High)hint="Drag to move   ·   Ctrl-drag to resize   ·   Alt-click behind   ·   Shift-click tracks to select a range";
  var active=preview??(selected>=0&&Low==High?cut.cues[selected].art:null);
  if(active!=null&&active.tool==Mark.Sticker)hint=manipulation!=null&&manipulation.twist?active.StickerStatus:Stroke.StickerHint;
  if(HasSelection)hint="Cut selection removes "+Clock(selection.start)+" – "+Clock(selection.end)+"   ·   Esc cancels";
  if(mode==CropMode)hint=(draft==null?"":draft.Bounds.Width+" × "+draft.Bounds.Height+"   ·   ")+"Drag a rectangle to keep   ·   Release to crop the entire video   ·   Esc cancels";
  LabelAt(g,status==""?hint:status,U(14),ClientSize.Height-U(27),ClientSize.Width-U(28),status==""?Theme.Current.Muted:Theme.Current.Text);
 }
 void ShadeRange(Graphics g,Interval r,Color color){
  int x=Math.Max(X,At(Math.Max(cut.left,r.start))),end=Math.Min(X+Span,At(Math.Min(cut.right,r.end)));
  if(end>x)Fill(g,color,x,Y+U(74),end-x,U(21));
 }
 Point Map(Point p){return new Point((int)Limit((p.X-view.X)*(double)movie.w/view.Width,0,movie.w-1),(int)Limit((p.Y-view.Y)*(double)movie.h/view.Height,0,movie.h-1));}
 void Add(){
  CancelDoubleD();
  SaveState();
  double at=Limit(time,0,movie.duration-MinLen);
  cut.cues.Add(new Cue{art=draft,start=at,end=Math.Min(movie.duration,at+3),order=cut.NextOrder});
  selected=rangeAnchor=cut.cues.Count-1;firstRow=Math.Max(0,selected-Rows+1);draft=null;RefreshUi();
 }
 void CommitText(){
  if(text==null)return;
  draft.text=text.Text;text.Dispose();text=null;
  if(String.IsNullOrWhiteSpace(draft.text))draft=null;else Add();
 }
 double Longest(Cut source){
  double length=0;
  for(int i=Low;i<=High;i++)length=Math.Max(length,source.cues[i].end-source.cues[i].start);
  return length;
 }
 void ResizeGroup(Cut source,double seconds,bool leftEdge){
  seconds=Limit(seconds,MinLen,movie.duration);
  for(int i=Low;i<=High;i++){
   var before=source.cues[i];var cue=cut.cues[i];
   // Keep the opposite edge fixed unless the video boundary prevents it.
   cue.start=Limit(leftEdge?before.end-seconds:before.start,0,movie.duration-seconds);
   cue.end=cue.start+seconds;
  }
 }
 void MatchLongest(){
  if(High<=Low)return;
  SaveState();ResizeGroup(undo.Peek(),Longest(undo.Peek()),false);RefreshUi();
 }
 bool OnDivider(int y){return y>=Y-U(24)&&y<Y;}
 protected override void OnMouseDown(MouseEventArgs e){
  PointerDown(e,(ModifierKeys&Keys.Shift)!=0);
 }
 void PointerDown(MouseEventArgs e,bool extend){
  CancelDoubleD();
  if(busy||manipulation!=null||e.Button!=MouseButtons.Left)return;
  CommitText();ActiveControl=null;
  if(OnDivider(e.Y)){
   splitting=true;gripOffset=e.Y-Y;Capture=true;Cursor=Cursors.SizeNS;Invalidate();return;
  }
  if(e.Y>=Y+U(48)){
   if(e.Y>=ScrollY-U(4))return;
   if(playing)Stop();
   if(e.Y<Y+U(74)){drag=0;Capture=true;Jump(When(e.X));return;}
   bool trim=e.Y<Y+U(99);
   if(!trim){
    int i=firstRow+(e.Y-Y-U(99))/RowHeight;
    if(i>=cut.cues.Count||i>=firstRow+Rows)return;
    extendDrag=extend;
    dragRow=i;
    if(extend){
     var row=cut.cues[i];
     if(e.X<X||e.X<At(row.start)-U(9)||e.X>At(row.end)+U(9)||row.end<=origin||row.start>=origin+Duration){
      SelectRow(i,true);return;
     }
     if(!Chosen(i))SelectRow(i,true);
    }else if(!Chosen(i)||e.X<X-U(6))FocusCue(i,cut.cues[i].art);
   }
   oldStart=trim?cut.left:cut.cues[dragRow].start;oldEnd=trim?cut.right:cut.cues[dragRow].end;
   if(e.X<X-U(6)||oldEnd<=origin||oldStart>=origin+Duration){Jump(oldStart);return;}
   int dl=Math.Abs(e.X-At(oldStart)),dr=Math.Abs(e.X-At(oldEnd));
   if(Math.Min(dl,dr)<=U(9))drag=dl<dr?1:2;
   else if(e.X>At(oldStart)&&e.X<At(oldEnd))drag=3;
   else{if(!trim)SelectRow(dragRow,false);Jump(When(e.X));return;}
   if(trim){selection=default(Interval);SelectRow(-1,false);drag+=3;}
   anchor=When(e.X);downX=e.X;moved=false;Capture=true;return;
  }
  if(!canvas.Contains(e.Location)||frame==null)return;
  Stop();
  CanvasDown(Map(e.Location),ModifierKeys);
 }
 void CanvasDown(Point at,Keys keys){
  if(mode==CropMode){BeginStroke(at);return;}
  bool modified=(keys&(Keys.Shift|Keys.Control))!=0;
  var cues=cut.Ordered.Where(VisibleNow).ToList();
  int current=selected>=0&&Low==High?cues.IndexOf(cut.cues[selected]):-1;
  int hit=ElementDrag.Pick(cues.Select(c=>c.art).ToList(),at,(int)Math.Ceiling(5/ViewScale),current,modified,(keys&Keys.Alt)!=0);
  if(hit>=0){
   var cue=cues[hit];
   manipulation=new ElementDrag(cue.art,cut.cues.IndexOf(cue),at,new Size(movie.w,movie.h),keys,ViewScale);
   preview=cue.art;Cursor=manipulation.Cursor;Capture=true;Invalidate(view);return;
  }
  SelectRow(-1,false);
  if(!modified&&(keys&Keys.Alt)==0)BeginStroke(at);
 }
 void BeginStroke(Point at){
  draft=new Stroke{tool=(Mark)mode,width=width,color=color};draft.points.Add(at);
  if(mode==StickerMode){draft.tool=Mark.Sticker;draft.sticker=stickers.Current;draft.page=new Size(movie.w,movie.h);}
  if(mode==(int)Mark.Text){
   text=new TextBox{Location=new Point(Math.Min(view.X+(int)(at.X*ViewScale),ClientSize.Width-U(215)),view.Y+(int)(at.Y*ViewScale)),Width=U(200),Font=Font};
   Controls.Add(text);text.Focus();
  }else Capture=true;
 }
 protected override void OnMouseMove(MouseEventArgs e){
  if(busy)return;
  if(manipulation!=null){
   var at=manipulation.twist?new Point((int)((e.X-view.X)*(double)movie.w/view.Width),(int)((e.Y-view.Y)*(double)movie.h/view.Height)):Map(e.Location);
   preview=manipulation.Preview(at);
   if(manipulation.twist)Invalidate(new Rectangle(0,ClientSize.Height-U(30),ClientSize.Width,U(30)));
   Invalidate(view);return;
  }
  if(splitting){
   fraction=Limit(1-(e.Y-gripOffset)/(double)ClientSize.Height,U(213)/(double)ClientSize.Height,1-(barBottom+U(102))/(double)ClientSize.Height);
   LayoutVideo();return;
  }
  Cursor=OnDivider(e.Y)?Cursors.SizeNS:canvas.Contains(e.Location)?Cursors.Cross:Cursors.Default;
  if(e.Y>=Y+U(74)&&e.Y<Y+U(96)&&e.X>=X-U(6)&&e.X<=X+Span+U(6))
   Cursor=Math.Min(Math.Abs(e.X-At(cut.left)),Math.Abs(e.X-At(cut.right)))<=U(9)?Cursors.SizeWE:Cursors.IBeam;
  if(drag==0){Jump(When(e.X));return;}
  if(drag>0){
   if(!moved){
    if(Math.Abs(e.X-downX)<Math.Max(2,U(3)))return;
    moved=true;if(drag!=6)SaveState();
   }
   dragX=e.X;
   if(drag==3&&zoom>1&&(dragX<=X||dragX>=X+Span))edgePan.Start();else edgePan.Stop();
   UpdateDrag(When(dragX));return;
  }
  if(draft==null||text!=null)return;
  if(mode==CropMode)Invalidate();
  var pts=draft.points;Point q=Map(e.Location);
  if(q==pts.Last())return;
  if(mode>1&&pts.Count==2)pts[1]=q;else pts.Add(q);Invalidate(view);
 }
 void PanDrag(){
  if(drag!=3||!Capture){edgePan.Stop();return;}
  double direction=dragX<=X?-1:1;
  double before=time;
  UpdateDrag(When(dragX)+direction*Duration*.018);
  if(Math.Abs(time-before)<1e-8)edgePan.Stop();
 }
 void UpdateDrag(double t){
   if(drag==6){
    t=Limit(t,cut.left,cut.right);
    selection=new Interval(Math.Min(anchor,t),Math.Max(anchor,t));Jump(t);return;
   }
   double a=oldStart,b=oldEnd;
   int type=(drag-1)%3;
   if(drag<4){
    var initial=undo.Peek().cues;
    double delta=t-anchor;
    if(type==2){
     for(int i=Low;i<=High;i++)delta=Limit(delta,-initial[i].start,movie.duration-initial[i].end);
     for(int i=Low;i<=High;i++){
      cut.cues[i].start=initial[i].start+delta;
      cut.cues[i].end=initial[i].end+delta;
     }
    }else if(High>Low){
     ResizeGroup(undo.Peek(),Longest(undo.Peek())+(type==0?-delta:delta),type==0);
    }else{
     if(type==0)cut.cues[selected].start=Limit(oldStart+delta,0,oldEnd-MinLen);
     else cut.cues[selected].end=Limit(oldEnd+delta,oldStart+MinLen,movie.duration);
    }
    a=cut.cues[dragRow].start;b=cut.cues[dragRow].end;
   }else{
   if(type==0)a=Limit(t,0,b-MinLen);
   if(type==1)b=Limit(t,a+MinLen,movie.duration);
    double left=cut.left,right=cut.right;
    cut.left=a;cut.right=b;
    if(cut.Length<MinLen){cut.left=left;cut.right=right;return;}
   }
   // Follow the grabbed instant, including the group's actual clamped displacement.
   double target=drag==3?a+(anchor-oldStart):type==1?Math.Max(a,b-.04):a;
   if(drag==3&&zoom>1){
    if(target<origin)Pan(target);
    else if(target>origin+Duration)Pan(target-Duration);
   }
   if(target!=time)Jump(target);else Invalidate();
 }
 protected override void OnMouseUp(MouseEventArgs e){
  if(busy||e.Button!=MouseButtons.Left)return;
  if(manipulation!=null){
   OnMouseMove(e);
   FocusCue(manipulation.index,preview);EndManipulation();Capture=false;Invalidate();return;
  }
  if(splitting){splitting=false;Capture=false;RefreshUi();return;}
  edgePan.Stop();
  if(drag==6&&!moved)Jump(When(e.X));
  if(drag>0&&moved&&dragX!=e.X)UpdateDrag(When(e.X));
  if(drag>0&&drag<4&&moved)Follow();
  if(drag>0&&drag<4&&!moved){
   if(extendDrag)SelectRow(dragRow,true);
   else FocusCue(dragRow,cut.cues[dragRow].art);
  }
  if(draft!=null&&text==null){
   OnMouseMove(e);var r=draft.Bounds;
   if(mode==CropMode){
    draft=null;
    if(r.Width>=4&&r.Height>=4){SaveState();cut.crop=r;Choose(0);}
   }else if(mode==StickerMode||mode<=1||mode==2&&draft.points.Count>1||r.Width>1&&r.Height>1)Add();else draft=null;
  }
  drag=-1;Capture=false;RefreshUi();
 }
 protected override void OnMouseWheel(MouseEventArgs e){
  if(busy||splitting||drag>=0||draft!=null)return;
  if((ModifierKeys&Keys.Control)!=0)ZoomTo(zoom*(e.Delta>0?2:.5),e.Y>Y?When(e.X):time);
  else if((ModifierKeys&Keys.Shift)!=0)Pan(origin-e.Delta*Duration/1200);
  else{firstRow-=Math.Sign(e.Delta)*Math.Max(1,Math.Abs(e.Delta)/120);RefreshUi();}
 }
 protected override void OnMouseCaptureChanged(EventArgs e){
  base.OnMouseCaptureChanged(e);
  if(!Capture){edgePan.Stop();splitting=false;drag=-1;if(manipulation!=null){EndManipulation();Invalidate();}}
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
  if(HandleDoubleD(msg,ref key,selected>=0&&!busy&&text==null&&draft==null&&drag<0&&!splitting&&manipulation==null))return true;
  if(busy)return true;
  if(key==Keys.Escape){
   selection=default(Interval);
   if(mode==CropMode)Choose(0);
   EndManipulation();
   if(text!=null){text.Dispose();text=null;}
   draft=null;drag=-1;splitting=false;Capture=false;Stop();SelectRow(-1,false);return true;
  }
  if(key==(Keys.Control|Keys.O)&&drag<0&&!splitting&&manipulation==null&&(draft==null||text!=null)){
   open.PerformClick();return true;
  }
  if(text!=null){
   if(key==Keys.Enter){CommitText();return true;}
   return base.ProcessCmdKey(ref msg,key);
  }
  if(drag>=0||draft!=null||splitting||manipulation!=null)return true;
  if(key==(Keys.Control|Keys.A)&&cut.cues.Count>0){rangeAnchor=0;SelectRow(cut.cues.Count-1,true);return true;}
  if(key==Keys.Space){Toggle();return true;}
  if(key==Keys.Left||key==Keys.Right){Jump(time+(key==Keys.Left?-.1:.1));return true;}
  if(key==Keys.Delete){Remove();return true;}
  if(key==(Keys.Control|Keys.Z)){History(undo,redo);return true;}
  if(key==(Keys.Control|Keys.Y)){History(redo,undo);return true;}
  if(key==(Keys.Control|Keys.C)){Stop();Export(true);return true;}
  if(key==(Keys.Control|Keys.S)){Stop();Export();return true;}
  if(key==Keys.S){modes[StickerMode].PerformClick();return true;}
  if(key>=Keys.D1&&key<=Keys.D9){Choose(key-Keys.D1);return true;}
  return base.ProcessCmdKey(ref msg,key);
 }
 async void Export(bool copyOnly=false){
  if(busy||draft!=null||manipulation!=null||drag>=0||splitting)return;
  busy=true;status=copyOnly?"Preparing edited MP4 for the clipboard…":"Exporting MP4…   Your original file stays unchanged.";
  foreach(Control c in Controls)if(!(c is Panel))c.Enabled=false;Invalidate();
  try{
   string path=await Task.Run(()=>movie.Export(cut,copyOnly?Movie.ClipboardFolder:folder,true,copyOnly));
   if(copyOnly){
    try{Cptr.WriteClipboard(null,path);}
    catch{try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}throw;}
    status="Edited MP4 copied to clipboard";
    Movie.PruneClipboardVideos(path);
   }else{
    dirty=false;status="Saved   ·   "+Path.GetFileName(path);saved(path);
   }
  }catch(Exception ex){
   status=copyOnly?"Could not copy video":"Export failed";
   MessageBox.Show(this,ex.Message,status);
  }
  finally{busy=false;foreach(Control c in Controls)c.Enabled=true;ZoomTo(zoom,time);RefreshUi();}
 }
 protected override void OnFormClosing(FormClosingEventArgs e){
  if(e.CloseReason==CloseReason.UserClosing&&(busy||((dirty||text!=null)&&MessageBox.Show(this,"Close without exporting your latest edits?","cptr",MessageBoxButtons.YesNo)!=DialogResult.Yes))){e.Cancel=true;return;}
  closing=true;Stop();edgePan.Dispose();seek.Dispose();stickers.Dispose();if(frame!=null){frame.Dispose();frame=null;}base.OnFormClosing(e);
 }
}

sealed class TimelineScroll:Control {
 readonly bool vertical;
 readonly Timer repeat=new Timer();
 int value,maximum,page=1,grab=-1,step;
 public int SmallChange=1;
 public event ScrollEventHandler Scroll;
 public int Value{get{return value;}set{int next=Math.Max(0,Math.Min(Limit,value));if(next!=this.value){this.value=next;Invalidate();}}}
 public int Maximum{get{return maximum;}set{maximum=value;Value=this.value;Invalidate();}}
 public int LargeChange{get{return page;}set{page=Math.Max(1,value);Value=this.value;Invalidate();}}
 int Limit{get{return Math.Max(0,maximum+1-page);}}
 int Length{get{return vertical?Height:Width;}}
 int Arrow{get{return Math.Min(Length/3,vertical?Width:Height);}}
 int Rail{get{return Length-2*Arrow;}}
 int Thumb{get{return Math.Min(Rail,Math.Max(Arrow,(int)((long)Rail*page/(maximum+1))));}}
 int Start{get{return Arrow+(int)((long)(Rail-Thumb)*value/Math.Max(1,Limit));}}
 public TimelineScroll(bool y){
  vertical=y;DoubleBuffered=true;ResizeRedraw=true;AccessibleRole=AccessibleRole.ScrollBar;
  repeat.Tick+=(s,e)=>{repeat.Interval=60;Step();};
 }
 int Axis(Point p){return vertical?p.Y:p.X;}
 void Change(int n){
  Value=n;
  if(Scroll!=null)Scroll(this,new ScrollEventArgs(ScrollEventType.ThumbTrack,value));
 }
 void Step(){
  int p=Axis(PointToClient(Cursor.Position));
  if(step==-page&&p>=Start||step==page&&p<Start+Thumb)return;
  Change(value+step);
 }
 protected override void OnMouseDown(MouseEventArgs e){
  if(e.Button!=MouseButtons.Left)return;
  int p=Axis(e.Location);Capture=true;
  if(p>=Start&&p<Start+Thumb){grab=p-Start;return;}
  step=p<Arrow?-SmallChange:p>=Length-Arrow?SmallChange:p<Start?-page:page;
  Change(value+step);repeat.Interval=400;repeat.Start();
 }
 protected override void OnMouseMove(MouseEventArgs e){
  if(grab>=0&&Capture)Change((int)Math.Round((Axis(e.Location)-Arrow-grab)*(double)Limit/Math.Max(1,Rail-Thumb)));
 }
 protected override void OnMouseCaptureChanged(EventArgs e){
  if(!Capture&&!IsDisposed&&!Disposing){repeat.Stop();grab=-1;}base.OnMouseCaptureChanged(e);
 }
 protected override void Dispose(bool disposing){if(disposing)repeat.Dispose();base.Dispose(disposing);}
 Rectangle Area(int p,int len){return vertical?new Rectangle(0,p,Width,len):new Rectangle(p,0,len,Height);}
 protected override void OnPaint(PaintEventArgs e){
  var t=Theme.Current;var g=e.Graphics;g.Clear(t.Canvas);
  if(Arrow<4)return;
  Color fg=Enabled?t.Text:Theme.Mix(t.Muted,t.Canvas,40);
  for(int i=0;i<3;i++){
   Rectangle r=i==2?Area(Start,Thumb):Area(i==0?0:Length-Arrow,Arrow);
   Color fill=Theme.Mix(t.Button,t.Text,!Enabled?3:i==2?18:8);
   if(t.XP)Theme.Luna(g,r,fill,false,false);
   else{using(var brush=new SolidBrush(fill))g.FillRectangle(brush,r);t.Edge(g,r);}
   int x=r.Left+r.Width/2,y=r.Top+r.Height/2,d=Math.Max(2,Arrow/5);
   using(var pen=new Pen(fg,Math.Max(1,Arrow/12f))){
    if(i==2){
     for(int k=-2;k<=2;k+=2)if(vertical)g.DrawLine(pen,x-d,y+k,x+d,y+k);else g.DrawLine(pen,x+k,y-d,x+k,y+d);
    }else{
     int a=i==0?-d/2:d/2;
     g.DrawLines(pen,vertical?new[]{new Point(x-d,y-a),new Point(x,y+a),new Point(x+d,y-a)}:new[]{new Point(x-a,y-d),new Point(x+a,y),new Point(x-a,y+d)});
    }
   }
  }
 }
}
