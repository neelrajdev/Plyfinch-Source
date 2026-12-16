using System;
using System.Runtime.InteropServices;

namespace Setup
{
    // The Windows shell's native folder picker, owned by the animated setup window.
    internal static class FolderPicker
    {
        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            void BindToHandler();
            void GetParent();
            void GetDisplayName(uint type, [MarshalAs(UnmanagedType.LPWStr)] out string name);
        }

        [ComImport, Guid("D57C7288-D4AD-4768-BE02-9D969532D960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileOpenDialog
        {
            [PreserveSig] int Show(IntPtr owner);
            void SetFileTypes();
            void SetFileTypeIndex();
            void GetFileTypeIndex();
            void Advise();
            void Unadvise();
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder();
            void SetFolder(IShellItem item);
            void GetFolder();
            void GetCurrentSelection();
            void SetFileName();
            void GetFileName();
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
            void SetFileNameLabel();
            void GetResult(out IShellItem result);
        }

        [DllImport("shell32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern int SHCreateItemFromParsingName(string path, IntPtr context, ref Guid id, out IShellItem item);

        public static string Choose(IntPtr owner, string initial)
        {
            var dialog = (IFileOpenDialog)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")));
            IShellItem folder = null, result = null;
            try
            {
                dialog.GetOptions(out uint flags);
                dialog.SetOptions(flags | 0x20 | 0x40 | 0x800 | 0x02000000); // folders, filesystem, existing path, no recent list
                dialog.SetTitle("Choose where to put the Plyfinch folder");
                dialog.SetOkButtonLabel("Select folder");
                Guid id = typeof(IShellItem).GUID;
                if (initial != null && SHCreateItemFromParsingName(initial, IntPtr.Zero, ref id, out folder) == 0)
                    dialog.SetFolder(folder);
                int status = dialog.Show(owner);
                if (status == unchecked((int)0x800704C7)) return null;
                Marshal.ThrowExceptionForHR(status);
                dialog.GetResult(out result);
                result.GetDisplayName(0x80058000, out string path);
                return path;
            }
            finally
            {
                if (result != null) Marshal.ReleaseComObject(result);
                if (folder != null) Marshal.ReleaseComObject(folder);
                Marshal.ReleaseComObject(dialog);
            }
        }
    }
}
