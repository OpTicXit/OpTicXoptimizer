using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using OpTicX.App.Infrastructure;
using OpTicX.App.Mouse;
using OpTicX.App.ViewModels;
using OpTicX.Engine.SystemAccess;
using Xunit;

public class MouseCheckTests
{
    class FakePointer : IPointerSettings
    {
        public PointerState State = new PointerState { Speed = 14, Acceleration = true, ScrollLines = 3 };
        public List<string> Writes = new List<string>();
        public PointerState Read() => new PointerState { Speed = State.Speed, Acceleration = State.Acceleration, ScrollLines = State.ScrollLines };
        public void Write(int speed, bool acceleration) { Writes.Add(speed + "/" + acceleration); State.Speed = speed; State.Acceleration = acceleration; }
    }

    static MouseTestViewModel Vm(FakePointer p, IReadOnlyList<PointingDeviceInfo> devices = null)
    {
        var loc = new Localizer(Path.Combine(Path.GetTempPath(), "opticx-mouse-" + Guid.NewGuid().ToString("N") + ".txt"), new CultureInfo("en-US"));
        loc.Resource = k => k == "Mouse.PointerNow" ? "{0}|{1}|{2}" : k == "Mouse.ChatterFound" ? "chatter {0}" : k;
        return new MouseTestViewModel(loc, null, p, () => devices ?? new PointingDeviceInfo[0]);
    }

    [Fact]
    public void SpeedBars_LightUpToTheWindowsSpeed()
    {
        var vm = Vm(new FakePointer());
        Assert.Equal(20, vm.SpeedBars.Count);
        Assert.Equal(14, vm.SpeedBars.Count(b => b.Lit));
        Assert.True(vm.SpeedBars[19].Height > vm.SpeedBars[0].Height);
    }

    [Fact]
    public void Chatter_is_a_press_within_25ms_of_the_same_buttons_release()
    {
        var c = new MouseCheck();
        c.Down("Left", 0); c.Up("Left", 60); c.Down("Left", 70);  // 10 ms after release: chatter
        c.Up("Left", 150); c.Down("Left", 210);                    // 60 ms: a fast double click, not chatter
        c.Down("Right", 410);                                      // other button: not chatter
        Assert.Equal(1, c.Chatter("Left"));
        Assert.Equal(0, c.Chatter("Right"));
        Assert.Equal(3, c.Presses("Left"));
        c.Wheel(120); c.Wheel(-120);
        Assert.True(c.Seen("WheelUp") && c.Seen("WheelDown") && c.Seen("Right"));
        Assert.False(c.Seen("XButton1"));
    }

    [Fact]
    public void Gaming_settings_write_speed10_no_accel_and_undo_restores()
    {
        var p = new FakePointer();
        var vm = Vm(p);
        Assert.Equal("14|Mouse.On|3", vm.PointerText);
        Assert.Equal("Mouse.PointerAdvice", vm.PointerVerdict);
        Assert.False(vm.UndoGaming.CanExecute(null));
        vm.ApplyGaming.Execute(null);
        Assert.Equal(new[] { "10/False" }, p.Writes);
        Assert.Equal("Mouse.PointerGood", vm.PointerVerdict);
        vm.UndoGaming.Execute(null);
        Assert.Equal(new[] { "10/False", "14/True" }, p.Writes);
        Assert.False(vm.UndoGaming.CanExecute(null));
    }

    [Fact]
    public void Check_lists_buttons_chatter_and_devices()
    {
        var vm = Vm(new FakePointer(), new[] { new PointingDeviceInfo { Name = "HID mouse", Status = "OK", Ok = true }, new PointingDeviceInfo { Name = "Pad", Status = "Error", Ok = false } });
        vm.ButtonDown("Left", 0); vm.ButtonUp("Left", 10); vm.ButtonDown("Left", 30);
        Assert.Contains("✓ Mouse.Btn.Left · 2", vm.ButtonLines);
        Assert.Contains("○ Mouse.Btn.Right", vm.ButtonLines);
        Assert.Equal("chatter Mouse.Btn.Left (1)", vm.ChatterText);
        Assert.Equal(new[] { "✓ HID mouse", "⚠ Pad · Mouse.DeviceProblem (Error)" }, vm.DeviceLines);
        vm.ResetCheck.Execute(null);
        Assert.Equal("Mouse.ChatterNone", vm.ChatterText);
    }
}
