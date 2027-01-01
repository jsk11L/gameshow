using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Controls;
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
                File.WriteAllText(jpg,"synthetic corrupt cover");Check(art.Get(game)==null,"Corrupt JPG fallback");
                var image=BitmapSource.Create(2,2,96,96,PixelFormats.Bgr24,null,new byte[]{10,10,220,10,10,220,10,10,220,10,10,220},6);
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using(var output=File.Create(png))encoder.Save(output);
                Check(art.Get(game)!=null,"PNG fallback after corrupt JPG");File.Delete(jpg);File.Delete(png);
                var jpeg=new JpegBitmapEncoder();jpeg.Frames.Add(BitmapFrame.Create(image));using(var output=File.Create(named))jpeg.Save(output);
                Check(art.Get(game)!=null,"Named JPG fallback for PC with ID");
                var console=new Game("Example|Synthetic|PS2|Test||Fixture art||2000|disc.dat|pcsx2.exe");
                Check(art.Get(console)!=null,"Named JPG console");File.Delete(named);
                string namedPng=Path.Combine(root,"Fixture art.png");var namedEncoder=new PngBitmapEncoder();namedEncoder.Frames.Add(BitmapFrame.Create(image));using(var output=File.Create(namedPng))namedEncoder.Save(output);
                try {Check(art.Get(console)!=null,"Named PNG console");} finally{File.Delete(namedPng);}
                var bad=new Game("Example|Synthetic|PC|Test|Play.exe|../escape||2000||");Check(art.Get(bad)==null,"Unsafe cover key rejected");
                Check(typeof(RuntimeFixtures).Assembly.GetManifestResourceStream("GameShow.Icon")!=null,"Embedded original icon");
                Console.WriteLine("PASS: 8 cover/icon checks: JPG, PNG, ID, name, corrupt, missing and unsafe fallback.");
            }
            finally {foreach(string file in new[]{jpg,png,named,Path.Combine(root,"Fixture art.png")})if(File.Exists(file))File.Delete(file);Directory.Delete(root);}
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
                    var selector=(ComboBox)typeof(MusicDeck).GetField("selector",flags).GetValue(deck);
                    var select=typeof(MusicDeck).GetMethod("Select",flags);
                    string[] names={"Oxide Sprint","Glass Relay","Null Parade","Static Orchard","Acid Dial","Copper Teeth","Cobalt Flood","Ghost Sector","Pixel Bruise","Last Cartridge"};
                    for(int i=0;i<10;i++)
                    {
                        Check(selector.Items[i].ToString()==(i+1).ToString("00")+" / "+names[i],"Named track order");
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
        internal static void Run()
        {
            CoverFixtures();
            MusicStateFixtures();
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
