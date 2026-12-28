using System;
using System.IO;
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
        }

        private readonly string directory;
        private readonly string path;

        public SettingsFileTests()
        {
            directory = Path.Combine(Path.GetTempPath(), "pfc-settings-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "UserSettings.xml");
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
        [InlineData("<Sample><Name>mi")]
        [InlineData("<Sample><Name>mine</Name><AddedLater>1</AddedLater></Sample>")]
        [InlineData("<Sample added=\"1\"><Name>mine</Name></Sample>")]
        [InlineData("<Sample xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:nil=\"true\" />")]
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
