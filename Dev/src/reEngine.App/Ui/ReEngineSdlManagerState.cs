// @module: reEngine.App.Ui.ReEngineSdlManagerState
// @purpose: WinForms-free Suite Manager state machine handling shelves, split settings persistence, .recomp launch/verify, and .decomp Bring-Up.
// @depends-on: System, System.Collections.Generic, System.IO, System.Linq, System.Threading, System.Threading.Tasks, Foundation.Core, reEngine.Core, reEngine.Host
// @exports: ManagerShelfKind, ReEngineSdlManagerState

using Foundation.Core;
using reEngine.Core.Associations;
using reEngine.Core.Bootstrap;
using reEngine.Core.Decomp;
using reEngine.Core.Execution;
using reEngine.Core.Manifests;
using reEngine.Core.Resolution;
using reEngine.Core.Updates;
using reEngine.Host.Contracts;
using reEngine.Host.Core;
using reEngine.Host.Settings;

namespace reEngine.App.Ui;

internal enum ManagerShelfKind
{
    Library = 0,
    Engines = 1,
    BringUp = 2
}

internal sealed class ReEngineSdlManagerState
{
    private static readonly string[] Backends = [HostRenderBackendIds.OpenGl, HostRenderBackendIds.Vulkan, HostRenderBackendIds.DirectX, HostRenderBackendIds.ParallelCpu, HostRenderBackendIds.Software];
    private static readonly int[] Scales = [1, 2, 4, 8];
    private static readonly string[] DisplayModes = ["windowed", "borderlessFullscreen", "exclusiveFullscreen"];
    private static readonly string[] AspectModes = ["nativePar", "fourByThree", "squareInteger", "nativeFit", "horPlus16By9", "horPlus21By9"];
    private static readonly string[] VideoFilters = ["nearest", "bilinear", "sharpBilinear", "scanlines", "crtLite", "lcdGrid", "xbrz", "ntscComposite"];
    private static readonly string[] AudioDrivers = ["auto", "wasapi", "pipewire", "alsa", "coreaudio", "directsound"];
    private static readonly string[] AudioPresets = ["off", "crtWarm", "handheldSpeaker"];
    private static readonly string[] InstallProfiles = ["lightweight", "full"];
    private static readonly string[] DecompStages = ["D1", "D2", "D3", "D4", "D5"];

    private readonly AppEnvironment _appEnv;
    private readonly string _enginesDir;
    private readonly UpdateCoordinator _updateCoordinator;
    private readonly IReEngineSettingsStore _settingsStore;
    private readonly IFileAssociationStore _assocStore;
    private readonly IHostDialogService _dialogService;
    private readonly Action<string, string> _log;
    private readonly string? _containmentRoot;
    private readonly object _stateSync = new();
    private ReEngineSettingsBundle _bundle;

    public ManagerShelfKind ActiveShelf { get; private set; } = ManagerShelfKind.Library;
    public bool IsDrawerOpen { get; private set; }
    public bool ShouldClose { get; private set; }
    public int ExitCode { get; private set; }
    public bool IsDirty { get; set; } = true;
    public string StatusText { get; private set; } = "Ready.";
    public string AssocPillText { get; private set; } = "UNREGISTERED";
    public bool AssocRegistered { get; private set; }
    public string DecompPillText { get; private set; } = "LIGHTWEIGHT";
    public string UpdatePillText { get; private set; } = "IDLE";
    public string GetStatusSnapshot() { lock (_stateSync) return StatusText; }
    public string GetUpdatePillSnapshot() { lock (_stateSync) return UpdatePillText; }
    public string[] CopyDecompLogs() { lock (_stateSync) return DecompLogs.ToArray(); }
    public IReadOnlyList<InstalledEngineCandidate> Engines { get; private set; } = Array.Empty<InstalledEngineCandidate>();
    public int SelectedEngineIndex { get; private set; }
    public InstalledEngineCandidate? SelectedEngine => SelectedEngineIndex >= 0 && SelectedEngineIndex < Engines.Count ? Engines[SelectedEngineIndex] : null;
    public DecompDispatchStatusSummary DecompStatus { get; private set; } = new(false, string.Empty, 0, "lightweight");
    public AotCacheStatusSummary AotStatus { get; private set; } = new(string.Empty, 0, 0);
    public ReEngineSettingsBundle Bundle => _bundle;
    public string DataDirectory => _appEnv.DataDirectory;

