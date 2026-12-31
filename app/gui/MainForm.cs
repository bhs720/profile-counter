using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TIFPDFCounter
{
    public partial class MainForm : Form
    {
        public MainForm()
        {
            InitializeComponent();
            lblUpdate.Text = "";
            AcceptedFiles = new List<TPCFile>();
            lblDamaged.BackColor = WarningColor;
            statusStrip1.ShowItemToolTips = true;
            Grid_FilePages_Initialize();
        }

        private static readonly Color WarningColor = Color.FromArgb(255, 213, 128);
        private static readonly Color WarningSelectedColor = Color.FromArgb(184, 92, 0);

        List<TPCFile> AcceptedFiles { get; set; }
        private readonly HashSet<TPCFile> notCompared = new HashSet<TPCFile>();

        /// <summary>A file with damaged pages, and the grid row showing its filename.</summary>
        private sealed class DamagedFile
        {
            public readonly int Row;
            public readonly List<int> Pages;
            public readonly string Messages;

            public DamagedFile(int row, List<int> pages, string messages)
            {
                Row = row;
                Pages = pages;
                Messages = messages;
            }
        }

        // Top to bottom. The columns are not sortable, so a row's position never changes
        // once populated.
        private readonly List<DamagedFile> warnings = new List<DamagedFile>();
        private readonly Dictionary<int, TPCFilePage> damagedPageRows = new Dictionary<int, TPCFilePage>();
        private readonly List<int> damagedPageOrder = new List<int>();
        private bool damagedPageVisited;

        protected override void OnDragEnter(DragEventArgs drgevent)
        {
            if (drgevent.Data.GetDataPresent(DataFormats.FileDrop))
                drgevent.Effect = DragDropEffects.Copy;
            base.OnDragEnter(drgevent);
        }

        protected override void OnDragDrop(DragEventArgs drgevent)
        {
            var dropData = drgevent.Data.GetData(DataFormats.FileDrop) as string[];
            if (dropData == null || dropData.Length < 1)
                return;

            int skipped;
            dropFiles = DropFilter.NewFiles(DiscoverFiles(dropData), AcceptedFiles.Select(x => x.Filename), out skipped);
            if (skipped > 0)
            {
                MessageBox.Show(skipped + " files will be skipped because they are already in the list.", "Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }

            timer1.Enabled = true;
            timer1.Start();
        }

        private static string DescribeProblems(IReadOnlyList<FileDiscovery.Problem> problems)
        {
            const int maxShown = 8;

            string text = "These could not be opened, so any files in them will not be counted:\n\n" +
                string.Join("\n\n", problems.Take(maxShown).Select(p => p.Path + "\n" + p.Message));
            if (problems.Count > maxShown)
                text += "\n\n(" + (problems.Count - maxShown) + " more)";

            return text + "\n\nChoose Ignore to count everything else, Retry to look again, or Abort to count nothing.";
        }

        private List<string> DiscoverFiles(string[] dropItems)
        {
            var discovery = FileDiscovery.Discover(dropItems);
            while (discovery.Problems.Count > 0)
            {
                var answer = MessageBox.Show(this, DescribeProblems(discovery.Problems), "Some files are missing",
                    MessageBoxButtons.AbortRetryIgnore, MessageBoxIcon.Warning);
                if (answer == DialogResult.Abort)
                    return new List<string>();
                if (answer != DialogResult.Retry)
                    break;

                discovery = FileDiscovery.Discover(dropItems);
            }

            var discoveredFiles = discovery.Files.ToList();
            discoveredFiles.Sort(new NaturalStringComparer());

            return discoveredFiles;
        }

        List<string> dropFiles;
        void Timer1Tick(object sender, EventArgs e)
        {
            timer1.Stop();
            timer1.Enabled = false;

            if (dropFiles == null || dropFiles.Count == 0)
                return;

            IReadOnlyList<TPCFile> processedFiles;
            using (var processWindow = new ProcessWindow(dropFiles))
            {
                AllowDrop = false;
                processWindow.ShowDialog(this);
                processedFiles = processWindow.Results;
                AllowDrop = true;
            }

            // add this batch to LoadedFiles
            AcceptedFiles.AddRange(processedFiles);

            if (Settings.Current.CheckForDuplicateFiles)
            {
                List<TPCFile> unreadable;
                var matchingFiles = DuplicateFiles.Find(AcceptedFiles, out unreadable);
                ReportNotCompared(unreadable);

                if (matchingFiles.Count > 0)
                {
                    using (var reportWindow = new MatchingFilesReportWindow(matchingFiles))
                    {
                        reportWindow.ShowDialog(this);
                    }
                }
            }

            Grid_FilePages_Populate(AcceptedFiles);
            DoPageSizeCount();
        }

        /// <summary>Mentions each file once, rather than again after every drop.</summary>
        private void ReportNotCompared(List<TPCFile> unreadable)
        {
            const int maxShown = 8;

            var files = unreadable.Where(f => notCompared.Add(f)).ToList();
            if (files.Count == 0)
                return;

            string text = "These files were counted, but could not be checked for duplicates. They may have been moved or deleted, or their drive may be disconnected.\n\n" +
                string.Join("\n", files.Take(maxShown).Select(f => f.Filename));
            if (files.Count > maxShown)
                text += "\n(" + (files.Count - maxShown) + " more)";

            MessageBox.Show(this, text, "Duplicate files", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void Grid_FilePages_Populate(List<TPCFile> files)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                System.Diagnostics.Debug.Print($"{DateTime.Now} Initializing DataTable");
                DataTable dt = Grid_FilePages_GetNewDataTable();
                ClearWarnings();

                System.Diagnostics.Debug.Print($"{DateTime.Now} Generating rows");
                foreach (var page in files
                    .OrderBy(f => f.Filename, new NaturalStringComparer())
                    .SelectMany(f => f.Pages))
                {
                    string filename = "";
                    if (page.PageNumber == 1)
                    {
                        filename = Path.GetFileName(page.ParentFile.Filename);

                        var damagedPages = page.ParentFile.Pages.Where(p => p.Damaged).Select(p => p.PageNumber).ToList();
                        if (damagedPages.Count > 0)
                            warnings.Add(new DamagedFile(dt.Rows.Count, damagedPages, page.ParentFile.Messages));
                    }
                    string pageNumber = page.PageNumber.ToString();
                    if (page.Damaged)
                    {
                        damagedPageRows.Add(dt.Rows.Count, page);
                        damagedPageOrder.Add(dt.Rows.Count);
                    }
                    string pageColor = page.ColorMode.ToString();
                    string pageSize = string.Format("{0:F2} \u00d7 {1:F2}", page.Width, page.Height);
                    dt.Rows.Add(filename, pageNumber, pageColor, pageSize, page);
                }

                System.Diagnostics.Debug.Print($"{DateTime.Now} Adding rows to grid");
                dgvFilePages.DataSource = dt;
                System.Diagnostics.Debug.Print($"{DateTime.Now} Finished adding rows to grid");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"An unexpected error occurred while attempting to display results.\r\n\r\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void ClearWarnings()
        {
            warnings.Clear();
            damagedPageRows.Clear();
            damagedPageOrder.Clear();
            damagedPageVisited = false;
        }

        private DamagedFile WarningAtFilenameCell(int columnIndex, int rowIndex)
        {
            return columnIndex >= 0 && dgvFilePages.Columns[columnIndex].Name == "Filename"
                ? warnings.Find(w => w.Row == rowIndex)
                : null;
        }

        private void dgvFilePages_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (!Settings.Current.ShowWarnings)
                return;

            // The color marks the page, and the filename is about the whole file.
            if (damagedPageRows.ContainsKey(e.RowIndex) && dgvFilePages.Columns[e.ColumnIndex].Name != "Filename")
            {
                e.CellStyle.BackColor = WarningColor;
                e.CellStyle.ForeColor = Color.Black;
                e.CellStyle.SelectionBackColor = WarningSelectedColor;
                e.CellStyle.SelectionForeColor = Color.White;

                // Added here rather than to the data, so that the setting can change
                // without filling the grid again, which would lose the selection.
                if (dgvFilePages.Columns[e.ColumnIndex].Name == "Page")
                {
                    e.Value += " \u26a0";
                    e.FormattingApplied = true;
                }
            }
        }

        private void dgvFilePages_CellToolTipTextNeeded(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
        {
            if (!Settings.Current.ShowWarnings)
                return;

            var warning = WarningAtFilenameCell(e.ColumnIndex, e.RowIndex);
            TPCFilePage damagedPage;
            if (warning != null)
            {
                // This replaces the tooltip that shows a filename too long for its
                // column, so include the filename.
                bool one = warning.Pages.Count == 1;
                e.ToolTipText = dgvFilePages[e.ColumnIndex, e.RowIndex].Value + "\r\n\r\n" +
                    Utility.DescribePages(warning.Pages) + (one ? " appears" : " appear") + " to be damaged, and may be blank or incomplete.\r\n" +
                    (one ? "It was" : "They were") + " still counted. Open the file and check." +
                    DescribeDetails(warning.Messages);
            }
            else if (damagedPageRows.TryGetValue(e.RowIndex, out damagedPage))
            {
                e.ToolTipText = "Page " + damagedPage.PageNumber + " appears to be damaged, and may be blank or incomplete.\r\n" +
                    "It was still counted. Open the file and check." +
                    DescribeDetails(damagedPage.Messages);
            }
        }

        private static string DescribeDetails(string messages)
        {
            return messages.Length > 0 ? "\r\n\r\nDetails:\r\n" + messages : "";
        }

        private void UpdateDamagedLabel()
        {
            lblDamaged.Text = "\u26a0 Warnings: " + damagedPageOrder.Count;
            lblDamaged.ToolTipText = damagedPageOrder.Count + (damagedPageOrder.Count == 1 ? " page has a warning, in " : " pages have warnings, in ") +
                warnings.Count + (warnings.Count == 1 ? " file" : " files") + ".\r\nClick to go to the next one.";
            lblDamaged.Visible = Settings.Current.ShowWarnings && damagedPageOrder.Count > 0;
        }

        /// <summary>
        /// Each click goes to the next damaged page below the current row, returning to the
        /// first after the last.
        /// </summary>
        private void lblDamaged_Click(object sender, EventArgs e)
        {
            if (damagedPageOrder.Count == 0)
                return;

            // The grid starts on its first row without anyone choosing it, so the first
            // click must not pass over that page if it is damaged.
            int currentRow = dgvFilePages.CurrentCell == null ? -1 : dgvFilePages.CurrentCell.RowIndex;
            if (currentRow == 0 && !damagedPageVisited)
                currentRow = -1;
            damagedPageVisited = true;

            int next = damagedPageOrder.FindIndex(row => row > currentRow);
            int pageRow = damagedPageOrder[next < 0 ? 0 : next];

            int fileRow = pageRow - damagedPageRows[pageRow].PageNumber + 1;
            dgvFilePages.CurrentCell = dgvFilePages.Rows[pageRow].Cells["Page"];

            // Keep the filename in view unless the page is too far below it.
            bool bothFit = pageRow - fileRow < dgvFilePages.DisplayedRowCount(false);
            dgvFilePages.FirstDisplayedScrollingRowIndex = bothFit ? fileRow : pageRow;
            dgvFilePages.Focus();
        }

        private void Grid_FilePages_Initialize()
        {
            dgvFilePages.DataSource = Grid_FilePages_GetNewDataTable();
            dgvFilePages.Columns["Filename"].ReadOnly = true;
            dgvFilePages.Columns["Page"].ReadOnly = true;
            dgvFilePages.Columns["Color"].ReadOnly = true;
            dgvFilePages.Columns["Size"].ReadOnly = true;
            dgvFilePages.Columns["Filename"].SortMode = DataGridViewColumnSortMode.NotSortable;
            dgvFilePages.Columns["Page"].SortMode = DataGridViewColumnSortMode.NotSortable;
            dgvFilePages.Columns["Color"].SortMode = DataGridViewColumnSortMode.NotSortable;
            dgvFilePages.Columns["Size"].SortMode = DataGridViewColumnSortMode.NotSortable;
            dgvFilePages.Columns["Page"].FillWeight = 25F;
            dgvFilePages.Columns["Color"].FillWeight = 25F;
            dgvFilePages.Columns["Size"].FillWeight = 50F;
            dgvFilePages.Columns["Object"].Visible = false;
        }

        private static DataTable Grid_FilePages_GetNewDataTable()
        {
            var dt = new DataTable();
            dt.Columns.Add("Filename", typeof(string));
            dt.Columns.Add("Page", typeof(string));
            dt.Columns.Add("Color", typeof(string));
            dt.Columns.Add("Size", typeof(string));
            dt.Columns.Add("Object", typeof(TPCFilePage));
            return dt;
        }

        private void Grid_FilePages_SelectAllRowsOfType(List<TPCFilePage> tagsToSelect)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                dgvFilePages.SelectionChanged -= dgvFilePages_SelectionChanged;
                dgvFilePages.SuspendLayout();
                foreach (DataGridViewRow row in dgvFilePages.Rows)
                {
                    row.Selected = row.Cells["Object"].Value is TPCFilePage fp && tagsToSelect.Contains(fp);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"An unexpected error occurred while attempting to update the display.\r\n\r\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                dgvFilePages.ResumeLayout();
                dgvFilePages.SelectionChanged += dgvFilePages_SelectionChanged;
                dgvFilePages_SelectionChanged(dgvFilePages, EventArgs.Empty);
                Cursor = Cursors.Default;
            }
        }

        void DoPageSizeCount()
        {
            dgvCounters.Rows.Clear();

            var activePageSizes = Settings.Current.PageSizes.Where(p => p.Active == true).Select(ps => new PageSizeCounter(ps)).ToList();

            // Add a catch-all "Uknown" page size
            activePageSizes.Add(new PageSizeCounter(null));

            var pagesToCompare = new Queue<TPCFilePage>(AcceptedFiles.SelectMany(af => af.Pages));

            while (pagesToCompare.Count > 0)
            {
                var page = pagesToCompare.Dequeue();
                var match = activePageSizes.First(aps => aps.IsMatch(page));
            }

            foreach (var aps in activePageSizes)
            {
                if (aps.BlackPages.Count > 0)
                {
                    int rowIndex = dgvCounters.Rows.Add(aps.Name, "BW", aps.BlackPages.Count);
                    dgvCounters.Rows[rowIndex].Tag = aps.BlackPages;
                }
                if (aps.ColorPages.Count > 0)
                {
                    int rowIndex = dgvCounters.Rows.Add(aps.Name, "Color", aps.ColorPages.Count);
                    dgvCounters.Rows[rowIndex].Tag = aps.ColorPages;
                }
                if (aps.UnknownPages.Count > 0)
                {
                    int rowIndex = dgvCounters.Rows.Add(aps.Name, "Unknown", aps.UnknownPages.Count);
                    dgvCounters.Rows[rowIndex].Tag = aps.UnknownPages;
                }
            }

            lblTotalFiles.Text = "Total Files: " + AcceptedFiles.Count.ToString();
            lblTotalBookmarks.Text = "Total Bookmarks: " + AcceptedFiles.Sum(af => af.BookmarkCount).ToString();
            lblTotalPages.Text = "Total Pages: " + AcceptedFiles.Sum(af => af.PageCount).ToString();
            UpdateDamagedLabel();
        }

        void MainFormFormClosing(object sender, FormClosingEventArgs e)
        {
            Settings.Current.WindowState = (SavedWindowState)WindowState;
            if (WindowState == FormWindowState.Normal)
            {
                Settings.Current.WindowSize = Size;
                Settings.Current.WindowLocation = Location;
            }
            Settings.Save();
        }

        async void MainFormLoad(object sender, EventArgs e)
        {
            Settings.Load();
            Size = Settings.Current.WindowSize;
            Location = Settings.Current.WindowLocation;

            // Before maximizing, so that restoring the window later is safe too.
            Bounds = WindowPlacement.EnsureReachable(Bounds, Screen.AllScreens
                .OrderByDescending(s => s.Primary)
                .Select(s => s.WorkingArea)
                .ToList());

            WindowState = (FormWindowState)Settings.Current.WindowState;
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;

            if (Settings.Current.CheckForProgramUpdates)
                await CheckForProgramUpdates();
        }

        async Task CheckForProgramUpdates()
        {
            try
            {
                string json = "";
                using (var webClient = new WebClient())
                {
                    webClient.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
                    ServicePointManager.SecurityProtocol = SecurityProtocolType.Ssl3 | SecurityProtocolType.Tls | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls12;
                    json = await webClient.DownloadStringTaskAsync(Settings.Current.AppUpdateJsonUrl);
                }
                dynamic obj = JsonConvert.DeserializeObject<dynamic>(json);
                string latestVersion = obj.version;
                string downloadLink = obj.link;

                if (CompareVersions(latestVersion, Application.ProductVersion))
                {
                    Debug.Print("Post update: " + (string)obj.link);
                    lblUpdate.Text = "Update available";
                    lblUpdate.IsLink = true;
                    lblUpdate.Click += delegate
                    {
                        WebLink.Open(this, downloadLink);
                    };
                }
                else
                {
                    Debug.Print("No update available");
                }
            }
            catch (Exception ex)
            {
                // swallow the exception
                Debug.Print("Update check failed: " + ex.Message);
            }
        }

        /// <summary>
        /// return true if latestVersion is greater than currentVersion
        /// </summary>
        /// <param name="latestVersion"></param>
        /// <param name="currentVersion"></param>
        /// <returns></returns>
        bool CompareVersions(string latestVersion, string currentVersion)
        {
            Debug.Print("LatestVersion=" + latestVersion + " CurrentVersion=" + currentVersion);
            var cvSplit = currentVersion.Split('.');
            var lvSplit = latestVersion.Split('.');
            for (int i = 0; i < 4; i++)
            {
                int cv = i > cvSplit.Length - 1 ? 0 : Convert.ToInt32(cvSplit[i]);
                int lv = i > lvSplit.Length - 1 ? 0 : Convert.ToInt32(lvSplit[i]);

                if (lv == cv)
                    continue;

                return lv > cv;
            }

            return false;
        }

        void BtnManageClick(object sender, EventArgs e)
        {
            using (var psm = new PageSizeManager(Settings.Current.PageSizes))
            {
                psm.ShowDialog(this);
                if (psm.DialogResult == DialogResult.OK)
                {
                    Settings.Current.PageSizes = psm.PageSizes;
                }
            }
            DoPageSizeCount();
        }

        void BtnClearListClick(object sender, EventArgs e)
        {
            lblTotalPages.Text = "Total Pages: 0";
            lblTotalBookmarks.Text = "Total Bookmarks: 0";
            lblTotalFiles.Text = "Total Files: 0";
            lblSelected.Text = "Selected: 0";
            ClearWarnings();
            UpdateDamagedLabel();
            Grid_FilePages_Initialize();
            dgvCounters.Rows.Clear();
            AcceptedFiles.Clear();
            notCompared.Clear();
        }

        void HighlightPagesToolStripMenuItemClick(object sender, EventArgs e)
        {
            var tagsToSelect = dgvCounters
                .SelectedRows
                .Cast<DataGridViewRow>()
                .SelectMany(dgvr => dgvr.Tag as List<TPCFilePage>)
                .ToList();

            Grid_FilePages_SelectAllRowsOfType(tagsToSelect);
        }

        void DgvCountersMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                int rowIndex = dgvCounters.HitTest(e.X, e.Y).RowIndex;
                if (rowIndex >= 0)
                {
                    if (!dgvCounters.Rows[rowIndex].Selected)
                    {
                        dgvCounters.ClearSelection();
                        dgvCounters.Rows[rowIndex].Selected = true;
                    }
                    ctxPages.Show(dgvCounters.PointToScreen(e.Location));
                }
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.F1:
                    return true;
                default:
                    return base.ProcessCmdKey(ref msg, keyData);
            }
        }

        private void dgvFilePages_SelectionChanged(object sender, EventArgs e)
        {
            lblSelected.Text = "Selected: " + dgvFilePages.SelectedRows.Count;
        }

        private TPCFile FileAtRow(int rowIndex)
        {
            var page = dgvFilePages.Rows[rowIndex].Cells["Object"].Value as TPCFilePage;
            return page?.ParentFile;
        }

        private void dgvFilePages_CellMouseDoubleClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || e.RowIndex < 0)
                return;

            var file = FileAtRow(e.RowIndex);
            if (file != null)
            {
                // Posted, because the grid holds the mouse until this event returns.
                BeginInvoke(new Action(() => FileLauncher.Open(this, file.Filename)));
            }
        }

        private void dgvFilePages_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                int rowIndex = dgvFilePages.HitTest(e.X, e.Y).RowIndex;
                if (rowIndex >= 0)
                {
                    if (!dgvFilePages.Rows[rowIndex].Selected)
                    {
                        dgvFilePages.ClearSelection();
                        dgvFilePages.Rows[rowIndex].Selected = true;
                    }

                    // The commands act on the clicked row's file, however many rows are selected.
                    ctxFile.Tag = FileAtRow(rowIndex);
                    ctxFile.Show(dgvFilePages.PointToScreen(e.Location));
                }
            }
        }

        private void openFileToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (ctxFile.Tag is TPCFile file)
                FileLauncher.Open(this, file.Filename);
        }

        private void showInExplorerToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (ctxFile.Tag is TPCFile file)
                FileLauncher.ShowInExplorer(this, file.Filename);
        }

        private void btnSettings_Click(object sender, EventArgs e)
        {
            using (var settingsWindow = new SettingsWindow())
            {
                if (settingsWindow.ShowDialog(this) == DialogResult.OK)
                {
                    UpdateDamagedLabel();
                    dgvFilePages.Invalidate();
                }
            }
        }

        [SuppressUnmanagedCodeSecurity]
        internal static class SafeNativeMethods
        {
            [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
            public static extern int StrCmpLogicalW(string psz1, string psz2);
        }

        public sealed class NaturalStringComparer : IComparer<string>
        {
            public int Compare(string a, string b)
            {
                return SafeNativeMethods.StrCmpLogicalW(a, b);
            }
        }

        public sealed class NaturalFileInfoNameComparer : IComparer<FileInfo>
        {
            public int Compare(FileInfo a, FileInfo b)
            {
                return SafeNativeMethods.StrCmpLogicalW(a.Name, b.Name);
            }
        }
    }
}
