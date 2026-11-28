using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Chatter;

namespace Chatter.App {
    sealed class ChannelRow {
        public string Name = "";
        public bool Private;
        public int Unread;
        public bool Selected;
        public Rectangle Bounds;
    }

    sealed class ChannelRail : Control {
        readonly List<ChannelRow> rows = new List<ChannelRow>();
        int hover = -1, railScroll;
        public event Action<string>? Chosen;
        public string Status = "Looking for osu!";
        public Color StatusColor = Palette.Faint;
        public string Account = "";
        string paintedStatus = "", paintedAccount = "";
        Color paintedStatusColor;

        int Px(int value) => (int)Math.Round(value * DeviceDpi / 96.0);
        public ChannelRail() {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Sidebar;
            Width = Px(252);
        }

        public void SetRows(IList<ChannelRow> next) {
            bool statusChanged = paintedStatus != Status || paintedAccount != Account || paintedStatusColor != StatusColor;
            paintedStatus = Status; paintedAccount = Account; paintedStatusColor = StatusColor;
            if (next != null && next.Count == rows.Count) {
                bool same = true; for (int i = 0; i < next.Count; i++) if (rows[i].Name != next[i].Name || rows[i].Selected != next[i].Selected || rows[i].Unread != next[i].Unread || rows[i].Private != next[i].Private) { same = false; break; }
                if (same) { if (statusChanged) Invalidate(new Rectangle(0, 0, Width, Px(80))); return; }
            }
            rows.Clear();
            if (next != null) rows.AddRange(next);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics;
            g.Clear(Palette.Sidebar);
            TextRenderer.DrawText(g, "chatter", UiFont.Title, new Rectangle(Px(20), Px(18), Width - Px(32), Px(28)), Palette.Ink, PaintKit.Single);
            var dot = StatusColor;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var brush = new SolidBrush(dot))
                g.FillEllipse(brush, Px(22), Px(52), Px(7), Px(7));
            string status = string.IsNullOrEmpty(Account) ? Status : Status + "  ·  " + Account;
            TextRenderer.DrawText(g, status, UiFont.Small, new Rectangle(Px(36), Px(46), Width - Px(48), Px(18)), Palette.Muted, PaintKit.Single);
            using (var pen = new Pen(Palette.Line))
                g.DrawLine(pen, Width - 1, 0, Width - 1, Height);

            foreach (var row in rows) row.Bounds = Rectangle.Empty;
            var clip = g.Save(); g.SetClip(new Rectangle(0, Px(78), Width, Math.Max(1, Height - Px(148))));
            int y = Px(84) - railScroll;
            y = Section(g, "Channels", y, false);
            y = Section(g, "Direct", y, true);
            g.Restore(clip);
            if (rows.Count == 0) {
                TextRenderer.DrawText(g, "Open chats show up here.", UiFont.Small, new Rectangle(Px(20), Px(92), Width - Px(40), Px(36)), Palette.Faint, PaintKit.Wrap);
            }
        }

        int Section(Graphics g, string title, int y, bool privat) {
            bool any = false;
            for (int i = 0; i < rows.Count; i++) if (rows[i].Private == privat) any = true;
            if (!any) return y;
            TextRenderer.DrawText(g, title.ToUpperInvariant(), UiFont.Section, new Rectangle(Px(20), y, Width - Px(40), Px(18)), Palette.Faint, PaintKit.Single);
            y += Px(22);
            for (int i = 0; i < rows.Count; i++) {
                if (rows[i].Private != privat) continue;
                var row = rows[i];
                // Keep layout for every row; clipping handles off-screen conversations.
                var bounds = new Rectangle(Px(10), y, Width - Px(22), Px(36));
                row.Bounds = bounds.Top >= Px(78) && bounds.Bottom <= Height - Px(70) ? bounds : Rectangle.Empty;
                if (row.Selected || i == hover) PaintKit.FillRound(g, bounds, Px(8), row.Selected ? Palette.Elevated : Color.FromArgb(Px(28), Px(31), Px(38)));
                int textWidth = bounds.Width - Px(28);
                if (row.Unread > 0) textWidth -= Px(32);
                TextRenderer.DrawText(g, row.Name, row.Selected ? UiFont.BodyStrong : UiFont.Body, new Rectangle(bounds.X + Px(12), bounds.Y, textWidth, bounds.Height), row.Selected ? Palette.Ink : Palette.Muted, PaintKit.Single);
                if (row.Unread > 0) {
                    string badge = Math.Min(row.Unread, 99).ToString();
                    var badgeRect = new Rectangle(bounds.Right - Px(36), bounds.Y + Px(8), Px(26), Px(20));
                    PaintKit.FillRound(g, badgeRect, Px(10), Palette.Accent);
                    TextRenderer.DrawText(g, badge, UiFont.Small, badgeRect, Color.White, PaintKit.Single | TextFormatFlags.HorizontalCenter);
                }
                y += Px(40);
            }
            return y + Px(8);
        }

