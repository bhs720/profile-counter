using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Forms;

namespace TIFPDFCounter
{
    static class WebLink
    {
        const int ErrorCancelled = 1223;    // ERROR_CANCELLED

        /// <summary>
        /// Opens a link in the user's browser, or says plainly that it could not be opened.
        /// </summary>
        public static void Open(IWin32Window owner, string url)
        {
            try
            {
                using (var proc = new Process())
                {
                    // ErrorDialog stays off: Start() throws even after Windows has shown its own message.
                    proc.StartInfo.FileName = url;
                    proc.Start();
                }
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
            {
                // The user closed a Windows prompt, such as the one to choose a browser.
            }
            catch (Exception ex)
            {
                MessageBox.Show(owner, "This link couldn't be opened.\n\n" + url + "\n\n" + ex.Message, "Problem", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
