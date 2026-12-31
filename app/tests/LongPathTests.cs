using System.CodeDom.Compiler;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.CSharp;
using Xunit;

namespace TIFPDFCounter.Tests
{
    /// <summary>
    /// Windows refuses paths of 260 characters or more unless they carry a prefix, and
    /// finding such a file is no use if it then cannot be read.
    /// </summary>
    public class LongPathTests
    {
        private static readonly string Tail = string.Join(@"\", Enumerable.Repeat(new string('d', 60), 5)) + @"\a.pdf";

        [Fact]
        public void AnOrdinaryPathIsUnchanged()
        {
            Assert.Equal(@"C:\files\a.pdf", LongPath.ForOpening(@"C:\files\a.pdf"));
        }

        [Fact]
        public void ALongPathIsPrefixed()
        {
            Assert.Equal(@"\\?\C:\" + Tail, LongPath.ForOpening(@"C:\" + Tail));
        }

        [Fact]
        public void ALongNetworkPathIsPrefixedInItsOwnForm()
        {
            Assert.Equal(@"\\?\UNC\server\share\" + Tail, LongPath.ForOpening(@"\\server\share\" + Tail));
        }

        [Fact]
        public void APrefixedPathIsUnchanged()
        {
            Assert.Equal(@"\\?\C:\" + Tail, LongPath.ForOpening(@"\\?\C:\" + Tail));
        }

        /// <summary>
        /// Run in a separate program because the test host declares itself able to use long
        /// paths and the app does not, so in this process Windows would accept any of them.
        /// </summary>
        [Fact]
        public void AProgramLikeTheAppCanFindAndReadAFileWithALongPath()
        {
            const string source = @"
                using System; using System.Collections.Generic; using System.Linq; using TIFPDFCounter;
                [assembly: System.Runtime.Versioning.TargetFramework("".NETFramework,Version=v4.8"")]
                static class Program {
                    static void Main(string[] args) {
                        var found = FileDiscovery.Discover(args);
                        long length;
                        bool read = Utility.TryGetFileLength(found.Files.OrderBy(f => f.Length).Last(), out length);
                        List<TPCFile> unreadable;
                        var groups = DuplicateFiles.Find(found.Files.Select(f => new TPCFile(f, 1, 0)), out unreadable);
                        Console.Write(""found={0} length={1} duplicates={2} unreadable={3} problems={4}"",
                            found.Files.Count, length, groups.Sum(g => g.Count()), unreadable.Count, found.Problems.Count);
                    }
                }";

            using (var program = new TempFolder())
            using (var temp = new TempFolder())
            {
                temp.AddFile(Tail, "same");
                temp.AddFile("b.pdf", "same");

                string core = typeof(LongPath).Assembly.Location;
                File.Copy(core, program.Combine(Path.GetFileName(core)));
                var options = new CompilerParameters(new[] { "System.dll", "System.Core.dll", core }, program.Combine("probe.exe"))
                {
                    GenerateExecutable = true
                };
                using (var compiler = new CSharpCodeProvider())
                {
                    var compiled = compiler.CompileAssemblyFromSource(options, source);
                    Assert.False(compiled.Errors.HasErrors, string.Join("\n", compiled.Output.Cast<string>()));
                }

                var start = new ProcessStartInfo(options.OutputAssembly, "\"" + temp.Path + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true
                };
                using (var process = Process.Start(start))
                {
                    string printed = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                    Assert.Equal("found=2 length=4 duplicates=2 unreadable=0 problems=0", printed);
                }
            }
        }
    }
}
