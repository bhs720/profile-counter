using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;

namespace TIFPDFCounter.Tests
{
    /// <summary>
    /// Runs the real pfc-tool.exe and asserts protocol conformance only.
    /// <para>
    /// Deliberately nothing about colour classification: the pfc-regression skill
    /// verifies that properly, against a shipped baseline over a corpus of real files.
    /// Repeating it here would produce a test that fails for reasons unrelated to the C#
    /// code -- a mupdf version bump, a patch refresh -- and that is not what this suite
    /// is for.
    /// </para>
    /// </summary>
    public class PfcToolIntegrationTests
    {
        private readonly ITestOutputHelper output;

        public PfcToolIntegrationTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        private static AnalysisOptions Options(bool colorAnalysis = true)
        {
            return new AnalysisOptions
            {
                ToolPath = RepoLayout.PfcToolPath,
                PerformColorAnalysis = colorAnalysis,
                ColorThreshold = 0.25m,
                CheckImagePixels = true
            };
        }

        /// <summary>
        /// Runs one file to completion. FileAnalyzer has no timeout by design; a test
        /// host needs one so that a hang is a failing test rather than a hung suite.
        /// </summary>
        private static FileAnalyzer Analyze(string path, bool colorAnalysis = true)
        {
            var analyzer = new FileAnalyzer(path, Options(colorAnalysis), new PfcToolProcessFactory());
            using (var done = new ManualResetEventSlim(false))
            {
                analyzer.AnalysisComplete += a => done.Set();
                analyzer.Go();

                Assert.True(done.Wait(TimeSpan.FromSeconds(120)),
                    "Analysis of " + path + " did not complete within 120 seconds.");
            }

            return analyzer;
        }

