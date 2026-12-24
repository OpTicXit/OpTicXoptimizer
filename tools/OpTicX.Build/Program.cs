using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Hardware;
using OpTicX.Engine.Install;
using OpTicX.Engine.Drivers;
using OpTicX.Engine.Overclock;

namespace OpTicX.Build
{
    static class Program
    {
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        static readonly string[] Known = { "--config", "--out", "--render-brand", "--make-update-key", "--review", "--docs", "--nvidia", "--sign", "--release", "--key", "--old-key", "--notes-es", "--notes-en" };

        static int Main(string[] args)
        {
            string config = "Release", outName = "out";
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "--config") config = args[i + 1];
                else if (args[i] == "--out") outName = args[i + 1];
            }

            // A word it does not know must not end in what it does without any: building the playbooks again.
            var unknown = args.FirstOrDefault(a => a.StartsWith("--") && !Known.Contains(a));
            if (unknown != null) { Console.Error.WriteLine("Orden desconocida: " + unknown); return 2; }

            var root = FindRoot();
            if (root == null) { Console.Error.WriteLine("No se encontró OpTicX.sln subiendo desde " + AppContext.BaseDirectory); return 2; }

            if (args.Contains("--render-brand")) return BrandRender.Run(root);

            var mk = Array.IndexOf(args, "--make-update-key");
            if (mk >= 0)
                return Release.MakeKey(root, mk + 1 < args.Length && !args[mk + 1].StartsWith("--") ? args[mk + 1] : Release.DefaultKeyDir);

            var catalogDir = Path.Combine(root, "catalog");
            var catalog = CatalogLoader.LoadFromDirectory(catalogDir);
            var text = PlaybookText.Load(Path.Combine(root, "catalog-notes", "playbook.yml"));
            var errors = CatalogValidator.Validate(catalog).Concat(PlaybookGenerator.Validate(catalog, text)).ToList();
            if (errors.Count > 0) { foreach (var e in errors) Console.Error.WriteLine(e); return 3; }

            if (args.Contains("--review"))
            {
                var review = Path.Combine(root, "docs", "catalogo-revision.md");
                var driverNotes = DriverNotes.Load(Path.Combine(root, "catalog-notes", "driver-notes.yml")).Data;
                var overclock = OverclockContent.Load(Path.Combine(root, "catalog-notes", "overclock.yml"));
                var installNotes = InstallNotesText.Load(Path.Combine(root, "catalog-notes", "install-notes.yml"));
                File.WriteAllText(review, CatalogReview.Render(catalog, text) + CatalogReview.RenderDriverNotes(driverNotes) + CatalogReview.RenderOverclock(overclock) + CatalogReview.RenderInstallNotes(installNotes), Utf8);
                Console.WriteLine("Creado: " + review);
                return 0;
            }

            // Every GeForce profile as a file, by series: out/nvidia.
            if (args.Contains("--nvidia"))
            {
                var modes = new System.Collections.Generic.Dictionary<string, string> { ["latency"] = "Baja latencia", ["performance"] = "Alto rendimiento", ["quality"] = "Calidad máxima" };
                foreach (var c in NvidiaProfiles.Cards) foreach (var m in modes)
                {
                    var dir = Path.Combine(root, "out", "nvidia", c.Series == "mx" ? "Serie MX" : (c.Rtx ? "RTX " : "GTX ") + c.Series, c.Model + (c.Laptop ? " portátil" : ""));
                    Directory.CreateDirectory(dir);
                    File.WriteAllBytes(Path.Combine(dir, "OpTicX " + c.Model + (c.Laptop ? " portátil" : "") + " - " + m.Value + ".nip"), NvidiaProfiles.Nip(c, m.Key));
                }
                Console.WriteLine("Creados: " + NvidiaProfiles.Cards.Count * modes.Count + " perfiles de " + NvidiaProfiles.Cards.Count + " gráficas");
                return 0;
            }

            if (args.Contains("--docs"))
            {
                var file = Path.Combine(root, "docs", "FUNCIONES.md");
                File.WriteAllText(file, FunctionsDoc.Update(File.ReadAllText(file), catalog, typeof(CatalogLoader).Assembly.GetName().Version.ToString(3), DateTime.Today), Utf8);
                Console.WriteLine("Actualizado: " + file);
                return 0;
            }

            var appDir = Path.Combine(root, "src", "OpTicX.App", "bin", config, "net48");
            var cliDir = Path.Combine(root, "src", "OpTicX.Cli", "bin", config, "net48");
            var appExe = Path.Combine(appDir, "OpTicXoptimizer.exe");
            var cliExe = Path.Combine(cliDir, "OpTicX.Cli.exe");
            if (!File.Exists(appExe) || !File.Exists(cliExe))
            {
                Console.Error.WriteLine("Ejecuta antes: dotnet build OpTicX.sln -c " + config);
                return 2;
            }
            // AME Wizard 0.8.4 only takes 1, 1.0 or 1.0.0; FileVersion has 4 parts.
            var version = new Version(FileVersionInfo.GetVersionInfo(appExe).FileVersion).ToString(3);

