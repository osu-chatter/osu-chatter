using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using Chatter.App;
using Microsoft.Web.WebView2.WinForms;

namespace Chatter.Tests {
    static class RendererRecoveryTests {
        static object Get(object value, string name) => value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(value);
        static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        internal static void Run() {
            string? previous = Environment.GetEnvironmentVariable("CHATTER_WEBVIEW_ROOT");
            string folder = Path.Combine(Path.GetTempPath(), "chatter-recovery-" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("CHATTER_WEBVIEW_ROOT", folder);
            try {
                using (var form = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-10000, -10000), Size = new Size(700, 500) })
                using (var transcript = new TranscriptView { Dock = DockStyle.Fill })
                using (var draft = new TextBox { Dock = DockStyle.Bottom, Text = "draft survives" })
                using (var timeout = new Timer { Interval = 45000 }) {
                    Exception? failure = null;
                    form.Controls.Add(transcript); form.Controls.Add(draft);
                    timeout.Tick += delegate { failure = new TimeoutException("Renderer recovery timed out"); form.Close(); };
                    form.Shown += async delegate {
                        try {
                            var messages = new List<ChatMessage>();
                            for (int i = 0; i < 60; i++) messages.Add(new ChatMessage("r" + i, "Fixture", "Retained message " + i, "12:00:00", false, false));
                            var translations = new Dictionary<string, string>(); var errors = new Dictionary<string, string>();
                            transcript.SetMessages(messages, translations, errors, true); transcript.UseModern(true, 18);
                            await Until(() => transcript.ModernStatus.Length > 0);
                            Check(transcript.ModernStatus.StartsWith("Color emoji"), transcript.ModernStatus);
                            var modern = (ModernTranscript)Get(transcript, "modern");
                            var browser = (WebView2)Get(modern, "browser");
                            Check(Path.GetFullPath(browser.CoreWebView2.Environment.UserDataFolder).Equals(Path.GetFullPath(folder), StringComparison.OrdinalIgnoreCase), "Test browser is not isolated");
                            await browser.ExecuteScriptAsync("log.scrollTop=800;log.dispatchEvent(new Event('scroll'));visible()");
                            await Until(() => !modern.Pinned && modern.ReadingId != null);
                            string? anchor = modern.ReadingId;
                            int browserId = (int)browser.CoreWebView2.BrowserProcessId;
                            using (var process = Process.GetProcessById(browserId)) { Check(process.ProcessName == "msedgewebview2", "Unexpected browser process"); process.Kill(); }
                            await Until(() => Get(transcript, "modern") == null);
                            Check(transcript.ModernStatus.StartsWith("Using built-in"), "No fallback status");
                            Check(((IList)Get(transcript, "blocks")).Count == messages.Count, "History disappeared after browser failure");
                            Check(anchor != null && transcript.VisibleMessageIds().Contains(anchor), "Reading position was lost during fallback");
                            Check(draft.Text == "draft survives", "Renderer failure changed the draft");
                            transcript.UseModern(true, 18);
                            Check(Get(transcript, "modern") == null, "Failed renderer entered an automatic restart loop");
                            translations["r10"] = "translated in fallback"; transcript.SetMessages(messages, translations, errors, false);
                            transcript.UseModern(false, 18); transcript.UseModern(true, 18);
                            await Until(() => transcript.ModernStatus.Length > 0);
                            Check(transcript.ModernStatus.StartsWith("Color emoji"), "Explicit renderer retry failed: " + transcript.ModernStatus);
                            Console.WriteLine("Killed isolated WebView2 browser: history, reading position and draft survived; explicit retry restored WebView2.");
                        } catch (Exception ex) { failure = ex; }
                        finally { timeout.Stop(); form.Close(); }
                    };
                    timeout.Start(); Application.Run(form);
                    if (failure != null) throw failure;
                }
            } finally { Environment.SetEnvironmentVariable("CHATTER_WEBVIEW_ROOT", previous); }
        }
        static async Task Until(Func<bool> ready) {
            var watch = Stopwatch.StartNew();
            while (!ready()) { if (watch.ElapsedMilliseconds > 15000) throw new TimeoutException("Renderer state did not settle"); await Task.Delay(30); }
        }
    }
}
