using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

sealed class StickerLibrary:IDisposable {
 internal static string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"cptr","Stickers");
 const string Prefix="cptr.Stickers.";
 const string Folk="cptr.Folk.";
 public static string ActivePack="Mixed";
 static readonly Dictionary<string,string[]> packs=ReadPacks();
 static Dictionary<string,string[]> ReadPacks(){
  var assembly=typeof(StickerLibrary).Assembly;
  var result=assembly.GetManifestResourceNames()
   .Where(n=>n.StartsWith(Folk,StringComparison.Ordinal)&&n.EndsWith(".png",StringComparison.Ordinal))
   .GroupBy(n=>n.Substring(Folk.Length).Split('/')[0])
   .ToDictionary(g=>g.Key,g=>g.OrderBy(n=>n,StringComparer.Ordinal).ToArray());
  using(var reader=new StreamReader(assembly.GetManifestResourceStream(Folk+"Mixed.txt"))){
   result["Mixed"]=reader.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(n=>Folk+n).ToArray();
  }
  result["Classic"]=Pack().Take(20).ToArray();
  return result;
 }
 public static string[] PackNames(){
  return packs.Keys.OrderBy(n=>n=="Mixed"?"":n,StringComparer.Ordinal).ToArray();
 }
 public static string[] Reactions(string pack){return packs[pack];}
 static readonly string[] formats={".png",".jpg",".jpeg",".bmp",".gif",".tif",".tiff"};
 readonly Dictionary<string,Bitmap> selected=new Dictionary<string,Bitmap>();
 public Bitmap Current {get;private set;}
 public static bool IsPicture(string file){return formats.Contains(Path.GetExtension(file).ToLowerInvariant());}
 public static string[] Pack(){
  return typeof(StickerLibrary).Assembly.GetManifestResourceNames().Where(n=>n.StartsWith(Prefix,StringComparison.Ordinal)).OrderBy(n=>n).ToArray();
 }
 public static Rectangle Place(Size image,Size page,Point center,Point end){
  double span=2.0*Math.Max(Math.Abs(end.X-center.X),Math.Abs(end.Y-center.Y));
  if(span<10)span=Math.Min(page.Width,page.Height)*.25;
  double scale=Math.Min(span/Math.Max(image.Width,image.Height),Math.Min((double)page.Width/image.Width,(double)page.Height/image.Height));
  int w=Math.Max(1,(int)Math.Round(image.Width*scale)),h=Math.Max(1,(int)Math.Round(image.Height*scale));
  return new Rectangle(Math.Max(0,Math.Min(page.Width-w,center.X-w/2)),Math.Max(0,Math.Min(page.Height-h,center.Y-h/2)),w,h);
 }
 public static Bitmap Load(string key,int limit){
  using(var stream=key.StartsWith(Prefix,StringComparison.Ordinal)||key.StartsWith(Folk,StringComparison.Ordinal)?typeof(StickerLibrary).Assembly.GetManifestResourceStream(key):File.OpenRead(key))
  using(var source=Image.FromStream(stream,true,false)){
   if((long)source.Width*source.Height>64000000)throw new InvalidDataException("Choose an image under 64 megapixels.");
   if(source.PropertyIdList.Contains(274)){
    int code=source.GetPropertyItem(274).Value[0];
    if(code>=2&&code<=8)source.RotateFlip(new[]{RotateFlipType.RotateNoneFlipNone,RotateFlipType.RotateNoneFlipNone,RotateFlipType.RotateNoneFlipX,RotateFlipType.Rotate180FlipNone,RotateFlipType.Rotate180FlipX,RotateFlipType.Rotate90FlipX,RotateFlipType.Rotate90FlipNone,RotateFlipType.Rotate270FlipX,RotateFlipType.Rotate270FlipNone}[code]);
   }
   double scale=Math.Min(1,(double)limit/Math.Max(source.Width,source.Height));
   var im=new Bitmap(Math.Max(1,(int)Math.Round(source.Width*scale)),Math.Max(1,(int)Math.Round(source.Height*scale)),PixelFormat.Format32bppArgb);
   using(var g=Graphics.FromImage(im)){
    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    g.PixelOffsetMode=PixelOffsetMode.Half;
    g.DrawImage(source,new Rectangle(Point.Empty,im.Size));
   }
   return im;
  }
 }
 public void Select(string key){
  if(!selected.ContainsKey(key))selected[key]=Load(key,1024);
  Current=selected[key];
 }
 internal static string Caption(string key){
  if(key.StartsWith(Folk,StringComparison.Ordinal)){
   var parts=key.Substring(Folk.Length).Split('/');
   return Path.GetFileNameWithoutExtension(parts[1].Substring(3)).Replace('-',' ')+" · "+parts[0];
  }
  if(key.StartsWith(Prefix,StringComparison.Ordinal))return Path.GetFileNameWithoutExtension(key.Substring(Prefix.Length+3));
  string name=Path.GetFileNameWithoutExtension(key);
  return name.Length>33?name.Substring(33):name;
 }
 public bool Import(IWin32Window owner,string[] paths){
  string first=null;
  var failed=new List<string>();
  foreach(var file in paths){
   try{
    Directory.CreateDirectory(Folder);
    using(var image=Load(file,1024)){
     string title=Path.GetFileNameWithoutExtension(file);
     if(title.Length>48)title=title.Substring(0,48);
     string key=Path.Combine(Folder,Guid.NewGuid().ToString("N")+"-"+title+".png");
     image.Save(key,ImageFormat.Png);
     if(first==null)first=key;
    }
   }catch(Exception){failed.Add(Path.GetFileName(file));}
  }
  if(failed.Count!=0)MessageBox.Show(owner,"Could not import "+string.Join(", ",failed)+". Choose a readable image up to 64 megapixels.","cptr Stickers");
  if(first==null)return false;
  Select(first);return true;
 }
 public static void Drops(Form host,Action<string[],Point> import){
  host.AllowDrop=true;
  host.DragEnter+=(s,e)=>{
   var files=e.Data.GetData(DataFormats.FileDrop) as string[];
   if(files!=null&&files.Any(IsPicture))e.Effect=DragDropEffects.Copy;
  };
  host.DragDrop+=(s,e)=>{
   var files=e.Data.GetData(DataFormats.FileDrop) as string[];
   if(files!=null&&files.Any(IsPicture))import(files.Where(IsPicture).ToArray(),host.PointToClient(new Point(e.X,e.Y)));
  };
 }
 public bool Pick(Form owner){
  using(var picker=new StickerPicker(this))return picker.ShowDialog(owner)==DialogResult.OK;
 }
 public void Dispose(){foreach(var im in selected.Values)im.Dispose();selected.Clear();}
}