            var outDir = Path.GetFullPath(Path.Combine(root, outName));
            if (!outDir.StartsWith(root + Path.DirectorySeparatorChar)) { Console.Error.WriteLine("--out debe quedar dentro del repo."); return 2; }

            string Arg(string name) { var i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            var relDir = Path.Combine(outDir, "release");
            if (args.Contains("--sign"))
                return Release.Sign(relDir, Arg("--key") ?? Path.Combine(Release.DefaultKeyDir, Release.PrivateName), Arg("--old-key") ?? Path.Combine(Release.DefaultKeyDir, Release.LegacyPrivateName), Release.InstalledKeys());
            if (args.Contains("--release"))
            {
                var layout = Path.Combine(relDir, "app");
                if (Directory.Exists(relDir)) Directory.Delete(relDir, true);
                BuildAppLayout(root, appDir, cliDir, layout);
                string Notes(string lang) { var f = Path.Combine(root, "docs", "releases", version + "-" + lang + ".md"); return Arg("--notes-" + lang) ?? (File.Exists(f) ? File.ReadAllText(f) : ""); }
                return Release.Prepare(layout, relDir, version, Notes("es"), Notes("en"));
            }

            // The picture AME shows for the playbook and the drawings of the profile buttons.
            var art = Path.Combine(root, "assets", "brand", "playbook");
            var artMissing = new[] { BrandRender.PlaybookImage }.Concat(PlaybookGenerator.ButtonColors.Keys.Select(k => k + ".png")).Where(f => !File.Exists(Path.Combine(art, f))).ToList();
            if (artMissing.Count > 0) { Console.Error.WriteLine("Faltan en assets/brand/playbook: " + string.Join(", ", artMissing) + ". Ejecuta --render-brand."); return 2; }

            var sevenZip = Find7Zip();
            foreach (var lang in new[] { "es", "en" })
            {
                var dir = Path.Combine(outDir, "playbook-" + lang);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                Directory.CreateDirectory(Path.Combine(dir, "Configuration"));
                var gen = PlaybookGenerator.Generate(catalog, text, lang, version);
                File.WriteAllText(Path.Combine(dir, "playbook.conf"), gen.Conf, Utf8);
                File.WriteAllText(Path.Combine(dir, "Configuration", "main.yml"), gen.MainYml, Utf8);
                File.Copy(Path.Combine(art, BrandRender.PlaybookImage), Path.Combine(dir, BrandRender.PlaybookImage));
                var images = Directory.CreateDirectory(Path.Combine(dir, "Images")).FullName;
                foreach (var k in PlaybookGenerator.ButtonColors.Keys) File.Copy(Path.Combine(art, k + ".png"), Path.Combine(images, k + ".png"));
                BuildAppLayout(root, appDir, cliDir, Path.Combine(dir, "Executables"));
                Console.WriteLine("Carpeta: " + dir);

                var apbx = Path.Combine(outDir, "OpTicXoptimizer-" + lang.ToUpperInvariant() + ".apbx");
                if (File.Exists(apbx)) File.Delete(apbx); // stale without 7-Zip; with it, 7z would add to the old archive
                if (sevenZip == null) continue;
                // -pmalte is AME's public password, not a secret.
                var psi = new ProcessStartInfo(sevenZip, "a -t7z -pmalte \"" + apbx + "\" .\\*") { WorkingDirectory = dir, UseShellExecute = false };
                using (var p = Process.Start(psi))
                {
                    p.WaitForExit();
                    if (p.ExitCode != 0) { Console.Error.WriteLine("7-Zip falló (código " + p.ExitCode + ") para " + lang); return 1; }
                }
                Console.WriteLine("Creado: " + apbx);
            }
            if (sevenZip == null) Console.WriteLine("Aviso: Instala 7-Zip para crear el .apbx; las carpetas están en out/");
            return 0;
        }

        // The installed app folder: the playbook's Executables and the update zip share it.
        static void BuildAppLayout(string root, string appDir, string cliDir, string exe)
        {
            CopyDir(appDir, exe);
            foreach (var f in new[] { "OpTicX.Cli.exe", "OpTicX.Cli.exe.config" })
                if (File.Exists(Path.Combine(cliDir, f))) File.Copy(Path.Combine(cliDir, f), Path.Combine(exe, f), true);
            // Ship the repo catalog that was just validated, not the copy in bin/.
            foreach (var sub in new[] { "catalog", "catalog-notes" })
            {
                if (Directory.Exists(Path.Combine(exe, sub))) Directory.Delete(Path.Combine(exe, sub), true);
                CopyDir(Path.Combine(root, sub), Path.Combine(exe, sub));
            }
        }

        static string FindRoot()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "OpTicX.sln"))) return d.FullName;
            return null;
        }

        static string Find7Zip()
        {
            var path = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator);
            var cands = path.Where(p => p.Length > 0).Select(p => Path.Combine(p.Trim('"'), "7z.exe"))
                .Concat(new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "7-Zip", "7z.exe") })
                .Concat(path.Where(p => p.Length > 0).Select(p => Path.Combine(p.Trim('"'), "NanaZipC.exe")));
            return cands.FirstOrDefault(File.Exists);
        }

        static void CopyDir(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src))
                if (!f.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
            foreach (var d in Directory.GetDirectories(src)) CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
        }
    }
}
