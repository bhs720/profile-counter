using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace TIFPDFCounter.Tests
{
    /// <summary>
    /// The app saves its settings every time the main window closes. Whatever Load could
    /// not read is therefore overwritten with defaults within one session, taking the
    /// user's custom page sizes with it, unless it is kept somewhere first.
    /// </summary>
    public sealed class SettingsFileTests : IDisposable
    {
        public class Sample
        {
            public string Name { get; set; }
            public bool OnByDefault { get; set; } = true;
            public decimal Number { get; set; }

            [JsonExtensionData]
            private IDictionary<string, JToken> Unknown { get; set; }
        }

        private readonly string directory;
        private readonly string path;

        public SettingsFileTests()
        {
            directory = Path.Combine(Path.GetTempPath(), "pfc-settings-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "UserSettings.json");
        }

        public void Dispose()
        {
            foreach (string file in Directory.GetFiles(directory))
                File.SetAttributes(file, FileAttributes.Normal);
            Directory.Delete(directory, true);
        }

        [Fact]
        public void SavedSettingsAreLoadedBack()
        {
            new SettingsFile<Sample>(path).Save(new Sample { Name = "mine" });

            var file = new SettingsFile<Sample>(path);

            Assert.Equal("mine", file.Load().Name);
            Assert.False(file.Unreadable);
            Assert.Null(file.BackupPath);
        }

        [Fact]
        public void AFirstRunIsNotReportedAsAProblem()
        {
            var file = new SettingsFile<Sample>(path);

            Assert.Null(file.Load());
            Assert.False(file.Unreadable);
            Assert.Empty(Directory.GetFiles(directory));
        }

        [Theory]
        [InlineData("")]
        [InlineData("null")]
        [InlineData("[]")]
        [InlineData("{\"Name\":\"mi")]
        [InlineData("{\"OnByDefault\":\"maybe\"}")]
        public void AnUnreadableFileIsBackedUpBeforeItCanBeOverwritten(string contents)
        {
            File.WriteAllText(path, contents);
            var file = new SettingsFile<Sample>(path);

            Assert.Null(file.Load());
            Assert.True(file.Unreadable);
            Assert.Equal(path + ".bad", file.BackupPath);

            file.Save(new Sample { Name = "defaults" });

            Assert.Equal(contents, File.ReadAllText(file.BackupPath));
            Assert.Equal("defaults", new SettingsFile<Sample>(path).Load().Name);
        }

        [Fact]
        public void SettingsFromANewerVersionAreKept()
        {
            File.WriteAllText(path, "{\"Name\":\"mine\",\"Later\":{\"When\":\"2026-01-02T03:04:05Z\",\"Size\":1.10}}");
            var file = new SettingsFile<Sample>(path);

            var settings = file.Load();
            Assert.False(file.Unreadable);
            settings.Name = "changed";
            file.Save(settings);

            string saved = File.ReadAllText(path);
            Assert.Contains("\"changed\"", saved);
            Assert.Contains("\"2026-01-02T03:04:05Z\"", saved);
            Assert.Contains("1.10", saved);
        }

        [Fact]
        public void ASettingMissingFromTheFileKeepsItsDefault()
        {
            File.WriteAllText(path, "{\"Name\":\"mine\"}");

            Assert.True(new SettingsFile<Sample>(path).Load().OnByDefault);
        }

        [Fact]
        public void ANullValueKeepsTheDefaultAndTheOtherSettings()
        {
            File.WriteAllText(path, "{\"Name\":\"mine\",\"OnByDefault\":null}");
            var settings = new SettingsFile<Sample>(path).Load();

            Assert.True(settings.OnByDefault);
            Assert.Equal("mine", settings.Name);
        }

        [Fact]
        public void NumbersDoNotDependOnTheCulture()
        {
            var original = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                new SettingsFile<Sample>(path).Save(new Sample { Number = 1.5m });

                Assert.Contains("1.5", File.ReadAllText(path));
                Assert.Equal(1.5m, new SettingsFile<Sample>(path).Load().Number);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = original;
            }
        }

        [Fact]
        public void ASecondBackupDoesNotReplaceTheFirst()
        {
            File.WriteAllText(path, "first");
            new SettingsFile<Sample>(path).Load();
            File.WriteAllText(path, "second");

            var file = new SettingsFile<Sample>(path);
            file.Load();

            Assert.Equal("first", File.ReadAllText(path + ".bad"));
            Assert.Equal(path + ".bad2", file.BackupPath);
            Assert.Equal("second", File.ReadAllText(file.BackupPath));
        }

        [Fact]
        public void AFileThatCannotBeBackedUpIsNeverOverwritten()
        {
            new SettingsFile<Sample>(path).Save(new Sample { Name = "mine" });
            var file = new SettingsFile<Sample>(path);

            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Assert.Null(file.Load());

            Assert.True(file.Unreadable);
            Assert.Null(file.BackupPath);

            // The lock is gone by now, so only the refusal to save protects the file.
            file.Save(new Sample { Name = "defaults" });

            Assert.Equal("mine", new SettingsFile<Sample>(path).Load().Name);
        }

        [Fact]
        public void AReadOnlyFileIsStillLoaded()
        {
            new SettingsFile<Sample>(path).Save(new Sample { Name = "mine" });
            File.SetAttributes(path, FileAttributes.ReadOnly);

            var file = new SettingsFile<Sample>(path);

            Assert.Equal("mine", file.Load()?.Name);
            Assert.False(file.Unreadable);
        }
    }
}
