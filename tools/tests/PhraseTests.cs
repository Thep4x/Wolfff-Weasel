using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace RimeBar
{
    // Compiled only by build.ps1 -Test, into a disposable directory.
    public partial class ManagerWindow
    {
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        [STAThread]
        public static int Main()
        {
            string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Path.GetRandomFileName());
            Directory.CreateDirectory(folder);
            string phrases = Path.Combine(folder, "my_phrases.txt");
            string defaults = Path.Combine(folder, "default.custom.yaml");
            string ice = Path.Combine(folder, "rime_ice.custom.yaml");
            try
            {
                typeof(RimePaths).GetField("_cachedUserDir", BindingFlags.Static | BindingFlags.NonPublic)
                    .SetValue(null, folder);
                Check(RimePaths.GetPhrasesFile() == phrases && !File.Exists(phrases), "isolated files");
                TestImport();
                TestSparsePositions();
                TestShortcut(folder);
                TestYamlHotkeys(folder);
                TestInputConfigExtended(folder);
                TestSceneStore();
                TestSkinsStyleKaomojiAndBackup(folder);
                TestPhrasePosFilterPatch(folder);
                File.WriteAllText(phrases, "# wolfff-item\tWork\tab\tB\nA\tab\t40\nB\tab\t10\nC\tc\t8\n");
                const string source = "patch:\r\n  \"switcher/hotkeys\":\r\n    - F4\r\n    - Alt+grave\r\n  unrelated: true\r\n";
                File.WriteAllText(defaults, source);
                File.WriteAllText(ice, "patch:\n  \"switches/@next\":\n    name: kaomoji\n    reset: 1\n");
                File.WriteAllText(Path.Combine(folder, "rime_ice.schema.yaml"), TestSchemaSwitches);
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var window = new ManagerWindow(null) { WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -20000, Top = -20000, ShowInTaskbar = false, ShowActivated = false, Width = 800 };
                window.Show();
                window.TestEditor(phrases);
                window.TestInputAndScenes();
                Check(window._input.CanEditHotkeys && !window._input.AlternateMenu, "legacy F4");
                window._alternateMenu.IsChecked = true;
                window.InputChanged(null);
                window.SaveDirtyFiles();
                Check(File.ReadAllText(defaults).Contains("    - Control+grave\r\n    - F4"), "add menu key");
                window._alternateMenu.IsChecked = false;
                window.InputChanged(null);
                window.SaveDirtyFiles();
                Check(!File.ReadAllText(defaults).Contains("Control+grave"), "restore bindings");
                Check(!window.IsAnyDirty, "clean after save");
                window.Close();
                app.Shutdown();
                Console.WriteLine("Phrase and shortcut tests passed.");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        private static void TestShortcut(string folder)
        {
            string lnk = Path.Combine(folder, "Wolfff 设置.lnk");
            RimePaths.WriteManagerShortcut(lnk);
            Check(File.Exists(lnk), "shortcut created");
            object shellObj = null, linkObj = null;
            try
            {
                shellObj = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
                dynamic shell = shellObj;
                linkObj = shell.CreateShortcut(lnk);
                dynamic link = linkObj;
                Check(string.Equals((string)link.TargetPath, Assembly.GetExecutingAssembly().Location, StringComparison.OrdinalIgnoreCase), "shortcut target");
                Check((string)link.Arguments == "--manager", "shortcut args");
                Check(string.Equals((string)link.Hotkey, "Alt+Ctrl+Shift+W", StringComparison.OrdinalIgnoreCase), "shortcut hotkey");
            }
            finally
            {
                if (linkObj != null && Marshal.IsComObject(linkObj)) Marshal.FinalReleaseComObject(linkObj);
                if (shellObj != null && Marshal.IsComObject(shellObj)) Marshal.FinalReleaseComObject(shellObj);
            }
        }

        private static void TestYamlHotkeys(string folder)
        {
            string sub = Path.Combine(folder, "yaml");
            Directory.CreateDirectory(sub);
            string dPath = Path.Combine(sub, "default.custom.yaml");
            string iPath = Path.Combine(sub, "rime_ice.custom.yaml");
            File.WriteAllText(iPath, "patch:\n");

            // 2-space list indent preserved on add & remove
            const string twoSpace = "patch:\n  \"switcher/hotkeys\":\n  - F4\n  \"switcher/fold_options\": false\n";
            File.WriteAllText(dPath, twoSpace);
            var cfg = new InputConfig(sub);
            Check(cfg.CanEditHotkeys && !cfg.AlternateMenu, "two-space hotkeys");
            string updated = null;
            cfg.PrepareChanges(cfg.Profile, true, false,
                delegate(ConfigFile f, string text) { updated = text; });
            Check(updated == twoSpace.Replace("  - F4", "  - Control+grave\n  - F4"), "add two-space hotkey");
            File.WriteAllText(dPath, updated);
            cfg = new InputConfig(sub);
            Check(cfg.CanEditHotkeys && cfg.AlternateMenu, "reload two-space hotkeys");
            cfg.PrepareChanges(cfg.Profile, false, false,
                delegate(ConfigFile f, string text) { updated = text; });
            Check(updated == twoSpace, "restore two-space hotkey");

            // Leading comment under switcher/hotkeys preserved
            const string withComment = "patch:\n  \"switcher/hotkeys\":\n    # keep F4\n    - F4\n";
            File.WriteAllText(dPath, withComment);
            cfg = new InputConfig(sub);
            Check(cfg.CanEditHotkeys && !cfg.AlternateMenu, "commented hotkeys");
            cfg.PrepareChanges(cfg.Profile, true, false,
                delegate(ConfigFile f, string text) { updated = text; });
            Check(updated == withComment.Replace("    - F4", "    - Control+grave\n    - F4"), "add commented hotkey");
            File.WriteAllText(dPath, updated);
            cfg = new InputConfig(sub);
            cfg.PrepareChanges(cfg.Profile, false, false,
                delegate(ConfigFile f, string text) { updated = text; });
            Check(updated == withComment, "restore commented hotkey");

            // Inline flow sequence safely rejected
            File.WriteAllText(dPath, "patch:\n  \"switcher/hotkeys\": [F4]\n");
            Check(!new InputConfig(sub).CanEditHotkeys, "reject inline array");
        }

        private const string TestSchemaSwitches =
            "switches:\n" +
            "  - name: ascii_mode\n" +
            "  - name: ascii_punct\n" +
            "  - name: traditionalization\n" +
            "  - name: emoji\n" +
            "    reset: 1\n" +
            "  - name: full_shape\n" +
            "  - name: search_single_char\n";

        private static void TestInputConfigExtended(string folder)
        {
            string sub = Path.Combine(folder, "input_ext");
            Directory.CreateDirectory(sub);
            string dPath = Path.Combine(sub, "default.custom.yaml");
            string iPath = Path.Combine(sub, "rime_ice.custom.yaml");
            string sPath = Path.Combine(sub, "rime_ice.schema.yaml");
            File.WriteAllText(sPath, TestSchemaSwitches);

            const string initDefault =
                "patch:\n" +
                "  \"menu/page_size\": 9\n" +
                "  \"switcher/fold_options\": false\n" +
                "  \"ascii_composer/good_old_caps_lock\": true\n" +
                "  \"ascii_composer/switch_key/Shift_L\": commit_code\n" +
                "  \"ascii_composer/switch_key/Shift_R\": commit_code\n" +
                "  \"key_binder/bindings/+\":\n" +
                "    - { when: always, toggle: full_shape, accept: Control+Shift+5 }\n" +
                "  # keep comment\n";
            const string initIce =
                "patch:\n" +
                "  \"switches/@next\":\n" +
                "    name: kaomoji\n" +
                "    states: [ 颜关, 颜文字 ]\n" +
                "    reset: 1\n";
            File.WriteAllText(dPath, initDefault);
            File.WriteAllText(iPath, initIce);

            var cfg = new InputConfig(sub);
            Check(cfg.CanEditCommaPage && !cfg.Profile.CommaPage, "initial comma page false");
            Check(cfg.Profile.ExpandMenu && cfg.Profile.CapsLock == "upper" && cfg.Profile.SmartDigitPunct, "initial defaults");

            // Modify every single profile field (21 core + 20 advanced = 41 fields)
            InputProfile next = new InputProfile
            {
                Page = "7",
                Left = "inline_ascii",
                Right = "clear",
                CapsLock = "commit_code",
                ReturnKey = "confirm",
                Language = "1",
                Punct = "1",
                Traditional = "1",
                FullShape = "1",
                TradOpencc = "s2twp.json",
                ReduceEnglish = "none",
                Emoji = false,
                Kaomoji = false,
                Native = true,
                SmartDigitPunct = false,
                WordCompletion = false,
                UserDict = false,
                EnUserDict = true,
                SearchSingleChar = true,
                CommaPage = true,
                ExpandMenu = false,

                ControlLeft = "inline_ascii",
                ControlRight = "commit_code",
                SelectCharKey = "off",
                BracketPage = true,
                LongWordCount = "3",
                LongWordIdx = "2",
                ReduceEnglishIdx = "4",
                EnQuality = "1.5",
                MaxSentences = "3",
                TradTips = "char",
                EnableSentence = false,
                CnEnCompletion = false,
                CustomPhraseCompletion = true,
                DateKey = "no",
                TimeKey = "123",
                WeekKey = "owk",
                DateTimeKey = "odt",
                TimestampKey = "ots",
                LunarKey = "onl",
                UuidKey = "ouuid"
            };
            Check(next.CountAdvancedNonDefaults() == 20, "count all 20 advanced non-defaults");
            var changes = new List<KeyValuePair<ConfigFile, string>>();
            cfg.PrepareChanges(next, cfg.AlternateMenu, false,
                delegate(ConfigFile f, string text) { changes.Add(new KeyValuePair<ConfigFile, string>(f, text)); });
            ConfigFile.SaveAll(changes);

            var reloaded = new InputConfig(sub);
            Check(reloaded.Profile.EqualsProfile(next, true), "all 41 fields persisted and reloaded");
            string savedIce = File.ReadAllText(iPath);
            Check(savedIce.Contains("\"date_translator/date\": \"no\"") && savedIce.Contains("\"date_translator/time\": \"123\""),
                "YAML 1.1 keyword and numeric trigger keys are quoted");
            Check(File.ReadAllText(dPath).Contains("# keep comment"), "preserve comment in default.custom.yaml");
            Check(File.ReadAllText(dPath).Contains("Control+Shift+5"), "preserve existing key binding");

            // Revert back to defaults
            InputProfile back = new InputProfile();
            changes.Clear();
            reloaded.PrepareChanges(back, reloaded.AlternateMenu, false,
                delegate(ConfigFile f, string text) { changes.Add(new KeyValuePair<ConfigFile, string>(f, text)); });
            ConfigFile.SaveAll(changes);

            var restored = new InputConfig(sub);
            Check(restored.Profile.EqualsProfile(back, true), "all 41 fields restored to default");
            Check(restored.Profile.CountAdvancedNonDefaults() == 0, "0 advanced diffs after restore");
            string restoredIce = File.ReadAllText(iPath);
            Check(!restoredIce.Contains("switches/@0/reset") && !restoredIce.Contains("switches/@5/reset")
                && !restoredIce.Contains("traditionalize/opencc_config") && !restoredIce.Contains("reduce_english_filter/mode")
                && !restoredIce.Contains("editor/bindings/Return") && !restoredIce.Contains("melt_eng/enable_user_dict")
                && !restoredIce.Contains("long_word_filter/count") && !restoredIce.Contains("date_translator/date")
                && !restoredIce.Contains("translator/enable_sentence"),
                "optional default keys cleaned up");

            // Comma paging on bare default.custom.yaml (adds block and cleanly removes whole block)
            const string bare = "patch:\n";
            File.WriteAllText(dPath, bare);
            cfg = new InputConfig(sub);
            Check(cfg.CanEditCommaPage && !cfg.Profile.CommaPage, "bare file supports comma page");
            InputProfile withComma = cfg.Profile.Clone();
            withComma.CommaPage = true;
            string updatedD = null;
            cfg.PrepareChanges(withComma, false, false, delegate(ConfigFile f, string text) { updatedD = text; });
            File.WriteAllText(dPath, updatedD);
            cfg = new InputConfig(sub);
            Check(cfg.Profile.CommaPage, "comma page added to bare file");
            InputProfile noComma = cfg.Profile.Clone();
            noComma.CommaPage = false;
            cfg.PrepareChanges(noComma, false, false, delegate(ConfigFile f, string text) { updatedD = text; });
            Check(updatedD == bare, "comma page removal restores exact bare file");

            // Unsupported key_binder formats safely rejected
            File.WriteAllText(dPath, "patch:\n  \"key_binder/bindings/+\": [{ when: has_menu, accept: comma, send: Page_Up }]\n");
            Check(!new InputConfig(sub).CanEditCommaPage, "reject inline bindings/+");
            File.WriteAllText(dPath, "patch:\n  \"key_binder/bindings\":\n    - { when: always, accept: F1, send: F2 }\n");
            Check(!new InputConfig(sub).CanEditCommaPage, "reject full key_binder/bindings override");

            // CommaBindingPattern must not match unrelated key names with same prefix
            const string prefixKeys =
                "patch:\n" +
                "  \"key_binder/bindings/+\":\n" +
                "    - { when: has_menu, accept: comma_extra, send: Page_Up }\n" +
                "    - { when: has_menu, accept: period_extra, send: Page_Down }\n";
            File.WriteAllText(dPath, prefixKeys);
            cfg = new InputConfig(sub);
            Check(cfg.CanEditCommaPage && !cfg.Profile.CommaPage, "prefix key names do not falsely match comma/period");

            // Missing kaomoji switch block must safely disable kaomoji editing and never block saving scenes
            File.WriteAllText(dPath, initDefault);
            File.WriteAllText(iPath, "patch:\n");
            cfg = new InputConfig(sub);
            Check(!cfg.CanEditKaomoji, "missing kaomoji block detected");
            List<ScenePreset> defaultsList = SceneStore.CreateDefaults();
            Check(InputConfig.ApplySceneToDisk(sub, defaultsList[1]), "ApplySceneToDisk succeeds without kaomoji block");
            Check(!InputConfig.ApplySceneToDisk(sub, defaultsList[1]), "ApplySceneToDisk is idempotent when already matched");
            var afterApply = new InputConfig(sub);
            Check(afterApply.Profile.EqualsProfile(defaultsList[1].Profile, true, false), "scene applied cleanly without kaomoji");

            // Switch schema order validation guard
            File.WriteAllText(dPath, initDefault);
            File.WriteAllText(iPath, initIce);
            File.WriteAllText(sPath, "switches:\n  - name: ascii_mode\n  - name: wrong_switch\n");
            cfg = new InputConfig(sub);
            InputProfile badPunct = cfg.Profile.Clone();
            badPunct.Punct = "1";
            bool threw = false;
            try { cfg.PrepareChanges(badPunct, false, false, delegate { }); }
            catch (InvalidDataException) { threw = true; }
            Check(threw, "reject mutated switch order");
        }

        private static void TestSceneStore()
        {
            LocalPrefs.ResetCacheForTest();
            List<ScenePreset> initial = SceneStore.Load();
            Check(initial.Count == 4 && initial[0].Id == "daily" && initial[1].Id == "code", "default 4 scenes");
            Check(string.IsNullOrEmpty(initial[1].Note) && initial[1].DisplayCaption.Contains("英文"), "default scene uses dynamic summary");

            // Control-character sanitization
            Check(SceneStore.SanitizeText("  办公\t模式\r\n测试\x01  ", 16) == "办公 模式 测试", "sanitize control chars");

            // Round-trip encode/decode with special characters
            ScenePreset special = new ScenePreset
            {
                Id = "sp1",
                Name = "C#;代码=100%",
                Note = "备注;带=和%符号",
                Profile = new InputProfile
                {
                    Page = "6", Left = "inline_ascii", Right = "noop", CapsLock = "clear",
                    ReturnKey = "confirm", Language = "0", Punct = "1", Traditional = "1",
                    FullShape = "0", TradOpencc = "s2hk.json", ReduceEnglish = "all",
                    Emoji = false, Kaomoji = true, Native = true, SmartDigitPunct = false,
                    WordCompletion = false, UserDict = false, EnUserDict = true,
                    SearchSingleChar = true, CommaPage = true, ExpandMenu = false
                }
            };
            ScenePreset decoded;
            Check(SceneStore.TryDecode(SceneStore.Encode(special), out decoded), "decode special scene");
            Check(decoded.Name == special.Name && decoded.Note == special.Note
                && decoded.Profile.EqualsProfile(special.Profile, true), "special scene lossless round-trip");

            // Save 10 scenes and reload from disk
            List<ScenePreset> ten = new List<ScenePreset>();
            for (int i = 0; i < SceneStore.MaxScenes; i++)
            {
                ScenePreset item = special.Clone();
                item.Id = "s_" + i;
                item.Name = "场景" + (i + 1);
                item.Profile.Page = (5 + (i % 5)).ToString();
                item.Profile.DateKey = "d" + i;
                ten.Add(item);
            }
            SceneStore.Save(ten);
            LocalPrefs.ResetCacheForTest();
            List<ScenePreset> reloaded = SceneStore.Load();
            Check(reloaded.Count == 10 && reloaded[9].Name == "场景10" && reloaded[9].Profile.DateKey == "d9", "10 scenes persisted");

            // Enforce max 10 cap
            ten.Add(special.Clone());
            bool capThrew = false;
            try { SceneStore.Save(ten); }
            catch (InvalidOperationException) { capThrew = true; }
            Check(capThrew, "enforce max 10 scenes");

            // Reset defaults cleans up stale entries
            List<ScenePreset> reset = SceneStore.ResetDefaults();
            LocalPrefs.ResetCacheForTest();
            List<ScenePreset> afterReset = SceneStore.Load();
            Check(reset.Count == 4 && afterReset.Count == 4 && LocalPrefs.GetString("scene_4", null) == null, "reset defaults cleans stale keys");

            // Simulate multi-process LocalPrefs write: external disk update must NOT be wiped by SavePixelPosition
            LocalPrefs.SavePageTheme("choco");
            string prefsPath = LocalPrefs.GetPrefsPath();
            File.AppendAllText(prefsPath, "external_key=kept_value\r\n", RimePaths.Utf8NoBom);
            LocalPrefs.SavePixelPosition(321, 654);
            Check(LocalPrefs.GetString("external_key", null) == "kept_value" && LocalPrefs.ReadPageTheme() == "choco",
                "LocalPrefs write reloads fresh disk state and preserves concurrent process edits");
            int px, py;
            Check(LocalPrefs.TryGetPixelPosition(out px, out py) && px == 321 && py == 654, "pixel position saved alongside external keys");

            // Pure GDI+ BarAppearance color parser (no WPF dependency)
            System.Drawing.Color dc;
            Check(BarAppearance.TryParseWeaselColor("0x112233", "abgr", out dc) && dc.R == 0x33 && dc.G == 0x22 && dc.B == 0x11, "BarAppearance abgr");
            Check(BarAppearance.TryParseWeaselColor("0x112233", "rgba", out dc) && dc.R == 0x11 && dc.G == 0x22 && dc.B == 0x33, "BarAppearance rgba");
        }

        private static void TestSkinsStyleKaomojiAndBackup(string folder)
        {
            // SkinStore color parsing (ABGR default vs RGBA) and YAML round-trip
            Color cAbgr, cRgba;
            Check(SkinStore.TryParseWeaselColor("0x112233", "abgr", out cAbgr) && cAbgr.R == 0x33 && cAbgr.G == 0x22 && cAbgr.B == 0x11, "parse abgr color");
            Check(SkinStore.TryParseWeaselColor("0x112233", "rgba", out cRgba) && cRgba.R == 0x11 && cRgba.G == 0x22 && cRgba.B == 0x33, "parse rgba color");
            Check(SkinStore.IsValidSkinId("wolfff_test_1") && !SkinStore.IsValidSkinId("bad id"), "skin id validation");

            WeaselSkin customSkin = SkinStore.CreateDefaultSkinTemplate("my_test_skin", "测试皮肤");
            string weaselYaml = SkinStore.RewriteWeaselCustomContent("patch:\n  show_notifications: false\n",
                new List<WeaselSkin> { customSkin }, "my_test_skin", "aqua");
            string actLight, actDark;
            List<WeaselSkin> parsedSkins = SkinStore.LoadFromWeaselCustom(weaselYaml, out actLight, out actDark);
            Check(actLight == "my_test_skin" && actDark == "aqua"
                && parsedSkins.Any(s => s.Id == "my_test_skin" && s.Name == "测试皮肤"), "skin store round-trip");
            Check(weaselYaml.Contains("show_notifications: false"), "skin rewrite preserves unrelated keys");

            // WeaselStyleSettings YAML patch & reload round-trip
            WeaselStyleSettings st = new WeaselStyleSettings
            {
                Horizontal = false,
                InlinePreedit = false,
                FontFace = "Microsoft YaHei UI",
                LabelFontFace = "Consolas",
                CommentFontFace = "Consolas",
                FontPoint = 17,
                LabelFontPoint = 13,
                CommentFontPoint = 12,
                LineSpacing = 20,
                Spacing = 10,
                CandidateSpacing = 30,
                HiliteSpacing = 6,
                MarginX = 14,
                MarginY = 10,
                HilitePaddingX = 11,
                HilitePaddingY = 7,
                CornerRadius = 10,
                RoundCorner = 8,
                BorderWidth = 2,
                ShadowRadius = 6
            };
            string patchedWeasel = WeaselStyleSettings.PatchWeaselCustomContent(weaselYaml, st);
            WeaselStyleSettings stReload = WeaselStyleSettings.ParseFromYaml(patchedWeasel);
            Check(!stReload.Horizontal && !stReload.InlinePreedit && stReload.FontPoint == 17
                && stReload.LineSpacing == 20 && stReload.Spacing == 10 && stReload.CornerRadius == 10
                && stReload.FontFace == "Microsoft YaHei UI", "style settings round-trip");

            // Kaomoji load/format round-trip and malformed line detection
            string kIssue;
            List<KaomojiItem> kItems = DataStore.LoadKaomoji("开心\t(≧▽≦) (*^▽^*)\n委屈\t(´･ω･`)\n", out kIssue);
            Check(kIssue == null && kItems.Count == 2 && kItems[0].Word == "开心", "kaomoji load");
            string kFormatted = DataStore.FormatKaomoji(kItems);
            List<KaomojiItem> kReload = DataStore.LoadKaomoji(kFormatted, out kIssue);
            Check(kIssue == null && kReload.Count == 2 && kReload[1].Faces == "(´･ω･`)", "kaomoji format round-trip");
            DataStore.LoadKaomoji("broken_line_without_tab\n", out kIssue);
            Check(kIssue != null, "kaomoji invalid line detected");

            // Local config ZIP backup excludes installation.yaml and keeps relative structure
            string bDir = Path.Combine(folder, "backup_src");
            Directory.CreateDirectory(Path.Combine(bDir, "lua"));
            Directory.CreateDirectory(Path.Combine(bDir, "opencc"));
            File.WriteAllText(Path.Combine(bDir, "default.custom.yaml"), "patch:\n");
            File.WriteAllText(Path.Combine(bDir, "rime_ice.custom.yaml"), "patch:\n");
            File.WriteAllText(Path.Combine(bDir, "installation.yaml"), "installation_id: keep-out\n");
            File.WriteAllText(Path.Combine(bDir, @"lua\custom_punct.lua"), "-- lua\n");
            File.WriteAllText(Path.Combine(bDir, @"opencc\kaomoji.txt"), "开心\t(≧▽≦)\n");
            string fakeIni = Path.Combine(folder, "fake_local.ini");
            File.WriteAllText(fakeIni, "page_theme=choco\n");
            string zipPath = Path.Combine(folder, "backup_out.zip");
            int count = RimePaths.ExportLocalBackupZip(zipPath, bDir, fakeIni);
            Check(count == 5 && File.Exists(zipPath), "backup zip created with 5 files");
            using (ZipArchive za = ZipFile.OpenRead(zipPath))
            {
                var names = new HashSet<string>(za.Entries.Select(e => e.FullName), StringComparer.OrdinalIgnoreCase);
                Check(names.Contains("default.custom.yaml") && names.Contains("lua/custom_punct.lua")
                    && names.Contains("opencc/kaomoji.txt") && names.Contains("tools/rimebar_local.ini")
                    && !names.Contains("installation.yaml"), "backup zip entries accurate");
            }
        }

        private static void TestSparsePositions()
        {
            var book = new PhraseBook("");
            var single = book.Put(null, "yx", "me@example.com", null, 2);
            Check(single.Position == 2 && book.HasCustomPositions(), "single item at slot 2");
            var reload = new PhraseBook(book.Format(null));
            Check(reload.Items.Count == 1 && reload.Items[0].Position == 2, "sparse slot persists across reload");

            // Dense code writes no # wolfff-pos marker
            var dense = new PhraseBook("A\tab\t100\nB\tab\t99\n");
            Check(!dense.HasCustomPositions() && !dense.Format(null).Contains("# wolfff-pos"), "dense code stays clean");

            // Sparse collision shifts only contiguous chain and leaves distant slots intact
            var a = book.Put(null, "sj", "A", null, 2);
            var b = book.Put(null, "sj", "B", null, 5);
            var x = book.Put(null, "sj", "X", null, 2);
            Check(x.Position == 2 && a.Position == 3 && b.Position == 5, "sparse collision shift");
            book.Remove(x);
            Check(a.Position == 2 && b.Position == 5, "contiguous remove keeps distant gap");

            // Moving down into an occupied distant slot shifts only the colliding chain back, keeping unrelated gaps intact
            var c = book.Put(null, "sj", "C", null, 1);
            book.Put(c, "sj", "C", null, 5);
            Check(c.Position == 5 && b.Position == 4 && a.Position == 2, "move down across gap preserves unrelated peer");

            // Import into a brand-new code preserves explicit sparse position
            var target = new PhraseBook("");
            Check(target.Merge(reload, new HashSet<string> { "其他" }, null, false) == 1, "import sparse code");
            Check(target.Items[0].Position == 2, "import preserves sparse slot");
        }

        private static void TestPhrasePosFilterPatch(string folder)
        {
            string sub = Path.Combine(folder, "ice_patch");
            Directory.CreateDirectory(sub);
            string dPath = Path.Combine(sub, "default.custom.yaml");
            string iPath = Path.Combine(sub, "rime_ice.custom.yaml");
            File.WriteAllText(dPath, "patch:\n");

            // Case 1: full engine/filters block list (legacy personal config)
            const string blockFilters = "patch:\n  \"engine/filters\":\n    - simplifier@emoji\n    - uniquifier\n";
            File.WriteAllText(iPath, blockFilters);
            var cfg = new InputConfig(sub);
            string updated = null;
            Check(cfg.PreparePhrasePos(delegate(ConfigFile f, string t) { updated = t; }), "patch filters block");
            Check(updated == blockFilters + "    - lua_filter@*phrase_pos\n", "append phrase_pos to block list");
            File.WriteAllText(iPath, updated);
            Check(!new InputConfig(sub).PreparePhrasePos(delegate { }), "idempotent filters block");

            // Case 2: template without full engine/filters override
            const string tpl = "patch:\n  \"engine/filters/@before 8\": simplifier@kaomoji\n";
            File.WriteAllText(iPath, tpl);
            updated = null;
            Check(new InputConfig(sub).PreparePhrasePos(delegate(ConfigFile f, string t) { updated = t; }), "patch template filters");
            Check(updated.Contains("engine/filters/@after last") && updated.Contains("lua_filter@*phrase_pos"), "add @after last filter");
            File.WriteAllText(iPath, updated);
            Check(!new InputConfig(sub).PreparePhrasePos(delegate { }), "idempotent template filter");

            const string custom = "patch:\n  \"engine/filters/@after last\": lua_filter@*mine\n";
            File.WriteAllText(iPath, custom);
            try
            {
                new InputConfig(sub).PreparePhrasePos(delegate { });
                throw new Exception("occupied filter slot accepted");
            }
            catch (InvalidDataException) { }
            var changes = new List<KeyValuePair<ConfigFile, string>>();
            Action<ConfigFile, string> add = (f, t) => changes.Add(new KeyValuePair<ConfigFile, string>(f, t));
            string lua = Path.Combine(sub, "lua", "phrase_pos.lua");
            RimePaths.PreparePhrasePosLua(sub, add);
            Check(!File.Exists(lua), "defer script installation");
            string blocked = Path.Combine(sub, "blocked");
            Directory.CreateDirectory(blocked);
            add(new ConfigFile(Path.Combine(blocked, "test")), "new");
            Directory.Delete(blocked);
            File.WriteAllText(blocked, "not a directory");
            try { ConfigFile.SaveAll(changes); throw new Exception("write should fail"); }
            catch (IOException) { }
            Check(!File.Exists(lua), "rollback newly installed script");
            changes.Clear();
            RimePaths.PreparePhrasePosLua(sub, add);
            Directory.CreateDirectory(Path.GetDirectoryName(lua));
            File.WriteAllText(lua, "-- mine");
            try { ConfigFile.SaveAll(changes); throw new Exception("concurrent script appeared"); }
            catch (IOException) { }
            try { RimePaths.PreparePhrasePosLua(sub, add); throw new Exception("custom Lua accepted"); }
            catch (InvalidDataException) { }
            Check(File.ReadAllText(lua) == "-- mine", "keep custom script");
        }

        private static void TestImport()
        {
            foreach (bool prepend in new[] { true, false })
            {
                var local = new PhraseBook("A\tab\t10\nD\tab\t5\n");
                var file = new PhraseBook("B\tab\t9\nA\tab\t8\nC\tab\t2\nC\tab\t10\nignored\tgi\n");
                var groups = new HashSet<string> { "其他" };
                Check(local.Merge(file, groups, "Work", prepend) == 2, "deduplicate and filter");
                Check(local.Merge(file, groups, "Work", prepend) == 0, "repeat import");
                local.Sort();
                var reload = new PhraseBook(local.Format(null));
                Check(string.Concat(reload.Items.Select(x => x.Text)) == (prepend ? "CBAD" : "ADCB"), "import order");
                Check(reload.Items.Select(x => x.Position).SequenceEqual(new[] { 1, 2, 3, 4 }), "rank on reload");
                var subset = new PhraseBook(local.Format(new HashSet<string> { "Work" }));
                Check(subset.Items.Count == 2 && subset.Items.All(x => x.Group == "Work"), "export subset");
            }
            Check(new PhraseBook("A\ta b\n").Issue != null, "invalid code");
            Check(new PhraseBook("A\tab\tbad\n").Issue != null, "invalid weight");
        }

        private void Press(UIElement field, Key key)
        {
            var args = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(this), 0, key)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            field.RaiseEvent(args);
            Check(args.Handled, "key " + key);
        }

        private void TestEditor(string path)
        {
            Check(_phraseGrid == null && _kaomojiGrid == null && _phraseFile == null && _kaomojiFile == null, "lazy setup");
            SwitchTab(0);
            UpdateLayout();
            Check(_phraseGrid.Items.Count == 3 && !_phrasePending, "load");
            _groupFilter.SelectedItem = "Work";
            _phraseGrid.SelectedIndex = 0;
            Check(_txtContent.Text == "B" && _txtPosition.Text == "2" && _deletePhrase.IsEnabled, "select across groups");
            _txtContent.Text = "Edited";
            Check(IsAnyDirty && _phrasePending, "draft tracked");
            Press(_txtContent, Key.Enter);
            Check(_book.Items.Count == 3 && SelectedPhrase.Text == "Edited" && !_phrasePending, "update on enter");
            _txtCode.Text = "z";
            Check(_txtPosition.Text == "" && DraftPosition() == 1, "reset rank on new trigger");
            Check(CommitPhrase() && SelectedPhrase.Position == 1, "change trigger");
            ResetPhraseEditor();
            Press(_txtPosition, Key.Up);
            Check(!_phrasePending && _txtPosition.Text == "" && _phraseGrid.IsEnabled, "up at default 1 keeps grid unlocked");
            Check(_later.IsEnabled && !_earlier.IsEnabled, "new phrase defaults to 1 with down arrow enabled");
            _txtCode.Text = "yx";
            _txtContent.Text = "user@example.com";
            Check(DraftPosition() == 1 && _later.IsEnabled, "single-phrase code defaults to 1 and can step later");
            _later.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(_txtPosition.Text == "2" && DraftPosition() == 2, "step single-phrase code to 2");
            Press(_txtPosition, Key.Down);
            Check(_txtPosition.Text == "3" && DraftPosition() == 3, "keyboard down steps to 3");
            Press(_txtPosition, Key.Enter);
            Check(SelectedPhrase.Code == "yx" && SelectedPhrase.Position == 3, "commit single-phrase code at slot 3");
            // Inline table editing: buttons and inline textbox right inside DataGridRow
            UpdateLayout();
            var yxItem = SelectedPhrase;
            Check(StepRowPosition(yxItem, -1, false) && yxItem.Position == 2, "inline step earlier 3 -> 2");
            Check(StepRowPosition(yxItem, 1, true) && yxItem.Position == 3, "inline step later 2 -> 3");
            var inlineBox = Keyboard.FocusedElement as TextBox;
            Check(inlineBox != null && inlineBox.Text == "3", "inline box focused after keyboard step");
            // Delete inside inline textbox must not trigger row deletion
            var delInBox = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(this), 0, Key.Delete)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            inlineBox.RaiseEvent(delInBox);
            Check(!delInBox.Handled && _book.Items.Contains(yxItem), "delete in inline textbox does not delete row");
            inlineBox.Text = "2";
            Press(inlineBox, Key.Enter);
            Check(yxItem.Position == 2, "inline textbox enter commits position");
            SaveDirtyFiles();
            Check(!IsAnyDirty, "clean after saving yx");
            // Uncommitted inline textbox edit must mark IsAnyDirty (protects window X close), step from typed value, and commit via CommitPhrase
            FocusRowPositionBox(yxItem);
            inlineBox = Keyboard.FocusedElement as TextBox;
            Check(inlineBox != null, "refocus inline box");
            inlineBox.Text = "5";
            Check(IsAnyDirty, "uncommitted inline edit marks dirty");
            Check(StepRowPosition(yxItem, 1, true) && yxItem.Position == 6, "step arrow uses typed inline value 5 -> 6");
            inlineBox = Keyboard.FocusedElement as TextBox;
            inlineBox.Text = "abc";
            Check(!CommitPhrase() && yxItem.Position == 6 && inlineBox.Text == "6", "invalid inline edit aborts commit and reverts");
            inlineBox.Text = "2";
            Check(CommitPhrase() && yxItem.Position == 2, "CommitPhrase flushes valid inline edit");
            SaveDirtyFiles();
            Check(File.Exists(Path.Combine(Path.Combine(RimePaths.GetRimeUserDir(), "lua"), "phrase_pos.lua")), "phrase_pos.lua auto-installed");
            Check(File.ReadAllText(Path.Combine(RimePaths.GetRimeUserDir(), "rime_ice.custom.yaml")).Contains("lua_filter@*phrase_pos"), "phrase_pos filter auto-mounted");
            RemovePhrase(yxItem);
            SaveDirtyFiles();
            _groupFilter.SelectedItem = "Work";
            ResetPhraseEditor();
            _txtCode.Text = "ab";
            _txtContent.Text = "New";
            Press(_txtPosition, Key.Up);
            Check(DraftPosition() == 1, "insert ahead of hidden row");
            Press(_txtPosition, Key.Enter);
            Check(SelectedPhrase.Text == "New" && _book.Items.First(x => x.Text == "A").Position == 2, "insert shifts");
            _later.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(DraftPosition() == 2 && CommitPhrase(), "arrow button");
            // Verify FocusPhraseRow keeps keyboard focus inside DataGridCell so subsequent Down moves to next row
            _groupFilter.SelectedItem = PhraseBook.All;
            _phraseGrid.SelectedItem = _book.Items.First(x => x.Text == "New");
            FocusPhraseRow(SelectedPhrase);
            Check(Keyboard.FocusedElement is DataGridCell, "initial cell focus");
            var moving = SelectedPhrase;
            Check(CommitPhrase(1), "move selected up");
            FocusPhraseRow(moving);
            Check(SelectedPhrase.Position == 1 && Keyboard.FocusedElement is DataGridCell, "cell focus preserved after reorder");
            var downArgs = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(this), 0, Key.Down)
                { RoutedEvent = Keyboard.KeyDownEvent };
            ((UIElement)Keyboard.FocusedElement).RaiseEvent(downArgs);
            UpdateLayout();
            Check(SelectedPhrase != null && SelectedPhrase.Text == "A" && _phraseGrid.IsKeyboardFocusWithin, "plain down navigates grid after reorder");
            _phraseGrid.SelectedItem = moving;
            Check(CommitPhrase(2) && SelectedPhrase.Position == 2, "move selected down");
            // Selecting "自动归类" on an item already in its default group must not mark pending
            _phraseGrid.SelectedItem = _book.Items.First(x => x.Text == "A");
            _editGroup.SelectedIndex = 0;
            Check(!_phrasePending && _phraseGrid.IsEnabled, "auto group on default not dirty");
            _editGroup.SelectedItem = "Work";
            Check(_phrasePending, "group change tracked");
            Press(_editGroup, Key.Escape);
            Check(!_phrasePending && SelectedPhrase.Group == "其他", "escape on group combo cancels");
            _editGroup.SelectedItem = "Work";
            Press(_editGroup, Key.Enter);
            Check(!_phrasePending && SelectedPhrase.Group == "Work", "enter on group combo commits");
            _editGroup.SelectedIndex = 0;
            Press(_editGroup, Key.Enter);
            Check(!_phrasePending && SelectedPhrase.Group == "其他", "auto group reverts custom group");
            _groupFilter.SelectedItem = "Work";
            _phraseGrid.SelectedItem = moving;
            _txtPosition.Text = "999";
            Check(!CommitPhrase() && SelectedPhrase.Position == 2, "out of range");
            Press(_txtPosition, Key.Down);
            Check(DraftPosition() == PhraseBook.MaxPosition, "repair out of range to max");
            Press(_txtPosition, Key.Escape);
            Check(!_phrasePending && SelectedPhrase.Position == 2, "cancel repaired out of range");
            _txtContent.Text = "A";
            Check(!CommitPhrase() && SelectedPhrase.Text == "New", "duplicate rejected");
            Press(_txtContent, Key.Escape);
            Check(_txtContent.Text == "New" && !_phrasePending, "cancel");
            _txtPhraseSearch.Text = "New";
            _txtContent.Text = "Updated";
            _editGroup.SelectedItem = "其他";
            Check(CommitPhrase() && SelectedPhrase.Text == "Updated" && _txtPhraseSearch.Text == "", "reveal after edit");
            SaveDirtyFiles();
            LoadAllData();
            _phraseGrid.SelectedItem = _book.Items.First(x => x.Text == "Updated");
            Check(_deletePhrase.IsEnabled && SelectedPhrase.Position == 2, "select after reload");
            RemovePhrase(SelectedPhrase);
            UpdateLayout();
            Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { }));
            Check(!_phrasePending && SelectedPhrase == null && _txtContent.Text == "", "clear after deletion");
            SaveDirtyFiles();
            LoadAllData();
            Check(!_book.Items.Any(x => x.Text == "Updated") && _book.Items.Count == 3, "deletion persisted");
            Check(_book.Items.First(x => x.Code == "ab").Position == 1, "compact ranks");
            File.AppendAllText(path, "External\te\t1\n");
            _txtCode.Text = "x";
            _txtContent.Text = "test";
            Check(CommitPhrase(), "pending change");
            try { SaveDirtyFiles(); throw new Exception("overwrote external change"); }
            catch (IOException) { Check(IsAnyDirty, "failed save retains edits"); }
            LoadAllData();
            SwitchTab(1);
            SwitchTab(0);
            Check(_book.Items.Any(x => x.Text == "External"), "reload external");
        }

        private void TestInputAndScenes()
        {
            SwitchTab(4);
            UpdateLayout();
            Check(_scenePresets.Count == 4 && _btnSceneAdd != null && _sceneGrid.Children.Count == 5, "4 starter scenes + persistent add tile");
            Check(_advBody.Visibility == Visibility.Collapsed, "advanced section collapsed initially");
            ToggleAdvancedSection();
            Check(_advBody.Visibility == Visibility.Visible, "advanced section expands");
            ToggleAdvancedSection();
            Check(_advBody.Visibility == Visibility.Collapsed, "advanced section collapses");

            // Select "编程" scene and verify controls, dirty flag & nav/button dirty badges
            SelectScene("code");
            Check(_inputDirty && _selectedSceneId == "code" && !_btnSceneOverwrite.IsEnabled, "select code scene");
            Check((string)_navInput.Content == "输入配置 •" && (string)_btnSaveDeploy.Content == "保存并重新部署 *", "dirty badges shown");
            Check(_language.Value == "1" && _punct.Value == "1" && _reduceEnglish.Value == "none" && _enUserDict.IsChecked == true, "code scene applied");

            // Invalid trigger key rejected before saving
            _txtDateKey.Text = "bad key";
            string trigErr;
            Check(!ValidateInputTriggers(out trigErr) && trigErr != null, "reject invalid trigger key");
            _txtDateKey.Text = "oday";
            Check(ValidateInputTriggers(out trigErr), "accept valid trigger key");

            // Modify an option and verify overwrite updates dynamic caption automatically
            _language.Select("0");
            _pages.Select("6");
            _commaPage.IsChecked = true;
            InputChanged(null);
            Check(_selectedSceneId == "code" && _btnSceneOverwrite.IsEnabled, "modified scene enables overwrite");
            Check(OverwriteSceneCore("code", ReadCurrentProfile()) && !_btnSceneOverwrite.IsEnabled, "overwrite saves scene");
            Check(FindSceneById("code").DisplayCaption.StartsWith("中文"), "default scene caption updates dynamically after overwrite");

            // Save changes to disk and reload
            SaveDirtyFiles();
            Check(!_inputDirty && _input.Profile.Page == "6" && _input.Profile.CommaPage && _input.Profile.DateKey == "oday" && _selectedSceneId == "code", "saved scene matches after reload");
            Check((string)_navInput.Content == "输入配置" && (string)_btnSaveDeploy.Content == "保存并重新部署", "dirty badges cleared after save");

            // Add custom scenes up to max 10 -> persistent add tile disappears at 10/10
            for (int i = 5; i <= SceneStore.MaxScenes; i++)
            {
                InputProfile p = ReadCurrentProfile();
                p.Page = (5 + (i % 5)).ToString();
                Check(SaveNewSceneCore("自定义" + i, "", p), "add custom scene " + i);
            }
            Check(_scenePresets.Count == 10 && _btnSceneAdd == null && _sceneGrid.Children.Count == 10, "cap reached at 10 hides add tile");
            Check(!SaveNewSceneCore("第11个", "", ReadCurrentProfile()), "11th scene rejected");

            // Rename and delete custom scene -> persistent add tile reappears
            string lastId = _scenePresets[9].Id;
            Check(RenameSceneCore(lastId, "办公模式", "专注写文档") && _scenePresets[9].Name == "办公模式", "rename custom scene");
            Check(DeleteSceneCore(lastId) && _scenePresets.Count == 9 && _btnSceneAdd != null && _sceneGrid.Children.Count == 10, "delete restores add tile");

            // Reset default scenes
            ResetDefaultScenesCore();
            Check(_scenePresets.Count == 4 && _btnSceneAdd != null && _sceneGrid.Children.Count == 5, "reset defaults in UI");
        }
    }
}
