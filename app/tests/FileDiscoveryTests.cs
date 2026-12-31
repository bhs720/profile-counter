using System.IO;
using System.Linq;
using Xunit;

namespace TIFPDFCounter.Tests
{
    /// <summary>
    /// Every file in a dropped folder must be found exactly once, or the user told what is
    /// missing. Customers price work from the totals.
    /// </summary>
    public class FileDiscoveryTests
    {
        private static readonly string LongName = new string('d', 60);
        private static readonly string DeepFolder = string.Join(@"\", Enumerable.Repeat(LongName, 5));

        private static void AssertFinds(FileDiscovery found, params string[] expected)
        {
            Assert.Equal(expected.OrderBy(x => x), found.Files.OrderBy(x => x));
        }

        [Fact]
        public void FilesAreFoundAtEveryLevel()
        {
            using (var temp = new TempFolder())
            {
                string top = temp.AddFile("a.pdf");
                string nested = temp.AddFile(@"one\two\b");

                var found = FileDiscovery.Discover(new[] { temp.Path });

                AssertFinds(found, top, nested);
                Assert.Empty(found.Problems);
            }
        }

        [Fact]
        public void AFileInAVeryDeepFolderIsFound()
        {
            using (var temp = new TempFolder())
            {
                string shallow = temp.AddFile("a.pdf");
                string deep = temp.AddFile(DeepFolder + @"\b.pdf");
                Assert.True(deep.Length > 300);

                var found = FileDiscovery.Discover(new[] { temp.Path });

                AssertFinds(found, shallow, deep);
                Assert.Empty(found.Problems);
            }
        }

        [Fact]
        public void AFileWithAVeryLongPathCanBeDroppedItself()
        {
            using (var temp = new TempFolder())
            {
                string deep = temp.AddFile(DeepFolder + @"\b.pdf");

                var found = FileDiscovery.Discover(new[] { deep });

                AssertFinds(found, deep);
                Assert.Empty(found.Problems);
            }
        }

        [Fact]
        public void AFolderAlsoReachedThroughAJunctionIsFoundOnceUnderItsRealPath()
        {
            using (var temp = new TempFolder())
            {
                string file = temp.AddFile(@"real\a.pdf");
                // Named to be reached before the real folder.
                temp.AddJunction("a link", temp.Combine("real"));

                AssertFinds(FileDiscovery.Discover(new[] { temp.Path }), file);
            }
        }

        [Fact]
        public void AJunctionToItsOwnParentDoesNotRepeatTheFiles()
        {
            using (var temp = new TempFolder())
            {
                string file = temp.AddFile("a.pdf");
                temp.AddJunction("self", temp.Path);

                var found = FileDiscovery.Discover(new[] { temp.Path });

                AssertFinds(found, file);
                Assert.Empty(found.Problems);
            }
        }

        [Fact]
        public void AJunctionToAFolderElsewhereIsStillFollowed()
        {
            using (var temp = new TempFolder())
            using (var elsewhere = new TempFolder())
            {
                string file = elsewhere.AddFile("a.pdf");
                temp.AddJunction("link", elsewhere.Path);

                AssertFinds(FileDiscovery.Discover(new[] { temp.Path }), file);
            }
        }

        [Fact]
        public void AFolderAndAJunctionToItDroppedTogetherAreCountedOnce()
        {
            using (var temp = new TempFolder())
            {
                string file = temp.AddFile(@"real\a.pdf");
                string link = temp.AddJunction("link", temp.Combine("real"));

                AssertFinds(FileDiscovery.Discover(new[] { link, temp.Combine("real") }), file);
            }
        }

        [Fact]
        public void AJunctionDroppedLaterGivesTheSamePathSoTheFileIsSkippedAsAlreadyListed()
        {
            using (var temp = new TempFolder())
            {
                string file = temp.AddFile(@"real\a.pdf");
                string link = temp.AddJunction("link", temp.Combine("real"));

                AssertFinds(FileDiscovery.Discover(new[] { link }), file);
            }
        }

        [Fact]
        public void AJunctionWhoseTargetIsGoneIsReported()
        {
            using (var temp = new TempFolder())
            {
                string file = temp.AddFile("z.pdf");
                string link = temp.AddJunction("link", temp.AddFolder("target"));
                Directory.Delete(temp.Combine("target"));

                var found = FileDiscovery.Discover(new[] { temp.Path });

                AssertFinds(found, file);
                Assert.Equal(new[] { link }, found.Problems.Select(p => p.Path));
            }
        }

        [Fact]
        public void ABlockedSubfolderIsReportedAndTheRestIsStillFound()
        {
            using (var temp = new TempFolder())
            {
                string before = temp.AddFile(@"a\1.pdf");
                temp.AddFile(@"b\2.pdf");
                string after = temp.AddFile(@"c\3.pdf");
                temp.Block(temp.Combine("b"));

                var found = FileDiscovery.Discover(new[] { temp.Path });

                AssertFinds(found, before, after);
                var problem = Assert.Single(found.Problems);
                Assert.Equal(temp.Combine("b"), problem.Path);
                Assert.NotEqual("", problem.Message);
            }
        }

        [Fact]
        public void WindowsOwnHiddenJunctionsAreIgnored()
        {
            // Like "My Music" in Documents, which leads to a folder the user did not drop.
            using (var temp = new TempFolder())
            using (var elsewhere = new TempFolder())
            {
                string file = temp.AddFile("a.pdf");
                elsewhere.AddFile("not dropped.pdf");
                string link = temp.AddJunction("My Music", elsewhere.Path);
                File.SetAttributes(link, File.GetAttributes(link) | FileAttributes.Hidden | FileAttributes.System);

                var found = FileDiscovery.Discover(new[] { temp.Path });

                AssertFinds(found, file);
                Assert.Empty(found.Problems);
            }
        }

        [Fact]
        public void AMissingItemIsReportedAndTheOthersAreStillFound()
        {
            using (var temp = new TempFolder())
            {
                string file = temp.AddFile("a.pdf");

                var found = FileDiscovery.Discover(new[] { temp.Combine("gone.pdf"), file });

                AssertFinds(found, file);
                Assert.Equal(new[] { temp.Combine("gone.pdf") }, found.Problems.Select(p => p.Path));
            }
        }
    }
}
