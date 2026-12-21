using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Published strokes are immutable. New geometry can share the original sticker bitmap.
sealed partial class Stroke {
 Rectangle? placed;
 // Keep the original bitmap and a local rectangle. Positive angles turn clockwise.
 public double angle;
 internal const string StickerHint="Drag to move   ·   Shift-drag to rotate and scale   ·   Ctrl-drag to resize";
 public string StickerStatus{
  get{return Math.Round(angle*180/Math.PI)+"°   ·   "+Frame.Width+" × "+Frame.Height+" px   ·   Shift-drag to rotate and scale";}
 }
 public Rectangle Footprint {
  get{
   var r=Frame;
   if(angle==0)return r;
   double c=Math.Abs(Math.Cos(angle)),s=Math.Abs(Math.Sin(angle));
   double dx=(r.Width*c+r.Height*s-r.Width)/2,dy=(r.Height*c+r.Width*s-r.Height)/2;
   int x=(int)Math.Ceiling(dx-1e-8),y=(int)Math.Ceiling(dy-1e-8);
   r.Inflate(x,y);return r;
  }
 }
 void RotateCanvas(Graphics g,Rectangle r){
  if(angle==0)return;
  float x=r.X+r.Width*.5f,y=r.Y+r.Height*.5f;
  g.TranslateTransform(x,y);g.RotateTransform((float)(angle*180/Math.PI));g.TranslateTransform(-x,-y);
 }
 public PointF LocalPoint(Point p,Rectangle r){
  if(angle==0)return p;
  double x=r.X+r.Width*.5,y=r.Y+r.Height*.5,c=Math.Cos(angle),s=Math.Sin(angle);
  return new PointF((float)(x+(p.X-x)*c+(p.Y-y)*s),(float)(y-(p.X-x)*s+(p.Y-y)*c));
 }
 public Stroke Twist(double radians,double ratio){
  var next=(Stroke)MemberwiseClone();
  var r=Bounds;
  int w=Math.Max(1,(int)Math.Round(r.Width*ratio)),h=Math.Max(1,(int)Math.Round(r.Height*ratio));
  next.placed=new Rectangle(r.X+(r.Width-w)/2,r.Y+(r.Height-h)/2,w,h);
  next.angle=Math.IEEERemainder(angle+radians,2*Math.PI);
  return next;
 }
 public int FontPixels {get{return textSize>0?textSize:14+width*3;}}
 public Rectangle Frame {
  get {
   if(tool==Mark.Text){
    using(var font=new Font(family,FontPixels,FontStyle.Bold,GraphicsUnit.Pixel))
    using(var bmp=new Bitmap(1,1))
    using(var g=Graphics.FromImage(bmp)){
     var size=Size.Ceiling(g.MeasureString(text??"",font,PointF.Empty,StringFormat.GenericTypographic));
     return new Rectangle(points[0],new Size(Math.Max(1,size.Width),Math.Max(1,size.Height)));
    }
   }
   if(tool!=Mark.Pen&&tool!=Mark.Highlight)return Bounds;
   int x=points[0].X,y=points[0].Y,r=x,b=y;
   foreach(var p in points){x=Math.Min(p.X,x);r=Math.Max(p.X,r);y=Math.Min(p.Y,y);b=Math.Max(p.Y,b);}
   return Rectangle.FromLTRB(x,y,r+1,b+1);
  }
 }
 public int PaddingPixels {
  get{return tool==Mark.Highlight?width*3:tool==Mark.Arrow?width*2:
   tool==Mark.Pen||tool==Mark.Box||tool==Mark.Oval?(width+1)/2:0;}
 }
 public bool Hit(Point p,int slop,bool interior=false){
  var box=Frame;
  if(tool==Mark.Sticker){
   var q=LocalPoint(p,box);
   if(q.X<box.Left||q.X>=box.Right||q.Y<box.Top||q.Y>=box.Bottom)return false;
   lock(sticker){
    int u=(int)(((double)q.X-box.X)*sticker.Width/box.Width);
    int v=(int)(((double)q.Y-box.Y)*sticker.Height/box.Height);
    return sticker.GetPixel(u,v).A>20;
   }
  }
  int border=slop+PaddingPixels;
  if(!Rectangle.Inflate(box,border,border).Contains(p))return false;
  if(interior)return box.Contains(p);
  if(tool==Mark.Box)return !Rectangle.Inflate(box,-border,-border).Contains(p);
  if(tool==Mark.Oval){
   double x=p.X-box.X-box.Width*.5,y=p.Y-box.Y-box.Height*.5;
   double a=box.Width*.5,b=box.Height*.5;
   double d=Math.Sqrt(x*x/(a*a)+y*y/(b*b));
   return Math.Abs(d-1)*Math.Min(a,b)<=border;
  }
  if(tool!=Mark.Pen&&tool!=Mark.Highlight&&tool!=Mark.Arrow)return true;
  for(int i=0;i<points.Count;i++){
   Point a=points[Math.Max(0,i-1)],b=points[i];
   double dx=b.X-a.X,dy=b.Y-a.Y,x=p.X-a.X,y=p.Y-a.Y;
   double f=Math.Min(1,Math.Max(0,(x*dx+y*dy)/Math.Max(1,dx*dx+dy*dy)));
   x-=f*dx;y-=f*dy;
   if(x*x+y*y<=border*border)return true;
  }
  return false;
 }
 public Stroke Offset(int x,int y){
  return Transform(new Point(x,y),Point.Empty,1,1);
 }
 public Stroke Transform(Point destination,Point origin,double sx,double sy){
  var next=(Stroke)MemberwiseClone();
  next.points=new List<Point>(points.Count);
  foreach(var p in points)next.points.Add(new Point(destination.X+(int)Math.Round((p.X-origin.X)*sx),destination.Y+(int)Math.Round((p.Y-origin.Y)*sy)));
  if(tool==Mark.Sticker){
   var r=Bounds;
   next.placed=new Rectangle(destination.X+(int)Math.Round((r.X-origin.X)*sx),destination.Y+(int)Math.Round((r.Y-origin.Y)*sy),
    Math.Max(1,(int)Math.Round(r.Width*sx)),Math.Max(1,(int)Math.Round(r.Height*sy)));
  }
  if(tool==Mark.Text)next.textSize=Math.Max(4,Math.Min(4096,(int)Math.Round(FontPixels*sx)));
  if((tool==Mark.Pen||tool==Mark.Highlight)&&Frame.Size==new Size(1,1))
   next.width=Math.Max(1,Math.Min(1024,(int)Math.Round(width*sx)));
  return next;
 }
 public void Selection(Graphics g,float scale,Color accent){
  float unit=1f/scale;
  var r=Frame;
  r.Inflate(PaddingPixels+(int)Math.Ceiling(4*unit),PaddingPixels+(int)Math.Ceiling(4*unit));
  var state=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
  RotateCanvas(g,r);
  using(var outline=new Pen(Color.FromArgb(190,12,18,28),3*unit))
  using(var edge=new Pen(accent,1.6f*unit))
  using(var fill=new SolidBrush(accent)){
   g.DrawRectangle(outline,r);g.DrawRectangle(edge,r);
   foreach(int x in new[]{r.Left,r.Right})foreach(int y in new[]{r.Top,r.Bottom}){
    g.FillEllipse(Brushes.White,x-4.5f*unit,y-4.5f*unit,9*unit,9*unit);
    g.FillEllipse(fill,x-3*unit,y-3*unit,6*unit,6*unit);
    g.DrawEllipse(Pens.Black,x-4.5f*unit,y-4.5f*unit,9*unit,9*unit);
   }
  }
  g.Restore(state);
 }
}

