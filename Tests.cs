using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GameShow
{
    internal sealed class FixtureFiles : IFiles
    {
        internal readonly Dictionary<string, FileAttributes> Items = new Dictionary<string, FileAttributes>(StringComparer.OrdinalIgnoreCase);
        internal readonly Dictionary<string, long> Sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        internal string Denied, Busy;
        internal int Queries;
        public FileAttributes? Attributes(string path)
        {
            Queries++;
            if (!path.StartsWith(Game.Root, StringComparison.OrdinalIgnoreCase)) throw new Exception("Fixture escaped: " + path);
            if (new[] { ".zip", ".7z", ".log" }.Contains(Path.GetExtension(path))) throw new Exception("Forbidden probe: " + path);
            if (path == Denied) throw new UnauthorizedAccessException();
            if (path == Busy) throw new IOException();
            FileAttributes value;
            return Items.TryGetValue(path, out value) ? (FileAttributes?)value : null;
        }
        public long Length(string path) { return Sizes[path]; }
        internal void File(string path, long size) { Items[path] = FileAttributes.Normal; Sizes[path] = size; }
    }

    internal static class Tests
    {
        private static int assertions;
        private static void Check(bool value, string message)
        { assertions++; if (!value) throw new Exception(message); }
        private static void Reject(Action action, string message)
        {
            try { action(); } catch (FormatException) { assertions++; return; }
            throw new Exception(message);
        }
        private static Game Row(string platform, string exe, string disc, string bundled)
        { return new Game("Example|Fixture game|" + platform + "|Test|" + exe + "|||2000|" + disc + "|" + bundled); }

        private static void UnitFixtures()
        {
            Game.Root = @"R:\";
            var files = new FixtureFiles(); Game.Files = files;
            var profiles = new Profiles(@"R:\Launcher\emuladores.tsv");
            Game pc = Row("PC", @"Nested\Play.exe", "", "");
            Check(pc.Status(profiles) == "Carpeta faltante", "Missing folder");
            files.Items[pc.DirectoryPath] = FileAttributes.Directory;
            Check(pc.Status(profiles) == "Ejecutable faltante", "Missing executable");
            string exe = SafePath.Under(pc.DirectoryPath, pc.Executable);
            files.File(exe, 0);
            Check(pc.Launch(profiles) == null, "Empty executable must be unavailable");
            files.File(exe, 30);
            Check(pc.Status(profiles) == Detection.Ready, "Located executable is ready without archive checks");
            Check(pc.Detect(profiles).Detail.Contains("integridad"), "Integrity limitation is explicit");
            Check(!pc.Launch(profiles).StartInfo().UseShellExecute, "No shell dispatch");
            Check(pc.Launch(profiles).StartInfo().WorkingDirectory == Path.GetDirectoryName(exe), "Executable working directory");
            files.Items[@"R:\Example\Nested"] = FileAttributes.Directory | FileAttributes.ReparsePoint;
            Check(pc.Status(profiles) == "Ruta bloqueada", "Reject junction below game");
            files.Items.Remove(@"R:\Example\Nested");
            files.Items[@"R:\"] = FileAttributes.Directory | FileAttributes.ReparsePoint;
            Check(pc.Status(profiles) == "Ruta bloqueada", "Reject redirected drive root");
            files.Items.Remove(@"R:\");
            files.Denied = exe;
            Check(pc.Status(profiles) == "Sin acceso", "Access denied is distinct from missing");
            files.Denied = null; files.Busy = exe;
            Check(pc.Status(profiles) == "No verificable", "I/O failure is distinct from missing");
            files.Busy = null;
            files.Items.Remove(exe);
            Check(pc.Launch(profiles) == null, "Recheck launch after disappearance");

            string[] platforms = { "PS2", "GameCube", "Wii", "PS1", "PSP", "Xbox 360" };
            string[] included = { "pcsx2.exe", "Dolphin.exe", "Dolphin.exe", "duckstation-qt-x64-ReleaseLTCG.exe", "PPSSPPWindows64.exe", "xenia_canary.exe" };
            for (int i = 0; i < platforms.Length; i++)
            {
                string bundled = included[i];
                Game game = Row(platforms[i], "wrapper.exe", "Media file.dat", bundled);
                string media = SafePath.Under(game.DirectoryPath, game.Disc);
                files.Items.Remove(media);
                files.File(SafePath.Under(game.DirectoryPath, "wrapper.exe"), 50);
                Check(game.Status(profiles) == "Medio faltante", platforms[i] + " cannot fall back to wrapper");
                files.File(media, 0);
                Check(game.Status(profiles) == "Medio faltante", platforms[i] + " rejects empty medium");
                files.File(media, 50);
                string bundledPath = SafePath.Under(game.DirectoryPath, bundled);
                Check(game.Status(profiles) == "Configurar emulador", platforms[i] + " missing emulator");
                files.File(bundledPath, 50);
                Check(game.Launch(profiles) != null, platforms[i] + " bundled mapping");
                var launch = game.Launch(profiles);
                Check(launch.Exe == bundledPath, platforms[i] + " bundled selection");
                Check(launch.Args.Contains("\"" + media + "\""), platforms[i] + " quoted medium");
                var profile = profiles.For(platforms[i]);
                profile.Exe = @"R:\Emulators\" + profile.Id + ".exe";
                files.File(profile.Exe, 70);
                Check(game.Launch(profiles).Exe == profile.Exe, platforms[i] + " explicit profile wins");
                files.Items.Remove(profile.Exe);
                Check(game.Launch(profiles).Exe == bundledPath, platforms[i] + " missing configured emulator falls back");
                profile.Exe = "";
                files.Items.Remove(bundledPath);
            }
            Game ps1 = Row("PS1", "wrapper.exe", "Media file.dat", "pcsx-redux.exe");
            files.File(SafePath.Under(ps1.DirectoryPath, ps1.Bundled), 12);
            Check(ps1.Launch(profiles).Args.StartsWith("-iso "), "PCSX uses its own arguments");
            profiles.All.Single(p => p.Id == "pcsx").Exe = @"R:\Emulators\redux.exe";
            files.File(@"R:\Emulators\redux.exe", 10);
            Check(ps1.Launch(profiles).Name == "PCSX-Redux / PCSX", "Configured second PS1 profile is used");
            profiles.All.Single(p => p.Id == "pcsx").Exe = "";
            Game wrong = Row("PS2", "wrapper.exe", "Media file.dat", "dolphin.exe");
            files.File(SafePath.Under(wrong.DirectoryPath, wrong.Bundled), 12);
            Check(wrong.Launch(profiles) == null, "Cross-platform emulator must not be used");
            Check(Row("Unknown", "wrapper.exe", "Media file.dat", "").Status(profiles) == "Plataforma sin perfil", "Unknown platform");
            Check(Row("PS2", "wrapper.exe", "", "").Status(profiles) == "Medio faltante", "Missing media declaration");

            foreach (string bad in new[] { @"..\bad.exe", @"Nested\..\bad.exe", @"\bad.exe", @"C:\bad.exe", @"x.exe:stream", @"CON.exe", @"x.\a.exe", "x \\a.exe", @"..\Example2\x.exe", @"\\server\x.exe" })
                Reject(() => Row("PC", bad, "", ""), "Accepted unsafe path: " + bad);
            Reject(() => new Game("..|Bad|PC|Test|x.exe|||2000||"), "Dot folder");
            Reject(() => Row("PC", "run.cmd", "", ""), "Script catalog entry");
            Reject(() => SafePath.Absolute(@"C:\a\..\x.exe"), "Absolute traversal");
            Reject(() => SafePath.Absolute(@"\\server\share\x.exe"), "UNC executable");
            Reject(() => new Game("broken"), "Malformed catalog");
            Check(SafePath.Under(@"R:\", "Example") == @"R:\Example", "Drive root containment");
            foreach (string args in new[] { "", "{juego} {juego}", "pre{juego}", "{juego}suffix", "{juego}\n--bad", "\"bad {juego}", "\"prefix {juego} suffix\"" })
                Reject(() => LaunchSpec.ValidateTemplate(args), "Bad argument template accepted");
            var quoted = new LaunchSpec(@"R:\Emulators\test.exe", "-batch -- \"{juego}\"", @"R:\Example\Media file.dat", "Test");
            Check(quoted.Args == "-batch -- \"R:\\Example\\Media file.dat\"", "No double quoting");
            Check(Game.Normal("Acción") == "accion", "Accent insensitive search");
            Check(files.Queries > 0, "Fixtures exercised detection");
        }

        private static void LocalFixtureRoundTrip()
        {
            string root = Path.Combine(Game.Data, "fixture-" + Guid.NewGuid().ToString("N"));
            string gameDir = Path.Combine(root, "Example");
            string exe = Path.Combine(gameDir, "Play.exe");
            string config = Path.Combine(root, "emuladores.tsv");
            string catalog = Path.Combine(root, "catalogo.txt");
            Directory.CreateDirectory(gameDir);
            try
            {
                Game.Root = root; Game.Files = new LocalFiles();
                File.WriteAllText(exe, "Synthetic non-executable fixture; never launched.");
                File.WriteAllText(catalog, "Example|Synthetic|PC|Test|Play.exe|||2000||\n");
                var profiles = new Profiles(config);
                Check(Game.Load(catalog).Single().Status(profiles) == Detection.Ready, "Real metadata adapter, synthetic file");
                string[] executables = profiles.All.Select(p => "").ToArray();
                string[] args = profiles.All.Select(p => p.DefaultArgs).ToArray();
                executables[0] = exe;
                profiles.Save(executables, args);
                Check(new Profiles(config).All[0].Exe == exe, "Configuration save/reload");
                args[0] = "--fullscreen {juego}";
                profiles.Save(executables, args);
                Check(new Profiles(config).All[0].Args == args[0], "Atomic configuration replacement");
                string before = File.ReadAllText(config);
                args[1] = "invalid";
                Reject(() => profiles.Save(executables, args), "Invalid config accepted");
                Check(File.ReadAllText(config) == before, "Validation failure leaves configuration unchanged");
                File.WriteAllText(config, "unknown\t\t{juego}\n");
                Reject(() => new Profiles(config), "Unknown profile accepted");
                File.WriteAllText(catalog, "Example|A|PC|Test|Play.exe|||2000||\nexample|B|PC|Test|Play.exe|||2000||\n");
                Reject(() => Game.Load(catalog), "Duplicate folders accepted");
                File.WriteAllText(exe, "");
                Check(Row("PC", "Play.exe", "", "").Launch(profiles) == null, "Empty physical fixture");
            }
            finally
            {
                // Delete only the named files and empty directories created by this test.
                foreach (string file in new[] { exe, config, catalog }) if (File.Exists(file)) File.Delete(file);
                Directory.Delete(gameDir);
                Directory.Delete(root);
            }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                if (args.Length != 0) throw new FormatException("Self-tests take no arguments and never inspect the game library.");
                Check(Game.Root==Path.Combine(Game.Data,"Library"),"Default root belongs to the demo directory");
                Check(EntryPoint.Demo,"Demo mode is the default");
                UnitFixtures();
                LocalFixtureRoundTrip();
                RuntimeFixtures.Run();
                Console.WriteLine("PASS: " + assertions + " core assertions plus music and process fixtures; no real game library consulted.");
                return 0;
            }
            catch (Exception error) { Console.Error.WriteLine("FAIL: " + error); return 1; }
        }
    }
}
