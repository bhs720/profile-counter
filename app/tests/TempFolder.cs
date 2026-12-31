using System;
using System.Diagnostics;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using Xunit;

namespace TIFPDFCounter.Tests
{
    /// <summary>A real folder, deleted afterwards along with any links and blocked folders in it.</summary>
    internal sealed class TempFolder : IDisposable
    {
        public readonly string Path;
        private string blocked;

        public TempFolder()
        {
            // The long form, because the temp path may be spelled with an 8.3 user name.
            Path = System.IO.Path.GetFullPath(System.IO.Path.Combine(
                System.IO.Path.GetTempPath(), "pfc-" + Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(Path);
        }

        public string Combine(string relative)
        {
            return System.IO.Path.Combine(Path, relative);
        }

        /// <summary>Works at any length, without relying on the code under test.</summary>
        public string AddFile(string relative, string contents = "x")
        {
            string path = Combine(relative);
            Directory.CreateDirectory(@"\\?\" + System.IO.Path.GetDirectoryName(path));
            File.WriteAllText(@"\\?\" + path, contents);
            return path;
        }

        public string AddFolder(string relative)
        {
            return Directory.CreateDirectory(Combine(relative)).FullName;
        }

        public string AddJunction(string relative, string target)
        {
            string link = Combine(relative);
            var start = new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + target + "\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            };
            using (var process = Process.Start(start))
            {
                process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                Assert.Equal(0, process.ExitCode);
            }
            return link;
        }

        /// <summary>Stops the current user from listing a folder.</summary>
        public void Block(string folder)
        {
            blocked = folder;
            SetBlocked(true);
        }

        private void SetBlocked(bool block)
        {
            var rule = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User,
                FileSystemRights.ListDirectory, AccessControlType.Deny);
            var security = Directory.GetAccessControl(blocked, AccessControlSections.Access);
            if (block)
                security.AddAccessRule(rule);
            else
                security.RemoveAccessRule(rule);
            Directory.SetAccessControl(blocked, security);
        }

        public void Dispose()
        {
            if (blocked != null)
                SetBlocked(false);
            Delete(@"\\?\" + Path);
        }

        private static void Delete(string folder)
        {
            foreach (var child in new DirectoryInfo(folder).GetDirectories())
            {
                // A link is removed without touching what it points to.
                if ((child.Attributes & FileAttributes.ReparsePoint) != 0)
                    Directory.Delete(folder + @"\" + child.Name);
                else
                    Delete(folder + @"\" + child.Name);
            }
            Directory.Delete(folder, true);
        }
    }
}
