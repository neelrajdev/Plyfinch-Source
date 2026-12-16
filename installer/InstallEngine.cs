using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;

namespace Setup
{
    internal sealed class InstallEngine
    {
        const string Msi = "msi.dll";
        [DllImport(Msi, CharSet=CharSet.Unicode)]
        static extern uint MsiEnumRelatedProducts(string upgrade, uint reserved, uint index, StringBuilder product);
        [DllImport(Msi, CharSet=CharSet.Unicode)]
        static extern uint MsiGetProductInfo(string product, string property, StringBuilder value, ref uint length);
        [DllImport(Msi, CharSet=CharSet.Unicode)]
        static extern uint MsiInstallProduct(string package, string properties);
        [DllImport(Msi)] static extern uint MsiSetInternalUI(uint level, IntPtr owner);
        [DllImport(Msi)] static extern int MsiRecordGetInteger(uint record, uint field);
        delegate int MessageHandler(IntPtr context, uint type, uint record);
        [DllImport(Msi)] static extern uint MsiSetExternalUIRecord(MessageHandler handler, uint filter, IntPtr context, IntPtr previous);

        public static string Existing(out bool upgrade)
        {
            upgrade = false;
            var id = new StringBuilder(39);
            if (MsiEnumRelatedProducts(Payload.Upgrade, 0, 0, id) != 0) return null;
            string Read(string property)
            {
                uint length = 512;
                var value = new StringBuilder((int)length);
                return MsiGetProductInfo(id.ToString(), property, value, ref length) == 0 ? value.ToString() : null;
            }
            var path = Read("InstallLocation");
            if (!Version.TryParse(Read("VersionString"), out var version) || string.IsNullOrWhiteSpace(path))
                throw new IOException("An existing installation needs attention. Check Windows Installed apps.");
            upgrade = version < new Version(Payload.Version);
            return path.TrimEnd('\\');
        }

        public static string Destination(string input)
        {
            string path = Environment.ExpandEnvironmentVariables(input.Trim()).Replace('/','\\');
            if (path.Length < 4 || path[1] != ':' || path[2] != '\\' || !char.IsLetter(path[0]))
                throw new IOException(@"Enter a full local folder path, such as D:\Apps\Plyfinch.");
            path = path.TrimEnd('\\');
            if (path.Length < 4) throw new IOException("Choose a folder inside the drive.");
            if (path.Length > 180) throw new IOException("Choose a shorter path so Windows can fit all the app files.");
            foreach (var part in path.Substring(3).Split('\\'))
                if (string.IsNullOrWhiteSpace(part) || part.EndsWith(".") || part.EndsWith(" ") ||
                    part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || part.Contains(";"))
                    throw new IOException("Choose a valid folder name without special characters or trailing dots.");
            path = Path.GetFullPath(path);
            var disk = new DriveInfo(path.Substring(0,3));
            if (!disk.IsReady || disk.DriveType != DriveType.Fixed && disk.DriveType != DriveType.Removable)
                throw new IOException("Choose an available local drive.");
            if (disk.AvailableFreeSpace < Payload.Size + 16L*1024*1024)
                throw new IOException("There isn't enough free space on this drive.");
            return path;
        }

        readonly Action<int,string> report;
        readonly CancellationToken stop;
        long total, completed, step;
        int last = -1;
        bool rollingBack;
        public InstallEngine(Action<int,string> report, CancellationToken stop)
        {
            this.report = report;
            this.stop = stop;
        }

        void Progress(int value, string text)
        {
            if (value <= last) return;
            last = value;
            report(value, text);
        }

        // MSI progress records use ticks. Ignore the costing pass and never cancel a rollback.
        int Receive(IntPtr context, uint type, uint record)
        {
            int Field(uint i) => MsiRecordGetInteger(record, i);
            switch (type >> 24)
            {
                case 10: // INSTALLMESSAGE_PROGRESS
                    switch (Field(1))
                    {
                        case 0:
                            rollingBack = Field(3) == 1;
                            total = Field(4) == 0 ? Field(2) : 0;
                            completed = step = 0;
                            break;
                        case 1: step = Field(3) == 1 ? Field(2) : 0; break;
                        case 2: completed += Field(2); break;
                        case 3: if (total > 0) total += Field(2); break;
                    }
                    break;
                case 9: completed += step; break; // ACTIONDATA
                case 8: step = 0; break;
            }
            if (rollingBack) return 1;
            if (stop.IsCancellationRequested) return 2; // IDCANCEL
            if (total > 0 && completed >= 0)
            {
                int percent = 20 + (int)Math.Min(78, completed * 78 / total);
                Progress(percent, percent < 94 ? "Installing app components" : "Finishing setup");
            }
            return 1;
        }

