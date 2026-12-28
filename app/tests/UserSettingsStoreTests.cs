using System;
using System.Drawing;
using System.IO;
using System.Linq;
using Xunit;

namespace TIFPDFCounter.Tests
{
    /// <summary>
    /// Up to the first 3.4, settings were kept in UserSettings.xml, and those versions
    /// discard the whole file if it holds anything they do not know. It is therefore
    /// imported once and never touched, so that going back to one of them is safe.
    /// </summary>
    public sealed class UserSettingsStoreTests : IDisposable
    {
        /// <summary>A file as 3.3 writes it.</summary>
        private const string OldXml = @"<?xml version=""1.0""?>
<UserSettings xmlns:xsi=""http://www.w3.org/2001/XMLSchema-instance"" xmlns:xsd=""http://www.w3.org/2001/XMLSchema"">
  <AppWebsiteUrl>https://bhs720.github.io/profile-counter</AppWebsiteUrl>
  <AppUpdateJsonUrl>https://bhs720.github.io/profile-counter/latest_version.json</AppUpdateJsonUrl>
  <PageSizes>
    <PageSize>
      <MinWidth>1.5</MinWidth>
      <MinHeight>3</MinHeight>
      <MaxWidth>2</MaxWidth>
      <MaxHeight>4</MaxHeight>
      <Name>mine</Name>
      <Active>true</Active>
    </PageSize>
  </PageSizes>
  <WindowLocation>
    <X>10</X>
    <Y>20</Y>
  </WindowLocation>
  <WindowSize>
    <Width>800</Width>
    <Height>600</Height>
  </WindowSize>
  <WindowState>Maximized</WindowState>
  <ColorThreshold>0.1</ColorThreshold>
  <PerformColorAnalysis>true</PerformColorAnalysis>
  <CheckForProgramUpdates>false</CheckForProgramUpdates>
  <CheckForDuplicateFiles>true</CheckForDuplicateFiles>
  <CheckImagePixels>true</CheckImagePixels>
</UserSettings>";

        private readonly string folder;
        private readonly string xmlPath;
        private readonly string jsonPath;

