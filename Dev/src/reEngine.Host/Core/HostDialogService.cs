// @module: reEngine.Host.Core.HostDialogService
// @purpose: Pure Win32 native dialog implementation (comdlg32/shell32/user32) with zero System.Windows.Forms dependencies.
// @depends-on: System, System.Collections.Generic, System.IO, System.Runtime.InteropServices, System.Text, reEngine.Host.Contracts
// @exports: HostDialogService

using System.Runtime.InteropServices;
using System.Text;
using reEngine.Host.Contracts;

namespace reEngine.Host.Core;

/// <summary>
/// Default pure-Win32 <see cref="IHostDialogService"/> implementation honoring <c>FOUNDATION_SUPPRESS_MODALS=1</c>.
/// </summary>
public sealed unsafe class HostDialogService : IHostDialogService
{
    private const uint OfnNoChangeDir = 0x00000008U;
    private const uint OfnPathMustExist = 0x00000800U;
    private const uint OfnFileMustExist = 0x00001000U;
    private const uint OfnExplorer = 0x00080000U;
    private const uint BifReturnOnlyFsDirs = 0x00000001U;
    private const uint BifNewDialogStyle = 0x00000040U;
    private const uint MbOk = 0x00000000U;
    private const uint MbYesNo = 0x00000004U;
    private const uint MbIconWarning = 0x00000030U;
    private const uint MbIconInfo = 0x00000040U;
    private const uint MbSystemModal = 0x00001000U;
    private const int IdYes = 6;

    /// <summary>Singleton native dialog service instance.</summary>
    public static HostDialogService Instance { get; } = new();

    /// <summary>Returns <see langword="true"/> when <c>FOUNDATION_SUPPRESS_MODALS</c> suppresses native dialogs.</summary>
    public static bool AreModalsSuppressed()
    {
        string? raw = Environment.GetEnvironmentVariable("FOUNDATION_SUPPRESS_MODALS");
        return string.Equals(raw, "1", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(raw, "yes", StringComparison.OrdinalIgnoreCase);
    }

    public string? ShowOpenFileDialog(string title, IReadOnlyList<HostDialogFileFilter> filters, string? initialDirectory = null, IntPtr ownerHwnd = default)
    {
        if (AreModalsSuppressed() || !OperatingSystem.IsWindows()) return null;

        string win32Filter = BuildWin32FilterString(filters);
        string? safeDir = !string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory)
            ? Path.GetFullPath(initialDirectory)
            : null;
        string safeTitle = string.IsNullOrWhiteSpace(title) ? "Select File" : title;

        char[] fileBuffer = new char[4096];
        try
        {
            fixed (char* pFile = fileBuffer)
            fixed (char* pFilter = win32Filter)
            fixed (char* pTitle = safeTitle)
            fixed (char* pDir = safeDir)
            {
                var ofn = new OpenFileNameW
                {
                    StructSize = (uint)Marshal.SizeOf<OpenFileNameW>(),
                    HwndOwner = ownerHwnd,
                    Filter = (IntPtr)pFilter,
                    FilterIndex = 1,
                    File = (IntPtr)pFile,
                    MaxFile = (uint)fileBuffer.Length,
                    InitialDir = pDir != null ? (IntPtr)pDir : IntPtr.Zero,
                    Title = (IntPtr)pTitle,
                    Flags = OfnExplorer | OfnFileMustExist | OfnPathMustExist | OfnNoChangeDir
                };
                if (!GetOpenFileNameW(ref ofn)) return null;
            }

            int nullIdx = Array.IndexOf(fileBuffer, '\0');
            string selected = nullIdx >= 0 ? new string(fileBuffer, 0, nullIdx) : new string(fileBuffer).TrimEnd('\0');
            return string.IsNullOrWhiteSpace(selected) ? null : selected;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or SEHException or ExternalException)
        {
            return null;
        }
    }

