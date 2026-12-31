using System.Collections.Generic;
using Xunit;

namespace TIFPDFCounter.Tests
{
    /// <summary>
    /// A file already in the report must not be counted again when it is dropped a second
    /// time, however its path is spelled. Customers price work from these totals.
    /// </summary>
    public class DropFilterTests
    {
        private static List<string> Filter(string[] dropped, string[] accepted, out int skipped)
        {
            return DropFilter.NewFiles(dropped, accepted, out skipped);
        }

        [Theory]
        [InlineData(@"C:\files\a.pdf")]
        [InlineData(@"C:\FILES\A.PDF")]
        [InlineData(@"C:/files/a.pdf")]
        [InlineData(@"C:\files\sub\..\a.pdf")]
        public void AnAlreadyAcceptedFileIsSkippedHoweverItIsSpelled(string redropped)
        {
            int skipped;
            var result = Filter(new[] { redropped }, new[] { @"C:\files\a.pdf" }, out skipped);

            Assert.Empty(result);
            Assert.Equal(1, skipped);
        }

        [ShortNameFact]
        public void AnAlreadyAcceptedFileIsSkippedWhenDroppedByItsShortName()
        {
            using (var file = new TempLongNamedFile())
            {
                int skipped;
                var result = Filter(new[] { file.ShortPath }, new[] { file.LongPath }, out skipped);

                Assert.Empty(result);
                Assert.Equal(1, skipped);
            }
        }

        [NetworkDriveFact]
        public void AFileOnAMappedDriveIsSkippedWhenDroppedByItsNetworkPath()
        {
            using (var temp = new TempFolder())
            using (var drive = TempDrive.ForNetwork(TempDrive.NetworkPath(temp.Path)))
            {
                int skipped;
                var result = Filter(new[] { TempDrive.NetworkPath(temp.Path) + @"\sub\a.pdf" },
                    new[] { drive.Letter + @"\sub\a.pdf" }, out skipped);

                Assert.Empty(result);
                Assert.Equal(1, skipped);
            }
        }

        [Fact]
        public void AFileOnADriveThatStandsForAFolderIsSkippedWhenDroppedFromThatFolder()
        {
            using (var temp = new TempFolder())
            using (var drive = TempDrive.ForFolder(temp.Path))
            {
                int skipped;
                var result = Filter(new[] { temp.Combine("a.pdf") }, new[] { drive.Letter + @"\a.pdf" }, out skipped);

                Assert.Empty(result);
                Assert.Equal(1, skipped);
            }
        }

        [Fact]
        public void NewFilesKeepTheirOrderAndSpelling()
        {
            int skipped;
            var result = Filter(
                new[] { @"C:\files\C.pdf", @"C:\files\A.PDF", @"C:\files\b.pdf" },
                new[] { @"C:\files\a.pdf" }, out skipped);

            Assert.Equal(new[] { @"C:\files\C.pdf", @"C:\files\b.pdf" }, result);
            Assert.Equal(1, skipped);
        }

        [Fact]
        public void TheSameNameInAnotherFolderIsADifferentFile()
        {
            int skipped;
            var result = Filter(new[] { @"C:\other\a.pdf" }, new[] { @"C:\files\a.pdf" }, out skipped);

            Assert.Equal(new[] { @"C:\other\a.pdf" }, result);
            Assert.Equal(0, skipped);
        }

        [Fact]
        public void AFileReachedTwiceInOneDropIsReturnedOnceAndNotReportedAsSkipped()
        {
            int skipped;
            var result = Filter(new[] { @"C:\files\a.pdf", @"C:\files\A.PDF" }, new string[0], out skipped);

            Assert.Equal(new[] { @"C:\files\a.pdf" }, result);
            Assert.Equal(0, skipped);
        }

        [Fact]
        public void APathThatCannotBeResolvedIsKeptRatherThanDiscarded()
        {
            int skipped;
            var result = Filter(new[] { "bad\0path.pdf" }, new[] { @"C:\files\a.pdf" }, out skipped);

            Assert.Equal(new[] { "bad\0path.pdf" }, result);
            Assert.Equal(0, skipped);
        }
    }
}