sealed class StickerPicker:StudioWindow {
 readonly StickerLibrary library;
 readonly Theme theme=Theme.Current;
 readonly ToolTip tips=new ToolTip();
 readonly List<Image> thumbnails=new List<Image>();
 readonly FlowLayoutPanel grid=new FlowLayoutPanel{AutoScroll=true,WrapContents=true};
 readonly int tile;
 public StickerPicker(StickerLibrary catalog){
  library=catalog;Text="cptr   /   Stickers";ShowInTaskbar=false;
  StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
  MaximizeBox=false;MinimizeBox=false;AutoScaleMode=AutoScaleMode.None;
  var area=Screen.FromPoint(Cursor.Position).WorkingArea;
  using(var g=CreateGraphics())tile=Math.Max(54,Math.Min((int)(80*g.DpiX/96),Math.Min((area.Width-64)/5,(area.Height-80)/8)));
  Font=new Font(theme.Face,tile*.17f,GraphicsUnit.Pixel);
  BackColor=theme.Surface;ForeColor=theme.Text;theme.Caption(this);
  int pad=tile/6,w=5*tile+pad*2+SystemInformation.VerticalScrollBarWidth;
  bool personal=Directory.Exists(StickerLibrary.Folder)&&Directory.EnumerateFiles(StickerLibrary.Folder,"*.png").Any();
  ClientSize=new Size(w,Math.Min(area.Height-64,(int)(tile*(personal?8.6:7.2))));
  var add=new Button{Text="Import…",Bounds=new Rectangle(pad,pad,tile*3/2,tile/2),Cursor=Cursors.Hand};
  theme.StyleButton(add,true);Controls.Add(add);
  var selector=new ComboBox{AccessibleName="Reaction pack",DropDownStyle=ComboBoxStyle.DropDownList,BackColor=theme.Field,ForeColor=theme.Text,Width=w-add.Right-2*pad,Left=add.Right+pad,MaxDropDownItems=12};
  selector.Items.AddRange(StickerLibrary.PackNames());
  selector.SelectedItem=StickerLibrary.ActivePack;
  selector.Top=pad+(add.Height-selector.Height)/2;
  Controls.Add(selector);
  tips.SetToolTip(add,"Drop pictures here or on the canvas");
  grid.Bounds=new Rectangle(pad,add.Bottom+pad,w-2*pad,ClientSize.Height-add.Bottom-2*pad);
  Controls.Add(grid);
  add.Click+=(s,e)=>{
   using(var dialog=new OpenFileDialog{Multiselect=true,Title="Import stickers",Filter="Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|All files|*.*"}){
    if(dialog.ShowDialog(this)==DialogResult.OK&&library.Import(this,dialog.FileNames))DialogResult=DialogResult.OK;
   }
  };
  StickerLibrary.Drops(this,(paths,pt)=>{if(library.Import(this,paths))DialogResult=DialogResult.OK;});
  selector.SelectedIndexChanged+=(s,e)=>{
   StickerLibrary.ActivePack=(string)selector.SelectedItem;
   RefreshPack(personal);
  };
  InstallDialogCaption(tile/80f);
  RefreshPack(personal);
 }
 void RefreshPack(bool personal){
  grid.SuspendLayout();
  grid.AutoScrollPosition=Point.Empty;
  foreach(Control control in grid.Controls)tips.SetToolTip(control,null);
  while(grid.Controls.Count>0)grid.Controls[grid.Controls.Count-1].Dispose();
  foreach(var image in thumbnails)image.Dispose();
  thumbnails.Clear();
  Section("Reactions",StickerLibrary.Reactions(StickerLibrary.ActivePack));
  if(personal)Section("My stickers",Directory.GetFiles(StickerLibrary.Folder,"*.png").OrderByDescending(File.GetLastWriteTimeUtc));
  var pack=StickerLibrary.Pack();
  Section("Words",pack.Skip(20));
  grid.ResumeLayout();grid.AutoScrollPosition=Point.Empty;
 }
 void Section(string title,IEnumerable<string> files){
  if(!files.Any())return;
  var label=new Label{Text=title,Width=5*tile,Height=tile*2/5,TextAlign=ContentAlignment.MiddleLeft,Margin=Padding.Empty,ForeColor=theme.Muted};
  grid.Controls.Add(label);grid.SetFlowBreak(label,true);
  foreach(string key in files){
   Bitmap small;
   try{small=StickerLibrary.Load(key,tile-12);}catch{continue;}
   thumbnails.Add(small);
   var btn=new Button{Image=small,Width=tile-6,Height=title=="Words"?tile*2/3-6:tile-6,Margin=new Padding(3),BackColor=theme.Button,Cursor=Cursors.Hand,FlatStyle=FlatStyle.Flat,AccessibleName=StickerLibrary.Caption(key)};
   btn.FlatAppearance.BorderSize=0;btn.FlatAppearance.MouseOverBackColor=theme.Accent;
   tips.SetToolTip(btn,btn.AccessibleName);
   btn.Click+=(s,e)=>{try{library.Select(key);DialogResult=DialogResult.OK;}catch(Exception ex){MessageBox.Show(this,ex.Message,"cptr Stickers");}};
   grid.Controls.Add(btn);
  }
 }
 protected override bool ProcessCmdKey(ref Message m,Keys k){
  if(k==Keys.Escape){Close();return true;}return base.ProcessCmdKey(ref m,k);
 }
 protected override void Dispose(bool disposing){
  if(disposing){tips.Dispose();foreach(var t in thumbnails)t.Dispose();thumbnails.Clear();}
  base.Dispose(disposing);
 }
}
