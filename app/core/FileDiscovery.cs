using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace TIFPDFCounter
{
    /// <summary>
    /// Finds the files in everything the user dropped. Each folder is read once however many
    /// ways lead to it, and one that cannot be read is reported without losing the others.
    /// </summary>
    public sealed class FileDiscovery
    {
        private readonly List<string> files = new List<string>();
        private readonly List<Problem> problems = new List<Problem>();
        private readonly HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Stack<string> folders = new Stack<string>();
        private readonly Queue<string> links = new Queue<string>();

        /// <summary>A file or folder that could not be read, so its files are missing.</summary>
        public sealed class Problem
        {
            public string Path { get; private set; }
            public string Message { get; private set; }

            internal Problem(string path, string message)
            {
                Path = path;
                Message = message;
            }
        }

        private FileDiscovery() { }

        public IReadOnlyList<string> Files { get { return files; } }

        public IReadOnlyList<Problem> Problems { get { return problems; } }

        public static FileDiscovery Discover(IEnumerable<string> items)
        {
            var discovery = new FileDiscovery();
            foreach (string item in items)
                discovery.AddItem(item);

            // Links go last, so that a folder also reached directly keeps the path the user
            // knows it by.
            while (discovery.folders.Count > 0 || discovery.links.Count > 0)
            {
                if (discovery.folders.Count > 0)
                    discovery.ReadFolder(discovery.folders.Pop());
                else
                    discovery.FollowLink(discovery.links.Dequeue());
            }

            return discovery;
        }

        private void AddItem(string item)
        {
            try
            {
                var attributes = File.GetAttributes(LongPath.ForOpening(item));
                if ((attributes & FileAttributes.Directory) == 0)
                    files.Add(item);
                else
                    AddFolder(item, attributes);
            }
            catch (Exception ex)
            {
                problems.Add(new Problem(item, ex.Message));
            }
        }

        private void AddFolder(string path, FileAttributes attributes)
        {
            if ((attributes & FileAttributes.ReparsePoint) != 0)
                links.Enqueue(path);
            else
                folders.Push(path);
        }

        private void ReadFolder(string folder)
        {
            try
            {
                string error;
                if (!visited.Add(GetRealPath(folder, out error) ?? Path.GetFullPath(folder)))
                    return;

                foreach (var entry in new DirectoryInfo(LongPath.ForOpening(folder)).GetFileSystemInfos())
                {
                    string path = Path.Combine(folder, entry.Name);
                    if ((entry.Attributes & FileAttributes.Directory) == 0)
                        files.Add(path);
                    else if (!IsWindowsOwnLink(entry.Attributes))
                        AddFolder(path, entry.Attributes);
                }
            }
            catch (Exception ex)
            {
                problems.Add(new Problem(folder, ex.Message));
            }
        }

        /// <summary>
        /// The files are listed under the folder's real path, so that dropping the same
        /// folder again another way finds them already in the list.
        /// </summary>
        private void FollowLink(string link)
        {
            string error;
            string target = GetRealPath(link, out error);
            if (target == null)
            {
                problems.Add(new Problem(link, error));
                return;
            }

            // Not every folder marked this way leads elsewhere. OneDrive's do not, and
            // those keep the path they were found by.
            string parent = Path.GetDirectoryName(link);
            string realParent = parent == null ? null : GetRealPath(parent, out error);
            bool leadsElsewhere = realParent == null ||
                !string.Equals(Path.Combine(realParent, Path.GetFileName(link)), target, StringComparison.OrdinalIgnoreCase);

            ReadFolder(leadsElsewhere ? target : link);
        }

        /// <summary>
        /// Windows keeps hidden links such as "My Music" in Documents for the sake of old
        /// programs. They lead to folders the user did not drop, and cannot be listed.
        /// </summary>
        private static bool IsWindowsOwnLink(FileAttributes attributes)
        {
            const FileAttributes marks = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System;
            return (attributes & marks) == marks;
        }

        /// <returns>The folder's path with every link followed, or null if it cannot be determined.</returns>
        private static string GetRealPath(string folder, out string error)
        {
            error = null;
            using (var handle = CreateFile(LongPath.ForOpening(folder), 0, FileShare.ReadWrite | FileShare.Delete,
                IntPtr.Zero, FileMode.Open, BackupSemantics, IntPtr.Zero))
            {
                if (!handle.IsInvalid)
                {
                    var buffer = new StringBuilder(32768);
                    uint length = GetFinalPathNameByHandle(handle, buffer, (uint)buffer.Capacity, 0);
                    if (length > 0 && length < buffer.Capacity)
                        return WithoutPrefix(buffer.ToString());
                }

                error = new Win32Exception(Marshal.GetLastWin32Error()).Message;
                return null;
            }
        }

        private static string WithoutPrefix(string path)
        {
            if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
                return @"\\" + path.Substring(8);
            return path.StartsWith(@"\\?\", StringComparison.Ordinal) ? path.Substring(4) : path;
        }

        // Without this Windows opens files only, not folders.
        private const uint BackupSemantics = 0x02000000;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string path, uint access, FileShare share,
            IntPtr security, FileMode mode, uint flags, IntPtr template);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandle(SafeFileHandle file, StringBuilder path, uint length, uint flags);
    }
}