sealed class ElementDrag {
 public readonly Stroke original;
 public readonly int index;
 public readonly Point start;
 public readonly bool resize,twist;
 double? centerBearing;
 readonly int threshold;
 readonly Rectangle box;
 readonly Size page;
 public ElementDrag(Stroke item,int i,Point at,Size size,Keys modifiers,float scale=1){
  original=item;index=i;start=at;box=item.Footprint;page=size;
  resize=(modifiers&Keys.Control)!=0;
  twist=item.tool==Mark.Sticker&&!resize&&(modifiers&Keys.Shift)!=0;
  threshold=twist?(int)Math.Ceiling(2/scale):resize||(modifiers&Keys.Shift)!=0?1:(int)Math.Ceiling(4/scale);
 }
 public Cursor Cursor{get{return twist?Cursors.Cross:resize?Cursors.SizeNWSE:Cursors.SizeAll;}}
 static int Clamp(int delta,int min,int max){
  return Math.Max(Math.Min(0,min),Math.Min(Math.Max(0,max),delta));
 }
 public Stroke Preview(Point at){
  int dx=at.X-start.X,dy=at.Y-start.Y;
  // Pointer-down on a mark owns this gesture until release, regardless of the active tool.
  if(Math.Max(Math.Abs(dx),Math.Abs(dy))<threshold)return original;
  if(twist){
   var r=original.Frame;
   double cx=r.X+r.Width*.5,cy=r.Y+r.Height*.5;
   double x=start.X-cx,y=start.Y-cy,u=at.X-cx,v=at.Y-cy;
   double from=Math.Sqrt(x*x+y*y),to=Math.Sqrt(u*u+v*v);
   double longest=Math.Max(r.Width,r.Height);
   // A center grab has no stable direction. Use the first pull as its heading.
   double bearing=Math.Atan2(v,u);
   if(!centerBearing.HasValue)centerBearing=bearing;
   double initial=from<Math.Max(2,longest*.09)?centerBearing.Value:Math.Atan2(y,x);
   double ratio=1+(to-from)/Math.Max(from,longest*.35);
   double max=Math.Max(1,Math.Min(page.Width/(double)r.Width,page.Height/(double)r.Height));
   ratio=Math.Min(max,Math.Max(Math.Min(1,6/longest),ratio));
   return original.Twist(to<1?0:bearing-initial,ratio);
  }
  if(!resize){
   dx=Clamp(dx,-box.Left,page.Width-box.Right);
   dy=Clamp(dy,-box.Top,page.Height-box.Bottom);
   return original.Offset(dx,dy);
  }
  // Pull away from the opposite corner. A center grab grows right and down.
  int signX=start.X<box.Left+(box.Width-1)/2?-1:1;
  int signY=start.Y<box.Top+(box.Height-1)/2?-1:1;
  int w=Math.Max(1,box.Width-1),h=Math.Max(1,box.Height-1);
  int maxW=Math.Max(w,signX==1?page.Width-box.Left-1:box.Right-1);
  int maxH=Math.Max(h,signY==1?page.Height-box.Top-1:box.Bottom-1);
  var anchor=new Point(signX==1?box.Left:box.Right-1,signY==1?box.Top:box.Bottom-1);
  double sx,sy;
  if(original.tool==Mark.Box||original.tool==Mark.Oval||original.tool==Mark.Pixelate||original.tool==Mark.Blur){
   sx=Math.Min(maxW,Math.Max(1,w+signX*dx))/(double)w;
   sy=Math.Min(maxH,Math.Max(1,h+signY*dy))/(double)h;
  }else{
   int longest=Math.Max(w,h);
   double step=Math.Abs(dx)>=Math.Abs(dy)?dx*signX:dy*signY;
   double ratio=1+step/Math.Max(4,longest);
   sx=sy=Math.Min(Math.Min((double)maxW/w,(double)maxH/h),Math.Max(Math.Min(1,6.0/longest),ratio));
  }
  return original.Transform(anchor,anchor,sx,sy);
 }
 public static int Pick(IList<Stroke> items,Point p,int tolerance,int selected,bool modified,bool behind=false){
  if(behind){
   for(int i=0;i<items.Count;i++)if(items[i]!=null&&items[i].Hit(p,tolerance))return i;
  }
  if(modified&&selected>=0&&selected<items.Count&&items[selected]!=null){
   var s=items[selected];int pad=s.PaddingPixels+2*tolerance;
   var frame=s.Frame;
   if(((RectangleF)Rectangle.Inflate(frame,pad,pad)).Contains(s.LocalPoint(p,frame)))return selected;
  }
  for(int i=items.Count-1;i>=0;i--)if(items[i]!=null&&items[i].Hit(p,tolerance))return i;
  for(int i=items.Count-1;i>=0;i--)if(items[i]!=null&&(items[i].tool==Mark.Box||items[i].tool==Mark.Oval)&&items[i].Hit(p,tolerance,true))return i;
  return -1;
 }
}
