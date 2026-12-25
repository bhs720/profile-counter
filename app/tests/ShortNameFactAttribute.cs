using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Xunit;

namespace TIFPDFCounter.Tests
{
    /// <summary>
    /// A fact that needs the temp volume to generate 8.3 short names. That is a per-volume
    /// Windows setting, so the test is skipped rather than failed where it is off.
    /// </summary>
    public sealed class ShortNameFactAttribute : FactAttribute
    {
        public ShortNameFactAttribute()
        {
            using (var file = new TempLongNamedFile())
            {
                if (file.ShortPath == null)
                    Skip = "The temp volume does not generate 8.3 short names.";
            }
        }
    }

    /// <summary>A real file whose name is too long for 8.3, so it has a distinct short name.</summary>
    internal sealed class TempLongNamedFile : IDisposable
    {
        public readonly string LongPath;

        /// <summary>The same file with its name in 8.3 form, or null when it has none.</summary>
        public readonly string ShortPath;

        public TempLongNamedFile()
        {
            // Only the file name differs between the two spellings: the temp directory may
            // itself be spelled either way, depending on the user name.
            LongPath = Path.Combine(Path.GetTempPath(), "pfc drawing set " + Guid.NewGuid().ToString("N") + ".pdf");
            File.WriteAllBytes(LongPath, new byte[1]);

            var buffer = new StringBuilder(1024);
            uint length = GetShortPathName(LongPath, buffer, (uint)buffer.Capacity);
            string shortName = length == 0 ? null : Path.GetFileName(buffer.ToString());
            if (shortName != null && shortName.IndexOf('~') >= 0)
                ShortPath = Path.Combine(Path.GetTempPath(), shortName);
        }

        public void Dispose()
        {
            File.Delete(LongPath);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetShortPathName(string longPath, StringBuilder shortPath, uint bufferLength);
    }
}
