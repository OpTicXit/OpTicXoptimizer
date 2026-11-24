using System;
using System.IO;
using System.Linq;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Engine
{
    public class CliContext
    {
        public Catalog.Catalog Catalog;
        public TweakEngine Engine;
        public SystemInfo System;
        public Func<string, Action<string>, bool> CreateRestorePoint;
        public string ProfileFile;
        public Action<string> Log; // optional

        public static CliContext CreateDefault(string catalogDir)
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "OpTicXoptimizer");
            var log = new FileLog(Path.Combine(dir, "log.txt")).Write;
            var factory = new ChangeFactory(new WindowsRegistry(), new ProcessRunner(), new ComTaskScheduler());
            var sys = SystemInfo.Detect();
            return new CliContext
            {
                Catalog = CatalogLoader.LoadFromDirectory(catalogDir),
                System = sys,
                Engine = new TweakEngine(BackupStore.CreateDefault(), factory.Create, t => Compatibility.IsCompatible(t, sys), log),
                CreateRestorePoint = RestorePoint.TryCreate,
                ProfileFile = Path.Combine(dir, "profile.txt"),
                Log = log,
            };
        }
    }

    public static class Cli
    {
        const string Usage = "Usage: --prepare --profile <p> | --apply-group <group> --profile <p> | --detect | --revert-all   [--catalog <dir>]";

        public static int Run(string[] args, CliContext ctx, TextWriter output)
        {
            var a = Strip(args);
            string profile = Value(a, "--profile");
            if (a.Count == 0) return Fail(output);
            switch (a[0])
            {
                case "--prepare":
                    if (profile == null) return Fail(output);
                    ctx.CreateRestorePoint("OpTicXoptimizer", m => ctx.Log?.Invoke(m));
                    Directory.CreateDirectory(Path.GetDirectoryName(ctx.ProfileFile));
                    File.WriteAllText(ctx.ProfileFile, profile);
                    return 0;
                case "--apply-group":
                    var group = Value(a, "--apply-group");
                    if (group == null || profile == null) return Fail(output);
                    return ForEach(ctx, output, t => t.Group == group && t.Profiles != null && t.Profiles.Contains(profile), ctx.Engine.Apply);
                case "--revert-all":
                    return ForEach(ctx, output, t => true, ctx.Engine.Revert);
                case "--detect":
                    foreach (var t in Toggles(ctx).OrderBy(t => t.Id, StringComparer.Ordinal))
                        output.WriteLine(t.Id + "\t" + ctx.Engine.Detect(t));
                    return 0;
                default:
                    return Fail(output);
            }
        }

        static System.Collections.Generic.IEnumerable<TweakDefinition> Toggles(CliContext ctx) =>
            ctx.Catalog.Tweaks.Where(t => t.Type == "toggle");

        static int ForEach(CliContext ctx, TextWriter output, Func<TweakDefinition, bool> filter, Action<TweakDefinition> act)
        {
            var rc = 0;
            foreach (var t in Toggles(ctx).Where(filter))
            {
                try { act(t); }
                catch (Exception e)
                {
                    rc = 1;
                    output.WriteLine("ERROR " + t.Id + ": " + e.Message);
                    try { ctx.Log?.Invoke("error | " + t.Id + " | " + e.Message); } catch { }
                }
            }
            return rc;
        }

        // Removes "--catalog <dir>" wherever it appears.
        static System.Collections.Generic.List<string> Strip(string[] args)
        {
            var r = new System.Collections.Generic.List<string>();
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] == "--catalog") { i++; continue; }
                r.Add(args[i]);
            }
            return r;
        }

        static string Value(System.Collections.Generic.List<string> a, string name)
        {
            var i = a.IndexOf(name);
            return i >= 0 && i + 1 < a.Count ? a[i + 1] : null;
        }

        static int Fail(TextWriter output) { output.WriteLine(Usage); return 2; }
    }
}
