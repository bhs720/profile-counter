using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace TIFPDFCounter
{
    /// <summary>
    /// Decides whether two paths name the same file. Every place that removes duplicates
    /// must use this: when <see cref="DropFilter"/> and <see cref="AnalysisBatch"/> had
    /// rules of their own, a file dropped again in a different spelling was counted twice.
    /// <para>
    /// Letter case, separator style, relative segments and 8.3 short names are all ignored,
    /// and a mapped drive is the same as the network path behind it. The comparison never
    /// opens the file, so a junction and its target, one server under two names, and two hard
    /// links to one file all still count as different files. <see cref="FileDiscovery"/> takes
    /// care of junctions.
    /// </para>
    /// </summary>
    public static class PathIdentity
    {
        public static readonly IEqualityComparer<string> Comparer = new PathComparer();

        private sealed class PathComparer : IEqualityComparer<string>
        {
            public bool Equals(string x, string y)
            {
                return StringComparer.OrdinalIgnoreCase.Equals(Normalize(x), Normalize(y));
            }

            public int GetHashCode(string path)
            {
                return StringComparer.OrdinalIgnoreCase.GetHashCode(Normalize(path));
            }
        }

        /// <summary>
        /// Replaces a drive letter that stands for a network path or another folder with what
        /// it stands for. Windows knows this without contacting the server, so it works while
        /// the drive is disconnected.
        /// </summary>
        private static string WithoutDriveMapping(string path)
        {
            if (path.Length < 3 || path[1] != ':' || path[2] != '\\')
                return path;

            string drive = path.Substring(0, 2);
            var target = new StringBuilder(32768);

            uint length = (uint)target.Capacity;
            if (WNetGetConnection(drive, target, ref length) == 0)
                return target.ToString().TrimEnd('\\') + path.Substring(2);

            // A drive made with subst. Any other drive leads to a device instead.
            const string folderPrefix = @"\??\";
            const string networkPrefix = @"\??\UNC\";
            target.Clear();
            if (QueryDosDevice(drive, target, (uint)target.Capacity) != 0)
            {
                string folder = target.ToString();
                if (folder.StartsWith(networkPrefix, StringComparison.OrdinalIgnoreCase))
                    return @"\\" + folder.Substring(networkPrefix.Length).TrimEnd('\\') + path.Substring(2);
                if (folder.StartsWith(folderPrefix, StringComparison.Ordinal))
                    return folder.Substring(folderPrefix.Length).TrimEnd('\\') + path.Substring(2);
            }

            return path;
        }

        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        private static extern int WNetGetConnection(string localName, StringBuilder remoteName, ref uint length);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern uint QueryDosDevice(string deviceName, StringBuilder targetPath, uint length);

        private static string Normalize(string path)
        {
            try
            {
                // Also expands 8.3 short names, on .NET Framework only. Modern .NET does not.
                return WithoutDriveMapping(Path.GetFullPath(path));
            }
            catch
            {
                // Not a path this process can resolve. Compare it as written rather than
                // discarding it.
                return path ?? string.Empty;
            }
        }
    }
}
