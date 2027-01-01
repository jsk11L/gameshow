using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Threading;

namespace GameShow
{
    internal static class Paint
    {
        private static readonly Dictionary<string,Brush> Brushes = new Dictionary<string,Brush>();
        internal static Brush Color(string hex)
        {
            Brush brush;
            if (Brushes.TryGetValue(hex,out brush)) return brush;
            brush = (Brush)new BrushConverter().ConvertFromString(hex);
            brush.Freeze();
            Brushes.Add(hex,brush);
            return brush;
        }
        internal static readonly Brush Background=Color("#0c0c0f"), Panel=Color("#19191f"),
            Edge=Color("#37373f"), Pearl=Color("#f8f8f9"), Muted=Color("#acadb6"),
            Red=Color("#de1e2d"), Copper=Color("#ff4651"), Grain=Color("#22F9D3A6");
        private static readonly ControlTemplate Template = (ControlTemplate)XamlReader.Parse(@"
          <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
           <Border x:Name='frame' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' 
               BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='3' SnapsToDevicePixels='True'>
             <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'
               VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/>
           </Border>
           <ControlTemplate.Triggers>
             <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='frame' Property='BorderBrush' Value='#ff4651'/></Trigger>
             <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='frame' Property='BorderBrush' Value='#FFFFFF'/></Trigger>
             <Trigger Property='IsPressed' Value='True'><Setter TargetName='frame' Property='Opacity' Value='.73'/></Trigger>
             <Trigger Property='IsEnabled' Value='False'><Setter TargetName='frame' Property='Opacity' Value='.45'/></Trigger>
           </ControlTemplate.Triggers>
          </ControlTemplate>");
        private static readonly ControlTemplate ChipTemplate = (ControlTemplate)XamlReader.Parse(@"
          <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ToggleButton'>
            <Border x:Name='frame' CornerRadius='18' Background='#222228' BorderBrush='#686872' BorderThickness='2' Padding='{TemplateBinding Padding}'>
              <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='frame' Property='Background' Value='#3f1823'/><Setter TargetName='frame' Property='BorderBrush' Value='#ff6870'/></Trigger>
              <Trigger Property='IsChecked' Value='True'><Setter TargetName='frame' Property='Background' Value='#921d31'/><Setter TargetName='frame' Property='BorderBrush' Value='#ff6870'/></Trigger>
              <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='frame' Property='BorderBrush' Value='#ffffff'/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>");

        internal static ToggleButton Chip(string label,bool active)
        {
            var chip=new ToggleButton { Content=Text(label,13,Pearl,true),Template=ChipTemplate,IsChecked=active,
                MinHeight=34,Margin=new Thickness(0,0,7,6),Padding=new Thickness(13,4,13,4) };
            System.Windows.Automation.AutomationProperties.SetName(chip,label);
            return chip;
        }

        internal static TextBlock Text(string t,double size,Brush brush=null,bool bold=false)
        {
            return new TextBlock { Text=t, FontFamily=new FontFamily("Consolas"), FontSize=size, Foreground=brush??Pearl,
                FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal };
        }
        internal static Button Command(string label,Action action,bool primary=false)
        {
            var result = new Button {Content=Text(label,14,primary?Pearl:Muted,true), Template=Template,
                Background=primary?Red:Panel, BorderBrush=primary?Color("#ef2231"):Edge,
                BorderThickness=new Thickness(1), Padding=new Thickness(15,9,15,9), Cursor=Cursors.Hand};
            result.Click += (s,e) => action();
            return result;
        }
        internal static Button Tile(UIElement content,Action action)
        {
            var result = new Button { Content=content, Template=Template, Background=Panel, BorderBrush=Edge,
                BorderThickness=new Thickness(1), Padding=new Thickness(7),
                HorizontalContentAlignment=HorizontalAlignment.Stretch, VerticalContentAlignment=VerticalAlignment.Stretch, Cursor=Cursors.Hand };
            result.Click += (s,e)=>action();
            return result;
        }
        internal static TextBox Field(string value)
        {
            return new TextBox { Text=value, Background=Color("#111115"), Foreground=Pearl, BorderBrush=Edge,
                CaretBrush=Pearl, FontSize=14, Padding=new Thickness(10,8,10,8), VerticalContentAlignment=VerticalAlignment.Center };
        }
        internal static Border Line() {return new Border { Background=Edge, Height=1 };}
        internal static StackPanel Row()
        {
            return new StackPanel {Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Center};
        }
    }

    internal sealed class StrangeHeader : FrameworkElement
    {
        internal double Phase;
        protected override void OnRender(DrawingContext dc)
        {
            double w=ActualWidth,h=ActualHeight; if(w<1||h<1)return;
            dc.DrawRectangle(Paint.Background,null,new Rect(0,0,w,h));
            dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
            double left=w*.125, top=h*.48;
            var vertices=new Point[6];
            for(int i=0;i<6;i++)
            {
                double angle=Phase + i*Math.PI/3;
                vertices[i]=new Point(left+108*Math.Cos(angle),top+55*Math.Sin(angle));
            }
            for(int i=0;i<6;i++)
            {
                var face=new StreamGeometry();
                using(var geometry=face.Open())
                {
                    geometry.BeginFigure(new Point(left-18,top-71),true,true);
                    geometry.LineTo(vertices[i],true,false);
                    geometry.LineTo(vertices[(i+1)%6],true,false);
                }
                dc.DrawGeometry(Paint.Color(i%2==0?"#521622":"#241117"),new Pen(Paint.Copper,1),face);
            }
            double right=w*.84;
            for(int i=0;i<12;i++)
            {
                double y=top-46+i*9;
                double reach=88+20*Math.Sin(i*.6);
                dc.DrawLine(new Pen(Paint.Color("#67212d"),1),new Point(right-reach,y+27),new Point(right+reach,y-27));
            }
            double scan=right+Math.Sin(Phase*1.7+.8)*87;
            dc.DrawLine(new Pen(Paint.Copper,2),new Point(scan-20,top-55),new Point(scan+20,top+55));
            dc.DrawEllipse(Paint.Pearl,null,new Point(scan,top),3,3);
            dc.Pop();
            dc.DrawLine(new Pen(Paint.Red,1),new Point(0,h-1),new Point(w,h-1));
        }
    }

    internal sealed class Shelf : Window
    {
        private readonly List<Game> games;
        private readonly Profiles profiles;
        private readonly Artwork artwork=new Artwork();
        private DetailsCatalog details;
        private readonly MusicDeck music=new MusicDeck(EntryPoint.Fixture?null:Path.Combine(Game.Data,"Music"));
        private readonly PlaytimeStore playtime;
        private Dictionary<string,long> times=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Game,string> statuses=new Dictionary<Game,string>();
        private readonly WrapPanel covers=new WrapPanel { HorizontalAlignment=HorizontalAlignment.Center };
        private readonly TextBox search=Paint.Field("");
        private readonly TextBlock total=Paint.Text("",12,Paint.Muted);
        private readonly TextBlock notice=Paint.Text("",13,Paint.Pearl);
        private readonly Border overlay=new Border { Background=Paint.Panel, BorderBrush=Paint.Edge, BorderThickness=new Thickness(1), Padding=new Thickness(24), MaxWidth=1120, MaxHeight=680, Margin=new Thickness(24), Visibility=Visibility.Collapsed, VerticalAlignment=VerticalAlignment.Center };
        private readonly StackPanel panel=new StackPanel();
        private readonly StrangeHeader hero=new StrangeHeader();
        private readonly DispatcherTimer heartbeat=new DispatcherTimer { Interval=TimeSpan.FromSeconds(16) };
        private readonly DispatcherTimer motion=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(50) };
        private readonly System.Windows.Forms.NotifyIcon tray=new System.Windows.Forms.NotifyIcon();
        private readonly Random random=new Random();
        private readonly List<DispatcherTimer> effects=new List<DispatcherTimer>();
        private readonly StackPanel filterPanel=new StackPanel { Visibility=Visibility.Collapsed, MaxWidth=1120, Margin=new Thickness(16,0,16,14) };
        private Button filterButton;
        private IInputElement returnFocus;
        private Game activeDetail;
        private TextBlock logo;
        private string platform,genre;
        private string timeOrder;
        private bool onlyReady,closed,sessionActive,reduced;
        private bool closeAfterSession;
        private CancellationTokenSource sessionStop;
        private WindowState previousState;
        private bool resumeMusic;
        internal Button FixtureConfirm;
        internal bool TrayVisible { get { return tray.Visible; } }
        internal string LastSession;
        private bool SafeMode { get { return EntryPoint.Smoke||EntryPoint.Fixture||EntryPoint.Demo; } }
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
        internal Shelf(List<Game> games)
        {
            this.games=games;
            if(EntryPoint.Fixture)
                playtime=new PlaytimeStore(Path.Combine(Game.Data,"playtime-fixture-"+Guid.NewGuid().ToString("N")));
            else if(!SafeMode)
                playtime=new PlaytimeStore(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GameShow","Playtime"));
            reduced=EntryPoint.Reduced||!SystemParameters.ClientAreaAnimation;
            profiles=new Profiles(Path.Combine(Game.Data,SafeMode?"missing-safe-profile.tsv":"emuladores.tsv"));
            Title="GameShow"; Width=1440; Height=1000; MinWidth=1000; MinHeight=720;
            Background=Paint.Background; Foreground=Paint.Pearl; FontFamily=new FontFamily("Consolas"); UseLayoutRounding=true;
            SourceInitialized+=(s,e)=> {
                int dark=1;
                var handle=new WindowInteropHelper(this).Handle;
                if(DwmSetWindowAttribute(handle,20,ref dark,4)!=0) DwmSetWindowAttribute(handle,19,ref dark,4);
            };
            using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("GameShow.Icon"))
            {
                if(stream!=null)
                {
                    byte[] data; using(var buffer=new MemoryStream()){stream.CopyTo(buffer);data=buffer.ToArray();}
                    using(var ms=new MemoryStream(data)) Icon=new IconBitmapDecoder(ms,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames.First(frame=>frame.PixelWidth==32);
                    using(var ms=new MemoryStream(data)) using(var icon=new System.Drawing.Icon(ms)) tray.Icon=(System.Drawing.Icon)icon.Clone();
                }
            }
            tray.Text="GameShow · restaurar"; tray.MouseClick+=(s,e)=> { if(e.Button==System.Windows.Forms.MouseButtons.Left) RestoreFromTray(); };
            var menu=new System.Windows.Forms.ContextMenuStrip(); menu.Items.Add("Restaurar",null,(s,e)=>RestoreFromTray()); tray.ContextMenuStrip=menu;
            Content=Build();
            heartbeat.Tick+=(s,e)=>Refresh(false); if(!SafeMode) heartbeat.Start();
            motion.Tick+=(s,e)=> { if(reduced)return; hero.Phase+=.018;hero.InvalidateVisual();logo.RenderTransform=new SkewTransform(Math.Sin(hero.Phase)*2,0); };
            if(!EntryPoint.Smoke)motion.Start();
            Closing+=(s,e)=> {
                if(!sessionActive)return;
                e.Cancel=true;closeAfterSession=true;sessionStop.Cancel();
            };
            Closed+=(s,e)=> {closed=true;heartbeat.Stop();motion.Stop();foreach(var timer in effects)timer.Stop();music.Dispose();tray.Visible=false;if(tray.Icon!=null)tray.Icon.Dispose();tray.Dispose();};
            PreviewKeyDown+=(s,e)=>e.Handled=HandleKey(e.Key,Keyboard.Modifiers)||e.Handled;
            Refresh();
        }
        private UIElement Build()
        {
            var outer=new DockPanel { Background=Paint.Background };
            var deck=music.Build();DockPanel.SetDock(deck,Dock.Bottom);outer.Children.Add(deck);
            var header=new DockPanel { LastChildFill=false, Margin=new Thickness(24,14,24,10) };
            var refresh=Paint.Command("⟳⟲",Refresh); refresh.ToolTip="Actualizar";System.Windows.Automation.AutomationProperties.SetName(refresh,"Actualizar");
            DockPanel.SetDock(refresh,Dock.Left);header.Children.Add(refresh);
            var configure=Paint.Command("Emuladores",OpenProfiles);DockPanel.SetDock(configure,Dock.Right);header.Children.Add(configure);
            if(EntryPoint.Fixture){var test=Paint.Command("Pruebas seguras",ShowFixtureMenu);DockPanel.SetDock(test,Dock.Right);header.Children.Add(test);}
            DockPanel.SetDock(header,Dock.Top);outer.Children.Add(header);
            notice.TextWrapping=TextWrapping.Wrap;notice.Margin=new Thickness(28,0,28,8);DockPanel.SetDock(notice,Dock.Top);outer.Children.Add(notice);
            var body=new Grid();outer.Children.Add(body);
            var scroll=new ScrollViewer { VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
            var main=new StackPanel { Margin=new Thickness(28,0,28,24) };
            var banner=new Grid { Height=205 };banner.Children.Add(hero);
            var center=new StackPanel { VerticalAlignment=VerticalAlignment.Center, HorizontalAlignment=HorizontalAlignment.Center };
            logo=Paint.Text("GΛME SHOW",64,Paint.Pearl,true);logo.FontFamily=new FontFamily("Impact");logo.HorizontalAlignment=HorizontalAlignment.Center;logo.RenderTransformOrigin=new Point(.5,.5);center.Children.Add(logo);
            total.HorizontalAlignment=HorizontalAlignment.Center;total.Margin=new Thickness(0,6,0,12);center.Children.Add(total);
            center.Children.Add(Paint.Command("Elegir un juego",Choose,true));banner.Children.Add(center);main.Children.Add(banner);
            var bar=Paint.Row();bar.Margin=new Thickness(0,18,0,12);
            var label=Paint.Text("Buscar",14);label.VerticalAlignment=VerticalAlignment.Center;label.Margin=new Thickness(0,0,12,0);bar.Children.Add(label);
            search.Width=420;search.ToolTip="Título, plataforma o género";System.Windows.Automation.AutomationProperties.SetName(search,"Buscar juegos");search.TextChanged+=(s,e)=>DrawGames();bar.Children.Add(search);
            filterButton=Paint.Command("Filtros ▾",ToggleFilters);filterButton.Margin=new Thickness(12,0,0,0);
            bar.Children.Add(filterButton);
            BuildFilters();main.Children.Add(bar);main.Children.Add(filterPanel);main.Children.Add(covers);scroll.Content=main;body.Children.Add(scroll);
            overlay.Child=new ScrollViewer { Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto };body.Children.Add(overlay);
            return outer;
        }
        private void ToggleFilters()
        {
            bool opening=filterPanel.Visibility!=Visibility.Visible;
            filterPanel.Visibility=opening?Visibility.Visible:Visibility.Collapsed;
            filterButton.Content=Paint.Text(opening?"Filtros ▴":"Filtros ▾",14,Paint.Pearl,true);
        }
        private void BuildFilters()
        {
            AddFilterGroup("Plataforma",games.Select(g=>g.Platform),value=>platform=value);
            AddFilterGroup("Género",games.Select(g=>g.Genre),value=>genre=value);
            AddFilterGroup("Orden",new[]{"Mayor tiempo","Menor tiempo"},value=>timeOrder=value,"Nombre");
            var options=new WrapPanel();filterPanel.Children.Add(options);
            if(!SafeMode)
            {
                var ready=Paint.Chip("Solo archivos localizados",onlyReady);
                ready.Click+=(s,e)=> {onlyReady=ready.IsChecked==true;DrawGames();};options.Children.Add(ready);
            }
            var reduce=Paint.Chip("Reducir movimiento",reduced);
            reduce.Click+=(s,e)=> {reduced=reduce.IsChecked==true;if(reduced){hero.Phase=0;hero.InvalidateVisual();logo.RenderTransform=Transform.Identity;}};
            options.Children.Add(reduce);
        }
        private void AddFilterGroup(string label,IEnumerable<string> options,Action<string> select,string defaultLabel="Todos")
        {
            var caption=Paint.Text(label,12,Paint.Muted,true);caption.Margin=new Thickness(0,0,0,4);filterPanel.Children.Add(caption);
            var row=new WrapPanel();filterPanel.Children.Add(row);
            foreach(string option in new string[]{null}.Concat(options.Distinct().OrderBy(value=>value)))
            {
                string value=option;
                var chip=Paint.Chip(value??defaultLabel,value==null);
                System.Windows.Automation.AutomationProperties.SetName(chip,label+": "+(value??defaultLabel));
                chip.Click+=(s,e)=> {
                    foreach(ToggleButton item in row.Children)item.IsChecked=item==chip;
                    select(value);DrawGames();
                };
                row.Children.Add(chip);
            }
        }
        private void Refresh() { Refresh(true); }

        private void Refresh(bool manual)
        {
            if(manual)
            {
                artwork.Clear();details=DetailsCatalog.Load(Path.Combine(Game.Data,"Details.tsv"));
                if(details.Error!=null)Tell(details.Error);
                else if(details.Ignored>0)Tell("Details.tsv: se omitieron filas inválidas o duplicadas.");
                ReadPlaytime();
            }
            bool changed=manual;
            foreach(var game in games)
            {
                string before;
                var status=SafeMode?"Solo nombres":game.Status(profiles);
                if(!statuses.TryGetValue(game,out before)||before!=status){statuses[game]=status;changed=true;}
            }
            if(!changed)return;
            total.Text=games.Count+" juegos / "+(SafeMode?"vista segura":statuses.Values.Count(s=>s==Detection.Ready)+" localizados");
            DrawGames();
            if(manual&&activeDetail!=null&&overlay.Visibility==Visibility.Visible)Details(activeDetail);
        }
        private List<Game> VisibleGames()
        {
            string key=Game.Normal(search.Text.Trim());
            var visible=games.Where(g=>(platform==null||g.Platform==platform)&&(genre==null||g.Genre==genre)&&
                (!onlyReady||statuses[g]==Detection.Ready)&&Game.Normal(g.Title+" "+g.Platform+" "+g.Genre).Contains(key));
            if(timeOrder!=null)visible=PlaytimeStore.Order(visible,times,timeOrder=="Mayor tiempo");
            return visible.ToList();
        }
        private void ReadPlaytime()
        {
            if(playtime==null||SafeMode)return;
            try {times=playtime.Totals();}
            catch(IOException error){Tell("No se pudo leer el tiempo de juego. "+error.Message);}
            catch(UnauthorizedAccessException error){Tell("No se pudo leer el tiempo de juego. "+error.Message);}
        }
        private void DrawGames()
        {
            if(statuses.Count==0)return;covers.Children.Clear();
            foreach(var game in VisibleGames())
            {
                var stack=new StackPanel();
                var poster=new Poster {Width=216,Height=324};poster.Show(game,artwork.Get(game));stack.Children.Add(poster);
                var name=Paint.Text(game.DisplayTitle,16,Paint.Pearl,true);
                name.TextWrapping=TextWrapping.Wrap;name.TextTrimming=TextTrimming.CharacterEllipsis;
                name.LineHeight=20;name.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
                name.Height=40;name.ToolTip=game.DisplayTitle;name.Margin=new Thickness(2,9,2,4);stack.Children.Add(name);
                stack.Children.Add(Paint.Text(game.Platform+" / "+game.Year,11,Paint.Muted));
                stack.Children.Add(Paint.Text(statuses[game],10,Paint.Muted));
                long duration;
                if(times.TryGetValue(game.Folder,out duration))stack.Children.Add(Paint.Text("Jugado: "+PlaytimeStore.Format(duration),11,Paint.Copper,true));
                else stack.Children.Add(new Border {Height=14});
                var card=Paint.Tile(stack,()=>Details(game));card.Width=232;card.Margin=new Thickness(6);
                card.ToolTip=game.DisplayTitle;System.Windows.Automation.AutomationProperties.SetName(card,game.DisplayTitle);covers.Children.Add(card);
            }
            if(covers.Children.Count==0)covers.Children.Add(Paint.Text("No hay coincidencias. Cambia la búsqueda o los filtros.",15,Paint.Muted));
        }
        private void BeginPanel(string title)
        {
            foreach(var timer in effects)timer.Stop();effects.Clear();
            activeDetail=null;
            if(overlay.Visibility!=Visibility.Visible)returnFocus=Keyboard.FocusedElement;
            panel.Children.Clear();overlay.Visibility=Visibility.Visible;
            var close=Paint.Command("Cerrar ×",ClosePanel);close.HorizontalAlignment=HorizontalAlignment.Right;panel.Children.Add(close);
            var heading=Paint.Text(title,25,Paint.Pearl,true);heading.TextWrapping=TextWrapping.Wrap;heading.Margin=new Thickness(0,10,0,12);panel.Children.Add(heading);
            close.Focus();
        }
        private void ClosePanel()
        {
            foreach(var timer in effects)timer.Stop();effects.Clear();
            overlay.Visibility=Visibility.Collapsed;
            activeDetail=null;
            if(returnFocus!=null)Keyboard.Focus(returnFocus);
            returnFocus=null;
        }
        private bool HandleKey(Key key,ModifierKeys modifiers)
        {
            if(key==Key.F5){Refresh();return true;}
            if(key==Key.F&&modifiers==ModifierKeys.Control){search.Focus();search.SelectAll();return true;}
            if(key!=Key.Escape)return false;
            if(music.CloseSelector())return true;
            if(overlay.Visibility==Visibility.Visible){ClosePanel();return true;}
            if(filterPanel.Visibility==Visibility.Visible){ToggleFilters();filterButton.Focus();return true;}
            return false;
        }
        private void Tell(string text) {notice.Text=text;}
        private void Details(Game game)
        {
            BeginPanel(game.DisplayTitle);
            activeDetail=game;
            var row=new DockPanel();var poster=new Poster { Width=190,Height=285,Margin=new Thickness(0,0,24,0) };poster.Show(game,artwork.Get(game));DockPanel.SetDock(poster,Dock.Left);row.Children.Add(poster);
            var copy=new StackPanel();copy.Children.Add(Paint.Text(game.Platform+" / "+game.Genre+" / "+game.Year,14,Paint.Muted));
            var info=details.For(game.Folder);
            AddFact(copy,"Descripción",info.Description,null);
            AddFact(copy,"Metascore",info.Score==null?null:info.Score+" / 100",info.ScoreSource,true);
            AddFact(copy,"Controles",info.Controls,info.ControlsSource,true);
            long duration;
            if(times.TryGetValue(game.Folder,out duration))AddFact(copy,"Tiempo de juego",PlaytimeStore.Format(duration),null);
            if(!SafeMode)AddFact(copy,"Archivos locales",game.Detect(profiles).Detail,null);
            var play=Paint.Command("Jugar",()=>Prepare(game),true);play.HorizontalAlignment=HorizontalAlignment.Left;
            if(SafeMode)play.ToolTip="Lanzamiento desactivado en vista segura";
            copy.Children.Add(play);row.Children.Add(copy);panel.Children.Add(row);
        }
        private void AddFact(Panel target,string title,string value,string source,bool showSource=false)
        {
            var label=Paint.Text(title,12,Paint.Muted,true);label.Margin=new Thickness(0,10,0,4);target.Children.Add(label);
            var text=Paint.Text(string.IsNullOrEmpty(value)?"Sin verificar":value,14,Paint.Pearl);text.TextWrapping=TextWrapping.Wrap;target.Children.Add(text);
            if(!showSource)return;
            var attribution=Paint.Text("",12,Paint.Muted);attribution.TextWrapping=TextWrapping.Wrap;attribution.Margin=new Thickness(0,4,0,4);
            attribution.Inlines.Add("Fuente / ");
            Uri uri=GameDetails.SourceLink(source);
            if(uri==null)attribution.Inlines.Add(string.IsNullOrEmpty(source)?"Sin verificar":source);
            else
            {
                var link=new Hyperlink(new Run(uri.Host)) { Foreground=Paint.Copper,ToolTip=uri.AbsoluteUri };
                link.Click+=(s,e)=> {
                    try {Process.Start(new ProcessStartInfo(uri.AbsoluteUri) {UseShellExecute=true});}
                    catch(Exception error){Tell("No se pudo abrir la fuente. "+error.Message);}
                };
                attribution.Inlines.Add(link);
            }
            target.Children.Add(attribution);
        }
        private void OpenProfiles()
        {
            BeginPanel("Emuladores");panel.Children.Add(Paint.Text("Pega rutas locales .exe y argumentos. {juego} indica el medio.",13,Paint.Muted));
            var exes=new List<TextBox>();var args=new List<TextBox>();
            foreach(var profile in profiles.All)
            {
                panel.Children.Add(Paint.Text(profile.Name+" / "+profile.Platforms,15,Paint.Pearl,true));
                var exe=Paint.Field(profile.Exe);exe.ToolTip="Ruta "+profile.Name;System.Windows.Automation.AutomationProperties.SetName(exe,"Ruta "+profile.Name);exes.Add(exe);panel.Children.Add(exe);
                var arg=Paint.Field(profile.Args);System.Windows.Automation.AutomationProperties.SetName(arg,"Argumentos "+profile.Name);args.Add(arg);panel.Children.Add(arg);
            }
            panel.Children.Add(Paint.Command("Guardar",()=> {try {if(SafeMode){Tell("Vista segura: no se guardaron perfiles.");return;}profiles.Save(exes.Select(x=>x.Text.Trim()).ToArray(),args.Select(x=>x.Text.Trim()).ToArray());overlay.Visibility=Visibility.Collapsed;Refresh();Tell("Perfiles guardados.");}catch(Exception ex){Tell(ex.Message);}},true));
        }
        private void Prepare(Game game)
        {
            if(SafeMode){Tell("Vista segura: lanzamiento de juegos desactivado.");return;}
            var spec=game.Launch(profiles);if(spec==null){Tell("No se localizó un lanzamiento válido.");return;}
            if(!EntryPoint.AllowLaunch){Tell(spec.Exe+" "+spec.Args+" / previsualización, sin ejecutar.");return;}
            BeginPanel("¿Lanzar "+game.DisplayTitle+"?");
            var text=Paint.Text("Se pausará la música y GameShow quedará en la bandeja. Volverá al finalizar la sesión; también puedes restaurarlo desde su icono.",15);text.TextWrapping=TextWrapping.Wrap;panel.Children.Add(text);
            panel.Children.Add(Paint.Command("Confirmar lanzamiento",async()=> {var current=game.Launch(profiles);if(current==null){Tell("Los archivos cambiaron.");return;}await StartSession(current.StartInfo(),TimeSpan.FromHours(12),game.Folder);},true));
            panel.Children.Add(Paint.Command("Cancelar",ClosePanel));
        }
        private void HideToTray()
        {
            previousState=WindowState;ShowInTaskbar=false;tray.Visible=true;WindowState=WindowState.Minimized;Hide();
        }
        internal void RestoreFromTray()
        {
            if(closed)return;Show();ShowInTaskbar=true;WindowState=previousState==WindowState.Minimized?WindowState.Normal:previousState;tray.Visible=false;Activate();
        }
        internal async Task StartSession(ProcessStartInfo spec,TimeSpan timeout,string folder)
        {
            if(sessionActive){Tell("Ya hay una sesión en seguimiento.");return;}
            sessionStop=new CancellationTokenSource();
            var id=Guid.NewGuid();
            string storageError=null;
            sessionActive=true;resumeMusic=music.Playing;music.Pause();ClosePanel();HideToTray();
            try
            {
                LastSession=await Task.Run(()=>new GameSession().Run(spec,timeout,sessionStop.Token,elapsed=> {
                    if(playtime==null)return true;
                    try {playtime.Record(id,folder,elapsed);storageError=null;return true;}
                    catch(IOException error){storageError=error.Message;return false;}
                    catch(UnauthorizedAccessException error){storageError=error.Message;return false;}
                },EntryPoint.Fixture?(Func<bool>)(()=>true):null));
            }
            catch(Exception error){LastSession="No se pudo iniciar: "+error.Message;}
            finally
            {
                sessionActive=false;sessionStop.Dispose();sessionStop=null;
                if(!closed)
                {
                    if(closeAfterSession)Close();
                    else
                    {
                        RestoreFromTray();
                        if(resumeMusic)music.Play();
                        Tell(LastSession+(storageError==null?"":" No se pudo guardar el tiempo. "+storageError));
                        ReadPlaytime();DrawGames();
                    }
                }
            }
        }
        internal void PrepareFixture(string mode)
        {
            BeginPanel("Prueba segura / "+mode);
            string fixture=Path.Combine(Game.Data,"GameShow.ProcessFixture.exe");
            var spec=new ProcessStartInfo(mode=="error"?Path.Combine(Game.Data,"missing-ui-fixture.exe"):fixture,mode) {UseShellExecute=false,WorkingDirectory=Game.Data};
            FixtureConfirm=Paint.Command("Confirmar fixture",async()=>await StartSession(spec,mode=="timeout"?TimeSpan.FromMilliseconds(100):TimeSpan.FromSeconds(8),"fixture-"+mode),true);
            panel.Children.Add(FixtureConfirm);
        }
        internal void ShowFixtureMenu()
        {
            BeginPanel("Pruebas seguras / sin juegos ni audio");
            var fixtureTimes=playtime.Totals();
            foreach(string mode in new[]{"parent","short","error","timeout"})
            {
                string value=mode;long duration;
                string label=fixtureTimes.TryGetValue("fixture-"+mode,out duration)?mode+" / "+PlaytimeStore.Format(duration):mode;
                panel.Children.Add(Paint.Command(label,()=>PrepareFixture(value)));
            }
        }
        internal void Capture(string path,int width=1440)
        {
            var content=(FrameworkElement)Content;
            content.Measure(new Size(width,1000));content.Arrange(new Rect(0,0,width,1000));content.UpdateLayout();
            var bitmap=new RenderTargetBitmap(width*3/2,1500,144,144,PixelFormats.Pbgra32);bitmap.Render(content);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using(var file=File.Create(path))encoder.Save(file);
        }

        internal void CaptureSuite(string folder)
        {
            Game game=string.IsNullOrEmpty(folder)?games.FirstOrDefault():games.FirstOrDefault(g=>g.Folder.Equals(folder,StringComparison.OrdinalIgnoreCase));
            if(game==null)throw new FormatException("La captura requiere una entrada del catálogo. Revisa --capture-folder.");
            Capture(Path.Combine(Game.Data,"GameShow-smoke.png"));
            Capture(Path.Combine(Game.Data,"GameShow-tiles-narrow.png"),1040);
            music.ShowSelector(true,false);Capture(Path.Combine(Game.Data,"GameShow-tracks.png"));music.ShowSelector(false,false);
            ToggleFilters();Capture(Path.Combine(Game.Data,"GameShow-filters.png"));ToggleFilters();
            Details(game);Capture(Path.Combine(Game.Data,"GameShow-details.png"));
            var selection=new Selection(games,21,new Random(5));
            var render=BuildSelection(selection);
            render(selection.Position(.45));Capture(Path.Combine(Game.Data,"GameShow-selection.png"));
            render(selection.Stop);Capture(Path.Combine(Game.Data,"GameShow-reveal.png"));
        }

        private void Choose()
        {
            var eligible=VisibleGames().Where(g=>SafeMode||statuses[g]==Detection.Ready).ToList();
            if(eligible.Count==0){Tell("No hay juegos elegibles con estos filtros.");return;}

            int stop=random.Next(19,26);
            var selection=new Selection(eligible,stop,new Random(random.Next()));
            var render=BuildSelection(selection);
            if(reduced){render(stop);return;}

            var time=Stopwatch.StartNew();
            var timer=new DispatcherTimer(DispatcherPriority.Render) {Interval=TimeSpan.FromMilliseconds(16)};
            effects.Add(timer);
            timer.Tick+=(s,e)=> {
                double progress=reduced?1:Math.Min(1,time.Elapsed.TotalMilliseconds/Selection.DurationMs);
                render(selection.Position(progress));
                if(progress==1)timer.Stop();
            };
            render(Selection.Start);timer.Start();
        }

        private Action<double> BuildSelection(Selection selection)
        {
            BeginPanel("Tu próxima partida");
            var viewport=new Grid { Height=222,ClipToBounds=true };
            var canvas=new Canvas();viewport.Children.Add(canvas);panel.Children.Add(viewport);
            var title=Paint.Text("Descubriendo la colección…",19,Paint.Pearl,true);
            title.TextWrapping=TextWrapping.Wrap;title.Margin=new Thickness(0,8,0,10);panel.Children.Add(title);
            var winner=selection.VisibleAt(selection.Stop,selection.Stop);
            var open=Paint.Command("Ver juego",()=>Details(winner),true);
            open.Visibility=Visibility.Collapsed;open.HorizontalAlignment=HorizontalAlignment.Left;panel.Children.Add(open);

            int current=-1;
            double position=Selection.Start;
            Action layout=()=> {
                if(viewport.ActualWidth<=0)return;
                double width=viewport.ActualWidth/7;
                for(int slot=0;slot<canvas.Children.Count;slot++)
                {
                    var card=(Border)canvas.Children[slot];
                    card.Width=width-8;
                    Canvas.SetLeft(card,(slot-(position-current))*width+4);
                }
            };
            viewport.SizeChanged+=(s,e)=>layout();
            return next=> {
                position=next;
                int index=(int)Math.Floor(position);
                if(index!=current)
                {
                    current=index;canvas.Children.Clear();
                    for(int offset=-3;offset<=4;offset++)
                    {
                        Game game=selection.VisibleAt(index+offset,index);
                        var box=new StackPanel {Margin=new Thickness(4)};
                        if(game==null)
                        {
                            var mystery=Paint.Text("?",58,Paint.Copper,true);
                            mystery.HorizontalAlignment=HorizontalAlignment.Center;mystery.VerticalAlignment=VerticalAlignment.Center;
                            box.Children.Add(new Border {Height=174,Background=Paint.Background,Child=mystery});
                            box.Children.Add(Paint.Text("Por descubrir",10,Paint.Muted));
                        }
                        else
                        {
                            var poster=new Poster {Height=174};poster.Show(game,artwork.Get(game));box.Children.Add(poster);
                            var label=Paint.Text(game.DisplayTitle,10);label.TextTrimming=TextTrimming.CharacterEllipsis;label.ToolTip=game.DisplayTitle;box.Children.Add(label);
                        }
                        canvas.Children.Add(new Border {Height=207,BorderBrush=offset==0?Paint.Copper:Paint.Edge,
                            BorderThickness=new Thickness(offset==0?2:1),Background=Paint.Panel,Child=box,ClipToBounds=true});
                    }
                }
                layout();
                if(index==selection.Stop)
                {
                    title.Text=winner.DisplayTitle;
                    open.Visibility=Visibility.Visible;
                }
            };
        }

        internal async Task RunUiFixtures()
        {
            try
            {
                if(Title!="GameShow"||Icon==null||tray.Icon==null)throw new Exception("Window title or icon missing");
                music.CheckSelectorFixture(this);
                search.Text="synthetic-no-match";if(covers.Children.Count!=1||!(covers.Children[0] is TextBlock))throw new Exception("Search empty state failed");search.Text="";
                if(!HandleKey(Key.F,ModifierKeys.Control))throw new Exception("Search keyboard shortcut failed");
                filterButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(filterPanel.Visibility!=Visibility.Visible || !filterPanel.Children.OfType<WrapPanel>().Any(p=>p.Children.OfType<ToggleButton>().Any()))throw new Exception("Filter chips missing");
                SendEscape();
                if(filterPanel.Visibility==Visibility.Visible)throw new Exception("Escape did not close filters");
                ((Button)covers.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var info=panel.Children.OfType<DockPanel>().Single().Children.OfType<StackPanel>().Single();
                if(!info.Children.OfType<TextBlock>().Any(t=>t.Text=="Controles")||!IsVisible)throw new Exception("Non-modal detail panel missing");
                SendEscape();
                if(overlay.Visibility!=Visibility.Collapsed)throw new Exception("Escape did not close details");
                reduced=true;Choose();
                var reel=panel.Children.OfType<Grid>().Single().Children.OfType<Canvas>().Single();
                if(reel.Children.Count!=8||!panel.Children.OfType<Button>().Any(b=>b.Visibility==Visibility.Visible&&((TextBlock)b.Content).Text=="Ver juego"))throw new Exception("Reduced selection failed");
                ClosePanel();
                reduced=false;Choose();
                var reveal=panel.Children.OfType<Button>().Single(b=>((TextBlock)b.Content).Text=="Ver juego");
                if(reveal.Visibility==Visibility.Visible)throw new Exception("Selection revealed before animation");
                var spinClock=Stopwatch.StartNew();
                while(reveal.Visibility!=Visibility.Visible&&spinClock.Elapsed.TotalSeconds<7)await Task.Delay(50);
                if(reveal.Visibility!=Visibility.Visible)throw new Exception("Animated selection did not stop");
                var finalCards=panel.Children.OfType<Grid>().Single().Children.OfType<Canvas>().Single().Children;
                for(int index=4;index<finalCards.Count;index++)
                    if(((StackPanel)((Border)finalCards[index]).Child).Children.OfType<Poster>().Any())throw new Exception("A future card was revealed at the stop");
                ClosePanel();
                foreach(string mode in new[]{"parent","short","error","timeout"})
                {
                    PrepareFixture(mode);FixtureConfirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if(!TrayVisible||ShowInTaskbar||IsVisible)throw new Exception("Tray transition failed: "+mode);
                    if(mode=="parent")
                    {
                        var click=typeof(System.Windows.Forms.NotifyIcon).GetMethod("OnMouseClick",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                        if(click==null)throw new Exception("Tray click event unavailable");
                        click.Invoke(tray,new object[]{new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left,1,0,0,0)});
                        if(TrayVisible||!ShowInTaskbar||!IsVisible)throw new Exception("Tray click restore failed");
                    }
                    var watch=Stopwatch.StartNew();
                    while(sessionActive&&watch.Elapsed.TotalSeconds<10)await Task.Delay(50);
                    if(sessionActive||TrayVisible||!ShowInTaskbar||!IsVisible)throw new Exception("Restore failed: "+mode);
                    if(mode=="error"&&!LastSession.StartsWith("No se pudo iniciar"))throw new Exception("Launch error missing");
                    if(mode=="short"&&!LastSession.Contains("temprana"))throw new Exception("Early exit missing");
                    if(mode=="timeout"&&!LastSession.Contains("agotado"))throw new Exception("Timeout missing");
                }
                await Task.Delay(700);
                string marker=Path.Combine(Game.Data,"fixture-completed.tmp");if(File.Exists(marker))File.Delete(marker);
                var fixtureTimes=playtime.Totals();
                if(fixtureTimes.Count!=1||!fixtureTimes.ContainsKey("fixture-parent"))throw new Exception("Only the confirmed fixture tree can log playtime.");
                if(times.Count!=0)throw new Exception("Synthetic time leaked into the catalog.");
                ShowFixtureMenu();Capture(Path.Combine(Game.Data,"GameShow-playtime-fixture.png"));
                File.WriteAllText(Path.Combine(Game.Data,"ui-fixture.result"),"PASS: real entry point, title and icons, search, keyboard, track selector, filters, details, selection, tray, child, early exit, error, timeout and isolated playtime. No games or audio.");
            }
            catch(Exception error){File.WriteAllText(Path.Combine(Game.Data,"ui-fixture.result"),"FAIL: "+error);Environment.ExitCode=1;}
            finally{Close();}
        }
        private void SendEscape()
        {
            var key=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this),Environment.TickCount,Key.Escape) {RoutedEvent=Keyboard.PreviewKeyDownEvent};
            RaiseEvent(key);
            if(!key.Handled)throw new Exception("Escape key event was not handled");
        }
    }
    internal static class EntryPoint
    {
        internal static bool AllowLaunch,Smoke,Fixture,Reduced,UiTest;
        internal static bool Demo=true;
        [STAThread]
        private static void Main(string[] args)
        {
            try
            {
                string captureFolder=null;
                for(int i=0;i<args.Length;i++)
                {
                    string arg=args[i];
                    if(arg=="--enable-launch")AllowLaunch=true;
                    else if(arg=="--smoke-test")Smoke=true;
                    else if(arg=="--fixture-ui")Fixture=true;
                    else if(arg=="--ui-fixture-test"){Fixture=true;UiTest=true;}
                    else if(arg=="--reduced-motion")Reduced=true;
                    else if(arg=="--capture-folder" && i+1<args.Length)captureFolder=args[++i];
                    else if(arg=="--library-root" && i+1<args.Length){Game.Root=SafePath.Absolute(args[++i]);Demo=false;}
                    else throw new FormatException("Usage: --smoke-test | --fixture-ui | --ui-fixture-test | --enable-launch | --reduced-motion | --library-root path");
                }
                if(Smoke||Fixture||Demo)AllowLaunch=false;
                var games=Game.Load();
                if(Smoke||Fixture||Demo) {Game.Root=Path.Combine(Game.Data,"safe-unused-game-root");Game.Files=new NoLibraryFiles();}
                var app=new Application();var window=new Shelf(games);
                if(Smoke)
                {
                    window.CaptureSuite(captureFolder);
                    window.Close();app.Shutdown();return;
                }
                if(Fixture&&!UiTest)window.Loaded+=(s,e)=>window.ShowFixtureMenu();
                if(UiTest){window.ShowActivated=false;window.Left=-30000;window.Top=-30000;window.Loaded+=async(s,e)=>await window.RunUiFixtures();}
                app.Run(window);
            }
            catch(Exception error)
            {
                File.WriteAllText(Path.Combine(Game.Data,"startup.error"),error.ToString());Environment.ExitCode=1;
            }
        }
    }
    internal sealed class NoLibraryFiles : IFiles
    {
        private readonly LocalFiles local=new LocalFiles();
        public FileAttributes? Attributes(string path)
        {
            if(path.StartsWith(Game.Root,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Safe mode attempted a game-library probe.");
            return local.Attributes(path);
        }
        public long Length(string path)
        {
            if(path.StartsWith(Game.Root,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Safe mode attempted a game-library read.");
            return local.Length(path);
        }
    }
}
