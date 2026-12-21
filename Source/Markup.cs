using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;

enum Mark { Pen, Highlight, Arrow, Box, Oval, Text, Blur, Pixelate, Crop, Sticker }

sealed partial class Stroke {
 public Mark tool;
 public Bitmap sticker;
 public Size page;
 public Color color;
 public int width;
 public string text;
 public string family="Segoe UI";
 public int textSize;
 public List<Point> points=new List<Point>();
 public Rectangle Bounds {
  get{
   Point a=points[0],b=points[points.Count-1];
   if(tool==Mark.Sticker)return placed??StickerLibrary.Place(sticker.Size,page,a,b);
   return Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X)+1,Math.Max(a.Y,b.Y)+1);
  }
 }
 public void Draw(Graphics g){
  var a=points[0];var b=points[points.Count-1];var r=Bounds;
  if(tool==Mark.Sticker){
   var state=g.Save();
   RotateCanvas(g,r);
   g.InterpolationMode=InterpolationMode.HighQualityBicubic;
   g.PixelOffsetMode=PixelOffsetMode.Half;
   // A video preview and its export can draw the same sticker concurrently.
   lock(sticker)g.DrawImage(sticker,r);
   g.Restore(state);return;
  }
  g.SmoothingMode=SmoothingMode.AntiAlias;
  bool high=tool==Mark.Highlight;
  using(var pen=new Pen(high?Color.FromArgb(94,color):color,high?width*6:width)){
   pen.LineJoin=LineJoin.Round;pen.StartCap=pen.EndCap=LineCap.Round;
   switch(tool){
    case Mark.Pen: case Mark.Highlight:
     if(points.Count>1)g.DrawLines(pen,points.ToArray());
     else using(var brush=new SolidBrush(pen.Color))g.FillEllipse(brush,a.X-pen.Width/2,a.Y-pen.Width/2,pen.Width,pen.Width);
     break;
    case Mark.Arrow:
     using(var cap=new AdjustableArrowCap(4,5)){pen.CustomEndCap=cap;g.DrawLine(pen,a,b);}break;
    case Mark.Box:g.DrawRectangle(pen,r.X,r.Y,r.Width-1,r.Height-1);break;
    case Mark.Oval:g.DrawEllipse(pen,r);break;
    case Mark.Text:
     using(var font=new Font(family,FontPixels,FontStyle.Bold,GraphicsUnit.Pixel))
     using(var brush=new SolidBrush(color))g.DrawString(text,font,brush,a,StringFormat.GenericTypographic);
     break;
    default:
     using(var tint=new SolidBrush(Color.FromArgb(55,95,240,209)))g.FillRectangle(tint,r);
     using(var outline=new Pen(Color.Black,2))g.DrawRectangle(outline,r);
     using(var line=new Pen(Color.White,2)){line.DashStyle=DashStyle.Dash;g.DrawRectangle(line,r);}
     break;
   }
  }
 }
 public void Apply(ref Bitmap image){
  var r=Bounds;
  if(tool==Mark.Crop){
   var next=image.Clone(r,PixelFormat.Format32bppArgb);image.Dispose();image=next;return;
  }
  if(tool==Mark.Pixelate||tool==Mark.Blur){
   r.Intersect(new Rectangle(Point.Empty,image.Size));
   if(r.Width<1||r.Height<1)return;
   bool blur=tool==Mark.Blur;
   int block=Math.Max(4,width*(blur?2:4));
   using(var cut=image.Clone(r,PixelFormat.Format32bppArgb))
   using(var small=new Bitmap(Math.Max(1,r.Width/block),Math.Max(1,r.Height/block)))
   using(var attr=new ImageAttributes()){
    attr.SetWrapMode(WrapMode.TileFlipXY);
    using(var g=Graphics.FromImage(small)){
     g.InterpolationMode=InterpolationMode.HighQualityBicubic;
     g.DrawImage(cut,new Rectangle(Point.Empty,small.Size),0,0,cut.Width,cut.Height,GraphicsUnit.Pixel,attr);
    }
    using(var g=Graphics.FromImage(image)){
     g.InterpolationMode=blur?InterpolationMode.HighQualityBilinear:InterpolationMode.NearestNeighbor;
     g.PixelOffsetMode=PixelOffsetMode.Half;
     g.DrawImage(small,r,0,0,small.Width,small.Height,GraphicsUnit.Pixel,attr);
    }
   }
  }else using(var g=Graphics.FromImage(image))Draw(g);
 }
}

