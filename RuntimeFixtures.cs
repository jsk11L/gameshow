using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GameShow
{
    internal static class RuntimeFixtures
    {
        private static void Check(bool value,string message) { if(!value) throw new Exception(message); }
        private static void CoverFixtures()
        {
            string root=Path.Combine(Game.Data,"cover-fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
            string jpg=Path.Combine(root,"123.jpg"),png=Path.Combine(root,"123.png"),named=Path.Combine(root,"Fixture art.jpg");
            try
            {
                var game=new Game("Example|Synthetic|PC|Test|Play.exe|Fixture art|123|2000||");var art=new Artwork(root);
                Check(art.Get(game)==null,"Missing cover fallback");
                File.WriteAllText(jpg,"synthetic corrupt cover");art.Clear();Check(art.Get(game)==null,"Corrupt JPG fallback");
                var image=BitmapSource.Create(2,2,96,96,PixelFormats.Bgr24,null,new byte[]{10,10,220,10,10,220,10,10,220,10,10,220},6);
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using(var output=File.Create(png))encoder.Save(output);
                art.Clear();Check(art.Get(game)!=null,"PNG fallback after corrupt JPG");File.Delete(jpg);File.Delete(png);
                var jpeg=new JpegBitmapEncoder();jpeg.Frames.Add(BitmapFrame.Create(image));using(var output=File.Create(named))jpeg.Save(output);
                art.Clear();Check(art.Get(game)!=null,"Named JPG fallback for PC with ID");
                var console=new Game("Example|Synthetic|PS2|Test||Fixture art||2000|disc.dat|pcsx2.exe");
                Check(art.Get(console)!=null,"Named JPG console");File.Delete(named);
                string namedPng=Path.Combine(root,"Fixture art.png");var namedEncoder=new PngBitmapEncoder();namedEncoder.Frames.Add(BitmapFrame.Create(image));using(var output=File.Create(namedPng))namedEncoder.Save(output);
                try
                {
                    art.Clear();Check(art.Get(console)!=null,"Named PNG console");
                    var landscape=BitmapSource.Create(4,2,96,96,PixelFormats.Bgra32,null,new byte[32],16);
                    var wide=new PngBitmapEncoder();wide.Frames.Add(BitmapFrame.Create(landscape));
                    using(var output=File.Create(png))wide.Save(output);
                    var portrait=BitmapSource.Create(2,4,96,96,PixelFormats.Bgra32,null,new byte[32],8);
                    var tall=new PngBitmapEncoder();tall.Frames.Add(BitmapFrame.Create(portrait));
                    using(var output=File.Create(namedPng))tall.Save(output);
                    var cover=(BitmapSource)art.Get(game);
                    Check(cover.PixelHeight>cover.PixelWidth,"Portrait preferred over horizontal Steam ID cover");
                }
                finally{File.Delete(namedPng);}
                var bad=new Game("Example|Synthetic|PC|Test|Play.exe|../escape||2000||");Check(art.Get(bad)==null,"Unsafe cover key rejected");
                using(var icon=typeof(RuntimeFixtures).Assembly.GetManifestResourceStream("GameShow.Icon"))
                {
                    var frames=new IconBitmapDecoder(icon,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames;
                    Check(frames.Select(f=>f.PixelWidth).OrderBy(x=>x).SequenceEqual(new[]{16,24,32,48,64,128,256}),"Seven native icon sizes");
                    foreach(var frame in frames)
                    {
                        var pixels=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);
                        var corner=new byte[4];pixels.CopyPixels(new System.Windows.Int32Rect(0,0,1,1),corner,4,0);
                        var center=new byte[4];pixels.CopyPixels(new System.Windows.Int32Rect(frame.PixelWidth/2,frame.PixelHeight/2,1,1),center,4,0);
                        Check(corner[3]==0&&center[3]>0,"Icon transparency at "+frame.PixelWidth);
                    }
                }
                Console.WriteLine("PASS: cover priority and fallback, plus seven transparent icon sizes.");
            }
            finally {foreach(string file in new[]{jpg,png,named,Path.Combine(root,"Fixture art.png")})if(File.Exists(file))File.Delete(file);Directory.Delete(root);}
        }
        private static void DetailsAndSelectionFixtures()
        {
            string tsv=Path.Combine(Game.Data,"details-fixture-"+Guid.NewGuid().ToString("N")+".tsv");
            try
            {
                Check(DetailsCatalog.Load(tsv).For("orbital")==GameDetails.Empty,"Missing TSV fallback");
                File.WriteAllText(tsv,"orbital\tÓrbita de prueba\t87\thttps://example.com/score\tFlechas\tManual local\n"+
                    "other\t\t101\tSin fuente\t\t\nmalformed\tmissing cells\ndup\ta\t\t\t\t\nDUP\tb\t\t\t\t",new UTF8Encoding(true));
                var details=DetailsCatalog.Load(tsv);
                var orbital=details.For("ORBITAL");
                Check(orbital.Description=="Órbita de prueba"&&orbital.Score=="87"&&orbital.Controls=="Flechas"&&orbital.ControlsSource=="Manual local","UTF-8 six-column record");
                Check(details.For("other").Score==null&&details.For("dup")==GameDetails.Empty&&details.Ignored==2,"Invalid and duplicate TSV handling");
                Check(GameDetails.SourceLink(orbital.ScoreSource)!=null,"HTTPS attribution link");
                foreach(string url in new[]{"https://user@example.com/","http://example.com/","file:///C:/test","https://127.0.0.1/","Descripción https://example.com/"})
                    Check(GameDetails.SourceLink(url)==null,"Unsafe attribution link: "+url);
                File.WriteAllBytes(tsv,new byte[]{0xC3,0x28});
                Check(DetailsCatalog.Load(tsv).Error!=null,"Invalid UTF-8 reported");
            }
            finally{if(File.Exists(tsv))File.Delete(tsv);}

            var games=Enumerable.Range(0,5).Select(i=>new Game("Fixture"+i+"|Synthetic "+i+"|PC|Test|Play.exe|||2000||")).ToArray();
            var spin=new Selection(games,23,new Random(89));
            var same=new Selection(games,23,new Random(89));
            var otherStop=new Selection(games,24,new Random(89));
            for(int index=0;index<=23;index++)
            {
                Check(spin.VisibleAt(index,index)==same.VisibleAt(index,index),"Fixture order is deterministic");
                Check(spin.VisibleAt(index,index)==otherStop.VisibleAt(index,index),"Stop does not change the order");
                Check(spin.VisibleAt(index+1,index)==null,"Future card concealed at every tick and after stop");
            }
            Check(Enumerable.Range(0,5).Select(i=>spin.VisibleAt(i,i)).Distinct().Count()==5,"Sequence passes through each game in a shuffled batch");
            Check(spin.Position(0)==Selection.Start&&spin.Position(1)==23&&spin.Position(2)==23,"Exact bounded stop");
            Check(spin.Position(.25)-spin.Position(0)>spin.Position(1)-spin.Position(.75),"Reel deceleration");
            Console.WriteLine("PASS: local details, safe source links, deterministic sequence, exact stop and concealed future cards.");
        }
        private static void MusicStateFixtures()
        {
            string root=Path.Combine(Game.Data,"music-state-fixture-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                // Empty placeholders cannot produce sound; selection is tested in paused mode.
                for(int i=1;i<=10;i++) File.WriteAllText(Path.Combine(root,i.ToString("00")+".wav"),"");
                using(var deck=new MusicDeck(root))
                {
                    var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                    var player=(MediaPlayer)typeof(MusicDeck).GetField("player",flags).GetValue(deck);
                    var choices=(WrapPanel)typeof(MusicDeck).GetField("trackChoices",flags).GetValue(deck);
                    var select=typeof(MusicDeck).GetMethod("Select",flags);
                    string[] names={"Oxide Sprint","Glass Relay","Null Parade","Static Orchard","Acid Dial","Copper Teeth","Cobalt Flood","Ghost Sector","Pixel Bruise","Last Cartridge"};
                    for(int i=0;i<10;i++)
                    {
                        Check(((TextBlock)((ToggleButton)choices.Children[i]).Content).Text==(i+1).ToString("00")+" / "+names[i],"Named track order");
                        player.IsMuted=true; player.Volume=.17;
                        select.Invoke(deck,new object[]{i,false});
                        Check(player.IsMuted && Math.Abs(player.Volume-.17)<.00001,"Mute/volume lost on track "+(i+1));
                        player.IsMuted=false; player.Volume=.79;
                        deck.Advance(1);
                        Check(!player.IsMuted && Math.Abs(player.Volume-.79)<.00001,"Unmute/volume lost on next track");
                        Check(!deck.Playing,"Fixture must remain paused");
                    }
                    player.IsMuted=true; player.Volume=0;
                    deck.Advance(-1);
                    Check(player.IsMuted && player.Volume==0,"Zero volume and mute survive previous");
                    for(int i=1;i<=10;i++) File.Delete(Path.Combine(root,i.ToString("00")+".wav"));
                    deck.Advance(1);
                    Check(player.IsMuted && player.Volume==0,"Missing tracks retain settings");
                    File.WriteAllText(Path.Combine(root,"01.wav"),"");
                    select.Invoke(deck,new object[]{0,false});
                    Check(player.IsMuted && player.Volume==0,"Recovered track retains settings");
                }
                Console.WriteLine("PASS: 43 mute/volume/name checks across ten paused, empty media fixtures; no playback.");
            }
            finally
            {
                for(int i=1;i<=10;i++) { string path=Path.Combine(root,i.ToString("00")+".wav"); if(File.Exists(path)) File.Delete(path); }
                Directory.Delete(root);
            }
        }
        private static void PlaytimeFixtures()
        {
            string directory=Path.Combine(Game.Data,"playtime-fixture-"+Guid.NewGuid().ToString("N"));
            var store=new PlaytimeStore(directory);
            Guid first=Guid.NewGuid(),second=Guid.NewGuid(),third=Guid.NewGuid();
            var observed=new SessionObservation(time=>{store.Record(first,"StableFolder",time);return true;});
            observed.ConfirmActive(TimeSpan.Zero,true);observed.ConfirmActive(TimeSpan.FromMilliseconds(900),true);observed.Flush();
            Check(!Directory.Exists(directory),"Early exit creates no history");
            observed.ConfirmActive(TimeSpan.FromSeconds(2),true);
            observed.ConfirmActive(TimeSpan.FromSeconds(6),true);
            Check(new PlaytimeStore(directory).Totals()["StableFolder"]==TimeSpan.FromSeconds(2).Ticks,"Restart only recovers durable checkpoint");
            observed.ConfirmActive(TimeSpan.FromSeconds(7),true);
            observed.ConfirmActive(TimeSpan.FromSeconds(3),false);
            Check(store.Totals()["StableFolder"]==TimeSpan.FromSeconds(7).Ticks,"Checkpoint grows monotonically");
            observed.ConfirmActive(TimeSpan.FromMilliseconds(8150),true);observed.Flush();observed.Flush();
            store.Record(first,"stablefolder",TimeSpan.FromSeconds(7));
            store.Record(second,"StableFolder",TimeSpan.FromSeconds(4));
            store.Record(third,"Other",TimeSpan.FromSeconds(5));
            string malformed=Path.Combine(directory,Guid.NewGuid().ToString("N")+".session");
            string partial=Path.Combine(directory,"incomplete.tmp");
            File.WriteAllText(malformed,"invalid\trecord");File.WriteAllText(partial,"StableFolder\t99999999999");
            var totals=new PlaytimeStore(directory).Totals();
            Check(totals.Count==2&&totals["StableFolder"]==TimeSpan.FromMilliseconds(12150).Ticks,"Restart merges distinct sessions without duplicate or partial writes");
            try {store.Record(first,"Other",TimeSpan.FromSeconds(9));throw new Exception("Session accepted a different game ID");}
            catch(IOException) { }
            var renamed=new Game("StableFolder|New display label|PC|Test|fixture.exe|||2026||");
            var other=new Game("Other|Other|PC|Test|fixture.exe|||2026||");
            var missing=new Game("Missing|Missing|PC|Test|fixture.exe|||2026||");
            var games=new[]{missing,renamed,other};
            Check(PlaytimeStore.Order(games,totals,true).SequenceEqual(new[]{renamed,other,missing}),"Most played order");
            Check(PlaytimeStore.Order(games,totals,false).SequenceEqual(new[]{other,renamed,missing}),"Least played order with unplayed last");
            var gta=new Game("Grand Theft Auto Complete|Grand Theft Auto Complete|PC|Test|fixture.exe|||2026||");
            var gta2=new Game("GTA2|Grand Theft Auto 2|PC|Test|fixture.exe|||2026||");
            Check(gta.DisplayTitle=="Grand Theft Auto"&&gta.Folder=="Grand Theft Auto Complete"&&gta.Title==gta.Folder,"Display alias leaves catalog ID intact");
            Check(gta2.DisplayTitle==gta2.Title,"Second title stays distinct");

            TimeSpan focused=TimeSpan.Zero;
            var focus=new SessionObservation(time=>{focused=time;return true;});
            focus.ConfirmActive(TimeSpan.Zero,false);
            focus.ConfirmActive(TimeSpan.FromSeconds(1),true);
            focus.ConfirmActive(TimeSpan.FromSeconds(2),true);
            focus.ConfirmActive(TimeSpan.FromSeconds(3),false);
            focus.ConfirmActive(TimeSpan.FromSeconds(40),false);
            focus.ConfirmActive(TimeSpan.FromSeconds(41),true);
            focus.Flush();
            Check(focused==TimeSpan.FromSeconds(1),"Background and first resumed sample add no time");
            focus.ConfirmActive(TimeSpan.FromSeconds(42),true);focus.Flush();
            Check(focused==TimeSpan.FromSeconds(2),"A consecutive foreground sample resumes accounting");
            TimeSpan uninterrupted=TimeSpan.Zero;
            var stalled=new SessionObservation(time=>{uninterrupted=time;return true;},TimeSpan.FromMilliseconds(200));
            stalled.ConfirmActive(TimeSpan.Zero,true);
            stalled.ConfirmActive(TimeSpan.FromSeconds(8),true);
            stalled.Flush();Check(uninterrupted==TimeSpan.Zero,"A stall does not backfill the time between samples");
            stalled.ConfirmActive(TimeSpan.FromMilliseconds(8050),true);stalled.Flush();
            Check(uninterrupted==TimeSpan.FromMilliseconds(50),"Tracking resumes after a stalled observer");
            int attempts=0;
            var retry=new SessionObservation(time=>++attempts>=2);
            retry.ConfirmActive(TimeSpan.Zero,true);retry.ConfirmActive(TimeSpan.FromSeconds(2),true);
            retry.ConfirmActive(TimeSpan.FromSeconds(3),true);
            Check(attempts==1,"Failed checkpoint does not retry at polling frequency");
            retry.Flush();retry.Flush();Check(attempts==2,"Final flush retries a failed checkpoint once");

            var spec=new ProcessStartInfo(Path.Combine(Game.Data,"GameShow.ProcessFixture.exe"),"child") {WorkingDirectory=Game.Data,UseShellExecute=false};
            using(var cancel=new System.Threading.CancellationTokenSource())
            {
                Guid cancelled=Guid.NewGuid();
                string result=new GameSession().Run(spec,TimeSpan.FromSeconds(8),cancel.Token,time=> {
                    store.Record(cancelled,"Close fixture",time);cancel.Cancel();return true;
                },()=>true);
                Check(result.Contains("cerrado")&&store.Totals()["Close fixture"]>0,"Graceful close preserves confirmed time");
                File.Delete(Path.Combine(directory,cancelled.ToString("N")+".session"));
            }
            int failedWrites=0;
            try {new GameSession().Run(new ProcessStartInfo(Path.Combine(Game.Data,"missing-fixture.exe")),TimeSpan.FromSeconds(1),System.Threading.CancellationToken.None,_=>{failedWrites++;return true;},()=>true);}
            catch(System.ComponentModel.Win32Exception) { }
            Check(failedWrites==0,"Launch failure saves no duration");
            foreach(Guid id in new[]{first,second,third})File.Delete(Path.Combine(directory,id.ToString("N")+".session"));
            File.Delete(malformed);File.Delete(partial);Directory.Delete(directory);
            Console.WriteLine("PASS: foreground, background and resume intervals, monotonic playtime, persistence, restart, deduplication, recovery, sorting, graceful close and failed launch.");
        }
        internal static void Run()
        {
            CoverFixtures();
            DetailsAndSelectionFixtures();
            MusicStateFixtures();
            PlaytimeFixtures();
            var list=new TrackList(Path.Combine(Game.Data,"absent-fixture-music"));
            Check(list.Find(0,p=>false)==null,"Missing music");
            Check(list.Find(9,p=>p.EndsWith("10.mp3")).EndsWith("10.mp3"),"MP3 fallback");
            Check(list.Find(0,p=>true).EndsWith("01.wav"),"WAV preference");
            Check(list.Next(9,1,i=>true)==0,"Forward wrap");
            Check(list.Next(0,-1,i=>true)==9,"Backward wrap");
            Check(list.Next(0,1,i=>false)==-1,"Missing playlist terminates");
            Check(list.Next(0,1,i=>i==7)==7,"Skip missing tracks");
            using(var deck=new MusicDeck(list.Root))
            {
                deck.Play(); Check(!deck.Playing,"Missing media recovers without playback");
                deck.Advance(1); deck.Advance(-1); deck.Pause();
                Check(!deck.Playing,"Pause is safe without media");
            }
            string fixture=Path.Combine(Game.Data,"GameShow.ProcessFixture.exe");
            var spec=new ProcessStartInfo(fixture,"parent") { UseShellExecute=false,WorkingDirectory=Game.Data };
            var watch=Stopwatch.StartNew();
            string result=new GameSession().Run(spec,TimeSpan.FromSeconds(8));
            Check(watch.Elapsed.TotalSeconds>=2,"Child must outlive parent and be tracked");
            Check(result=="Sesión finalizada.","Full child session tracked: "+result);
            spec.Arguments="short";
            Check(new GameSession().Run(spec,TimeSpan.FromSeconds(8)).Contains("temprana"),"Early exit classified");
            string marker=Path.Combine(Game.Data,"fixture-completed.tmp");
            if(File.Exists(marker)) File.Delete(marker);
            spec.Arguments="timeout";
            Check(new GameSession().Run(spec,TimeSpan.FromMilliseconds(100)).Contains("agotado"),"Timeout never kills");
            System.Threading.Thread.Sleep(800);
            Check(File.Exists(marker),"Timed-out fixture finished naturally after tracking ended");
            File.Delete(marker);
            try { new GameSession().Run(new ProcessStartInfo(Path.Combine(Game.Data,"missing-fixture.exe")),TimeSpan.FromSeconds(1)); throw new Exception("Missing process accepted"); }
            catch(System.ComponentModel.Win32Exception) { }
            Console.WriteLine("PASS: 15 music/process checks, including child lifetime, early exit, timeout survival and missing executable.");
        }
    }
}
