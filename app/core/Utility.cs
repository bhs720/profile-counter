using System;
using System.Collections.Generic;
using System.Linq;

namespace TIFPDFCounter
{
    public static class Utility
    {
        public static string BytesToString(long byteCount)
        {
            string[] suffix = { "B", "KB", "MB", "GB", "TB", "PB", "EB" };
            int order = 0;
            while (byteCount >= 1024 && order < suffix.Length - 1)
            {
                order++;
                byteCount /= 1024;
            }

            return string.Format("{0:0.##} {1}", byteCount, suffix[order]);
        }

        /// <summary>
        /// Describes a finished batch's failures for the process window's title bar,
        /// e.g. "34 of 512 files failed". The plural agrees with <paramref name="total"/>,
        /// not <paramref name="failed"/>, so only a one-file batch reads "1 of 1 file failed".
        /// </summary>
        public static string DescribeBatchFailures(int failed, int total)
        {
            return string.Format(
                "{0} of {1} file{2} failed",
                failed, total, total == 1 ? "" : "s");
        }

        /// <summary>
        /// Names some pages in ascending order, e.g. "Page 2" or "Pages 2, 4-6 and 9".
        /// A long list is cut short, e.g. "Pages 1, 3, 5, 7, 9, 11, 13, 15 and 40 more".
        /// </summary>
        public static string DescribePages(IEnumerable<int> ascendingPageNumbers)
        {
            const int maxParts = 8;

            var pages = ascendingPageNumbers.ToList();
            var parts = new List<string>();
            int i = 0;
            while (i < pages.Count && parts.Count < maxParts)
            {
                int first = i;
                while (i + 1 < pages.Count && pages[i + 1] == pages[i] + 1)
                    i++;

                // "4, 5" rather than "4-5", which saves nothing.
                if (i == first + 1)
                    i = first;

                parts.Add(i == first ? pages[first].ToString() : pages[first] + "-" + pages[i]);
                i++;
            }

            if (i < pages.Count)
                parts.Add((pages.Count - i) + " more");

            string list = parts.Count < 2
                ? string.Concat(parts)
                : string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts.Last();

            return (pages.Count == 1 ? "Page " : "Pages ") + list;
        }

        /// <summary>
        /// Shortens MuPDF's output for a tooltip. A damaged file can repeat one message
        /// for every page, so each is given once, and MuPDF's own "... repeated 5 times..."
        /// lines are dropped. So is the "unclosed PDF processor" warning, which only means
        /// that pfc-tool stopped reading a page once it had found color.
        /// </summary>
        public static string SummarizeMessages(IEnumerable<string> messages)
        {
            const int maxLines = 8;
            const int maxLength = 120;

            var lines = messages
                .Select(line => line.Trim())
                .Where(line => line.Length > 0
                    && line != "warning: dropping unclosed PDF processor"
                    && !line.StartsWith("warning: ... repeated ", StringComparison.Ordinal))
                .Distinct()
                .ToList();

            var shown = lines
                .Take(maxLines)
                .Select(line => line.Length > maxLength ? line.Substring(0, maxLength) + "..." : line)
                .ToList();
            if (lines.Count > maxLines)
                shown.Add("(" + (lines.Count - maxLines) + " more)");

            return string.Join("\r\n", shown);
        }

        public static bool TryGetFileLength(string fileName, out long fileLength)
        {
            int retry = 0;
            while (true)
            {
                try
                {
                    fileLength = (new System.IO.FileInfo(LongPath.ForOpening(fileName))).Length;
                    return true;
                }
                catch
                {
                    if (retry == 5)
                    {
                        fileLength = 0;
                        return false;
                    }

                    retry++;
                    System.Threading.Thread.Sleep(100);
                    continue;
                }
            }
        }
    }
}
