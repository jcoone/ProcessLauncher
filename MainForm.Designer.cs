using System.Windows.Forms;
using System.Drawing;

namespace ProcessLauncher
{
    partial class MainForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && components != null) components.Dispose();
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();

            // ── Declare ───────────────────────────────────────────────────
            var mainSplit      = new SplitContainer();
            var leftSplit      = new SplitContainer();
            var cmdGroupBox    = new GroupBox();
            var runGroupBox    = new GroupBox();
            var outputGroupBox = new GroupBox();
            var cmdToolbar     = new Panel();
            var runToolbar     = new Panel();
            var outToolbar     = new Panel();

            lvCommands        = new ListView();
            lvRunning         = new ListView();
            rtbOutput         = new RichTextBox();
            btnLaunch         = new Button();
            btnRunAll         = new Button();
            btnReload         = new Button();
            btnOpenConfig     = new Button();
            btnSaveConfig     = new Button();
            btnKill           = new Button();
            btnClearOutput    = new Button();
            btnOpenLog        = new Button();
            btnSendLog        = new Button();
            chkWaitForExit    = new CheckBox();
            lblSequenceStatus = new Label();
            lblEmailStatus    = new Label();

            // ── Form ──────────────────────────────────────────────────────
            Text          = "Process Launcher";
            Size          = new Size(1200, 800);
            MinimumSize   = new Size(900, 600);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor     = Color.FromArgb(30, 30, 30);
            Font          = new Font("Segoe UI", 9f);

            // ── Outer split ───────────────────────────────────────────────
            mainSplit.Dock             = DockStyle.Fill;
            mainSplit.Orientation      = Orientation.Horizontal;
            mainSplit.SplitterDistance = 370;
            mainSplit.BackColor        = Color.FromArgb(60, 60, 60);

            // ── Inner split ───────────────────────────────────────────────
            leftSplit.Dock             = DockStyle.Fill;
            leftSplit.Orientation      = Orientation.Vertical;
            leftSplit.SplitterDistance = 640;
            leftSplit.BackColor        = Color.FromArgb(60, 60, 60);

            // ══ Commands group ════════════════════════════════════════════
            cmdGroupBox.Text      = "Commands  (drag rows to reorder)";
            cmdGroupBox.Dock      = DockStyle.Fill;
            cmdGroupBox.ForeColor = Color.White;
            cmdGroupBox.BackColor = Color.FromArgb(40, 40, 40);
            cmdGroupBox.Padding   = new Padding(6);

            lvCommands.Dock          = DockStyle.Fill;
            lvCommands.View          = View.Details;
            lvCommands.FullRowSelect = true;
            lvCommands.GridLines     = true;
            lvCommands.BackColor     = Color.FromArgb(28, 28, 28);
            lvCommands.ForeColor     = Color.White;
            lvCommands.BorderStyle   = BorderStyle.None;
            lvCommands.Columns.Add("Name",          180);
            lvCommands.Columns.Add("Command",        170);
            lvCommands.Columns.Add("Arguments",      150);
            lvCommands.Columns.Add("Has UI",          60);
            lvCommands.Columns.Add("Wait",            50);
            lvCommands.Columns.Add("Stop on fail",    90);
            lvCommands.Columns.Add("Delay",           50);
            lvCommands.MouseDoubleClick     += lvCommands_MouseDoubleClick;
            lvCommands.SelectedIndexChanged += lvCommands_SelectedIndexChanged;
            lvCommands.MouseDown            += lvCommands_MouseDown;
            lvCommands.MouseMove            += lvCommands_MouseMove;
            lvCommands.MouseUp              += lvCommands_MouseUp;

            StyleButton(btnLaunch,     "▶  Launch",      Color.FromArgb(0, 120, 60));
            StyleButton(btnRunAll,     "▶▶ Run All",     Color.FromArgb(0, 100, 100));
            StyleButton(btnReload,     "↻  Reload",      Color.FromArgb(50, 90, 150));
            StyleButton(btnOpenConfig, "✎  Edit Config", Color.FromArgb(80, 80, 80));
            StyleButton(btnSaveConfig, "💾  Save",        Color.FromArgb(60, 110, 40));

            chkWaitForExit.Text      = "Wait for exit";
            chkWaitForExit.ForeColor = Color.White;
            chkWaitForExit.BackColor = Color.FromArgb(40, 40, 40);
            chkWaitForExit.Dock      = DockStyle.Left;
            chkWaitForExit.Padding   = new Padding(8, 0, 0, 0);
            chkWaitForExit.Width     = 120;
            chkWaitForExit.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            chkWaitForExit.Cursor    = Cursors.Hand;
            chkWaitForExit.Font      = new Font("Segoe UI", 9f);

            lblSequenceStatus.Dock      = DockStyle.Fill;
            lblSequenceStatus.ForeColor = Color.Gold;
            lblSequenceStatus.BackColor = Color.FromArgb(40, 40, 40);
            lblSequenceStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            lblSequenceStatus.Font      = new Font("Segoe UI", 9f, System.Drawing.FontStyle.Italic);
            lblSequenceStatus.Padding   = new Padding(10, 0, 0, 0);
            lblSequenceStatus.Visible   = false;

            cmdToolbar.Dock      = DockStyle.Bottom;
            cmdToolbar.Height    = 38;
            cmdToolbar.BackColor = Color.FromArgb(40, 40, 40);
            cmdToolbar.Padding   = new Padding(4, 4, 4, 0);
            cmdToolbar.Controls.Add(lblSequenceStatus);
            cmdToolbar.Controls.Add(chkWaitForExit);
            cmdToolbar.Controls.Add(btnSaveConfig);
            cmdToolbar.Controls.Add(btnOpenConfig);
            cmdToolbar.Controls.Add(btnReload);
            cmdToolbar.Controls.Add(btnRunAll);
            cmdToolbar.Controls.Add(btnLaunch);
            btnLaunch.Dock     = DockStyle.Left;
            btnRunAll.Dock     = DockStyle.Left;
            btnReload.Dock     = DockStyle.Left;
            btnOpenConfig.Dock = DockStyle.Left;
            btnSaveConfig.Dock = DockStyle.Left;

            cmdGroupBox.Controls.Add(lvCommands);
            cmdGroupBox.Controls.Add(cmdToolbar);

            // ══ Running processes group ═══════════════════════════════════
            runGroupBox.Text      = "Running Processes";
            runGroupBox.Dock      = DockStyle.Fill;
            runGroupBox.ForeColor = Color.White;
            runGroupBox.BackColor = Color.FromArgb(40, 40, 40);
            runGroupBox.Padding   = new Padding(6);

            lvRunning.Dock          = DockStyle.Fill;
            lvRunning.View          = View.Details;
            lvRunning.FullRowSelect = true;
            lvRunning.GridLines     = true;
            lvRunning.BackColor     = Color.FromArgb(28, 28, 28);
            lvRunning.ForeColor     = Color.White;
            lvRunning.BorderStyle   = BorderStyle.None;
            lvRunning.Columns.Add("Name",    160);
            lvRunning.Columns.Add("PID",      60);
            lvRunning.Columns.Add("Has UI",   60);
            lvRunning.Columns.Add("Waiting",  65);
            lvRunning.Columns.Add("Started",  80);

            StyleButton(btnKill, "✖  Kill", Color.FromArgb(160, 40, 40));
            btnKill.Enabled = false;

            runToolbar.Dock      = DockStyle.Bottom;
            runToolbar.Height    = 38;
            runToolbar.BackColor = Color.FromArgb(40, 40, 40);
            runToolbar.Padding   = new Padding(4, 4, 4, 0);
            runToolbar.Controls.Add(btnKill);
            btnKill.Dock = DockStyle.Left;

            runGroupBox.Controls.Add(lvRunning);
            runGroupBox.Controls.Add(runToolbar);

            leftSplit.Panel1.Controls.Add(cmdGroupBox);
            leftSplit.Panel2.Controls.Add(runGroupBox);

            // ══ Output group ══════════════════════════════════════════════
            outputGroupBox.Text      = "Output / Log";
            outputGroupBox.Dock      = DockStyle.Fill;
            outputGroupBox.ForeColor = Color.White;
            outputGroupBox.BackColor = Color.FromArgb(40, 40, 40);
            outputGroupBox.Padding   = new Padding(6);

            rtbOutput.Dock        = DockStyle.Fill;
            rtbOutput.BackColor   = Color.FromArgb(12, 12, 12);
            rtbOutput.ForeColor   = Color.LightGreen;
            rtbOutput.Font        = new Font("Cascadia Code", 9f, FontStyle.Regular);
            rtbOutput.ReadOnly    = true;
            rtbOutput.BorderStyle = BorderStyle.None;
            rtbOutput.WordWrap    = false;
            rtbOutput.ScrollBars  = RichTextBoxScrollBars.Both;

            StyleButton(btnClearOutput, "⌫  Clear",    Color.FromArgb(80, 80, 80));
            StyleButton(btnOpenLog,     "📄  Open Log", Color.FromArgb(50, 90, 150));
            StyleButton(btnSendLog,     "✉  Send Log", Color.FromArgb(80, 50, 120));
            btnSendLog.Enabled = false;

            // Email status label — sits in the middle of the output toolbar
            lblEmailStatus.Dock      = DockStyle.Fill;
            lblEmailStatus.ForeColor = Color.Gray;
            lblEmailStatus.BackColor = Color.FromArgb(40, 40, 40);
            lblEmailStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            lblEmailStatus.Font      = new Font("Segoe UI", 8.5f, System.Drawing.FontStyle.Italic);
            lblEmailStatus.Padding   = new Padding(10, 0, 0, 0);
            lblEmailStatus.Text      = "✉  Email not configured";

            outToolbar.Dock      = DockStyle.Bottom;
            outToolbar.Height    = 38;
            outToolbar.BackColor = Color.FromArgb(40, 40, 40);
            outToolbar.Padding   = new Padding(4, 4, 4, 0);
            // Add Fill label first, then Left-docked buttons
            outToolbar.Controls.Add(lblEmailStatus);
            outToolbar.Controls.Add(btnSendLog);
            outToolbar.Controls.Add(btnOpenLog);
            outToolbar.Controls.Add(btnClearOutput);
            btnClearOutput.Dock = DockStyle.Left;
            btnOpenLog.Dock     = DockStyle.Left;
            btnSendLog.Dock     = DockStyle.Left;

            outputGroupBox.Controls.Add(rtbOutput);
            outputGroupBox.Controls.Add(outToolbar);

            // ── Assemble ──────────────────────────────────────────────────
            mainSplit.Panel1.Controls.Add(leftSplit);
            mainSplit.Panel2.Controls.Add(outputGroupBox);
            Controls.Add(mainSplit);

            // ── Events ────────────────────────────────────────────────────
            btnLaunch.Click      += btnLaunch_Click;
            btnRunAll.Click      += btnRunAll_Click;
            btnKill.Click        += btnKill_Click;
            btnReload.Click      += btnReload_Click;
            btnOpenConfig.Click  += btnOpenConfig_Click;
            btnSaveConfig.Click  += btnSaveConfig_Click;
            btnClearOutput.Click += btnClearOutput_Click;
            btnOpenLog.Click     += btnOpenLog_Click;
            btnSendLog.Click     += btnSendLog_Click;
        }

        private static void StyleButton(Button btn, string text, Color backColor)
        {
            btn.Text      = text;
            btn.BackColor = backColor;
            btn.ForeColor = Color.White;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderColor = Color.FromArgb(80, 80, 80);
            btn.FlatAppearance.BorderSize  = 1;
            btn.Height = 30;
            btn.Width  = 120;
            btn.Margin = new Padding(0, 0, 4, 0);
            btn.Cursor = Cursors.Hand;
            btn.Font   = new Font("Segoe UI", 9f, System.Drawing.FontStyle.Bold);
        }

        // ── Fields ────────────────────────────────────────────────────────
        private ListView    lvCommands;
        private ListView    lvRunning;
        private RichTextBox rtbOutput;
        private Button      btnLaunch;
        private Button      btnRunAll;
        private Button      btnReload;
        private Button      btnOpenConfig;
        private Button      btnSaveConfig;
        private Button      btnKill;
        private Button      btnClearOutput;
        private Button      btnOpenLog;
        private Button      btnSendLog;
        private CheckBox    chkWaitForExit;
        private Label       lblSequenceStatus;
        private Label       lblEmailStatus;
    }
}