    public string? LoadedDecompPath { get; private set; }
    public DecompPackageManifest? LoadedDecompManifest { get; private set; }
    public string? ResolvedDecompMediaPath { get; private set; }
    public string DecompMediaSummary { get; private set; } = "No .decomp loaded.";
    public string SelectedDecompStage { get; private set; } = "D3";
    public HostAudioFilterPreset ActiveAudioPreset { get; private set; } = HostAudioFilterPreset.Off;
    public List<string> DecompLogs { get; } = new();

    public ReEngineSdlManagerState(
        AppEnvironment appEnv,
        string enginesDir,
        UpdateCoordinator updateCoordinator,
        IFileAssociationStore assocStore,
        Action<string, string> log,
        string? containmentRoot = null,
        string? initialDecompPath = null,
        string? initialDecompStage = null,
        IReEngineSettingsStore? settingsStore = null,
        IHostDialogService? dialogService = null)
    {
        _appEnv = appEnv ?? throw new ArgumentNullException(nameof(appEnv));
        _enginesDir = enginesDir ?? throw new ArgumentNullException(nameof(enginesDir));
        _updateCoordinator = updateCoordinator ?? throw new ArgumentNullException(nameof(updateCoordinator));
        _assocStore = assocStore ?? throw new ArgumentNullException(nameof(assocStore));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _containmentRoot = containmentRoot;
        _settingsStore = settingsStore ?? new HostSettingsStore(appEnv.DataDirectory, appEnv.ConfigFilePath);
        _dialogService = dialogService ?? HostDialogService.Instance;
        _bundle = _settingsStore.LoadOrMigrate();
        ActiveAudioPreset = HostAudioPresetHelper.Detect(_bundle.Audio);

        RefreshAllState();
        if (!string.IsNullOrWhiteSpace(initialDecompPath))
        {
            ActiveShelf = ManagerShelfKind.BringUp;
            LoadDecompRecipe(initialDecompPath, initialDecompStage);
        }
    }

    public void RefreshAllState()
    {
        Engines = new EngineVersionResolver().DiscoverInstalledEngines(_enginesDir);
        if (SelectedEngineIndex >= Engines.Count) SelectedEngineIndex = 0;

        FileAssociationRecord? assoc = _assocStore.ReadRecompAssociation();
        AssocRegistered = assoc is not null;
        AssocPillText = _assocStore is VirtualRegistryAssociationStore ? (AssocRegistered ? "VIRTUALIZED" : "UNREGISTERED") : (AssocRegistered ? "REGISTERED" : "UNREGISTERED");
        DecompStatus = ReEngineAppStatusHelper.InspectDecompStatus(_enginesDir, _bundle.Core, Engines.Count);
        AotStatus = ReEngineAppStatusHelper.InspectAotCache(_appEnv.DataDirectory);
        DecompPillText = DecompStatus.FormatPillText();
        StatusText = Engines.Count > 0 ? $"Discovered {Engines.Count} engine installation(s)." : $"No engines found under '{_enginesDir}'.";
        IsDirty = true;
    }

    public void SelectShelf(ManagerShelfKind shelf) { ActiveShelf = shelf; IsDirty = true; }
    public void ToggleDrawer() { IsDrawerOpen = !IsDrawerOpen; IsDirty = true; }
    public void SetDrawerVisible(bool visible) { IsDrawerOpen = visible; IsDirty = true; }
    public void RequestClose(int code = 0) { ExitCode = code; ShouldClose = true; IsDirty = true; }

    public string FormatPinnedSummary() =>
        _bundle.Core.PinnedEngineVersions is { Count: > 0 }
            ? string.Join(", ", _bundle.Core.PinnedEngineVersions.Select(kv => $"{kv.Key}={kv.Value}"))
            : "None (auto latest track)";

