using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace TIFPDFCounter
{
    public partial class MatchingFilesReportWindow : Form
    {
        IEnumerable<IGrouping<string, TPCFile>> matchingFiles;
        TreeNode pressedNode;

        public MatchingFilesReportWindow()
        {
            InitializeComponent();
        }

        public MatchingFilesReportWindow(IEnumerable<IGrouping<string,TPCFile>> matchingFiles)
        {
            InitializeComponent();
            this.matchingFiles = matchingFiles;
        }

        private void MatchingFilesReportWindow_Load(object sender, EventArgs e)
        {
            foreach (var hash in matchingFiles)
            {
                var root = treeView1.Nodes.Add(hash.Key);
                foreach (var file in hash)
                {
                    var child = new TreeNode(file.Filename);
                    child.Tag = file;
                    root.Nodes.Add(child);
                }
            }
        }

        private void btnOpenFolder_Click(object sender, EventArgs e)
        {
            var node = treeView1.SelectedNode;
            if (node != null)
            {
                var file = node.Tag as TPCFile;
                if (file != null)
                {
                    using (var proc = new System.Diagnostics.Process())
                    {
                        proc.StartInfo.FileName = "explorer.exe";
                        proc.StartInfo.Arguments = "/select,\"" + file.Filename + "\"";
                        proc.StartInfo.ErrorDialog = true;
                        proc.Start();
                    }
                }
            }
        }

        private void treeView1_AfterSelect(object sender, TreeViewEventArgs e)
        {
            bool fileSelected = e.Node != null && e.Node.Tag is TPCFile;
            btnOpenFolder.Enabled = fileSelected;
            btnOpenFile.Enabled = fileSelected;
        }

        private void treeView1_MouseDown(object sender, MouseEventArgs e)
        {
            pressedNode = treeView1.GetNodeAt(e.Location);
        }

        private void treeView1_NodeMouseDoubleClick(object sender, TreeNodeMouseClickEventArgs e)
        {
            // Not e.Node: that is whatever is under the cursor at mouse-up. Double-clicking a
            // hash expands or collapses it at mouse-down, which can scroll a file under the
            // cursor before then, and that file would be opened.
            OpenFile(pressedNode);
        }

        private void btnOpenFile_Click(object sender, EventArgs e)
        {
            OpenFile(treeView1.SelectedNode);
        }

        private static void OpenFile(TreeNode node)
        {
            if (node != null)
            {
                var file = node.Tag as TPCFile;
                if (file != null)
                {
                    using (var proc = new System.Diagnostics.Process())
                    {
                        proc.StartInfo.FileName = file.Filename;
                        proc.StartInfo.ErrorDialog = true;
                        proc.Start();
                    }
                }
            }
        }
    }
}
