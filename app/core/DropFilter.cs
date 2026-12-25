using System.Collections.Generic;

namespace TIFPDFCounter
{
    /// <summary>
    /// Picks out the files in a drop that are not in the report yet. A file must never be
    /// counted twice: customers price their own customers' work from the page totals.
    /// </summary>
    public static class DropFilter
    {
        /// <param name="skipped">
        /// How many distinct files were left out because they are in
        /// <paramref name="accepted"/>. A file merely reached twice within the drop is
        /// collapsed without being counted here.
        /// </param>
        /// <returns>The new files, in the order and spelling they were first dropped.</returns>
        public static List<string> NewFiles(IEnumerable<string> dropped, IEnumerable<string> accepted, out int skipped)
        {
            var acceptedFiles = new HashSet<string>(accepted, PathIdentity.Comparer);
            var seen = new HashSet<string>(PathIdentity.Comparer);
            var newFiles = new List<string>();
            skipped = 0;

            foreach (string filename in dropped)
            {
                if (!seen.Add(filename))
                    continue;

                if (acceptedFiles.Contains(filename))
                    skipped++;
                else
                    newFiles.Add(filename);
            }

            return newFiles;
        }
    }
}