    public bool InvokeControl(string controlId, IntPtr ownerHwnd = default)
    {
        bool handled = true;
        switch (controlId)
        {
            case "Pill_Library": SelectShelf(ManagerShelfKind.Library); break;
            case "Pill_Engines": SelectShelf(ManagerShelfKind.Engines); break;
            case "Pill_BringUp": SelectShelf(ManagerShelfKind.BringUp); break;
            case "Btn_ToggleDrawer": ToggleDrawer(); break;
            case "Drawer_CloseButton": SetDrawerVisible(false); break;
            case "Btn_Close": RequestClose(0); break;
            case "Cmb_Backend": _bundle.Video.BackendId = Cycle(Backends, _bundle.Video.BackendId); SyncCoreAndSaveVideo($"Backend -> {_bundle.Video.BackendId}"); break;
            case "Cmb_Scale": _bundle.Video.ResolutionScale = Cycle(Scales, _bundle.Video.ResolutionScale); SyncCoreAndSaveVideo($"Scale -> {_bundle.Video.ResolutionScale}x"); break;
            case "Chk_Fullscreen": ToggleFullscreen(); break;
            case "Chk_JitBringup": _bundle.Core.IsJitEnabled = !_bundle.Core.IsJitEnabled; ReEngineAppStatusHelper.SetJitBringup(_bundle.Core, _bundle.Core.IsJitEnabled); SaveCoreChange($"Live JIT -> {(_bundle.Core.IsJitEnabled ? "ON" : "OFF")}"); break;
            case "Chk_PreloadMediaToRam": _bundle.Core.ShouldPreloadMediaToRam = !_bundle.Core.ShouldPreloadMediaToRam; SaveCoreChange($"Preload RAM -> {(_bundle.Core.ShouldPreloadMediaToRam ? "ON" : "OFF")}"); break;
            case "Chk_FastBoot": _bundle.Core.IsFastBootEnabled = !_bundle.Core.IsFastBootEnabled; SaveCoreChange($"Fast Boot -> {(_bundle.Core.IsFastBootEnabled ? "ON" : "OFF")}"); break;
            case "Btn_ResetSafeMode": ClearSafeMode(); break;
            case "Cmb_DisplayMode": _bundle.Video.DisplayMode = Cycle(DisplayModes, _bundle.Video.DisplayMode); _bundle.Video.IsFullscreen = !string.Equals(_bundle.Video.DisplayMode, "windowed", StringComparison.OrdinalIgnoreCase); SyncCoreAndSaveVideo("Display mode updated"); break;
            case "Cmb_AspectRatio": _bundle.Video.AspectRatioMode = Cycle(AspectModes, _bundle.Video.AspectRatioMode); SyncCoreAndSaveVideo("Aspect mode updated"); break;
            case "Cmb_VideoFilter": _bundle.Video.VideoFilterMode = Cycle(VideoFilters, _bundle.Video.VideoFilterMode); SyncCoreAndSaveVideo("Video filter updated"); break;
            case "Chk_Vsync": _bundle.Video.IsVsyncEnabled = !_bundle.Video.IsVsyncEnabled; SyncCoreAndSaveVideo("VSync toggled"); break;
            case "Chk_TrueColor": _bundle.Video.IsTrueColor24BitEnabled = !_bundle.Video.IsTrueColor24BitEnabled; SyncCoreAndSaveVideo("24-bit color toggled"); break;
            case "Chk_Dithering": _bundle.Video.IsDitheringEnabled = !_bundle.Video.IsDitheringEnabled; SyncCoreAndSaveVideo("Dithering toggled"); break;
            case "Cmb_AudioDriver": _bundle.Audio.AudioDriver = Cycle(AudioDrivers, _bundle.Audio.AudioDriver); _settingsStore.SaveAll(_bundle); StatusText = $"Audio driver -> {_bundle.Audio.AudioDriver}"; break;
            case "Chk_AudioMuted": _bundle.Audio.IsAudioMuted = !_bundle.Audio.IsAudioMuted; _settingsStore.SaveAll(_bundle); StatusText = $"Audio muted -> {_bundle.Audio.IsAudioMuted}"; break;
            case "Cmb_AudioFilterPreset": CycleAudioPreset(); break;
            case "Chk_CheckUpdates": _bundle.Core.ShouldCheckUpdates = !_bundle.Core.ShouldCheckUpdates; SaveCoreChange($"Auto check updates -> {_bundle.Core.ShouldCheckUpdates}"); break;
            case "Chk_AutoStage": _bundle.Core.ShouldAutoStagePatches = !_bundle.Core.ShouldAutoStagePatches; SaveCoreChange($"Auto-stage patches -> {_bundle.Core.ShouldAutoStagePatches}"); break;
            case "Cmb_InstallProfile": ReEngineAppStatusHelper.SetInstallProfile(_bundle.Core, Cycle(InstallProfiles, ReEngineAppStatusHelper.GetInstallProfile(_bundle.Core))); SaveCoreChange($"Install profile -> {ReEngineAppStatusHelper.GetInstallProfile(_bundle.Core)}"); break;
            case "Btn_RegisterAssoc": RegisterAssociations(); break;
            case "Btn_PinTrack": PinSelectedEngine(); break;
            case "Btn_ClearPins": ClearPinnedTracks(); break;
            case "Btn_CheckUpdates": _ = CheckUpdatesAsync(); break;
            case "Btn_OpenPackage": OpenPackageWithDialog(ownerHwnd); break;
            case "Btn_VerifyPackage": VerifyPackageWithDialog(ownerHwnd); break;
            case "Btn_OpenDecomp": OpenDecompWithDialog(ownerHwnd); break;
            case "Btn_LocateMedia": LocateDecompMediaWithDialog(ownerHwnd); break;
            case "Cmb_DecompStage": SelectedDecompStage = Cycle(DecompStages, SelectedDecompStage); StatusText = $"Stage -> {SelectedDecompStage}"; break;
            case "Btn_RunStage": _ = RunDecompStageAsync(); break;
            case "Btn_VerifyDecomp": if (!string.IsNullOrWhiteSpace(LoadedDecompPath)) VerifyPackage(LoadedDecompPath); break;
            case "Drawer_ClearPinButton": ClearPinnedTracks(); break;
            default:
                if (controlId.StartsWith("EngineRow_", StringComparison.Ordinal) && int.TryParse(controlId["EngineRow_".Length..], out int idx) && idx >= 0 && idx < Engines.Count)
                { SelectedEngineIndex = idx; StatusText = $"Selected {Engines[idx].EngineId} v{Engines[idx].Version}"; }
                else handled = false;
                break;
        }
        if (handled) IsDirty = true;
        return handled;
    }

