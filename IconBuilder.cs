using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
internal static class IconBuilder
{
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr handle);
    private static void Main(string[] args)
    {
        using(var bitmap=new Bitmap(64,64))
        {
            using(var g=Graphics.FromImage(bitmap))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias; g.Clear(Color.FromArgb(12,12,15));
                using(var red=new SolidBrush(Color.FromArgb(239,34,49))) g.FillPolygon(red,new[]{new Point(8,17),new Point(31,4),new Point(56,17),new Point(56,47),new Point(32,60),new Point(8,47)});
                using(var pen=new Pen(Color.FromArgb(248,248,249),6)) { g.DrawArc(pen,18,17,28,29,35,285); g.DrawLine(pen,33,33,49,33); g.DrawLine(pen,46,33,46,45); }
            }
            IntPtr handle=bitmap.GetHicon();
            try { using(var icon=Icon.FromHandle(handle)) using(var file=File.Create(args[0])) icon.Save(file); }
            finally { DestroyIcon(handle); }
        }
    }
}