        [PfcToolFact]
        public void AFileWithAVeryLongPathIsAnalyzed()
        {
            string sample = Directory.GetFiles(RepoLayout.TestFilesDirectory, "*.pdf").First();
            using (var temp = new TempFolder())
            {
                string path = temp.AddFile(string.Join(@"\", Enumerable.Repeat(new string('d', 60), 5)) + @"\a.pdf");
                File.Copy(sample, @"\\?\" + path, true);

                var analyzer = Analyze(path, colorAnalysis: false);

                Assert.False(analyzer.Failed, analyzer.Errors.ToString());
                Assert.Equal(path, analyzer.Result.Filename);
            }
        }

        [PfcToolFact]
        public void EverySamplePdfConformsToTheProtocol()
        {
            string[] files = Directory.GetFiles(RepoLayout.TestFilesDirectory, "*.pdf");
            Assert.NotEmpty(files);

            foreach (string file in files)
            {
                output.WriteLine("Analyzing " + Path.GetFileName(file));

                var analyzer = Analyze(file);

                Assert.False(analyzer.Cancelled, file);
                Assert.False(analyzer.Failed, file + " failed: " + analyzer.Errors);
                Assert.NotNull(analyzer.Result);
                Assert.True(analyzer.Result.PageCount > 0, file + " reported no pages.");

                // The count in the header and the number of Page= lines must agree.
                Assert.Equal(analyzer.Result.PageCount, analyzer.Result.Pages.Count);

                foreach (var page in analyzer.Result.Pages)
                {
                    Assert.True(page.Width > 0m, file + " page " + page.PageNumber + " has width " + page.Width);
                    Assert.True(page.Height > 0m, file + " page " + page.PageNumber + " has height " + page.Height);
                }
            }
        }

        [PfcToolFact]
        public void AFileThatDoesNotExistFailsCleanly()
        {
            string missing = Path.Combine(RepoLayout.TestFilesDirectory, "no-such-file-" + Guid.NewGuid().ToString("N") + ".pdf");

            var analyzer = Analyze(missing);

            Assert.True(analyzer.Failed);
            Assert.NotEqual(string.Empty, analyzer.Errors.ToString().Trim());
        }

        /// <summary>
        /// Writes a two-page PDF with a correct xref, so that any message from the
        /// analyzer is about the second page and not about the file needing repair.
        /// </summary>
        private static string WritePdf(string secondPage)
        {
            string[] objects =
            {
                "<</Type/Catalog/Pages 2 0 R>>",
                "<</Type/Pages/Count 2/Kids[3 0 R 4 0 R]>>",
                "<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]>>",
                secondPage,
                "<</NotAStream true>>",
                "<</Length 0>>\nstream\n\nendstream",
                "null"
            };

            var pdf = new StringBuilder("%PDF-1.4\n");
            var offsets = new List<int>();
            for (int i = 0; i < objects.Length; i++)
            {
                offsets.Add(pdf.Length);
                pdf.Append(i + 1).Append(" 0 obj\n").Append(objects[i]).Append("\nendobj\n");
            }

            int xref = pdf.Length;
            pdf.Append("xref\n0 8\n0000000000 65535 f \n");
            foreach (int offset in offsets)
                pdf.Append(offset.ToString("D10")).Append(" 00000 n \n");
            pdf.Append("trailer\n<</Size 8/Root 1 0 R>>\nstartxref\n").Append(xref).Append("\n%%EOF\n");

            string path = Path.Combine(Path.GetTempPath(), "pfc-test-" + Guid.NewGuid().ToString("N") + ".pdf");
            File.WriteAllText(path, pdf.ToString(), Encoding.ASCII);
            return path;
        }

        /// <summary>
        /// Object 5 is not a stream, 6 is an empty one, 7 is null and 99 does not exist.
        /// A page with no content is blank on purpose, and a page whose only fault is its
        /// type still shows its content, so neither is damaged. Color analysis must make
        /// no difference, because without it the page's content is never read.
        /// </summary>
        [PfcToolTheory]
        [InlineData("<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]>>", false)]
        [InlineData("<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]/Contents[]>>", false)]
        [InlineData("<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]/Contents 6 0 R>>", false)]
        [InlineData("<</Parent 2 0 R/MediaBox[0 0 612 792]/Contents 6 0 R>>", false)]
        [InlineData("<</Tqpe/Page/Parent 2 0 R/MediaBox[0 0 612 792]/Contents 6 0 R>>", false)]
        [InlineData("<</Tqpe/Page/Parent 2 0 R>>", true)]
        [InlineData("null", true)]
        [InlineData("42", true)]
        [InlineData("<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]/Contents 5 0 R>>", true)]
        [InlineData("<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]/Contents 7 0 R>>", true)]
        [InlineData("<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]/Contents 99 0 R>>", true)]
        [InlineData("<</Type/Page/Parent 2 0 R/MediaBox[0 0 612 792]/Contents[6 0 R 5 0 R]>>", true)]
        public void ALostPageOrLostContentIsReportedAsDamage(string secondPage, bool damaged)
        {
            string path = WritePdf(secondPage);
            try
            {
                foreach (bool colorAnalysis in new[] { true, false })
                {
                    var analyzer = Analyze(path, colorAnalysis);
                    output.WriteLine(analyzer.Errors.ToString());

                    Assert.False(analyzer.Failed, analyzer.Errors.ToString());
                    Assert.Equal(new[] { false, damaged }, analyzer.Result.Pages.Select(p => p.Damaged));

                    // The reason is given even when MuPDF printed nothing.
                    Assert.Equal(damaged, Regex.IsMatch(analyzer.Result.Pages[1].Messages, "page (record|content) is missing"));
                }
            }
            finally
            {
                File.Delete(path);
            }
        }

        [PfcToolFact]
        public void ABatchOfEverySampleFileFinishes()
        {
            string[] files = Directory.GetFiles(RepoLayout.TestFilesDirectory, "*.pdf");
            Assert.NotEmpty(files);

            // AnalysisBatch is single-threaded by contract: it carries no lock of its own,
            // and its correctness depends entirely on its dispatcher running one posted
            // action at a time on a single logical thread. A dispatcher that ran actions on
            // arbitrary thread pool threads (e.g. via ThreadPool.QueueUserWorkItem) would
            // let two real analyzers complete at once and mutate `running`/`results` and
            // call Pump() concurrently -- exactly the race the dispatcher seam exists to
            // rule out. So this test drains QueueDispatcher from its own thread instead of
            // blocking on a wait handle: a wait handle has nothing to run the posted
            // actions, but the child processes still complete on their own thread pool
            // threads, so RunUntilIdle() is called in a loop until the batch reports
            // finished, sleeping briefly whenever nothing is queued yet.
            var dispatcher = new QueueDispatcher();
            var batch = new AnalysisBatch(files, Options(), new PfcToolProcessFactory(), dispatcher, maxConcurrency: 2);

            bool finished = false;
            batch.BatchFinished += () => finished = true;
            batch.Start();

            var deadline = DateTime.UtcNow.AddSeconds(180);
            while (!finished && DateTime.UtcNow < deadline)
            {
                if (dispatcher.RunUntilIdle() == 0)
                    Thread.Sleep(10); // nothing queued yet; a child process is still working
            }

            Assert.True(finished, "The batch did not finish within 180 seconds.");

            Assert.Equal(files.Length, batch.Results.Count + batch.Failures.Count);
            Assert.Empty(batch.Failures);
        }
    }
}
