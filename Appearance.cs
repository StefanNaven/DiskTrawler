using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DiskTrawler {
    static class Theme {
        public static bool Dark;
        public static Color Bg, Panel, Line, Text, Muted, Accent, Selection, Track, ChartText, OnAccent;
        public static Color[] Colors;
        static Theme() { Set(false); }
        static Color Hex(string hex) { return ColorTranslator.FromHtml(hex); }
        public static void Set(bool dark) {
            Dark = dark;
            Bg=Hex(dark?"#25292D":"#F4F3EF"); Panel=Hex(dark?"#2D3338":"#FCFBF8");
            Line=Hex(dark?"#465057":"#DADFD7"); Text=Hex(dark?"#DFE5E7":"#303D37");
            Muted=Hex(dark?"#AAB7BD":"#5E6B64"); Accent=Hex(dark?"#8BAFC0":"#577663");
            OnAccent=Hex(dark?"#243038":"#FCFCF9"); Selection=Hex(dark?"#3B505A":"#DCE6DA");
            Track=Hex(dark?"#424B51":"#E1E3DD"); ChartText=Hex(dark?"#F0F2EF":"#303D37");
            string[] colors=dark?new[]{"#476156","#425E6D","#685F50","#64535E","#505D6B","#48646A","#5F6551"}:new[]{"#B8CCAD","#B0C2CC","#DED0AE","#CEBCC3","#CBC6D4","#AEC9C6","#C8CDAE"};
            Colors=Array.ConvertAll(colors,Hex);
        }
        public static string Bytes(long n) { string[] units={"B","KiB","MiB","GiB","TiB","PiB"};double d=n;int i=0;while(d>=1024&&i<5){d/=1024;i++;}return d.ToString(i==0?"N0":"N1",System.Globalization.CultureInfo.GetCultureInfo("sv-SE"))+" "+units[i]; }
        public static void Recolor(Control control) {
            control.ForeColor=control.Tag as string=="muted"?Muted:Text;
            if(control is Form||control is SplitContainer||control is SurfacePanel||control is BrandHeading||control is CapacityBar)control.BackColor=Bg;
            else if(control is Label||control is FlowLayoutPanel||control is TableLayoutPanel||control is Panel)control.BackColor=Color.Transparent;
            else control.BackColor=Panel;
            var link=control as LinkLabel;if(link!=null){link.LinkColor=Muted;link.VisitedLinkColor=Muted;link.ActiveLinkColor=Accent;}
            foreach(Control child in control.Controls)Recolor(child);
            control.Invalidate();
        }
        public static Color Underlay(Control control){for(var p=control.Parent;p!=null;p=p.Parent)if(p is SurfacePanel)return Panel;return Bg;}
    }
    static class ThemeSettings {
        public static string DefaultPath { get {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Rossolution","DiskTrawler","theme.txt");} }
        public static bool Load(string path) { try{return File.Exists(path)&&File.ReadAllText(path).Trim()=="dark";}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;} }
        public static bool Save(string path,bool dark) { try{Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));File.WriteAllText(path,dark?"dark":"light");return true;}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;} }
    }
    static class Drawing {
        public static GraphicsPath Round(RectangleF r,float radius) {
            var path=new GraphicsPath();
            // GDI+ rejects arcs whose positive diameter is too small to represent
            // at the supplied coordinates (for example a one-byte folder on a TB disk).
            if(!Finite(r.X)||!Finite(r.Y)||!Finite(r.Width)||!Finite(r.Height)||!Finite(r.Right)||!Finite(r.Bottom)||r.Width<1||r.Height<1||r.Right<=r.X||r.Bottom<=r.Y)return path;
            if(!Finite(radius))radius=0;
            float d=Math.Min(Math.Max(0,radius),Math.Min(r.Width,r.Height)/2)*2;
            if(d<1){path.AddRectangle(r);return path;}
            path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);path.CloseFigure();return path;
        }
        static bool Finite(float value){return !float.IsNaN(value)&&!float.IsInfinity(value);}
        public static void Box(Graphics g,RectangleF r,Color fill,float radius) {using(var p=Round(r,radius)){if(p.PointCount==0)return;using(var b=new SolidBrush(fill))g.FillPath(b,p);}}
        public static void Folder(Graphics g,Rectangle r,bool folder,Color color) {
            using(var pen=new Pen(color,1.4f)) {
                if(folder){g.DrawLines(pen,new[]{new Point(r.X,r.Y+4),new Point(r.X+7,r.Y+4),new Point(r.X+10,r.Y+7),new Point(r.Right,r.Y+7),new Point(r.Right,r.Bottom),new Point(r.X,r.Bottom),new Point(r.X,r.Y+4)});}
                else {g.DrawRectangle(pen,r.X+2,r.Y+2,r.Width-4,r.Height-2);g.DrawLine(pen,r.X+6,r.Y+7,r.Right-4,r.Y+7);g.DrawLine(pen,r.X+6,r.Y+11,r.Right-4,r.Y+11);}
            }
        }
        public static void Boat(Graphics g,RectangleF rect,Color color) {
            var saved=g.Save();g.TranslateTransform(rect.X,rect.Y);g.ScaleTransform(rect.Width/64,rect.Height/64);
            using(var p=new Pen(color,2.4f)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
                g.DrawLines(p,new[]{new PointF(5,35),new PointF(59,29),new PointF(50,48),new PointF(15,48),new PointF(5,35)});
                g.DrawLine(p,29,31,29,8);g.DrawLine(p,34,11,48,27);g.DrawLine(p,24,17,18,30);g.DrawLine(p,29,13,22,17);
                g.DrawLines(p,new[]{new PointF(4,55),new PointF(14,58),new PointF(25,55),new PointF(36,58),new PointF(47,55),new PointF(59,57)});
                g.DrawEllipse(p,19,37,3,3);g.DrawEllipse(p,31,36,3,3);g.DrawEllipse(p,43,35,3,3);
            }g.Restore(saved);
        }
    }
    public class SurfacePanel : Panel {
        public SurfacePanel(){DoubleBuffered=true;Padding=new Padding(10);}
        protected override void OnPaintBackground(PaintEventArgs e){e.Graphics.Clear(Theme.Bg);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;Drawing.Box(e.Graphics,new RectangleF(0,0,Width-1,Height-1),Theme.Panel,8);using(var p=Drawing.Round(new RectangleF(.5f,.5f,Width-1,Height-1),8))using(var pen=new Pen(Theme.Line))if(p.PointCount>0)e.Graphics.DrawPath(pen,p);}
    }
    public class SoftButton : Button {
        public bool Primary, SelectedTheme;
        public string Glyph;
        bool hovering;
        public SoftButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);FlatStyle=FlatStyle.Flat;Cursor=Cursors.Hand;UseVisualStyleBackColor=false;}
        protected override void OnMouseEnter(EventArgs e){hovering=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hovering=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Theme.Underlay(this));
            bool accent=Primary||SelectedTheme;Color fill=accent?Theme.Accent:hovering&&Enabled?Theme.Selection:Theme.Panel;
            Color text=!Enabled?Theme.Muted:accent?Theme.OnAccent:Theme.Text;
            if(!Enabled&&accent)fill=Theme.Track;
            var r=new RectangleF(1,1,Width-3,Height-3);Drawing.Box(g,r,fill,6);using(var p=Drawing.Round(r,6))using(var pen=new Pen(Focused?Theme.Accent:accent?fill:Theme.Line,Focused?2:1))if(p.PointCount>0)g.DrawPath(pen,p);
            var bounds=new Rectangle(8,0,Width-16,Height);if(Glyph!=null){DrawGlyph(g,new Rectangle(12,(Height-18)/2,18,18),text);bounds.X+=23;bounds.Width-=23;}
            TextRenderer.DrawText(g,Text,Font,bounds,text,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(5,5,Width-11,Height-11),text,fill);
        }
        void DrawGlyph(Graphics g,Rectangle r,Color color){using(var pen=new Pen(color,1.5f)){
            if(Glyph=="sun"){g.DrawEllipse(pen,r.X+5,r.Y+5,8,8);for(int i=0;i<8;i++){double a=i*Math.PI/4;g.DrawLine(pen,r.X+9+(float)Math.Cos(a)*7,r.Y+9+(float)Math.Sin(a)*7,r.X+9+(float)Math.Cos(a)*9,r.Y+9+(float)Math.Sin(a)*9);}}
            else if(Glyph=="moon"){g.DrawArc(pen,r.X+2,r.Y+1,14,14,45,280);g.DrawArc(pen,r.X+8,r.Y-1,11,13,100,170);}
            else if(Glyph=="folder")Drawing.Folder(g,r,true,color);
            else if(Glyph=="play"){using(var b=new SolidBrush(color))g.FillPolygon(b,new[]{new Point(r.X+4,r.Y+2),new Point(r.Right-2,r.Y+9),new Point(r.X+4,r.Bottom-2)});}
            else if(Glyph=="export"){g.DrawLine(pen,r.X+9,r.Y+1,r.X+9,r.Y+12);g.DrawLines(pen,new[]{new Point(r.X+4,r.Y+6),new Point(r.X+9,r.Y+1),new Point(r.X+14,r.Y+6)});g.DrawLines(pen,new[]{new Point(r.X+2,r.Y+11),new Point(r.X+2,r.Bottom),new Point(r.Right-2,r.Bottom),new Point(r.Right-2,r.Y+11)});}
        }}
    }
    public class BrandHeading : Control {
        public BrandHeading(){DoubleBuffered=true;}
        protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;Drawing.Boat(g,new RectangleF(0,4,52,52),Theme.Accent);
            using(var title=new Font("Segoe UI",21,FontStyle.Bold))using(var sub=new Font("Segoe UI",10.5f)){
                TextRenderer.DrawText(g,"DiskTrawler",title,new Point(64,7),Theme.Text);
                if(Width>740){using(var p=new Pen(Theme.Line))g.DrawLine(p,258,15,258,44);TextRenderer.DrawText(g,"Discover what’s taking up space.",sub,new Rectangle(278,15,Width-278,30),Theme.Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);}
                else TextRenderer.DrawText(g,"Discover what’s taking up space.",sub,new Point(67,39),Theme.Muted);
            }
        }
    }
    public class CapacityBar : Control {
        public double UsedFraction;
        public CapacityBar(){DoubleBuffered=true;Height=9;}
        protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;var r=new RectangleF(0,1,Width,Math.Max(2,Height-2));Drawing.Box(e.Graphics,r,Theme.Track,4);Drawing.Box(e.Graphics,new RectangleF(0,1,(float)(Width*Math.Max(0,Math.Min(1,UsedFraction))),r.Height),Theme.Accent,4);}
    }
    public class ActivityIndicator : Control {
        public int Phase;
        public ActivityIndicator(){DoubleBuffered=true;}
        protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;for(int i=0;i<3;i++)using(var b=new SolidBrush(i==Phase%3?Theme.Accent:Theme.Track))e.Graphics.FillEllipse(b,3+i*8,Height/2-2,4,4);}
    }
    public class ViewSelector : FlowLayoutPanel {
        public int SelectedIndex {get;private set;}
        public event EventHandler SelectedIndexChanged;
        SoftButton[] choices;
        public ViewSelector(){WrapContents=false;Padding=new Padding(0,2,0,3);choices=new SoftButton[4];var names=new[]{"Treemap","Staplar","Filtyper","Största filer"};for(int i=0;i<4;i++){int index=i;var b=new SoftButton{Text=names[i],Width=i==3?128:100,Height=34,Margin=new Padding(0,0,5,0),SelectedTheme=i==0,AccessibleName=names[i]};b.Click+=(s,e)=>Select(index);choices[i]=b;Controls.Add(b);}}
        public void Select(int index){if(index<0||index>=4)throw new ArgumentOutOfRangeException("index");if(SelectedIndex==index)return;SelectedIndex=index;for(int i=0;i<4;i++){choices[i].SelectedTheme=i==index;choices[i].Invalidate();}if(SelectedIndexChanged!=null)SelectedIndexChanged(this,EventArgs.Empty);}
    }
    public class FolderTree : TreeView {
        public FolderTree(){DrawMode=TreeViewDrawMode.OwnerDrawAll;ShowLines=false;ShowPlusMinus=false;ShowRootLines=false;Indent=20;ItemHeight=50;BorderStyle=BorderStyle.None;FullRowSelect=true;HideSelection=false;SetStyle(ControlStyles.OptimizedDoubleBuffer,true);}
        protected override void OnDrawNode(DrawTreeNodeEventArgs e){
            if(e.Bounds.IsEmpty||e.Bounds.Height<=0||e.Bounds.Bottom<=0||e.Bounds.Y>=ClientSize.Height)return;
            var g=e.Graphics;var item=e.Node.Tag as Entry;if(item==null)return;
            var saved=g.Save();try{
            var full=new Rectangle(0,e.Bounds.Y,ClientSize.Width,ItemHeight);g.SetClip(full,CombineMode.Intersect);g.SmoothingMode=SmoothingMode.AntiAlias;
            bool active=e.Node==SelectedNode;using(var b=new SolidBrush(Theme.Panel))g.FillRectangle(b,full);if(active)Drawing.Box(g,new RectangleF(1,e.Bounds.Y+2,ClientSize.Width-3,ItemHeight-4),Theme.Selection,6);
            int x=e.Node.Level*Indent+9,y=e.Bounds.Y;
            if(e.Node.Nodes.Count>0)using(var pen=new Pen(Theme.Muted,1.5f)){if(e.Node.IsExpanded)g.DrawLines(pen,new[]{new Point(x,y+20),new Point(x+4,y+24),new Point(x+8,y+20)});else g.DrawLines(pen,new[]{new Point(x+2,y+17),new Point(x+6,y+21),new Point(x+2,y+25)});}
            Drawing.Folder(g,new Rectangle(x+19,y+10,20,17),true,Theme.Accent);
            int nameX=x+49;int sizeWidth=100;
            TextRenderer.DrawText(g,item.Name,Font,new Rectangle(nameX,y+5,Math.Max(12,Width-nameX-sizeWidth-10),24),Theme.Text,TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g,Theme.Bytes(item.Size),Font,new Rectangle(Width-sizeWidth-12,y+5,sizeWidth,24),Theme.Text,TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
            var root=item;while(root.Parent!=null)root=root.Parent;float fraction=root.Size==0?0:Math.Min(1,(float)item.Size/root.Size);int w=Math.Max(0,Math.Min(145,Width-nameX-110));
            Drawing.Box(g,new RectangleF(nameX,y+34,w,5),Theme.Track,2);Drawing.Box(g,new RectangleF(nameX,y+34,w*fraction,5),Theme.Accent,2);
            if(active&&Focused)ControlPaint.DrawFocusRectangle(g,new Rectangle(3,y+3,Width-7,ItemHeight-7),Theme.Muted,Theme.Selection);
            }finally{g.Restore(saved);}
        }
        protected override void OnMouseDown(MouseEventArgs e){var node=GetNodeAt(e.Location);if(node!=null&&e.X>=node.Level*Indent+6&&e.X<=node.Level*Indent+23&&node.Nodes.Count>0){node.Toggle();return;}base.OnMouseDown(e);}
    }
    public class DetailsList : ListView {
        ImageList rowHeight=new ImageList();
        Bitmap rowSpacer=new Bitmap(1,33);
        public DetailsList(){DoubleBuffered=true;OwnerDraw=true;rowHeight.ImageSize=new Size(1,33);rowHeight.Images.Add(rowSpacer);SmallImageList=rowHeight;}
        protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e){using(var b=new SolidBrush(Theme.Panel))e.Graphics.FillRectangle(b,e.Bounds);using(var p=new Pen(Theme.Line))e.Graphics.DrawLine(p,e.Bounds.Left,e.Bounds.Bottom-1,e.Bounds.Right,e.Bounds.Bottom-1);using(var font=new Font(Font,FontStyle.Bold))TextRenderer.DrawText(e.Graphics,e.Header.Text,font,Rectangle.Inflate(e.Bounds,-12,0),Theme.Text,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|(e.ColumnIndex>0&&e.ColumnIndex<4?TextFormatFlags.Right:TextFormatFlags.Left));}
        protected override void OnDrawItem(DrawListViewItemEventArgs e){if(View!=View.Details)e.DrawDefault=true;}
        protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e){bool active=e.Item.Selected;using(var b=new SolidBrush(active?Theme.Selection:Theme.Panel))e.Graphics.FillRectangle(b,e.Bounds);using(var p=new Pen(Color.FromArgb(50,Theme.Line)))e.Graphics.DrawLine(p,e.Bounds.Left,e.Bounds.Bottom-1,e.Bounds.Right,e.Bounds.Bottom-1);
            var bounds=Rectangle.Inflate(e.Bounds,-12,0);if(e.ColumnIndex==0){var entry=e.Item.Tag as Entry;Drawing.Folder(e.Graphics,new Rectangle(bounds.X,bounds.Y+8,18,16),entry!=null&&entry.Folder,Theme.Accent);bounds.X+=28;bounds.Width-=28;}
            TextRenderer.DrawText(e.Graphics,e.SubItem.Text,Font,bounds,e.ColumnIndex==5?Theme.Muted:Theme.Text,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|(e.ColumnIndex>0&&e.ColumnIndex<4?TextFormatFlags.Right:TextFormatFlags.Left));
            if(active&&Focused&&e.ColumnIndex==0)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(e.Bounds,-2,-2),Theme.Muted,Theme.Selection);
        }
        protected override void Dispose(bool disposing){if(disposing){rowHeight.Dispose();rowSpacer.Dispose();}base.Dispose(disposing);}
    }
    static class NativeAppearance {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr wparam,string lparam);
        [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr handle,int attr,ref int value,int size);
        public static void Cue(TextBox input,string text){input.HandleCreated+=(s,e)=>SendMessage(input.Handle,0x1501,IntPtr.Zero,text);}
        public static void Titlebar(Form form){if(!form.IsHandleCreated)return;try{int dark=Theme.Dark?1:0;DwmSetWindowAttribute(form.Handle,20,ref dark,4);}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}}
    }
}