        public UserSettingsStoreTests()
        {
            folder = Path.Combine(Path.GetTempPath(), "pfc-store-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            xmlPath = Path.Combine(folder, "UserSettings.xml");
            jsonPath = Path.Combine(folder, "UserSettings.json");
        }

        public void Dispose()
        {
            Directory.Delete(folder, true);
        }

        [Fact]
        public void OldSettingsAreImported()
        {
            File.WriteAllText(xmlPath, OldXml);
            var store = new UserSettingsStore(folder);

            var settings = store.Load();

            Assert.Null(store.Problem);
            var size = Assert.Single(settings.PageSizes);
            Assert.Equal("mine", size.Name);
            Assert.Equal(1.5m, size.MinWidth);
            Assert.Equal(0.1m, settings.ColorThreshold);
            Assert.Equal(new Point(10, 20), settings.WindowLocation);
            Assert.Equal(new Size(800, 600), settings.WindowSize);
            Assert.Equal(SavedWindowState.Maximized, settings.WindowState);
            Assert.False(settings.CheckForProgramUpdates);
            Assert.True(settings.ShowWarnings);
        }

        /// <summary>Up to 3.2.0 the list had another name.</summary>
        [Fact]
        public void PageSizesFrom320AreImported()
        {
            File.WriteAllText(xmlPath, OldXml.Replace("PageSizes>", "PageStore>"));
            var store = new UserSettingsStore(folder);

            Assert.Equal("mine", Assert.Single(store.Load().PageSizes).Name);
            Assert.Null(store.Problem);
        }

        /// <summary>
        /// 3.0 and 3.1 described a page size differently. Importing what is left of it
        /// would give sizes that match nothing, without saying so.
        /// </summary>
        [Theory]
        [InlineData("<UserSettings><PageStore><PageSize><Width><Min>8</Min><Max>9</Max></Width><Height><Min>10</Min><Max>12</Max></Height><Name>mine</Name><Active>true</Active></PageSize></PageStore></UserSettings>")]
        [InlineData("<UserSettings xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:nil=\"true\" />")]
        public void OldSettingsThatCannotBeImportedAreReported(string xml)
        {
            File.WriteAllText(xmlPath, xml);
            var store = new UserSettingsStore(folder);

            Assert.Equal(13, store.Load().PageSizes.Count);
            Assert.Contains(xmlPath, store.Problem);
        }

        [Fact]
        public void ImportedSettingsAreTheSameAfterSaving()
        {
            File.WriteAllText(xmlPath, OldXml);
            var store = new UserSettingsStore(folder);
            store.Save(store.Load());

            var settings = new UserSettingsStore(folder).Load();

            Assert.Equal("mine", Assert.Single(settings.PageSizes).Name);
            Assert.Equal(1.5m, settings.PageSizes[0].MinWidth);
            Assert.Equal(new Point(10, 20), settings.WindowLocation);
            Assert.Equal(new Size(800, 600), settings.WindowSize);
            Assert.Equal(SavedWindowState.Maximized, settings.WindowState);
            Assert.False(settings.CheckForProgramUpdates);
        }

        [Fact]
        public void TheOldFileIsNeverChanged()
        {
            File.WriteAllText(xmlPath, OldXml);
            var before = File.ReadAllBytes(xmlPath);
            var store = new UserSettingsStore(folder);

            var settings = store.Load();
            settings.PageSizes.Clear();
            settings.ShowWarnings = false;
            store.Save(settings);

            Assert.Equal(before, File.ReadAllBytes(xmlPath));
            Assert.True(File.Exists(jsonPath));
        }

        [Fact]
        public void TheNewFileWinsOnceItExists()
        {
            File.WriteAllText(xmlPath, OldXml);
            var store = new UserSettingsStore(folder);
            store.Save(store.Load());

            File.WriteAllText(xmlPath, OldXml.Replace("mine", "changed in 3.3"));
            File.SetLastWriteTimeUtc(xmlPath, DateTime.UtcNow.AddHours(1));

            Assert.Equal("mine", Assert.Single(new UserSettingsStore(folder).Load().PageSizes).Name);
        }

        [Fact]
        public void ADamagedNewFileDoesNotBringBackOldSettings()
        {
            File.WriteAllText(xmlPath, OldXml);
            File.WriteAllText(jsonPath, "{");
            var store = new UserSettingsStore(folder);

            var settings = store.Load();

            Assert.Equal(13, settings.PageSizes.Count);
            Assert.Contains(jsonPath + ".bad", store.Problem);
            Assert.Equal("{", File.ReadAllText(jsonPath + ".bad"));
        }

        [Fact]
        public void ADamagedOldFileIsReportedOnce()
        {
            File.WriteAllText(xmlPath, "<UserSettings");
            var store = new UserSettingsStore(folder);

            var settings = store.Load();
            Assert.Equal(13, settings.PageSizes.Count);
            Assert.Contains(xmlPath, store.Problem);
            store.Save(settings);

            var next = new UserSettingsStore(folder);
            next.Load();
            Assert.Null(next.Problem);
            Assert.Equal("<UserSettings", File.ReadAllText(xmlPath));
        }

        [Fact]
        public void ALockedOldFileIsTriedAgain()
        {
            File.WriteAllText(xmlPath, OldXml);
            var store = new UserSettingsStore(folder);

            UserSettings settings;
            using (new FileStream(xmlPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                settings = store.Load();

            Assert.Equal(13, settings.PageSizes.Count);
            Assert.NotNull(store.Problem);

            // Saving these defaults would stop the old settings from ever being imported.
            store.Save(settings);
            Assert.False(File.Exists(jsonPath));

            Assert.Equal("mine", Assert.Single(new UserSettingsStore(folder).Load().PageSizes).Name);
        }

        [Fact]
        public void AFirstRunUsesDefaultsAndSaysNothing()
        {
            var store = new UserSettingsStore(folder);

            var settings = store.Load();

            Assert.Null(store.Problem);
            Assert.Equal(13, settings.PageSizes.Count);
            Assert.Equal(0.25m, settings.ColorThreshold);
            Assert.Equal(new Size(640, 480), settings.WindowSize);
            Assert.True(settings.PerformColorAnalysis);
            Assert.True(settings.CheckForProgramUpdates);
            Assert.True(settings.CheckForDuplicateFiles);
            Assert.True(settings.CheckImagePixels);
            Assert.True(settings.ShowWarnings);
        }

        [Theory]
        [InlineData("{}", 13)]
        [InlineData("{\"PageSizes\":null}", 13)]
        [InlineData("{\"PageSizes\":[]}", 0)]
        public void MissingPageSizesGetTheStandardOnes(string json, int expected)
        {
            File.WriteAllText(jsonPath, json);

            Assert.Equal(expected, new UserSettingsStore(folder).Load().PageSizes.Count);
        }

        [Fact]
        public void WarningsStayOff()
        {
            var store = new UserSettingsStore(folder);
            var settings = store.Load();
            settings.ShowWarnings = false;
            store.Save(settings);

            Assert.False(new UserSettingsStore(folder).Load().ShowWarnings);
        }

        [Fact]
        public void SettingsFromANewerVersionAreKept()
        {
            File.WriteAllText(jsonPath, "{\"AddedLater\":\"kept\"}");
            var store = new UserSettingsStore(folder);
            store.Save(store.Load());

            Assert.Contains("\"AddedLater\": \"kept\"", File.ReadAllText(jsonPath));
        }
    }
}
