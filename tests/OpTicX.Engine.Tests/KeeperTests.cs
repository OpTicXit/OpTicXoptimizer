using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Hardware;
using OpTicX.Engine.Install;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class KeeperTests : IDisposable
    {
        class Removal : FakeChange, IRemoval { public Removal(string key, string value) : base(key, value, "off", "on") { } public bool DoneWhenMissing => true; }

        readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-keep-" + Guid.NewGuid().ToString("N"));
        readonly FakeRegistry reg = new FakeRegistry();
        readonly FakeNvidia nv = new FakeNvidia();
        readonly Dictionary<string, IChange[]> changes = new Dictionary<string, IChange[]>();
        public KeeperTests() { Directory.CreateDirectory(dir); }
        public void Dispose() { try { Directory.Delete(dir, true); } catch { } }

        static TweakDefinition Tweak(string id, string category = "system") => new TweakDefinition { Id = id, Type = "toggle", Category = category };
        // A new one each time, like closing the app and opening it again.
        CliContext Open(bool notes = true, params TweakDefinition[] tweaks)
        {
            var c = new CliContext
            {
                Catalog = new OpTicX.Engine.Catalog.Catalog { Tweaks = tweaks.ToList() },
                Engine = new TweakEngine(new BackupStore(Path.Combine(dir, "m"), Path.Combine(dir, "u")), t => changes[t.Id], t => true, _ => { }, () => false) { Tweaks = tweaks },
                NvidiaProfile = new NvidiaProfileStore(nv, Path.Combine(dir, "nv.txt")),
            };
            c.Engine.ProfileValue = c.NvidiaProfile.Wanted;
            if (notes) c.Engine.Kept = c.NvidiaProfile.Kept = new KeptValues(new BackupStore(Path.Combine(dir, "km"), Path.Combine(dir, "ku")), reg);
            return c;
        }
        NvidiaSettingChange Nv(string name, string value) => new NvidiaSettingChange(new NvidiaSettingSpec { Name = name, Applied = value }, nv, value);
        static NvidiaCard Card => NvidiaProfiles.Cards.Single(x => x.Id == "RTX 3050|laptop");

        [Fact] public void What_windows_undoes_comes_back_and_what_the_user_turns_off_does_not()
        {
            var a = new FakeChange("a", "0", "1", "0"); var b = new FakeChange("b", "0", "1", "0"); changes["a"] = new IChange[] { a }; changes["b"] = new IChange[] { b };
            TweakDefinition ta = Tweak("a"), tb = Tweak("b");
            var c = Open(true, ta, tb); c.Engine.Apply(ta); c.Engine.Apply(tb); c.Engine.Revert(tb);
            a.Value = "0"; b.Value = "0"; // an update
            c = Open(true, ta, tb);
            Assert.True(c.Engine.Look(ta).Known); Assert.False(c.Engine.Look(tb).Undone);
            Assert.Equal("a", Assert.Single(Keeper.Run(c).Back)); Assert.Equal("1", a.Value); Assert.Equal("0", b.Value);
            Assert.Empty(Keeper.Run(c).Back); // nothing left to do
            c.Engine.Revert(ta); Assert.Equal("0", a.Value); Assert.Empty(Keeper.Run(Open(true, ta, tb)).Back); // the original is still the first one
        }

        [Fact] public void Another_page_of_opticx_or_a_repair_is_not_windows()
        {
            var a = new FakeChange("a", "0", "1", "0"); changes["a"] = new IChange[] { a }; var t = Tweak("a"); var c = Open(true, t);
            c.Engine.Apply(t); c.Engine.SetValue(a, "5", "power-screen"); Assert.False(c.Engine.Look(t).Undone); Assert.Empty(Keeper.Run(c).Back);
            c.Engine.Apply(t); a.Value = "0"; c.Engine.AcceptAll(); Assert.False(c.Engine.Look(t).Undone); Assert.Empty(Keeper.Run(c).Back); Assert.Equal("0", a.Value);
        }

        [Fact] public void Equilibrio_is_never_swapped_by_what_runs_on_its_own()
        {
            var plan = new FakeChange("p", "0", "1", "0"); var a = new FakeChange("a", "0", "1", "0"); changes["p"] = new IChange[] { plan }; changes["a"] = new IChange[] { a };
            TweakDefinition tp = Tweak("p", "power"), ta = Tweak("a"); tp.Changes = new List<ChangeSpec> { new ChangeSpec { PowerScheme = new PowerSchemeSpec { Applied = "opticx", Default = "balanced" } } };
            var cmd = new FakeCommandRunner(); var active = new CommandResult { Output = "GUID: 5f1d6b3e-7c3a-4a51-9e5d-0f71c1a7e0b3" }; cmd.Results["powercfg.exe /getactivescheme"] = active;
            CliContext Ctx() { var c = Open(true, tp, ta); c.Commands = cmd; c.Registry = reg; c.ProfileFile = Path.Combine(dir, "profile.txt"); c.ReapplyFile = Path.Combine(dir, "reapplied.txt"); return c; }
            File.WriteAllText(Path.Combine(dir, "profile.txt"), "torneo");
            var x = Ctx(); x.Engine.Apply(tp); x.Engine.Apply(ta);

            plan.Value = a.Value = "0"; var kept = Keeper.Run(Ctx()); Assert.Equal("a", Assert.Single(kept.Back)); Assert.Empty(kept.Failed); Assert.Equal("0", plan.Value);
            a.Value = "0"; x = Ctx(); ProfileCheck.Save(x, "torneo", new[] { "p", "a" }); var check = ProfileCheck.Run(x);
            Assert.Equal((1, "a"), (check.Total, Assert.Single(check.Fixed))); Assert.Empty(check.Failed); Assert.Equal("0", plan.Value);
            a.Value = "0"; Assert.Empty(ProfileReapply.Run(Ctx(), new Version(9, 9, 9), "x").Errors); Assert.Equal("10", a.Value + plan.Value);
            a.Value = "0"; Assert.Equal(1, ProfileReapply.ApplyAdded(Ctx(), new[] { "p", "a" }, "torneo", new Version(9, 9, 9), "x").Applied); Assert.Equal("10", a.Value + plan.Value);

            active.Output = "GUID: 381b4222-f694-41f0-9685-ff5bb260df2e"; // any other plan: as always
            Assert.Equal("p", Assert.Single(Keeper.Run(Ctx()).Back)); Assert.Equal("1", plan.Value);
        }

        [Fact] public void Protections_and_apps_are_only_told()
        {
            var a = new FakeChange("a", "0", "1", "0"); var b = new FakeChange("b", "0", "1", "0"); changes["a"] = new IChange[] { a }; changes["b"] = new IChange[] { b };
            TweakDefinition ta = Tweak("a", "security"), tb = Tweak("b", "apps"); tb.Changes = new List<ChangeSpec> { new ChangeSpec { Appx = new AppxSpec { Package = "X", Applied = "absent" } } };
            var c = Open(true, ta, tb); c.Engine.Apply(ta); c.Engine.Apply(tb); a.Value = b.Value = "0";
            Assert.Empty(Keeper.Run(c).Back); Assert.Equal("00", a.Value + b.Value); Assert.True(c.Engine.Look(ta).Undone); Assert.True(c.Engine.Look(tb).Undone);
        }

        [Fact] public void After_a_restore_point_nothing_is_forced_back()
        {
            var a = new FakeChange("a", "0", "1", "0"); changes["a"] = new IChange[] { a }; var t = Tweak("a");
            var c = Open(true, t); Assert.False(c.Engine.Kept.ForgetIfRestored());
            c.Engine.Apply(t); Assert.False(Open(true, t).Engine.Kept.ForgetIfRestored());
            a.Value = "0"; reg.SetValue(@"HKLM\SOFTWARE\OpTicXoptimizer", "KeepStamp", "older", Microsoft.Win32.RegistryValueKind.String);
            c = Open(true, t); Assert.True(c.Engine.Kept.ForgetIfRestored()); Assert.False(c.Engine.Kept.Any); Assert.Empty(Keeper.Run(c).Back); Assert.Equal("0", a.Value);
        }

        [Fact] public void What_is_not_here_counts_as_done_and_does_not_block_the_rest()
        {
            var fax = new Removal("fax", null) { Exists = false }; var maps = new Removal("maps", "on"); changes["s"] = new IChange[] { fax, maps }; changes["gone"] = new IChange[] { fax };
            TweakDefinition s = Tweak("s"), gone = Tweak("gone"); var c = Open(true, s, gone);
            var look = c.Engine.Look(gone); Assert.Equal(TweakState.Applied, look.State); Assert.True(look.Gone);
            Assert.Equal(TweakState.NotApplied, c.Engine.Detect(s)); Assert.True(c.Engine.Apply(s)); Assert.Equal("off", maps.Value); Assert.Equal(0, fax.Writes);
            look = c.Engine.Look(s); Assert.Equal(TweakState.Applied, look.State); Assert.False(look.Gone);
            maps.Value = "on"; Assert.Equal("s", Assert.Single(Keeper.Run(c).Back));
            c.Engine.Revert(s); Assert.Equal("on", maps.Value); c.Engine.Revert(gone); Assert.Equal(0, fax.Writes);
        }

        [Theory, InlineData(true), InlineData(false)] // false: the options were applied by 0.9.18, that kept no notes
        public void Nvidia_profile_over_an_option_is_not_windows_undoing_it(bool notes)
        {
            changes["gl"] = new IChange[] { Nv("OGL_THREAD_CONTROL", "1") }; changes["low"] = new IChange[] { Nv("PRERENDERLIMIT", "1") };
            TweakDefinition gl = Tweak("gl", "gaming"), low = Tweak("low", "gaming"); nv.Set_[0x20C1221E] = 0; nv.Set_[0x007BA09E] = 0;
            var c = Open(notes, gl, low); c.Engine.Apply(gl); c.NvidiaProfile.Apply(Card, "performance"); c.Engine.Apply(low);

            c = Open(true, gl, low); c.Engine.Learn(new[] { low }); // what the app does when it opens
            var look = c.Engine.Look(gl); Assert.False(look.Undone); Assert.True(look.ByProfile); Assert.Equal(TweakState.Applied, c.Engine.Detect(low));
            c.NvidiaProfile.Read(); Assert.Equal("performance", c.NvidiaProfile.Mode); Assert.Equal(0, c.NvidiaProfile.Changed); Assert.Equal(1, c.NvidiaProfile.Yours);
            var r = Keeper.Run(c); Assert.Empty(r.Back); Assert.Equal(0, r.Driver); Assert.Equal(1u, nv.Set_[0x007BA09E]); Assert.Equal(0u, nv.Set_[0x20C1221E]);

            nv.Set_.Clear(); // a new driver starts from nothing
            r = Keeper.Run(c); Assert.Equal("low", Assert.Single(r.Back)); Assert.True(r.Driver > 10);
            Assert.Equal(1u, nv.Set_[0x007BA09E]); Assert.Equal(1u, nv.Set_[0x1057EB71]); c.NvidiaProfile.Read(); Assert.Equal(0, c.NvidiaProfile.Changed);

            c.Engine.Revert(low); Keeper.Run(c); Assert.False(nv.Set_.TryGetValue(0x007BA09E, out var v) && v == 1); // turned off by the user: the profile does not bring it back
        }

        [Fact] public void Half_an_option_set_from_another_page_was_not_undone_by_windows()
        {
            var server = new FakeChange("server", "auto", "disabled", "auto"); var hosts = new FakeChange("hosts", "manual", "disabled", "manual"); changes["share"] = new IChange[] { server, hosts };
            var t = Tweak("share"); var c = Open(false, t); c.Engine.SetValue(server, "disabled", "services-page");
            foreach (var notes in new[] { false, true }) { c = Open(notes, t); Assert.Equal(TweakState.Partial, c.Engine.Look(t).State); Assert.False(c.Engine.Look(t).Undone); Assert.Empty(Keeper.Run(c).Back); }
            server.Value = "auto"; Assert.True(Open(false, t).Engine.Look(t).Undone);
        }

        [Fact] public void Damaged_notes_never_stop_an_option()
        {
            File.WriteAllText(Path.Combine(dir, "km"), "{ broken");
            var a = new FakeChange("a", "0", "1", "0"); changes["a"] = new IChange[] { a }; var t = Tweak("a"); var c = Open(true, t);
            Assert.True(c.Engine.Apply(t)); Assert.Equal("1", a.Value); a.Value = "0"; Assert.True(c.Engine.Look(t).Undone);
        }
    }
}
