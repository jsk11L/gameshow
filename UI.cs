using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading.Tasks;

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
            for(int side=0;side<2;side++)
            {
                double cx=side==0?w*.14:w*.86;
                for(int ring=0;ring<4;ring++)
                {
                    Point? previous=null;
                    for(int n=0;n<=72;n++)
                    {
                        double a=n*Math.PI/36, b=Phase+ring*.5;
                        double r=43+ring*13+12*Math.Cos(a*3+b);
                        double x=r*Math.Cos(a), y=r*Math.Sin(a);
                        var p=new Point(cx+x*Math.Cos(b)-y*.35*Math.Sin(b),h*.5+x*Math.Sin(b)*.3+y*.65);
                        if(previous.HasValue)dc.DrawLine(new Pen(Paint.Color(ring==1?"#f8f8f9":"#bbef2231"),ring==1?1.3:.8),previous.Value,p);
                        previous=p;
                    }
                }
            }
            dc.DrawLine(new Pen(Paint.Red,1),new Point(0,h-1),new Point(w,h-1));
        }
    }

    internal sealed class Shelf : Window
    {
        private readonly List<Game> games;
        private readonly Profiles profiles;
        private readonly Artwork artwork=new Artwork();
        private readonly MusicDeck music=new MusicDeck(Path.Combine(Game.Data,"Music"));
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
        private TextBlock logo;
        private string platform,genre;
        private bool onlyReady,closed,sessionActive,reduced;
        private WindowState previousState;
        private bool resumeMusic;
        internal Button FixtureConfirm;
        internal bool TrayVisible { get { return tray.Visible; } }
        internal string LastSession;
        private bool SafeMode { get { return EntryPoint.Smoke||EntryPoint.Fixture||EntryPoint.Demo; } }
        internal Shelf(List<Game> games)
        {
            this.games=games;
            reduced=EntryPoint.Reduced||!SystemParameters.ClientAreaAnimation;
            profiles=new Profiles(Path.Combine(Game.Data,SafeMode?"missing-safe-profile.tsv":"emuladores.tsv"));
            Title="GameShow / Local collection"; Width=1440; Height=1000; MinWidth=1000; MinHeight=720;
            Background=Paint.Background; Foreground=Paint.Pearl; FontFamily=new FontFamily("Consolas"); UseLayoutRounding=true;
            using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("GameShow.Icon"))
            {
                if(stream!=null)
                {
                    byte[] data; using(var buffer=new MemoryStream()){stream.CopyTo(buffer);data=buffer.ToArray();}
                    using(var ms=new MemoryStream(data)) Icon=BitmapFrame.Create(ms,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                    using(var ms=new MemoryStream(data)) using(var icon=new System.Drawing.Icon(ms)) tray.Icon=(System.Drawing.Icon)icon.Clone();
                }
            }
            tray.Text="GameShow · restaurar"; tray.MouseClick+=(s,e)=> { if(e.Button==System.Windows.Forms.MouseButtons.Left) RestoreFromTray(); };
            var menu=new System.Windows.Forms.ContextMenuStrip(); menu.Items.Add("Restaurar",null,(s,e)=>RestoreFromTray()); tray.ContextMenuStrip=menu;
            Content=Build();
            heartbeat.Tick+=(s,e)=>Refresh(); if(!SafeMode) heartbeat.Start();
            motion.Tick+=(s,e)=> { if(reduced)return; hero.Phase+=.018;hero.InvalidateVisual();logo.RenderTransform=new SkewTransform(Math.Sin(hero.Phase)*2,0); };
            if(!EntryPoint.Smoke)motion.Start();
            Closed+=(s,e)=> {closed=true;heartbeat.Stop();motion.Stop();foreach(var timer in effects)timer.Stop();music.Dispose();tray.Visible=false;if(tray.Icon!=null)tray.Icon.Dispose();tray.Dispose();};
            PreviewKeyDown+=(s,e)=> { if(e.Key==Key.F5){Refresh();e.Handled=true;} if(e.Key==Key.Escape)overlay.Visibility=Visibility.Collapsed;if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){search.Focus();search.SelectAll();e.Handled=true;} };
            Refresh();
        }
        private UIElement Build()
        {
            var outer=new DockPanel { Background=Paint.Background };
            var deck=music.Build();DockPanel.SetDock(deck,Dock.Bottom);outer.Children.Add(deck);
            var header=new DockPanel { Margin=new Thickness(24,14,24,10) };
            var refresh=Paint.Command("⟳⟲",Refresh); refresh.ToolTip="Actualizar";System.Windows.Automation.AutomationProperties.SetName(refresh,"Actualizar");
            DockPanel.SetDock(refresh,Dock.Left);header.Children.Add(refresh);
            var configure=Paint.Command("Emuladores",OpenProfiles);DockPanel.SetDock(configure,Dock.Right);header.Children.Add(configure);
            if(EntryPoint.Fixture){var test=Paint.Command("Pruebas seguras",ShowFixtureMenu);DockPanel.SetDock(test,Dock.Right);header.Children.Add(test);}
            var brand=Paint.Text("GameShow / Local collection",15,Paint.Pearl,true);brand.HorizontalAlignment=HorizontalAlignment.Center;brand.VerticalAlignment=VerticalAlignment.Center;header.Children.Add(brand);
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
            var filters=Paint.Command("Filtros ▾",()=>{});filters.Margin=new Thickness(12,0,0,0);
            filters.Click+=(s,e)=>OpenFilters(filters);bar.Children.Add(filters);
            main.Children.Add(bar);main.Children.Add(covers);scroll.Content=main;body.Children.Add(scroll);
            overlay.Child=new ScrollViewer { Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto };body.Children.Add(overlay);
            return outer;
        }
        private void OpenFilters(Button owner)
        {
            var menu=new ContextMenu { Background=Paint.Panel,Foreground=Paint.Pearl };
            var platforms=new MenuItem { Header="Plataforma" };menu.Items.Add(platforms);
            foreach(string option in new[]{"Todas"}.Concat(games.Select(g=>g.Platform).Distinct().OrderBy(x=>x)))
            {
                string value=option;var item=new MenuItem { Header=value,IsCheckable=true,IsChecked=(platform??"Todas")==value };
                item.Click+=(s,e)=> {platform=value=="Todas"?null:value;DrawGames();};platforms.Items.Add(item);
            }
            var genres=new MenuItem { Header="Género" };menu.Items.Add(genres);
            foreach(string option in new[]{"Todos"}.Concat(games.Select(g=>g.Genre).Distinct().OrderBy(x=>x)))
            {
                string value=option;var item=new MenuItem { Header=value,IsCheckable=true,IsChecked=(genre??"Todos")==value };
                item.Click+=(s,e)=> {genre=value=="Todos"?null:value;DrawGames();};genres.Items.Add(item);
            }
            var ready=new MenuItem { Header="Solo archivos localizados",IsCheckable=true,IsChecked=onlyReady };ready.Click+=(s,e)=> {onlyReady=ready.IsChecked;DrawGames();};menu.Items.Add(ready);
            var reduce=new MenuItem { Header="Reducir movimiento",IsCheckable=true,IsChecked=reduced };reduce.Click+=(s,e)=> {reduced=reduce.IsChecked;if(reduced){hero.Phase=0;hero.InvalidateVisual();logo.RenderTransform=Transform.Identity;}};menu.Items.Add(reduce);
            menu.PlacementTarget=owner;menu.IsOpen=true;
        }
        private void Refresh()
        {
            foreach(var game in games)statuses[game]=SafeMode?"Solo nombres":game.Status(profiles);
            total.Text=games.Count+" juegos / "+(SafeMode?"vista segura":statuses.Values.Count(s=>s==Detection.Ready)+" localizados");
            DrawGames();
        }
        private List<Game> VisibleGames()
        {
            string key=Game.Normal(search.Text.Trim());
            return games.Where(g=>(platform==null||g.Platform==platform)&&(genre==null||g.Genre==genre)&&(!onlyReady||statuses[g]==Detection.Ready)&&Game.Normal(g.Title+" "+g.Platform+" "+g.Genre).Contains(key)).ToList();
        }
        private void DrawGames()
        {
            if(statuses.Count==0)return;covers.Children.Clear();
            foreach(var game in VisibleGames())
            {
                var stack=new StackPanel();
                var poster=new Poster {Height=215};poster.Show(game,artwork.Get(game));stack.Children.Add(poster);
                var name=Paint.Text(game.Title,14,Paint.Pearl,true);name.TextTrimming=TextTrimming.CharacterEllipsis;name.ToolTip=game.Title;name.Margin=new Thickness(2,9,2,4);stack.Children.Add(name);
                stack.Children.Add(Paint.Text(game.Platform+" / "+game.Year,11,Paint.Muted));
                stack.Children.Add(Paint.Text(statuses[game],10,Paint.Muted));
                var card=Paint.Tile(stack,()=>Details(game));card.Width=174;card.Margin=new Thickness(6);card.ToolTip=game.Title;System.Windows.Automation.AutomationProperties.SetName(card,game.Title);covers.Children.Add(card);
            }
            if(covers.Children.Count==0)covers.Children.Add(Paint.Text("No hay coincidencias. Cambia la búsqueda o los filtros.",15,Paint.Muted));
        }
        private void BeginPanel(string title)
        {
            foreach(var timer in effects)timer.Stop();effects.Clear();
            panel.Children.Clear();overlay.Visibility=Visibility.Visible;
            var close=Paint.Command("Cerrar ×",()=>overlay.Visibility=Visibility.Collapsed);close.HorizontalAlignment=HorizontalAlignment.Right;panel.Children.Add(close);
            var heading=Paint.Text(title,25,Paint.Pearl,true);heading.TextWrapping=TextWrapping.Wrap;heading.Margin=new Thickness(0,10,0,12);panel.Children.Add(heading);
        }
        private void Tell(string text) {notice.Text=text;}
        private void Details(Game game)
        {
            BeginPanel(game.Title);
            var row=new DockPanel();var poster=new Poster { Width=190,Height=280,Margin=new Thickness(0,0,24,0) };poster.Show(game,artwork.Get(game));DockPanel.SetDock(poster,Dock.Left);row.Children.Add(poster);
            var copy=new StackPanel();copy.Children.Add(Paint.Text(game.Platform+" / "+game.Genre+" / "+game.Year,14,Paint.Muted));
            var detail=Paint.Text(SafeMode?"Vista segura: no se consultan archivos del juego.":game.Detect(profiles).Detail,14,Paint.Pearl);detail.TextWrapping=TextWrapping.Wrap;detail.Margin=new Thickness(0,16,0,16);copy.Children.Add(detail);
            copy.Children.Add(Paint.Command(EntryPoint.AllowLaunch?"Preparar lanzamiento":"Ver comando",()=>Prepare(game),true));row.Children.Add(copy);panel.Children.Add(row);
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
            BeginPanel("¿Lanzar "+game.Title+"?");
            var text=Paint.Text("Se pausará la música y GameShow quedará en la bandeja. Volverá al finalizar la sesión; también puedes restaurarlo desde su icono.",15);text.TextWrapping=TextWrapping.Wrap;panel.Children.Add(text);
            panel.Children.Add(Paint.Command("Confirmar lanzamiento",async()=> {var current=game.Launch(profiles);if(current==null){Tell("Los archivos cambiaron.");return;}await StartSession(current.StartInfo(),TimeSpan.FromHours(12));},true));
            panel.Children.Add(Paint.Command("Cancelar",()=>overlay.Visibility=Visibility.Collapsed));
        }
        private void HideToTray()
        {
            previousState=WindowState;ShowInTaskbar=false;tray.Visible=true;WindowState=WindowState.Minimized;Hide();
        }
        internal void RestoreFromTray()
        {
            if(closed)return;Show();ShowInTaskbar=true;WindowState=previousState==WindowState.Minimized?WindowState.Normal:previousState;tray.Visible=false;Activate();
        }
        internal async Task StartSession(ProcessStartInfo spec,TimeSpan timeout)
        {
            if(sessionActive){Tell("Ya hay una sesión en seguimiento.");return;}
            sessionActive=true;resumeMusic=music.Playing;music.Pause();overlay.Visibility=Visibility.Collapsed;HideToTray();
            try {LastSession=await Task.Run(()=>new GameSession().Run(spec,timeout));}
            catch(Exception error){LastSession="No se pudo iniciar: "+error.Message;}
            finally {sessionActive=false;if(!closed){RestoreFromTray();if(resumeMusic)music.Play();Tell(LastSession);}}
        }
        internal void PrepareFixture(string mode)
        {
            BeginPanel("Prueba segura / "+mode);
            string fixture=Path.Combine(Game.Data,"GameShow.ProcessFixture.exe");
            var spec=new ProcessStartInfo(mode=="error"?Path.Combine(Game.Data,"missing-ui-fixture.exe"):fixture,mode) {UseShellExecute=false,WorkingDirectory=Game.Data};
            FixtureConfirm=Paint.Command("Confirmar fixture",async()=>await StartSession(spec,mode=="timeout"?TimeSpan.FromMilliseconds(100):TimeSpan.FromSeconds(8)),true);
            panel.Children.Add(FixtureConfirm);
        }
        internal void ShowFixtureMenu()
        {
            BeginPanel("Pruebas seguras / sin juegos ni audio");
            foreach(string mode in new[]{"parent","short","error","timeout"})
            {string value=mode;panel.Children.Add(Paint.Command(value,()=>PrepareFixture(value)));}
        }
        internal void Capture(string path,int selection)
        {
            if(selection>0){reduced=selection==2;Choose();}
            var content=(FrameworkElement)Content;content.Measure(new Size(1440,1000));content.Arrange(new Rect(0,0,1440,1000));content.UpdateLayout();
            var bitmap=new RenderTargetBitmap(2160,1500,144,144,PixelFormats.Pbgra32);bitmap.Render(content);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using(var file=File.Create(path))encoder.Save(file);
        }
        private void Choose()
        {
            var eligible=VisibleGames().Where(g=>SafeMode||statuses[g]==Detection.Ready).ToList();
            if(eligible.Count==0){Tell("No hay juegos elegibles con estos filtros.");return;}
            BeginPanel("Tu próxima partida");
            var reel=new UniformGrid {Columns=7,Height=230};panel.Children.Add(reel);
            Game winner=eligible[random.Next(eligible.Count)];
            var title=Paint.Text("Descubriendo la colección…",20,Paint.Pearl,true);title.TextWrapping=TextWrapping.Wrap;panel.Children.Add(title);
            var timer=new DispatcherTimer();effects.Add(timer);int step=0;
            Action<bool> draw=final=> {
                reel.Children.Clear();
                for(int i=0;i<7;i++)
                {
                    var box=new StackPanel {Margin=new Thickness(5)};
                    bool reveal=final||i<3;
                    if(reveal){var game=i==3&&final?winner:eligible[random.Next(eligible.Count)];var poster=new Poster {Height=180};poster.Show(game,artwork.Get(game));box.Children.Add(poster);var label=Paint.Text(game.Title,10,Paint.Pearl);label.TextTrimming=TextTrimming.CharacterEllipsis;label.ToolTip=game.Title;box.Children.Add(label);}
                    else {var mystery=Paint.Text("?",62,Paint.Red,true);mystery.HorizontalAlignment=HorizontalAlignment.Center;mystery.VerticalAlignment=VerticalAlignment.Center;box.Children.Add(new Border {Height=180,Background=Paint.Background,BorderBrush=Paint.Edge,BorderThickness=new Thickness(1),Child=mystery});box.Children.Add(Paint.Text("Por descubrir",10,Paint.Muted));}
                    reel.Children.Add(new Border {BorderBrush=i==3?Paint.Red:Paint.Edge,BorderThickness=new Thickness(i==3?2:0),Child=box});
                }
            };
            Action finish=()=> {timer.Stop();draw(true);title.Text=winner.Title;panel.Children.Add(Paint.Command("Ver juego",()=>Details(winner),true));};
            draw(false);
            if(reduced){finish();return;}
            timer.Interval=TimeSpan.FromMilliseconds(70);
            timer.Tick+=(s,e)=> {
                if(overlay.Visibility!=Visibility.Visible){timer.Stop();return;}
                if(++step>=20||reduced){finish();return;}
                draw(false);
                var slide=new TranslateTransform();reel.RenderTransform=slide;
                slide.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(-18,0,TimeSpan.FromMilliseconds(100)));
                timer.Interval=TimeSpan.FromMilliseconds(70+step*step*.9);
            };timer.Start();
        }
        internal async Task RunUiFixtures()
        {
            try
            {
                if(Icon==null||tray.Icon==null)throw new Exception("Window/tray icon missing");
                search.Text="synthetic-no-match";if(covers.Children.Count!=1||!(covers.Children[0] is TextBlock))throw new Exception("Search empty state failed");search.Text="";
                reduced=true;Choose();
                if(!panel.Children.OfType<UniformGrid>().Any(g=>g.Children.Count==7))throw new Exception("Seven-card reduced selection failed");
                overlay.Visibility=Visibility.Collapsed;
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
                File.WriteAllText(Path.Combine(Game.Data,"ui-fixture.result"),"PASS: real entry point, icons, search, seven-card reduced selection, internal confirmation, hidden window, tray click event, restoration, child, early exit, error and timeout. No games or audio.");
            }
            catch(Exception error){File.WriteAllText(Path.Combine(Game.Data,"ui-fixture.result"),"FAIL: "+error);Environment.ExitCode=1;}
            finally{Close();}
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
                for(int i=0;i<args.Length;i++)
                {
                    string arg=args[i];
                    if(arg=="--enable-launch")AllowLaunch=true;
                    else if(arg=="--smoke-test")Smoke=true;
                    else if(arg=="--fixture-ui")Fixture=true;
                    else if(arg=="--ui-fixture-test"){Fixture=true;UiTest=true;}
                    else if(arg=="--reduced-motion")Reduced=true;
                    else if(arg=="--library-root" && i+1<args.Length){Game.Root=SafePath.Absolute(args[++i]);Demo=false;}
                    else throw new FormatException("Usage: --smoke-test | --fixture-ui | --ui-fixture-test | --enable-launch | --reduced-motion | --library-root path");
                }
                if(Smoke||Fixture||Demo)AllowLaunch=false;
                var games=Game.Load();
                if(Smoke||Fixture||Demo) {Game.Root=Path.Combine(Game.Data,"safe-unused-game-root");Game.Files=new NoLibraryFiles();}
                var app=new Application();var window=new Shelf(games);
                if(Smoke)
                {
                    window.Capture(Path.Combine(Game.Data,"GameShow-smoke.png"),0);
                    window.Capture(Path.Combine(Game.Data,"GameShow-selection.png"),1);
                    window.Capture(Path.Combine(Game.Data,"GameShow-reveal.png"),2);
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
