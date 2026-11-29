// @module: reEngine.Tests.AppV070SdlManagerAndPurityTests
// @purpose: Isolated v0.7.0 tests for HostDialogService, CLI v0.7.0 parity & routing, SDL3 Manager UI, and zero WinForms Release purity.
// @depends-on: System, System.Collections.Generic, System.IO, System.Linq, System.Reflection, System.Reflection.Metadata, System.Reflection.PortableExecutable, Foundation.Core, reEngine.App, reEngine.Core, reEngine.Host, reEngine.Launcher, Xunit
// @exports: AppV070SdlManagerAndPurityTests

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Foundation.Core;
using reEngine.App;
using reEngine.App.Ui;
using reEngine.Core.Associations;
using reEngine.Core.Manifests;
using reEngine.Core.Resolution;
using reEngine.Core.Updates;
using reEngine.Host.Contracts;
using reEngine.Host.Core;
using reEngine.Host.Settings;
using reEngine.Launcher;
using Xunit;

namespace reEngine.Tests;

public sealed class AppV070SdlManagerAndPurityTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "reengine_v070_app_" + Guid.NewGuid().ToString("N"));

    public AppV070SdlManagerAndPurityTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { System.Diagnostics.Trace.WriteLine(ex.Message); }
    }

    [Fact]
    public void HostDialogService_HonorsSuppressModals_AndFormatsFilterString()
    {
        string? prev = Environment.GetEnvironmentVariable("FOUNDATION_SUPPRESS_MODALS");
        try
        {
            Environment.SetEnvironmentVariable("FOUNDATION_SUPPRESS_MODALS", "1");
            Assert.Null(HostDialogService.Instance.ShowOpenFileDialog("Pick", [new("Modules", "*.recomp")], _tempRoot));
            Assert.Null(HostDialogService.Instance.ShowSelectFolderDialog("Dir", _tempRoot));
            Assert.False(HostDialogService.Instance.ConfirmYesNo("Continue?", "Test"));

            string win32Filter = HostDialogService.BuildWin32FilterString([new("Modules", "*.recomp"), new("All", "*.*")]);
            Assert.Contains("Modules (*.recomp)\0*.recomp\0", win32Filter, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("FOUNDATION_SUPPRESS_MODALS", prev);
        }
    }

    [Fact]
    public void LauncherArgsHelper_ValueOptionsParity_AndV070CliRouting()
    {
        Assert.Equal(LauncherArgsHelper.ValueOptions, RecompLaunchOptions.ValueOptions);

        var env = new AppEnvironment("reengine", ["--data-dir", _tempRoot]);
        RecompLaunchOptions opts = RecompLaunchOptions.FromArgs(
            [
                "--pause-on-focus-loss", "--bg-controller-input", "--invert-look-y",
                "--prompt-glyphs", "switch", "--fast-text", "--flash-reduction",
                "--colorblind-mode", "tritanopia", "--subtitles"
            ],
            env);

        Assert.True(opts.ShouldPauseOnFocusLoss);
        Assert.True(opts.AllowBackgroundControllerInput);
        Assert.True(opts.InvertLookY);
        Assert.Equal(HostPromptGlyphMode.Nintendo, opts.PromptGlyphMode);
        Assert.True(opts.IsFastTextEnabled);
        Assert.True(opts.IsFlashReductionEnabled);
        Assert.Equal(HostColorblindMode.Tritanopia, opts.ColorblindMode);
        Assert.True(opts.IsSubtitlesEnabled);

        var v070Eng = new InstalledEngineCandidate("reStation", new SemVer(0, 7, 0), Path.Combine(_tempRoot, "e070"), Path.Combine(_tempRoot, "e070", "app.exe"), "release");
        var v061Eng = new InstalledEngineCandidate("reStation", new SemVer(0, 6, 1), Path.Combine(_tempRoot, "e061"), Path.Combine(_tempRoot, "e061", "app.exe"), "release");
        Assert.True(RecompLaunchFlagRouter.Supports070Routing(v070Eng));
        Assert.False(RecompLaunchFlagRouter.Supports070Routing(v061Eng));

        var manifest = new RecompPackageManifest { ModuleId = "demo-mod", Title = "Demo", Version = "1.0.0", EngineId = "reStation", CompatibleEngineTrack = "0.7.x" };
        var args070 = new List<string>();
        RecompLaunchFlagRouter.AppendRoutedFlags(args070, opts, manifest, v070Eng, bundle: null, null);
        Assert.Contains("--pause-on-focus-loss", args070);
        Assert.Contains("--prompt-glyphs", args070);
        Assert.Contains("nintendo", args070);
        Assert.Contains("--colorblind-mode", args070);
        Assert.Contains("tritanopia", args070);

        var warns = new List<string>();
        var args061 = new List<string>();
        RecompLaunchFlagRouter.AppendRoutedFlags(args061, opts, manifest, v061Eng, bundle: null, (lvl, msg) => warns.Add($"{lvl}:{msg}"));
        Assert.DoesNotContain("--prompt-glyphs", args061);
        Assert.DoesNotContain("--colorblind-mode", args061);
        Assert.Contains(warns, w => w.Contains("pre-0.7.0", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void SdlManagerState_TransitionsShelvesPinsAndGeneratesVisibleControls()
    {
        string dataDir = Path.Combine(_tempRoot, "mgr_data");
        string engDir = Path.Combine(_tempRoot, "mgr_engines");
        string verDir = Path.Combine(engDir, "reStation", "v0.7.0");
        string engExe = Path.Combine(verDir, "reStation.exe");
        Directory.CreateDirectory(verDir);
        File.WriteAllBytes(engExe, [0x4D, 0x5A]);
        File.WriteAllText(Path.Combine(verDir, ".ready"), "ready");
        File.WriteAllText(Path.Combine(verDir, "engine.manifest.json"), """{"schemaVersion":1,"engineId":"reStation","version":"0.7.0","executableRelativePath":"reStation.exe"}""");

        var env = new AppEnvironment("reengine", ["--data-dir", dataDir]);
        var store = new HostSettingsStore(env.DataDirectory, env.ConfigFilePath);
        var state = new ReEngineSdlManagerState(
            env, engDir, new UpdateCoordinator(env.DataDirectory, env.ConfigFilePath),
            new VirtualRegistryAssociationStore(dataDir, _tempRoot), (_, _) => { }, _tempRoot, settingsStore: store);

        Assert.Single(state.Engines);
        Assert.True(state.InvokeControl("Pill_Engines"));
        Assert.Equal(ManagerShelfKind.Engines, state.ActiveShelf);
        Assert.True(state.InvokeControl("Btn_PinTrack"));
        Assert.Contains("reStation=0.7.0", state.FormatPinnedSummary(), StringComparison.Ordinal);

        Assert.True(state.InvokeControl("Pill_BringUp"));
        Assert.Equal(ManagerShelfKind.BringUp, state.ActiveShelf);
        Assert.True(state.InvokeControl("Cmb_DecompStage"));
        Assert.Equal("D4", state.SelectedDecompStage);

        var canvas = new PixelOverlayCanvas(1280, 720);
        IReadOnlyList<HostWidgetBounds> widgets = SdlManagerShelfRenderers.Render(canvas, state);
        Assert.Contains(widgets, w => w.ControlId == "Btn_RunStage");
        Assert.Contains(canvas.Buffer, b => b != 0);
    }

    [Fact]
    public void ReleaseAssemblies_HaveZeroWinFormsOrFoundationUiReferences()
    {
        string baseDir = AppContext.BaseDirectory;
        bool isReleaseBase = baseDir.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase);
        if (!isReleaseBase) return; // Enforced strictly during Release configuration builds/tests.

        foreach (string dllName in new[] { "reEngine.Core.dll", "reEngine.Host.dll", "reEngine.dll", "reEngine.Installer.dll" })
        {
            string fullPath = Path.Combine(baseDir, dllName);
            if (!File.Exists(fullPath)) continue;
            string[] refs = ReadAssemblyReferences(fullPath);
            Assert.DoesNotContain("System.Windows.Forms", refs, StringComparer.OrdinalIgnoreCase);
            Assert.DoesNotContain("Foundation.UI", refs, StringComparer.OrdinalIgnoreCase);
            Assert.DoesNotContain("Foundation.Automation", refs, StringComparer.OrdinalIgnoreCase);
        }
    }

    private static string[] ReadAssemblyReferences(string dllPath)
    {
        using FileStream fs = File.OpenRead(dllPath);
        using var pe = new PEReader(fs);
        MetadataReader md = pe.GetMetadataReader();
        var list = new List<string>(md.AssemblyReferences.Count);
        foreach (AssemblyReferenceHandle handle in md.AssemblyReferences)
        {
            list.Add(md.GetString(md.GetAssemblyReference(handle).Name));
        }
        return list.ToArray();
    }
}
