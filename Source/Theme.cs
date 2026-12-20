using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;

sealed class Theme {
 public readonly string Name;
 public readonly Color Canvas,Surface,Button,Text,Muted,Accent,OnAccent,Track,Selected,Trim,Title,TitleText,Field;
 public readonly bool Retro;
 public bool XP{get{return Name=="Windows XP";}}
 public string Face{get{return Retro||XP?"Tahoma":"Segoe UI";}}
 public static readonly Theme[] All={
  new Theme("cptr","0D1118 181E2A 252E3D FFFFFF B0C4DE 6AEFCD 102820 424E81 337CC3 1E8677 181E2A FFFFFF"),
  new Theme("Classic 95","008080 C0C0C0 C0C0C0 101010 262626 000080 FFFFFF 878787 000080 006864 000080 FFFFFF",true),
  new Theme("Midnight 95","0D1320 232C3C 323F54 F2F6FF BCCCE2 94BEFF 071531 485D7C 3863AE 347C85 123C87 FFFFFF",true),
  new Theme("Terminal 95","081410 14241E 21362D DFF9DC B1CFB7 9BF698 0D291B 3D6250 348459 8C7534 165639 ECFFDF",true),
  new Theme("Amethyst 95","181326 2C243F 403654 F8F2FF D5C4E6 E1B9FF 2D143B 605080 8650AE 426E90 61308D FFFFFF",true),
  new Theme("Reel","101011 202023 353539 F6F5F4 C9C8C8 FF913F 261609 394C65 AF561D 876342 242425 FFFFFF"),
  new Theme("Vesper","211722 30212F 483046 FBEFF9 DDC5D8 FFA9BF 3B112A 704563 C3789F 78B9AD 3C2639 FBEFF9"),
  new Theme("Porcelain","E8EEF7 FFFFFF EAF0F9 14233C 435773 2459E7 FFFFFF B8C9EA 2459E7 278575 EAF0F9 14233C"),
  new Theme("Windows XP","C6D8F5 ECE9D8 F9F8F4 142342 334A70 105ACB FFFFFF 809FD6 175AB6 268241 0955DC FFFFFF")
 };
 public static Theme Current=All[0];
 public static Theme Find(string name){return Array.Find(All,x=>x.Name==name)??All[0];}
 public override string ToString(){return Name;}
 static Color Hex(string value){return Color.FromArgb(255,Color.FromArgb(Convert.ToInt32(value,16)));}
 Theme(string name,string colors,bool retro=false){
  string[] c=colors.Split(' ');Name=name;Retro=retro;
  Canvas=Hex(c[0]);Surface=Hex(c[1]);Button=Hex(c[2]);Text=Hex(c[3]);Muted=Hex(c[4]);Accent=Hex(c[5]);OnAccent=Hex(c[6]);
  Track=Hex(c[7]);Selected=Hex(c[8]);Trim=Hex(c[9]);Title=Hex(c[10]);TitleText=Hex(c[11]);
  Field=Text.GetBrightness()<.5?Color.White:Canvas;
 }
 public Color Lane(int index){
  if(Name=="Vesper")return new[]{Color.FromArgb(245,160,192),Color.FromArgb(206,181,255),Color.FromArgb(255,205,163)}[index%3];
  return Selected;
 }
 public static Color Mix(Color a,Color b,int amount){
  return Color.FromArgb((a.R*(100-amount)+b.R*amount)/100,(a.G*(100-amount)+b.G*amount)/100,(a.B*(100-amount)+b.B*amount)/100);
 }
 public void Edge(Graphics g,Rectangle rect,bool inset=false){
  if(!Retro||rect.Width<5||rect.Height<5)return;
  Color hi=Name=="Classic 95"?Color.White:Mix(Button,Color.White,38),lo=Mix(Button,Color.Black,76);
  Color a=inset?lo:hi,b=inset?hi:lo;
  ControlPaint.DrawBorder(g,rect,a,ButtonBorderStyle.Solid);
  using(var p=new Pen(b)){
   g.DrawLine(p,rect.Right-1,rect.Top,rect.Right-1,rect.Bottom-1);
   g.DrawLine(p,rect.Left,rect.Bottom-1,rect.Right-1,rect.Bottom-1);
  }
  rect.Inflate(-1,-1);
  using(var p=new Pen(Mix(Button,Color.Black,38))){
   int x=inset?rect.Left:rect.Right-1,y=inset?rect.Top:rect.Bottom-1;
   g.DrawLine(p,x,rect.Top,x,rect.Bottom-1);g.DrawLine(p,rect.Left,y,rect.Right-1,y);
  }
 }
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int length);
 public void Caption(Form form){
  if(form.FormBorderStyle==FormBorderStyle.None)return;
  int title=ColorTranslator.ToWin32(Title),fg=ColorTranslator.ToWin32(TitleText),dark=Title.GetBrightness()<.5?1:0,corner=Retro?1:0;
  DwmSetWindowAttribute(form.Handle,20,ref dark,4);
  DwmSetWindowAttribute(form.Handle,35,ref title,4);
  DwmSetWindowAttribute(form.Handle,36,ref fg,4);
  DwmSetWindowAttribute(form.Handle,33,ref corner,4);
 }
 public void StyleButton(Button b,bool active=false){
  b.UseVisualStyleBackColor=false;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
  b.BackColor=active?Accent:Button;b.ForeColor=active?OnAccent:Text;
  if(XP&&active&&(b.Text=="Save"||b.Text=="Export MP4"||b.Text.StartsWith("Done")))b.BackColor=Trim;
  b.Paint-=Icons.Paint;b.Paint+=Icons.Paint;
  b.FlatAppearance.MouseOverBackColor=Mix(b.BackColor,b.ForeColor,10);
  b.FlatAppearance.MouseDownBackColor=Mix(b.BackColor,b.ForeColor,18);
 }
 public static void Luna(Graphics g,Rectangle r,Color fill,bool hot,bool down){
  var state=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
  bool plain=fill.IsEmpty;
  Color top=plain?Color.White:Mix(fill,Color.White,25);
  Color bottom=plain?Hex("DAD7C5"):Mix(fill,Color.Black,18);
  int d=Math.Min(9,Math.Min(r.Height,r.Width)-2);
  using(var path=new GraphicsPath()){
   path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d-1,r.Top,d,d,270,90);
   path.AddArc(r.Right-d-1,r.Bottom-d-1,d,d,0,90);path.AddArc(r.Left,r.Bottom-d-1,d,d,90,90);path.CloseFigure();
   using(var brush=new LinearGradientBrush(r,down?bottom:top,down?top:bottom,90f)){
    brush.Blend=new Blend{Factors=new float[]{0,.35f,.6f,1},Positions=new float[]{0,.46f,.52f,1}};
    g.FillPath(brush,path);
   }
   using(var rim=new Pen(hot?Hex("FFB635"):Color.FromArgb(110,Color.White),hot?5:3){Alignment=PenAlignment.Inset})g.DrawPath(rim,path);
   using(var edge=new Pen(plain?Hex("003C74"):Mix(fill,Color.Black,40)))g.DrawPath(edge,path);
  }
  g.Restore(state);
 }
 public void Menu(ContextMenuStrip menu){
  menu.BackColor=Surface;menu.ForeColor=Text;menu.Renderer=new ThemeMenu(this);
  menu.Invalidate();
 }
 sealed class ThemeMenu:ToolStripProfessionalRenderer {
  readonly Theme theme;
  public ThemeMenu(Theme t){theme=t;RoundedEdges=false;}
  protected override void OnRenderImageMargin(ToolStripRenderEventArgs e){
   if(theme.XP)using(var brush=new SolidBrush(theme.Canvas))e.Graphics.FillRectangle(brush,e.AffectedBounds);
  }
  protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(theme.Surface);}
  protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){theme.Edge(e.Graphics,e.ToolStrip.ClientRectangle);}
  protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
   if(e.Item.Selected&&e.Item.Enabled)using(var brush=new SolidBrush(theme.Accent))e.Graphics.FillRectangle(brush,new Rectangle(Point.Empty,e.Item.Size));
  }
  protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
   e.TextColor=!e.Item.Enabled?Mix(theme.Text,theme.Surface,45):e.Item.Selected?theme.OnAccent:theme.Text;
   var menu=e.ToolStrip as ContextMenuStrip;
   if(menu!=null&&menu.ShowImageMargin){
    int size=Math.Min(e.Item.Height-4,e.TextRectangle.Left-7);
    if(size>0)Icons.Draw(e.Graphics,e.Text,e.TextColor,Math.Max(2,(Math.Min(e.TextRectangle.Left,25)-size)/2),(e.Item.Height-size)/2,size);
   }
   TextRenderer.DrawText(e.Graphics,e.Text,e.TextFont,e.TextRectangle,e.TextColor,e.TextFormat);
  }
  protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e){
   using(var pen=new Pen(e.Item.Selected?theme.OnAccent:theme.Accent,2)){
    int y=e.Item.Height/2;e.Graphics.DrawLines(pen,new[]{new Point(6,y),new Point(10,y+4),new Point(16,y-4)});
   }
  }
  protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){
   using(var p=new Pen(Mix(theme.Surface,theme.Text,24)))e.Graphics.DrawLine(p,6,3,e.Item.Width-6,3);
  }
 }
 public static void DrawChoice(object sender,DrawItemEventArgs e){
  if(e.Index<0)return;
  var t=All[e.Index];var g=e.Graphics;var r=e.Bounds;
  using(var brush=new SolidBrush(t.Surface))g.FillRectangle(brush,r);
  int w=Math.Max(10,r.Height/2);
  TextRenderer.DrawText(g,t.Name,e.Font,new Rectangle(r.Left+8,r.Top,r.Width-w*6,r.Height),t.Text,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
  int x=r.Right-5*w;
  foreach(Color c in new[]{t.Canvas,t.Title,t.Accent,t.XP?t.Trim:t.Selected}){
   using(var b=new SolidBrush(c))g.FillRectangle(b,x,r.Top+(r.Height-w)/2,w,w);x+=w+2;
  }
  if((e.State&DrawItemState.Selected)!=0)using(var b=new SolidBrush(t.Accent))g.FillRectangle(b,r.Left,r.Top,4,r.Height);
 }
}
