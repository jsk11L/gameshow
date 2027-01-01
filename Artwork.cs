using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GameShow
{
    internal sealed class Artwork
    {
        private readonly string root;
        private readonly System.Collections.Generic.Dictionary<Game,ImageSource> cache = new System.Collections.Generic.Dictionary<Game,ImageSource>();
        internal Artwork() : this(Path.Combine(Game.Data,"Covers")) { }
        internal Artwork(string root) { this.root=root; }
        internal void Clear() { cache.Clear(); }
        internal ImageSource Get(Game game)
        {
            ImageSource image;
            if(!cache.TryGetValue(game,out image)) cache[game]=image=Read(game);
            return image;
        }
        private ImageSource Read(Game game)
        {
            ImageSource landscape=null;
            var keys=new System.Collections.Generic.List<string>();
            if(game.Platform=="PC"&&game.Steam!=""&&game.Steam.All(c=>c>='0'&&c<='9')) keys.Add(game.Steam);
            keys.Add(game.Art);
            foreach(string key in keys.Distinct())
            {
                if(string.IsNullOrWhiteSpace(key)||key.IndexOfAny(Path.GetInvalidFileNameChars())>=0||key=="."||key=="..") continue;
                foreach(string ext in new[]{".jpg",".png"})
                {
                    try
                    {
                        string path=SafePath.Under(root,key+ext);
                        if(!SafePath.FilePresent(path,new LocalFiles())||new FileInfo(path).Length>20000000) continue;
                        using(var file=File.OpenRead(path))
                        {
                            var image=new BitmapImage(); image.BeginInit(); image.CacheOption=BitmapCacheOption.OnLoad;
                            image.DecodePixelWidth=420; image.StreamSource=file; image.EndInit(); image.Freeze();
                            if(image.PixelHeight>=image.PixelWidth) return image;
                            if(landscape==null) landscape=image;
                        }
                    }
                    catch(IOException) { }
                    catch(UnauthorizedAccessException) { }
                    catch(FormatException) { }
                    catch(NotSupportedException) { }
                    catch(ArgumentException) { }
                }
            }
            return landscape;
        }
    }
    internal sealed class Poster : FrameworkElement
    {
        internal Game Game;
        internal ImageSource Art;
        internal void Show(Game game, ImageSource art) { Game = game; Art = art; InvalidateVisual(); }

        protected override void OnRender(DrawingContext dc)
        {
            var g = Game;
            double w = ActualWidth, h = ActualHeight;
            if (g == null || w <= 1 || h <= 1) return;
            var rect = new Rect(0,0,w,h);
            dc.PushClip(new RectangleGeometry(rect,3,3));
            if (Art != null)
            {
                dc.DrawRectangle(Paint.Color("#131316"),null,rect);
                double scale = Math.Min(w/Art.Width,h/Art.Height);
                double aw = Art.Width * scale, ah = Art.Height * scale;
                dc.DrawImage(Art,new Rect((w-aw)/2,(h-ah)/2,aw,ah));
            }
            else
            {
                DrawEdition(dc,g,w,h);
                dc.DrawRectangle(Paint.Background,null,new Rect(0,h-22,w,22));
                Put(dc,"Arte original · sin portada",w,h-18,Math.Max(7,w*.048),"Consolas",Paint.Muted,false);
            }
            dc.Pop();
        }

        private static void DrawEdition(DrawingContext dc,Game g,double w,double h)
        {
            int hash = 43;
            foreach (var ch in g.Folder) hash = unchecked(hash*31+ch);
            var random = new Random(hash & int.MaxValue);
            Color[] colors = {
                Color.FromRgb(165,25,43), Color.FromRgb(90,25,36), Color.FromRgb(190,30,46),
                Color.FromRgb(75,65,70), Color.FromRgb(115,28,44), Color.FromRgb(160,45,56)
            };
            Color accent = colors[random.Next(colors.Length)];
            dc.DrawRectangle(new LinearGradientBrush(accent,Color.FromRgb(12,12,15),68), null,new Rect(0,0,w,h));
            var spotlight = new RadialGradientBrush(Color.FromArgb(120,210,100,100),Color.FromArgb(0,40,14,16));
            spotlight.Center = new Point(.5,.32); spotlight.GradientOrigin = spotlight.Center;
            dc.DrawRectangle(spotlight,null,new Rect(0,0,w,h));
            for(int y=4;y<h;y+=5)
                for(int x=4;x<w;x+=5)
                    if(random.Next(5)==0) dc.DrawEllipse(Paint.Grain,null,new Point(x,y),.7,.7);
            double baseX=w*.5,baseY=h*.39;
            double unit=Math.Min(w,h)*.29;
            var ink = new Pen(Paint.Color("#70FFE0BF"),1.1);
            var shadow = new Pen(Paint.Color("#391B0D18"),6);
            int style = random.Next(4);
            for(int ring=1;ring<=5;ring++)
            {
                double rad=unit*(.37+ring*.24);
                if(style==0 || style==1)
                {
                    dc.PushTransform(new RotateTransform(style==0?27:-29,baseX,baseY));
                    dc.DrawEllipse(null,ink,new Point(baseX,baseY),rad,rad*.64);
                    dc.Pop();
                    if(style==1) dc.DrawEllipse(null,shadow,new Point(baseX,baseY),rad,rad);
                }
                else
                {
                    double angle=(style==2?0:24)+ring*11;
                    dc.PushTransform(new RotateTransform(angle,baseX,baseY));
                    dc.DrawRectangle(null,ink,new Rect(baseX-rad*.73,baseY-rad*.73,rad*1.46,rad*1.46));
                    dc.Pop();
                }
            }
            var mark = new StreamGeometry();
            using (var pen=mark.Open())
            {
                pen.BeginFigure(new Point(baseX,baseY-unit*.66),true,true);
                pen.LineTo(new Point(baseX+unit*.64,baseY),true,false);
                pen.LineTo(new Point(baseX,baseY+unit*.68),true,false);
                pen.LineTo(new Point(baseX-unit*.64,baseY),true,false);
            }
            dc.DrawGeometry(Paint.Color("#19231418"),ink,mark);
            var initials = String.Concat(g.Title.Split(new[]{' ',':','-'},StringSplitOptions.RemoveEmptyEntries)
                .Where(t => Char.IsLetterOrDigit(t[0])).Take(3).Select(t => Char.ToUpperInvariant(t[0])));
            Put(dc,initials,w,h*.4-unit*.29,unit*.55,"Bahnschrift SemiBold",Paint.Color("#F3F8FF"),false);
            dc.DrawRectangle(new LinearGradientBrush(Color.FromArgb(0,26,13,18),Color.FromArgb(244,29,16,21),90),
                null,new Rect(0,h*.43,w,h*.57));
            dc.DrawLine(new Pen(Paint.Color("#90EAB18B"),1),new Point(w*.39,h*.66),new Point(w*.61,h*.66));
            Put(dc,g.Platform,w,h*.75,Math.Max(7,w*.09),"Consolas",Paint.Pearl,false);
        }

        private static void Put(DrawingContext dc,string text,double width,double y,double font,string family,Brush brush,bool wrap)
        {
            var fmt = new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                new Typeface(family),font,brush,1.0);
            fmt.TextAlignment = TextAlignment.Center;
            fmt.MaxTextWidth = width*.86;
            fmt.MaxLineCount = wrap ? 3 : 1;
            fmt.Trimming = TextTrimming.CharacterEllipsis;
            dc.DrawText(fmt,new Point(width*.07,y));
        }
    }
}
