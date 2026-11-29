// @module: reEngine.Installer.ReEngineWizardPathNormalizer
// @purpose: Live Setup Wizard folder auto-sorting into <parent>\reEngine and companion engines\ root resolution using pure Win32 WizardControl APIs.
// @depends-on: System, System.Collections.Generic, System.IO, System.Linq, Foundation.Installer
// @exports: ReEngineWizardPathNormalizer

using Foundation.Installer;

namespace reEngine.Installer;

/// <summary>
/// Normalizes interactive Setup Wizard directory selections so choosing a generic parent folder
/// (for example <c>&lt;custom-dir&gt;\Misc</c>) sorts <c>reEngine</c> into <c>&lt;parent&gt;\reEngine</c>
/// and keeps companion <c>engines\</c> nested cleanly under <c>&lt;reEngineDir&gt;\engines\</c> unless
/// an umbrella <c>reEngine\</c> suite root already exists.
/// </summary>
internal static class ReEngineWizardPathNormalizer
{
    public static string NormalizeWizardReEngineDir(string? rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
        {
            return string.Empty;
        }

        string normalized = NormalizeTrimmedFullPath(rawPath);
        string leaf = Path.GetFileName(normalized);
        if (string.Equals(leaf, "reEngine", StringComparison.OrdinalIgnoreCase))
        {
            return normalized;
        }

        if (File.Exists(Path.Combine(normalized, "reEngine.exe")) ||
            File.Exists(Path.Combine(normalized, "app", "reEngine.exe")) ||
            File.Exists(Path.Combine(normalized, "reEngine.Core.dll")) ||
            Directory.Exists(Path.Combine(normalized, "engines")))
        {
            return normalized;
        }

        return Path.Combine(normalized, "reEngine");
    }

