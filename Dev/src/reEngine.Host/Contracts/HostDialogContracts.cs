// @module: reEngine.Host.Contracts.HostDialogContracts
// @purpose: Native cross-platform dialog contracts replacing System.Windows.Forms modal dialogs and pickers.
// @depends-on: System, System.Collections.Generic
// @exports: HostDialogFileFilter, IHostDialogService

namespace reEngine.Host.Contracts;

/// <summary>File extension filter descriptor for native open/save file dialogs.</summary>
/// <param name="Description">Human-readable filter description (e.g., <c>reEngine Packages</c>).</param>
/// <param name="Pattern">Semicolon-delimited glob pattern (e.g., <c>*.recomp;*.recomp.json</c>).</param>
public sealed record HostDialogFileFilter(string Description, string Pattern);

/// <summary>
/// Provides native modal file/folder pickers and prompts without taking any dependency on <c>System.Windows.Forms</c>.
/// Honors <c>FOUNDATION_SUPPRESS_MODALS=1</c> fail-closed for automated headless/sandbox runs.
/// </summary>
public interface IHostDialogService
{
    /// <summary>Opens a native file selection dialog and returns the selected full path, or <see langword="null"/> if cancelled or suppressed.</summary>
    string? ShowOpenFileDialog(string title, IReadOnlyList<HostDialogFileFilter> filters, string? initialDirectory = null, IntPtr ownerHwnd = default);

    /// <summary>Opens a native folder selection dialog and returns the selected directory path, or <see langword="null"/> if cancelled or suppressed.</summary>
    string? ShowSelectFolderDialog(string title, string? initialDirectory = null, IntPtr ownerHwnd = default);

    /// <summary>Displays a Yes/No confirmation prompt and returns <see langword="true"/> if the user confirmed Yes.</summary>
    bool ConfirmYesNo(string message, string title, IntPtr ownerHwnd = default);

    /// <summary>Displays an informational modal prompt when interactive modals are not suppressed.</summary>
    void ShowInfo(string message, string title, IntPtr ownerHwnd = default);
}
