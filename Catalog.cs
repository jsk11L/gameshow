using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace GameShow
{
    internal interface IFiles
    {
        FileAttributes? Attributes(string path);
        long Length(string path);
    }

    internal sealed class LocalFiles : IFiles
    {
        public FileAttributes? Attributes(string path)
        {
            try { return File.GetAttributes(path); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }
        public long Length(string path) { return new FileInfo(path).Length; }
    }

    internal static class SafePath
    {
        internal static string Absolute(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || path.Length < 3 || !char.IsLetter(path[0]) ||
                path[1] != ':' || (path[2] != '\\' && path[2] != '/') || path.StartsWith(@"\\"))
                throw new FormatException("Usa una ruta local absoluta con letra de unidad.");
            ValidateParts(path.Substring(3));
            string full = Path.GetFullPath(path);
            return full.Length == 3 ? full : full.TrimEnd('\\');
        }

        private static void ValidateParts(string path)
        {
            foreach (string part in path.Replace('/', '\\').Split('\\'))
            {
                if (part.Length == 0) continue;
                string device = part.Split('.')[0].ToUpperInvariant();
                if (part == "." || part == ".." || part.EndsWith(".") || part.EndsWith(" ") ||
                    part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                    new[] { "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$" }.Contains(device) ||
                    (device.Length == 4 && (device.StartsWith("COM") || device.StartsWith("LPT")) &&
                        device[3] >= '1' && device[3] <= '9'))
                    throw new FormatException("Ruta ambigua o no permitida: " + part);
            }
        }

        internal static string Under(string parent, string relative)
        {
            if (relative == "") return null;
            if (relative == null || Path.IsPathRooted(relative)) throw new FormatException("Se requiere una ruta relativa.");
            ValidateParts(relative);
            string root = Absolute(parent);
            string prefix = root.TrimEnd('\\') + "\\";
            string full = Path.GetFullPath(Path.Combine(prefix, relative));
            if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new FormatException("Ruta fuera de la carpeta permitida.");
            return full;
        }

        internal static FileAttributes? Inspect(string path, IFiles files)
        {
            string full = Absolute(path);
            string current = full.Substring(0, 3);
            FileAttributes? result = files.Attributes(current);
            RejectLink(result);
            foreach (string part in full.Substring(3).Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries))
            {
                current = Path.Combine(current, part);
                result = files.Attributes(current);
                RejectLink(result);
            }
            return result;
        }

        private static void RejectLink(FileAttributes? value)
        {
            if (value.HasValue && (value.Value & FileAttributes.ReparsePoint) != 0)
                throw new FormatException("No se admiten enlaces ni puntos de redirección.");
        }

        internal static bool FilePresent(string path, IFiles files)
        {
            if (path == null) return false;
            var attr = Inspect(path, files);
            return attr.HasValue && (attr.Value & FileAttributes.Directory) == 0 && files.Length(path) > 0;
        }

        internal static bool DirectoryPresent(string path, IFiles files)
        {
            var attr = Inspect(path, files);
            return attr.HasValue && (attr.Value & FileAttributes.Directory) != 0;
        }
    }

    internal sealed class Detection
    {
        internal const string Ready = "Archivos localizados";
        internal readonly string Status, Detail;
        internal readonly LaunchSpec Launch;
        internal Detection(string status, string detail, LaunchSpec launch)
        { Status = status; Detail = detail; Launch = launch; }
    }

    internal sealed class Game
    {
        internal static readonly string Data = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        internal static string Root = Path.Combine(Data,"Library");
        internal static IFiles Files = new LocalFiles();
        internal readonly string Folder, Title, Platform, Genre, Executable, Art, Steam, Year, Disc, Bundled;
        internal string DisplayTitle
        {
            get { return Folder=="Grand Theft Auto Complete"&&Title=="Grand Theft Auto Complete"?"Grand Theft Auto":Title; }
        }
        internal string DirectoryPath { get { return SafePath.Under(Root, Folder); } }

        internal Game(string row)
        {
            var p = row.Split('|');
            if (p.Length != 10) throw new FormatException("El catálogo requiere diez columnas.");
            Folder = p[0]; Title = p[1]; Platform = p[2]; Genre = p[3]; Executable = p[4];
            Art = p[5]; Steam = p[6]; Year = p[7]; Disc = p[8]; Bundled = p[9];
            if (string.IsNullOrWhiteSpace(Folder) || string.IsNullOrWhiteSpace(Title) ||
                Folder.IndexOfAny(new[] { '\\', '/' }) >= 0 || row.Any(char.IsControl))
                throw new FormatException("Carpeta, título o caracteres de control no válidos.");
            SafePath.Under(DirectoryPath, Executable);
            SafePath.Under(DirectoryPath, Disc);
            SafePath.Under(DirectoryPath, Bundled);
            if (Executable != "" && !Path.GetExtension(Executable).Equals(".exe", StringComparison.OrdinalIgnoreCase))
                throw new FormatException("El ejecutable debe terminar en .exe.");
            if (Bundled != "" && !Path.GetExtension(Bundled).Equals(".exe", StringComparison.OrdinalIgnoreCase))
                throw new FormatException("El emulador debe terminar en .exe.");
        }

        internal static List<Game> Load() { return Load(Path.Combine(Data, "catalogo.txt")); }
        internal static List<Game> Load(string file)
        {
            if (!SafePath.FilePresent(file, Files)) throw new IOException("No se encuentra el catálogo local.");
            var games = new List<Game>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int number = 0;
            foreach (string line in File.ReadLines(file, Encoding.UTF8))
            {
                number++;
                if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#")) continue;
                try
                {
                    var game = new Game(line);
                    if (!seen.Add(game.Folder)) throw new FormatException("Carpeta duplicada.");
                    games.Add(game);
                }
                catch (FormatException error) { throw new FormatException("Catálogo, línea " + number + ": " + error.Message); }
            }
            return games.OrderBy(g => g.Title, StringComparer.Create(CultureInfo.GetCultureInfo("es-CL"), true)).ToList();
        }

        internal Detection Detect(Profiles profiles)
        {
            try
            {
                if (!SafePath.DirectoryPresent(DirectoryPath, Files))
                    return new Detection("Carpeta faltante", "No se encuentra la carpeta del catálogo.", null);
                if (Platform == "PC")
                {
                    string exe = SafePath.Under(DirectoryPath, Executable);
                    if (!SafePath.FilePresent(exe, Files))
                        return new Detection("Ejecutable faltante", "El ejecutable indicado está ausente o vacío.", null);
                    return Found(new LaunchSpec(exe, "", null, "Ejecutable del catálogo"));
                }
                if (profiles.For(Platform) == null)
                    return new Detection("Plataforma sin perfil", "No existe un perfil para esta plataforma.", null);
                string disc = SafePath.Under(DirectoryPath, Disc);
                if (!SafePath.FilePresent(disc, Files))
                    return new Detection("Medio faltante", "El medio indicado está ausente o vacío; no se usan lanzadores intermediarios.", null);
                foreach (Profile profile in profiles.All.Where(p => p.Supports(Platform) && p.Exe != ""))
                    if (SafePath.FilePresent(profile.Exe, Files))
                        return Found(new LaunchSpec(profile.Exe, profile.Args, disc, profile.Name));
                string bundled = SafePath.Under(DirectoryPath, Bundled);
                Profile included = profiles.BundledFor(Platform, bundled);
                if (included != null && SafePath.FilePresent(bundled, Files))
                    return Found(new LaunchSpec(bundled, included.DefaultArgs, disc, included.Name + " incluido"));
                return new Detection("Configurar emulador", "No hay un emulador compatible localizado para " + Platform + ".", null);
            }
            catch (FormatException error) { return new Detection("Ruta bloqueada", error.Message, null); }
            catch (UnauthorizedAccessException) { return new Detection("Sin acceso", "No se pudo consultar la ruta.", null); }
            catch (IOException) { return new Detection("No verificable", "Los archivos cambiaron o no se pudieron consultar. Actualiza el estado.", null); }
        }

        private static Detection Found(LaunchSpec launch)
        {
            return new Detection(Detection.Ready,
                "Se localizaron archivos no vacíos. No confirma extracción completa, integridad, BIOS, pistas de CUE ni funcionamiento.", launch);
        }
        internal string Status(Profiles profiles) { return Detect(profiles).Status; }
        internal LaunchSpec Launch(Profiles profiles) { return Detect(profiles).Launch; }
        internal static string Normal(string text)
        {
            return string.Concat(text.Normalize(NormalizationForm.FormD)
                .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)).ToLowerInvariant();
        }
    }

    internal sealed class LaunchSpec
    {
        internal readonly string Exe, Args, Name;
        internal LaunchSpec(string exe, string template, string game, string name)
        {
            Exe = SafePath.Absolute(exe); Name = name;
            if (!Path.GetExtension(Exe).Equals(".exe", StringComparison.OrdinalIgnoreCase))
                throw new FormatException("Solo se admiten ejecutables .exe.");
            if (game == null) { Args = ""; return; }
            ValidateTemplate(template);
            string normalized = template.Replace("\"{juego}\"", "{juego}");
            Args = normalized.Replace("{juego}", "\"" + SafePath.Absolute(game) + "\"");
        }

        internal static void ValidateTemplate(string template)
        {
            if (template == null || template.Any(char.IsControl)) throw new FormatException("Argumentos no válidos.");
            string value = template.Replace("\"{juego}\"", "{juego}");
            int slot = value.IndexOf("{juego}", StringComparison.Ordinal);
            if (slot < 0 || slot != value.LastIndexOf("{juego}", StringComparison.Ordinal) ||
                (slot > 0 && value[slot - 1] != ' ') || (slot + 7 < value.Length && value[slot + 7] != ' ') ||
                value.Count(c => c == '"') % 2 != 0 ||
                (slot >= 0 && value.Substring(0, slot).Count(c => c == '"') % 2 != 0))
                throw new FormatException("Incluye {juego} una sola vez como argumento separado.");
        }
        internal ProcessStartInfo StartInfo()
        {
            return new ProcessStartInfo(Exe, Args) { WorkingDirectory = Path.GetDirectoryName(Exe), UseShellExecute = false };
        }
    }

    internal sealed class Profile
    {
        internal readonly string Id, Name, Platforms, DefaultArgs, BundledName;
        internal string Exe = "", Args;
        internal Profile(string id, string name, string platforms, string args, string bundledName)
        { Id = id; Name = name; Platforms = platforms; DefaultArgs = args; Args = args; BundledName = bundledName; }
        internal bool Supports(string platform)
        { return Platforms.Split(new[] { " / " }, StringSplitOptions.None).Contains(platform, StringComparer.OrdinalIgnoreCase); }
    }

    internal sealed class Profiles
    {
        internal readonly Profile[] All = {
            new Profile("pcsx2", "PCSX2", "PS2", "-batch -- {juego}", "pcsx2"),
            new Profile("dolphin", "Dolphin", "GameCube / Wii", "-b -e {juego}", "dolphin"),
            new Profile("duckstation", "DuckStation", "PS1", "-batch -- {juego}", "duckstation"),
            new Profile("pcsx", "PCSX-Redux / PCSX", "PS1", "-iso {juego} -run", "pcsx"),
            new Profile("ppsspp", "PPSSPP", "PSP", "{juego}", "ppsspp"),
            new Profile("xenia", "Xenia", "Xbox 360", "{juego}", "xenia")
        };
        private readonly string file;
        internal Profiles() : this(Path.Combine(Game.Data, "emuladores.tsv")) { }
        internal Profiles(string file)
        {
            this.file = SafePath.Absolute(file);
            if (!SafePath.FilePresent(this.file, Game.Files)) return;
            var ids = new HashSet<string>();
            foreach (string line in File.ReadLines(this.file, Encoding.UTF8))
            {
                var cells = line.Split('\t');
                if (cells.Length != 3 || !ids.Add(cells[0])) throw new FormatException("Configuración de emuladores no válida.");
                Profile p = All.FirstOrDefault(item => item.Id == cells[0]);
                if (p == null) throw new FormatException("Perfil desconocido: " + cells[0]);
                Validate(cells[1], cells[2], false);
                p.Exe = cells[1]; p.Args = cells[2];
            }
        }
        internal Profile For(string platform) { return All.FirstOrDefault(p => p.Supports(platform)); }
        internal Profile BundledFor(string platform, string path)
        {
            string name = path == null ? "" : Path.GetFileNameWithoutExtension(path);
            return All.FirstOrDefault(p => p.Supports(platform) &&
                (name.Equals(p.BundledName, StringComparison.OrdinalIgnoreCase) ||
                 name.StartsWith(p.BundledName + "-", StringComparison.OrdinalIgnoreCase) ||
                 name.StartsWith(p.BundledName + "_", StringComparison.OrdinalIgnoreCase) ||
                 (p.Id == "ppsspp" && new[] { "PPSSPPWindows", "PPSSPPWindows64" }.Contains(name, StringComparer.OrdinalIgnoreCase))));
        }
        private static void Validate(string exe, string args, bool requireFile)
        {
            LaunchSpec.ValidateTemplate(args);
            if (exe == "") return;
            string full = SafePath.Absolute(exe);
            if (exe.Any(char.IsControl) || !Path.GetExtension(full).Equals(".exe", StringComparison.OrdinalIgnoreCase))
                throw new FormatException("Selecciona un ejecutable .exe local.");
            SafePath.Inspect(full, Game.Files);
            if (requireFile && !SafePath.FilePresent(full, Game.Files)) throw new IOException("El emulador está ausente o vacío.");
        }
        internal void Save(string[] executables, string[] args)
        {
            if (executables.Length != All.Length || args.Length != All.Length) throw new FormatException("Faltan perfiles.");
            var lines = new List<string>();
            for (int i = 0; i < All.Length; i++)
            {
                Validate(executables[i], args[i], true);
                lines.Add(All[i].Id + "\t" + executables[i] + "\t" + args[i]);
            }
            SafePath.Inspect(file, Game.Files);
            string draft = Path.Combine(Path.GetDirectoryName(file), Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var output = new StreamWriter(new FileStream(draft, FileMode.CreateNew, FileAccess.Write), new UTF8Encoding(false)))
                    foreach (string line in lines) output.WriteLine(line);
                if (File.Exists(file)) File.Replace(draft, file, null);
                else File.Move(draft, file);
            }
            finally { if (File.Exists(draft)) File.Delete(draft); }
            for (int i = 0; i < All.Length; i++) { All[i].Exe = executables[i]; All[i].Args = args[i]; }
        }
    }
}