    public void LoadDecompRecipe(string packagePath, string? requestedStage = null)
    {
        try
        {
            string fullPath = Path.GetFullPath(packagePath);
            if (!string.IsNullOrWhiteSpace(_containmentRoot)) AppEnvironment.AssertPathContained(fullPath, _containmentRoot);
            DecompPackageManifest manifest = DecompPipelineCoordinator.ParseManifest(fullPath);
            string moduleRoot = Directory.Exists(fullPath) ? fullPath : RecompPackageReader.ResolveModuleRootDirectory(fullPath);
            string? suiteRoot = SuiteMediaTreeWalker.DeriveSuiteRootDirectory(_enginesDir, _appEnv.DataDirectory, _containmentRoot);
            SuiteMediaDiscoveryResult walk = SuiteMediaTreeWalker.Discover(moduleRoot, suiteRoot, manifest.ModuleId, manifest.ExpectedSha256, manifest.PreloadRomDir, _containmentRoot);

            LoadedDecompPath = fullPath;
            LoadedDecompManifest = manifest;
            ResolvedDecompMediaPath = walk.Found ? walk.PrimaryMediaPath : null;
            SelectedDecompStage = !string.IsNullOrWhiteSpace(requestedStage) ? requestedStage.Trim().ToUpperInvariant() : (!string.IsNullOrWhiteSpace(manifest.TargetDecompTier) ? manifest.TargetDecompTier.Trim().ToUpperInvariant() : "D3");
            DecompMediaSummary = walk.Found ? $"Matched {Path.GetFileName(walk.PrimaryMediaPath)}" : "Missing — click Locate Media";
            ActiveShelf = ManagerShelfKind.BringUp;
            AppendDecompLog($"[LOAD] {manifest.Title} ({manifest.ModuleId} -> {manifest.EngineId}, target={SelectedDecompStage})");
            StatusText = walk.Found ? $"Loaded '{Path.GetFileName(fullPath)}' with media ready." : $"Loaded '{Path.GetFileName(fullPath)}': select personal media.";
        }
        catch (Exception ex) { AppendDecompLog($"[ERROR] {ex.Message}"); StatusText = $"Decomp load failed: {ex.Message}"; }
        IsDirty = true;
    }

