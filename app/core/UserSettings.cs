using System.Collections.Generic;
using System.Drawing;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TIFPDFCounter
{
    /// <summary>
    /// The names and values of FormWindowState, which belongs to Windows Forms.
    /// </summary>
    public enum SavedWindowState
    {
        Normal,
        Minimized,
        Maximized
    }

    /// <summary>
    /// The user's settings. A new one needs a default here, because it is missing from the
    /// files of everyone who already uses the program.
    /// </summary>
    public class UserSettings
    {
        public string AppWebsiteUrl { get; set; } = "https://bhs720.github.io/profile-counter";
        public string AppUpdateJsonUrl { get; set; } = "https://bhs720.github.io/profile-counter/latest_version.json";
        /// <summary>
        /// Deliberately has no default here. Reading a file adds to a list that already
        /// exists, so the standard sizes would be mixed with the user's own.
        /// </summary>
        public List<PageSize> PageSizes { get; set; }
        public Point WindowLocation { get; set; }
        public Size WindowSize { get; set; } = new Size(640, 480);
        public SavedWindowState WindowState { get; set; }
        /// <summary>
        /// A number between 0 and 1 which represents how far away from gray a color can be before it is considered color.
        /// 0.02 is very strict. 0.25 allows for some variation (like in JPEG artifacts).
        /// </summary>
        public decimal ColorThreshold { get; set; } = 0.25m;
        /// <summary>
        /// Do we want to check if the page is in color (true), or get the page size only (false)
        /// </summary>
        public bool PerformColorAnalysis { get; set; } = true;
        /// <summary>
        /// Check for program updates on startup
        /// </summary>
        public bool CheckForProgramUpdates { get; set; } = true;
        /// <summary>
        /// Compare the MD5 sum of files to see if the file bytes are exactly the same
        /// </summary>
        public bool CheckForDuplicateFiles { get; set; } = true;
        /// <summary>
        /// Should we check pixels exhaustively (true), or look at the image colorspace only (false)
        /// </summary>
        public bool CheckImagePixels { get; set; } = true;
        /// <summary>
        /// Mark the pages that appear to be damaged. They are counted either way.
        /// </summary>
        public bool ShowWarnings { get; set; } = true;

        /// <summary>The settings of a later version, kept so that saving does not lose them.</summary>
        [JsonExtensionData]
        private IDictionary<string, JToken> Unknown { get; set; }

        /// <summary>
        /// Hard-coded default user settings
        /// </summary>
        public static UserSettings Default
        {
            get { return new UserSettings { PageSizes = DefaultPageSizes }; }
        }

        /// <summary>
        /// Hard-coded standard page sizes
        /// </summary>
        public static List<PageSize> DefaultPageSizes
        {
            get
            {
                return new List<PageSize>
                {
                    new PageSize("ANSI-A [ 8.5 × 11 ]", 8, 9, 10, 12),
                    new PageSize("Legal [ 8.5 × 14 ]", 8, 9, 13, 15),
                    new PageSize("ANSI-B [ 11 × 17 ]", 10.5m, 11.5m, 16.5m, 17.5m),
                    new PageSize("ANSI-C [ 17 × 22 ]", 16, 18, 21, 23),
                    new PageSize("ANSI-D [ 22 × 34 ]", 21, 23, 33, 35),
                    new PageSize("ANSI-E [ 34 × 44 ]", 33, 35, 43, 45),
                    new PageSize("ARCH-B [ 12 × 18 ]", 11.5m, 12.5m, 17.5m, 18.5m),
                    new PageSize("ARCH-C [ 18 × 24 ]", 17, 19, 23, 25),
                    new PageSize("ARCH-D [ 24 × 36 ]", 23, 25, 35, 37),
                    new PageSize("ARCH-E1 [ 30 × 42 ]", 29, 31, 41, 43),
                    new PageSize("ARCH-E [ 36 × 48 ]", 35, 37, 47, 49),
                    new PageSize("Large Format", 13, 99999, 13, 99999),
                    new PageSize("Small Format", 0, 99999, 0, 99999)
                };
            }
        }
    }
}