sealed class CanvasHistory:IDisposable {
 readonly Bitmap source;
 public Bitmap image;
 sealed class State {
  public Rectangle crop;
  public List<Stroke> marks=new List<Stroke>();
  public State Copy(){return new State{crop=crop,marks=new List<Stroke>(marks)};}
 }
 State current=new State();
 readonly Stack<State> undo=new Stack<State>(),redo=new Stack<State>();
 public IList<Stroke> Items{get{return current.marks;}}
 public bool CanUndo{get{return undo.Count>0;}}
 public bool CanRedo{get{return redo.Count>0;}}
 public CanvasHistory(string path){
  using(var file=new Bitmap(path))source=new Bitmap(file);
  image=new Bitmap(source);
  current.crop=new Rectangle(Point.Empty,source.Size);
 }
 void Remember(){undo.Push(current.Copy());redo.Clear();}
 public void Add(Stroke s){
  Remember();
  if(s.tool==Mark.Crop){
   var r=s.Bounds;
   current.crop=new Rectangle(current.crop.X+r.X,current.crop.Y+r.Y,r.Width,r.Height);
   var list=new List<Stroke>();
   foreach(var mark in Items){
    if(Rectangle.Inflate(mark.Footprint,mark.PaddingPixels,mark.PaddingPixels).IntersectsWith(r))
     list.Add(mark.Offset(-r.X,-r.Y));
   }
   current.marks=list;Render();
  }else{current.marks.Add(s);s.Apply(ref image);}
 }
 public Bitmap Compose(int omit){
  var result=source.Clone(current.crop,PixelFormat.Format32bppArgb);
  for(int i=0;i<Items.Count;i++)if(i!=omit)Items[i].Apply(ref result);
  return result;
 }
 void Render(){var next=Compose(-1);image.Dispose();image=next;}
 public void Change(int index,Stroke front){
  if(index==Items.Count-1&&front==Items[index])return;
  Remember();current.marks.RemoveAt(index);
  if(front!=null)current.marks.Add(front);
  Render();
 }
 public void Undo(){if(CanUndo){redo.Push(current);current=undo.Pop();Render();}}
 public void Redo(){if(CanRedo){undo.Push(current);current=redo.Pop();Render();}}
 public string Save(string original){
  string stem=Path.Combine(Path.GetDirectoryName(original),Path.GetFileNameWithoutExtension(original)+" - edited");
  for(int i=1;;i++){
   string path=stem+(i==1?"":" "+i)+".png";
   if(File.Exists(path))continue;
   using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write))image.Save(stream,ImageFormat.Png);
   return path;
  }
 }
 public void Dispose(){image.Dispose();source.Dispose();}
}

