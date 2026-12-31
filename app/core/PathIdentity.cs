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
        /// <summary>
        /// Make a new one for each piece of work rather than keeping it, because it remembers
        /// what each drive stands for and the user can map drives at any time. It is not
        /// thread safe.
        /// </summary>
        /// <param name="getDriveTarget">
        /// What a drive such as "W:" stands for, or null if it is an ordinary one. Only tests
        /// pass this.
        /// </param>
        public static IEqualityComparer<string> NewComparer(Func<string, string> getDriveTarget = null)
        {
            return new PathComparer(getDriveTarget ?? GetDriveTarget);
        }

        private sealed class PathComparer : IEqualityComparer<string>
        {
            private readonly Func<string, string> getDriveTarget;
            private readonly Dictionary<string, string> driveTargets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            public PathComparer(Func<string, string> getDriveTarget)
            {
                this.getDriveTarget = getDriveTarget;
            }

            public bool Equals(string x, string y)
            {
                return StringComparer.OrdinalIgnoreCase.Equals(Normalize(x), Normalize(y));
            }

            public int GetHashCode(string path)
            {
                return StringComparer.OrdinalIgnoreCase.GetHashCode(Normalize(path));
            }

            private string Normalize(string path)
            {
                try
                {
                    // Also expands 8.3 short names, on .NET Framework only. Modern .NET does not.
                    string full = Path.GetFullPath(path);
                    if (full.Length < 3 || full[1] != ':' || full[2] != '\\')
                        return full;

                    string drive = full.Substring(0, 2);
                    string target;
                    if (!driveTargets.TryGetValue(drive, out target))
                    {
                        // Slow enough to notice if it were done for every file.
                        target = getDriveTarget(drive);
                        driveTargets.Add(drive, target);
                    }

                    return target == null ? full : target + full.Substring(2);
                }
                catch
                {
                    // Not a path this process can resolve. Compare it as written rather than
                    // discarding it.
                    return path ?? string.Empty;
                }
            }
        }

        /// <summary>
        /// The network path or folder that a drive letter stands for, or null. Windows knows
        /// this without contacting the server, so it works while the drive is disconnected.
        /// </summary>
        private static string GetDriveTarget(string drive)
        {
            var target = new StringBuilder(32768);

            uint length = (uint)target.Capacity;
            if (WNetGetConnection(drive, target, ref length) == 0)
                return target.ToString().TrimEnd('\\');

            // A drive made with subst. Any other drive leads to a device instead.
            const string folderPrefix = @"\??\";
            const string networkPrefix = @"\??\UNC\";
            target.Clear();
            if (QueryDosDevice(drive, target, (uint)target.Capacity) == 0)
                return null;

            string folder = target.ToString().TrimEnd('\\');
            if (folder.StartsWith(networkPrefix, StringComparison.OrdinalIgnoreCase))
                return @"\\" + folder.Substring(networkPrefix.Length);
            return folder.StartsWith(folderPrefix, StringComparison.Ordinal) ? folder.Substring(folderPrefix.Length) : null;
        }

        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        private static extern int WNetGetConnection(string localName, StringBuilder remoteName, ref uint length);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern uint QueryDosDevice(string deviceName, StringBuilder targetPath, uint length);
    }
}
