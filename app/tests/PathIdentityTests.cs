using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace TIFPDFCounter.Tests
{
    public class PathIdentityTests
    {
        [Fact]
        public void WindowsIsAskedOnceAboutEachDriveHoweverManyFilesThereAre()
        {
            // Asking takes long enough that doing it for every file held up a drop of
            // 10,000 files for several seconds.
            var asked = new List<string>();
            var comparer = PathIdentity.NewComparer(drive =>
            {
                asked.Add(drive);
                return drive == "W:" ? @"\\server\share" : null;
            });

            var files = new HashSet<string>(comparer);
            for (int i = 0; i < 100; i++)
            {
                files.Add(@"W:\sub\" + i + ".pdf");
                files.Add(@"C:\sub\" + i + ".pdf");
            }

            Assert.Equal(200, files.Count);
            Assert.Contains(@"\\server\share\sub\5.pdf", files);
            Assert.Equal(new[] { "C:", "W:" }, asked.OrderBy(d => d));
        }
    }
}
