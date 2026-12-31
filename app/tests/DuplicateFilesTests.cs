using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace TIFPDFCounter.Tests
{
    /// <summary>
    /// Files are compared after they were counted, so one may have been moved or deleted
    /// by then. That must not stop the results from being shown.
    /// </summary>
    public class DuplicateFilesTests
    {
        private static TPCFile Counted(string path)
        {
            return new TPCFile(path, 1, 0);
        }

        [Fact]
        public void OnlyFilesWithTheSameContentsAreDuplicates()
        {
            using (var temp = new TempFolder())
            {
                var a = Counted(temp.AddFile("a.pdf", "same"));
                var b = Counted(temp.AddFile("b.pdf", "same"));
                var sameSize = Counted(temp.AddFile("c.pdf", "diff"));

                List<TPCFile> unreadable;
                var group = Assert.Single(DuplicateFiles.Find(new[] { a, sameSize, b }, out unreadable));

                Assert.Equal(new[] { a, b }, group);
                Assert.Empty(unreadable);
            }
        }

        [Fact]
        public void AFileThatIsGoneIsReportedAndTheOthersAreStillCompared()
        {
            using (var temp = new TempFolder())
            {
                var gone = Counted(temp.AddFile("gone.pdf", "same"));
                var a = Counted(temp.AddFile("a.pdf", "same"));
                var b = Counted(temp.AddFile("b.pdf", "same"));
                File.Delete(gone.Filename);

                List<TPCFile> unreadable;
                var group = Assert.Single(DuplicateFiles.Find(new[] { gone, a, b }, out unreadable));

                Assert.Equal(new[] { a, b }, group);
                Assert.Equal(new[] { gone }, unreadable);
            }
        }

        [Fact]
        public void AFileThatCannotBeReadNowIsComparedNextTime()
        {
            using (var temp = new TempFolder())
            {
                var a = Counted(temp.AddFile("a.pdf", "same"));
                var b = Counted(temp.AddFile("b.pdf", "same"));

                List<TPCFile> unreadable;
                using (new FileStream(a.Filename, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    Assert.Empty(DuplicateFiles.Find(new[] { a, b }, out unreadable));
                    Assert.Equal(new[] { a }, unreadable);
                }

                Assert.Single(DuplicateFiles.Find(new[] { a, b }, out unreadable));
                Assert.Empty(unreadable);
            }
        }

        [Fact]
        public void AFileOfAUniqueSizeIsNotOpened()
        {
            using (var temp = new TempFolder())
            {
                var gone = Counted(temp.AddFile("gone.pdf", "a size of its own"));
                var other = Counted(temp.AddFile("a.pdf", "x"));
                File.Delete(gone.Filename);

                List<TPCFile> unreadable;
                Assert.Empty(DuplicateFiles.Find(new[] { gone, other }, out unreadable));
                Assert.Empty(unreadable);
            }
        }
    }
}
