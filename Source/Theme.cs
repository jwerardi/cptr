using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;

sealed class Theme {
 public readonly string Name;
 public readonly Color Canvas,Surface,Button,Text,Muted,Accent,OnAccent,Track,Selected,Trim,Title,TitleText,Field;
 public readonly bool Retro;
 public bool XP{get{return Name=="Windows XP"||DarkXP;}}
 public bool DarkXP{get{return Name=="Windows XP Dark";}}
 public bool Fantasy{get{return Name=="Blackrock"||Name=="Moonwell"||Name=="War Chief";}}
 public string Face{get{return Fantasy?"Georgia":Retro||XP?"Tahoma":"Segoe UI";}}
 public static readonly Theme[] All={
  new Theme("cptr","0D1118 181E2A 252E3D FFFFFF B0C4DE 6AEFCD 102820 424E81 337CC3 1E8677 181E2A FFFFFF"),
  new Theme("Classic 95","008080 C0C0C0 C0C0C0 101010 262626 000080 FFFFFF 878787 000080 006864 000080 FFFFFF",true),
  new Theme("Midnight 95","0D1320 232C3C 323F54 F2F6FF BCCCE2 94BEFF 071531 485D7C 3863AE 347C85 123C87 FFFFFF",true),
  new Theme("Terminal 95","081410 14241E 21362D DFF9DC B1CFB7 9BF698 0D291B 3D6250 348459 8C7534 165639 ECFFDF",true),
  new Theme("Amethyst 95","181326 2C243F 403654 F8F2FF D5C4E6 E1B9FF 2D143B 605080 8650AE 426E90 61308D FFFFFF",true),
  new Theme("Reel","101011 202023 353539 F6F5F4 C9C8C8 FF913F 261609 394C65 AF561D 876342 242425 FFFFFF"),
  new Theme("Vesper","211722 30212F 483046 FBEFF9 DDC5D8 FFA9BF 3B112A 704563 C3789F 78B9AD 3C2639 FBEFF9"),
  new Theme("Porcelain","E8EEF7 FFFFFF EAF0F9 14233C 435773 2459E7 FFFFFF B8C9EA 2459E7 278575 EAF0F9 14233C"),
  new Theme("Windows XP","C6D8F5 ECE9D8 F9F8F4 142342 334A70 105ACB FFFFFF 809FD6 175AB6 268241 0955DC FFFFFF"),
  new Theme("Windows 95 Dark","191B20 36383E 36383E F5F5F5 C1C6D0 395ECE FFFFFF 50535C 395ECE 307C7D 141064 FFFFFF",true),
  new Theme("Windows XP Dark","141B25 242C38 303D4F F2F5FC C0CDDD 396CB7 FFFFFF 58617A 396CB7 307C7D 154692 FFFFFF"),
  new Theme("Blackrock","0E0D0F 28211D 201D1B FFDA58 DDC9AA 781312 FFDA58 675749 98521F 39796C 332921 FFDA58"),
  new Theme("Moonwell","0E0D0F 201E28 201D25 FFDA58 DDC9AA 781312 FFDA58 544E63 694EAC 39796C 33294A FFDA58"),
  new Theme("War Chief","0E0D0F 251E1A 201D1B FFDA58 DDC9AA 781312 FFDA58 685345 963B23 39796C 611812 FFDA58")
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
  if(Fantasy&&rect.Width>1&&rect.Height>1)ControlPaint.DrawBorder(g,rect,Hex(inset?"A08A62":"716457"),ButtonBorderStyle.Solid);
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
  if(form is StudioWindow)form.Invalidate(true);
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
  if(XP&&!DarkXP&&active&&(b.Text=="Save"||b.Text=="Export MP4"||b.Text.StartsWith("Done")))b.BackColor=Trim;
  b.Paint-=Icons.Paint;b.Paint+=Icons.Paint;
  b.FlatAppearance.MouseOverBackColor=Mix(b.BackColor,b.ForeColor,10);
  b.FlatAppearance.MouseDownBackColor=Mix(b.BackColor,b.ForeColor,18);
 }
 public static void Luna(Graphics g,Rectangle r,Color fill,bool hot,bool down){
  var state=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
  bool plain=fill.IsEmpty;
  if(plain&&Current.DarkXP){plain=false;fill=Current.Button;}
  Color top=plain?Color.White:Mix(fill,Color.White,25);
  Color bottom=plain?Hex("DAD7C5"):Mix(fill,Color.Black,18);
  if(Current.DarkXP&&fill==Current.Button){top=Hex("465466");bottom=Hex("202936");}
  int d=Math.Min(9,Math.Min(r.Height,r.Width)-2);
  using(var path=new GraphicsPath()){
   path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d-1,r.Top,d,d,270,90);
   path.AddArc(r.Right-d-1,r.Bottom-d-1,d,d,0,90);path.AddArc(r.Left,r.Bottom-d-1,d,d,90,90);path.CloseFigure();
   using(var brush=new LinearGradientBrush(r,down?bottom:top,down?top:bottom,90f)){
    brush.Blend=new Blend{Factors=new float[]{0,.35f,.6f,1},Positions=new float[]{0,.46f,.52f,1}};
    g.FillPath(brush,path);
   }
   using(var rim=new Pen(hot?Hex("FFB635"):Color.FromArgb(Current.DarkXP?30:110,Color.White),Current.DarkXP?(hot?2:1):hot?5:3){Alignment=PenAlignment.Inset})g.DrawPath(rim,path);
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

 // Keep the OS sizing frame and system menu. Only the caption moves into the client area.
class StudioWindow : Form {
 public Action ShowPreferences;
 readonly System.Diagnostics.Stopwatch firstD=new System.Diagnostics.Stopwatch();
 protected void CancelDoubleD(){firstD.Reset();}
 protected override void OnDeactivate(EventArgs e){
  CancelDoubleD();
  base.OnDeactivate(e);
 }
 // Translate only a fresh second D to Delete so both paths use the same undo step.
 protected bool HandleDoubleD(Message msg,ref Keys key,bool canDelete){
  if(key!=Keys.D||!canDelete){CancelDoubleD();return false;}
  bool repeat=(msg.LParam.ToInt64()&(1L<<30))!=0;
  if(repeat){CancelDoubleD();return true;}
  if(firstD.IsRunning&&firstD.ElapsedMilliseconds<=600){
   CancelDoubleD();key=Keys.Delete;return false;
  }
  firstD.Restart();return true;
 }
 CaptionStrip strip;
 protected int TitleHeight {get{return strip==null?0:strip.Height;}}
 protected void InstallCaption(float scale,bool editor){
  int h=(int)Math.Round(34*scale);
  if(!editor){
   Height+=h;
   foreach(Control child in Controls)child.Top+=h;
  }
  strip=new CaptionStrip(this,h,editor);
  Controls.Add(strip);strip.BringToFront();
 }
 public void InstallDialogCaption(float scale){InstallCaption(scale,false);}
 protected override CreateParams CreateParams {
  get {
   // An overlapped window can regain WS_CAPTION when Windows creates the handle.
   // Keep the sizing and system-menu styles, but never request a native caption.
   const int WS_CAPTION=0x00C00000,WS_POPUP=unchecked((int)0x80000000);
   var p=base.CreateParams;
   p.Style=(p.Style&~WS_CAPTION)|WS_POPUP;
   return p;
  }
 }
 protected override void WndProc(ref Message m){
  const int WM_NCHITTEST=0x84,HTCLIENT=1,HTCAPTION=2;
  base.WndProc(ref m);
  if(m.Msg==WM_NCHITTEST&&strip!=null){
   long packed=m.LParam.ToInt64();
   var pt=PointToClient(new Point((short)packed,(short)(packed>>16)));
   if(strip.Bounds.Contains(pt)){
    var hit=strip.GetChildAtPoint(new Point(pt.X-strip.Left,pt.Y-strip.Top));
    m.Result=(IntPtr)(hit==null?HTCAPTION:HTCLIENT);
   }
  }
 }
 sealed class CaptionStrip:Panel {
  readonly StudioWindow owner;
  readonly ToolTip tips=new ToolTip();
  readonly Font titleFont,fileFont;
  readonly int unit;
  public CaptionStrip(StudioWindow form,int h,bool editor){
   owner=form;DoubleBuffered=true;Height=h;Width=form.ClientSize.Width;
   Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
   unit=(int)Math.Round(h*.70);
   titleFont=new Font("Tahoma",h*.41f,FontStyle.Bold,GraphicsUnit.Pixel);
   fileFont=new Font("Tahoma",h*.39f,FontStyle.Regular,GraphicsUnit.Pixel);
   int x=Width-h/7;
   Add(ref x,"Close",form.Close);
   if(editor){
    Add(ref x,"Maximize",()=>form.WindowState=form.WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized);
    Add(ref x,"Minimize",()=>form.WindowState=FormWindowState.Minimized);
    x-=h/5;
    Add(ref x,"Settings",()=>{if(form.ShowPreferences!=null)form.ShowPreferences();});
    Add(ref x,"Always on top",()=>form.TopMost=!form.TopMost);
   }
   form.Resize+=(s,e)=>Invalidate(true);
   form.TextChanged+=(s,e)=>Invalidate();
  }
  void Add(ref int x,string name,Action action){
   x-=unit;
   var b=new Button{AccessibleName=name,Bounds=new Rectangle(x,(Height-unit)/2,unit,unit),TabStop=false,FlatStyle=FlatStyle.Flat,Anchor=AnchorStyles.Top|AnchorStyles.Right};
   b.FlatAppearance.BorderSize=0;
   tips.SetToolTip(b,name);
   b.Click+=(s,e)=>{action();if(!IsDisposed)Invalidate(true);};
   b.Paint+=(s,e)=>{
    var t=Theme.Current;var g=e.Graphics;var r=b.ClientRectangle;
    bool hot=r.Contains(b.PointToClient(Cursor.Position)),down=b.Capture||name=="Always on top"&&owner.TopMost;
    Color bg=t.Fantasy&&name!="Settings"&&name!="Always on top"?t.Accent:t.Button,fg=t.Text;
    if(t.XP){
     g.Clear(t.Title);fg=Color.White;
     Theme.Luna(g,r,name=="Close"?Color.FromArgb(223,67,25):Color.FromArgb(39,97,182),hot,down);
     ControlPaint.DrawBorder(g,r,Color.FromArgb(171,201,238),ButtonBorderStyle.Solid);
    }else{
     g.Clear(down?t.Selected:hot?Theme.Mix(bg,fg,18):bg);t.Edge(g,r,down);
     if(down)fg=t.OnAccent;
    }
    if(down&&name=="Always on top")ControlPaint.DrawBorder(g,r,t.XP?Color.Orange:fg,ButtonBorderStyle.Solid);
    string key=name=="Maximize"&&owner.WindowState==FormWindowState.Maximized?"Restore":name;
    int d=unit/6;Icons.Draw(g,key,fg,d,d,unit-2*d);
   };
   Controls.Add(b);x-=Math.Max(2,Height/12);
  }
  protected override void OnPaint(PaintEventArgs e){
   var t=Theme.Current;var g=e.Graphics;
   g.Clear(t.Title);
   if(t.XP&&Width>0){
    using(var brush=new LinearGradientBrush(ClientRectangle,Theme.Mix(t.Title,Color.White,36),Theme.Mix(t.Title,Color.Black,38),90f)){
     brush.InterpolationColors=new ColorBlend{Colors=new[]{Theme.Mix(t.Title,Color.White,36),t.Title,Theme.Mix(t.Title,Color.Black,12),Theme.Mix(t.Title,Color.Black,48)},Positions=new[]{0f,.18f,.8f,1f}};
     g.FillRectangle(brush,ClientRectangle);
    }
   }
   int pad=Height/5;
   if(owner.Icon!=null)g.DrawIcon(owner.Icon,new Rectangle(pad,pad,Height-2*pad,Height-2*pad));
   int end=Controls[Controls.Count-1].Left-pad;
   var parts=owner.Text.Split(new[]{'·'},2);
   var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
   TextRenderer.DrawText(g,parts[0].Trim(),titleFont,new Rectangle(Height,0,Math.Max(0,end-Height),Height),t.TitleText,flags);
   int start=Height+TextRenderer.MeasureText(parts[0].Trim(),titleFont).Width+pad;
   if(parts.Length>1&&start<end)TextRenderer.DrawText(g,parts[1].Trim(),fileFont,new Rectangle(start,0,end-start,Height),Theme.Mix(t.TitleText,t.Title,12),flags);
  }
  protected override void WndProc(ref Message m){
   if(m.Msg==0x84){m.Result=(IntPtr)(-1);return;}
   base.WndProc(ref m);
  }
  protected override void Dispose(bool disposing){
   if(disposing){titleFont.Dispose();fileFont.Dispose();tips.Dispose();}
   base.Dispose(disposing);
  }
 }
}

static class EditorBar {
 public static readonly int[] Widths={1,2,3,4,5,6,8,10,12,16,20,24,32,48};
 public static readonly Color[] Palette={Color.FromArgb(255,74,91),Color.FromArgb(255,212,53),Color.FromArgb(106,239,205),Color.FromArgb(85,163,255),Color.FromArgb(197,139,255),Color.White,Color.Black};
 // Use logical coordinates so the final swatch and width selector line up at fractional DPI.
 public static int Arrange(float scale,int w,int y,System.Collections.Generic.IList<Button> tools,Button picker,System.Collections.Generic.IList<Button> palette,Button font,Button size,Button open,Button undo,Button redo,Button remove,Control grip,Button cancel,Button copy,Button save){
  Func<int,int> u=n=>(int)Math.Round(n*scale);
  Action<Control,int,int,int,int> put=(c,left,top,width,height)=>c.SetBounds(u(left),y+u(top),u(left+width)-u(left),u(height));
  int widthUnits=(int)(w/scale),right=widthUnits-10;
  bool narrow=widthUnits<(tools.Count==10?1080:1000);
  int sy=narrow?43:7,cy=narrow?79:44;
  int[] widths={57,88,70,57,62,58,58,77,90,64};
  int total=0;
  for(int i=0;i<tools.Count;i++)total+=widths[i]+3;
  int bonus=(narrow?right:right-350)-10-total;
  int x=10;
  for(int i=0;i<tools.Count;i++){
   int n=widths[i]+bonus*(i+1)/tools.Count-bonus*i/tools.Count;
   // Keep Crop after the common tools without renumbering its shortcut.
   int index=tools.Count==10&&i==8?9:tools.Count==10&&i==9?8:i;
   put(tools[index],x,7,n,30);x+=n+3;
  }
  x=narrow?10:right-342;
  put(picker,x,sy,81,30);
  for(int i=0;i<palette.Count;i++)put(palette[i],x+88+i*24,sy+4,22,22);
  if(font!=null)put(font,x+87,sy,168,30);
  put(size,x+262,sy,80,30);
  put(open,10,cy,85,30);put(undo,106,cy,72,30);put(redo,181,cy,72,30);put(remove,256,cy,84,30);
  if(grip!=null)put(grip,(widthUnits-28)/2,cy,28,30);
  put(copy,right-(cancel==null?228:300),cy,84,30);
  if(cancel!=null)put(cancel,right-210,cy,90,30);
  put(save,right-(cancel==null?138:116),cy,cancel==null?138:116,30);
  return u(cy+37);
 }
}
