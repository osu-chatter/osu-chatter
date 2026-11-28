using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Chatter;

namespace Chatter.App {
    sealed class GameReplyForm : Form {
        readonly Label heading = new Label { Font = UiFont.BodyStrong, ForeColor = Palette.Ink };
        readonly PillButton close = new PillButton { Caption = "×" };
        readonly Label arrow = new Label { Text = "→", ForeColor = Palette.Muted };
        readonly LineField draft = new LineField();
        readonly PillButton preview = new PillButton { Caption = "Preview" };
        readonly PillButton send = new PillButton { Caption = "Send", Filled = true };
        readonly TextBox result = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Palette.Elevated, ForeColor = Palette.Ink, BorderStyle = BorderStyle.None };
        readonly SettingsPicker from = new SettingsPicker(), to = new SettingsPicker();
        readonly Label count = new Label { ForeColor = Palette.Muted, Font = UiFont.Small };
        readonly Func<TranslationRequest, Task<string>> translate;
        readonly Func<TranslationRequest, Task<SendReceipt>> submit;
        readonly Func<string, TranslationRequest> requestFor;
        bool busy, tooLong;
        public GameReplyForm(string channel, string source, string target, bool rightToLeft,
            Func<string, TranslationRequest> requestFor, Func<TranslationRequest, Task<string>> translate, Func<TranslationRequest, Task<SendReceipt>> submit) {
            this.requestFor = requestFor; this.translate = translate; this.submit = submit;
            Text = "Reply · " + channel; Font = UiFont.Body; BackColor = Palette.Bg; ForeColor = Palette.Ink;
            ShowInTaskbar = false; FormBorderStyle = FormBorderStyle.None; AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi; StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(520, 310); KeyPreview = true; TopMost = true; Padding = new Padding(1);
            heading.Text = "Reply to " + channel;
            close.Click += delegate { if (!busy) Close(); };
            heading.MouseDown += (sender, e) => { if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, new IntPtr(2), IntPtr.Zero); } };
            from.Items.Add("Automatic"); from.Items.AddRange(ChatRules.LanguageNames); to.Items.AddRange(ChatRules.LanguageNames);
            from.SelectedIndex = Math.Max(0, Array.IndexOf(ChatRules.LanguageNames, source) + 1); to.SelectedIndex = Math.Max(0, Array.IndexOf(ChatRules.LanguageNames, target));
            draft.Input.MaxLength = 400; draft.Input.RightToLeft = rightToLeft ? RightToLeft.Yes : RightToLeft.No; draft.Cue("Type a message…");
            result.Text = "Preview checks the translation. Enter sends once. Esc closes.";
            Controls.AddRange(new Control[] { heading, close, from, to, arrow, draft, preview, send, count, result });
            from.AccessibleName = "Source language"; to.AccessibleName = "Target language";
            draft.Input.AccessibleName = "Reply message"; result.AccessibleName = "Translation preview"; close.AccessibleName = "Close reply";
            draft.Input.TextChanged += delegate { tooLong = false; result.Text = ""; RefreshButtons(); };
            preview.Click += async delegate { await Translate(false); }; send.Click += async delegate { await Translate(true); };
            from.SelectedIndexChanged += delegate { draft.Input.RightToLeft = from.SelectedIndex > 0 && ChatRules.RightToLeft(ChatRules.Languages[from.SelectedIndex - 1]) ? RightToLeft.Yes : RightToLeft.No; };
            from.SelectedIndexChanged += delegate { tooLong = false; RefreshButtons(); };
            to.SelectedIndexChanged += delegate { tooLong = false; RefreshButtons(); };
            draft.Input.KeyDown += async (sender, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await Translate(true); } };
            KeyDown += (sender, e) => { if (e.KeyCode == Keys.Escape && !busy) { e.SuppressKeyPress = true; Close(); } };
            RefreshButtons();
        }
        int Px(int value) => PaintKit.Px(this, value);
        protected override void OnLayout(LayoutEventArgs e) {
            base.OnLayout(e); if (draft == null || from == null || heading == null) return;
            int width = ClientSize.Width, pad = Px(20), gap = Px(34), half = Math.Max(1, (width - pad * 2 - gap) / 2);
            heading.SetBounds(pad, Px(14), Math.Max(1, width - Px(90)), Px(28));
            close.SetBounds(width - Px(48), Px(10), Px(32), Px(30));
            from.SetBounds(pad, Px(55), half, Px(34)); arrow.SetBounds(pad + half + Px(5), Px(62), Px(24), Px(24));
            to.SetBounds(pad + half + gap, Px(55), half, Px(34));
            draft.SetBounds(pad, Px(104), Math.Max(1, width - pad * 2), Px(44));
            preview.SetBounds(pad, Px(160), Px(100), Px(34)); send.SetBounds(width - pad - Px(100), Px(160), Px(100), Px(34));
            count.SetBounds(Px(136), Px(168), Math.Max(1, width - Px(272)), Px(24));
            result.SetBounds(pad, Px(211), Math.Max(1, width - pad * 2), Math.Max(Px(40), ClientSize.Height - Px(232)));
        }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); using (var pen = new Pen(Palette.Line)) e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1); }
        protected override void OnShown(EventArgs e) { base.OnShown(e); draft.Input.Focus(); draft.Input.SelectionStart = draft.Input.TextLength; }
        static string MessageText(string input) => input.StartsWith("/t ", StringComparison.OrdinalIgnoreCase) ? input.Substring(3).Trim() : input.Trim();
        void RefreshButtons() {
            bool can = !busy && MessageText(draft.Input.Text).Length > 0; preview.Enabled = can; send.Enabled = can && !tooLong;
            draft.Input.ReadOnly = busy; from.Enabled = to.Enabled = !busy; count.Text = draft.Input.TextLength + "/400";
        }
        async Task Translate(bool sending) {
            if (busy || (sending && tooLong)) return; string text = MessageText(draft.Input.Text); if (text.Length == 0) return;
            busy = true; RefreshButtons(); result.Text = sending ? "Translating and sending…" : "Translating…";
            try {
                ChatRules.ValidateText(text); var request = requestFor(text);
                request.Source = from.SelectedIndex == 0 ? "auto" : ChatRules.Languages[from.SelectedIndex - 1]; request.Target = ChatRules.Languages[to.SelectedIndex];
                if (sending) {
                    var receipt = await submit(request); if (IsDisposed) return;
                    draft.Input.Text = ""; result.Text = (receipt.Echoed ? "Sent: " : "Submitted: ") + receipt.Translated;
                } else {
                    string translated = await translate(request); if (IsDisposed) return;
                    tooLong = translated.Length > 400; result.Text = translated + (tooLong ? "\r\n\r\nTranslation is " + translated.Length + "/400 characters. Shorten the draft before sending." : "");
                }
            } catch (Exception ex) { if (!IsDisposed) result.Text = ex.Message; }
            finally { busy = false; if (!IsDisposed) RefreshButtons(); }
        }
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wparam, IntPtr lparam);
    }
}
