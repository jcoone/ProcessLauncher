using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ProcessLauncher
{
    public partial class MainForm : Form
    {
        private AppConfig  _appConfig = new();
        private List<CommandConfig> _commands => _appConfig.Commands;

        private readonly Dictionary<int, TrackedProcess> _runningProcesses = new();
        private readonly string _logPath;
        private readonly string _configPath;

        // ── Sequence state ─────────────────────────────────────────────────
        private CancellationTokenSource? _sequenceCts;
        private bool        _sequenceRunning      = false;
        private bool        _lastSequenceCompleted = false;
        private SequenceRun? _lastSequenceRun      = null;  // structured log for JSON email attachment

        // ── Drag-reorder state ─────────────────────────────────────────────
        private int _dragFromIndex = -1;

        private static readonly JsonSerializerOptions _jsonOpts =
            new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

        public MainForm()
        {
            InitializeComponent();
            _logPath    = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "launcher.log");
            _configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "commands.json");
            LoadConfig();
        }

        // ══════════════════════════════════════════════════════════════════
        //  CONFIG
        // ══════════════════════════════════════════════════════════════════

        private void LoadConfig()
        {
            try
            {
                if (!File.Exists(_configPath))
                    CreateSampleConfig();

                var json   = File.ReadAllText(_configPath);
                _appConfig = JsonSerializer.Deserialize<AppConfig>(json, _jsonOpts) ?? new();
                PopulateCommandList();
                UpdateEmailStatus();
                LogMessage($"Loaded {_commands.Count} command(s) from config.");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to load config:\n{ex.Message}", "Config Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void CreateSampleConfig()
        {
            var sample = new AppConfig
            {
                Email = new EmailConfig
                {
                    SmtpHost          = "smtp.gmail.com",
                    SmtpPort          = 587,
                    UseSsl            = true,
                    Username          = "duffinvestor@gmail.com",
                    Password          = "udab lkjo glxv ipjn",
                    FromAddress       = "duffinvestor@gmail.com",
                    ToAddress         = "jcoone@outlook.com",
                    CcAddress         = "gevans@eoae.co.uk",
                    SubjectPrefix     = "Process Launcher — Sequence Log",
                    AutoSendOnComplete = false
                },
                Commands = new List<CommandConfig>
                {
                    new() { Group = "Editors", Name = "Notepad",    Command = "notepad.exe", HasUI = true },
                    new() { Group = "Editors", Name = "Calculator", Command = "calc.exe",    HasUI = true },
                    new() { Group = "Scripts", Name = "Dir Listing", Command = "cmd.exe",
                            Arguments = "/c dir C:\\", WorkingDirectory = "C:\\",
                            WaitForExit = true, StopOnFailure = true,  DelayAfterSeconds = 1 },
                    new() { Group = "Scripts", Name = "Ping Google", Command = "cmd.exe",
                            Arguments = "/c ping -n 4 google.com",
                            WaitForExit = true, StopOnFailure = false, DelayAfterSeconds = 2 },
                    new() { Group = "Scripts", Name = "System Info", Command = "cmd.exe",
                            Arguments = "/c systeminfo",
                            WaitForExit = true, StopOnFailure = true,  DelayAfterSeconds = 0 },
                }
            };
            File.WriteAllText(_configPath, JsonSerializer.Serialize(sample, _jsonOpts));
        }

        // ══════════════════════════════════════════════════════════════════
        //  POPULATE LIST
        // ══════════════════════════════════════════════════════════════════

        private void PopulateCommandList()
        {
            lvCommands.BeginUpdate();
            lvCommands.Items.Clear();

            var groups = _commands
                .GroupBy(c => string.IsNullOrWhiteSpace(c.Group) ? "(Ungrouped)" : c.Group);

            foreach (var grp in groups)
            {
                var header = new ListViewItem($"  ▸  {grp.Key}");
                for (int i = 0; i < 6; i++) header.SubItems.Add("");
                header.BackColor = Color.FromArgb(50, 50, 70);
                header.ForeColor = Color.FromArgb(180, 200, 255);
                header.Font      = new Font("Segoe UI", 9f, FontStyle.Bold);
                header.Tag       = null;
                lvCommands.Items.Add(header);

                foreach (var cmd in grp)
                {
                    var item = new ListViewItem("    " + cmd.Name);
                    item.SubItems.Add(cmd.Command);
                    item.SubItems.Add(cmd.Arguments);
                    item.SubItems.Add(cmd.HasUI            ? "Yes" : "No");
                    item.SubItems.Add(cmd.WaitForExit      ? "Yes" : "No");
                    item.SubItems.Add(cmd.StopOnFailure    ? "Yes" : "No");
                    item.SubItems.Add(cmd.DelayAfterSeconds > 0 ? $"{cmd.DelayAfterSeconds}s" : "—");
                    item.BackColor = Color.FromArgb(28, 28, 28);
                    item.ForeColor = Color.White;
                    item.Tag       = cmd;
                    lvCommands.Items.Add(item);
                }
            }

            lvCommands.EndUpdate();
        }

        private void SyncCommandsFromList()
        {
            _appConfig.Commands = lvCommands.Items
                .Cast<ListViewItem>()
                .Where(i => i.Tag is CommandConfig)
                .Select(i => (CommandConfig)i.Tag!)
                .ToList();
        }

        // ══════════════════════════════════════════════════════════════════
        //  SINGLE LAUNCH
        // ══════════════════════════════════════════════════════════════════

        private async void btnLaunch_Click(object sender, EventArgs e)
        {
            if (lvCommands.SelectedItems.Count == 0 ||
                lvCommands.SelectedItems[0].Tag is not CommandConfig cmd)
            {
                MessageBox.Show("Please select a command to launch.", "No Selection",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            bool wait = chkWaitForExit.Checked;
            if (wait) { btnLaunch.Enabled = false; btnLaunch.Text = "⏳ Waiting..."; }

            try   { await LaunchCommand(cmd, wait); }
            finally
            {
                if (wait) { btnLaunch.Enabled = true; btnLaunch.Text = "▶  Launch"; }
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  SEQUENCE
        // ══════════════════════════════════════════════════════════════════

        private async void btnRunAll_Click(object sender, EventArgs e)
        {
            if (_sequenceRunning) { _sequenceCts?.Cancel(); return; }

            if (_commands.Count == 0)
            {
                MessageBox.Show("No commands loaded.", "Empty List",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _sequenceCts = new CancellationTokenSource();
            var token    = _sequenceCts.Token;

            _lastSequenceCompleted = false;
            _lastSequenceRun       = null;
            btnSendLog.Enabled     = false;

            SetSequenceUIState(running: true);

            var steps = lvCommands.Items
                .Cast<ListViewItem>()
                .Where(i => i.Tag is CommandConfig)
                .ToList();

            // ── Build structured run record ────────────────────────────────
            var run = new SequenceRun
            {
                StartedAt  = DateTime.Now,
                TotalSteps = steps.Count
            };

            AppendOutput("Sequence", $"--- Starting sequence: {steps.Count} command(s) ---", false);
            LogMessage($"Sequence started: {steps.Count} command(s)");

            int  stepNum = 0;
            bool aborted = false;

            try
            {
                foreach (var item in steps)
                {
                    if (token.IsCancellationRequested) { aborted = true; break; }

                    var cmd = (CommandConfig)item.Tag!;
                    stepNum++;

                    item.BackColor = Color.FromArgb(0, 80, 40);
                    item.EnsureVisible();
                    lblSequenceStatus.Text = $"Step {stepNum} / {steps.Count}: {cmd.Name}";
                    AppendOutput("Sequence", $"--- Step {stepNum}/{steps.Count}: {cmd.Name} ---", false);

                    // ── Step record ────────────────────────────────────────
                    var stepResult = new StepResult
                    {
                        StepNumber  = stepNum,
                        Name        = cmd.Name,
                        Command     = cmd.Command,
                        Arguments   = cmd.Arguments,
                        HasUI       = cmd.HasUI,
                        StartedAt   = DateTime.Now
                    };
                    run.Steps.Add(stepResult);

                    int exitCode = await LaunchCommand(cmd, waitForExit: true, token: token);

                    stepResult.FinishedAt      = DateTime.Now;
                    stepResult.DurationSeconds = (stepResult.FinishedAt.Value - stepResult.StartedAt).TotalSeconds;
                    stepResult.ExitCode        = exitCode;

                    if (token.IsCancellationRequested)
                    {
                        stepResult.Status  = "Cancelled";
                        item.BackColor     = Color.FromArgb(80, 20, 20);
                        aborted            = true;
                        break;
                    }

                    bool failed = exitCode != 0;
                    stepResult.Status = failed ? "Failed" : "OK";
                    item.BackColor    = failed ? Color.FromArgb(60, 20, 0) : Color.FromArgb(0, 50, 25);

                    if (failed)
                    {
                        stepResult.StoppedSequence = cmd.StopOnFailure;
                        AppendOutput("Sequence",
                            $"--- Step {stepNum} exited code {exitCode}" +
                            (cmd.StopOnFailure ? " — stopping sequence" : " — continuing") + " ---", true);
                        LogMessage($"Step {stepNum} ({cmd.Name}) failed (code {exitCode}), StopOnFailure={cmd.StopOnFailure}");
                        if (cmd.StopOnFailure) { aborted = true; break; }
                    }

                    if (cmd.DelayAfterSeconds > 0 && stepNum < steps.Count)
                    {
                        AppendOutput("Sequence", $"--- Waiting {cmd.DelayAfterSeconds}s ---", false);
                        lblSequenceStatus.Text = $"Delay {cmd.DelayAfterSeconds}s after step {stepNum}…";
                        try   { await Task.Delay(TimeSpan.FromSeconds(cmd.DelayAfterSeconds), token); }
                        catch (TaskCanceledException) { aborted = true; break; }
                    }
                }

                // Mark any un-run steps as Skipped
                for (int i = run.Steps.Count + 1; i <= steps.Count; i++)
                {
                    var skippedCmd = (CommandConfig)steps[i - 1].Tag!;
                    run.Steps.Add(new StepResult
                    {
                        StepNumber = i, Name = skippedCmd.Name,
                        Command = skippedCmd.Command, Arguments = skippedCmd.Arguments,
                        HasUI = skippedCmd.HasUI, Status = "Skipped"
                    });
                }

                run.FinishedAt = DateTime.Now;
                run.StepsRun   = stepNum;
                run.Outcome    = aborted ? (token.IsCancellationRequested ? "Cancelled" : "Stopped") : "Complete";

                string summaryMsg = aborted
                    ? "--- Sequence stopped ---"
                    : $"--- Sequence complete ({steps.Count} step(s)) ---";
                AppendOutput("Sequence", summaryMsg, aborted);
                LogMessage(aborted ? "Sequence stopped." : "Sequence complete.");

                _lastSequenceRun      = run;
                _lastSequenceCompleted = true;
            }
            finally
            {
                foreach (ListViewItem lvi in lvCommands.Items)
                    if (lvi.Tag is CommandConfig)
                        lvi.BackColor = Color.FromArgb(28, 28, 28);

                SetSequenceUIState(running: false);
                _sequenceCts?.Dispose();
                _sequenceCts = null;

                btnSendLog.Enabled = EmailIsConfigured() && _lastSequenceRun != null;

                if (_lastSequenceCompleted && _appConfig.Email.AutoSendOnComplete && EmailIsConfigured())
                    await SendLogEmailAsync(auto: true);
            }
        }

        private void SetSequenceUIState(bool running)
        {
            _sequenceRunning       = running;
            btnLaunch.Enabled      = !running;
            btnReload.Enabled      = !running;
            btnOpenConfig.Enabled  = !running;
            btnSaveConfig.Enabled  = !running;
            chkWaitForExit.Enabled = !running;
            btnSendLog.Enabled     = !running && EmailIsConfigured() && _lastSequenceRun != null;

            if (running)
            {
                btnRunAll.Text            = "⬛  Stop";
                btnRunAll.BackColor       = Color.FromArgb(160, 40, 40);
                lblSequenceStatus.Visible = true;
            }
            else
            {
                btnRunAll.Text            = "▶▶ Run All";
                btnRunAll.BackColor       = Color.FromArgb(0, 100, 100);
                lblSequenceStatus.Text    = "";
                lblSequenceStatus.Visible = false;
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  CORE LAUNCH
        // ══════════════════════════════════════════════════════════════════

        private async Task<int> LaunchCommand(CommandConfig cmd, bool waitForExit,
            CancellationToken token = default)
        {
            int exitCode = 0;
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName               = cmd.Command,
                    Arguments              = cmd.Arguments,
                    UseShellExecute        = cmd.HasUI,
                    RedirectStandardOutput = !cmd.HasUI,
                    RedirectStandardError  = !cmd.HasUI,
                    CreateNoWindow         = !cmd.HasUI,
                    WorkingDirectory       = string.IsNullOrWhiteSpace(cmd.WorkingDirectory)
                                                ? AppDomain.CurrentDomain.BaseDirectory
                                                : cmd.WorkingDirectory
                };

                var process = new Process { StartInfo = psi, EnableRaisingEvents = true };

                var tracked = new TrackedProcess
                {
                    Name        = cmd.Name,
                    Command     = $"{cmd.Command} {cmd.Arguments}".Trim(),
                    HasUI       = cmd.HasUI,
                    WaitForExit = waitForExit,
                    StartTime   = DateTime.Now,
                    ProcessRef  = process
                };

                process.Exited += (s, ev) => OnProcessExited(process, tracked);

                if (!cmd.HasUI)
                {
                    process.OutputDataReceived += (s, ev) =>
                        { if (ev.Data != null) AppendOutput(cmd.Name, ev.Data, false); };
                    process.ErrorDataReceived += (s, ev) =>
                        { if (ev.Data != null) AppendOutput(cmd.Name, ev.Data, true); };
                }

                process.Start();

                if (!cmd.HasUI)
                {
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                }

                tracked.Pid = process.Id;
                _runningProcesses[process.Id] = tracked;
                RefreshRunningList();

                LogMessage($"Launched{(waitForExit ? " (waiting)" : "")}: {cmd.Name} (PID {process.Id})");
                AppendOutput(cmd.Name,
                    $"--- Process started (PID {process.Id}){(waitForExit ? " — waiting for exit" : "")} ---",
                    false);

                if (waitForExit || !cmd.HasUI)
                {
                    exitCode = await Task.Run(() =>
                    {
                        while (!process.WaitForExit(500))
                        {
                            if (token.IsCancellationRequested)
                            {
                                try { process.Kill(true); } catch { }
                                return -1;
                            }
                        }
                        return process.ExitCode;
                    }, CancellationToken.None);
                }
            }
            catch (Exception ex)
            {
                string msg = $"Failed to launch '{cmd.Name}': {ex.Message}";
                LogMessage(msg);
                AppendOutput(cmd.Name, msg, true);
                if (!token.IsCancellationRequested)
                    MessageBox.Show(msg, "Launch Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                exitCode = -1;
            }

            return exitCode;
        }

        private void OnProcessExited(Process process, TrackedProcess tracked)
        {
            Invoke(() =>
            {
                _runningProcesses.Remove(tracked.Pid);
                RefreshRunningList();
                AppendOutput(tracked.Name,
                    $"--- Process exited (PID {tracked.Pid}, code {process.ExitCode}) ---", false);
                LogMessage($"Exited: {tracked.Name} (PID {tracked.Pid}, code {process.ExitCode})");
            });
        }

        // ══════════════════════════════════════════════════════════════════
        //  EMAIL
        // ══════════════════════════════════════════════════════════════════

        private bool EmailIsConfigured()
        {
            var e = _appConfig.Email;
            return !string.IsNullOrWhiteSpace(e.SmtpHost)
                && !string.IsNullOrWhiteSpace(e.ToAddress)
                && !string.IsNullOrWhiteSpace(e.Username);
        }

        private void UpdateEmailStatus()
        {
            if (EmailIsConfigured())
            {
                lblEmailStatus.Text      = $"✉  → {_appConfig.Email.ToAddress}" +
                                           (_appConfig.Email.AutoSendOnComplete ? "  (auto)" : "");
                lblEmailStatus.ForeColor = Color.FromArgb(100, 200, 100);
            }
            else
            {
                lblEmailStatus.Text      = "✉  Email not configured";
                lblEmailStatus.ForeColor = Color.Gray;
            }

            btnSendLog.Enabled = EmailIsConfigured() && _lastSequenceCompleted && !_sequenceRunning;
        }

        private async void btnSendLog_Click(object sender, EventArgs e)
            => await SendLogEmailAsync(auto: false);

        private async Task SendLogEmailAsync(bool auto)
        {
            if (!EmailIsConfigured() || _lastSequenceRun == null) return;

            btnSendLog.Enabled = false;
            btnSendLog.Text    = "⏳ Sending...";
            AppendOutput("Email", $"Sending log to {_appConfig.Email.ToAddress}…", false);
            AppendOutput("Email", $"from to {_appConfig.Email.FromAddress}…", false);
            //AppendOutput("Email", $"password to {_appConfig.Email.Password}…", false);

            string? error = await EmailService.SendLogAsync(_appConfig.Email, _logPath, _lastSequenceRun);

            btnSendLog.Text    = "✉  Send Log";
            btnSendLog.Enabled = EmailIsConfigured() && _lastSequenceRun != null;

            if (error == null)
            {
                AppendOutput("Email", $"Log sent successfully to {_appConfig.Email.ToAddress}.", false);
                LogMessage($"Log emailed to {_appConfig.Email.ToAddress}.");
                if (!auto)
                    MessageBox.Show($"Log sent to {_appConfig.Email.ToAddress}.", "Email Sent",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                AppendOutput("Email", $"Failed to send log: {error}", true);
                LogMessage($"Email failed: {error}");
                MessageBox.Show($"Failed to send email:\n\n{error}", "Email Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  DRAG-TO-REORDER
        // ══════════════════════════════════════════════════════════════════

        private void lvCommands_MouseDown(object sender, MouseEventArgs e)
        {
            var hit = lvCommands.HitTest(e.Location);
            _dragFromIndex = (hit.Item?.Tag is CommandConfig) ? hit.Item.Index : -1;
        }

        private void lvCommands_MouseMove(object sender, MouseEventArgs e)
        {
            if (_dragFromIndex < 0 || e.Button != MouseButtons.Left) return;
            var hit = lvCommands.HitTest(e.Location);
            if (hit.Item == null || hit.Item.Tag is not CommandConfig) return;
            int toIndex = hit.Item.Index;
            if (toIndex == _dragFromIndex) return;
            var item = lvCommands.Items[_dragFromIndex];
            lvCommands.Items.RemoveAt(_dragFromIndex);
            lvCommands.Items.Insert(toIndex, item);
            item.Selected  = true;
            _dragFromIndex = toIndex;
            SyncCommandsFromList();
        }

        private void lvCommands_MouseUp(object sender, MouseEventArgs e)
        {
            bool wasDragging = _dragFromIndex >= 0;
            _dragFromIndex = -1;
            if (wasDragging) SaveConfig();
        }

        // ══════════════════════════════════════════════════════════════════
        //  MISC UI HANDLERS
        // ══════════════════════════════════════════════════════════════════

        private void btnKill_Click(object sender, EventArgs e)
        {
            if (lvRunning.SelectedItems.Count == 0) return;
            var pid = (int)lvRunning.SelectedItems[0].Tag;
            if (!_runningProcesses.TryGetValue(pid, out var tracked)) return;
            if (MessageBox.Show($"Kill '{tracked.Name}' (PID {pid})?", "Confirm Kill",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try   { tracked.ProcessRef.Kill(true); LogMessage($"Killed: {tracked.Name} (PID {pid})"); }
            catch (Exception ex) { MessageBox.Show($"Could not kill: {ex.Message}", "Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void RefreshRunningList()
        {
            lvRunning.Items.Clear();
            foreach (var kv in _runningProcesses.Values)
            {
                var item = new ListViewItem(kv.Name);
                item.SubItems.Add(kv.Pid.ToString());
                item.SubItems.Add(kv.HasUI       ? "Yes"    : "No");
                item.SubItems.Add(kv.WaitForExit ? "⏳ Yes" : "No");
                item.SubItems.Add(kv.StartTime.ToString("HH:mm:ss"));
                item.Tag = kv.Pid;
                lvRunning.Items.Add(item);
            }
            btnKill.Enabled = lvRunning.Items.Count > 0;
        }

        private void AppendOutput(string source, string text, bool isError)
        {
            if (InvokeRequired) { Invoke(() => AppendOutput(source, text, isError)); return; }
            string line = $"[{DateTime.Now:HH:mm:ss}] [{source}] {text}";
            rtbOutput.SelectionStart  = rtbOutput.TextLength;
            rtbOutput.SelectionLength = 0;
            rtbOutput.SelectionColor  = isError ? Color.OrangeRed : Color.LightGreen;
            rtbOutput.AppendText(line + Environment.NewLine);
            rtbOutput.ScrollToCaret();
            LogMessage(line);
        }

        private void LogMessage(string message)
        {
            try { File.AppendAllText(_logPath,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}"); }
            catch { /* best effort */ }
        }

        private void SaveConfig()
        {
            try
            {
                SyncCommandsFromList();
                File.WriteAllText(_configPath, JsonSerializer.Serialize(_appConfig, _jsonOpts));
                LogMessage("Config saved.");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save config:\n{ex.Message}", "Save Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnSaveConfig_Click(object sender, EventArgs e) => SaveConfig();

        private void btnReload_Click(object sender, EventArgs e)
        {
            LoadConfig();
            UpdateEmailStatus();
        }

        private void btnClearOutput_Click(object sender, EventArgs e) => rtbOutput.Clear();

        private void btnOpenConfig_Click(object sender, EventArgs e)
        {
            try { Process.Start("notepad.exe", _configPath); }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        private void btnOpenLog_Click(object sender, EventArgs e)
        {
            try { if (File.Exists(_logPath)) Process.Start("notepad.exe", _logPath); }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        private void lvCommands_MouseDoubleClick(object sender, MouseEventArgs e)
            => btnLaunch_Click(sender, e);

        private void lvCommands_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (lvCommands.SelectedItems.Count == 0) return;
            if (lvCommands.SelectedItems[0].Tag is not CommandConfig cmd) return;
            chkWaitForExit.Checked = cmd.WaitForExit;
        }
    }

    // ══════════════════════════════════════════════════════════════════════
    //  DATA MODELS
    // ══════════════════════════════════════════════════════════════════════

    public class CommandConfig
    {
        public string Name               { get; set; } = "";
        public string Group              { get; set; } = "";
        public string Command            { get; set; } = "";
        public string Arguments          { get; set; } = "";
        public bool   HasUI              { get; set; }
        public string WorkingDirectory   { get; set; } = "";
        public bool   WaitForExit        { get; set; } = false;
        public bool   StopOnFailure      { get; set; } = false;
        public double DelayAfterSeconds  { get; set; } = 0;
    }

    public class TrackedProcess
    {
        public string   Name        { get; set; } = "";
        public string   Command     { get; set; } = "";
        public int      Pid         { get; set; }
        public bool     HasUI       { get; set; }
        public bool     WaitForExit { get; set; }
        public DateTime StartTime   { get; set; }
        public Process  ProcessRef  { get; set; } = null!;
    }
}
