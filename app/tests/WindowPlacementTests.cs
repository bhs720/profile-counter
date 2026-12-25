using System.Drawing;
using Xunit;

namespace TIFPDFCounter.Tests
{
    /// <summary>
    /// The main window reopens where it was last closed. That place may be on a monitor
    /// that has since been unplugged, moved or changed resolution.
    /// </summary>
    public class WindowPlacementTests
    {
        private static readonly Rectangle Primary = new Rectangle(0, 0, 2560, 1392);
        private static readonly Rectangle Right = new Rectangle(2560, 0, 2560, 1392);
        private static readonly Rectangle Left = new Rectangle(-1920, 0, 1920, 1040);

        [Fact]
        public void AWindowOnAMonitorThatIsGoneMovesToTheNearestEdge()
        {
            // As reported: last closed on a monitor to the left, reopened with only the
            // primary and one to its right.
            var result = WindowPlacement.EnsureReachable(
                new Rectangle(-1482, 487, 700, 520), new[] { Primary, Right });

            Assert.Equal(new Rectangle(0, 487, 700, 520), result);
        }

        [Fact]
        public void TheNearestMonitorIsUsedRatherThanThePrimary()
        {
            var result = WindowPlacement.EnsureReachable(
                new Rectangle(5400, 100, 700, 520), new[] { Primary, Right });

            Assert.Equal(new Rectangle(5120 - 700, 100, 700, 520), result);
        }

        [Fact]
        public void AWindowTooBigForTheMonitorIsShrunkToFitWhenItIsMoved()
        {
            var laptop = new Rectangle(0, 0, 1280, 680);

            var result = WindowPlacement.EnsureReachable(new Rectangle(3000, 200, 2000, 1200), new[] { laptop });

            Assert.Equal(laptop, result);
        }

        [Theory]
        // Title bar above the top edge: the window shows, but cannot be dragged.
        [InlineData(100, -200, 100, 0)]
        // Title bar below the bottom edge, or behind the taskbar.
        [InlineData(100, 1390, 100, 872)]
        // Only a sliver of the title bar is left to grab.
        [InlineData(2550, 100, 1860, 100)]
        [InlineData(-690, 100, 0, 100)]
        public void AWindowWhoseTitleBarCannotBeReachedIsMoved(int x, int y, int expectedX, int expectedY)
        {
            var result = WindowPlacement.EnsureReachable(new Rectangle(x, y, 700, 520), new[] { Primary });

            Assert.Equal(new Rectangle(expectedX, expectedY, 700, 520), result);
        }

        [Theory]
        [InlineData(100, 100)]
        // On a second monitor, including one with negative coordinates.
        [InlineData(3000, 300)]
        [InlineData(-1482, 487)]
        // Partly over an edge, but still easy to drag back.
        [InlineData(-300, 100)]
        [InlineData(2300, 1300)]
        // Snapped to the left half: Windows places the invisible border off screen.
        [InlineData(-7, 0)]
        public void AWindowWhoseTitleBarCanBeReachedIsLeftAlone(int x, int y)
        {
            var window = new Rectangle(x, y, 700, 520);

            Assert.Equal(window, WindowPlacement.EnsureReachable(window, new[] { Primary, Left, Right }));
        }

        [Fact]
        public void AnExtremeSavedPositionDoesNotOverflow()
        {
            var result = WindowPlacement.EnsureReachable(
                new Rectangle(int.MaxValue, int.MinValue, 700, 520), new[] { Primary });

            Assert.Equal(new Rectangle(1860, 0, 700, 520), result);
        }

        [Fact]
        public void WithNoMonitorsReportedTheWindowIsLeftAlone()
        {
            var window = new Rectangle(-1482, 487, 700, 520);

            Assert.Equal(window, WindowPlacement.EnsureReachable(window, new Rectangle[0]));
        }
    }
}
