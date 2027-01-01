using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace GameShow
{
    internal sealed class TrackList
    {
        internal static readonly string[] Names = {
            "Oxide Sprint", "Glass Relay", "Null Parade", "Static Orchard", "Acid Dial",
            "Copper Teeth", "Cobalt Flood", "Ghost Sector", "Pixel Bruise", "Last Cartridge"
        };
        internal readonly string Root;
        internal TrackList(string root) { Root=root; }
        internal string Find(int index,Func<string,bool> exists)
        {
            if(Root==null)return null;
            foreach(string ext in new[]{".wav",".mp3"})
            {
                string path=Path.Combine(Root,(index+1).ToString("00")+ext);
                if(exists(path)) return path;
            }
            return null;
        }
        internal int Next(int current,int direction,Func<int,bool> available)
        {
            for(int n=1;n<=10;n++) { int index=(current+direction*n+100)%10; if(available(index)) return index; }
            return -1;
        }
    }

    internal sealed class MusicDeck : IDisposable
    {
        private readonly MediaPlayer player=new MediaPlayer();
        private readonly TrackList tracks;
        private readonly HashSet<int> failed=new HashSet<int>();
        private readonly ToggleButton selector=Paint.Chip("Temas",false);
        private readonly WrapPanel trackChoices=new WrapPanel { Visibility=Visibility.Collapsed, HorizontalAlignment=HorizontalAlignment.Center };
        private readonly TextBlock status=Paint.Text("Música en pausa",12,Paint.Muted);
        private bool opened;
        private bool muted;
        private double volume=.35;
        private readonly DispatcherTimer progress=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(400) };
        internal bool Playing { get; private set; }
        internal int Current { get; private set; }
        internal MusicDeck(string root)
        {
            tracks=new TrackList(root); player.Volume=.35;
            for(int i=0;i<TrackList.Names.Length;i++)
            {
                int index=i;
                var chip=Paint.Chip(TrackLabel(index),index==0);
                chip.Click+=(s,e)=>PickTrack(index);
                chip.PreviewKeyDown+=(s,e)=> {
                    if(e.Key==Key.Enter){PickTrack(index);e.Handled=true;return;}
                    int step=e.Key==Key.Left||e.Key==Key.Up?-1:e.Key==Key.Right||e.Key==Key.Down?1:0;
                    if(step==0)return;
                    int count=trackChoices.Children.Count;
                    ((ToggleButton)trackChoices.Children[(index+step+count)%count]).Focus();e.Handled=true;
                };
                trackChoices.Children.Add(chip);
            }
            selector.MinWidth=205;selector.Margin=new Thickness(0,0,8,0);selector.VerticalAlignment=VerticalAlignment.Center;
            selector.Click+=(s,e)=>ShowSelector(selector.IsChecked==true,true);
            selector.PreviewKeyDown+=(s,e)=> {
                if(e.Key==Key.Down||e.Key==Key.Enter){ShowSelector(true,true);e.Handled=true;}
            };
            UpdateSelection();
            player.MediaEnded+=(s,e)=>Advance(1);
            player.MediaFailed+=(s,e)=> { failed.Add(Current); opened=false; Advance(1); };
            player.MediaOpened+=(s,e)=> { ApplySettings(); status.Text=TrackList.Names[Current]+(Playing?" · reproduciendo":" · pausa"); };
        }
        private static string TrackLabel(int index) { return (index+1).ToString("00")+" / "+TrackList.Names[index]; }

        private void UpdateSelection()
        {
            selector.Content=Paint.Text(TrackLabel(Current)+(selector.IsChecked==true?" ▴":" ▾"),13,Paint.Pearl,true);
            System.Windows.Automation.AutomationProperties.SetName(selector,"Elegir tema: "+TrackList.Names[Current]);
            for(int i=0;i<trackChoices.Children.Count;i++)((ToggleButton)trackChoices.Children[i]).IsChecked=i==Current;
        }

        internal void ShowSelector(bool open,bool focus)
        {
            selector.IsChecked=open;
            trackChoices.Visibility=open?Visibility.Visible:Visibility.Collapsed;
            UpdateSelection();
            if(focus)
            {
                if(open)((ToggleButton)trackChoices.Children[Current]).Focus();
                else selector.Focus();
            }
        }

        internal bool CloseSelector()
        {
            if(trackChoices.Visibility!=Visibility.Visible)return false;
            ShowSelector(false,true);
            return true;
        }

        private void PickTrack(int index) { Select(index,Playing); ShowSelector(false,true); }

        internal void CheckSelectorFixture(Window owner)
        {
            var presentation=PresentationSource.FromVisual(owner);
            Action<UIElement,Key> key=(target,value)=> {
                var args=new KeyEventArgs(Keyboard.PrimaryDevice,presentation,Environment.TickCount,value) {RoutedEvent=Keyboard.PreviewKeyDownEvent};
                target.RaiseEvent(args);
                if(!args.Handled)throw new InvalidOperationException("Track key was not handled: "+value);
            };
            key(selector,Key.Down);
            if(trackChoices.Visibility!=Visibility.Visible||trackChoices.Children.Count!=10)throw new InvalidOperationException("Keyboard did not open track choices.");
            key((ToggleButton)trackChoices.Children[0],Key.Right);
            key((ToggleButton)trackChoices.Children[1],Key.Enter);
            if(Current!=1||Playing||trackChoices.Visibility!=Visibility.Collapsed)throw new InvalidOperationException("Track selection did not stay silent and close.");
            key(selector,Key.Down);key(selector,Key.Escape);
            if(trackChoices.Visibility!=Visibility.Collapsed)throw new InvalidOperationException("Escape did not close track choices.");
        }
        private void ApplySettings() { player.IsMuted=muted; player.Volume=volume; }
        private void ClosePlayer()
        {
            muted=player.IsMuted; volume=player.Volume;
            player.Close();
            ApplySettings();
        }
        private bool Exists(int index) { return !failed.Contains(index)&&tracks.Find(index,File.Exists)!=null; }
        private void Select(int index,bool play)
        {
            ClosePlayer(); opened=false; Current=index;
            UpdateSelection();
            string path=tracks.Find(index,File.Exists);
            if(path==null) { Playing=false; status.Text="Falta el tema. Pulsa Play para volver a buscar."; return; }
            try { player.Open(new Uri(path)); ApplySettings(); opened=true; Playing=play; if(play) player.Play(); status.Text=TrackList.Names[index]+(play?" · reproduciendo":" · pausa"); }
            catch(Exception) { failed.Add(index); Advance(1); }
        }
        internal void Play()
        {
            failed.Clear();
            if(opened) { player.Play(); Playing=true; status.Text=TrackList.Names[Current]+" · reproduciendo"; }
            else if(Exists(Current)) Select(Current,true);
            else { int next=tracks.Next(Current,1,Exists); if(next>=0) Select(next,true); else status.Text="Sin audio: añade Music/01.wav a 10.wav o .mp3 y pulsa Play."; }
        }
        internal void Pause() { player.Pause(); Playing=false; status.Text="Música en pausa"; }
        internal void Advance(int direction)
        {
            bool play=Playing; int next=tracks.Next(Current,direction,Exists);
            if(next<0) { ClosePlayer(); opened=false; Playing=false; status.Text="No hay temas reproducibles. Play vuelve a buscar."; }
            else Select(next,play);
        }
        internal UIElement Build()
        {
            var grid=new StackPanel { Margin=new Thickness(16,6,16,6) };
            grid.Children.Add(trackChoices);
            var row=new WrapPanel { HorizontalAlignment=HorizontalAlignment.Center };
            row.Children.Add(selector);
            var previous=Paint.Command("⏮",()=>Advance(-1)); previous.ToolTip="Anterior";System.Windows.Automation.AutomationProperties.SetName(previous,"Tema anterior");row.Children.Add(previous);
            var play=Paint.Command("▶",Play,true);play.ToolTip="Reproducir";System.Windows.Automation.AutomationProperties.SetName(play,"Reproducir música");row.Children.Add(play);
            var pause=Paint.Command("Ⅱ",Pause);pause.ToolTip="Pausa";System.Windows.Automation.AutomationProperties.SetName(pause,"Pausar música");row.Children.Add(pause);
            var next=Paint.Command("⏭",()=>Advance(1));next.ToolTip="Siguiente";System.Windows.Automation.AutomationProperties.SetName(next,"Tema siguiente");row.Children.Add(next);
            var seek=new Slider {Minimum=0,Maximum=1,Width=230,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,4,0),IsEnabled=false};
            System.Windows.Automation.AutomationProperties.SetName(seek,"Posición de reproducción en segundos");seek.ToolTip="Haz clic o usa las flechas para avanzar";
            var time=Paint.Text("00:00 / --:--",11,Paint.Muted);time.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(seek);row.Children.Add(time);
            bool updating=false;
            seek.ValueChanged+=(s,e)=> { if(!updating && opened && player.NaturalDuration.HasTimeSpan)player.Position=TimeSpan.FromSeconds(seek.Value); };
            seek.PreviewMouseLeftButtonDown+=(s,e)=> { if(seek.IsEnabled&&seek.ActualWidth>0){seek.Value=Math.Max(0,Math.Min(seek.Maximum,e.GetPosition(seek).X/seek.ActualWidth*seek.Maximum));e.Handled=true;} };
            progress.Tick+=(s,e)=> {
                updating=true;
                try { double duration=opened&&player.NaturalDuration.HasTimeSpan?player.NaturalDuration.TimeSpan.TotalSeconds:0;seek.IsEnabled=duration>0;seek.Maximum=Math.Max(1,duration);seek.Value=Math.Min(seek.Maximum,player.Position.TotalSeconds);time.Text=player.Position.ToString(@"mm\:ss")+" / "+(duration>0?TimeSpan.FromSeconds(duration).ToString(@"mm\:ss"):"--:--"); }
                finally {updating=false;}
            };progress.Start();
            var mute=new CheckBox { Content="Mute", Foreground=Paint.Pearl, Margin=new Thickness(12), VerticalAlignment=VerticalAlignment.Center };
            mute.Checked+=(s,e)=> { muted=true; ApplySettings(); }; mute.Unchecked+=(s,e)=> { muted=false; ApplySettings(); }; row.Children.Add(mute);
            var volume=new Slider { Minimum=0,Maximum=1,Value=.35,Width=100,VerticalAlignment=VerticalAlignment.Center,ToolTip="Volumen" };
            System.Windows.Automation.AutomationProperties.SetName(volume,"Volumen de música");
            volume.ValueChanged+=(s,e)=> { this.volume=volume.Value; ApplySettings(); }; row.Children.Add(volume);
            grid.Children.Add(row); status.HorizontalAlignment=HorizontalAlignment.Center; grid.Children.Add(status);
            return new Border { Background=Paint.Panel, BorderBrush=Paint.Copper,BorderThickness=new Thickness(0,2,0,0),Child=grid };
        }
        public void Dispose() { progress.Stop(); player.Close(); }
    }
}
