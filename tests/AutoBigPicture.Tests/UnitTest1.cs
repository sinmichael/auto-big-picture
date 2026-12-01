using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AutoBigPicture.Tests;

public class HelperTests
{
    [Fact]
    public void HotkeyParser_RecognizesModifiersAndKey()
    {
        bool parsed = HotkeyParser.TryParse("Ctrl+Alt+B", out uint modifiers, out Keys key);

        Assert.True(parsed);
        Assert.Equal(0x0003u, modifiers);
        Assert.Equal(Keys.B, key);
    }

    [Fact]
    public void HotkeyParser_RejectsNumericAndMissingKey()
    {
        Assert.False(HotkeyParser.TryParse("Ctrl+Alt+1", out _, out _));
        Assert.False(HotkeyParser.TryParse("Ctrl+Alt", out _, out _));
        Assert.False(HotkeyParser.TryParse("", out _, out _));
    }

    [Fact]
    public void DeviceMonitor_ReadsNulTerminatedUnicode()
    {
        const string text = "prefix\0suffix";
        IntPtr buffer = Marshal.AllocHGlobal(text.Length * sizeof(char));
        try
        {
            Marshal.Copy(text.ToCharArray(), 0, buffer, text.Length);

            Assert.Equal("prefix", DeviceMonitor.ReadNulTerminatedUnicode(buffer, text.Length));
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    [Fact]
    public void DeviceRuleMatcher_NormalizesAndDescribesDevicePath()
    {
        const string path = @"\\?\hid#vid_2dc8&pid_310b&rev_0100#instance";

        string normalized = DeviceRuleMatcher.Normalize(path);

        Assert.Contains("VID_2DC8&PID_310B", normalized, StringComparison.Ordinal);
        Assert.True(DeviceRuleMatcher.HasVendorId(normalized));
        Assert.Equal("VID_2DC8&PID_310B", DeviceRuleMatcher.Describe(normalized));
    }

    [Fact]
    public void DeviceRuleMatcher_MatchesWholeIdOnly()
    {
        string path = DeviceRuleMatcher.Normalize(@"\\?\hid#vid_2dc8&pid_310b&rev_0100");
        DeviceRuleMatcher.CompiledRule[] rules = DeviceRuleMatcher.Compile(
        [
            new DeviceRule { Id = "VID_2DC8&PID_310" },
            new DeviceRule { Id = "VID_2DC8&PID_310B" },
        ]);

        DeviceRule? match = DeviceRuleMatcher.Match(path, rules);

        Assert.NotNull(match);
        Assert.Equal("VID_2DC8&PID_310B", match.Id);
    }

    [Fact]
    public void DeviceRuleMatcher_CompilesOnlyEnabledRules()
    {
        DeviceRuleMatcher.CompiledRule[] rules = DeviceRuleMatcher.Compile(
        [
            new DeviceRule { Id = "VID_1111&PID_1111", Enabled = false },
            new DeviceRule { Id = "VID_2222&PID_2222" },
        ]);

        Assert.Single(rules);
        Assert.Equal("VID_2222&PID_2222", rules[0].Id);
    }

    [Fact]
    public void ConfigValidator_ClampsTimingAndRepairsHotkey()
    {
        var config = new AppConfig
        {
            CooldownSeconds = -10,
            LaunchDelaySeconds = 999,
            CloseDelaySeconds = 30,
            Hotkey = "Ctrl+Alt+1",
            BigPictureMonitorId = "  DISPLAY1  ",
            DeviceRules = [],
        };

        AppConfig normalized = ConfigValidator.Normalize(config);

        Assert.Equal(0, normalized.CooldownSeconds);
        Assert.Equal(AppLimits.MaxDelaySeconds, normalized.LaunchDelaySeconds);
        Assert.Equal(30, normalized.CloseDelaySeconds);
        Assert.Equal(AppLimits.DefaultHotkey, normalized.Hotkey);
        Assert.Equal("DISPLAY1", normalized.BigPictureMonitorId);
        Assert.Equal(2, normalized.DeviceRules.Count);
    }

    [Fact]
    public void ConfigValidator_CapsAndDeduplicatesRules()
    {
        List<DeviceRule> rules = Enumerable.Range(0, AppLimits.MaxRules + 10)
            .Select(index => new DeviceRule { Id = $"VID_{index:D4}" })
            .ToList();
        rules.Add(new DeviceRule { Id = "vid_0000", Name = "duplicate" });

        AppConfig normalized = ConfigValidator.Normalize(new AppConfig { DeviceRules = rules });

        Assert.Equal(AppLimits.MaxRules, normalized.DeviceRules.Count);
        Assert.Equal("VID_0000", normalized.DeviceRules[0].Id);
        Assert.Equal(
            normalized.DeviceRules.Count,
            normalized.DeviceRules.Select(rule => rule.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void DeviceRule_CloneCreatesIndependentCopy()
    {
        var rule = new DeviceRule { Id = "VID_1234&PID_5678", Name = "Original" };

        DeviceRule copy = rule.Clone();
        copy.Name = "Changed";

        Assert.Equal("Original", rule.Name);
        Assert.Equal("VID_1234&PID_5678", copy.Id);
    }

    [Fact]
    public void SteamPathValidator_AcceptsEmptyAndRejectsNonSteamExecutable()
    {
        Assert.True(SteamPathValidator.TryNormalize("", out string empty, out _));
        Assert.Equal("", empty);
        Assert.False(SteamPathValidator.TryNormalize(@"C:\Windows\notepad.exe", out _, out string? error));
        Assert.Equal("Select the steam.exe file.", error);
    }

    [Fact]
    public void RulePolicy_NormalizesIdsConsistently()
    {
        Assert.Equal("VID_2DC8&PID_310B", RulePolicy.NormalizeId(" vid_2dc8#pid_310b "));
        Assert.Equal(AppLimits.MaxIdLength, RulePolicy.NormalizeId(new string('a', AppLimits.MaxIdLength + 10)).Length);
    }

    [Fact]
    public void RulePolicy_UsesSharedDefaultsAndRejectsBlankIds()
    {
        Assert.False(RulePolicy.IsUsable(new DeviceRule()));
        Assert.False(RulePolicy.IsUsable(new DeviceRule { Id = "   " }));
        Assert.True(RulePolicy.IsUsable(new DeviceRule { Id = "VID_1234" }));
        Assert.Equal(AppLimits.DefaultRuleName, RulePolicy.NormalizeName("8BitDo controller"));
    }

    [Fact]
    public void AppConfig_CloneCreatesIndependentCopy()
    {
        AppConfig original = new();
        AppConfig clone = original.Clone();
        clone.Hotkey = "Ctrl+Shift+X";
        clone.DeviceRules[0].Id = "VID_CHANGED";

        Assert.Equal(AppLimits.DefaultHotkey, original.Hotkey);
        Assert.Equal("VID_2DC8&PID_310B", original.DeviceRules[0].Id);
        Assert.Equal("Ctrl+Shift+X", clone.Hotkey);
    }

    [Fact]
    public void ConfigStore_AppliesLegacyDeviceIdsOnlyWhenRulesAreMissing()
    {
        AppConfig missing = new()
        {
            DeviceRules = [],
            LegacyDeviceIds = ["VID_1111", "", "VID_2222"],
        };
        ConfigStore.ApplyLegacyMigrations(missing, false, []);

        Assert.Equal(2, missing.DeviceRules.Count);
        Assert.All(missing.DeviceRules, rule => Assert.Equal(AppLimits.DefaultRuleName, rule.Name));
        Assert.Equal("VID_1111", missing.DeviceRules[0].Id);

        AppConfig current = new()
        {
            DeviceRules = [new DeviceRule { Id = "VID_KEEP" }],
            LegacyDeviceIds = ["VID_LEGACY"],
        };
        ConfigStore.ApplyLegacyMigrations(current, true, ["monitor"]);

        Assert.Single(current.DeviceRules);
        Assert.Equal("VID_KEEP", current.DeviceRules[0].Id);
    }

    [Fact]
    public void ConfigStore_AppliesLegacyMonitorOnlyWhenCurrentIsBlank()
    {
        AppConfig config = new() { LegacyBigPictureMonitor = 1 };

        ConfigStore.ApplyLegacyMigrations(config, true, ["first", "second", "third"]);

        Assert.Equal("second", config.BigPictureMonitorId);
    }

    [Fact]
    public void StartupRegistryService_RecognizesLegacyCommandOnly()
    {
        Assert.True(StartupRegistryService.IsLegacyStartupCommand(
            @"""C:\Program Files\8BitDo\EightBitDoAutoLaunch.exe"""));
        Assert.False(StartupRegistryService.IsLegacyStartupCommand(
            @"""C:\Program Files\AutoBigPicture\AutoBigPicture.exe"""));
    }

    [Fact]
    public void BigPictureWindowMatcher_MatchesSteamWindowWithoutTitle()
    {
        var matcher = new BigPictureWindowMatcher(new FakeProcessNameLookup("steam"));

        Assert.True(matcher.IsMatch(new WindowSnapshot(
            (IntPtr)1,
            true,
            42,
            "SDL_app",
            string.Empty)));
    }

    [Fact]
    public void BigPictureWindowMatcher_RejectsNonSteamTitleMatch()
    {
        var matcher = new BigPictureWindowMatcher(new FakeProcessNameLookup("explorer"));

        Assert.False(matcher.IsMatch(new WindowSnapshot(
            (IntPtr)2,
            true,
            42,
            string.Empty,
            "Steam Big Picture Mode")));
    }

    [Fact]
    public void BigPictureWindowMatcher_RejectsHiddenSteamWindow()
    {
        var matcher = new BigPictureWindowMatcher(new FakeProcessNameLookup("steam"));

        Assert.False(matcher.IsMatch(new WindowSnapshot(
            (IntPtr)3,
            false,
            42,
            "SDL_app",
            string.Empty)));
    }

    [Fact]
    public void BigPictureWindowDetector_ReturnsFirstMatchingWindow()
    {
        var probe = new FakeWindowProbe([
            new WindowSnapshot((IntPtr)7, true, 1, "Chrome_WidgetWin_1", "Browser"),
            new WindowSnapshot((IntPtr)9, false, 2, "SDL_app", string.Empty),
            new WindowSnapshot((IntPtr)11, true, 3, "SDL_app", string.Empty),
        ]);
        var detector = new BigPictureWindowDetector(
            probe,
            new BigPictureWindowMatcher(new FakeProcessNameLookup("steam")));

        Assert.True(detector.TryFind(out IntPtr handle));
        Assert.Equal((IntPtr)11, handle);
    }

    [Fact]
    public void BigPictureWindowService_UsesInjectedDetector()
    {
        var service = new BigPictureWindowService(new FakeWindowDetector((IntPtr)17));

        Assert.True(service.TryFind(out IntPtr handle));
        Assert.Equal((IntPtr)17, handle);
    }

    [Fact]
    public async Task UiActionScheduler_RunsScheduledAction()
    {
        var scheduler = new UiActionScheduler(new FakeLogger(), new ImmediateUiDispatcher());
        int count = 0;
        using (scheduler)
        {
            scheduler.Schedule(WorkKey.Launch, TimeSpan.FromMilliseconds(10), () => count++);
            await Task.Delay(200);
        }

        Assert.Equal(1, count);
    }

    [Fact]
    public async Task UiActionScheduler_CancelAllPreventsScheduledAction()
    {
        var scheduler = new UiActionScheduler(new FakeLogger(), new ImmediateUiDispatcher());
        int count = 0;
        using (scheduler)
        {
            scheduler.Schedule(WorkKey.Launch, TimeSpan.FromMilliseconds(50), () => count++);
            scheduler.CancelAll();
            await Task.Delay(200);
        }

        Assert.Equal(0, count);
    }

    [Fact]
    public async Task UiActionScheduler_DisposePreventsScheduledAction()
    {
        var scheduler = new UiActionScheduler(new FakeLogger(), new ImmediateUiDispatcher());
        int count = 0;
        scheduler.Schedule(WorkKey.Launch, TimeSpan.FromMilliseconds(50), () => count++);
        scheduler.Dispose();
        await Task.Delay(200);

        Assert.Equal(0, count);
    }

    private sealed class FakeLogger : IAppLogger
    {
        public string LogPath => string.Empty;

        public void Log(string message)
        {
        }

        public void LogFailure(Exception error)
        {
        }

        public void Shutdown()
        {
        }
    }

    private sealed class ImmediateUiDispatcher : IUiDispatcher
    {
        public void Post(Action action) => action();
    }

    private sealed class FakeProcessNameLookup(string processName) : IProcessNameLookup
    {
        public bool IsSteam(int processId) =>
            processId > 0 && string.Equals(processName, "steam", StringComparison.OrdinalIgnoreCase);
    }

    private sealed class FakeWindowProbe(IReadOnlyList<WindowSnapshot> windows) : IWindowProbe
    {
        public IReadOnlyList<WindowSnapshot> EnumerateWindows() => windows;
    }

    private sealed class FakeWindowDetector(IntPtr handle) : IBigPictureWindowDetector
    {
        public bool TryFind(out IntPtr windowHandle)
        {
            windowHandle = handle;
            return handle != IntPtr.Zero;
        }
    }
}
