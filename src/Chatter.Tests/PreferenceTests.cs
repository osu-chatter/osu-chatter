using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Chatter;
using Chatter.App;

namespace Chatter.Tests {
    static class PreferenceTests {
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static object Get(object target, string name) => target.GetType().GetField(name, Members).GetValue(target);
        static void Call(object target, string name) => target.GetType().GetMethod(name, Members).Invoke(target, null);
        static void Check(bool condition, string label) { if (!condition) throw new InvalidOperationException(label); }
        public static void DeepLProtocol() {
            foreach (string endpoint in new[] { Translator.DeepLFree, Translator.DeepLPro }) {
                foreach (var example in new[] { (200, "auto"), (200, "en"), (403, "auto"), (429, "auto"), (456, "auto") }) {
                    int status = example.Item1;
                    string source = example.Item2;
                    using (var listener = new HttpListener()) {
                        listener.Prefixes.Add("http://127.0.0.1:17322/");
                        listener.Start();
                        Exception? serverFailure = null;
                        string requestBody = "", authorization = "", method = "";
                        var server = new Thread(() => {
                            try {
                                var context = listener.GetContext();
                                using (var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8)) {
                                    requestBody = reader.ReadToEnd();
                                    authorization = context.Request.Headers["Authorization"];
                                    method = context.Request.HttpMethod;
                                }
                                context.Response.StatusCode = status;
                                byte[] response = Encoding.UTF8.GetBytes(status == 200 ? "{\"translations\":[{\"detected_source_language\":\"RU\",\"text\":\"Hello 👋\"}]}" : "{\"message\":\"fixture-test-key should never appear in the error\"}");
                                context.Response.ContentType = "application/json";
                                context.Response.ContentLength64 = response.Length;
                                context.Response.OutputStream.Write(response, 0, response.Length);
                                context.Response.Close();
                            } catch (Exception ex) { serverFailure = ex; }
                        }) { IsBackground = true };
                        server.Start();
                        int calls = 0;
                        using (var translator = new Translator(url => {
                            calls++;
                            Check(url == (endpoint == Translator.DeepLFree ? "https://api-free.deepl.com/v2/translate" : "https://api.deepl.com/v2/translate"), "plan endpoint");
                            return (HttpWebRequest)WebRequest.Create("http://127.0.0.1:17322/v2/translate");
                        })) {
                            try {
                                string result = translator.Translate(new TranslationRequest { Endpoint = endpoint, ApiKey = "fixture-test-key", Text = "Привет 👋", Source = source, Target = source == "auto" ? "en" : "ru" });
                                Check(status == 200 && result == "Hello 👋", "DeepL response");
                            } catch (InvalidOperationException ex) {
                                Check(status != 200 && ex.Message == Translator.DeepLError(status), "DeepL error mapping");
                                Check(!ex.Message.Contains("fixture-test-key"), "error leaked credentials");
                            }
                        }
                        Check(server.Join(5000), "server did not finish");
                        if (serverFailure != null) throw serverFailure;
                        Check(calls == 1, "translation retried");
                        var json = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(requestBody);
                        Check(authorization == "DeepL-Auth-Key fixture-test-key", "authorization header");
                        Check(!requestBody.Contains("fixture-test-key"), "key leaked in body");
                        Check(method == "POST", "request method");
                        Check(((System.Collections.IList)json["text"])[0].Equals("Привет 👋"), "UTF-8 input");
                        Check(json["target_lang"].Equals(source == "auto" ? "EN-US" : "RU"), "target language mapping");
                        Check(source == "auto" ? !json.ContainsKey("source_lang") : json["source_lang"].Equals("EN"), "source language mapping");
                    }
                }
            }
            Check(Translator.DeepLLanguage("pt", true) == "PT-PT" && Translator.DeepLLanguage("en", false) == "EN" && Translator.DeepLLanguage("ko", true) == "KO", "language codes");
            Check(Translator.DeepLLanguage("he", true) == "HE" && Translator.DeepLLanguage("ar", false) == "AR" && Translator.DeepLLanguage("tr", true) == "TR", "hebrew arabic turkish codes");
            foreach (var invalid in new[] { "null", "{}", "{\"translations\":[]}", "{\"translations\":[{\"text\":null}]}" })
                Check(Translator.DeepLText(invalid) == null, "invalid response accepted");
            foreach (string key in new[] { "", "  ", "bad\r\nkey" }) {
                try { new TranslationRequest { Endpoint = Translator.DeepLFree, ApiKey = key, Source = "en", Target = "pl", Text = "Hello" }.Validate(); throw new Exception("missing key accepted"); }
                catch (InvalidOperationException) { }
            }
        }
        public static void Persistence() {
            string directory = Path.Combine(Path.GetTempPath(), "chatter-preferences-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "settings.json");
            try {
                Check(!PreferencesStore.TryLoad(out _, path), "missing preferences");
                var source = new AppPreferences { Endpoint = Translator.DeepLPro, ApiKey = "fixture-test-key", IncomingLanguage = "pl", OutgoingLanguage = "ko", AutoTranslateIncoming = false, StartReading = false, ShowGameOverlay = true, TranslateGameChat = true };
                PreferencesStore.Save(source, path);
                Check(!File.ReadAllText(path).Contains(source.ApiKey), "plaintext key on disk");
                Check(PreferencesStore.TryLoad(out var loaded, path), "preferences read");
                Check(loaded.ApiKey == source.ApiKey && loaded.Endpoint == source.Endpoint && loaded.IncomingLanguage == "pl" && loaded.OutgoingLanguage == "ko" && loaded.OutgoingSource == "en" && !loaded.AutoTranslateIncoming && !loaded.StartReading, "preferences roundtrip");
                Check(loaded.ShowGameOverlay && loaded.TranslateGameChat, "game display settings did not persist");
                Check(!new AppPreferences().TranslateGameChat, "native display must start disabled");
                source.OutgoingSource = "de";
                PreferencesStore.Save(source, path);
                Check(PreferencesStore.TryLoad(out loaded, path) && loaded.OutgoingSource == "de", "write language roundtrip");
                source.OutgoingSource = "en";
                source.Endpoint = ChatRules.LocalTranslator;
                PreferencesStore.Save(source, path);
                Check(PreferencesStore.TryLoad(out loaded, path) && loaded.ApiKey == "", "local retained cloud key");
                File.WriteAllText(path, "{broken");
                Check(!PreferencesStore.TryLoad(out _, path), "corrupt settings accepted");
                source.Endpoint = Translator.DeepLFree;
                PreferencesStore.Save(source, path);
                var values = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(path));
                values["encryptedKey"] = "invalid";
                File.WriteAllText(path, new JavaScriptSerializer().Serialize(values));
                Check(!PreferencesStore.TryLoad(out _, path), "invalid key accepted");
                File.WriteAllText(path, "{\"version\":1,\"endpoint\":\"local\",\"encryptedKey\":\"\",\"incomingLanguage\":\"en\",\"outgoingLanguage\":\"channel\",\"autoTranslateIncoming\":true,\"startReading\":true}");
                Check(PreferencesStore.TryLoad(out loaded, path) && loaded.Endpoint == ChatRules.LocalTranslator && loaded.ManualEndpoint == "" && loaded.OutgoingSource == "en" && loaded.Channels.Count == 0 && !loaded.TranslateGameChat, "version 1 settings");
                source = new AppPreferences {
                    Endpoint = "https://libre.example/translate", ApiKey = "libre-key", ManualEndpoint = Translator.DeepLFree, ManualApiKey = "manual-secret",
                    IncomingLanguage = "en", OutgoingLanguage = "channel", AutoTranslateIncoming = true
                };
                Check(source.Remember(new ChannelPreference { Name = "#osu", IncomingLanguage = "pl", OutgoingLanguage = "ja", OutgoingSource = "de", AutoTranslate = false }), "channel saved");
                Check(source.Remember(new ChannelPreference { Name = "игрок", IncomingLanguage = "ru", AutoTranslate = true }), "unicode channel");
                PreferencesStore.Save(source, path);
                string disk = File.ReadAllText(path);
                Check(!disk.Contains("libre-key") && !disk.Contains("manual-secret"), "manual key on disk");
                Check(PreferencesStore.TryLoad(out loaded, path), "dual providers read");
                Check(loaded.Endpoint == source.Endpoint && loaded.ApiKey == "libre-key" && loaded.ManualEndpoint == Translator.DeepLFree && loaded.ManualApiKey == "manual-secret", "provider roundtrip");
                var osu = loaded.FindChannel("#osu");
                var player = loaded.FindChannel("игрок");
                Check(osu != null && osu.IncomingLanguage == "pl" && osu.OutgoingLanguage == "ja" && osu.OutgoingSource == "de" && osu.AutoTranslate == false, "osu channel roundtrip");
                Check(player != null && player.IncomingLanguage == "ru" && player.AutoTranslate == true && player.OutgoingLanguage == "" && player.OutgoingSource == "", "player channel roundtrip");
                Check(!source.Remember(new ChannelPreference { Name = "#bad", OutgoingSource = "zz" }), "invalid write language");
                var rows = (System.Collections.ArrayList)new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(disk)["channels"];
                rows.Add(new Dictionary<string, object> { { "name", "bad\nname" }, { "incoming", "nope" } });
                var document = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(disk);
                document["channels"] = rows;
                File.WriteAllText(path, new JavaScriptSerializer().Serialize(document));
                Check(PreferencesStore.TryLoad(out loaded, path) && loaded.FindChannel("#osu") != null && loaded.FindChannel("bad\nname") == null, "invalid channel rejected the file");
                loaded.OutgoingSource = "zz";
                try { PreferencesStore.Save(loaded, path); Check(false, "invalid write language saved"); }
                catch (InvalidOperationException) { }
                var crowded = new AppPreferences();
                for (int i = 0; i < AppPreferences.MaxChannels + 1; i++)
                    Check(crowded.Remember(new ChannelPreference { Name = "#c" + i }), "remember channel");
                Check(crowded.Channels.Count == AppPreferences.MaxChannels && crowded.FindChannel("#c0") == null && crowded.FindChannel("#c" + AppPreferences.MaxChannels) != null, "oldest conversation dropped");
                Check(!crowded.Remember(new ChannelPreference { Name = "bad\rname" }), "invalid conversation name");
            } finally { File.Delete(path); Directory.Delete(directory); }
        }
        public static void Setup() {
            SettingsView View(SetupForm setup) => (SettingsView)Get(setup, "settingsView");
            T Field<T>(SetupForm setup, string name) where T : Control => SetupForm.Descendants(setup).OfType<T>().First(c => c.Name == name || c.AccessibleName == name);
            using (var setup = new SetupForm(new AppPreferences(), true, false)) {
                var provider = Field<SettingsPicker>(setup, "Automatic provider");
                var automatic = Field<SwitchBox>(setup, "Automatic translation");
                var key = Field<TextBox>(setup, "API key");
                Check(provider.SelectedIndex == 0 && automatic.On, "initial defaults");
                provider.SelectedIndex = 2;
                Check(!automatic.On, "cloud started bulk translation by default");
                Check(!View(setup).SaveChanges() && setup.Result == null, "empty DeepL key saved");
                key.Text = "fixture-test-key"; provider.SelectedIndex = 3;
                Check(key.Text.Length > 0, "Free/Pro switch cleared the key");
                provider.SelectedIndex = 4;
                Check(key.Text.Length == 0, "cloud key carried to another service");
                provider.SelectedIndex = 2; key.Text = "fixture-test-key";
                Field<SettingsPicker>(setup, "Read messages in").SelectedIndex = 1;
                Check(View(setup).SaveChanges() && setup.Result?.Endpoint == Translator.DeepLFree && setup.Result.IncomingLanguage == "pl" && !setup.Result.AutoTranslateIncoming, "setup choices");
            }
            var current = new AppPreferences {
                Endpoint = "https://libre.example/translate", ApiKey = "libre-key", ManualEndpoint = Translator.DeepLFree, ManualApiKey = "deepl-key",
                IncomingLanguage = "en", OutgoingLanguage = "channel", OutgoingSource = "de", AutoTranslateIncoming = true, ShowGameOverlay = true, TranslateGameChat = true
            };
            current.Remember(new ChannelPreference { Name = "#osu", IncomingLanguage = "pl", OutgoingLanguage = "ja", OutgoingSource = "fr", AutoTranslate = false });
            using (var setup = new SetupForm(current, false, false)) {
                Check(Field<SwitchBox>(setup, "Automatic translation").On, "saved automatic preference lost");
                Check(Field<SettingsPicker>(setup, "Language you write in").Text == "German", "writing language lost");
                Check(Field<SettingsPicker>(setup, "Automatic provider").Text == "LibreTranslate", "automatic provider lost");
                var manual = Field<SettingsPicker>(setup, "Manual provider");
                var key = Field<TextBox>(setup, "Manual API key");
                Check(key.Text == "deepl-key", "manual key lost"); manual.SelectedIndex = 4;
                Check(key.Text == "deepl-key", "manual Free/Pro switch cleared key"); manual.SelectedIndex = 5;
                Check(key.Text == "", "manual key carried to another provider"); manual.SelectedIndex = 3;
                Check(View(setup).SaveChanges(), "saved provider choices rejected");
                Check(setup.Result?.Endpoint == current.Endpoint && setup.Result.ApiKey == "libre-key" && setup.Result.ManualApiKey == "deepl-key", "credentials lost");
                Check(setup.Result?.ShowGameOverlay == true && setup.Result.TranslateGameChat, "display settings lost");
                var kept = setup.Result?.FindChannel("#osu");
                Check(kept?.IncomingLanguage == "pl" && kept.OutgoingLanguage == "ja" && kept.OutgoingSource == "fr" && kept.AutoTranslate == false, "conversation settings lost");
            }
            using (var setup = new SetupForm(new AppPreferences(), true, false)) {
                Field<SettingsPicker>(setup, "Automatic provider").SelectedIndex = 5;
                Field<TextBox>(setup, "Chat API endpoint").Text = "http://127.0.0.1:9999/v1/chat/completions";
                Field<TextBox>(setup, "Chat API model").Text = "fixture-model";
                Check(View(setup).SaveChanges(), "Chat API setup rejected");
                Check(setup.Result?.Endpoint == Translator.ChatApi && setup.Result.Experience.ChatModel == "fixture-model" && setup.Result.Experience.ChatEndpoint.Contains(":9999/"), "Chat API configuration was not saved");
            }
            using (var main = new MainForm(new AppPreferences { Endpoint = Translator.DeepLFree, ApiKey = "fixture-test-key", AutoTranslateIncoming = false, StartReading = false, OutgoingLanguage = "pl" })) {
                var handle = main.Handle;
                main.GetType().GetMethod("OnShown", Members).Invoke(main, new object[] { EventArgs.Empty });
                Check(!(bool)Get(main, "preparingTranslator") && !(bool)Get(main, "reading"), "startup preference ignored");
                Check((string)main.GetType().GetMethod("OutgoingLanguage", Members).Invoke(main, null) == "pl", "outgoing preference ignored");
            }
        }
        public static void Channels() {
            var prefs = new AppPreferences {
                Endpoint = "https://libre.example/translate", ApiKey = "libre-key", ManualEndpoint = Translator.DeepLFree, ManualApiKey = "deepl-key",
                IncomingLanguage = "en", OutgoingLanguage = "channel", AutoTranslateIncoming = true
            };
            var request = new TranslationRequest { Text = "hello", Source = "en", Target = "pl" };
            prefs.ApplyProvider(request, false);
            Check(request.Endpoint == prefs.Endpoint && request.ApiKey == "libre-key", "automatic provider");
            prefs.ApplyProvider(request, true);
            Check(request.Endpoint == Translator.DeepLFree && request.ApiKey == "deepl-key", "manual provider");
            prefs.ManualEndpoint = "";
            prefs.ApplyProvider(request, true);
            Check(request.Endpoint == prefs.Endpoint, "manual falls back to automatic");
            prefs.ManualEndpoint = Translator.DeepLFree;
            Check(prefs.HasDistinctManualProvider && prefs.ProviderSummary().Contains("Translate button") && prefs.ProviderSummary().Contains("DeepL API Free"), "provider summary");
            prefs.Remember(new ChannelPreference { Name = "#osu", IncomingLanguage = "pl", OutgoingLanguage = "ja", AutoTranslate = false });
            using (var main = new MainForm(prefs) { DemoMode = true }) {
                var handle = main.Handle;
                Call(main, "ApplyPreferences");
                Check(prefs.ProviderSummary().Contains("LibreTranslate") && prefs.ProviderSummary().Contains("Translate button"), "provider summary");
                Invoke(main, "Select", "#osu");
                Check(Incoming(main) == "Polish", "channel incoming");
                Check(Caption(main, "languageButton") == "Japanese", "channel outgoing");
                Check(On(main) == false, "channel auto");
                Invoke(main, "Select", "#russian");
                Check(Incoming(main) == "English", "default incoming");
                Check(Caption(main, "languageButton") == "Russian", "default outgoing");
                Check(On(main), "default auto");
                main.OpenSettings();
                var channelSettings = (SettingsView)Get(main, "settingsView");
                var choices = SetupForm.Descendants(channelSettings).OfType<SettingsPicker>().ToList();
                var incoming = choices.First(c => c.Name == "Read this conversation in"); incoming.SelectedIndex = incoming.Items.IndexOf("German");
                choices.First(c => c.Name == "Automatic translation").SelectedIndex = 2;
                Check(channelSettings.SaveChanges(), "conversation settings rejected");
                Invoke(main, "CloseEmbeddedSettings", true);
                Invoke(main, "SetOutgoing", "ko");
                Invoke(main, "SetOutgoingSource", "fr");
                Invoke(main, "Select", "#osu");
                Check(Incoming(main) == "Polish" && On(main) == false && Caption(main, "fromButton") == "English" && Caption(main, "languageButton") == "Japanese", "first channel preserved");
                Invoke(main, "Select", "#russian");
                Check(Incoming(main) == "German" && Caption(main, "fromButton") == "French" && Caption(main, "languageButton") == "Korean" && On(main) == false, "edits preserved");
                var stored = ((AppPreferences)Get(main, "preferences")).FindChannel("#russian");
                Check(stored != null && stored.IncomingLanguage == "de" && stored.OutgoingLanguage == "ko" && stored.OutgoingSource == "fr" && stored.AutoTranslate == false, "channel record");
                var original = ((AppPreferences)Get(main, "preferences")).FindChannel("#osu");
                Check(original != null && original.IncomingLanguage == "pl" && original.OutgoingLanguage == "ja" && original.AutoTranslate == false, "other channel record");
                Invoke(main, "Select", "#hebrew");
                var input = (TextBox)Get(Get(main, "draft"), "Input");
                var preview = (Label)Get(main, "preview");
                Check(Caption(main, "fromButton") == "English" && Caption(main, "languageButton") == "Hebrew" && input.RightToLeft == RightToLeft.No && preview.RightToLeft == RightToLeft.Yes, "english writing in a hebrew channel");
                Invoke(main, "SetOutgoingSource", "he");
                Check(Caption(main, "fromButton") == "Hebrew" && input.RightToLeft == RightToLeft.Yes, "hebrew writing direction");
                Invoke(main, "SetOutgoingSource", "tr");
                Check(Caption(main, "fromButton") == "Turkish" && input.RightToLeft == RightToLeft.No, "turkish writing direction");
                Invoke(main, "SetOutgoingSource", "ar");
                Check(Caption(main, "fromButton") == "Arabic" && input.RightToLeft == RightToLeft.Yes, "arabic writing direction");
                Invoke(main, "SwapLanguages");
                Check(Caption(main, "fromButton") == "Hebrew" && Caption(main, "languageButton") == "Arabic" && input.RightToLeft == RightToLeft.Yes && preview.RightToLeft == RightToLeft.Yes, "swap exchanges languages");
                var swapped = ((AppPreferences)Get(main, "preferences")).FindChannel("#hebrew");
                Check(swapped != null && swapped.OutgoingSource == "he" && swapped.OutgoingLanguage == "ar", "swapped record");
                var draft = (TranslationRequest)Invoke(main, "DraftRequest", "hello");
                Check(draft.Source == "he" && draft.Target == "ar", "draft uses the swapped pair");
                Invoke(main, "Select", "#russian");
                Check(Caption(main, "fromButton") == "French" && Caption(main, "languageButton") == "Korean", "swap left the other channel");
                main.Size = main.MinimumSize;
                Call(main, "OpenSettings");
                var from = (Control)Get(main, "fromButton");
                var swap = (Control)Get(main, "swapButton");
                var to = (Control)Get(main, "languageButton");
                var previewButton = (Control)Get(main, "previewButton");
                var send = (Control)Get(main, "send");
                Check(from.Right <= swap.Left && swap.Right <= to.Left && to.Right <= previewButton.Left && previewButton.Right <= send.Left, "swap sits between languages");
                Check(from.Top == swap.Top && swap.Top == to.Top && from.Height == 34 && swap.Width == 34, "language row aligned");
                Check(from.Left >= 8 && send.Right <= send.Parent.ClientSize.Width, "language row fits");
                var fromLabel = (Control)Get(main, "fromCaption");
                var toLabel = (Control)Get(main, "toCaption");
                Check(fromLabel.Text == "From" && toLabel.Text == "To" && fromLabel.Bottom <= from.Top && toLabel.Left == to.Left, "from and to captions");
                main.OpenSettingsPage("In-game chat");
                var gameSettings = (SettingsView)Get(main, "settingsView");
                var native = SetupForm.Descendants(gameSettings).OfType<SwitchBox>().First(c => c.AccessibleName == "Translate incoming messages in osu!");
                Click(native); Check(gameSettings.SaveChanges(), "native setting rejected");
                Check(((AppPreferences)Get(main, "preferences")).TranslateGameChat, "native mode enabled");
                Check(!((AppPreferences)Get(main, "preferences")).ShowGameOverlay, "native mode changed overlay preference");
                Click(native); Check(gameSettings.SaveChanges(), "native disable rejected");
                Check(!((AppPreferences)Get(main, "preferences")).TranslateGameChat, "native mode disabled");
            }
        }
        static string Caption(object main, string field) {
            object button = Get(main, field);
            return (string)button.GetType().GetProperty("Caption").GetValue(button, null);
        }
        static string Incoming(object main) => ChatRules.LanguageNames[Array.IndexOf(ChatRules.Languages, (string)Invoke(main, "IncomingLanguage"))];
        static bool On(object main) => (bool)Invoke(main, "ChannelAutoTranslate", (string)Get(main, "selected"));
        static void Click(object control) {
            control.GetType().GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(EventArgs) }, null).Invoke(control, new object[] { EventArgs.Empty });
        }
        static object Invoke(object target, string name, params object[] args) {
            var types = new Type[args.Length];
            for (int i = 0; i < args.Length; i++) types[i] = args[i] == null ? typeof(object) : args[i].GetType();
            var method = target.GetType().GetMethod(name, Members, null, types, null);
            if (method == null) throw new MissingMethodException(name);
            return method.Invoke(target, args);
        }
    }
}
