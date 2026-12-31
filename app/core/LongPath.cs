using System;
using System.IO;

namespace TIFPDFCounter
{
    /// <summary>
    /// Windows refuses paths of 260 characters or more, or finds nothing in them without
    /// saying so, unless they carry the \\?\ prefix. Programs can opt out of the limit, but
    /// only where the user has also turned it off for the whole computer.
    /// </summary>
    public static class LongPath
    {
        // The limit is lower for folders than for files.
        private const int MaxFolderLength = 247;

        /// <returns>
        /// The path to use for opening a file or folder. For that only: everywhere else a
        /// file is known by its ordinary path.
        /// </returns>
        public static string ForOpening(string path)
        {
            if (path == null || path.Length <= MaxFolderLength || path.StartsWith(@"\\?\", StringComparison.Ordinal))
                return path;

            // Windows does not tidy up a prefixed path, so it has to be complete already.
            string full = Path.GetFullPath(path);
            return full.StartsWith(@"\\", StringComparison.Ordinal)
                ? @"\\?\UNC\" + full.Substring(2)
                : @"\\?\" + full;
        }
    }
}
