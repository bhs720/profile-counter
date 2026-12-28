using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace TIFPDFCounter
{
    public static class Settings
    {
        readonly static string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ProFile Counter");
        readonly static UserSettingsStore store = new UserSettingsStore(appData);

        public static UserSettings Current { get; private set; }

        static Settings()
        {
            Directory.CreateDirectory(appData);
        }

        public static void Load()
        {
            Current = store.Load();

            if (store.Problem != null)
                MessageBox.Show(store.Problem, "Settings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        public static void Save()
        {
            store.Save(Current);
        }

        public static UserSettings DefaultUserSettings
        {
            get { return UserSettings.Default; }
        }

        public static List<PageSize> DefaultPageSizes
        {
            get { return UserSettings.DefaultPageSizes; }
        }
    }
}