    public void VerifyPackage(string targetPath)
    {
        string? suiteRoot = SuiteMediaTreeWalker.DeriveSuiteRootDirectory(_enginesDir, _appEnv.DataDirectory, _containmentRoot);
        PackageVerificationReport report = new PackageVerificationService().Verify(targetPath, _enginesDir, _appEnv.DataDirectory, suiteRoot, requireMedia: false, settings: _bundle.Core, containmentRoot: _containmentRoot);
        string summary = $"Verify {report.PackageKind} '{report.ModuleId ?? Path.GetFileName(targetPath)}': passed={report.IsPassed}, exit={report.ExitCode}";
        AppendDecompLog($"[VERIFY] {summary}");
        StatusText = summary;
        _log(report.IsPassed ? "INFO" : "WARN", summary);
        IsDirty = true;
    }

    public void ClearSafeMode()
    {
        _ = new BootCrashSentinel(_appEnv.DataDirectory).Clear();
        _bundle.Core.IsSafeModeActive = false;
        _settingsStore.SaveCore(_bundle.Core);
        StatusText = "Safe Mode cleared; HD packs and overrides restored.";
        IsDirty = true;
    }

    public void RegisterAssociations()
    {
        string exePath = Program.ResolveLauncherExecutablePath();
        FileAssociationRecord rec = _assocStore.RegisterRecompAssociation(exePath);
        _ = _assocStore.RegisterDecompAssociation(exePath);
        _log("INFO", $"UI registered .recomp & .decomp associations: {rec.CommandTemplate}");
        RefreshAllState();
    }

    public void PinSelectedEngine()
    {
        if (SelectedEngine is null) { StatusText = "Select an engine row in Engines shelf to pin."; return; }
        _bundle.Core.PinnedEngineVersions ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _bundle.Core.PinnedEngineVersions[SelectedEngine.EngineId] = SelectedEngine.Version.ToString();
        SaveCoreChange($"Pinned '{SelectedEngine.EngineId}' to v{SelectedEngine.Version}.");
    }

    public void ClearPinnedTracks() { _bundle.Core.PinnedEngineVersions?.Clear(); SaveCoreChange("Cleared pinned engine track overrides."); }

    public async Task CheckUpdatesAsync()
    {
        lock (_stateSync) { UpdatePillText = "CHECKING"; IsDirty = true; }
        try
        {
            IReadOnlyList<InstalledEngineCandidate> engines = new EngineVersionResolver().DiscoverInstalledEngines(_enginesDir);
            MultiEngineUpdateSweepResult sweep = await _updateCoordinator.CheckAllInstalledEnginesAsync(_bundle.Core, engines, _bundle.Core.LastUpdateFeedUrl, allowedLocalFeedRoot: _containmentRoot).ConfigureAwait(false);
            lock (_stateSync)
            {
                UpdatePillText = sweep.NetworkUnavailable ? "OFFLINE" : (sweep.Outcomes.Any(o => o.CompatiblePatchStaged) ? "PATCH STAGED" : "UP TO DATE");
                StatusText = sweep.SummaryMessage;
                IsDirty = true;
            }
        }
        catch (Exception ex)
        {
            lock (_stateSync) { UpdatePillText = "ERROR"; StatusText = $"Update check failed: {ex.Message}"; IsDirty = true; }
        }
    }

