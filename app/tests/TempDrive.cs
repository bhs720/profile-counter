using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Xunit;

namespace TIFPDFCounter.Tests
{
    /// <summary>
    /// A fact that needs a drive letter mapped to a network path. It uses this computer's own
    /// administrative share, so it is skipped rather than failed where that is not available.
    /// </summary>
    public sealed class NetworkDriveFactAttribute : FactAttribute
    {
        public NetworkDriveFactAttribute()
        {
            if (!Directory.Exists(TempDrive.NetworkPath(Path.GetTempPath())))
                Skip = "This computer's administrative share cannot be opened.";
        }
    }

    /// <summary>A drive letter that leads to a folder, removed afterwards.</summary>
    internal sealed class TempDrive : IDisposable
    {
        /// <summary>For example "V:".</summary>
        public readonly string Letter;
        private readonly string removal;

        private TempDrive(string letter, string creation, string removal)
        {
            Letter = letter;
            this.removal = removal;
            Run(creation);
        }

        public static TempDrive ForFolder(string folder)
        {
            string letter = FreeLetter();
            return new TempDrive(letter, "subst " + letter + " \"" + folder + "\"", "subst " + letter + " /d");
        }

        public static TempDrive ForNetwork(string networkPath)
        {
            string letter = FreeLetter();
            return new TempDrive(letter, "net use " + letter + " \"" + networkPath + "\" /persistent:no",
                "net use " + letter + " /delete /y");
        }

        /// <summary>The path by which another computer would reach a local folder.</summary>
        public static string NetworkPath(string folder)
        {
            string full = Path.GetFullPath(folder);
            return @"\\localhost\" + full[0] + "$" + full.Substring(2).TrimEnd('\\');
        }

        private static string FreeLetter()
        {
            var used = Directory.GetLogicalDrives().Select(d => char.ToUpperInvariant(d[0]));
            return "VUTSRQPONMLKJIHG".Except(used).First() + ":";
        }

        private static void Run(string command)
        {
            var start = new ProcessStartInfo("cmd.exe", "/c " + command)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            };
            using (var process = Process.Start(start))
            {
                process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                Assert.Equal(0, process.ExitCode);
            }
        }

        public void Dispose()
        {
            Run(removal);
        }
    }
}
