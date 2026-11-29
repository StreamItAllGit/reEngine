// @module: reEngine.App.Program.SdlManager
// @purpose: Launches the pure SDL3 reEngine Suite Manager window with optional Debug-only loopback automation target.
// @depends-on: System, Foundation.Core, reEngine.App.Ui, reEngine.Core, reEngine.Host
// @exports: Program (partial: RunVisibleSdlManager)

using Foundation.Core;
using reEngine.App.Ui;
using reEngine.Core.Associations;
using reEngine.Core.Updates;
using reEngine.Host.Settings;
#if REENGINE_ENABLE_AUTOMATION
using Foundation.Automation;
#endif

namespace reEngine.App;

internal static partial class Program
{
    private static int RunVisibleSdlManager(
        string[] args,
        AppEnvironment appEnv,
        string enginesDir,
        UpdateCoordinator updateCoordinator,
        IFileAssociationStore assocStore,
        string? containmentRoot,
        Action<string, string> log,
        string? initialDecompPath = null,
        string? initialDecompStage = null,
        IReEngineSettingsStore? settingsStore = null)
    {
        var state = new ReEngineSdlManagerState(
            appEnv,
            enginesDir,
            updateCoordinator,
            assocStore,
            log,
            containmentRoot,
            initialDecompPath,
            initialDecompStage,
            settingsStore);

        using var window = new ReEngineSdlManagerWindow(state);
        IAutomationHandle? autoHandle = null;

#if REENGINE_ENABLE_AUTOMATION
        var target = new SdlManagerAutomationTarget(window, state);
        AutomationLoopbackServer? autoServer = AutomationCliHelper.TryCreateForSurface(
            "reengine",
            args,
            target,
            allowedSnapshotRoot: containmentRoot ?? appEnv.DataDirectory);
        if (autoServer is not null)
        {
            autoServer.Start();
            autoHandle = new ServerAutomationHandle(autoServer);
        }
#endif

        return window.RunLoop(autoHandle);
    }

#if REENGINE_ENABLE_AUTOMATION
    private sealed class ServerAutomationHandle(AutomationLoopbackServer server) : IAutomationHandle
    {
        public void Dispose() => server.Dispose();
    }
#endif
}
