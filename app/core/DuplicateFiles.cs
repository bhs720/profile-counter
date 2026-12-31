using System;
using System.Collections.Generic;
using System.Linq;

namespace TIFPDFCounter
{
    public static class DuplicateFiles
    {
        /// <summary>Groups the files whose contents are exactly the same.</summary>
        /// <param name="unreadable">
        /// Files that could not be compared. They were counted earlier, and may have been
        /// moved or deleted, or their drive disconnected, since then.
        /// </param>
        public static List<IGrouping<string, TPCFile>> Find(IEnumerable<TPCFile> files, out List<TPCFile> unreadable)
        {
            var readable = new List<TPCFile>();
            unreadable = new List<TPCFile>();

            foreach (var file in files.GroupBy(x => x.FileSize).Where(x => x.Count() > 1).SelectMany(x => x))
            {
                try
                {
                    // The file keeps its hash once it has been read.
                    if (file.MD5Hash != null)
                        readable.Add(file);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.Print("Could not compare " + file.Filename + ": " + ex.Message);
                    unreadable.Add(file);
                }
            }

            return readable.GroupBy(x => x.MD5Hash).Where(x => x.Count() > 1).ToList();
        }
    }
}
