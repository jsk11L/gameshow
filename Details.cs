using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GameShow
{
    internal sealed class GameDetails
    {
        internal static readonly GameDetails Empty = new GameDetails(new string[6]);
        internal readonly string Description, Score, ScoreSource, Controls, ControlsSource;

        internal GameDetails(string[] fields)
        {
            Description = fields[1];
            int score;
            if (int.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out score) && score >= 0 && score <= 100)
                Score = score.ToString(CultureInfo.InvariantCulture);
            ScoreSource = fields[3];
            Controls = fields[4];
            ControlsSource = fields[5];
        }

        internal static Uri SourceLink(string text)
        {
            Uri uri;
            return Uri.TryCreate(text, UriKind.Absolute, out uri) && uri.Scheme == Uri.UriSchemeHttps &&
                uri.IsWellFormedOriginalString() && uri.HostNameType == UriHostNameType.Dns && uri.UserInfo.Length == 0 ? uri : null;
        }
    }

    internal sealed class DetailsCatalog
    {
        private readonly Dictionary<string, GameDetails> rows = new Dictionary<string, GameDetails>(StringComparer.OrdinalIgnoreCase);
        internal int Ignored { get; private set; }
        internal string Error { get; private set; }

        internal GameDetails For(string folder)
        {
            GameDetails details;
            return rows.TryGetValue(folder, out details) ? details : GameDetails.Empty;
        }

        internal static DetailsCatalog Load(string path)
        {
            var catalog = new DetailsCatalog();
            try
            {
                var files = new LocalFiles();
                if (!SafePath.FilePresent(path, files)) return catalog;
                if (files.Length(path) > 2 * 1024 * 1024) throw new IOException("Archivo demasiado grande.");
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var input = new StreamReader(path, new UTF8Encoding(false, true), false))
                {
                    string line;
                    while ((line = input.ReadLine()) != null)
                    {
                        line = line.TrimStart('\uFEFF');
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        var fields = line.Split('\t');
                        if (fields.Length != 6 || string.IsNullOrWhiteSpace(fields[0])) { catalog.Ignored++; continue; }
                        for (int i = 0; i < fields.Length; i++) fields[i] = fields[i].Trim();
                        if (seen.Add(fields[0])) catalog.rows.Add(fields[0], new GameDetails(fields));
                        else { catalog.rows.Remove(fields[0]); catalog.Ignored++; }
                    }
                }
            }
            catch (Exception error)
            {
                if (!(error is IOException || error is UnauthorizedAccessException || error is FormatException || error is DecoderFallbackException)) throw;
                catalog.rows.Clear();
                catalog.Error = "No se pudo leer Details.tsv como UTF-8. " + error.Message;
            }
            return catalog;
        }
    }
}