    public async Task RunDecompStageAsync()
    {
        if (LoadedDecompManifest is null || string.IsNullOrWhiteSpace(LoadedDecompPath)) return;
        if (!Enum.TryParse(SelectedDecompStage, ignoreCase: true, out DecompStage stage)) stage = DecompStage.D3;
        lock (_stateSync) { StatusText = $"Running {LoadedDecompManifest.ModuleId} {stage}..."; IsDirty = true; }
        try
        {
            string outDir = Path.Combine(_appEnv.DataDirectory, "decomp-output", LoadedDecompManifest.ModuleId);
            if (!string.IsNullOrWhiteSpace(_containmentRoot)) AppEnvironment.AssertPathContained(outDir, _containmentRoot);
            var pArgs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(ResolvedDecompMediaPath)) pArgs["discPath"] = ResolvedDecompMediaPath;
            if (!string.IsNullOrWhiteSpace(_containmentRoot)) pArgs["containmentRoot"] = _containmentRoot;
            var opts = new DecompRunOptions(LoadedDecompPath, outDir, _appEnv.DataDirectory, stage, DryRun: _appEnv.DryRun, Headless: false, PlatformArguments: pArgs);
            DecompDispatchResult res = await new DecompPipelineCoordinator().DispatchAsync(opts, _enginesDir, CancellationToken.None).ConfigureAwait(false);
            string msg = res.UnbuiltEngineError is not null ? res.UnbuiltEngineError.FormatMessage() : res.DiagnosticMessage;
            AppendDecompLog($"[{(res.Success ? "PASS" : "FAIL")}] {msg}");
            lock (_stateSync) { StatusText = msg; IsDirty = true; }
        }
        catch (Exception ex)
        {
            AppendDecompLog($"[ERROR] {ex.Message}");
            lock (_stateSync) { StatusText = ex.Message; IsDirty = true; }
        }
    }

    private void ToggleFullscreen()
    {
        bool nextFs = !_bundle.Video.IsFullscreen;
        string nextMode = nextFs ? (_bundle.Video.DisplayMode == "exclusiveFullscreen" ? "exclusiveFullscreen" : "borderlessFullscreen") : "windowed";
        _bundle.Video.IsFullscreen = nextFs;
        _bundle.Video.DisplayMode = nextMode;
        SyncCoreAndSaveVideo($"Default fullscreen {(nextFs ? "enabled" : "disabled")} ({nextMode}).");
    }

    private void CycleAudioPreset()
    {
        string next = Cycle(AudioPresets, HostAudioPresetHelper.ToId(ActiveAudioPreset));
        ActiveAudioPreset = next switch { "crtWarm" => HostAudioFilterPreset.CrtWarm, "handheldSpeaker" => HostAudioFilterPreset.HandheldSpeaker, _ => HostAudioFilterPreset.Off };
        HostAudioPresetHelper.Apply(_bundle.Audio, ActiveAudioPreset);
        _settingsStore.SaveAll(_bundle);
        StatusText = $"Audio filter preset -> {next}";
    }

    private void SaveCoreChange(string status) { _settingsStore.SaveAll(_bundle); StatusText = status; }
    private void SyncCoreAndSaveVideo(string status)
    {
        _bundle.Core.BackendId = _bundle.Video.BackendId;
        _bundle.Core.ResolutionScale = _bundle.Video.ResolutionScale;
        _bundle.Core.AspectRatioMode = _bundle.Video.AspectRatioMode;
        _bundle.Core.IsFullscreen = _bundle.Video.IsFullscreen;
        _settingsStore.SaveAll(_bundle);
        StatusText = status;
    }
    private void OpenPackageWithDialog(IntPtr hwnd) { string? path = _dialogService.ShowOpenFileDialog("Open .recomp Package", [new("reEngine Packages", "*.recomp;*.recomp.json"), new("All Files", "*.*")], null, hwnd); if (string.IsNullOrWhiteSpace(path)) return; _ = LaunchPackageAsync(path); }
    private void VerifyPackageWithDialog(IntPtr hwnd) { string? path = _dialogService.ShowOpenFileDialog("Verify Package", [new("Packages", "*.recomp;*.decomp;*.json"), new("All Files", "*.*")], null, hwnd); if (!string.IsNullOrWhiteSpace(path)) VerifyPackage(path); }
    private void OpenDecompWithDialog(IntPtr hwnd) { string? path = _dialogService.ShowOpenFileDialog("Open .decomp Recipe", [new("Decomp Modules", "*.decomp;*.decomp.json"), new("All Files", "*.*")], null, hwnd); if (!string.IsNullOrWhiteSpace(path)) LoadDecompRecipe(path); }

    private void LocateDecompMediaWithDialog(IntPtr hwnd)
    {
        if (LoadedDecompManifest is null || string.IsNullOrWhiteSpace(LoadedDecompPath)) return;
        string? chosen = _dialogService.ShowOpenFileDialog("Locate Personal Media", [new("Disc & ROM Media", "*.cue;*.bin;*.iso;*.chd;*.nes;*.fds;*.7z;*.zip"), new("All Files", "*.*")], null, hwnd);
        if (string.IsNullOrWhiteSpace(chosen)) return;
        string full = Path.GetFullPath(chosen);
        if (!string.IsNullOrWhiteSpace(_containmentRoot)) AppEnvironment.AssertPathContained(full, _containmentRoot);
        ResolvedDecompMediaPath = full;
        DecompMediaSummary = $"Selected {Path.GetFileName(full)}";
        StatusText = $"Selected media: {Path.GetFileName(full)}";
        AppendDecompLog($"[MEDIA] Using personal media: '{full}'.");
    }

    private async Task LaunchPackageAsync(string path)
    {
        lock (_stateSync) { StatusText = $"Launching '{Path.GetFileName(path)}'..."; IsDirty = true; }
        try
        {
            var opts = new RecompLaunchOptions { BackendId = _bundle.Video.BackendId, ResolutionScale = _bundle.Video.ResolutionScale, Fullscreen = _bundle.Video.IsFullscreen, JitBringup = _bundle.Core.IsJitEnabled };
            int code = await new RecompLaunchCoordinator(_updateCoordinator, _log, _settingsStore).LaunchAsync(path, _enginesDir, _bundle, _appEnv, _containmentRoot, opts, CancellationToken.None).ConfigureAwait(false);
            lock (_stateSync) { StatusText = code == 0 ? $"Launched '{Path.GetFileName(path)}' cleanly." : $"Launch exited with code {code}."; IsDirty = true; }
        }
        catch (Exception ex)
        {
            lock (_stateSync) { StatusText = $"Launch blocked: {ex.Message}"; IsDirty = true; }
        }
    }

    private void AppendDecompLog(string line) { lock (_stateSync) { DecompLogs.Add(line); if (DecompLogs.Count > 24) DecompLogs.RemoveAt(0); } }
    private static T Cycle<T>(IReadOnlyList<T> items, T current) { int idx = -1; for (int i = 0; i < items.Count; i++) if (EqualityComparer<T>.Default.Equals(items[i], current)) { idx = i; break; } return items[(idx + 1) % items.Count]; }
    public static IReadOnlyList<string> SupportedBackends => Backends;
}

internal static class HostAudioPresetHelper
{
    public static HostAudioFilterPreset Detect(ReEngineAudioSettings audio) =>
        audio.AudioLowPassHz == 4800 && audio.AudioHighPassHz == 0 ? HostAudioFilterPreset.CrtWarm
            : (audio.AudioLowPassHz == 6500 && audio.AudioHighPassHz >= 300 ? HostAudioFilterPreset.HandheldSpeaker : HostAudioFilterPreset.Off);

    public static void Apply(ReEngineAudioSettings audio, HostAudioFilterPreset preset)
    {
        (audio.AudioLowPassHz, audio.AudioHighPassHz) = preset switch
        {
            HostAudioFilterPreset.CrtWarm => (4800, 0),
            HostAudioFilterPreset.HandheldSpeaker => (6500, 350),
            _ => (0, 0)
        };
    }

    public static string ToId(HostAudioFilterPreset preset) => preset switch
    {
        HostAudioFilterPreset.CrtWarm => "crtWarm",
        HostAudioFilterPreset.HandheldSpeaker => "handheldSpeaker",
        _ => "off"
    };
}
