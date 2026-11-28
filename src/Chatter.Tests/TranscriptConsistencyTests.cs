using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using Chatter.App;

namespace Chatter.Tests {
    static class TranscriptConsistencyTests {
        static object Get(object value, string name) => value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(value);
        static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        internal static void Run() {
            using (var view = new TranscriptView { Size = new Size(700, 300), AllowUpgrade = true }) {
                var handle = view.Handle;
                var messages = new List<ChatMessage> {
                    new ChatMessage("plain", "Fixture", "Incoming message", "12:00:00", false, false),
                    new ChatMessage("auto", "Fixture", "Automatic translation", "12:00:01", false, false),
                    new ChatMessage("manual", "Fixture", "Manual translation", "12:00:02", false, false),
                    new ChatMessage("own", "You", "Outgoing message", "12:00:03", true, false)
                };
                view.ManualTranslations.Add("manual");
                var translations = new Dictionary<string, string> { ["auto"] = "Translated automatically", ["manual"] = "Translated manually" };
                view.UseModern(false, 11); view.SetMessages(messages, translations, new Dictionary<string, string>(), true);
                int small = (int)Get(view, "contentHeight");
                foreach (var block in (IList)Get(view, "blocks")) {
                    string id = ((ChatMessage)Get(block, "Message")).Id;
                    Check((bool)Get(block, "HasTranslate") == (id == "plain" || id == "auto"), "Wrong manual translation action for " + id);
                    if (id == "auto") Check(!(bool)Get(block, "ShowSender"), "Consecutive sender was not grouped");
                }
                view.UseModern(false, 24);
                Check((int)Get(view, "contentHeight") > small, "Text-size setting was ignored by fallback");
                Check(view.VisibleMessageIds().Count > 0, "Font change removed the visible history");
                Check(((Font)typeof(TranscriptView).GetProperty("MessageFont", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(view)).SizeInPoints == 18f, "Fallback font does not match 24 CSS pixels");
            }
        }
    }
}