        protected override void OnMouseWheel(MouseEventArgs e) {
            int fullHeight = rows.Count * Px(40) + Px(70);
            railScroll = Math.Max(0, Math.Min(Math.Max(0, fullHeight - Math.Max(0, Height - Px(148))), railScroll - e.Delta));
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e) {
            int next = Hit(e.Location);
            if (next != hover) { hover = next; Invalidate(); Cursor = next >= 0 ? Cursors.Hand : Cursors.Default; }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) {
            hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e) {
            if (e.Button != MouseButtons.Left) return;
            int index = Hit(e.Location);
            if (index >= 0 && Chosen != null) Chosen(rows[index].Name);
            base.OnMouseDown(e);
        }

        int Hit(Point point) {
            for (int i = 0; i < rows.Count; i++) if (rows[i].Bounds.Contains(point)) return i;
            return -1;
        }
    }

    sealed partial class TranscriptView : Control {
        const int AvatarSize = 28;
        const int AvatarGap = 8;
        const int Side = 16;
        static readonly Color SupporterName = Color.FromArgb(244, 211, 140);
        static readonly Color SupporterRing = Color.FromArgb(232, 196, 122);

        sealed class Block {
            public ChatMessage Message = null!; // Every block is initialized by Relayout.
            public Rectangle Bubble;
            public Rectangle Translate;
            public bool HasTranslate;
            public bool ShowSender;
            public bool ShowAvatar;
            public Rectangle Avatar;
            public string LinkCaption = "";
            public List<TextLink> Links = new List<TextLink>();
        }

        sealed class TextLink {
            public Rectangle Bounds;
            public string Url = "";
        }

        readonly List<Block> blocks = new List<Block>();
        IReadOnlyList<ChatMessage> messages = new ChatMessage[0];
        Dictionary<string, string> translations = new Dictionary<string, string>();
        Dictionary<string, string> errors = new Dictionary<string, string>();
        int scroll;
        int contentHeight;
        bool pinned = true;
        bool dragging;
        int grab;
        public bool ShowTranslate = true;
        public bool AllowUpgrade;
        public HashSet<string> ManualTranslations = new HashSet<string>();
        public string EmptyTitle = "";
        public string EmptyBody = "";
        public event Action<ChatMessage>? TranslateRequested;
        public Func<string, PlayerFace?>? Players;
        internal Func<string, bool>? Open;
        string hotUrl = "";
        readonly HashSet<string> appliedManual = new HashSet<string>();
        bool appliedUpgrade;
        static bool Grouped(ChatMessage? previous, ChatMessage message) => previous != null && !previous.System && !message.System && previous.Sender == message.Sender && previous.Outgoing == message.Outgoing && message.Sender.Length > 0;
        bool CanTranslate(ChatMessage message, bool translated, string? error) => ShowTranslate && !message.Outgoing && !message.System && !ManualTranslations.Contains(message.Id) && (AllowUpgrade || (!translated && string.IsNullOrEmpty(error)));

        public TranscriptView() {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Bg;
            Open = null;
        }

        public void SetMessages(IReadOnlyList<ChatMessage> next, Dictionary<string, string> translated, Dictionary<string, string> failed, bool stick) {
            bool same = !stick && SameMessages(next) && SameValues(translations, translated) && SameValues(errors, failed)
                && lastShowTranslate == ShowTranslate && appliedUpgrade == AllowUpgrade && SameManual();
            if (same) { if (!SameValues(appliedStatuses, Statuses)) SyncModern(false); RememberStatuses(); return; }
            SaveAnchor();
            // Callers may append/prune their retained buffer in place. Keep the
            // previous membership so the next comparison can detect those edits.
            messages = next == null ? (IReadOnlyList<ChatMessage>)new ChatMessage[0] : new List<ChatMessage>(next);
            translations = translated == null ? new Dictionary<string, string>() : new Dictionary<string, string>(translated);
            errors = failed == null ? new Dictionary<string, string>() : new Dictionary<string, string>(failed);
            lastShowTranslate = ShowTranslate;
            RememberManual();
            RememberStatuses();
            if (stick) { pinned = true; anchorId = null; }
            Relayout();
            SyncModern(stick);
        }

        public void SetEmpty(string title, string body) {
            if (messages.Count == 0 && EmptyTitle == (title ?? "") && EmptyBody == (body ?? "")) return;
            EmptyTitle = title ?? "";
            EmptyBody = body ?? "";
            messages = new ChatMessage[0];
            blocks.Clear();
            scroll = 0;
            contentHeight = 0;
            pinned = true;
            anchorId = null;
            SyncModern(true);
            Invalidate();
        }

        protected override void OnResize(EventArgs e) {
            SaveAnchor();
            base.OnResize(e);
            Relayout();
        }

        void Relayout() {
            // WebView2 owns its text layout and resize anchoring. Measuring the same history
            // with GDI here stalls the UI and used to send a second, forced-bottom update.
            if (modern != null) return;
            blocks.Clear();
            if (messages.Count == 0 || Width < 40) { contentHeight = 0; scroll = 0; Invalidate(); return; }
            int maxText = Math.Max(120, Math.Min(520, (int)((Width - 64) * 0.72))) - 28;
            int y = 18;
            ChatMessage? previous = null;
            using (LineMeasure measure = LineMeasure.Open(this))
            for (int i = 0; i < messages.Count; i++) {
                ChatMessage message = messages[i];
                var block = new Block { Message = message };
                if (message.System) {
                    var size = PaintKit.Measure(message.Text, UiFont.Small, Width - 80);
                    int width = Math.Min(Width - 80, Math.Max(size.Width, 40));
                    block.Bubble = new Rectangle((Width - width) / 2, y, width, Math.Max(18, size.Height));
                    y += block.Bubble.Height + 16;
                    blocks.Add(block);
                    previous = null;
                    continue;
                }
                bool grouped = Grouped(previous, message);
                block.ShowSender = !message.Outgoing && !grouped && message.Sender.Length > 0;
                string translated;
                translations.TryGetValue(message.Id, out translated);
                bool hasTranslation = !string.IsNullOrEmpty(translated) && translated != message.Text;
                string error;
                errors.TryGetValue(message.Id, out error);
                TextFormatFlags bodyFlags = PaintKit.Direction(message.Text);
                TextFormatFlags translationFlags = hasTranslation ? PaintKit.Direction(translated) : PaintKit.Wrap;
                var body = PaintKit.Measure(message.Text, MessageFont, maxText, bodyFlags);
                Size translationSize = Size.Empty;
                Size errorSize = Size.Empty;
                if (hasTranslation) {
                    translationSize = PaintKit.Measure(translated, MessageFont, maxText, translationFlags);
                }
                if (!string.IsNullOrEmpty(error)) {
                    errorSize = PaintKit.Measure(error, UiFont.Small, maxText);
                }
                bool link = CanTranslate(message, hasTranslation, error);
                string linkCaption = hasTranslation ? "Retranslate" : "Translate";
                int linkWidth = hasTranslation ? 84 : 70;
                int nameGap = block.ShowSender ? 22 : 0;
                int bubbleWidth = Math.Max(body.Width, translationSize.Width);
                bubbleWidth = Math.Max(bubbleWidth, errorSize.Width);
                bubbleWidth = Math.Min(maxText, Math.Max(link ? (hasTranslation ? 156 : 128) : 96, bubbleWidth)) + 28;
                int textWidth = bubbleWidth - 28;
                body = PaintKit.Measure(message.Text, MessageFont, textWidth, bodyFlags);
                int extra = 26;
                if (hasTranslation) extra += PaintKit.Measure(translated, MessageFont, textWidth, translationFlags).Height + 12;
                if (!string.IsNullOrEmpty(error)) extra += PaintKit.Measure(error, UiFont.Small, textWidth).Height + 8;
                if (link && !string.IsNullOrEmpty(error)) extra += 16;
                int bubbleHeight = 12 + body.Height + extra;
                int gutter = Side + AvatarSize + AvatarGap;
                int x = message.Outgoing ? Width - bubbleWidth - gutter : gutter;
                y += nameGap;
                block.Bubble = new Rectangle(x, y, bubbleWidth, bubbleHeight);
                block.ShowAvatar = !grouped;
                block.Avatar = new Rectangle(message.Outgoing ? x + bubbleWidth + AvatarGap : Side, block.ShowSender ? -20 : 0, AvatarSize, AvatarSize);
                block.Links = LayoutLinks(measure, message.Text, ChatLinks.Find(message.Text, message.Source), textWidth, bodyFlags);
                block.HasTranslate = link;
                block.LinkCaption = linkCaption;
                if (link) block.Translate = new Rectangle(x + 14, y + bubbleHeight - 22, linkWidth, 18);
                y += bubbleHeight + (grouped ? 6 : 12);
                blocks.Add(block);
                previous = message;
            }
            contentHeight = y + 8;
            int shift = Math.Max(0, Height - (y + 8));
            if (shift > 0) {
                for (int i = 0; i < blocks.Count; i++) {
                    blocks[i].Bubble.Y += shift;
                    if (blocks[i].HasTranslate) blocks[i].Translate.Y += shift;
                }
            }
            int max = MaxScroll();
            if (pinned) scroll = max;
            else {
                if (anchorId != null) {
                    var anchor = blocks.Find(b => b.Message.Id == anchorId);
                    if (anchor != null) scroll = anchor.Bubble.Top - anchorOffset;
                }
                scroll = Clamp(scroll);
            }
            anchorId = null;
            Invalidate();
        }

        int MaxScroll() {
            return Math.Max(0, contentHeight - Height);
        }

        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics;
            g.Clear(Palette.Bg);
            if (modern != null) return;
            if (messages.Count == 0) {
                var title = PaintKit.Measure(EmptyTitle, UiFont.BodyStrong, Width - 120);
                var body = PaintKit.Measure(EmptyBody, UiFont.Body, Math.Min(420, Width - 120));
                int top = Math.Max(40, (Height - title.Height - body.Height - 8) / 2);
                int left = 48;
                TextRenderer.DrawText(g, EmptyTitle, UiFont.BodyStrong, new Rectangle(left, top, Width - 96, title.Height + 4), Palette.Ink, PaintKit.Wrap);
                TextRenderer.DrawText(g, EmptyBody, UiFont.Body, new Rectangle(left, top + title.Height + 8, Math.Min(420, Width - 96), body.Height + 8), Palette.Muted, PaintKit.Wrap);
                return;
            }
            for (int i = 0; i < blocks.Count; i++) {
                Block block = blocks[i];
                Rectangle bubble = block.Bubble;
                bubble.Y -= scroll;
                if (bubble.Bottom < -20 || bubble.Top > Height + 24) continue;
                ChatMessage message = block.Message;
                if (message.System) {
                    TextRenderer.DrawText(g, message.Text, UiFont.Small, bubble, Palette.Faint, PaintKit.Wrap | TextFormatFlags.HorizontalCenter);
                    continue;
                }
                if (block.ShowAvatar) DrawAvatar(g, new Rectangle(block.Avatar.X, bubble.Y + block.Avatar.Y, block.Avatar.Width, block.Avatar.Height), message);
                if (block.ShowSender) {
                    var name = new Rectangle(bubble.X + 4, bubble.Y - 18, bubble.Width, 16);
                    PlayerFace? face = FaceOf(message.Sender);
                    TextRenderer.DrawText(g, message.Sender, UiFont.Name, name, face != null && face.Supporter ? SupporterName : Palette.Muted, PaintKit.Single);
                }
                PaintKit.FillRound(g, bubble, 10, message.Outgoing ? Palette.BubbleOut : Palette.BubbleIn);
                PaintKit.StrokeRound(g, bubble, 10, message.Outgoing ? Color.FromArgb(103, 45, 65) : Color.FromArgb(40, 46, 57));
                int textWidth = bubble.Width - 28;
                var bodyRect = new Rectangle(bubble.X + 14, bubble.Y + 10, textWidth, bubble.Height - 20);
                TextRenderer.DrawText(g, message.Text, MessageFont, bodyRect, Palette.Ink, PaintKit.Direction(message.Text));
                DrawLinkLines(g, block, bodyRect);
                var bodySize = PaintKit.Measure(message.Text, MessageFont, textWidth, PaintKit.Direction(message.Text));
                int cursor = bodyRect.Y + bodySize.Height + 8;
                string translated;
                if (translations.TryGetValue(message.Id, out translated) && translated != message.Text) {
                    using (var pen = new Pen(Color.FromArgb(64, 255, 255, 255)))
                        g.DrawLine(pen, bubble.X + 14, cursor, bubble.Right - 14, cursor);
                    cursor += 6;
                    var translationSize = PaintKit.Measure(translated, MessageFont, textWidth, PaintKit.Direction(translated));
                    TextRenderer.DrawText(g, translated, MessageFont, new Rectangle(bubble.X + 14, cursor, textWidth, translationSize.Height + 2), Color.FromArgb(214, 219, 228), PaintKit.Direction(translated));
                    cursor += translationSize.Height + 6;
                }
                string error;
                if (errors.TryGetValue(message.Id, out error) && !string.IsNullOrEmpty(error)) {
                    var errorSize = PaintKit.Measure(error, UiFont.Small, textWidth);
                    TextRenderer.DrawText(g, error, UiFont.Small, new Rectangle(bubble.X + 14, cursor, textWidth, errorSize.Height + 2), Color.FromArgb(254, 205, 211), PaintKit.Wrap);
                }
                string? time = message.Time != null && message.Time.Length >= 5 ? message.Time.Substring(0, 5) : message.Time;
                var timeRect = new Rectangle(bubble.Right - 58, bubble.Bottom - 20, 46, 16);
                TextRenderer.DrawText(g, time, UiFont.Small, timeRect, Color.FromArgb(150, 156, 168), PaintKit.Single | TextFormatFlags.Right);
                if (block.HasTranslate) {
                    var link = block.Translate;
                    link.Y -= scroll;
                    TextRenderer.DrawText(g, block.LinkCaption, UiFont.Small, link, Palette.Muted, PaintKit.Single);
                }
            }
            int max = MaxScroll();
            if (max > 0) {
                int track = Height - 16;
                int thumb = Math.Max(28, track * Height / (Height + max));
                int top = 8 + (track - thumb) * scroll / max;
                PaintKit.FillRound(g, new Rectangle(Width - 8, top, 4, thumb), 2, Color.FromArgb(70, 154, 163, 178));
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e) {
            ScrollBy(e.Delta);
            if (e is HandledMouseEventArgs handled) handled.Handled = true;
        }

        protected override void OnMouseDown(MouseEventArgs e) {
            if (e.Button == MouseButtons.Right) {
                var block = blocks.Find(b => new Rectangle(b.Bubble.X, b.Bubble.Y - scroll, b.Bubble.Width, b.Bubble.Height).Contains(e.Location));
                if (block != null) {
                    var menu = messageMenu ?? (messageMenu = new ContextMenuStrip());
                    menu.Close();
                    while (menu.Items.Count > 0) menu.Items[0].Dispose();
                    menu.Items.Add("Copy message", null, delegate { Clipboard.SetText(block.Message.Text); });
                    if (translations.TryGetValue(block.Message.Id, out string value)) menu.Items.Add("Copy translation", null, delegate { Clipboard.SetText(value); });
                    foreach (var link in ChatLinks.Find(block.Message.Text, block.Message.Source)) { string url = link.Url; menu.Items.Add("Copy link", null, delegate { Clipboard.SetText(url); }); }
                    menu.Items.Add("Translate again with context", null, delegate { TranslateRequested?.Invoke(block.Message); });
                    menu.Items.Add("Translate to…", null, delegate { PickTranslationTarget(block.Message); });
                    menu.Items.Add("Open osu! profile", null, delegate { var face = FaceOf(block.Message.Sender); if (face?.Id > 0) OpenExternal("https://osu.ppy.sh/users/" + face.Id); }); menu.Show(this, e.Location);
                }
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            foreach (var block in blocks) if (block.ShowSender && new Rectangle(block.Bubble.X + 4, block.Bubble.Y - scroll - 18, block.Bubble.Width, 16).Contains(e.Location)) {
                var face = FaceOf(block.Message.Sender); if (face?.Id > 0) OpenExternal("https://osu.ppy.sh/users/" + face.Id); return;
            }
            Focus();
            for (int i = 0; i < blocks.Count; i++) {
                if (!blocks[i].HasTranslate) continue;
                var link = blocks[i].Translate;
                link.Y -= scroll;
                if (link.Contains(e.Location) && TranslateRequested != null) {
                    TranslateRequested(blocks[i].Message);
                    return;
                }
            }
            TextLink? chatLink;
            if (HitLink(e.Location, out chatLink) && chatLink != null) {
                OpenExternal(chatLink.Url);
                return;
            }
            int profileId;
            if (HitAvatar(e.Location, out profileId) && profileId > 0) {
                OpenExternal("https://osu.ppy.sh/users/" + profileId.ToString(CultureInfo.InvariantCulture));
                return;
            }
            int max = MaxScroll();
            if (max > 0 && e.X >= Width - 12) {
                dragging = true;
                int track = Math.Max(1, Height - 16);
                int thumb = Math.Max(28, track * Height / (Height + max));
                int top = 8 + (track - thumb) * scroll / max;
                grab = e.Y >= top && e.Y <= top + thumb ? e.Y - top : thumb / 2;
                DragTo(e.Y);
                Capture = true;
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e) {
            bool overTranslate = blocks.Exists(block => block.HasTranslate && new Rectangle(block.Translate.X, block.Translate.Y - scroll, block.Translate.Width, block.Translate.Height).Contains(e.Location));
            TextLink? chatLink;
            bool overLink = HitLink(e.Location, out chatLink);
            int profileId;
            bool overAvatar = HitAvatar(e.Location, out profileId) && profileId > 0;
            Cursor = overTranslate || overLink || overAvatar || e.X >= Width - 12 ? Cursors.Hand : Cursors.Default;
            string next = overLink && chatLink != null ? chatLink.Url : "";
            if (next != hotUrl) { hotUrl = next; Invalidate(); }
            if (dragging) {
                DragTo(e.Y);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e) {
            dragging = false;
            Capture = false;
            base.OnMouseUp(e);
        }

        public void ScrollBy(int delta) {
            scroll = Clamp(scroll - delta);
            pinned = scroll >= MaxScroll() - 24;
            Invalidate();
        }

        string? anchorId;
        int anchorOffset;
        bool lastShowTranslate;
        readonly Dictionary<string, string> appliedStatuses = new Dictionary<string, string>();

        void RememberStatuses() {
            appliedStatuses.Clear();
            foreach (var message in messages) if (Statuses.TryGetValue(message.Id, out string state)) appliedStatuses[message.Id] = state;
        }

        void SaveAnchor() {
            if (pinned) return;
            var block = blocks.Find(b => b.Bubble.Bottom >= scroll);
            if (block != null) { anchorId = block.Message.Id; anchorOffset = block.Bubble.Top - scroll; }
        }

        void RememberManual() {
            appliedUpgrade = AllowUpgrade;
            appliedManual.Clear();
            if (ManualTranslations == null) return;
            foreach (string id in ManualTranslations) appliedManual.Add(id);
        }

        bool SameManual() {
            HashSet<string> next = ManualTranslations;
            int count = next == null ? 0 : next.Count;
            if (count != appliedManual.Count) return false;
            if (next == null) return true;
            foreach (string id in next) if (!appliedManual.Contains(id)) return false;
            return true;
        }

        bool SameMessages(IReadOnlyList<ChatMessage> next) {
            if (next == null || next.Count != messages.Count) return false;
            for (int i = 0; i < next.Count; i++) {
                var a = next[i]; var b = messages[i];
                if (a.Id != b.Id || a.Text != b.Text || a.Sender != b.Sender || a.Time != b.Time
                    || a.Outgoing != b.Outgoing || a.System != b.System || a.Action != b.Action || a.Source != b.Source) return false;
            }
            return true;
        }

        bool SameValues(Dictionary<string, string> a, Dictionary<string, string> b) {
            foreach (var message in messages) {
                bool before = a.TryGetValue(message.Id, out string previous);
                bool after = b != null && b.TryGetValue(message.Id, out _);
                if (before != after || (before && b != null && b[message.Id] != previous)) return false;
            }
            return true;
        }

        void DragTo(int y) {
            int max = MaxScroll();
            int track = Math.Max(1, Height - 16);
            int thumb = Math.Max(28, track * Height / Math.Max(1, Height + max));
            scroll = Clamp((int)((long)(y - 8 - grab) * max / Math.Max(1, track - thumb)));
            pinned = scroll >= max - 24;
            Invalidate();
        }

        protected override void OnMouseCaptureChanged(EventArgs e) {
            if (!Capture) dragging = false;
            base.OnMouseCaptureChanged(e);
        }

        int Clamp(int value) {
            if (value < 0) return 0;
            int max = MaxScroll();
            return value > max ? max : value;
        }

        PlayerFace? FaceOf(string name) {
            if (Players == null || string.IsNullOrEmpty(name)) return null;
            try { return Players(name); }
            catch { return null; }
        }

        void DrawAvatar(Graphics g, Rectangle rect, ChatMessage message) {
            PlayerFace? face = FaceOf(message.Sender);
            Image? image = face == null ? null : face.Image;
            bool supporter = face != null && face.Supporter;
            GraphicsState state = g.Save();
            try {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (image != null) {
                    using (var path = new GraphicsPath()) {
                        path.AddEllipse(rect);
                        g.SetClip(path);
                        if (ImageAnimator.CanAnimate(image)) ImageAnimator.UpdateFrames(image);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(image, rect);
                    }
                } else {
                    using (var brush = new SolidBrush(Palette.Field)) g.FillEllipse(brush, rect);
                    TextRenderer.DrawText(g, Initial(message.Sender), UiFont.Name, rect, Palette.Ink, PaintKit.Single | TextFormatFlags.HorizontalCenter);
                }
            } catch {
                using (var brush = new SolidBrush(Palette.Field)) g.FillEllipse(brush, rect);
            }
            g.Restore(state);
            if (!supporter) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(SupporterRing, 2f))
                g.DrawEllipse(pen, rect.X + 1, rect.Y + 1, rect.Width - 3, rect.Height - 3);
        }

        void DrawLinkLines(Graphics g, Block block, Rectangle body) {
            if (block.Links == null || block.Links.Count == 0) return;
            SmoothingMode previous = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            for (int i = 0; i < block.Links.Count; i++) {
                TextLink link = block.Links[i];
                bool hot = hotUrl.Length > 0 && link.Url == hotUrl;
                using (var pen = new Pen(hot ? Palette.Accent : Color.FromArgb(170, 186, 196, 210))) {
                    int y = body.Y + link.Bounds.Bottom - 2;
                    g.DrawLine(pen, body.X + link.Bounds.X, y, body.X + link.Bounds.Right, y);
                }
            }
            g.SmoothingMode = previous;
        }

        bool HitLink(Point point, out TextLink? found) {
            found = null;
            for (int i = 0; i < blocks.Count; i++) {
                Block block = blocks[i];
                if (block.HasTranslate) {
                    var translate = block.Translate;
                    translate.Y -= scroll;
                    if (translate.Contains(point)) return false;
                }
                if (block.Links == null) continue;
                int originX = block.Bubble.X + 14;
                int originY = block.Bubble.Y - scroll + 10;
                for (int j = 0; j < block.Links.Count; j++) {
                    TextLink link = block.Links[j];
                    var rect = new Rectangle(originX + link.Bounds.X, originY + link.Bounds.Y, link.Bounds.Width, link.Bounds.Height);
                    if (!rect.Contains(point)) continue;
                    found = link;
                    return true;
                }
            }
            return false;
        }

        bool HitAvatar(Point point, out int id) {
            id = 0;
            for (int i = 0; i < blocks.Count; i++) {
                Block block = blocks[i];
                if (!block.ShowAvatar || block.Message == null) continue;
                var rect = new Rectangle(block.Avatar.X, block.Bubble.Y - scroll + block.Avatar.Y, block.Avatar.Width, block.Avatar.Height);
                if (!rect.Contains(point)) continue;
                PlayerFace? face = FaceOf(block.Message.Sender);
                id = face == null ? 0 : face.Id;
                return true;
            }
            return false;
        }

        void OpenExternal(string url) {
            if (!ChatLinks.CanOpen(url)) return;
            if (Open != null) {
                try { if (Open(url)) return; }
                catch { return; }
            }
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { }
        }

        static string Initial(string name) {
            int i = 0;
            while (i < name.Length && char.IsWhiteSpace(name[i])) i++;
            if (i >= name.Length) return "?";
            if (char.IsHighSurrogate(name[i]) && i + 1 < name.Length) return name.Substring(i, 2);
            return char.ToUpperInvariant(name[i]).ToString();
        }

        // MeasureText on .NET Framework adds glyph padding that DrawText does not draw.
        // GDI advances of the same line match the glyphs in the bubble, so the underline sits on the link.
        List<TextLink> LayoutLinks(LineMeasure measure, string text, List<ChatLinks.Span> spans, int width, TextFormatFlags flags) {
            var links = new List<TextLink>();
            if (measure == null || spans == null || spans.Count == 0 || string.IsNullOrEmpty(text) || width <= 0) return links;
            bool rightToLeft = (flags & TextFormatFlags.RightToLeft) != 0;
            int lineHeight = measure.LineHeight;
            if (lineHeight < 1) lineHeight = MessageFont.Height;
            int limit = PaintKit.Measure(text, MessageFont, width, flags).Height;
            if (limit < lineHeight) limit = lineHeight;
            int y = 0;
            int index = 0;
            while (index < text.Length && y < limit) {
                if (text[index] == '\r') { index++; continue; }
                if (text[index] == '\n') { y += lineHeight; index++; continue; }
                int end = TakeLine(measure, text, index, width);
                PlaceLine(measure, text, spans, links, index, end, y, lineHeight, width, rightToLeft);
                y += lineHeight;
                if (end < text.Length && text[end] == ' ') end++;
                index = end;
            }
            return links;
        }

        static int TakeLine(LineMeasure measure, string text, int start, int width) {
            int index = start;
            int last = start;
            while (index < text.Length && text[index] != '\n' && text[index] != '\r') {
                int next = index + 1;
                if (char.IsWhiteSpace(text[index])) {
                    while (next < text.Length && char.IsWhiteSpace(text[next]) && text[next] != '\n' && text[next] != '\r') next++;
                } else {
                    while (next < text.Length && !char.IsWhiteSpace(text[next]) && text[next] != '\n' && text[next] != '\r') next++;
                }
                if (measure.Advance(text.Substring(start, next - start)) <= width) {
                    last = next;
                    index = next;
                    continue;
                }
                if (last > start) return last;
                int fit = index + 1;
                while (fit < next && measure.Advance(text.Substring(start, fit - start + 1)) <= width) fit++;
                if (fit < text.Length && char.IsLowSurrogate(text[fit]) && fit > start + 1) fit--;
                return fit;
            }
            return index;
        }

        static void PlaceLine(LineMeasure measure, string text, List<ChatLinks.Span> spans, List<TextLink> links, int start, int end, int y, int lineHeight, int width, bool rightToLeft) {
            if (end <= start) return;
            for (int i = 0; i < spans.Count; i++) {
                ChatLinks.Span span = spans[i];
                int from = Math.Max(start, span.Index);
                int to = Math.Min(end, span.Index + span.Length);
                if (from >= to) continue;
                int left = from == start ? 0 : measure.Advance(text.Substring(start, from - start));
                int right = measure.Advance(text.Substring(start, to - start));
                if (right <= left) right = left + 1;
                if (rightToLeft) {
                    int visualLeft = Math.Max(0, width - right);
                    int visualRight = Math.Max(visualLeft + 1, width - left);
                    left = visualLeft;
                    right = visualRight;
                }
                links.Add(new TextLink { Bounds = new Rectangle(left, y, right - left, lineHeight), Url = span.Url });
            }
        }

        sealed class LineMeasure : IDisposable {
            readonly Graphics graphics;
            readonly IntPtr dc;
            readonly IntPtr font;
            readonly IntPtr previous;
            public readonly int LineHeight;

            LineMeasure(Graphics graphics, IntPtr dc, IntPtr font, IntPtr previous, int lineHeight) {
                this.graphics = graphics;
                this.dc = dc;
                this.font = font;
                this.previous = previous;
                LineHeight = lineHeight;
            }

            public static LineMeasure Open(Control control) {
                Graphics graphics = control.CreateGraphics();
                IntPtr dc = graphics.GetHdc();
                Font face = control is TranscriptView transcript ? transcript.MessageFont : UiFont.Message;
                IntPtr font = face.ToHfont();
                IntPtr previous = SelectObject(dc, font);
                TextMetric metric;
                int height = GetTextMetrics(dc, out metric) && metric.Height > 0 ? metric.Height : face.Height;
                return new LineMeasure(graphics, dc, font, previous, height);
            }

            public int Advance(string text) {
                if (string.IsNullOrEmpty(text)) return 0;
                Size size;
                if (!GetTextExtentPoint32(dc, text, text.Length, out size)) return 0;
                return Math.Max(0, size.Width);
            }

            public void Dispose() {
                SelectObject(dc, previous);
                DeleteObject(font);
                graphics.ReleaseHdc(dc);
                graphics.Dispose();
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct TextMetric {
            public int Height;
            public int Ascent;
            public int Descent;
            public int InternalLeading;
            public int ExternalLeading;
            public int AveCharWidth;
            public int MaxCharWidth;
            public int Weight;
            public int Overhang;
            public int DigitizedAspectX;
            public int DigitizedAspectY;
            public char FirstChar;
            public char LastChar;
            public char DefaultChar;
            public char BreakChar;
            public byte Italic;
            public byte Underlined;
            public byte StruckOut;
            public byte PitchAndFamily;
            public byte CharsetByte;
        }

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        static extern bool GetTextExtentPoint32(IntPtr dc, string text, int length, out Size size);

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        static extern bool GetTextMetrics(IntPtr dc, out TextMetric metric);

        [DllImport("gdi32.dll")]
        static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);

        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr obj);
    }
}
