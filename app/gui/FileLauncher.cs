using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace TIFPDFCounter
{
    static class FileLauncher
    {
        const int ErrorCancelled = 1223;    // ERROR_CANCELLED

        /// <summary>
        /// Opens a file in the user's default program for it, or says plainly that it could not be opened.
        /// </summary>
        public static void Open(IWin32Window owner, string filename)
        {
            Start(owner, filename, filename, "");
        }

        /// <summary>
        /// Opens the file's folder in Explorer with the file selected.
        /// </summary>
        public static void ShowInExplorer(IWin32Window owner, string filename)
        {
            Start(owner, filename, "explorer.exe", "/select,\"" + filename + "\"");
        }

        private static void Start(IWin32Window owner, string filename, string program, string arguments)
        {
            // Explorer reports nothing when the file is missing; it just opens another folder.
            if (!File.Exists(LongPath.ForOpening(filename)))
            {
                ShowError(owner, "This file can't be found. It may have been moved, renamed or deleted, or its drive may be disconnected.\n\n" + filename);
                return;
            }

            try
            {
                using (var proc = new Process())
                {
                    // ErrorDialog stays off: Start() throws even after Windows has shown its own message.
                    proc.StartInfo.FileName = program;
                    proc.StartInfo.Arguments = arguments;
                    proc.Start();
                }
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
            {
                // The user declined a Windows prompt, so there is nothing to report.
            }
            catch (Exception ex)
            {
                ShowError(owner, "Windows couldn't complete this action.\n\n" + filename + "\n\n" + ex.Message);
            }
        }

        private static void ShowError(IWin32Window owner, string message)
        {
            MessageBox.Show(owner, message, "Problem", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
