using System;
using System.IO;
using System.Xml.Linq;
using System.Xml.Serialization;

namespace TIFPDFCounter
{
    /// <summary>
    /// Keeps the user's settings in UserSettings.json, importing them once from the
    /// UserSettings.xml of earlier versions.
    /// <para>
    /// The XML file must never be written, renamed or deleted. Versions 3.2.1 to 3.3 that find
    /// anything unfamiliar in it overwrite it with defaults, so leaving it alone is what makes
    /// going back to them safe.
    /// </para>
    /// </summary>
    public sealed class UserSettingsStore
    {
        private readonly string oldPath;
        private readonly SettingsFile<UserSettings> file;
        private bool importLater;

        public UserSettingsStore(string folder)
        {
            if (folder == null) throw new ArgumentNullException("folder");
            oldPath = Path.Combine(folder, "UserSettings.xml");
            file = new SettingsFile<UserSettings>(Path.Combine(folder, "UserSettings.json"));
        }

        /// <summary>What to tell the user about the last <see cref="Load"/>, or null if all went well.</summary>
        public string Problem { get; private set; }

        /// <returns>The settings, or the defaults. Never null.</returns>
        public UserSettings Load()
        {
            Problem = null;
            importLater = false;

            var settings = file.Load();
            if (file.Unreadable)
            {
                // Not a reason to import the old file: its settings may be long out of date.
                Problem = "Your settings could not be read, so the defaults are being used.\n\n";
                if (file.BackupPath != null)
                    Problem += "Your old settings were saved to:\n" + file.BackupPath;
                else
                    Problem += "The settings file has been left as it is. Changes you make to the settings now will be lost when you close the program.";
            }
            else if (settings == null)
            {
                settings = Import();
            }

            if (settings == null)
                return UserSettings.Default;

            if (settings.PageSizes == null)
                settings.PageSizes = UserSettings.DefaultPageSizes;
            return settings;
        }

        /// <summary>
        /// Does nothing if the old settings could not be opened, because a new file would
        /// stop the next start from importing them.
        /// </summary>
        public void Save(UserSettings settings)
        {
            if (!importLater)
                file.Save(settings);
        }

        private UserSettings Import()
        {
            byte[] contents;
            try
            {
                contents = File.ReadAllBytes(oldPath);
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.Print("Old settings could not be opened: " + ex);
                importLater = true;
                Problem = "Your settings from the previous version could not be opened, so the defaults are being used for now.\n\n" +
                    "Close the program and start it again to retry. Changes you make to the settings now will be lost when you close the program.";
                return null;
            }

            try
            {
                XDocument document;
                using (var stream = new MemoryStream(contents))
                    document = XDocument.Load(stream);

                // The name of the list up to 3.2.0.
                var pageStore = document.Root.Element("PageStore");
                if (pageStore != null)
                    pageStore.Name = "PageSizes";

                // Only versions already released write this file, so nothing in it should be
                // unfamiliar except the page sizes of 3.0 and 3.1, which had another format.
                // Ignoring those would leave the user without any, and with no message.
                var xml = new XmlSerializer(typeof(UserSettings));
                xml.UnknownElement += (sender, args) =>
                {
                    throw new InvalidDataException("Unknown element: " + args.Element.Name);
                };

                using (var reader = document.CreateReader())
                {
                    var settings = (UserSettings)xml.Deserialize(reader);
                    if (settings == null)
                        throw new InvalidDataException("The file contains no settings.");
                    return settings;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.Print("Old settings could not be read: " + ex);
                Problem = "Your settings from the previous version could not be read, so the defaults are being used.\n\n" +
                    "Your old settings are still in:\n" + oldPath;
                return null;
            }
        }
    }
}
