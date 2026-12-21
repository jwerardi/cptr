using System;
using System.Drawing;
using System.Linq;

static class StickerTests {
 static void Check(bool ok){if(!ok)throw new Exception("Sticker test failed");}
 public static void Run(){
  string[] pack=StickerLibrary.Pack();
  Check(pack.Length==30&&pack[20].Contains("COOL")&&pack[21].Contains("SWAG"));
  foreach(string name in pack)using(var b=StickerLibrary.Load(name,96)){
   Check(b.GetPixel(0,0).A==0&&Math.Max(b.Width,b.Height)==96);
  }
  var names=StickerLibrary.PackNames();
  Check(names.Length==20&&names[0]=="Mixed"&&StickerLibrary.Reactions("Classic").Length==20);
  var mixed=StickerLibrary.Reactions("Mixed");
  Check(mixed.Length==25&&mixed.Select(n=>n.Split('/')[0]).Distinct().Count()==18);
  foreach(var group in names.Skip(1).Where(n=>n!="Classic")){
   var keys=StickerLibrary.Reactions(group);
   Check(keys.Length==25&&keys.Select(System.IO.Path.GetFileName).SequenceEqual(mixed.Select(System.IO.Path.GetFileName)));
   foreach(var key in keys)using(var image=StickerLibrary.Load(key,48)){
    Check(image.Width==48&&image.Height==48&&image.GetPixel(0,0).A==0&&image.GetPixel(24,24).A==255);
   }
  }
  foreach(var key in mixed)Check(names.Any(n=>StickerLibrary.Reactions(n).Contains(key)&&n!="Mixed"));
  using(var lib=new StickerLibrary()){
   lib.Select(pack.First(n=>n.Contains("-Heart.")));
   var page=new Size(400,200);
   var stroke=new Stroke{tool=Mark.Sticker,page=page,sticker=lib.Current};
   stroke.points.Add(new Point(200,100));
   Check(stroke.Bounds==new Rectangle(175,75,50,50));
   stroke.points.Add(new Point(250,100));
   Check(stroke.Bounds==new Rectangle(150,50,100,100));
   using(var b=new Bitmap(page.Width,page.Height)){
    using(var g=Graphics.FromImage(b))stroke.Draw(g);
    Check(b.GetPixel(200,100).A==255&&b.GetPixel(150,50).A==0);
   }
   var word=StickerLibrary.Place(new Size(400,200),page,Point.Empty,new Point(100,0));
   Check(word==new Rectangle(0,0,200,100));
  }
  Console.WriteLine("Sticker resources, transparency, placement and sizing passed");
 }
}