    public string? ShowSelectFolderDialog(string title, string? initialDirectory = null, IntPtr ownerHwnd = default)
    {
        if (AreModalsSuppressed() || !OperatingSystem.IsWindows()) return null;

        string safeTitle = string.IsNullOrWhiteSpace(title) ? "Select Folder" : title;
        IntPtr pidl = IntPtr.Zero;
        try
        {
            fixed (char* pTitle = safeTitle)
            {
                var bi = new BrowseInfoW
                {
                    HwndOwner = ownerHwnd,
                    LpszTitle = (IntPtr)pTitle,
                    Flags = BifReturnOnlyFsDirs | BifNewDialogStyle
                };
                pidl = SHBrowseForFolderW(ref bi);
                if (pidl == IntPtr.Zero) return null;

                char[] pathBuffer = new char[4096];
                fixed (char* pPath = pathBuffer)
                {
                    if (!SHGetPathFromIDListW(pidl, (IntPtr)pPath)) return null;
                }

                int nullIdx = Array.IndexOf(pathBuffer, '\0');
                string selected = nullIdx >= 0 ? new string(pathBuffer, 0, nullIdx) : new string(pathBuffer).TrimEnd('\0');
                if (!string.IsNullOrWhiteSpace(selected)) return selected;
                return !string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory)
                    ? Path.GetFullPath(initialDirectory)
                    : null;
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or SEHException or ExternalException)
        {
            return null;
        }
        finally
        {
            if (pidl != IntPtr.Zero) CoTaskMemFree(pidl);
        }
    }

    public bool ConfirmYesNo(string message, string title, IntPtr ownerHwnd = default)
    {
        if (AreModalsSuppressed() || !OperatingSystem.IsWindows()) return false;
        try
        {
            return MessageBoxW(ownerHwnd, message ?? string.Empty, title ?? "Confirm", MbYesNo | MbIconWarning | MbSystemModal) == IdYes;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or ExternalException)
        {
            return false;
        }
    }

    public void ShowInfo(string message, string title, IntPtr ownerHwnd = default)
    {
        if (AreModalsSuppressed() || !OperatingSystem.IsWindows()) return;
        try
        {
            _ = MessageBoxW(ownerHwnd, message ?? string.Empty, title ?? "Information", MbOk | MbIconInfo);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or ExternalException)
        {
        }
    }

    internal static string BuildWin32FilterString(IReadOnlyList<HostDialogFileFilter>? filters)
    {
        if (filters is null || filters.Count == 0) return "All Files (*.*)\0*.*\0\0";

        var sb = new StringBuilder();
        foreach (HostDialogFileFilter filter in filters)
        {
            if (string.IsNullOrWhiteSpace(filter.Description) || string.IsNullOrWhiteSpace(filter.Pattern)) continue;
            sb.Append(filter.Description).Append(" (").Append(filter.Pattern).Append(")\0")
              .Append(filter.Pattern).Append('\0');
        }
        if (sb.Length == 0) return "All Files (*.*)\0*.*\0\0";
        sb.Append('\0');
        return sb.ToString();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct OpenFileNameW
    {
        public uint StructSize;
        public IntPtr HwndOwner;
        public IntPtr HInstance;
        public IntPtr Filter;
        public IntPtr CustomFilter;
        public uint MaxCustFilter;
        public uint FilterIndex;
        public IntPtr File;
        public uint MaxFile;
        public IntPtr FileTitle;
        public uint MaxFileTitle;
        public IntPtr InitialDir;
        public IntPtr Title;
        public uint Flags;
        public ushort FileOffset;
        public ushort FileExtension;
        public IntPtr DefExt;
        public IntPtr CustData;
        public IntPtr Hook;
        public IntPtr TemplateName;
        public IntPtr ReservedPtr;
        public uint ReservedInt;
        public uint FlagsEx;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BrowseInfoW
    {
        public IntPtr HwndOwner;
        public IntPtr PidlRoot;
        public IntPtr PszDisplayName;
        public IntPtr LpszTitle;
        public uint Flags;
        public IntPtr Lpfn;
        public IntPtr LParam;
        public int IImage;
    }

    [DllImport("comdlg32.dll", EntryPoint = "GetOpenFileNameW", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetOpenFileNameW(ref OpenFileNameW ofn);

    [DllImport("shell32.dll", EntryPoint = "SHBrowseForFolderW", ExactSpelling = true)]
    private static extern IntPtr SHBrowseForFolderW(ref BrowseInfoW lpbi);

    [DllImport("shell32.dll", EntryPoint = "SHGetPathFromIDListW", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SHGetPathFromIDListW(IntPtr pidl, IntPtr pszPath);

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern void CoTaskMemFree(IntPtr pv);

    [DllImport("user32.dll", EntryPoint = "MessageBoxW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MessageBoxW(IntPtr hwnd, string lpText, string lpCaption, uint uType);
}
