using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace ProcessLauncher
{
    // ══════════════════════════════════════════════════════════════════════
    //  APP CONFIG
    // ══════════════════════════════════════════════════════════════════════

    /// <summary>Top-level config file structure.</summary>
    public class AppConfig
    {
        public EmailConfig              Email    { get; set; } = new();
        public List<CommandConfig>      Commands { get; set; } = new();
    }

    public class EmailConfig
    {
        /// <summary>SMTP server hostname, e.g. smtp.gmail.com</summary>
        public string SmtpHost             { get; set; } = "";
        /// <summary>SMTP port — 587 (STARTTLS) or 465 (SSL)</summary>
        public int    SmtpPort             { get; set; } = 587;
        public bool   UseSsl               { get; set; } = true;
        /// <summary>Login username (often the From address)</summary>
        public string Username             { get; set; } = "";
        /// <summary>Login password or app-specific password</summary>
        public string Password             { get; set; } = "";
        public string FromAddress          { get; set; } = "";
        public string ToAddress            { get; set; } = "";
        public string CcAddress            { get; set; } = "";
        /// <summary>Subject prefix; run date/time is appended automatically</summary>
        public string SubjectPrefix        { get; set; } = "Process Launcher \u2014 Sequence Log";
        /// <summary>Send the log automatically when a sequence finishes</summary>
        public bool   AutoSendOnComplete   { get; set; } = false;
    }

    // ══════════════════════════════════════════════════════════════════════
    //  STRUCTURED SEQUENCE LOG  (serialised to JSON for email attachment)
    // ══════════════════════════════════════════════════════════════════════

    public class SequenceRun
    {
        public string            MachineName  { get; set; } = Environment.MachineName;
        public string            UserName     { get; set; } = Environment.UserName;
        public DateTime          StartedAt    { get; set; }
        public DateTime?         FinishedAt   { get; set; }
        public string            Outcome      { get; set; } = "";   // "Complete" | "Stopped" | "Cancelled"
        public int               TotalSteps   { get; set; }
        public int               StepsRun     { get; set; }
        public List<StepResult>  Steps        { get; set; } = new();
    }

    public class StepResult
    {
        public int      StepNumber       { get; set; }
        public string   Name             { get; set; } = "";
        public string   Command          { get; set; } = "";
        public string   Arguments        { get; set; } = "";
        public bool     HasUI            { get; set; }
        public DateTime StartedAt        { get; set; }
        public DateTime? FinishedAt      { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public double?  DurationSeconds  { get; set; }
        public int      ExitCode         { get; set; }
        public string   Status           { get; set; } = "";  // "OK" | "Failed" | "Cancelled" | "Skipped"
        public bool     StoppedSequence  { get; set; }
    }

    // ══════════════════════════════════════════════════════════════════════
    //  EMAIL SERVICE
    // ══════════════════════════════════════════════════════════════════════

    public static class EmailService
    {
        private static readonly JsonSerializerOptions _jsonOpts =
            new() { WriteIndented = true };

        /// <summary>
        /// Sends the plain-text log and a structured JSON log as attachments.
        /// The email body contains a summary of the sequence run.
        /// Returns null on success, or an error message string on failure.
        /// </summary>
        public static async Task<string?> SendLogAsync(
            EmailConfig cfg, string logPath, SequenceRun run)
        {
            if (string.IsNullOrWhiteSpace(cfg.SmtpHost))
                return "SMTP host is not configured.";
            if (string.IsNullOrWhiteSpace(cfg.ToAddress))
                return "Recipient (ToAddress) is not configured.";
            if (!File.Exists(logPath))
                return $"Log file not found: {logPath}";

            // Build JSON log in memory
            string jsonLog = JsonSerializer.Serialize(run, _jsonOpts);

            // Write JSON sidecar file next to the plain log
            string jsonLogPath = Path.ChangeExtension(logPath, null) + ".json";
            await File.WriteAllTextAsync(jsonLogPath, jsonLog);

            try
            {
                string plainLog = await File.ReadAllTextAsync(logPath);
                string subject  = $"{cfg.SubjectPrefix} \u2014 {run.StartedAt:yyyy-MM-dd HH:mm} \u2014 {run.Outcome}";

                // Build a short plain-text summary for the email body
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("=== Sequence Summary ===");
                sb.AppendLine($"Machine    : {run.MachineName}");
                sb.AppendLine($"User       : {run.UserName}");
                sb.AppendLine($"Started    : {run.StartedAt:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine($"Finished   : {run.FinishedAt:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine($"Outcome    : {run.Outcome}");
                sb.AppendLine($"Steps      : {run.StepsRun} / {run.TotalSteps} run");
                sb.AppendLine();
                sb.AppendLine("=== Step Results ===");
                foreach (var step in run.Steps)
                {
                    string dur = step.DurationSeconds.HasValue
                        ? $" ({step.DurationSeconds:F1}s)" : "";
                    sb.AppendLine(
                        $"  [{step.StepNumber,2}] {step.Status,-9} exit={step.ExitCode,5}{dur}  {step.Name}");
                }
                sb.AppendLine();
                sb.AppendLine("Two attachments are included:");
                sb.AppendLine("  • launcher.log  — full plain-text log");
                sb.AppendLine("  • launcher.json — structured JSON log");
                sb.AppendLine();
                sb.AppendLine("=== Plain Text Log ===");
                sb.Append(plainLog);

                string fromAddr = !string.IsNullOrWhiteSpace(cfg.FromAddress) ? cfg.FromAddress : cfg.Username;

                var message = new MimeMessage();
                message.From.Add(MailboxAddress.Parse(fromAddr));
                message.To.Add(MailboxAddress.Parse(cfg.ToAddress));
                if (!string.IsNullOrWhiteSpace(cfg.CcAddress))
                    message.Cc.Add(MailboxAddress.Parse(cfg.CcAddress));
                message.Subject = subject;

                var builder = new BodyBuilder { TextBody = sb.ToString() };

                // Attachment 1 — plain text log
                builder.Attachments.Add(logPath);

                // Attachment 2 — structured JSON log
                builder.Attachments.Add("launcher.json",
                    System.Text.Encoding.UTF8.GetBytes(jsonLog),
                    ContentType.Parse("application/json"));

                message.Body = builder.ToMessageBody();

                using var smtp = new SmtpClient();
                await smtp.ConnectAsync(cfg.SmtpHost, cfg.SmtpPort, SecureSocketOptions.StartTls);
                await smtp.AuthenticateAsync(cfg.Username, cfg.Password);
                await smtp.SendAsync(message);
                await smtp.DisconnectAsync(quit: true);
                return null; // success
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }
    }
}
