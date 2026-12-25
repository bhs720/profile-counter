using System;
using System.IO;
using System.Xml.Serialization;

namespace TIFPDFCounter
{
    /// <summary>
    /// Reads and writes one XML settings file without ever losing the user's copy.
    /// <para>
    /// The app saves on every close, so falling back to defaults after a failed read would
    /// overwrite the file that failed. A file that cannot be read is therefore copied aside
    /// first, and if even that fails, <see cref="Save"/> leaves it alone.
    /// </para>
    /// </summary>
    public sealed class SettingsFile<T> where T : class
    {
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
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    var xml = new XmlSerializer(typeof(T));
                    xml.UnknownAttribute += (sender, args) =>
                    {
                        throw new InvalidDataException("Unknown attribute: " + args.Attr.Name);
                    };
                    xml.UnknownElement += (sender, args) =>
                    {
                        throw new InvalidDataException("Unknown element: " + args.Element.Name);
                    };

                    var settings = xml.Deserialize(stream) as T;
                    if (settings == null)
                        throw new InvalidDataException("The file contains no settings.");

                    return settings;
                }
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
                using (var stream = new FileStream(path, FileMode.Create))
                {
                    var xml = new XmlSerializer(typeof(T));
                    xml.Serialize(stream, settings);
                }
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
