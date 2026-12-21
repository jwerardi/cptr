using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;
using System.Linq;

static class ElementTests {
 static void Check(bool value,string name){if(!value)throw new Exception("Element test: "+name);}
 static Stroke Shape(Mark tool,int x,int y,int ex,int ey,Color color){
  var s=new Stroke{tool=tool,width=6,text="Edit",color=color,page=new Size(640,400)};
  s.points.Add(new Point(x,y));s.points.Add(new Point(ex,ey));return s;
 }
 public static void Run(){
  var page=new Size(640,400);
  using(var library=new StickerLibrary()){
   library.Select(StickerLibrary.Pack().First(n=>n.Contains("-Heart.")));
   foreach(Mark tool in Enum.GetValues(typeof(Mark))){
    if(tool==Mark.Crop)continue;
    var s=Shape(tool,160,120,210,155,Color.Red);
    if(tool==Mark.Sticker)s.sticker=library.Current;
    if(tool==Mark.Pen||tool==Mark.Highlight)s.points.Insert(1,new Point(190,95));
    var r=s.Frame;
    var p=new Point(r.Left+r.Width/2,r.Top+r.Height/2);
    if(tool==Mark.Pen||tool==Mark.Highlight)p=s.points[1];
    Check(ElementDrag.Pick(new[]{s},p,3,-1,false)==0,"pick "+tool);
    var direct=new ElementDrag(s,0,p,page,Keys.None,.5f);
    Check(direct.Preview(new Point(p.X+6,p.Y))==s,"ignore click jitter "+tool);
    Check(direct.Preview(new Point(p.X+40,p.Y+12)).Frame.Location==new Point(r.X+40,r.Y+12),"direct drag "+tool);
    var drag=new ElementDrag(s,0,p,page,Keys.Shift);
    var moved=drag.Preview(new Point(p.X+40,p.Y+12));
    if(tool==Mark.Sticker)Check(moved.Frame.Width>r.Width&&moved.angle==0,"center grab grows without jumping");
    else Check(moved.Frame.X==r.X+40&&moved.Frame.Y==r.Y+12&&moved.Frame.Size==r.Size,"translate "+tool);
    var size=new ElementDrag(s,0,new Point(r.Right,r.Bottom),page,Keys.Control);
    var scaled=size.Preview(new Point(r.Right+60,r.Bottom+60));
    Check(scaled.Frame.Width>r.Width&&scaled.Frame.Height>r.Height,"resize "+tool);
    Check(s.Frame==r,"immutable original "+tool);
   }
  }
  using(var sprite=new Bitmap(100,40)){
   using(var canvas=Graphics.FromImage(sprite))canvas.FillRectangle(Brushes.Red,50,0,50,40);
   var s=Shape(Mark.Sticker,160,120,210,120,Color.Red);s.sticker=sprite;
   var twist=new ElementDrag(s,0,new Point(200,120),page,Keys.Shift);
   var rotated=twist.Preview(new Point(160,160));
   Check(rotated.Footprint==new Rectangle(140,70,40,100)&&rotated.Frame==s.Frame,"quarter turn");
   Check(rotated.Hit(new Point(160,159),0)&&!rotated.Hit(new Point(160,80),0),"rotated alpha");
   Check(ElementDrag.Pick(new[]{rotated},new Point(139,69),4,0,true)==0,"rotated corner");
   var both=twist.Preview(new Point(160,40));
   Check(both.Frame==new Rectangle(60,80,200,80)&&Math.Abs(both.angle+Math.PI/2)<.001,"counter-clockwise and double size");
   Check(twist.Preview(new Point(180,120)).Frame.Width==50,"shrink");
   var moved=new ElementDrag(rotated,0,new Point(160,159),page,Keys.None).Preview(new Point(190,189));
   Check(moved.angle==rotated.angle&&moved.Hit(new Point(190,189),0),"move rotated sticker");
   var ctrl=new ElementDrag(rotated,0,new Point(180,170),page,Keys.Control).Preview(new Point(210,200));
   Check(ctrl.angle==rotated.angle&&ctrl.Frame.Width>100,"resize retains rotation");
   Check(s.angle==0&&both.sticker==sprite,"preserve source");
   using(var rendered=new Bitmap(640,400)){
    using(var g=Graphics.FromImage(rendered))rotated.Draw(g);
    Check(rendered.GetPixel(160,159).R==255&&rendered.GetPixel(160,80).A==0,"rotated output");
   }
  }
  string file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".png");
  try{
   using(var source=new Bitmap(640,400)){
    using(var graphics=Graphics.FromImage(source))graphics.Clear(Color.White);
    source.Save(file,ImageFormat.Png);
   }
   using(var doc=new CanvasHistory(file)){
    using(var sprite=new Bitmap(100,40)){
     using(var g=Graphics.FromImage(sprite))g.Clear(Color.Red);
     var sticker=Shape(Mark.Sticker,160,120,210,120,Color.Red);sticker.sticker=sprite;
     doc.Add(sticker);doc.Change(0,sticker.Twist(Math.PI/2,1));
     doc.Undo();Check(doc.image.GetPixel(160,159).G==255,"undo rotation");
     doc.Redo();Check(doc.image.GetPixel(160,159).G==0,"redo rotation");
     doc.Add(Shape(Mark.Crop,150,150,170,165,Color.Empty));
     Check(doc.Items.Count==1&&doc.image.GetPixel(10,9).G==0,"crop rotated tip");
     doc.Undo();doc.Undo();doc.Undo();
    }
    var red=Shape(Mark.Pen,25,60,150,60,Color.Red);
    var blue=Shape(Mark.Pen,80,25,80,125,Color.Blue);
    doc.Add(red);doc.Add(blue);
    Check(ElementDrag.Pick(doc.Items,new Point(80,60),2,-1,false)==1,"front hit");
    Check(ElementDrag.Pick(doc.Items,new Point(80,60),2,-1,false,true)==0,"reach covered mark");
    Check(doc.image.GetPixel(80,60).B==255,"initial stack");
    doc.Change(0,red);
    Check(doc.image.GetPixel(80,60).B==0,"promote");
    doc.Undo();Check(doc.Items.Last()==blue,"undo promotion");doc.Redo();
    doc.Add(Shape(Mark.Crop,20,20,300,175,Color.Empty));
    doc.Change(1,doc.Items[1].Offset(0,36));
    Check(doc.image.GetPixel(60,40).B==255&&doc.image.GetPixel(60,76).B==0,"crop then move");
    doc.Undo();Check(doc.image.GetPixel(60,40).B==0,"undo move");
    doc.Redo();doc.Change(1,null);Check(doc.Items.Count==1,"delete");
    var cut=new Cut();
    cut.cues.Add(new Cue{art=red,start=1,end=3,order=2});
    cut.cues.Add(new Cue{art=blue,start=2,end=5,order=1});
    Check(cut.Ordered.Last().art==red&&cut.cues[0].art==red,"stable video row");
    var copy=cut.Clone();cut.cues[0].art=red.Offset(0,10);
    Check(copy.cues[0].art==red&&copy.cues[0].start==1&&copy.cues[0].end==3,"video history");
   }
  }finally{File.Delete(file);}
  Console.WriteLine("Element picking, scaling, movement, ordering, crop, deletion and history passed");
 }
}
