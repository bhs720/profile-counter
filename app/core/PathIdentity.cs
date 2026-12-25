using System;
using System.Collections.Generic;
using System.IO;

namespace TIFPDFCounter
{
    /// <summary>
    /// Decides whether two paths name the same file. Every place that removes duplicates
    /// must use this: when <see cref="DropFilter"/> and <see cref="AnalysisBatch"/> had
    /// rules of their own, a file dropped again in a different spelling was counted twice.
    /// <para>
    /// Letter case, separator style, relative segments and 8.3 short names are all ignored.
    /// The comparison is by path alone and never opens the file, so a mapped drive and the
    /// UNC path behind it, a junction and its target, and two hard links to one file all
    /// still count as different files.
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

        private static string Normalize(string path)
        {
            try
            {
                // Also expands 8.3 short names, on .NET Framework only. Modern .NET does not.
                return Path.GetFullPath(path);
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