sealed class Markup:StudioWindow {
 readonly CanvasHistory doc;
 readonly string path;
 readonly Action<string,Bitmap> saved;
 readonly Panel tools=new Panel();
 readonly Button[] modes=new Button[10];
 readonly StickerLibrary stickers=new StickerLibrary();
 Color ink{get{return Theme.Current.Surface;}}
 Color mint{get{return Theme.Current.Accent;}}
 Button doneButton,cancelButton,remove,copy;
 readonly Timer copyNotice=new Timer{Interval=2200};
 Label handle;
 readonly float dpi;
 readonly ToolTip tips=new ToolTip();
 Button undo,redo,thickness,picker,fontChoice;
 string family="Segoe UI";
 int textSize=26;
 int[] customColors;
 readonly ContextMenuStrip choices=new ContextMenuStrip();
 Font entryFont;
 readonly List<Button> colors=new List<Button>();
 Mark mode;
 int width=4;
 Color color=Color.FromArgb(255,74,91);
 Stroke draft;
 ElementDrag manipulation;
 Bitmap underneath;
 Stroke preview;
 int selected=-1;
 void EndManipulation(){
  manipulation=null;preview=null;
  if(underneath!=null){underneath.Dispose();underneath=null;}
 }
 TextBox entry;
 Rectangle canvas;
 float scale=1;
 bool done;
 int barHeight;
 bool bottom;
 readonly Button open;
 public Markup(string original,Action<string,Bitmap> onSaved,Action<Form> openFile=null){
  path=original;saved=onSaved;doc=new CanvasHistory(path);
  Text="cptr   /   Markup";StartPosition=FormStartPosition.CenterScreen;KeyPreview=true;
  BackColor=Color.FromArgb(14,18,26);DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
  var area=Screen.FromPoint(Cursor.Position).WorkingArea;
  using(var g=CreateGraphics())dpi=g.DpiX/96f;
  dpi=Math.Min(dpi,(area.Width-40)/820f);
  MinimumSize=new Size((int)(818*dpi),(int)(410*dpi));
  ClientSize=new Size(Math.Min(area.Width-36,Math.Max((int)(960*dpi),doc.image.Width+48)),Math.Min(area.Height-80,Math.Max((int)(580*dpi),doc.image.Height+190)));
  InstallCaption(dpi,true);
  tools.BackColor=ink;tools.Size=new Size(794,92);Controls.Add(tools);
  var names=new[]{"Pen","Highlight","Arrow","Box","Oval","Text","Blur","Pixelate","Crop","Stickers"};
  int[] widths={64,96,79,67,69,66,66,86,70,94};
  int left=9;
  for(int i=0;i<names.Length;i++){
   int j=i;modes[i]=AddButton(names[i],left,8,widths[i],35,()=>{
    if(j!=(int)Mark.Sticker||stickers.Pick(this))SelectMode((Mark)j);
   });
   left+=widths[i]+2;
   tips.SetToolTip(modes[i],names[i]+"  ·  "+(i+1));
  }
  tips.SetToolTip(modes[9],"Stickers   ·   S");
  StickerLibrary.Drops(this,(files,at)=>{
   CommitText();
   if(draft!=null||!stickers.Import(this,files))return;
   SelectMode(Mark.Sticker);
   if(canvas.Contains(at)){
    var s=new Stroke{tool=Mark.Sticker,sticker=stickers.Current,page=doc.image.Size};
    s.points.Add(Map(at));doc.Add(s);selected=-1;RefreshBar();
   }
  });
  picker=AddButton("Color…",9,49,83,35,PickColor,false);
  picker.Paint+=Icons.Paint;
  var palette=EditorBar.Palette;
  foreach(var c in palette){
   var swatch=AddButton("",101+colors.Count*25,55,22,23,()=>{color=c;RefreshBar();},false);
   swatch.AccessibleName=ColorTranslator.ToHtml(c);
   swatch.Paint+=(sender,e)=>{if(swatch.FlatAppearance.BorderSize>0)Icons.Draw(e.Graphics,"Done",Dark(c)?Color.White:Color.Black,4,4,14);};
   swatch.BackColor=c;colors.Add(swatch);
  }
  fontChoice=AddButton("",99,49,177,35,PickFont,false);
  thickness=AddButton("",281,49,80,35,PickSize,false);
  choices.ShowImageMargin=false;choices.ShowCheckMargin=true;
  choices.Closed+=(s,e)=>{if(entry!=null)entry.Focus();};
  undo=AddButton("Undo",367,49,70,35,()=>History(false));
  redo=AddButton("Redo",439,49,70,35,()=>History(true));
  open=AddButton("Open…",535,49,77,35,()=>openFile(this),false);
  open.Enabled=openFile!=null;
  tips.SetToolTip(open,"Open an image or video   ·   Ctrl+O");
  remove=AddButton("Delete",0,0,80,35,()=>{
   if(selected<0||draft!=null||manipulation!=null)return;
   doc.Change(selected,null);selected=-1;RefreshBar();
  });
  tips.SetToolTip(remove,"Delete selection   ·   Delete or D twice");
  copy=AddButton("Copy",0,0,84,30,CopyEdit);
  tips.SetToolTip(copy,"Copy edited image without saving   ·   Ctrl+C");
  copyNotice.Tick+=(s,e)=>{copyNotice.Stop();Invalidate();};
  cancelButton=AddButton("Cancel",616,49,80,35,Close);
  var save=AddButton("Done   ↵",700,49,82,35,Finish);
  doneButton=save;
  handle=new Label{Text="⠿",TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.LightSteelBlue,Cursor=Cursors.SizeNS,Bounds=new Rectangle(509,49,26,35),Font=new Font("Segoe UI Symbol",12)};
  tips.SetToolTip(handle,"Drag to the top or bottom");
  handle.MouseMove+=(s,e)=>{
   if(e.Button!=MouseButtons.Left)return;
   bool lower=PointToClient(handle.PointToScreen(e.Location)).Y>ClientSize.Height/2;
   if(lower!=bottom){bottom=lower;Fit();}
  };
  tools.Controls.Add(handle);
  tools.Anchor=AnchorStyles.Top|AnchorStyles.Left;
  tools.Paint+=(s,e)=>Theme.Current.Edge(e.Graphics,tools.ClientRectangle);
  Resize+=(s,e)=>Fit();Fit();ApplyTheme();
 }
 public void ApplyTheme(){
  var t=Theme.Current;
  BackColor=t.Canvas;tools.BackColor=t.Surface;t.Caption(this);t.Menu(choices);
  foreach(Control c in tools.Controls){
   var b=c as Button;
   if(b==null){c.ForeColor=t.Muted;continue;}
   if(colors.Contains(b))continue;
   if(b!=picker)t.StyleButton(b,b==doneButton);
   if(b.Font.Name!=t.Face||b.Font.Unit!=GraphicsUnit.Pixel)b.Font=new Font(t.Face,Math.Max(10,13*dpi),b==doneButton?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
  }
  RefreshBar();tools.Invalidate(true);
 }
 void PickColor(){
  using(var dialog=new ColorDialog{Color=color,FullOpen=true,AnyColor=true}){
   if(customColors!=null)dialog.CustomColors=customColors;
   if(dialog.ShowDialog(this)==DialogResult.OK){
    color=dialog.Color;customColors=dialog.CustomColors;RefreshBar();
   }
  }
  if(entry!=null)entry.Focus();
 }
 void ClearChoices(){
  choices.SuspendLayout();while(choices.Items.Count>0)choices.Items[choices.Items.Count-1].Dispose();
 }
 void ShowChoices(Button owner){
  choices.ResumeLayout(true);choices.Show(owner,new Point(0,bottom?0:owner.Height),bottom?ToolStripDropDownDirection.AboveRight:ToolStripDropDownDirection.BelowRight);
 }
 void PickSize(){
  ClearChoices();
  bool typing=mode==Mark.Text;
  int[] sizes=typing?new[]{10,12,14,16,18,20,24,26,28,32,36,40,48,56,64,72,96,120}:EditorBar.Widths;
  foreach(int value in sizes){
   int n=value;
   var item=new ToolStripMenuItem(n+" px"){Checked=n==(typing?textSize:width)};
   item.Click+=(s,e)=>{if(typing)textSize=n;else width=n;RefreshBar();};
   choices.Items.Add(item);
  }
  ShowChoices(thickness);
 }
 void PickFont(){
  ClearChoices();
  foreach(var f in FontFamily.Families){
   using(f){
    if(!f.IsStyleAvailable(FontStyle.Bold)||f.Name.StartsWith("@"))continue;
    string name=f.Name;
    var item=new ToolStripMenuItem(name){Checked=name==family};
    item.Click+=(s,e)=>{family=name;RefreshBar();};
    choices.Items.Add(item);
   }
  }
  ShowChoices(fontChoice);
 }
 Button AddButton(string caption,int x,int y,int w,int h,Action click,bool commit=true){
  var b=new Button{Bounds=new Rectangle(x,y,w,h),Text=caption,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(46,55,72),ForeColor=Color.White,Font=new Font("Segoe UI",9,FontStyle.Bold),TabStop=false,Cursor=Cursors.Hand,UseVisualStyleBackColor=false};
  b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>{CancelDoubleD();if(commit)CommitText();click();if(!IsDisposed&&entry==null)ActiveControl=null;};
  tools.Controls.Add(b);return b;
 }
 void RefreshBar(){
  for(int i=0;i<modes.Length;i++){
   Theme.Current.StyleButton(modes[i],i==(int)mode);
  }
  bool typing=mode==Mark.Text;
  fontChoice.Visible=typing;fontChoice.Text=family+"   ▾";fontChoice.AutoEllipsis=true;
  foreach(var b in colors){b.Visible=!typing;b.FlatAppearance.BorderColor=b.BackColor==Color.White?Color.SlateGray:Color.White;b.FlatAppearance.BorderSize=b.BackColor.ToArgb()==color.ToArgb()?3:0;}
  picker.BackColor=color;picker.ForeColor=Dark(color)?Color.White:Color.Black;
  picker.FlatAppearance.BorderColor=Color.SlateGray;
  tips.SetToolTip(picker,"Choose color   #"+(color.ToArgb()&0xffffff).ToString("X6"));
  thickness.Enabled=mode!=Mark.Crop&&mode!=Mark.Sticker;
  thickness.Text=(typing?textSize:width)+" px  ▾";
  tips.SetToolTip(thickness,typing?"Font size":mode==Mark.Blur||mode==Mark.Pixelate?"Effect strength":"Stroke width");
  if(entry!=null)PositionEntry();
  remove.Enabled=selected>=0;
  undo.Enabled=doc.CanUndo;redo.Enabled=doc.CanRedo;Invalidate();
 }
 static bool Dark(Color c){return 299*c.R+587*c.G+114*c.B<145000;}
 void SelectMode(Mark m){
  CancelDoubleD();
  selected=-1;
  mode=m;if(m==Mark.Highlight)color=colors[1].BackColor;
  RefreshBar();
 }
 void Fit(){
  if(ClientSize.Width<=0||WindowState==FormWindowState.Minimized)return;
  tools.SuspendLayout();
  barHeight=EditorBar.Arrange(dpi,ClientSize.Width,0,modes,picker,colors,fontChoice,thickness,open,undo,redo,remove,handle,cancelButton,copy,doneButton);
  tools.Bounds=new Rectangle(0,bottom?ClientSize.Height-barHeight-34:TitleHeight,ClientSize.Width,barHeight);
  tools.ResumeLayout();
  int top=TitleHeight+barHeight+5,h=Math.Max(1,ClientSize.Height-top-39);
  var im=doc.image;
  scale=Math.Max(.001f,Math.Min(3f,Math.Min((ClientSize.Width-36f)/im.Width,(float)h/im.Height)));
  int w=Math.Max(1,(int)(im.Width*scale)),height=Math.Max(1,(int)(im.Height*scale));
  canvas=new Rectangle((ClientSize.Width-w)/2,(bottom?TitleHeight+5:top)+(h-height)/2,w,height);
  if(entry!=null)PositionEntry();Invalidate();
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;
  g.InterpolationMode=scale>=1?InterpolationMode.NearestNeighbor:InterpolationMode.Bilinear;
  g.PixelOffsetMode=PixelOffsetMode.Half;
  g.DrawImage(underneath??doc.image,canvas,0,0,doc.image.Width,doc.image.Height,GraphicsUnit.Pixel);
  if(preview!=null||selected>=0&&selected<doc.Items.Count){
   var state=g.Save();g.SetClip(canvas);g.TranslateTransform(canvas.X,canvas.Y);g.ScaleTransform(scale,scale);
   var item=preview??doc.Items[selected];
   if(underneath!=null)item.Draw(g);
   item.Selection(g,scale,mint);g.Restore(state);
  }
  if(draft!=null&&entry==null){
   var state=g.Save();g.SetClip(canvas);g.TranslateTransform(canvas.X,canvas.Y);g.ScaleTransform(scale,scale);draft.Draw(g);g.Restore(state);
  }
  string hint=mode==Mark.Sticker?"Drag to place   ·   Shift-drag a sticker to rotate and scale":mode==Mark.Text?"Click to type   ·   Enter places text":mode==Mark.Crop?"Drag to crop   ·   Release to apply":"Drag to draw   ·   1–9 tools";
  if(preview!=null||selected>=0)hint="Drag to move   ·   Ctrl-drag to resize   ·   Alt-click behind";
  var active=preview??(selected>=0&&selected<doc.Items.Count?doc.Items[selected]:null);
  if(active!=null&&active.tool==Mark.Sticker)hint=manipulation!=null&&manipulation.twist?active.StickerStatus:Stroke.StickerHint;
  if(Theme.Current.Retro||Theme.Current.XP||Theme.Current.Fantasy){
   var footer=new Rectangle(0,ClientSize.Height-32,ClientSize.Width,32);
   using(var brush=new SolidBrush(ink))g.FillRectangle(brush,footer);
   Theme.Current.Edge(g,footer,true);
  }
  TextRenderer.DrawText(g,copyNotice.Enabled?"Edited image copied to clipboard":doc.image.Width+" × "+doc.image.Height+"     /     "+hint+"     /     Ctrl+Z undo   ·   Enter saves a copy",Font,new Rectangle(0,ClientSize.Height-33,ClientSize.Width,28),Theme.Current.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
 }
 Point Map(Point p){
  return new Point(Math.Max(0,Math.Min(doc.image.Width-1,(int)((p.X-canvas.X)/scale))),Math.Max(0,Math.Min(doc.image.Height-1,(int)((p.Y-canvas.Y)/scale))));
 }
 protected override void OnMouseDown(MouseEventArgs e){
  CanvasDown(e,ModifierKeys);
 }
 void CanvasDown(MouseEventArgs e,Keys keys){
  CancelDoubleD();
  if(e.Button!=MouseButtons.Left||!canvas.Contains(e.Location)||draft!=null&&entry==null||manipulation!=null)return;
  CommitText();
  var point=Map(e.Location);
  bool modified=(keys&(Keys.Shift|Keys.Control))!=0;
  int i=ElementDrag.Pick(doc.Items,point,(int)Math.Ceiling(5/scale),selected,modified,(keys&Keys.Alt)!=0);
  if(i>=0){
   manipulation=new ElementDrag(doc.Items[i],i,point,doc.image.Size,keys,scale);
   preview=manipulation.original;
   Cursor=manipulation.Cursor;Capture=true;Invalidate(canvas);return;
  }
  selected=-1;remove.Enabled=false;Invalidate(canvas);
  if(!modified&&(keys&Keys.Alt)==0)BeginStroke(point);
 }
 void BeginStroke(Point point){
  draft=new Stroke{tool=mode,color=color,width=width};draft.points.Add(point);
  if(mode==Mark.Sticker){draft.sticker=stickers.Current;draft.page=doc.image.Size;}
  if(mode==Mark.Text){
   entry=new TextBox{BackColor=ink,ForeColor=color==Color.Black?Color.White:color,BorderStyle=BorderStyle.FixedSingle};
   Controls.Add(entry);PositionEntry();entry.Focus();return;
  }
  Capture=true;
 }
 void PositionEntry(){
  var p=draft.points[0];int x=canvas.X+(int)(scale*p.X),y=canvas.Y+(int)(scale*p.Y);
  draft.family=family;draft.textSize=textSize;draft.color=color;
  entry.BackColor=Dark(color)?Color.White:Color.FromArgb(25,30,40);entry.ForeColor=color;
  var previous=entryFont;
  entry.Font=entryFont=new Font(family,Math.Max(12,textSize*scale),FontStyle.Bold,GraphicsUnit.Pixel);
  if(previous!=null)previous.Dispose();
  entry.Width=Math.Min(ClientSize.Width-16,Math.Max(160,canvas.Right-x));
  entry.Location=new Point(Math.Min(x,ClientSize.Width-entry.Width-8),Math.Min(y,ClientSize.Height-entry.Height-4));
 }
 void CommitText(){
  if(entry==null)return;
  draft.text=entry.Text;entry.Dispose();entry=null;
  if(!String.IsNullOrWhiteSpace(draft.text))doc.Add(draft);
  draft=null;RefreshBar();
 }
 protected override void OnMouseMove(MouseEventArgs e){
  if(manipulation!=null){
   var at=manipulation.twist?new Point((int)((e.X-canvas.X)/scale),(int)((e.Y-canvas.Y)/scale)):Map(e.Location);
   preview=manipulation.Preview(at);
   if(manipulation.twist)Invalidate(new Rectangle(0,ClientSize.Height-33,ClientSize.Width,33));
   if(underneath==null&&preview!=manipulation.original)underneath=doc.Compose(manipulation.index);
   Invalidate(canvas);return;
  }
  Cursor=canvas.Contains(e.Location)?(mode==Mark.Text?Cursors.IBeam:Cursors.Cross):Cursors.Default;
  if(draft==null||entry!=null)return;
  var pts=draft.points;Point p=Map(e.Location);
  if(p==pts[pts.Count-1])return;
  if(pts.Count==2&&mode!=Mark.Pen&&mode!=Mark.Highlight)pts[1]=p;else pts.Add(p);
  Invalidate(canvas);
 }
 protected override void OnMouseUp(MouseEventArgs e){
  if(manipulation!=null&&e.Button==MouseButtons.Left){
   OnMouseMove(e);
   doc.Change(manipulation.index,preview);selected=doc.Items.Count-1;
   EndManipulation();Capture=false;RefreshBar();return;
  }
  if(draft==null||entry!=null||e.Button!=MouseButtons.Left)return;
  OnMouseMove(e);var s=draft;draft=null;Capture=false;
  var r=s.Bounds;
  if(mode==Mark.Sticker||mode==Mark.Pen||mode==Mark.Highlight||mode==Mark.Arrow&&s.points.Count>1||r.Width>1&&r.Height>1)doc.Add(s);
  Fit();RefreshBar();
 }
 protected override void OnMouseCaptureChanged(EventArgs e){
  base.OnMouseCaptureChanged(e);
  if(!Capture&&manipulation!=null){EndManipulation();Invalidate();}
  if(!Capture&&draft!=null&&entry==null){draft=null;Invalidate();}
 }
 void History(bool forward){
  selected=-1;
  if(forward)doc.Redo();else doc.Undo();Fit();RefreshBar();
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
  if(HandleDoubleD(msg,ref key,selected>=0&&entry==null&&draft==null&&manipulation==null))return true;
  if(manipulation!=null){
   if(key==Keys.Escape){EndManipulation();Capture=false;Invalidate();}
   return true;
  }
  if(key==(Keys.Control|Keys.O)&&(draft==null||entry!=null)){open.PerformClick();return true;}
  if(entry==null&&draft==null&&selected>=0&&(key==Keys.Delete||key==Keys.Escape)){
   if(key==Keys.Delete)doc.Change(selected,null);
   selected=-1;RefreshBar();return true;
  }
  if(key==Keys.Escape){
   if(draft==null)Close();
   else{if(entry!=null)entry.Dispose();entry=null;draft=null;Capture=false;Invalidate();}
   return true;
  }
  if(key==Keys.Enter){if(entry!=null)CommitText();else if(draft==null)Finish();return true;}
  if(entry==null&&draft==null){
   if(key==(Keys.Control|Keys.C)){CopyEdit();return true;}
   if(key==(Keys.Control|Keys.Z)){History(false);return true;}
   if(key==Keys.S){modes[9].PerformClick();return true;}
   if(key==(Keys.Control|Keys.Y)||key==(Keys.Control|Keys.Shift|Keys.Z)){History(true);return true;}
   if(key>=Keys.D1&&key<=Keys.D9){SelectMode((Mark)(key-Keys.D1));return true;}
  }
  return base.ProcessCmdKey(ref msg,key);
 }
 void CopyEdit(){
  if(draft!=null||manipulation!=null)return;
  copyNotice.Stop();
  try{
   Cptr.WriteClipboard(doc.image,null);
   copyNotice.Start();Invalidate();
  }catch(Exception ex){MessageBox.Show(this,ex.Message,"Could not copy image");}
 }
 void Finish(){
  try{string edited=doc.Save(path);saved(edited,doc.image);done=true;Close();}
  catch(Exception ex){MessageBox.Show(this,ex.Message,"Could not finish edit");}
 }
 protected override void OnFormClosing(FormClosingEventArgs e){
  if(!done&&(doc.CanUndo||entry!=null)&&e.CloseReason==CloseReason.UserClosing)
   e.Cancel=MessageBox.Show(this,"Discard your edits? The original screenshot will stay saved.","cptr",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes;
  base.OnFormClosing(e);
 }
 protected override void Dispose(bool disposing){if(disposing){copyNotice.Dispose();EndManipulation();stickers.Dispose();choices.Dispose();tips.Dispose();if(entryFont!=null)entryFont.Dispose();if(doc!=null)doc.Dispose();}base.Dispose(disposing);}
}
