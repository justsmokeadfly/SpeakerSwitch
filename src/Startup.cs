using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Windows.Forms;

namespace SpeakerSwitch
{
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    class ShellLink { }

    // IShellLinkW. Unused slots preserve the Windows Shell interface order.
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, IntPtr data, uint flags);
        void GetIDList();
        void SetIDList();
        void GetDescription();
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string description);
        void GetWorkingDirectory();
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int size);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey();
        void SetHotkey();
        void GetShowCmd();
        void SetShowCmd();
        void GetIconLocation();
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath();
        void Resolve();
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }

    static class Startup
    {
        const string Arguments = "/tray /quiet";

        internal static string ShortcutPath
        {
            get
            {
#if TEST
                string folder = Path.Combine(Settings.Folder, "Startup");
#else
                string folder = Environment.GetFolderPath(Environment.SpecialFolder.Startup,
                    Environment.SpecialFolderOption.DoNotVerify);
#endif
                if (String.IsNullOrEmpty(folder)) throw new InvalidOperationException(Ui.StartupError);
                return Path.Combine(folder, "SpeakerSwitch.lnk");
            }
        }

        static bool IsEnabled(string path)
        {
            if (!File.Exists(path)) return false;
            var link = (IShellLinkW)new ShellLink();
            try
            {
                ((IPersistFile)link).Load(path, 0);
                var target = new StringBuilder(32768);
                var args = new StringBuilder(32768);
                link.GetPath(target, target.Capacity, IntPtr.Zero, 0);
                link.GetArguments(args, args.Capacity);
                // Leave shortcuts for another copy or a different command alone.
                string command = args.ToString().Trim().ToLowerInvariant();
                if (!String.Equals(target.ToString(), Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) ||
                    (command != Arguments && command != "/tray" && command != "/quiet /tray"))
                    throw new InvalidOperationException(Ui.StartupConflict);
                return true;
            }
            finally { Marshal.ReleaseComObject(link); }
        }

        static void Create(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var link = (IShellLinkW)new ShellLink();
            try
            {
                link.SetPath(Application.ExecutablePath);
                link.SetArguments(Arguments);
                link.SetWorkingDirectory(Application.StartupPath);
                link.SetIconLocation(Application.ExecutablePath, 0);
                link.SetDescription(Ui.StartupDescription);
                ((IPersistFile)link).Save(path, true);
            }
            finally { Marshal.ReleaseComObject(link); }
        }

        public static bool Enabled
        {
            get
            {
                try { return IsEnabled(ShortcutPath); }
                catch (Exception ex) { throw StartupException(ex); }
            }
            set
            {
                try
                {
                    string path = ShortcutPath;
                    if (IsEnabled(path) == value) return;
                    if (value) Create(path);
                    else File.Delete(path);
                }
                catch (Exception ex) { throw StartupException(ex); }
            }
        }

        static Exception StartupException(Exception ex)
        {
            return ex as InvalidOperationException ?? new InvalidOperationException(Ui.StartupError, ex);
        }
    }
}
