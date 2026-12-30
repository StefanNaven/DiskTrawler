using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("DiskTrawler")]
[assembly: System.Reflection.AssemblyProduct("DiskTrawler")]
[assembly: System.Reflection.AssemblyCompany("Rossolution")]
[assembly: System.Reflection.AssemblyDescription("Discover what's taking up space.")]

namespace DiskTrawler {
    public class Entry {
        public string Name, Path;
        public bool Folder;
        public long Size, Files, Folders;
        public DateTime Modified;
        public Entry Parent;
        public List<Entry> Children = new List<Entry>();
    }
    public class ScanResult {
        public readonly object SyncRoot = new object();
        public Entry Root;
        public long Skipped;
        public bool Cancelled;
        public List<string> Errors = new List<string>();
        public Dictionary<string, long[]> Types = new Dictionary<string, long[]>(StringComparer.OrdinalIgnoreCase);
        public List<Entry> Largest = new List<Entry>();
        public TimeSpan Duration;
    }
    public class Scanner {
        public static ScanResult Run(string path, CancellationToken token, Action<long, string> progress, Action<ScanResult> started = null) {
            var watch = Stopwatch.StartNew();
            var result = new ScanResult();
            var rootInfo = new DirectoryInfo(path);
            if (!rootInfo.Exists) throw new DirectoryNotFoundException("Mappen finns inte: " + path);
            if ((rootInfo.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Välj den verkliga målmappen i stället för en länk.");
            result.Root = new Entry { Name = rootInfo.Name, Path = rootInfo.FullName, Folder = true };
            if (started != null) started(result);
            var stack = new Stack<Entry>(); stack.Push(result.Root);
            var order = new List<Entry>();
            long lastProgress = 0;
            long visited = 0;
            while (stack.Count > 0 && !token.IsCancellationRequested) {
                var current = stack.Pop(); order.Add(current);
                try {
                    var info = new DirectoryInfo(current.Path);
                    lock (result.SyncRoot) current.Modified = info.LastWriteTime;
                    foreach (var item in info.EnumerateFileSystemInfos()) {
                        if (token.IsCancellationRequested) break;
                        try {
                            // Do not follow junctions, symbolic links or cloud placeholders.
                            if ((item.Attributes & FileAttributes.ReparsePoint) != 0) { Skip(result, item.FullName, "Länk eller återanalyspunkt"); continue; }
                            bool folder = (item.Attributes & FileAttributes.Directory) != 0;
                            var child = new Entry { Name = item.Name, Path = item.FullName, Parent = current, Folder = folder, Modified = item.LastWriteTime };
                            if (!folder) {
                                child.Size = ((FileInfo)item).Length; child.Files = 1;
                            }
                            lock (result.SyncRoot) {
                                current.Children.Add(child);
                                // Keep every ancestor current, including a partly scanned branch.
                                for (var ancestor = current; ancestor != null; ancestor = ancestor.Parent) {
                                    ancestor.Size += child.Size;
                                    ancestor.Files += child.Files;
                                    if (folder) ancestor.Folders++;
                                }
                            if (folder) stack.Push(child);
                            else {
                                string ext = System.IO.Path.GetExtension(item.Name).ToLowerInvariant();
                                if (ext.Length == 0) ext = "(utan filändelse)";
                                long[] stats;
                                if (!result.Types.TryGetValue(ext, out stats)) result.Types[ext] = stats = new long[2];
                                stats[0] += child.Size; stats[1]++;
                                result.Largest.Add(child);
                                if (result.Largest.Count >= 2000) result.Largest = result.Largest.OrderByDescending(x => x.Size).Take(1000).ToList();
                                visited++;
                            }
                            }
                        } catch (Exception ex) { if (!Expected(ex)) throw; Skip(result, item.FullName, ex.Message); }
                        if (watch.ElapsedMilliseconds - lastProgress >= 150) { progress(visited, current.Path); lastProgress = watch.ElapsedMilliseconds; }
                    }
                } catch (Exception ex) { if (!Expected(ex)) throw; Skip(result, current.Path, ex.Message); }
                progress(visited, current.Path);
            }
            for (int i = order.Count - 1; i >= 0; i--) { lock(result.SyncRoot){
                var e = order[i];
                e.Children.Sort((a,b) => b.Size.CompareTo(a.Size));
            }}
            result.Cancelled = token.IsCancellationRequested;
            result.Largest = result.Largest.OrderByDescending(x => x.Size).Take(1000).ToList();
            result.Duration = watch.Elapsed;
            return result;
        }
        static bool Expected(Exception e) { return e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException; }
        static void Skip(ScanResult r, string path, string reason) { r.Skipped++; if (r.Errors.Count < 1000) r.Errors.Add(path + " — " + reason); }
    }
    public class Chart : Control {
        public object SyncRoot = new object();
        public List<Entry> Items = new List<Entry>();
        public bool Bars;
        public event Action<Entry> Chosen;
        List<Tuple<RectangleF,Entry>> hits = new List<Tuple<RectangleF,Entry>>();
        ToolTip tip = new ToolTip(); Entry hovered;
        public Chart() { DoubleBuffered = true; BackColor = Theme.Panel; Cursor=Cursors.Hand; }
        protected override void OnPaint(PaintEventArgs e) {
            lock (SyncRoot) PaintChart(e);
        }
        void PaintChart(PaintEventArgs e) {
            base.OnPaint(e); hits.Clear(); var g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
            var all=Items.Where(x=>x.Size>0).OrderByDescending(x=>x.Size).ToList();
            var data=all.Take(Bars?12:59).ToList();
            if(!Bars&&all.Count>59)data.Add(new Entry{Name="Övriga ("+(all.Count-59)+")",Path="Övriga objekt i aktuell mapp",Size=all.Skip(59).Sum(x=>x.Size)});
            if (data.Count==0) { TextRenderer.DrawText(g,"Var tar utrymmet vägen?\nVälj en volym eller mapp och klicka på Skanna.",Font,ClientRectangle,Theme.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak); return; }
            if(Bars) {
                float row=Math.Min(42,(Height-24f)/data.Count); long max=data[0].Size;
                for(int i=0;i<data.Count;i++) {
                    var x=data[i]; float y=12+i*row; float labelWidth=Math.Min(200,Width*.28f);
                    TextRenderer.DrawText(g,x.Name,Font,new Rectangle(12,(int)y,(int)labelWidth-16,(int)row),Theme.Text,TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter);
                    float w=(Width-labelWidth-125)*((float)x.Size/max);
                    using(var brush=new SolidBrush(Theme.Colors[i%7])) g.FillRectangle(brush,labelWidth,y+8,Math.Max(1,w),Math.Max(2,row-16));
                    TextRenderer.DrawText(g,Theme.Bytes(x.Size),Font,new Rectangle(Width-115,(int)y,105,(int)row),Theme.Text,TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
                    hits.Add(Tuple.Create(new RectangleF(0,y,Width,row),x));
                }
            } else LayoutMap(g,data,0,data.Count,new RectangleF(8,8,Math.Max(1,Width-16),Math.Max(1,Height-16)));
        }
        void LayoutMap(Graphics g,List<Entry> items,int start,int count,RectangleF rect) {
            if(count==0 || rect.Width<1 || rect.Height<1) return;
            if(count==1) {
                var item=items[start]; var box=RectangleF.Inflate(rect,-2,-2); if(box.Width<1||box.Height<1)return;
                Drawing.Box(g,box,Theme.Colors[start%7],5);
                hits.Add(Tuple.Create(box,item));
                if(box.Width>50 && box.Height>30) {
                    var textRect=Rectangle.Round(RectangleF.Inflate(box,-9,-7));
                    using(var labelFont=new Font(Font.FontFamily,box.Width>220&&box.Height>130?15:Font.Size,box.Width>220&&box.Height>130?FontStyle.Bold:FontStyle.Regular))
                    TextRenderer.DrawText(g,item.Name+"\n"+Theme.Bytes(item.Size),labelFont,textRect,Theme.ChartText,TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis);
                } return;
            }
            double total=0; for(int i=start;i<start+count;i++)total+=items[i].Size;
            double sum=0; int split=1;
            for(int i=0;i<count-1;i++){sum+=items[start+i].Size;split=i+1;if(sum>=total/2)break;}
            float ratio=(float)(sum/total);
            if(rect.Width>=rect.Height) { float w=rect.Width*ratio; LayoutMap(g,items,start,split,new RectangleF(rect.X,rect.Y,w,rect.Height));LayoutMap(g,items,start+split,count-split,new RectangleF(rect.X+w,rect.Y,rect.Width-w,rect.Height)); }
            else {float h=rect.Height*ratio;LayoutMap(g,items,start,split,new RectangleF(rect.X,rect.Y,rect.Width,h));LayoutMap(g,items,start+split,count-split,new RectangleF(rect.X,rect.Y+h,rect.Width,rect.Height-h));}
        }
        protected override void OnResize(EventArgs e){base.OnResize(e);Invalidate();}
        protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);var h=hits.FirstOrDefault(x=>x.Item1.Contains(e.Location));var item=h==null?null:h.Item2;if(item!=hovered){hovered=item;tip.SetToolTip(this,item==null?null:item.Path+"\n"+Theme.Bytes(item.Size));}}
        protected override void OnMouseClick(MouseEventArgs e){base.OnMouseClick(e);var h=hits.FirstOrDefault(x=>x.Item1.Contains(e.Location));if(h!=null&&Chosen!=null)Chosen(h.Item2);}
        protected override void Dispose(bool disposing){if(disposing)tip.Dispose();base.Dispose(disposing);}
    }
    public class MainWindow : Form {
        ComboBox volumes=new ComboBox(); TextBox path=new TextBox(), search=new TextBox();
        Button scan, cancel, export, up, open;
        Label status=new Label(), summary=new Label(), location=new Label(), driveInfo=new Label();
        ActivityIndicator progress=new ActivityIndicator();
        TreeView tree=new FolderTree(); ListView list=new DetailsList(); Chart chart=new Chart();
        ViewSelector tabs=new ViewSelector();
        CapacityBar capacity=new CapacityBar();
        SoftButton lightButton, darkButton;
        Label emptyHint=new Label();
        readonly string settingsPath;
        CancellationTokenSource cancellation; ScanResult result; Entry selected;
        volatile ScanResult scanningResult;
        volatile string livePath=""; long liveFiles; bool busy; bool navigating;
        System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
        public MainWindow(string settingsFile = null) {
            using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("DiskTrawler.AppIcon")){
                if(stream!=null)using(var icon=new Icon(stream))Icon=(Icon)icon.Clone();
            }
            settingsPath=settingsFile??ThemeSettings.DefaultPath;Theme.Set(ThemeSettings.Load(settingsPath));
            Text="DiskTrawler · Diskanalys"; Size=new Size(1380,900); MinimumSize=new Size(1040,700); StartPosition=FormStartPosition.CenterScreen;
            AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;BackColor=Theme.Bg;ForeColor=Theme.Text;Font=new Font("Segoe UI",10.5f);DoubleBuffered=true;
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(18,8,18,8)};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach(int height in new[]{68,52,68})layout.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,34));Controls.Add(layout);
            var header=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};header.RowStyles.Add(new RowStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));
            header.Controls.Add(new BrandHeading{Dock=DockStyle.Fill,AccessibleName="DiskTrawler – Discover what’s taking up space."},0,0);
            var mode=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,Padding=new Padding(0,12,0,0),WrapContents=false};
            lightButton=new SoftButton{Text="Ljust",Glyph="sun",Width=89,Height=36,Margin=new Padding(0,0,5,0),AccessibleName="Ljust tema"};
            darkButton=new SoftButton{Text="Mörkt",Glyph="moon",Width=89,Height=36,Margin=Padding.Empty,AccessibleName="Mörkt tema"};
            lightButton.Click+=(s,e)=>SetTheme(false,true);darkButton.Click+=(s,e)=>SetTheme(true,true);mode.Controls.Add(lightButton);mode.Controls.Add(darkButton);header.Controls.Add(mode,1,0);layout.Controls.Add(header,0,0);
            var tools=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=6,RowCount=1,Margin=Padding.Empty,Padding=new Padding(0,2,0,5)};tools.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,210));tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(int width in new[]{142,120,105,145})tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,width));
            volumes.DropDownStyle=ComboBoxStyle.DropDownList;volumes.Dock=DockStyle.Fill;volumes.FlatStyle=FlatStyle.Flat;volumes.AccessibleName="Volym att skanna";volumes.Font=Font;volumes.DrawMode=DrawMode.OwnerDrawFixed;volumes.ItemHeight=26;volumes.DrawItem+=DrawVolume;
            var volumeHost=new SurfacePanel{Dock=DockStyle.Fill,Padding=new Padding(7,5,5,3),Margin=new Padding(0,0,8,0)};volumeHost.Controls.Add(volumes);tools.Controls.Add(volumeHost,0,0);
            path.AccessibleName="Sökväg att skanna";tools.Controls.Add(Input(path,"Ange en sökväg…"),1,0);
            var choose=(SoftButton)Button("Välj mapp…",(s,e)=>ChooseFolder());choose.Glyph="folder";tools.Controls.Add(choose,2,0);
            scan=Button("Skanna",async(s,e)=>await StartScan());((SoftButton)scan).Primary=true;((SoftButton)scan).Glyph="play";tools.Controls.Add(scan,3,0);
            cancel=Button("Avbryt",(s,e)=>{if(cancellation!=null)cancellation.Cancel();});cancel.Enabled=false;tools.Controls.Add(cancel,4,0);
            export=Button("Exportera",(s,e)=>Export());((SoftButton)export).Glyph="export";export.AccessibleDescription="Exportera hela skanningen som CSV";export.Enabled=false;tools.Controls.Add(export,5,0);layout.Controls.Add(tools,0,1);
            var overview=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty,Padding=new Padding(2,1,2,9)};overview.RowStyles.Add(new RowStyle(SizeType.Percent,100));overview.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));overview.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));
            var disk=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(0,0,20,0)};disk.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));disk.RowStyles.Add(new RowStyle(SizeType.Percent,100));disk.RowStyles.Add(new RowStyle(SizeType.Absolute,9));
            driveInfo.Dock=DockStyle.Fill;driveInfo.Tag="muted";driveInfo.TextAlign=ContentAlignment.MiddleLeft;driveInfo.AutoEllipsis=true;driveInfo.Margin=Padding.Empty;disk.Controls.Add(driveInfo,0,0);capacity.Dock=DockStyle.Fill;capacity.Margin=Padding.Empty;disk.Controls.Add(capacity,0,1);overview.Controls.Add(disk,0,0);
            summary.Dock=DockStyle.Fill;summary.TextAlign=ContentAlignment.MiddleRight;summary.Font=new Font("Segoe UI",10.5f);summary.Text="Välj en volym eller mapp\nStarta en skanning för att se fördelningen";overview.Controls.Add(summary,1,0);layout.Controls.Add(overview,0,2);
            var split=new SplitContainer{Dock=DockStyle.Fill,Size=new Size(1300,600),SplitterWidth=10,Margin=Padding.Empty};split.Panel1MinSize=260;split.Panel2MinSize=570;split.SplitterDistance=350;
            var left=new SurfacePanel{Dock=DockStyle.Fill,Padding=new Padding(9),Margin=Padding.Empty};var leftLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty};leftLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));leftLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,38));leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var treeHeader=new Panel{Dock=DockStyle.Fill};treeHeader.Controls.Add(new Label{Text="Mappar",Font=new Font(Font,FontStyle.Bold),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft});treeHeader.Controls.Add(new Label{Text="Störst först",Tag="muted",Dock=DockStyle.Right,Width=110,TextAlign=ContentAlignment.MiddleRight});leftLayout.Controls.Add(treeHeader,0,0);
            tree.Dock=DockStyle.Fill;tree.AccessibleName="Mappar, sorterade efter storlek";
            tree.BeforeExpand+=(s,e)=>Populate(e.Node);tree.AfterSelect+=(s,e)=>{if(!navigating&&e.Node.Tag is Entry)SelectEntry((Entry)e.Node.Tag);};
            // Keep automatic insertion sorting off: wide folders otherwise sort on every Add.
            var treeHost=new Panel{Dock=DockStyle.Fill};treeHost.Controls.Add(tree);emptyHint.Text="Här visas mapparna efter storlek\nnär du startar en skanning.";emptyHint.Dock=DockStyle.Fill;emptyHint.TextAlign=ContentAlignment.MiddleCenter;emptyHint.Tag="muted";treeHost.Controls.Add(emptyHint);emptyHint.BringToFront();leftLayout.Controls.Add(treeHost,0,1);left.Controls.Add(leftLayout);split.Panel1.Controls.Add(left);
            var rightSurface=new SurfacePanel{Dock=DockStyle.Fill,Padding=new Padding(10),Margin=Padding.Empty};
            var right=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=5,ColumnCount=1,Margin=Padding.Empty};right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));right.RowStyles.Add(new RowStyle(SizeType.Absolute,43));right.RowStyles.Add(new RowStyle(SizeType.Absolute,42));right.RowStyles.Add(new RowStyle(SizeType.Percent,55));right.RowStyles.Add(new RowStyle(SizeType.Percent,45));right.RowStyles.Add(new RowStyle(SizeType.Absolute,34));
            var nav=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Margin=Padding.Empty};nav.RowStyles.Add(new RowStyle(SizeType.Percent,100));nav.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,86));nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));nav.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,155));nav.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,218));
            up=Button("↑ Upp",(s,e)=>{if(selected!=null&&selected.Parent!=null)SelectEntry(selected.Parent);});up.Enabled=false;nav.Controls.Add(up,0,0);
            location.Dock=DockStyle.Fill;location.TextAlign=ContentAlignment.MiddleLeft;location.AutoEllipsis=true;location.Padding=new Padding(5,0,5,0);location.Text="Ingen skanning ännu";nav.Controls.Add(location,1,0);
            open=Button("Visa i Utforskaren",(s,e)=>OpenSelected());open.Enabled=false;nav.Controls.Add(open,2,0);
            search.AccessibleName="Sök i aktuell vy";search.TextChanged+=(s,e)=>RefreshView();nav.Controls.Add(Input(search,"Sök i aktuell vy…"),3,0);right.Controls.Add(nav,0,0);
            tabs.Dock=DockStyle.Fill;tabs.Margin=Padding.Empty;tabs.SelectedIndexChanged+=(s,e)=>RefreshView();right.Controls.Add(tabs,0,1);
            chart.Dock=DockStyle.Fill;chart.AccessibleName="Utrymmesfördelning för aktuell mapp";chart.Margin=Padding.Empty;chart.Chosen+=e=>{if(e.Folder&&tabs.SelectedIndex<2)SelectEntry(e);else if(!e.Folder&&tabs.SelectedIndex!=2)Highlight(e);};right.Controls.Add(chart,0,2);
            list.Dock=DockStyle.Fill;list.AccessibleName="Skannade filer och mappar";list.View=View.Details;list.FullRowSelect=true;list.GridLines=false;list.BorderStyle=BorderStyle.None;list.HideSelection=false;list.Margin=new Padding(0,5,0,0);
            list.Columns.Add("Namn",260);list.Columns.Add("Storlek ↓",120,HorizontalAlignment.Right);list.Columns.Add("Andel",90,HorizontalAlignment.Right);list.Columns.Add("Filer",100,HorizontalAlignment.Right);list.Columns.Add("Ändrad",150);list.Columns.Add("Sökväg",450);
            list.ClientSizeChanged+=(s,e)=>{int used=0;for(int i=0;i<list.Columns.Count-1;i++)used+=list.Columns[i].Width;list.Columns[list.Columns.Count-1].Width=Math.Max(240,list.ClientSize.Width-used);};
            list.DoubleClick+=(s,e)=>{if(list.SelectedItems.Count>0){var item=list.SelectedItems[0].Tag as Entry;if(item!=null){if(item.Folder)SelectEntry(item);else Reveal(item.Path);}}};
            list.ColumnClick+=(s,e)=>SortList(e.Column);right.Controls.Add(list,0,3);
            var scanStatus=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};status.Dock=DockStyle.Fill;status.TextAlign=ContentAlignment.MiddleLeft;status.AutoEllipsis=true;status.Tag="muted";status.Font=new Font("Segoe UI",9);status.Text="Redo · storlekar uppdateras löpande · största mapparna överst";scanStatus.Controls.Add(status);
            progress.Dock=DockStyle.Left;progress.Width=30;progress.Visible=false;scanStatus.Controls.Add(progress);right.Controls.Add(scanStatus,0,4);rightSurface.Controls.Add(right);split.Panel2.Controls.Add(rightSurface);layout.Controls.Add(split,0,3);
            var footer=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};var privacy=new Label{Text="Lokal analys · inga filer ändras",Tag="muted",Dock=DockStyle.Right,Width=290,TextAlign=ContentAlignment.MiddleRight,Font=new Font("Segoe UI",9)};footer.Controls.Add(privacy);
            var brand=new LinkLabel{Text="Av Rossolution · rossolution.se ↗",Dock=DockStyle.Left,Width=300,TextAlign=ContentAlignment.MiddleLeft,LinkBehavior=LinkBehavior.HoverUnderline,Font=new Font("Segoe UI",9),AccessibleName="Rossolution – öppna rossolution.se"};
            brand.LinkClicked+=(s,e)=>{try{Process.Start(new ProcessStartInfo("https://www.rossolution.se/"){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(this,ex.Message,"Kan inte öppna webbplatsen");}};footer.Controls.Add(brand);layout.Controls.Add(footer,0,4);
            foreach(var d in DriveInfo.GetDrives()){try{if(d.IsReady)volumes.Items.Add(new DriveChoice(d));}catch(IOException){}catch(UnauthorizedAccessException){}}
            volumes.SelectedIndexChanged+=(s,e)=>{var d=volumes.SelectedItem as DriveChoice;if(d!=null){path.Text=d.Path;UpdateDrive(d.Path);}};
            if(volumes.Items.Count>0)volumes.SelectedIndex=0;
            timer.Interval=600;timer.Tick+=(s,e)=>{if(busy){var live=scanningResult;if(live!=null)UpdateLiveView(live);status.Text="Skannar · "+Interlocked.Read(ref liveFiles).ToString("N0")+" filer  ·  "+livePath;progress.Phase++;progress.Invalidate();}};timer.Start();
            HandleCreated+=(s,e)=>NativeAppearance.Titlebar(this);SetTheme(Theme.Dark,false);
            FormClosing+=(s,e)=>{if(cancellation!=null)cancellation.Cancel();};
        }
        static Button Button(string text,EventHandler action){var b=new SoftButton{Text=text,AccessibleName=text,Dock=DockStyle.Fill,Margin=new Padding(3,0,3,2)};b.Click+=action;return b;}
        static Control Input(TextBox t,string cue){t.BorderStyle=BorderStyle.None;t.Font=new Font("Segoe UI",10.5f);t.Dock=DockStyle.Fill;NativeAppearance.Cue(t,cue);var host=new SurfacePanel{Dock=DockStyle.Fill,Padding=new Padding(11,10,9,7),Margin=new Padding(2,0,5,2)};host.Controls.Add(t);return host;}
        internal void SetTheme(bool dark,bool remember){SuspendLayout();Theme.Set(dark);Theme.Recolor(this);lightButton.SelectedTheme=!dark;darkButton.SelectedTheme=dark;lightButton.AccessibleDescription=!dark?"Valt tema":"Växla till ljust tema";darkButton.AccessibleDescription=dark?"Valt tema":"Växla till mörkt tema";NativeAppearance.Titlebar(this);ResumeLayout();Invalidate(true);if(remember&&!ThemeSettings.Save(settingsPath,dark))status.Text="Temat ändrades, men inställningen kunde inte sparas.";}
        void DrawVolume(object sender,DrawItemEventArgs e){using(var b=new SolidBrush((e.State&DrawItemState.Selected)!=0?Theme.Selection:Theme.Panel))e.Graphics.FillRectangle(b,e.Bounds);if(e.Index>=0)TextRenderer.DrawText(e.Graphics,volumes.Items[e.Index].ToString(),Font,Rectangle.Inflate(e.Bounds,-5,0),Theme.Text,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);e.DrawFocusRectangle();}
        void UpdateDrive(string p){try{var d=new DriveInfo(System.IO.Path.GetPathRoot(System.IO.Path.GetFullPath(p)));driveInfo.Text=Theme.Bytes(d.TotalSize)+" totalt · "+Theme.Bytes(d.TotalSize-d.TotalFreeSpace)+" använt · "+Theme.Bytes(d.AvailableFreeSpace)+" tillgängligt";capacity.UsedFraction=d.TotalSize==0?0:(double)(d.TotalSize-d.TotalFreeSpace)/d.TotalSize;}catch{driveInfo.Text="Volyminformation är inte tillgänglig.";capacity.UsedFraction=0;}capacity.Invalidate();}
        void ChooseFolder(){using(var dialog=new FolderBrowserDialog{Description="Välj mapp att analysera",ShowNewFolderButton=false}){if(dialog.ShowDialog(this)==DialogResult.OK){path.Text=dialog.SelectedPath;UpdateDrive(path.Text);}}}
        async Task StartScan(){
            if(busy)return;string target;
            try{target=System.IO.Path.GetFullPath(path.Text.Trim());if(!Directory.Exists(target))throw new IOException("Mappen finns inte eller är inte tillgänglig.");}catch(Exception ex){MessageBox.Show(this,ex.Message,"Kan inte skanna");return;}
            busy=true;scanningResult=null;scan.Enabled=false;cancel.Enabled=true;export.Enabled=false;volumes.Enabled=false;path.Enabled=false;progress.Visible=true;cancellation=new CancellationTokenSource();liveFiles=0;livePath=target;
            try {
                var scanned=await Task.Run(()=>Scanner.Run(target,cancellation.Token,(n,p)=>{Interlocked.Exchange(ref liveFiles,n);livePath=p;},r=>scanningResult=r));
                if(IsDisposed)return;busy=false;UpdateLiveView(scanned);UpdateDrive(target);export.Enabled=true;
                status.Text=(result.Cancelled?"Avbruten – delresultat":"Klart")+"  ·  "+result.Duration.TotalSeconds.ToString("N1")+" s  ·  "+result.Skipped.ToString("N0")+" överhoppade (åtkomst/länkar)";
                if(result.Skipped>0)status.Text+="  ·  Klicka här för logg";
                status.Cursor=result.Skipped>0?Cursors.Hand:Cursors.Default;
                status.Click-=ShowErrors;status.Click+=ShowErrors;
            }catch(Exception ex){if(!IsDisposed){busy=false;if(scanningResult!=null){scanningResult.Cancelled=true;UpdateLiveView(scanningResult);}status.Text="Skanningen misslyckades. Insamlade resultat behålls.";MessageBox.Show(this,ex.Message,"Skanningsfel");export.Enabled=result!=null;}}
            finally{busy=false;scanningResult=null;if(!IsDisposed){scan.Enabled=true;cancel.Enabled=false;volumes.Enabled=true;path.Enabled=true;progress.Visible=false;}cancellation.Dispose();cancellation=null;}
        }
        TreeNode MakeNode(Entry entry){var n=new TreeNode(entry.Name+"  ·  "+Theme.Bytes(entry.Size)){Tag=entry};if(entry.Children.Any(x=>x.Folder))n.Nodes.Add("…");return n;}
        void Populate(TreeNode n){if(result==null)return;lock(result.SyncRoot){
            if(n.Nodes.Count==1&&n.Nodes[0].Tag==null)n.Nodes.Clear();
            var known=new HashSet<Entry>(n.Nodes.Cast<TreeNode>().Select(x=>x.Tag as Entry));
            var added=((Entry)n.Tag).Children.Where(x=>x.Folder&&!known.Contains(x)).OrderByDescending(x=>x.Size).Select(MakeNode).ToArray();
            if(added.Length>0)n.Nodes.AddRange(added);
        }}
        void UpdateNode(TreeNode node){var entry=(Entry)node.Tag;string text=entry.Name+"  ·  "+Theme.Bytes(entry.Size);if(node.Text!=text)node.Text=text;
            if(node.IsExpanded||node.Parent==null){Populate(node);foreach(TreeNode child in node.Nodes)if(child.Tag is Entry)UpdateNode(child);}
            else if(node.Nodes.Count==0&&entry.Children.Any(x=>x.Folder))node.Nodes.Add("…");
        }
        internal void UpdateLiveView(ScanResult live){lock(live.SyncRoot){
            bool fresh=result!=live;var top=fresh?null:tree.TopNode;result=live;emptyHint.Visible=false;chart.SyncRoot=live.SyncRoot;bool wasNavigating=navigating;navigating=true;tree.BeginUpdate();
            try{if(fresh){selected=live.Root;tree.Nodes.Clear();tree.Nodes.Add(MakeNode(live.Root));Populate(tree.Nodes[0]);tree.Nodes[0].Expand();tree.SelectedNode=tree.Nodes[0];}
                var selection=tree.SelectedNode;UpdateNode(tree.Nodes[0]);
                SortChildren(tree.Nodes[0]);
                if(selection!=null)tree.SelectedNode=selection;
            }finally{tree.EndUpdate();navigating=wasNavigating;tree.Invalidate();}
            if(top!=null&&top.TreeView==tree)tree.TopNode=top;
            UpdateSummary();RefreshView();
        }}
        class SizeComparer : System.Collections.IComparer {
            public int Compare(object a,object b){var x=((TreeNode)a).Tag as Entry;var y=((TreeNode)b).Tag as Entry;if(x==null||y==null)return 0;int size=y.Size.CompareTo(x.Size);return size!=0?size:string.Compare(x.Name,y.Name,StringComparison.CurrentCultureIgnoreCase);}
        }
        static void SortChildren(TreeNode parent){
            foreach(TreeNode child in parent.Nodes)if(child.Tag is Entry&&child.Nodes.Count>1)SortChildren(child);
            var old=parent.Nodes.Cast<TreeNode>().ToArray();
            var sorted=old.OrderByDescending(n=>n.Tag is Entry?((Entry)n.Tag).Size:-1).ThenBy(n=>n.Tag is Entry?((Entry)n.Tag).Name:n.Text,StringComparer.CurrentCultureIgnoreCase).ToArray();
            if(old.SequenceEqual(sorted))return;
            // Move only displaced nodes. Clearing a wide branch recreates thousands of
            // native handles on every tick even when just one scanned folder grew.
            for(int i=0;i<sorted.Length;i++)if(parent.Nodes[i]!=sorted[i]){
                var node=sorted[i];var expanded=new List<TreeNode>();RememberExpanded(node,expanded);
                node.Remove();parent.Nodes.Insert(i,node);foreach(var branch in expanded)branch.Expand();
            }
        }
        static void RememberExpanded(TreeNode node,List<TreeNode> expanded){if(!node.IsExpanded)return;expanded.Add(node);foreach(TreeNode child in node.Nodes)RememberExpanded(child,expanded);}
        internal void SelectEntry(Entry entry){selected=entry;location.Text=entry.Path;up.Enabled=entry.Parent!=null;open.Enabled=true;
            lock(result.SyncRoot){UpdateSummary();SyncTree(entry);RefreshView();}}
        void UpdateSummary(){if(selected==null)return;location.Text=selected.Path;up.Enabled=selected.Parent!=null;open.Enabled=true;
            summary.Text=(busy?"Hittills hittat ":result!=null&&result.Cancelled?"Delresultat ":"Logisk storlek ")+Theme.Bytes(selected.Size)+"\n"+selected.Files.ToString("N0")+" filer · "+selected.Folders.ToString("N0")+" mappar";}
        void SyncTree(Entry entry){if(tree.Nodes.Count==0)return;bool wasNavigating=navigating;navigating=true;try{var ancestors=new Stack<Entry>();for(var p=entry;p!=null;p=p.Parent)ancestors.Push(p);TreeNode current=tree.Nodes[0];ancestors.Pop();while(ancestors.Count>0){Populate(current);var next=ancestors.Pop();var found=current.Nodes.Cast<TreeNode>().FirstOrDefault(n=>n.Tag==next);if(found==null)return;current.Expand();current=found;}tree.SelectedNode=current;current.EnsureVisible();}finally{navigating=wasNavigating;tree.Invalidate();}}
        IEnumerable<Entry> AllFiles(Entry root){var stack=new Stack<Entry>();stack.Push(root);while(stack.Count>0){var e=stack.Pop();if(e.Folder){foreach(var c in e.Children)stack.Push(c);}else yield return e;}}
        List<Entry> ViewEntries(){
            if(selected==null)return new List<Entry>();IEnumerable<Entry> entries;
            if(tabs.SelectedIndex==2){var stats=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);foreach(var file in AllFiles(selected)){string ext=System.IO.Path.GetExtension(file.Name);if(ext=="")ext="(utan filändelse)";Entry e;if(!stats.TryGetValue(ext,out e))stats[ext]=e=new Entry{Name=ext,Path="Filtyp i "+selected.Path};e.Size+=file.Size;e.Files++;}entries=stats.Values;}
            else if(tabs.SelectedIndex==3)entries=AllFiles(selected);
            else entries=selected.Children;
            string query=search.Text.Trim();if(query.Length>0)entries=entries.Where(x=>x.Name.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0||x.Path.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0);
            return entries.OrderByDescending(x=>x.Size).Take(tabs.SelectedIndex==3?1000:int.MaxValue).ToList();
        }
        void RefreshView(){if(selected==null)return;lock(result.SyncRoot){var entries=ViewEntries();chart.Bars=tabs.SelectedIndex!=0;chart.Items=entries;chart.Invalidate();
            var chosen=list.SelectedItems.Count>0?list.SelectedItems[0].Tag as Entry:null;var top=list.TopItem==null?null:list.TopItem.Tag as Entry;
            var rows=new List<ListViewItem>(entries.Count);foreach(var e in entries){var row=new ListViewItem(e.Name){Tag=e};row.SubItems.Add(Theme.Bytes(e.Size));row.SubItems.Add(selected.Size==0?"—":((double)e.Size/selected.Size).ToString("P1"));row.SubItems.Add(e.Files.ToString("N0"));row.SubItems.Add(e.Modified==default(DateTime)?"—":e.Modified.ToString("yyyy-MM-dd HH:mm"));row.SubItems.Add(e.Path);rows.Add(row);}
            list.BeginUpdate();try{list.Items.Clear();list.Items.AddRange(rows.ToArray());foreach(var row in rows)if(row.Tag==chosen)row.Selected=true;}finally{list.EndUpdate();}
            // Keep the live ranking visible at the top; preserve position when browsing finished results.
            if(!busy&&scanningResult==null&&top!=null&&list.IsHandleCreated){var row=list.Items.Cast<ListViewItem>().FirstOrDefault(x=>x.Tag==top);if(row!=null&&row.Index>=0)list.TopItem=row;}
        }}
        int sortColumn=1;bool sortAscending=false;
        void SortList(int column){sortAscending=column==sortColumn?!sortAscending:column==0;sortColumn=column;var rows=list.Items.Cast<ListViewItem>().ToList();rows.Sort((a,b)=>{var x=(Entry)a.Tag;var y=(Entry)b.Tag;int cmp;switch(column){case 1:case 2:cmp=x.Size.CompareTo(y.Size);break;case 3:cmp=x.Files.CompareTo(y.Files);break;case 4:cmp=x.Modified.CompareTo(y.Modified);break;case 5:cmp=string.Compare(x.Path,y.Path,StringComparison.CurrentCultureIgnoreCase);break;default:cmp=string.Compare(x.Name,y.Name,StringComparison.CurrentCultureIgnoreCase);break;}return sortAscending?cmp:-cmp;});list.BeginUpdate();list.Items.Clear();list.Items.AddRange(rows.ToArray());list.EndUpdate();}
        void Highlight(Entry e){foreach(ListViewItem row in list.Items)if(row.Tag==e){row.Selected=true;row.EnsureVisible();break;}}
        void OpenSelected(){if(list.SelectedItems.Count>0&&tabs.SelectedIndex!=2)Reveal(((Entry)list.SelectedItems[0].Tag).Path);else if(selected!=null)Reveal(selected.Path);}
        void Reveal(string p){try{Process.Start("explorer.exe","/select,\""+p+"\"");}catch(Exception ex){MessageBox.Show(this,ex.Message,"Kan inte öppna Utforskaren");}}
        void ShowErrors(object sender,EventArgs args){if(result==null||result.Skipped==0||busy)return;using(var f=new Form{Text="Överhoppade sökvägar (högst 1 000 visas)",Size=new Size(900,500),StartPosition=FormStartPosition.CenterParent}){f.Controls.Add(new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,Text=string.Join(Environment.NewLine,result.Errors),BackColor=Theme.Panel,ForeColor=Theme.Text});f.ShowDialog(this);}}
        void Export(){if(result==null)return;using(var d=new SaveFileDialog{Filter="CSV-rapport (*.csv)|*.csv",FileName="DiskTrawler-"+DateTime.Now.ToString("yyyyMMdd-HHmm")+".csv"}){if(d.ShowDialog(this)!=DialogResult.OK)return;try{WriteCsv(result,d.FileName);status.Text="Rapport sparad: "+d.FileName;}catch(Exception ex){MessageBox.Show(this,ex.Message,"Exportfel");}}}
        public static void WriteCsv(ScanResult r,string filename){using(var w=new StreamWriter(filename,false,new UTF8Encoding(true))){w.WriteLine("Sökväg;Typ;Logisk storlek (byte);Filer;Mappar;Ändrad;Skanningsstatus");var stack=new Stack<Entry>();stack.Push(r.Root);while(stack.Count>0){var e=stack.Pop();w.WriteLine(Csv(e.Path)+";"+(e.Folder?"Mapp":"Fil")+";"+e.Size+";"+e.Files+";"+e.Folders+";"+e.Modified.ToString("s")+";"+(r.Cancelled?"Delresultat":"Slutförd")+" (överhoppade: "+r.Skipped+")");foreach(var child in e.Children)stack.Push(child);}}}
        static string Csv(string s){return "\""+s.Replace("\"","\"\"")+"\"";}
        protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
        class DriveChoice {public string Path;string name;public DriveChoice(DriveInfo d){Path=d.Name;name=d.Name+"  "+d.VolumeLabel;}public override string ToString(){return name;}}
    }
    static class Program {
        [STAThread] static void Main(string[] args){
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length>0&&args[0]=="--self-test"){try{SelfTest(args.Contains("--render-ui"));Environment.Exit(0);}catch(Exception e){File.WriteAllText("test-failure.txt",e.ToString());Environment.Exit(1);}return;}
            Application.Run(new MainWindow());
        }
        static void SelfTest(bool renderUi){
            TestDrawingGeometry();
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"DiskTrawler-test-"+Guid.NewGuid());Directory.CreateDirectory(dir);
            TestTreeNavigation(System.IO.Path.Combine(dir,"navigation-theme.txt"),renderUi);
            TestWideFolder(System.IO.Path.Combine(dir,"wide-theme.txt"));
            try{Directory.CreateDirectory(System.IO.Path.Combine(dir,"child"));Directory.CreateDirectory(System.IO.Path.Combine(dir,"empty"));File.WriteAllBytes(System.IO.Path.Combine(dir,"a.bin"),new byte[120]);File.WriteAllBytes(System.IO.Path.Combine(dir,"child","b.bin"),new byte[300]);File.WriteAllBytes(System.IO.Path.Combine(dir,"child","c.txt"),new byte[80]);
                var r=Scanner.Run(dir,CancellationToken.None,(n,p)=>{});Assert(r.Root.Size==500,"Storlek");Assert(r.Root.Files==3,"Filer");Assert(r.Root.Folders==2,"Mappar");Assert(r.Types[".bin"][0]==420,"Filtyper");Assert(r.Largest[0].Size==300,"Största fil");Assert(r.Root.Children[0].Size==380,"Sortering");Assert(r.Root.Children[0].Parent==r.Root,"Förälder");
                string csv=System.IO.Path.Combine(dir,"report.csv");MainWindow.WriteCsv(r,csv);Assert(File.ReadAllLines(csv).Length==7,"CSV-rader");File.Delete(csv);
                var cts=new CancellationTokenSource();cts.Cancel();var partial=Scanner.Run(dir,cts.Token,(n,p)=>{});Assert(partial.Cancelled,"Avbrott");Assert(partial.Root.Size==0,"Avbruten summering");
                var during=new CancellationTokenSource();var stopped=Scanner.Run(dir,during.Token,(n,p)=>{if(n>=1)during.Cancel();});Assert(stopped.Cancelled,"Avbrott under skanning");Assert(stopped.Root.Files==1&&stopped.Root.Size==120,"Summering av delresultat");
                using(var form=new MainWindow(System.IO.Path.Combine(dir,"theme.txt"))){
                    Assert(form.Controls.Count>0,"Gränssnittets konstruktion");
                    ScanResult live=null;bool sawPartial=false,sawPromotion=false;
                    var liveResult=Scanner.Run(dir,CancellationToken.None,(n,p)=>{
                        lock(live.SyncRoot){
                            Assert(live.Root.Size==live.Root.Children.Sum(x=>x.Size),"Löpande summering till rot");
                            Assert(live.Root.Files==n,"Löpande filantal");
                            form.UpdateLiveView(live);
                            var rows=FindControl<ListView>(form);
                            if(live.Root.Size==120){sawPartial=true;Assert(((Entry)rows.Items[0].Tag).Name=="a.bin","Första delresultatet visas direkt");}
                            if(live.Root.Size==500){sawPromotion=true;Assert(((Entry)rows.Items[0].Tag).Name=="child","Växande mapp flyttar upp");}
                        }
                    },rLive=>live=rLive);
                    Assert(sawPartial&&sawPromotion,"Liveuppdateringar före färdig skanning");
                    Assert(liveResult.Root.Size==500,"Ingen dubbelräkning efter liveuppdatering");
                    var folderTree=FindControl<TreeView>(form);var chart=FindControl<Chart>(form);
                    Assert(chart.Items[0].Name=="child","Graf följer storleksordning");
                    var child=live.Root.Children.First(x=>x.Name=="child");var empty=live.Root.Children.First(x=>x.Name=="empty");
                    // Simulate one branch overtaking another while the user is browsing it.
                    var childNode=folderTree.Nodes[0].Nodes.Cast<TreeNode>().First(x=>x.Tag==child);form.SelectEntry(child);
                    empty.Size=700;empty.Files=1;live.Root.Size+=700;live.Root.Files++;
                    form.UpdateLiveView(live);
                    Assert(folderTree.Nodes[0].Nodes[0].Tag==empty,"Mappträdet sorteras om under skanning");
                    Assert(folderTree.SelectedNode==childNode,"Vald mapp behålls när ordningen ändras");
                    Assert(chart.Items.Any(x=>x.Name=="b.bin"),"Navigering under skanning behåller aktuell mapp");
                    var selector=FindControl<ViewSelector>(form);selector.Select(3);
                    var filter=AllControls(form).OfType<TextBox>().First(x=>x.AccessibleName=="Sök i aktuell vy");filter.Text="b.bin";
                    form.SetTheme(true,true);
                    Assert(Theme.Dark&&chart.BackColor==Theme.Panel&&folderTree.BackColor==Theme.Panel,"Mörkt tema färgar innehållet");
                    Assert(selector.SelectedIndex==3&&filter.Text=="b.bin"&&folderTree.SelectedNode==childNode,"Temaväxling behåller vy, filter och vald mapp");
                    Assert(chart.Items.Count==1&&chart.Items[0].Name=="b.bin","Resultat behålls efter temaväxling");
                    Assert(ThemeSettings.Load(System.IO.Path.Combine(dir,"theme.txt")),"Mörkt temaval sparas");
                    using(var reopened=new MainWindow(System.IO.Path.Combine(dir,"theme.txt")))Assert(Theme.Dark&&reopened.BackColor==Theme.Bg,"Temaval återställs vid start");
                    form.SetTheme(false,true);Assert(!ThemeSettings.Load(System.IO.Path.Combine(dir,"theme.txt")),"Ljust temaval sparas");
                    filter.Text="";selector.Select(0);
                    var sample=new ScanResult{Root=new Entry{Name="Lokal disk (C:)",Path="C:\\",Folder=true}};
                    var names=new[]{"Användare","Program Files","Windows","ProgramData","Övrigt"};var sizes=new[]{142.6,78.4,43.2,15.8,6.4};
                    for(int i=0;i<names.Length;i++){var branch=new Entry{Name=names[i],Path="C:\\"+names[i],Folder=true,Parent=sample.Root,Size=(long)(sizes[i]*1024*1024*1024),Files=218340/(i+1),Modified=new DateTime(2026,12,27)};sample.Root.Children.Add(branch);sample.Root.Size+=branch.Size;sample.Root.Files+=branch.Files;sample.Root.Folders++;}
                    form.UpdateLiveView(sample);
                    string imageDir=System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                    if(renderUi){form.Show();Application.DoEvents();}
                    foreach(bool dark in new[]{false,true}){
                        form.SetTheme(dark,false);form.PerformLayout();
                        Assert(Contrast(Theme.Text,Theme.Panel)>=4.5&&Contrast(Theme.Muted,Theme.Panel)>=4.5,"Läsbar textkontrast");
                        Assert(Contrast(Theme.OnAccent,Theme.Accent)>=4.5,"Läsbar knappkontrast");
                        Assert(Theme.Colors.All(c=>Contrast(Theme.ChartText,c)>=4.5),"Läsbar diagramtext");
                        if(renderUi){Application.DoEvents();using(var image=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(image,new Rectangle(Point.Empty,form.Size));image.Save(System.IO.Path.Combine(imageDir,dark?"gui-dark.png":"gui-light.png"));}}
                    }
                    form.Size=form.MinimumSize;form.PerformLayout();
                    TestLayoutBounds(form);
                    Assert(form.Controls[0].Width<=form.ClientSize.Width,"Layout ryms vid minsta fönsterstorlek");
                    Assert(AllControls(form).OfType<ViewSelector>().Single().Controls.Cast<Control>().All(c=>c.Right<=c.Parent.ClientSize.Width),"Vyknappar ryms vid minsta fönsterstorlek");
                    float previousScale=1;
                    foreach(float scale in new[]{1f,1.25f,1.5f,2f}){
                        if(scale!=previousScale)form.Scale(new SizeF(scale/previousScale,scale/previousScale));
                        previousScale=scale;
                        foreach(var size in new[]{new Size(1040,700),new Size(1380,900),new Size(2000,1050)}){
                            form.Size=new Size((int)(size.Width*scale),(int)(size.Height*scale));form.PerformLayout();
                            TestLayoutBounds(form);
                        }
                        if(renderUi&&scale<=1.5f){Application.DoEvents();using(var image=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(image,new Rectangle(Point.Empty,form.Size));image.Save(System.IO.Path.Combine(imageDir,"layout-"+(int)(scale*100)+".png"));}}
                    }
                    if(renderUi)form.Close();
                }
            }finally{Directory.Delete(dir,true);}
        }
        static void TestWideFolder(string settings){
            Console.WriteLine("Starting 8000-folder responsiveness regression");
            var sample=new ScanResult{Root=new Entry{Name="Wide",Path="C:\\Wide",Folder=true}};
            for(int i=0;i<8000;i++)sample.Root.Children.Add(new Entry{Name="Folder "+i,Path="C:\\Wide\\"+i,Folder=true,Parent=sample.Root,Size=i});
            sample.Root.Size=sample.Root.Children.Sum(x=>x.Size);
            using(var form=new MainWindow(settings)){
                var tree=FindControl<TreeView>(form);var handle=tree.Handle;
                var watch=Stopwatch.StartNew();form.UpdateLiveView(sample);
                Assert(tree.Nodes[0].Nodes.Count==8000,"Bred mapp visar alla mappar");
                sample.Root.Children[0].Size=100000;sample.Root.Size+=100000;form.UpdateLiveView(sample);
                Assert(tree.Nodes[0].Nodes[0].Tag==sample.Root.Children[0],"Bred mapp sorteras korrekt efter liveuppdatering");
                Console.WriteLine("8000 folders, initial load and reorder: "+watch.ElapsedMilliseconds+" ms");
                Assert(watch.ElapsedMilliseconds<10000,"Bred mapp får inte blockera i tio sekunder");
            }
        }
        static void TestTreeNavigation(string settings,bool renderUi){
            var sample=new ScanResult{Root=new Entry{Name="Disk",Path="C:\\",Folder=true}};
            for(int i=0;i<80;i++){
                var branch=new Entry{Name="Branch "+i,Path="C:\\Branch"+i,Parent=sample.Root,Folder=true,Size=1000+i};
                for(int j=0;j<8;j++)branch.Children.Add(new Entry{Name="Child "+j,Path=branch.Path+"\\Child"+j,Folder=true,Parent=branch,Size=10+j});
                sample.Root.Children.Add(branch);sample.Root.Size+=branch.Size;
            }
            using(var form=new MainWindow(settings)){
                Assert(form.Icon!=null&&form.ShowIcon,"Båtikon för titelrad och aktivitetsfält");
                foreach(int size in new[]{16,32,48,128})using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("DiskTrawler.AppIcon"))using(var icon=new Icon(stream,new Size(size,size)))Assert(icon.Width==size&&icon.Height==size,"Ikonstorlek "+size);
                form.UpdateLiveView(sample);var tree=FindControl<TreeView>(form);
                var handle=tree.Handle;
                if(renderUi){form.Show();Application.DoEvents();}
                foreach(bool dark in new[]{false,true}){
                    form.SetTheme(dark,false);
                    for(int i=0;i<100;i++){
                        var branch=sample.Root.Children[(i*37)%80];var target=i%3==0?branch:branch.Children[i%8];
                        form.SelectEntry(target);
                        Assert(tree.SelectedNode.Tag==target,"Navigering väljer rätt nod");
                        if(i%4==0)tree.Nodes[0].Nodes[(i*13)%80].Collapse();
                        var selectedNode=tree.SelectedNode;var top=tree.TopNode;
                        branch.Size+=100;sample.Root.Size+=100;
                        form.UpdateLiveView(sample);
                        Assert(tree.SelectedNode==selectedNode,"Vald nod behålls efter liveuppdatering och omordning");
                        if(top!=null){var actualTop=tree.TopNode;tree.TopNode=top;Assert(actualTop==tree.TopNode,"Rullposition behålls inom trädets rullgränser");}
                        if(renderUi&&i%10==0)Application.DoEvents();
                    }
                }
                if(renderUi){form.SelectEntry(sample.Root);tree.TopNode=tree.Nodes[0];tree.Refresh();using(var image=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(image,new Rectangle(Point.Empty,form.Size));image.Save(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location),"navigation-stress.png"));}form.Close();}
            }
        }
        static void TestLayoutBounds(MainWindow form){
            form.PerformLayout();foreach(Control control in AllControls(form))control.PerformLayout();
            foreach(var panel in AllControls(form).OfType<TableLayoutPanel>())foreach(Control child in panel.Controls){
                // WinForms can round a scaled row edge outward by one physical pixel.
                Assert(child.Bottom<=panel.ClientSize.Height-panel.Padding.Bottom+1&&child.Right<=panel.ClientSize.Width-panel.Padding.Right+1,
                    "Kontrollen ryms i sin layoutrad: "+child.GetType().Name+" "+child.Text+" "+child.Bounds+" i "+panel.ClientSize);
            }
        }
        static void TestDrawingGeometry(){
            using(var image=new Bitmap(400,120))using(var g=Graphics.FromImage(image)){
                // A tiny folder on a large disk produces a positive, subpixel bar.
                using(var tree=new FolderTree{Width=320,Height=100}){
                    var root=new Entry{Name="Disk",Folder=true,Size=1000000000000L};
                    var tiny=new Entry{Name="Tiny",Folder=true,Size=1,Parent=root};
                    var node=tree.Nodes.Add(tiny.Name);node.Tag=tiny;
                    var draw=typeof(FolderTree).GetMethod("OnDrawNode",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                    foreach(bool dark in new[]{false,true}){
                        Theme.Set(dark);
                        foreach(long size in new[]{0L,1L,1000L,1000000000L,1000000000000L}){
                            tiny.Size=size;
                            draw.Invoke(tree,new object[]{new DrawTreeNodeEventArgs(g,node,new Rectangle(0,0,320,50),TreeNodeStates.Default)});
                        }
                        g.Clear(Color.Magenta);
                        draw.Invoke(tree,new object[]{new DrawTreeNodeEventArgs(g,node,Rectangle.Empty,TreeNodeStates.Default)});
                        Assert(image.GetPixel(10,10).ToArgb()==Color.Magenta.ToArgb(),"Osynliga trädnoder målar inte över synliga rader");
                    }
                }
                foreach(var bounds in new[]{new RectangleF(78,34,1e-8f,5),new RectangleF(0,0,0,5),new RectangleF(0,0,-1,5),new RectangleF(0,0,float.NaN,5),new RectangleF(float.PositiveInfinity,0,20,5)}){
                    using(var path=Drawing.Round(bounds,2))Assert(path.PointCount==0,"Ogiltiga och subpixelstora ritområden hoppas över");
                    Drawing.Box(g,bounds,Color.Red,2);
                }
                using(var square=Drawing.Round(new RectangleF(2,2,20,10),0))Assert(square.PointCount>0,"Noll radie ritar raka hörn");
                using(var rounded=Drawing.Round(new RectangleF(2,2,20,10),100))Assert(rounded.PointCount>0,"Radie begränsas till ritområdet");
                g.Clear(Color.White);Drawing.Box(g,new RectangleF(10,10,40,20),Color.Red,6);
                Assert(image.GetPixel(30,20).ToArgb()==Color.Red.ToArgb(),"Vanliga rundade rutor ritas fortfarande");
            }
            Theme.Set(false);
        }
        static void Assert(bool condition,string message){if(!condition)throw new Exception("Test misslyckades: "+message);}
        static T FindControl<T>(Control parent) where T:Control{if(parent is T)return (T)parent;foreach(Control child in parent.Controls){var found=FindControl<T>(child);if(found!=null)return found;}return null;}
        static IEnumerable<Control> AllControls(Control parent){foreach(Control child in parent.Controls){yield return child;foreach(var descendant in AllControls(child))yield return descendant;}}
        static double Luminance(Color c){Func<byte,double> linear=v=>{double s=v/255.0;return s<=.04045?s/12.92:Math.Pow((s+.055)/1.055,2.4);};return .2126*linear(c.R)+.7152*linear(c.G)+.0722*linear(c.B);}
        static double Contrast(Color a,Color b){double x=Luminance(a),y=Luminance(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);}
    }
}
