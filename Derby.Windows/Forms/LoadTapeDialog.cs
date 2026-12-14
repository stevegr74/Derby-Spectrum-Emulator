using System.Runtime.InteropServices;

namespace Derby;

internal sealed record TapeLoadSelection(string Path, bool InstantLoading);

internal static class LoadTapeDialog
{
    private static readonly Guid FileOpenDialogClass = new("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7");
    private const int Cancelled = unchecked((int)0x800704C7);
    private const uint InstantLoadingCheckBox = 1000;
    private const uint FileSystemPath = 0x80058000;
    private const uint NoChangeDirectory = 0x08;
    private const uint ForceFileSystem = 0x40;
    private const uint PathMustExist = 0x800;
    private const uint FileMustExist = 0x1000;

    internal static TapeLoadSelection? Show(IWin32Window owner, bool instantLoading, bool chooseTape = false)
    {
        object native = Activator.CreateInstance(Type.GetTypeFromCLSID(FileOpenDialogClass, throwOnError: true)!)!;
        try
        {
            var dialog = (IFileOpenDialog)native;
            var customize = (IFileDialogCustomize)native;
            dialog.SetTitle(chooseTape ? "Choose Tape" : "Load Tape");
            dialog.SetOkButtonLabel(chooseTape ? "Choose" : "Load");
            FileType[] types = [new("Spectrum tape images (*.tap;*.tzx)", "*.tap;*.tzx"), new("All files (*.*)", "*.*")];
            dialog.SetFileTypes((uint)types.Length, types);
            dialog.GetOptions(out uint options);
            dialog.SetOptions(options | NoChangeDirectory | ForceFileSystem | PathMustExist | FileMustExist);
            customize.AddCheckButton(InstantLoadingCheckBox,
                chooseTape ? "Instant tape loading (new games only)" : "Instant tape loading", instantLoading);

            int result = dialog.Show(owner.Handle);
            if (result == Cancelled)
                return null;
            Marshal.ThrowExceptionForHR(result);

            customize.GetCheckButtonState(InstantLoadingCheckBox, out bool selected);
            dialog.GetResult(out IShellItem item);
            try
            {
                item.GetDisplayName(FileSystemPath, out nint path);
                try
                {
                    return new TapeLoadSelection(Marshal.PtrToStringUni(path)!, selected);
                }
                finally { Marshal.FreeCoTaskMem(path); }
            }
            finally { Marshal.ReleaseComObject(item); }
        }
        finally { Marshal.ReleaseComObject(native); }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private readonly struct FileType(string name, string pattern)
    {
        [MarshalAs(UnmanagedType.LPWStr)] private readonly string name = name;
        [MarshalAs(UnmanagedType.LPWStr)] private readonly string pattern = pattern;
    }

    // Include all preceding slots of the native COM interfaces even when unused.
    [ComImport, Guid("D57C7288-D4AD-4768-BE02-9D969532D960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOpenDialog
    {
        [PreserveSig] int Show(nint parent);
        void SetFileTypes(uint count, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] FileType[] types);
        void SetFileTypeIndex(uint index);
        void GetFileTypeIndex(out uint index);
        void Advise(nint events, out uint cookie);
        void Unadvise(uint cookie);
        void SetOptions(uint options);
        void GetOptions(out uint options);
        void SetDefaultFolder(IShellItem folder);
        void SetFolder(IShellItem folder);
        void GetFolder(out IShellItem folder);
        void GetCurrentSelection(out IShellItem item);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetFileName(out nint name);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
        void GetResult(out IShellItem item);
    }

    [ComImport, Guid("E6FDD21A-163F-4975-9C8C-A69F1BA37034"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileDialogCustomize
    {
        void EnableOpenDropDown(uint id);
        void AddMenu(uint id, nint label);
        void AddPushButton(uint id, nint label);
        void AddComboBox(uint id);
        void AddRadioButtonList(uint id);
        void AddCheckButton(uint id, [MarshalAs(UnmanagedType.LPWStr)] string label, [MarshalAs(UnmanagedType.Bool)] bool selected);
        void AddEditBox(uint id, nint text);
        void AddSeparator(uint id);
        void AddText(uint id, nint text);
        void SetControlLabel(uint id, nint label);
        void GetControlState(uint id, out uint state);
        void SetControlState(uint id, uint state);
        void GetEditBoxText(uint id, out nint text);
        void SetEditBoxText(uint id, nint text);
        void GetCheckButtonState(uint id, [MarshalAs(UnmanagedType.Bool)] out bool selected);
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(nint context, in Guid handler, in Guid interfaceId, out nint result);
        void GetParent(out IShellItem parent);
        void GetDisplayName(uint nameFormat, out nint name);
    }
}
