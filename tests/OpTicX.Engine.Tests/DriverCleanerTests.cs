using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Drivers;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class DriverCleanerTests : IDisposable
    {
        static readonly string Pnp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "pnputil.exe");
        readonly string _root = Path.Combine(Path.GetTempPath(), "opticx-dc-" + Guid.NewGuid().ToString("N"));
        readonly List<string> _log = new List<string>();
        int _restorePoints;
        bool _rpResult = true;

        public DriverCleanerTests() { Directory.CreateDirectory(_root); }
        public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

        // Creates the INF when asked to export, unless told not to.
        class ExportRunner : FakeCommandRunner, ICommandRunner
        {
            public bool CreateInf = true;
            public CommandResult Export = new CommandResult { ExitCode = 0, Output = "" };
            CommandResult ICommandRunner.Run(string exe, string args)
            {
                var r = Run(exe, args);
                if (args.StartsWith("/export-driver "))
                {
                    var q = args.IndexOf('"');
                    var dir = args.Substring(q + 1, args.Length - q - 2);
                    if (CreateInf) { Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, "amdfendr.inf"), "x"); }
                    return Export;
                }
                return r;
            }
        }

        DriverCleaner Make(ICommandRunner c, long free = 100L << 30) => new DriverCleaner(c, _root,
            (n, l) => { _restorePoints++; return _rpResult; }, _log.Add, d => 0L, () => free, d => Directory.CreateDirectory(d));

        static DriverEntry Entry(string pub = "oem5.inf", string id = "amdfendr.inf_amd64_x", string inf = "amdfendr.inf", bool can = true) =>
            new DriverEntry { Name = "AMD", Provider = "AMD", PublishedName = pub, PackageId = id, OriginalInf = inf, CanMark = can, VersionText = "1.0" };

        static IReadOnlyList<DriverEntry> L(params DriverEntry[] e) => e;
        static string Cls(Guid g) => "Display";

        [Fact] public void Remove_exports_then_deletes_and_writes_backup_yml()
        {
            var c = new ExportRunner();
            var r = Make(c).Remove(L(Entry()), Cls);
            Assert.Equal(DriverRemoval.Removed, r.Items[0].Value);
            Assert.Equal(2, c.Calls.Count);
            Assert.Equal(Pnp, c.Calls[0].Key);
            Assert.Equal("/export-driver oem5.inf \"" + Path.Combine(_root, "amdfendr.inf_amd64_x") + "\"", c.Calls[0].Value);
            Assert.Equal("/delete-driver oem5.inf", c.Calls[1].Value);
            Assert.DoesNotContain(c.Calls, k => k.Value.Contains("/force") || k.Value.Contains("/uninstall"));
            var b = Make(c).ListBackups().Single();
            Assert.Equal("Display", b.ClassName);
            Assert.Equal("oem5.inf", b.PublishedName);
            Assert.Contains(_log, s => s.Contains("/delete-driver") && s.Contains("exit 0"));
        }

        [Fact] public void Remove_creates_one_restore_point_per_batch()
        {
            var c = new ExportRunner();
            Make(c).Remove(L(Entry(), Entry("oem6.inf", "b_x")), Cls);
            Assert.Equal(1, _restorePoints);
        }

        [Fact] public void Remove_empty_list_does_nothing()
        {
            var c = new ExportRunner();
            var r = Make(c).Remove(L(), Cls);
            Assert.Equal(0, _restorePoints);
            Assert.Empty(c.Calls);
            Assert.Empty(r.Items);
        }

        [Fact] public void Remove_continues_when_restore_point_fails()
        {
            _rpResult = false;
            var r = Make(new ExportRunner()).Remove(L(Entry()), Cls);
            Assert.False(r.RestorePointCreated);
            Assert.Equal(DriverRemoval.Removed, r.Items[0].Value);
        }

        [Fact] public void Export_ok_but_inf_missing_does_not_delete()
        {
            var c = new ExportRunner { CreateInf = false };
            var r = Make(c).Remove(L(Entry()), Cls);
            Assert.Equal(DriverRemoval.ExportFailed, r.Items[0].Value);
            Assert.Single(c.Calls);
            Assert.False(Directory.Exists(Path.Combine(_root, "amdfendr.inf_amd64_x")));
        }

        [Fact] public void Export_failure_does_not_delete()
        {
            var c = new ExportRunner { Export = new CommandResult { ExitCode = 1 } };
            var r = Make(c).Remove(L(Entry()), Cls);
            Assert.Equal(DriverRemoval.ExportFailed, r.Items[0].Value);
            Assert.Single(c.Calls);
        }

        [Fact] public void Existing_backup_folder_is_never_destroyed()
        {
            var dir = Path.Combine(_root, "amdfendr.inf_amd64_x");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "keep.txt"), "x");
            var c = new ExportRunner();
            var r = Make(c).Remove(L(Entry()), Cls);
            Assert.Equal(DriverRemoval.ExportFailed, r.Items[0].Value);
            Assert.Empty(c.Calls);
            Assert.True(File.Exists(Path.Combine(dir, "keep.txt")));
        }

        [Fact] public void Delete_failure_removes_new_backup_and_continues()
        {
            var c = new ExportRunner();
            c.Results[Pnp + " /delete-driver oem5.inf"] = new CommandResult { ExitCode = 1 };
            var r = Make(c).Remove(L(Entry(), Entry("oem6.inf", "b_x", "amdfendr.inf")), Cls);
            Assert.Equal(DriverRemoval.DeleteFailed, r.Items[0].Value);
            Assert.Equal(DriverRemoval.Removed, r.Items[1].Value);
            Assert.False(Directory.Exists(Path.Combine(_root, "amdfendr.inf_amd64_x")));
            Assert.True(Directory.Exists(Path.Combine(_root, "b_x")));
        }

        [Fact] public void Exit_3010_counts_as_success()
        {
            var c = new ExportRunner { Export = new CommandResult { ExitCode = 3010 } };
            c.Results[Pnp + " /delete-driver oem5.inf"] = new CommandResult { ExitCode = 3010 };
            Assert.Equal(DriverRemoval.Removed, Make(c).Remove(L(Entry()), Cls).Items[0].Value);
        }

        [Fact] public void Low_space_skips_package()
        {
            var c = new ExportRunner();
            var r = Make(c, 100L << 20).Remove(L(Entry()), Cls);
            Assert.Equal(DriverRemoval.NoSpace, r.Items[0].Value);
            Assert.Empty(c.Calls);
        }

        [Fact] public void Invalid_names_are_refused()
        {
            var c = new ExportRunner();
            var r = Make(c).Remove(L(Entry("oem5.inf & calc"), Entry(id: "..\\x"), Entry(id: ".."), Entry(inf: "a b.inf"),
                Entry(pub: "oem123456.inf"), Entry(can: false)), Cls);
            Assert.All(r.Items, i => Assert.Equal(DriverRemoval.Invalid, i.Value));
            Assert.Empty(c.Calls);
        }

        [Fact] public void Restore_adds_without_install()
        {
            var c = new ExportRunner();
            var m = Make(c);
            m.Remove(L(Entry()), Cls);
            c.Calls.Clear();
            Assert.True(m.Restore(m.ListBackups().Single()));
            Assert.Equal("/add-driver \"" + Path.Combine(_root, "amdfendr.inf_amd64_x", "amdfendr.inf") + "\"", c.Calls.Single().Value);
            Assert.DoesNotContain("/install", c.Calls.Single().Value);
        }

        [Fact] public void ListBackups_reads_yml_and_ignores_other_folders()
        {
            var c = new ExportRunner();
            var m = Make(c);
            m.Remove(L(Entry()), Cls);
            Directory.CreateDirectory(Path.Combine(_root, "no-card"));
            var bad = Path.Combine(_root, "bad-card");
            Directory.CreateDirectory(bad);
            File.WriteAllText(Path.Combine(bad, "backup.yml"), ": : not yaml [");
            var list = m.ListBackups();
            Assert.Single(list);
            Assert.Equal(Path.Combine(_root, "amdfendr.inf_amd64_x"), list[0].Folder);
        }

        [Fact] public void DeleteBackup_refuses_folder_outside_root()
        {
            var outside = Path.Combine(Path.GetTempPath(), "opticx-outside-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(outside);
            try
            {
                Make(new ExportRunner()).DeleteBackup(new DriverBackup { Folder = outside });
                Assert.True(Directory.Exists(outside));
                var nested = Path.Combine(_root, "a", "b");
                Directory.CreateDirectory(nested);
                Make(new ExportRunner()).DeleteBackup(new DriverBackup { Folder = nested });
                Assert.True(Directory.Exists(nested));
            }
            finally { Directory.Delete(outside, true); }
        }

        [Fact] public void DeleteBackup_deletes_direct_child()
        {
            var d = Path.Combine(_root, "x_1");
            Directory.CreateDirectory(d);
            Make(new ExportRunner()).DeleteBackup(new DriverBackup { Folder = d });
            Assert.False(Directory.Exists(d));
        }
    }
}
