using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

internal static class IconBuilder
{
    private static byte[] Frame(int size)
    {
        using(var bitmap = new Bitmap(size,size,PixelFormat.Format32bppArgb))
        {
            using(var graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.ScaleTransform(size / 64f,size / 64f);
                graphics.Clear(Color.Transparent);
                using(var red = new SolidBrush(Color.FromArgb(239,34,49)))
                    graphics.FillPolygon(red,new[]{new Point(8,17),new Point(31,4),new Point(56,17),new Point(56,47),new Point(32,60),new Point(8,47)});
                using(var pen = new Pen(Color.FromArgb(248,248,249),6))
                {
                    graphics.DrawArc(pen,18,17,28,29,35,285);
                    graphics.DrawLine(pen,33,33,49,33);
                    graphics.DrawLine(pen,46,33,46,45);
                }
            }
            using(var memory = new MemoryStream())
            using(var frame = new BinaryWriter(memory))
            {
                // ICO stores the BGRA image and its monochrome transparency mask bottom-up.
                frame.Write(40);frame.Write(size);frame.Write(size * 2);frame.Write((short)1);frame.Write((short)32);
                for(int i=0;i<6;i++)frame.Write(0);
                for(int y=size-1;y>=0;y--)
                    for(int x=0;x<size;x++)frame.Write(bitmap.GetPixel(x,y).ToArgb());
                var mask = new byte[((size + 31) / 32) * 4];
                for(int y=size-1;y>=0;y--)
                {
                    System.Array.Clear(mask,0,mask.Length);
                    for(int x=0;x<size;x++)
                        if(bitmap.GetPixel(x,y).A==0)mask[x/8]|=(byte)(0x80>>(x%8));
                    frame.Write(mask);
                }
                return memory.ToArray();
            }
        }
    }

    private static void Main(string[] args)
    {
        int[] sizes = {16,24,32,48,64,128,256};
        var frames = System.Array.ConvertAll(sizes,Frame);
        using(var icon = new BinaryWriter(File.Create(args[0])))
        {
            icon.Write((short)0);icon.Write((short)1);icon.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for(int i=0;i<sizes.Length;i++)
            {
                byte dimension = (byte)(sizes[i]%256);
                icon.Write(dimension);icon.Write(dimension);icon.Write((short)0);
                icon.Write((short)1);icon.Write((short)32);icon.Write(frames[i].Length);icon.Write(offset);
                offset += frames[i].Length;
            }
            foreach(var frame in frames)icon.Write(frame);
        }
    }
}