        public void Install(string path, bool desktop)
        {
            string existing = Existing(out bool upgrading);
            if (existing != null && (!upgrading || !string.Equals(existing, path, StringComparison.OrdinalIgnoreCase)))
                throw new IOException("Plyfinch is already installed. Reopen setup to check your installation.");
            if (!upgrading && (File.Exists(path) || Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any()))
                throw new IOException("This folder isn't empty. Choose a new folder to keep your files safe.");
            bool HasLink(Environment.SpecialFolder folder) => File.Exists(Path.Combine(Environment.GetFolderPath(folder),"Plyfinch.lnk"));
            if (!upgrading && HasLink(Environment.SpecialFolder.Programs))
                throw new IOException("Rename the existing Plyfinch shortcut in your Start menu before installing.");
            if (!upgrading && desktop && HasLink(Environment.SpecialFolder.DesktopDirectory))
                throw new IOException("A Plyfinch desktop shortcut already exists. Rename it or untick the shortcut option.");
            string parent = path;
            while (parent != null && !Directory.Exists(parent)) parent = Path.GetDirectoryName(parent);
            if (parent == null) throw new IOException("Choose a folder on a local drive.");
            using (new FileStream(Path.Combine(parent, Path.GetRandomFileName()), FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, 4096, FileOptions.DeleteOnClose)) { }

            string temp = Path.Combine(Path.GetTempPath(), "Plyfinch-" + Guid.NewGuid().ToString("N"));
            string package = Path.Combine(temp, "Plyfinch.msi");
            Directory.CreateDirectory(temp);
            try
            {
                using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream("Plyfinch.msi"))
                using (var output = new FileStream(package, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    byte[] buffer = new byte[256 * 1024];
                    int count;
                    while ((count = source.Read(buffer,0,buffer.Length)) > 0)
                    {
                        stop.ThrowIfCancellationRequested();
                        output.Write(buffer,0,count);
                        Progress((int)(source.Position * 15 / source.Length), "Preparing the offline installer");
                    }
                }
                Progress(16,"Checking package integrity");
                using (var stream = File.OpenRead(package))
                using (var sha = SHA256.Create())
                {
                    if (BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","") != Payload.Sha256)
                        throw new IOException("This setup file is damaged. Get a fresh copy and try again.");
                    stop.ThrowIfCancellationRequested();
                    Progress(20,"Starting Windows Installer");
                    MessageHandler handler = Receive;
                    uint previous = MsiSetInternalUI(2, IntPtr.Zero);
                    try
                    {
                        uint error = MsiSetExternalUIRecord(handler, (1<<8)|(1<<9)|(1<<10), IntPtr.Zero, IntPtr.Zero);
                        if (error != 0) throw new Win32Exception((int)error);
                        error = MsiInstallProduct(package, "INSTALLFOLDER=\"" + path + "\" DESKTOPLINK=" +
                            (desktop ? "1" : "0") + " REBOOT=ReallySuppress MSIRESTARTMANAGERCONTROL=Disable");
                        if (error == 1602) throw new OperationCanceledException();
                        if (error == 1618) throw new IOException("Another installation is running. Wait for it to finish and try again.");
                        if (error != 0 && error != 3010)
                            throw new IOException("Windows Installer error " + error + ". Close Plyfinch and check folder permissions.");
                    }
                    finally
                    {
                        MsiSetExternalUIRecord(null, 0, IntPtr.Zero, IntPtr.Zero);
                        MsiSetInternalUI(previous, IntPtr.Zero);
                        GC.KeepAlive(handler);
                    }
                }
                if (!File.Exists(Path.Combine(path,"Plyfinch.exe"))) throw new IOException("Check the installation in Windows Installed apps.");
            }
            finally
            {
                try { File.Delete(package); Directory.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
