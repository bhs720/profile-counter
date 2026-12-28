using System;
using System.Collections.Generic;
using System.Drawing;

namespace TIFPDFCounter
{
    /// <summary>
    /// Checks a saved window position against the monitors connected now. The monitor it
    /// was saved on may have been unplugged, moved or changed resolution since.
    /// </summary>
    public static class WindowPlacement
    {
        // Enough of the title bar to see and drag. A window with this much showing is where
        // the user left it, even if the rest hangs over an edge.
        private const int TitleBarHeight = 30;
        private const int MinReachableWidth = 100;
        private const int MinReachableHeight = 15;

        /// <param name="workingAreas">
        /// The monitors' working areas. When two are equally near, the earlier one is used.
        /// </param>
        /// <returns>
        /// <paramref name="window"/> unchanged when its title bar can be reached. Otherwise
        /// the window moved onto the nearest monitor, and shrunk if it does not fit there.
        /// </returns>
        public static Rectangle EnsureReachable(Rectangle window, IReadOnlyList<Rectangle> workingAreas)
        {
            if (workingAreas.Count == 0)
                return window;

            Rectangle nearest = workingAreas[0];
            double nearestDistance = double.MaxValue;

            foreach (Rectangle area in workingAreas)
            {
                if (IsTitleBarReachable(window, area))
                    return window;

                double dx = Gap(window.X, window.Width, area.X, area.Width);
                double dy = Gap(window.Y, window.Height, area.Y, area.Height);
                double distance = dx * dx + dy * dy;
                if (distance < nearestDistance)
                {
                    nearest = area;
                    nearestDistance = distance;
                }
            }

            int width = Math.Min(window.Width, nearest.Width);
            int height = Math.Min(window.Height, nearest.Height);
            return new Rectangle(
                Math.Max(nearest.X, Math.Min(window.X, nearest.Right - width)),
                Math.Max(nearest.Y, Math.Min(window.Y, nearest.Bottom - height)),
                width, height);
        }

        private static bool IsTitleBarReachable(Rectangle window, Rectangle area)
        {
            return Overlap(window.X, window.Width, area.X, area.Width) >= MinReachableWidth
                && Overlap(window.Y, TitleBarHeight, area.Y, area.Height) >= MinReachableHeight;
        }

        // The arithmetic is in long because the position comes from a file, and an extreme
        // one must not overflow.
        private static long Overlap(long start, long length, long otherStart, long otherLength)
        {
            return Math.Min(start + length, otherStart + otherLength) - Math.Max(start, otherStart);
        }

        private static long Gap(long start, long length, long otherStart, long otherLength)
        {
            return Math.Max(0, -Overlap(start, length, otherStart, otherLength));
        }
    }
}
