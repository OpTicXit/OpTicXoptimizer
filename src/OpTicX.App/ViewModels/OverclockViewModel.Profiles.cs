using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Overclock.Macm;

namespace OpTicX.App.ViewModels
{
    public class GpuProfileRow
    {
        public int Slot { get; set; }
        public string Name { get; set; }
        public string Values { get; set; }
        public ICommand Apply { get; set; }
    }

    /// <summary>Five profiles for the graphics card, one per MSI Afterburner slot, each a share of the limit "Find the limit" proved stable on this PC.</summary>
    public partial class OverclockViewModel
    {
        IReadOnlyList<GpuProfileRow> gpuProfiles = new GpuProfileRow[0];
        string profilesText;
        RelayCommand saveProfiles;

        public IReadOnlyList<GpuProfileRow> GpuProfiles { get => gpuProfiles; private set => Set(ref gpuProfiles, value); }
        public bool HasGpuProfiles => gpuProfiles.Count > 0;
        public string ProfilesText { get => profilesText ?? ""; private set { profilesText = value; Raise(nameof(ProfilesText)); } }
        public ICommand SaveProfiles => saveProfiles ?? (saveProfiles = new RelayCommand(_ => { var __ = SaveProfilesAsync(); }, _ => HasGpuProfiles && scan?.Exe != null && !runner.IsBusy));

        Dictionary<string, int> VerifiedFor(MacmGpu g) => g == null || ctx.GpuStepper == null ? null : OpTicX.Engine.Overclock.GpuProfiles.Verified(ctx.GpuStepper.State(g.GpuId));

        /// <summary>Called by RenderGpu: the rows follow the selected card and its tested values.</summary>
        void RenderProfiles()
        {
            var g = selectedGpu;
            Dictionary<string, int> verified = null;
            if (g != null && gpuState == GpuState.Ready && !runner.IsBusy)
                try { verified = VerifiedFor(g); } catch (Exception e) { ctx.Log?.Invoke("error | gpu profiles | " + e.Message); }
            GpuProfiles = verified == null ? new GpuProfileRow[0] : Enumerable.Range(1, 5).Select(slot => new GpuProfileRow
            {
                Slot = slot,
                Name = string.Format(loc.Text("Overclock.Profile.Name"), slot, loc.Text("Overclock.Profile." + slot)),
                Values = Describe(OpTicX.Engine.Overclock.GpuProfiles.For(g, verified, slot)),
                Apply = new RelayCommand(_ => { var __ = ApplyProfileAsync(slot); }, _ => !runner.IsBusy),
            }).ToList();
            Raise(nameof(HasGpuProfiles)); saveProfiles?.RaiseCanExecuteChanged();
            if (g != null && gpuState == GpuState.Ready && verified == null) ProfilesText = loc.Text("Overclock.Profile.NeedTest");
            else if (verified != null && profilesText == loc.Text("Overclock.Profile.NeedTest")) ProfilesText = "";
        }

        string Describe(Dictionary<string, int> values) => values.Count == 0 ? loc.Text("Overclock.Profile.Factory")
            : string.Join(" · ", values.Select(kv => loc.Text("Overclock.Control." + kv.Key) + " " + GpuControlRowViewModel.Format(kv.Key, kv.Value)));

        async Task ApplyProfileAsync(int slot)
        {
            var g = selectedGpu;
            if (runner.IsBusy || g == null) return;
            if (slot == 5 && (confirm == null || !confirm(loc.Text("Overclock.Profile.ConfirmTop")))) return;
            var r = MacmApplyResult.NotAvailable;
            if (await Op(() => r = ctx.GpuStepper.ApplyProfile(g, slot)))
                ProfilesText = r == MacmApplyResult.Applied ? string.Format(loc.Text("Overclock.Profile.Applied"), slot) : string.Format(loc.Text("Overclock.RestoreFailed"), DescribeRevert(r));
            await AnalyzeAsync(false);
        }

        async Task SaveProfilesAsync()
        {
            var g = selectedGpu; var exe = scan?.Exe;
            if (runner.IsBusy || g == null || exe == null) return;
            var path = AfterburnerProfiles.File(exe, g.GpuId);
            if (!confirm?.Invoke(string.Format(loc.Text("Overclock.Profile.ConfirmSave"), path)) ?? true) return;
            Exception error = null;
            await runner.RunAsync(() =>
            {
                try
                {
                    var verified = VerifiedFor(g);
                    if (verified == null) throw new InvalidOperationException(loc.Text("Overclock.Profile.NeedTest"));
                    for (var slot = 1; slot <= 5; slot++) AfterburnerProfiles.Write(path, slot, OpTicX.Engine.Overclock.GpuProfiles.For(g, verified, slot));
                    ctx.Log?.Invoke("overclock | " + g.GpuId + " | 5 profiles saved in Afterburner | " + path);
                }
                catch (Exception e) { error = e; ctx.Log?.Invoke("error | gpu profiles | " + e.Message); }
            });
            ProfilesText = error == null ? loc.Text("Overclock.Profile.Saved") : string.Format(loc.Text("Tool.Failed"), error.Message);
        }
    }
}
