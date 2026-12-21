using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Single-color 20-unit paths. Draw at the control's actual resolution.
static class Icons {
 static void Line(Graphics g,Pen p,params int[] xy){
  var pts=new Point[xy.Length/2];
  for(int i=0;i<pts.Length;i++)pts[i]=new Point(xy[i*2],xy[i*2+1]);
  g.DrawLines(p,pts);
 }
 public static void Draw(Graphics g,string key,Color color,int x,int y,int size){
  var state=g.Save();
  g.TranslateTransform(x,y);g.ScaleTransform(size/20f,size/20f);g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var p=new Pen(color,1.85f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
  using(var b=new SolidBrush(color)){
   switch(key){
    case "Close":Line(g,p,4,4,16,16);Line(g,p,4,16,16,4);break;
    case "Maximize":g.DrawRectangle(p,3,3,14,14);Line(g,p,3,5,17,5);break;
    case "Restore":g.DrawRectangle(p,3,7,10,10);Line(g,p,7,6,7,3,17,3,17,13,14,13);break;
    case "Minimize":p.Width=3;Line(g,p,3,15,16,15);break;
    case "Always on top":Line(g,p,5,3,15,3,13,5,13,10,16,13,4,13,7,10,7,5,5,3);Line(g,p,10,13,10,18);break;
    case "Settings":
     g.DrawEllipse(p,4,4,12,12);g.DrawEllipse(p,8,8,4,4);
     for(int i=0;i<8;i++){double a=i*Math.PI/4;g.DrawLine(p,10+(float)Math.Cos(a)*6,10+(float)Math.Sin(a)*6,10+(float)Math.Cos(a)*8,10+(float)Math.Sin(a)*8);}break;
    case "Import…":Line(g,p,10,3,10,17);Line(g,p,3,10,17,10);break;
    case "Stickers":g.DrawEllipse(p,2,2,16,16);g.FillEllipse(b,6,6,2.5f,3);g.FillEllipse(b,11.5f,6,2.5f,3);g.DrawArc(p,6,7,8,7,20,140);break;
    case "Pen":case "Edit last screenshot":
     Line(g,p,2,18,3,13,14,2,18,6,7,17,2,18);Line(g,p,11,5,15,9);break;
    case "Highlight":
     Line(g,p,4,11,13,2,18,7,9,16,4,11);Line(g,p,5,12,2,16,6,16,7,14);Line(g,p,2,18,17,18);break;
    case "Arrow":Line(g,p,3,17,17,3,7,3);Line(g,p,17,3,17,13);break;
    case "Box":g.DrawRectangle(p,2,4,16,12);break;
    case "Oval":g.DrawEllipse(p,2,3,16,14);break;
    case "Text":Line(g,p,3,6,3,3,17,3,17,6);Line(g,p,10,4,10,17);Line(g,p,7,17,13,17);break;
    case "Blur":g.DrawBezier(p,10,2,-12,24,32,24,10,2);g.DrawArc(p,7,9,6,6,90,80);break;
    case "Pixelate":
     for(int i=0;i<9;i++)if(i!=2&&i!=4&&i!=6)g.FillRectangle(b,2+i%3*6,2+i/3*6,4,4);break;
    case "Crop":Line(g,p,5,2,5,15,18,15);Line(g,p,2,5,15,5,15,18);break;
    case "Color…":
     g.DrawBezier(p,10,18,-2,18,0,2,10,2);g.DrawBezier(p,10,2,19,2,21,13,14,12);
     g.DrawBezier(p,14,12,9,11,15,18,10,18);
     g.FillEllipse(b,5,8,3,3);g.FillEllipse(b,9,5,3,3);g.FillEllipse(b,13,7,3,3);break;
    case "Width":Line(g,p,3,4,17,4);p.Width=3;Line(g,p,3,10,17,10);p.Width=4;Line(g,p,3,16,17,16);break;
    case "Undo":case "Redo":
     if(key=="Redo"){g.TranslateTransform(20,0);g.ScaleTransform(-1,1);}
     Line(g,p,7,3,2,8,7,13);g.DrawBezier(p,3,8,14,7,17,9,17,16);break;
    case "Copy":g.DrawRectangle(p,7,7,10,11);Line(g,p,4,13,2,13,2,2,12,2,12,4);break;
    case "Delete":Line(g,p,2,5,18,5);Line(g,p,7,4,7,2,13,2,13,4);Line(g,p,4,5,5,18,15,18,16,5);Line(g,p,8,9,8,14);Line(g,p,12,9,12,14);break;
    case "Cancel":Line(g,p,4,4,16,16);Line(g,p,4,16,16,4);break;
    case "Done":Line(g,p,2,10,8,16,18,4);break;
    case "Play":g.FillPolygon(b,new[]{new Point(4,2),new Point(18,10),new Point(4,18)});break;
    case "Pause":g.FillRectangle(b,4,3,4,14);g.FillRectangle(b,12,3,4,14);break;
    case "Cut selection":g.DrawEllipse(p,2,2,6,6);g.DrawEllipse(p,2,12,6,6);Line(g,p,7,7,18,16);Line(g,p,7,13,18,4);break;
    case "Set in":case "Set out":case "Trim start":case "Trim end":
     if(key=="Set out"||key=="Trim end"){g.TranslateTransform(20,0);g.ScaleTransform(-1,1);}
     Line(g,p,8,2,4,2,4,18,8,18);Line(g,p,12,6,8,10,12,14);Line(g,p,9,10,18,10);break;
    case "Reset crop":case "Reset trim":case "Restore defaults":g.DrawArc(p,3,3,14,14,222,303);Line(g,p,3,2,3,7,8,7);break;
    case "Match longest":g.DrawRectangle(p,2,4,16,4);g.DrawRectangle(p,2,12,16,4);break;
    case "Export MP4":Line(g,p,2,12,2,17,18,17,18,12);Line(g,p,10,13,10,2,5,7);Line(g,p,10,2,15,7);break;
    case "+":case "−":g.DrawEllipse(p,2,2,12,12);Line(g,p,13,13,18,18);Line(g,p,5,8,11,8);if(key=="+")Line(g,p,8,5,8,11);break;
    case "Fit":Line(g,p,2,4,2,16);Line(g,p,18,4,18,16);Line(g,p,8,7,5,10,8,13);Line(g,p,12,7,15,10,12,13);break;
    case "Open…":case "Browse…":case "Open captures":Line(g,p,2,16,2,4,8,4,10,6,17,6,17,9);Line(g,p,2,16,5,9,18,9,16,16,2,16);break;
    case "Save":Line(g,p,2,2,14,2,18,6,18,18,2,18,2,2);g.DrawRectangle(p,6,2,7,5);g.DrawRectangle(p,6,11,8,7);break;
    case "Stop":case "Stop recording":g.FillRectangle(b,3,3,14,14);break;
    case "Saving…":g.DrawArc(p,3,3,14,14,0,265);break;
    case "Show capture bar":g.DrawRectangle(p,1,5,18,10);for(int i=4;i<17;i+=5)g.FillRectangle(b,i,9,2,2);break;
    case "Capture region":case "Record region":case "Capture display":case "Record display":
     if(key.EndsWith("region"))p.DashStyle=DashStyle.Dash;
     g.DrawRectangle(p,2,3,16,14);if(key.StartsWith("Record"))g.FillEllipse(b,7,7,6,6);break;
    case "Capture":Line(g,p,2,6,6,6,8,3,12,3,14,6,18,6,18,17,2,17,2,6);g.DrawEllipse(p,7,8,6,6);break;
    case "Record":g.FillEllipse(b,3,3,14,14);break;
    case "Open video…":case "Edit last recording":
     g.DrawRectangle(p,2,3,16,14);Line(g,p,8,7,13,10,8,13,8,7);if(key.StartsWith("Edit"))Line(g,p,2,6,5,6,5,14,2,14);break;
    case "Settings…":for(int i=0;i<3;i++){int cy=4+i*6,cx=i==1?13:7;Line(g,p,2,cy,cx-2,cy);Line(g,p,cx+2,cy,18,cy);g.DrawEllipse(p,cx-2,cy-2,4,4);}break;
    case "Quit cptr":g.DrawArc(p,3,4,14,14,-55,290);Line(g,p,10,1,10,9);break;
   }
  }
  g.Restore(state);
 }
 public static void Paint(object sender,PaintEventArgs e){
  var b=(Button)sender;var g=e.Graphics;var t=Theme.Current;
  var r=b.ClientRectangle;if(r.Width<6||r.Height<6)return;
  bool hot=b.Enabled&&r.Contains(b.PointToClient(Cursor.Position)),down=hot&&b.Capture;
  bool chip=b.Text=="";
  bool picker=b.Text=="Color…";
  Color bg=picker?t.Button:b.BackColor,fg=picker?t.Text:b.ForeColor;
  if(chip)fg=(bg.R*299+bg.G*587+bg.B*114>145000)?Color.Black:Color.White;
  if(!b.Enabled)fg=Theme.Mix(fg,bg,42);
  if(t.XP&&!chip){
   g.Clear(b.Parent.BackColor);bool selected=t.DarkXP&&bg==t.Accent&&b.Text!="Export MP4"&&!b.Text.StartsWith("Done")&&b.Text!="Save";
   Theme.Luna(g,r,selected?t.Canvas:bg==t.Button?Color.Empty:bg,hot||selected,down||selected);
  }else{
   g.Clear(hot&&!chip&&!picker?(down?b.FlatAppearance.MouseDownBackColor:b.FlatAppearance.MouseOverBackColor):bg);
   t.Edge(g,r,down||bg==t.Accent);
  }
  string label=picker?"Color":b.Text.Replace("↵","").Replace("▾","").Trim();
  string key=picker||chip?"Color…":label.EndsWith(" px")?"Width":b.Text.Contains("▾")?"Text":label;
  if(label=="+"||label=="−")label="";
  var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
  int size=Math.Min(r.Height/2,b.Font.Height+1),gap=label.Length==0?0:Math.Max(3,size/4);
  int arrow=picker||b.Text.Contains("▾")?size:0;
  int measured=TextRenderer.MeasureText(g,label,b.Font,new Size(4096,r.Height),flags & ~TextFormatFlags.EndEllipsis).Width+1;
  if(label.Length==0)measured=0;
  if(measured+size+gap+arrow+6>r.Width){
   if(arrow>0)arrow=Math.Max(10,size*2/3);
   gap=Math.Min(3,gap);
   size=Math.Max(10,Math.Min(size,r.Width-measured-gap-arrow-6));
  }
  int w=Math.Min(measured,r.Width-size-gap-arrow-4);
  int x=(r.Width-w-size-gap-arrow)/2+(down?1:0),y=r.Height/2+(down?1:0);
  Draw(g,key,fg,x,y-size/2,size);
  if(w>0)TextRenderer.DrawText(g,label,b.Font,new Rectangle(x+size+gap,down?1:0,w,r.Height),fg,flags);
  if(arrow>0){
   int cx=r.Width-x-arrow/2,d=Math.Max(3,arrow/5);
   using(var pen=new Pen(fg,1.6f))Line(g,pen,cx-d,y-1,cx,y+d-1,cx+d,y-1);
  }
  if(picker)using(var pen=new Pen(b.BackColor,3))g.DrawLine(pen,4,r.Height-4,r.Width-5,r.Height-4);
  if(b.Focused&& !hot)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(r,-4,-4),fg,bg);
 }
}
