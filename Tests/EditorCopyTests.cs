using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

// Compile separately with Source/*.cs so only the system clipboard write is intercepted.
static class Clipboard {
 public static DataObject last;
 public static void SetDataObject(DataObject data,bool persist,int retries,int delay){last=data;}
}
class EditorCopyTests {
 const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static object Get(Form f,string name){return f.GetType().GetField(name,Flags).GetValue(f);}
 static object Call(Form f,string name,params object[] args){return f.GetType().GetMethod(name,Flags).Invoke(f,args);}
 static void Copy(Form f){
  Clipboard.last=null;
  Check((bool)Call(f,"ProcessCmdKey",new Message(),Keys.Control|Keys.C),"shortcut");
 }
 static void Check(bool ok,string what){if(!ok)throw new Exception(what);}
 static Stroke MarkAt(Mark kind,int x,int y,int right,int bottom){
  var stroke=new Stroke{tool=kind,color=Color.Red,width=12};
  stroke.points.Add(new Point(x,y));stroke.points.Add(new Point(right,bottom));return stroke;
 }
 static Color Sample(Movie m,double at){
  using(var p=m.Preview(at,false))
  using(var frame=Movie.Read(p,new byte[m.pw*m.ph*4],m.pw,m.ph).GetAwaiter().GetResult()){p.WaitForExit();return frame.GetPixel(50,50);}
 }
 [STAThread] static void Main(string[] args){
  var path=args[0];string folder=Path.Combine(Path.GetDirectoryName(path),"captures");
  Directory.CreateDirectory(folder);
  Check(Movie.ClipboardFolder==Path.Combine(Path.GetDirectoryName(path),"cptr-clipboard"),"Run via EditorCopyTests.ps1 to isolate temporary files");
  Check(Movie.HasAudio(path),"audio fixture");
  foreach(bool mic in new[]{false,true}){
   string sample=Path.Combine(folder,mic?"narrated.mp4":"silent.mp4");
   // Keep the actual input options so FFmpeg catches flags invalid before -i.
   string audio=AudioInput.Arguments("@device_test").Replace("-f dshow -audio_buffer_size 30 -i \"audio=@device_test\"",
    "-f lavfi -i sine=frequency=700:sample_rate=48000");
   Check(audio.Contains("sine=")&&!audio.Contains("dshow"),"use synthetic audio only");
   string inputs="-re -f lavfi -i testsrc2=s=320x180:r=30"+Cptr.Options("libx264");
   var recorder=new CaptureSession(Movie.Tool("ffmpeg"),sample,inputs,mic?"-re "+audio:null);
   var finished=recorder.Finish();
   System.Threading.Thread.Sleep(1300);
   recorder.Stop();
   Check(finished.Wait(8000)&&finished.Result=="","finish recording");
   Check(Movie.HasAudio(sample)==mic&&Movie.Open(sample).duration>=1,"recording audio mode");
   Check(Directory.GetFiles(folder,".cptr-*").Length==0,"track cleanup");
   if(!mic){
    var silentCut=new Cut{right=1};
    silentCut.Exclude(new Interval(.2,.4));silentCut.Exclude(new Interval(.6,.8));
    var silentPath=Movie.Open(sample).Export(silentCut,folder,false);
    Check(!Movie.HasAudio(silentPath)&&Math.Abs(Movie.Open(silentPath).duration-.6)<.06,"silent multiple cuts");
    File.Delete(silentPath);
   }
   File.Delete(sample);
  }
  // Failure on either side must stop the other stream, even without a user Stop.
  foreach(bool missingMic in new[]{false,true}){
   string pathFailed=Path.Combine(folder,"failed.mp4");
   string bad="-f lavfi -i cptr_nonexistent_filter";
   var session=new CaptureSession(Movie.Tool("ffmpeg"),pathFailed,
    missingMic?"-re -f lavfi -i color=s=320x180:r=30 -t 6"+Cptr.Options("libx264"):bad+" ",
    missingMic?bad:"-re -f lavfi -i sine=frequency=700 -t 6");
   var finished=session.Finish();
   Check(finished.Wait(5000)&&finished.Result!="","peer stops on input failure");
   Check(Directory.GetFiles(folder,".cptr-*").Length==0,"cleanup after failure");
   File.Delete(pathFailed);
  }
  var png=Path.Combine(folder,"original.png");
  using(var img=new Bitmap(320,180))img.Save(png,System.Drawing.Imaging.ImageFormat.Png);
  var original=File.ReadAllBytes(png);
  int saved=0;
  using(var f=new Markup(png,(p,b)=>saved++)){
   var doc=(CanvasHistory)Get(f,"doc");
   doc.Add(MarkAt(Mark.Crop,10,10,109,89));
   doc.Add(MarkAt(Mark.Pen,10,30,70,30));
   Copy(f);
   var image=(Bitmap)Clipboard.last.GetImage();
   Check(image.Size==new Size(100,80)&&image.GetPixel(25,30).R>240,"cropped pixels");
   Check(!f.IsDisposed&&doc.CanUndo,"editor and undo");
   doc.Undo();Copy(f);
   Check(((Bitmap)Clipboard.last.GetImage()).GetPixel(25,30).R==0&&doc.CanRedo,"current edit");
   Clipboard.last=null;
   typeof(Button).GetMethod("OnClick",Flags).Invoke(Get(f,"copy"),new object[]{EventArgs.Empty});
   Check(Clipboard.last!=null&&Clipboard.last.ContainsImage(),"copy button");
   Call(f,"SelectMode",Mark.Text);Call(f,"BeginStroke",new Point(20,30));
   Clipboard.last=null;
   Call(f,"ProcessCmdKey",new Message(),Keys.Control|Keys.C);
   Check(Clipboard.last==null&&Get(f,"entry")!=null,"text editing");
  }
  Check(original.SequenceEqual(File.ReadAllBytes(png)),"original image");
  var bytes=File.ReadAllBytes(path);
  var source=Movie.Open(path);
  var edits=new Cut{left=.25,right=2.75,crop=new Rectangle(30,20,180,100)};
  edits.cues.Add(new Cue{start=2,end=2.5,art=MarkAt(Mark.Pen,32,70,140,70)});
  edits.Exclude(new Interval(1.25,2));edits.Exclude(new Interval(1,1.5));
  Check(edits.Length==1.5&&edits.Next(1.2)==2,"overlapping removals");
  var revised=edits.Clone();revised.Exclude(new Interval(.5,.75));
  Check(revised.Length==1.25&&edits.Length==1.5,"independent cut history");
  var rendered=source.Export(edits,folder,false);
  var joined=Movie.Open(rendered);
  Check(joined.w==180&&joined.h==100&&Math.Abs(joined.duration-1.5)<.08&&Movie.HasAudio(rendered),"cropped cut with narration");
  Check(Sample(joined,.4).R<30&&Sample(joined,.9).R>200&&Sample(joined,1.4).R<30,"mark follows splice and crop");
  File.Move(rendered,Path.Combine(Path.GetDirectoryName(path),"splice.mp4"));
  using(var f=new VideoEditor(Movie.Open(path),folder,p=>saved++)){
   var cut=(Cut)Get(f,"cut");cut.left=.5;cut.right=2.5;
   cut.cues.Add(new Cue{start=1,end=2,art=MarkAt(Mark.Pen,20,50,120,50)});
   Call(f,"SaveState");Copy(f);
   var timeout=DateTime.UtcNow.AddSeconds(25);
   while((bool)Get(f,"busy")&&DateTime.UtcNow<timeout){Application.DoEvents();System.Threading.Thread.Sleep(20);}
   Check(Clipboard.last!=null&&Clipboard.last.ContainsFileDropList(),"video clipboard");
   Check((bool)Get(f,"dirty")&&!f.IsDisposed,"unsaved clip remains open");
  }
  var output=Clipboard.last.GetFileDropList()[0];
  Check(Path.GetDirectoryName(output)==Movie.ClipboardFolder,"temporary location");
  var movie=Movie.Open(output);
  Check(Math.Abs(movie.duration-2)<.1,"trimmed duration");
  Check(Sample(movie,.2).R<30&&Sample(movie,1).R>200&&Sample(movie,1.8).R<30,"timed mark");
  Check(bytes.SequenceEqual(File.ReadAllBytes(path))&&Directory.GetFiles(folder).Length==1&&saved==0,"no saved copy");
  Console.WriteLine("Editor copy, crop, undo, text focus, trim, timing and originals passed.");
 }
}
