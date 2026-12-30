using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static class IconBuilder {
    static void Main(string[] args) {
        int[] sizes={16,24,32,48,64,128,256};
        var images=new byte[sizes.Length][];
        for(int i=0;i<sizes.Length;i++){
            int size=sizes[i];
            using(var large=new Bitmap(size*4,size*4))using(var g=Graphics.FromImage(large)){
                g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Color.Transparent);
                DiskTrawler.Drawing.Box(g,new RectangleF(0,0,large.Width,large.Height),Color.FromArgb(37,41,45),large.Width*.2f);
                DiskTrawler.Drawing.Boat(g,new RectangleF(large.Width*.08f,large.Height*.06f,large.Width*.84f,large.Height*.84f),Color.FromArgb(139,175,192));
                using(var small=new Bitmap(size,size))using(var output=Graphics.FromImage(small))using(var stream=new MemoryStream()){
                    output.InterpolationMode=InterpolationMode.HighQualityBicubic;output.PixelOffsetMode=PixelOffsetMode.HighQuality;
                    output.DrawImage(large,new Rectangle(0,0,size,size));small.Save(stream,ImageFormat.Png);images[i]=stream.ToArray();
                }
            }
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[0])));
        using(var writer=new BinaryWriter(File.Create(args[0]))){
            writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);
            int offset=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++){
                writer.Write((byte)(sizes[i]==256?0:sizes[i]));writer.Write((byte)(sizes[i]==256?0:sizes[i]));writer.Write((byte)0);writer.Write((byte)0);
                writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(images[i].Length);writer.Write(offset);offset+=images[i].Length;
            }
            foreach(var bytes in images)writer.Write(bytes);
        }
    }
}
