using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Chatter;

namespace Chatter.App {
    // First launch shares Settings editors, validation and model tools.
    public sealed class SetupForm : Form {
        readonly SettingsView settingsView;
        internal bool CaptureMode { get; set; }
        protected override bool ShowWithoutActivation => CaptureMode;
        public AppPreferences? Result { get; private set; }
        public SetupForm(AppPreferences current, bool firstRun = true, bool persist = true) {
            Text = firstRun ? "Welcome to osu-chatter" : "Translation preferences";
            Icon = AppIcon.Create(); Font = UiFont.Body; BackColor = Palette.Bg; ForeColor = Palette.Ink;
            AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(980, 720); MinimumSize = new Size(800, 550);
            StartPosition = FormStartPosition.CenterScreen; KeyPreview = true;
            settingsView = new SettingsView(current, "", ClientSize, firstRun: firstRun) { Dock = DockStyle.Fill };
            Controls.Add(settingsView);
            settingsView.BackRequested += delegate { DialogResult = DialogResult.Cancel; Close(); };
            settingsView.Saved += choices => {
                if (persist) PreferencesStore.Save(choices);
                Result = choices.Copy(); DialogResult = DialogResult.OK; Close();
            };
            if (firstRun) {
                var provider = Descendants(settingsView).OfType<SettingsPicker>().First(c => c.Name == "Automatic provider");
                var automatic = Descendants(settingsView).OfType<SwitchBox>().First(c => c.AccessibleName == "Automatic translation");
                provider.SelectedIndexChanged += delegate { automatic.On = provider.SelectedIndex == 0 || provider.SelectedIndex == 1; };
            }
        }
        internal static System.Collections.Generic.IEnumerable<Control> Descendants(Control parent) {
            foreach (Control child in parent.Controls) {
                yield return child;
                foreach (var descendant in Descendants(child)) yield return descendant;
            }
        }
        protected override void OnShown(EventArgs e) {
            base.OnShown(e);
            if (CaptureMode) return;
            var area = Screen.FromControl(this).WorkingArea;
            MinimumSize = new Size(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
            Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
            Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
            if (keyData == (Keys.Control | Keys.S)) { settingsView.SaveChanges(); return true; }
            if (keyData == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            int dark = 1, caption = ColorTranslator.ToWin32(Palette.Bg), ink = ColorTranslator.ToWin32(Palette.Ink);
            DwmSetWindowAttribute(Handle, 19, ref dark, 4); DwmSetWindowAttribute(Handle, 20, ref dark, 4);
            DwmSetWindowAttribute(Handle, 35, ref caption, 4); DwmSetWindowAttribute(Handle, 36, ref ink, 4);
        }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, ref int value, int size);
    }
}
