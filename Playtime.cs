using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace GameShow
{
    internal sealed class PlaytimeStore
    {
        private readonly string directory;
        internal static readonly TimeSpan Minimum = TimeSpan.FromSeconds(2);
        internal static readonly TimeSpan Checkpoint = TimeSpan.FromSeconds(5);

        internal PlaytimeStore(string directory) { this.directory = directory; }

        internal void Record(Guid session, string folder, TimeSpan observed)
        {
            if (observed <= TimeSpan.Zero) return;
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, session.ToString("N") + ".session");
            var prior = Read(path);
            if (prior.HasValue)
            {
                if (!StringComparer.OrdinalIgnoreCase.Equals(prior.Value.Key, folder))
                    throw new IOException("La sesión ya pertenece a otro juego.");
                if (prior.Value.Value >= observed.Ticks) return;
            }

            string draft = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var stream = new FileStream(draft, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    byte[] data = new UTF8Encoding(false).GetBytes(folder + "\t" + observed.Ticks.ToString(CultureInfo.InvariantCulture));
                    stream.Write(data, 0, data.Length);
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(draft, path, null);
                else File.Move(draft, path);
            }
            finally { if (File.Exists(draft)) File.Delete(draft); }
        }

        internal Dictionary<string, long> Totals()
        {
            var totals = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            if (!Directory.Exists(directory)) return totals;
            foreach (string path in Directory.EnumerateFiles(directory, "*.session"))
            {
                Guid session;
                if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out session)) continue;
                var row = Read(path);
                if (!row.HasValue) continue;
                long current;
                totals.TryGetValue(row.Value.Key, out current);
                totals[row.Value.Key] = current + Math.Min(long.MaxValue - current, row.Value.Value);
            }
            return totals;
        }

        private static KeyValuePair<string, long>? Read(string path)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (stream.Length > 4096) return null;
                    using (var reader = new StreamReader(stream, new UTF8Encoding(false, true), false))
                    {
                        var cells = reader.ReadToEnd().Split('\t');
                        long ticks;
                        if (cells.Length == 2 && !string.IsNullOrWhiteSpace(cells[0]) && !cells[0].Any(char.IsControl) &&
                            long.TryParse(cells[1], NumberStyles.None, CultureInfo.InvariantCulture, out ticks) &&
                            ticks > 0 && ticks <= TimeSpan.FromHours(12).Ticks)
                            return new KeyValuePair<string, long>(cells[0],ticks);
                    }
                }
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch (DecoderFallbackException) { }
            return null;
        }

        internal static IEnumerable<Game> Order(IEnumerable<Game> games, Dictionary<string, long> totals, bool mostFirst)
        {
            Func<Game, long> ticks = game => totals.ContainsKey(game.Folder) ? totals[game.Folder] : 0;
            var observed = games.Where(game => ticks(game) > 0);
            var ordered = mostFirst ? observed.OrderByDescending(ticks) : observed.OrderBy(ticks);
            return ordered.Concat(games.Where(game => ticks(game) == 0));
        }

        internal static string Format(long ticks)
        {
            var time = TimeSpan.FromTicks(ticks);
            if(time.TotalSeconds<1)return "< 1 s";
            if(time.TotalHours >= 1) return (long)time.TotalHours + " h " + time.Minutes.ToString("00") + " min";
            return time.TotalMinutes >= 1 ? time.Minutes + " min " + time.Seconds.ToString("00") + " s" : time.Seconds + " s";
        }
    }

    internal sealed class SessionObservation
    {
        private readonly Func<TimeSpan,bool> save;
        private readonly TimeSpan maximumSampleGap;
        private TimeSpan lastActive, lastSaved, foregroundTime, retryAfter;
        private bool sampled, wasForeground;
        internal bool Valid { get { return lastActive >= PlaytimeStore.Minimum; } }

        internal SessionObservation(Func<TimeSpan,bool> save,TimeSpan? maximumSampleGap=null)
        {
            this.save = save;
            this.maximumSampleGap = maximumSampleGap ?? TimeSpan.MaxValue;
        }

        internal void ConfirmActive(TimeSpan elapsed,bool foreground)
        {
            if (sampled && elapsed <= lastActive) return;
            TimeSpan interval = elapsed - lastActive;
            if (sampled && wasForeground && foreground && interval <= maximumSampleGap) foregroundTime += interval;
            sampled = true;
            wasForeground = foreground;
            lastActive = elapsed;
            if (Valid && elapsed >= retryAfter && (lastSaved == TimeSpan.Zero || foregroundTime - lastSaved >= PlaytimeStore.Checkpoint)) Flush();
        }

        internal void Flush()
        {
            if (!Valid || foregroundTime <= lastSaved) return;
            if (save == null || save(foregroundTime)) lastSaved = foregroundTime;
            else retryAfter = lastActive + PlaytimeStore.Checkpoint;
        }
    }
}