    public static string ResolvePreferredSuiteInstallDir(string reEngineInstallDir, string? explicitSuiteDir = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitSuiteDir))
        {
            return NormalizeTrimmedFullPath(explicitSuiteDir);
        }

        string normalized = NormalizeTrimmedFullPath(reEngineInstallDir);
        DirectoryInfo? parent = Directory.GetParent(normalized);
        if (parent is not null &&
            !string.Equals(parent.FullName, Path.GetPathRoot(parent.FullName), StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(parent.Name, "reEngine", StringComparison.OrdinalIgnoreCase) ||
                Directory.Exists(Path.Combine(parent.FullName, "engines")) ||
                Directory.Exists(Path.Combine(parent.FullName, "toolchain")))
            {
                return parent.FullName;
            }
        }

        return normalized;
    }

    public static string ResolvePreferredEnginesRootDir(string reEngineInstallDir, string? explicitSuiteDir = null)
    {
        string suiteRoot = ResolvePreferredSuiteInstallDir(reEngineInstallDir, explicitSuiteDir);
        return Path.Combine(suiteRoot, "engines");
    }

    public static void ApplyInstallAutoSort(InstallerWizardForm wizard) =>
        ApplyInstallAutoSortCore(wizard, ref _lastSyncedSuiteDefault, ref _userCustomizedProfileDefault, ref _userCustomizedSuiteDefault);

    private static bool _userCustomizedSuiteDefault;
    private static bool _userCustomizedProfileDefault;
    private static string _lastSyncedSuiteDefault = string.Empty;

    public static void WireWizardAutoSortHandlers(InstallerWizardForm wizard)
    {
        ArgumentNullException.ThrowIfNull(wizard);

        bool updating = false;
        bool userCustomizedSuiteDir = false;
        bool userCustomizedProfile = false;
        string lastSyncedSuite = NormalizeTrimmedFullPath(wizard.SecondaryDirTextBox.Text);

        void RunSort()
        {
            if (updating) return;
            updating = true;
            try
            {
                ApplyInstallAutoSortCore(wizard, ref lastSyncedSuite, ref userCustomizedProfile, ref userCustomizedSuiteDir);
            }
            finally
            {
                updating = false;
            }
        }

        void MarkSecondaryCustomizedIfChanged()
        {
            if (updating) return;
            string currentSuite = NormalizeTrimmedFullPath(wizard.SecondaryDirTextBox.Text);
            if (!string.Equals(currentSuite, lastSyncedSuite, StringComparison.OrdinalIgnoreCase))
            {
                userCustomizedSuiteDir = true;
            }
        }

        wizard.LightweightProfileRadioButton.CheckedChanged += (_, _) => { if (!updating) userCustomizedProfile = true; };
        wizard.FullProfileRadioButton.CheckedChanged += (_, _) => { if (!updating) userCustomizedProfile = true; };
        wizard.BrowseButton.Click += (_, _) => RunSort();
        wizard.PrimaryButton.Click += (_, _) => RunSort();
        wizard.SecondaryDirTextBox.TextChanged += (_, _) => MarkSecondaryCustomizedIfChanged();

        WizardButton? secondaryBrowse = FindSecondaryBrowseButton(wizard);
        if (secondaryBrowse is not null)
        {
            secondaryBrowse.Click += (_, _) => MarkSecondaryCustomizedIfChanged();
        }
    }

    private static WizardButton? FindSecondaryBrowseButton(InstallerWizardForm wizard)
    {
        foreach (WizardButton btn in wizard.Controls.OfType<WizardButton>())
        {
            if (!ReferenceEquals(btn, wizard.BrowseButton) &&
                !ReferenceEquals(btn, wizard.PrimaryButton) &&
                !ReferenceEquals(btn, wizard.CancelButton) &&
                !ReferenceEquals(btn, wizard.DetailsToggleButton))
            {
                return btn;
            }
        }
        return null;
    }

    private static void ApplyInstallAutoSortCore(
        InstallerWizardForm wizard,
        ref string lastSyncedSuite,
        ref bool userCustomizedProfile,
        ref bool userCustomizedSuiteDir)
    {
        _ = userCustomizedProfile;
        if (string.IsNullOrWhiteSpace(lastSyncedSuite))
        {
            lastSyncedSuite = NormalizeTrimmedFullPath(wizard.SecondaryDirTextBox.Text);
        }

        string current = wizard.InstallDirTextBox.Text;
        string sorted = NormalizeWizardReEngineDir(current);
        if (string.IsNullOrWhiteSpace(sorted))
        {
            return;
        }

        if (!string.Equals(current.Trim(), sorted, StringComparison.Ordinal))
        {
            wizard.InstallDirTextBox.Text = sorted;
        }

        LegacyMigrationHelper.TryReadExistingInstallSettings(
            sorted, out string? savedProfile, out string? savedSuiteDir, out _);
        if (!userCustomizedProfile && !string.IsNullOrWhiteSpace(savedProfile))
        {
            bool isFull = string.Equals(savedProfile, "full", StringComparison.OrdinalIgnoreCase);
            wizard.FullProfileRadioButton.Checked = isFull;
            wizard.LightweightProfileRadioButton.Checked = !isFull;
        }

        string currentSuite = NormalizeTrimmedFullPath(wizard.SecondaryDirTextBox.Text);
        if (!userCustomizedSuiteDir ||
            string.IsNullOrWhiteSpace(currentSuite) ||
            string.Equals(currentSuite, lastSyncedSuite, StringComparison.OrdinalIgnoreCase))
        {
            string preferredSuite = ResolvePreferredSuiteInstallDir(sorted, savedSuiteDir);
            if (!string.IsNullOrWhiteSpace(savedSuiteDir))
            {
                preferredSuite = NormalizeTrimmedFullPath(savedSuiteDir);
            }
            if (!string.Equals(currentSuite, preferredSuite, StringComparison.Ordinal))
            {
                wizard.SecondaryDirTextBox.Text = preferredSuite;
            }
            lastSyncedSuite = preferredSuite;
        }
    }

    private static string NormalizeTrimmedFullPath(string rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
        {
            return string.Empty;
        }

        string trimmed = rawPath.Trim();
        try
        {
            string full = Path.GetFullPath(trimmed);
            string? root = Path.GetPathRoot(full);
            if (!string.IsNullOrEmpty(root) && string.Equals(full, root, StringComparison.OrdinalIgnoreCase))
            {
                return full;
            }

            return full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return trimmed.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
    }
}
