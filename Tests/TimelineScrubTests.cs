using System;
using System.Reflection;
using System.Windows.Forms;
class TimelineScrubTests{
 // The hidden test form captures the real desktop pointer during synthetic drags.
 // Keep physical mouse events from overwriting the coordinates supplied by Sweep.
 sealed class IgnorePhysicalMoves:IMessageFilter {
  public bool PreFilterMessage(ref Message m){return m.HWnd==f.Handle&&m.Msg==0x200;}
 }
 static VideoEditor f;
 static Type t=typeof(VideoEditor);
 static BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
 static object Call(string name,params object[] args){return t.GetMethod(name,flags).Invoke(f,args);}
 static object Get(string name){return t.GetField(name,flags).GetValue(f);}
 static int Prop(string name){return (int)t.GetProperty(name,flags).GetValue(f,null);}
 static int count; static void Check(bool ok){Console.WriteLine(++count+" "+Prop("Low")+" "+Prop("High")+" "+Get("firstRow"));if(!ok)throw new Exception("failed");}
 static int At(double sec){return (int)Call("At",sec);}
 static MouseEventArgs Mouse(int row,int x){return new MouseEventArgs(MouseButtons.Left,1,x,Prop("Y")+(int)Call("U",110+26*(row-1-(int)Get("firstRow"))),0);}
 static void Click(int row,int x,bool shift){
  Call("PointerDown",Mouse(row,x),shift);Call("OnMouseUp",Mouse(row,x));
 }
 static void Sweep(double from,double to,int channel){
  var sw=System.Diagnostics.Stopwatch.StartNew();int matches=0;
  while(sw.ElapsedMilliseconds<700){
   double target=from+(to-from)*sw.ElapsedMilliseconds/700.0;
   Call("OnMouseMove",Mouse(2,At(target)));
   Application.DoEvents();
   if(Math.Abs((double)Get("time")-target)>.04)throw new Exception("Playhead snapped away from grab: "+Get("time")+" expected "+target+" drag "+Get("drag"));
   var b=(System.Drawing.Bitmap)Get("frame");
   if(b!=null){
    var c=b.GetPixel(10,10);
    if(channel==0?c.R>180:channel==1?c.G>90:c.B>180)matches++;
   }
   System.Threading.Thread.Sleep(8);
  }
  if(matches<3)throw new Exception("No live frames while dragging "+from);
  Console.WriteLine("Preview matched during drag "+from+" - "+to);
 }
 [STAThread] static void Main(string[] args){
  using(f=new VideoEditor(Movie.Open(args[0]),"work",p=>{})){
   Application.AddMessageFilter(new IgnorePhysicalMoves());
   var cut=(Cut)Get("cut");
   for(int i=0;i<3;i++)cut.cues.Add(new Cue{start=3+i*.5,end=5+i*.5,art=new Stroke{tool=Mark.Box}});
   Click(1,30,false);Click(3,30,true);
   Call("PointerDown",Mouse(2,At(4.5)),true);
   Sweep(5,6,1);Sweep(7.4,8.1,2);Sweep(2.7,1.8,0);
   Call("OnMouseMove",Mouse(2,At(0)));Check(Math.Abs((double)Get("time")-1.5)<.03);
   Call("OnMouseMove",Mouse(2,At(10)));Check(Math.Abs((double)Get("time")-8.5)<.03);
   Call("OnMouseUp",Mouse(2,At(5.5)));
   for(int i=0;i<100;i++){Application.DoEvents();System.Threading.Thread.Sleep(10);}
   Check(((System.Drawing.Bitmap)Get("frame")).GetPixel(10,10).G>90);
   Check(Prop("Low")==0&&Prop("High")==2&&Math.Abs(cut.cues[0].start-4)<.03);
   Call("ZoomTo",4.0,5.0);
   Call("PointerDown",Mouse(2,At(5.5)),false);
   Call("OnMouseMove",Mouse(2,Prop("X")+Prop("Span")));
   double before=(double)Get("origin");Call("PanDrag");Check((double)Get("origin")>before);
   Call("OnMouseMove",Mouse(2,Prop("X")));Call("PanDrag");Check((double)Get("origin")<before+.001);
   Call("OnMouseUp",Mouse(2,Prop("X")));
   Call("Stop");
   Console.WriteLine("Group seek and pan passed");
  }
 }
}
