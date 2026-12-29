using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace TIFPDFCounter
{
    /// <summary>
    /// Reads and writes one JSON settings file without ever losing the user's copy.
    /// <para>
    /// The app saves on every close, so falling back to defaults after a failed read would
    /// overwrite the file that failed. A file that cannot be read is therefore copied aside
    /// first, and if even that fails, <see cref="Save"/> leaves it alone.
    /// </para>
    /// <para>
    /// Settings that <typeparamref name="T"/> does not know, such as those of a later
    /// version, are accepted. They are also written back if it has a
    /// <see cref="JsonExtensionDataAttribute"/> member.
    /// </para>
    /// </summary>
    public sealed class SettingsFile<T> where T : class
    {
        // The parse options keep the settings we do not know exactly as they were written.
        private static readonly JsonSerializerSettings Format = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            // A null would otherwise reject the whole file for any setting that cannot hold one.
            NullValueHandling = NullValueHandling.Ignore,
            DateParseHandling = DateParseHandling.None,
            FloatParseHandling = FloatParseHandling.Decimal,
            Converters = { new StringEnumConverter() }
        };

        private readonly string path;

        public SettingsFile(string path)
        {
            if (path == null) throw new ArgumentNullException("path");
            this.path = path;
        }

        /// <summary>
        /// The last <see cref="Load"/> found a file but could not read it. False when there
        /// was no file at all, which is simply a first run.
        /// </summary>
        public bool Unreadable { get; private set; }

        /// <summary>Where the unreadable file was copied, or null if it could not be.</summary>
        public string BackupPath { get; private set; }

        /// <returns>The settings, or null when the caller should use its defaults.</returns>
        public T Load()
        {
            Unreadable = false;
            BackupPath = null;

            try
            {
                string json;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var reader = new StreamReader(stream))
                    json = reader.ReadToEnd();

                var settings = JsonConvert.DeserializeObject<T>(json, Format);
                if (settings == null)
                    throw new InvalidDataException("The file contains no settings.");

                return settings;
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.Print("Settings could not be read: " + ex);
                Unreadable = true;
                BackupPath = TryBackUp();
                return null;
            }
        }

        /// <summary>
        /// Does nothing if the last <see cref="Load"/> could neither read nor back up the
        /// existing file, because that file is then the user's only copy.
        /// </summary>
        public void Save(T settings)
        {
            if (Unreadable && BackupPath == null)
                return;

            try
            {
                // Before the file is opened, so that a failure cannot leave it half written.
                string json = JsonConvert.SerializeObject(settings, Format);
                File.WriteAllText(path, json);
            }
            catch { }
        }

        private string TryBackUp()
        {
            try
            {
                // An earlier backup may be the one worth recovering, so never replace it.
                string backup = path + ".bad";
                for (int i = 2; File.Exists(backup); i++)
                    backup = path + ".bad" + i;

                File.Copy(path, backup);
                return backup;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.Print("Settings could not be backed up: " + ex);
                return null;
            }
        }
    }
}
