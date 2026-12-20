// GPL-3.0. Build-time artwork for the Windows executable.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static class AppIcon {
    static readonly int[] Sizes = {16, 20, 24, 32, 40, 48, 64, 96, 128, 256};

    static void Draw(Graphics g, int size) {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(size/256f, size/256f);
        using (var tile = new GraphicsPath()) {
            tile.AddArc(5,5,110,110,180,90);
            tile.AddArc(141,5,110,110,270,90);
            tile.AddArc(141,141,110,110,0,90);
            tile.AddArc(5,141,110,110,90,90);
            tile.CloseFigure();
            using (var body = new LinearGradientBrush(new Point(48,4),new Point(208,252),
                        Color.FromArgb(31,64,108),Color.FromArgb(4,13,36)))
                g.FillPath(body,tile);
            using (var rim = new Pen(Color.FromArgb(65,166,224,255),3))
                g.DrawPath(rim,tile);
        }
        g.TranslateTransform(128,128);
        using (var blade = new GraphicsPath())
        using (var fill = new LinearGradientBrush(new Point(-8,-100), new Point(17,-20),
                    Color.FromArgb(108,255,235),Color.FromArgb(17,139,255))) {
            blade.AddBezier(-12,-27, -44,-47, -52,-76, -40,-89);
            blade.AddBezier(-40,-89, -31,-100, 6,-106, 24,-99);
            blade.AddBezier(24,-99, 39,-93, 24,-77, 18,-62);
            blade.AddBezier(18,-62, 13,-51, 12,-38, 13,-27);
            blade.AddBezier(13,-27, 4,-30, -4,-30, -12,-27);
            blade.CloseFigure();
            for (int i=0;i<6;i++) {
                g.FillPath(fill,blade);
                g.RotateTransform(60);
            }
        }
        using (var hub = new LinearGradientBrush(new Point(0,-22), new Point(0,22),
                    Color.White,Color.FromArgb(166,238,255)))
            g.FillEllipse(hub,-21,-21,42,42);
    }

    // Use BGRA DIBs with an AND mask for small icons, PNG for the largest.
    static byte[] Encode(Bitmap b) {
        int n=b.Width;
        using (var stream=new MemoryStream())
        using (var w=new BinaryWriter(stream)) {
            if (n==256) {
                b.Save(stream,ImageFormat.Png);
            } else {
                w.Write(40); w.Write(n); w.Write(n*2);
                w.Write((short)1); w.Write((short)32);
                w.Write(0); w.Write(n*n*4);
                for(int i=0;i<4;i++)w.Write(0);
                int stride=((n+31)/32)*4;
                byte[] mask=new byte[stride*n];
                for(int row=0;row<n;row++) {
                    for(int x=0;x<n;x++) {
                        Color pixel=b.GetPixel(x,n-1-row);
                        w.Write(pixel.ToArgb());
                        if(pixel.A==0)mask[row*stride+x/8]|=(byte)(128>>(x%8));
                    }
                }
                w.Write(mask);
            }
            return stream.ToArray();
        }
    }

    static void Main(string[] args) {
        using (var art=new Bitmap(1024,1024))
        using (var output=new BinaryWriter(File.Create(args[0]))) {
            using (var g=Graphics.FromImage(art)) Draw(g,art.Width);
            output.Write((short)0); output.Write((short)1); output.Write((short)Sizes.Length);
            byte[][] blobs=new byte[Sizes.Length][];
            int offset=6+16*Sizes.Length;
            for(int i=0;i<Sizes.Length;i++) {
                int n=Sizes[i];
                using (var image=new Bitmap(n,n)) {
                    using (var g=Graphics.FromImage(image)) {
                        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                        g.DrawImage(art,0,0,n,n);
                    }
                    blobs[i]=Encode(image);
                }
                output.Write((byte)(n%256)); output.Write((byte)(n%256));
                output.Write((short)0); output.Write((short)1); output.Write((short)32);
                output.Write(blobs[i].Length); output.Write(offset);
                offset+=blobs[i].Length;
            }
            foreach(byte[] blob in blobs)output.Write(blob);
        }
    }
}
