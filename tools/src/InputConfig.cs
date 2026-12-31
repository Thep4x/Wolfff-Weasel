using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace RimeBar
{
    internal sealed class InputProfile
    {
        // Core input settings (21)
        public string Page = "9";
        public string Left = "commit_code";
        public string Right = "commit_code";
        public string CapsLock = "upper";
        public string ReturnKey = "commit_raw_input";
        public string Language = "remember";
        public string Punct = "remember";
        public string Traditional = "remember";
        public string FullShape = "remember";
        public string TradOpencc = "s2t.json";
        public string ReduceEnglish = "custom";

        public bool Emoji = true;
        public bool Kaomoji = true;
        public bool Native = false;
        public bool SmartDigitPunct = true;
        public bool WordCompletion = true;
        public bool UserDict = true;
        public bool EnUserDict = false;
        public bool SearchSingleChar = false;
        public bool CommaPage = false;
        public bool ExpandMenu = true;

        // Detailed / advanced settings (20)
        public string ControlLeft = "noop";
        public string ControlRight = "noop";
        public string SelectCharKey = "brackets"; // brackets | minus_equal | comma_period | off
        public bool BracketPage = false;

        public string LongWordCount = "2";        // 1 | 2 | 3 | 4
        public string LongWordIdx = "4";          // 2 | 3 | 4 | 5 | 6
        public string ReduceEnglishIdx = "2";     // 2 | 3 | 4 | 5
        public string EnQuality = "1.1";          // 0.5 | 1.1 | 1.5
        public string MaxSentences = "1";         // 1 | 2 | 3 | 4
        public string TradTips = "none";          // none | char | all
        public bool EnableSentence = true;
        public bool CnEnCompletion = true;
        public bool CustomPhraseCompletion = false;

        public string DateKey = "rq";
        public string TimeKey = "sj";
        public string WeekKey = "xq";
        public string DateTimeKey = "dt";
        public string TimestampKey = "ts";
        public string LunarKey = "nl";
        public string UuidKey = "uuid";

        public InputProfile Clone()
        {
            return (InputProfile)MemberwiseClone();
        }

        public bool EqualsProfile(InputProfile other, bool includePaging, bool includeKaomoji = true)
        {
            if (other == null) return false;
            return Page == other.Page
                && Left == other.Left
                && Right == other.Right
                && CapsLock == other.CapsLock
                && ReturnKey == other.ReturnKey
                && Language == other.Language
                && Punct == other.Punct
                && Traditional == other.Traditional
                && FullShape == other.FullShape
                && TradOpencc == other.TradOpencc
                && ReduceEnglish == other.ReduceEnglish
                && Emoji == other.Emoji
                && (!includeKaomoji || Kaomoji == other.Kaomoji)
                && Native == other.Native
                && SmartDigitPunct == other.SmartDigitPunct
                && WordCompletion == other.WordCompletion
                && UserDict == other.UserDict
                && EnUserDict == other.EnUserDict
                && SearchSingleChar == other.SearchSingleChar
                && ExpandMenu == other.ExpandMenu
                && (!includePaging || (CommaPage == other.CommaPage && BracketPage == other.BracketPage))
                && ControlLeft == other.ControlLeft
                && ControlRight == other.ControlRight
                && SelectCharKey == other.SelectCharKey
                && LongWordCount == other.LongWordCount
                && LongWordIdx == other.LongWordIdx
                && ReduceEnglishIdx == other.ReduceEnglishIdx
                && EnQuality == other.EnQuality
                && MaxSentences == other.MaxSentences
                && TradTips == other.TradTips
                && EnableSentence == other.EnableSentence
                && CnEnCompletion == other.CnEnCompletion
                && CustomPhraseCompletion == other.CustomPhraseCompletion
                && DateKey == other.DateKey
                && TimeKey == other.TimeKey
                && WeekKey == other.WeekKey
                && DateTimeKey == other.DateTimeKey
                && TimestampKey == other.TimestampKey
                && LunarKey == other.LunarKey
                && UuidKey == other.UuidKey;
        }

        public int CountAdvancedNonDefaults()
        {
            int n = 0;
            if (ControlLeft != "noop") n++;
            if (ControlRight != "noop") n++;
            if (SelectCharKey != "brackets") n++;
            if (BracketPage) n++;
            if (LongWordCount != "2") n++;
            if (LongWordIdx != "4") n++;
            if (ReduceEnglishIdx != "2") n++;
            if (EnQuality != "1.1") n++;
            if (MaxSentences != "1") n++;
            if (TradTips != "none") n++;
            if (!EnableSentence) n++;
            if (!CnEnCompletion) n++;
            if (CustomPhraseCompletion) n++;
            if (DateKey != "rq") n++;
            if (TimeKey != "sj") n++;
            if (WeekKey != "xq") n++;
            if (DateTimeKey != "dt") n++;
            if (TimestampKey != "ts") n++;
            if (LunarKey != "nl") n++;
            if (UuidKey != "uuid") n++;
            return n;
        }

        public string BuildSummary()
        {
            List<string> parts = new List<string>();
            parts.Add(Language == "0" ? "中文" : Language == "1" ? "英文" : "记忆语言");
            if (Traditional == "1") parts.Add("繁体");
            if (Native) parts.Add("原生<>");
            if (ReduceEnglish == "none") parts.Add("英文优先");
            else if (ReduceEnglish == "all") parts.Add("中文优先");
            if (Punct == "0" && Language != "1") parts.Add("中标");
            else if (Punct == "1" && Language != "1") parts.Add("英标");
            else if (Punct == "0" && Language == "1") parts.Add("中标");
            if (Emoji && Kaomoji) parts.Add("全联想");
            else if (!Emoji && !Kaomoji) parts.Add("关联想");
            else if (Emoji) parts.Add("仅Emoji");
            else parts.Add("仅颜文字");
            if (parts.Count < 3) parts.Add(Page + "候选");
            if (parts.Count > 3) parts.RemoveRange(3, parts.Count - 3);
            return string.Join(" · ", parts.ToArray());
        }

        public string BuildTooltip(string name, string note)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(name);
            if (!string.IsNullOrWhiteSpace(note)) sb.Append(" — ").Append(note.Trim());
            sb.AppendLine();
            sb.Append("状态：").Append(FormatTri(Language, "记忆", "中文", "英文"))
              .Append(" / 标点 ").Append(FormatTri(Punct, "记忆", "中文", "英文"))
              .Append(" / 简繁 ").Append(FormatTri(Traditional, "记忆", "简体", "繁体"))
              .Append("（").Append(FormatOpencc(TradOpencc)).Append("）")
              .Append(" / ").Append(FormatTri(FullShape, "记忆全半角", "半角", "全角"))
              .AppendLine();
            sb.Append("候选：每页 ").Append(Page).Append(" 个 / 英文策略 ")
              .Append(ReduceEnglish == "all" ? "中文优先" : ReduceEnglish == "none" ? "英文优先" : "均衡")
              .Append(" / 回车 ").Append(FormatReturn(ReturnKey))
              .AppendLine();
            sb.Append("按键：左Shift ").Append(FormatShift(Left))
              .Append(" / 右Shift ").Append(FormatShift(Right))
              .Append(" / CapsLock ").Append(FormatCaps(CapsLock))
              .AppendLine();
            sb.Append("开关：Emoji ").Append(Emoji ? "开" : "关")
              .Append(" · 颜文字 ").Append(Kaomoji ? "开" : "关")
              .Append(" · 英文原生<> ").Append(Native ? "开" : "关")
              .Append(" · 逗号句号翻页 ").Append(CommaPage ? "开" : "关")
              .AppendLine();
            sb.Append("增强：数字标点 ").Append(SmartDigitPunct ? "开" : "关")
              .Append(" · 长词补全 ").Append(WordCompletion ? "开" : "关")
              .Append(" · 中文调频 ").Append(UserDict ? "开" : "关")
              .Append(" · 英文调频 ").Append(EnUserDict ? "开" : "关")
              .Append(" · 辅码单字 ").Append(SearchSingleChar ? "开" : "关");
            int adv = CountAdvancedNonDefaults();
            if (adv > 0)
            {
                sb.AppendLine();
                sb.Append("详细调校：已自定义 ").Append(adv).Append(" 项（长词 ")
                  .Append(LongWordCount).Append("@第").Append(LongWordIdx).Append("位 / 英文权重 ")
                  .Append(EnQuality).Append(" / 造句 ").Append(EnableSentence ? MaxSentences + "句" : "关")
                  .Append("）");
            }
            return sb.ToString();
        }

        private static string FormatTri(string value, string rem, string zero, string one)
        {
            return value == "0" ? zero : value == "1" ? one : rem;
        }

        private static string FormatShift(string value)
        {
            if (value == "commit_code") return "上屏编码";
            if (value == "commit_text") return "上屏候选";
            if (value == "inline_ascii") return "临时英文";
            if (value == "clear") return "清码切英";
            if (value == "noop") return "不切换";
            return value;
        }

        private static string FormatCaps(string value)
        {
            if (value == "upper") return "大小写";
            if (value == "clear") return "切中英(清码)";
            if (value == "commit_code") return "切中英(编码)";
            if (value == "commit_text") return "切中英(候选)";
            return value;
        }

        private static string FormatReturn(string value)
        {
            if (value == "commit_raw_input") return "上屏编码";
            if (value == "confirm") return "上屏首选";
            if (value == "commit_script_text") return "上屏拼音";
            if (value == "cancel") return "清除编码";
            return value;
        }

        private static string FormatOpencc(string value)
        {
            if (value == "s2tw.json") return "台繁";
            if (value == "s2twp.json") return "台繁惯用";
            if (value == "s2hk.json") return "港繁";
            if (value == "s2t.json") return "通用繁";
            return value;
        }
    }

    internal sealed class ScenePreset
    {
        public string Id;
        public string Name;
        public string Note;
        public InputProfile Profile;

        public string DisplayCaption
        {
            get
            {
                string trimmed = (Note ?? "").Trim();
                if (trimmed.Length > 0) return trimmed;
                return Profile != null ? Profile.BuildSummary() : "";
            }
        }

        public ScenePreset Clone()
        {
            return new ScenePreset
            {
                Id = Id,
                Name = Name,
                Note = Note,
                Profile = Profile != null ? Profile.Clone() : new InputProfile()
            };
        }
    }

    internal static class SceneStore
    {
        public const int MaxScenes = 10;
        private const string VersionKey = "scenes_v";
        private const string CountKey = "scene_count";
        private const string ItemPrefix = "scene_";

        public static string SanitizeText(string text, int maxLen)
        {
            if (string.IsNullOrEmpty(text)) return "";
            StringBuilder sb = new StringBuilder(text.Length);
            bool lastSpace = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r' || c == '\n' || c == '\t')
                {
                    if (!lastSpace && sb.Length > 0)
                    {
                        sb.Append(' ');
                        lastSpace = true;
                    }
                    continue;
                }
                if (char.IsControl(c)) continue;
                sb.Append(c);
                lastSpace = (c == ' ');
            }
            string cleaned = sb.ToString().Trim();
            if (maxLen > 0 && cleaned.Length > maxLen) cleaned = cleaned.Substring(0, maxLen).Trim();
            return cleaned;
        }

        public static string SanitizeTriggerKey(string raw, string fallback)
        {
            string s = (raw ?? "").Trim();
            if (s.Length == 0) return fallback;
            if (s.Length > 16 || !Regex.IsMatch(s, "^[A-Za-z0-9_/-]+$")) return null;
            return s;
        }

        public static List<ScenePreset> CreateDefaults()
        {
            return new List<ScenePreset>
            {
                new ScenePreset
                {
                    Id = "daily",
                    Name = "日常",
                    Note = "",
                    Profile = new InputProfile
                    {
                        Language = "remember",
                        Punct = "remember",
                        Traditional = "remember",
                        FullShape = "remember",
                        TradOpencc = "s2t.json",
                        Page = "9",
                        Left = "commit_code",
                        Right = "commit_code",
                        CapsLock = "upper",
                        ReturnKey = "commit_raw_input",
                        ReduceEnglish = "custom",
                        Emoji = true,
                        Kaomoji = true,
                        Native = false,
                        SmartDigitPunct = true,
                        WordCompletion = true,
                        UserDict = true,
                        EnUserDict = false,
                        SearchSingleChar = false,
                        CommaPage = false,
                        ExpandMenu = true
                    }
                },
                new ScenePreset
                {
                    Id = "code",
                    Name = "编程",
                    Note = "",
                    Profile = new InputProfile
                    {
                        Language = "1",
                        Punct = "1",
                        Traditional = "0",
                        FullShape = "0",
                        TradOpencc = "s2t.json",
                        Page = "9",
                        Left = "commit_code",
                        Right = "commit_code",
                        CapsLock = "upper",
                        ReturnKey = "commit_raw_input",
                        ReduceEnglish = "none",
                        Emoji = false,
                        Kaomoji = false,
                        Native = true,
                        SmartDigitPunct = true,
                        WordCompletion = true,
                        UserDict = true,
                        EnUserDict = true,
                        SearchSingleChar = false,
                        CommaPage = false,
                        ExpandMenu = true
                    }
                },
                new ScenePreset
                {
                    Id = "write",
                    Name = "写作",
                    Note = "",
                    Profile = new InputProfile
                    {
                        Language = "0",
                        Punct = "0",
                        Traditional = "0",
                        FullShape = "0",
                        TradOpencc = "s2t.json",
                        Page = "9",
                        Left = "commit_code",
                        Right = "commit_code",
                        CapsLock = "upper",
                        ReturnKey = "confirm",
                        ReduceEnglish = "all",
                        Emoji = false,
                        Kaomoji = false,
                        Native = false,
                        SmartDigitPunct = true,
                        WordCompletion = true,
                        UserDict = true,
                        EnUserDict = false,
                        SearchSingleChar = false,
                        CommaPage = false,
                        ExpandMenu = true
                    }
                },
                new ScenePreset
                {
                    Id = "game",
                    Name = "游戏",
                    Note = "",
                    Profile = new InputProfile
                    {
                        Language = "1",
                        Punct = "remember",
                        Traditional = "remember",
                        FullShape = "0",
                        TradOpencc = "s2t.json",
                        Page = "9",
                        Left = "commit_code",
                        Right = "commit_code",
                        CapsLock = "upper",
                        ReturnKey = "commit_raw_input",
                        ReduceEnglish = "custom",
                        Emoji = true,
                        Kaomoji = true,
                        Native = true,
                        SmartDigitPunct = true,
                        WordCompletion = true,
                        UserDict = true,
                        EnUserDict = false,
                        SearchSingleChar = false,
                        CommaPage = false,
                        ExpandMenu = true
                    }
                }
            };
        }

        public static List<ScenePreset> Load()
        {
            string ver = LocalPrefs.GetString(VersionKey, null);
            if (string.IsNullOrEmpty(ver)) return CreateDefaults();

            int count;
            if (!int.TryParse(LocalPrefs.GetString(CountKey, ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out count))
                return CreateDefaults();
            count = Math.Max(0, Math.Min(MaxScenes, count));

            List<ScenePreset> list = new List<ScenePreset>();
            HashSet<string> usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < count; i++)
            {
                string raw = LocalPrefs.GetString(ItemPrefix + i.ToString(CultureInfo.InvariantCulture), null);
                ScenePreset item;
                if (TryDecode(raw, out item))
                {
                    if (string.IsNullOrWhiteSpace(item.Id) || !usedIds.Add(item.Id))
                    {
                        item.Id = CreateUniqueId(usedIds);
                        usedIds.Add(item.Id);
                    }
                    list.Add(item);
                }
            }
            return list;
        }

        public static void Save(IList<ScenePreset> scenes)
        {
            if (scenes == null) throw new ArgumentNullException("scenes");
            if (scenes.Count > MaxScenes)
                throw new InvalidOperationException("最多只能保存 " + MaxScenes + " 套场景模式。");

            LocalPrefs.UpdateEntries(delegate(Dictionary<string, string> map)
            {
                List<string> stale = new List<string>();
                foreach (string key in map.Keys)
                {
                    if (key.StartsWith(ItemPrefix, StringComparison.OrdinalIgnoreCase))
                        stale.Add(key);
                }
                foreach (string key in stale) map.Remove(key);

                map[VersionKey] = "1";
                map[CountKey] = scenes.Count.ToString(CultureInfo.InvariantCulture);
                for (int i = 0; i < scenes.Count; i++)
                {
                    map[ItemPrefix + i.ToString(CultureInfo.InvariantCulture)] = Encode(scenes[i]);
                }
            });
        }

        public static List<ScenePreset> ResetDefaults()
        {
            List<ScenePreset> defaults = CreateDefaults();
            Save(defaults);
            return defaults;
        }

        public static string CreateId(IEnumerable<ScenePreset> existing)
        {
            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (existing != null)
            {
                foreach (ScenePreset s in existing)
                {
                    if (s != null && !string.IsNullOrEmpty(s.Id)) ids.Add(s.Id);
                }
            }
            return CreateUniqueId(ids);
        }

        private static string CreateUniqueId(HashSet<string> usedIds)
        {
            string candidate;
            do
            {
                candidate = "custom_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            } while (usedIds.Contains(candidate));
            return candidate;
        }

        internal static string Encode(ScenePreset scene)
        {
            InputProfile p = scene.Profile ?? new InputProfile();
            StringBuilder sb = new StringBuilder();
            AppendField(sb, "id", scene.Id ?? "");
            AppendField(sb, "name", scene.Name ?? "");
            AppendField(sb, "note", scene.Note ?? "");
            AppendField(sb, "page", p.Page);
            AppendField(sb, "left", p.Left);
            AppendField(sb, "right", p.Right);
            AppendField(sb, "caps", p.CapsLock);
            AppendField(sb, "ret", p.ReturnKey);
            AppendField(sb, "lang", p.Language);
            AppendField(sb, "punct", p.Punct);
            AppendField(sb, "trad", p.Traditional);
            AppendField(sb, "full", p.FullShape);
            AppendField(sb, "opencc", p.TradOpencc);
            AppendField(sb, "red_en", p.ReduceEnglish);
            AppendBool(sb, "emoji", p.Emoji);
            AppendBool(sb, "kao", p.Kaomoji);
            AppendBool(sb, "native", p.Native);
            AppendBool(sb, "digit", p.SmartDigitPunct);
            AppendBool(sb, "comp", p.WordCompletion);
            AppendBool(sb, "udict", p.UserDict);
            AppendBool(sb, "en_udict", p.EnUserDict);
            AppendBool(sb, "single", p.SearchSingleChar);
            AppendBool(sb, "comma", p.CommaPage);
            AppendBool(sb, "expand", p.ExpandMenu);
            // Advanced fields
            AppendField(sb, "ctrl_l", p.ControlLeft);
            AppendField(sb, "ctrl_r", p.ControlRight);
            AppendField(sb, "sel_char", p.SelectCharKey);
            AppendBool(sb, "br_page", p.BracketPage);
            AppendField(sb, "lw_cnt", p.LongWordCount);
            AppendField(sb, "lw_idx", p.LongWordIdx);
            AppendField(sb, "re_idx", p.ReduceEnglishIdx);
            AppendField(sb, "en_q", p.EnQuality);
            AppendField(sb, "max_s", p.MaxSentences);
            AppendField(sb, "t_tips", p.TradTips);
            AppendBool(sb, "sent", p.EnableSentence);
            AppendBool(sb, "cnen_c", p.CnEnCompletion);
            AppendBool(sb, "cp_c", p.CustomPhraseCompletion);
            AppendField(sb, "k_date", p.DateKey);
            AppendField(sb, "k_time", p.TimeKey);
            AppendField(sb, "k_week", p.WeekKey);
            AppendField(sb, "k_dt", p.DateTimeKey);
            AppendField(sb, "k_ts", p.TimestampKey);
            AppendField(sb, "k_nl", p.LunarKey);
            AppendField(sb, "k_uuid", p.UuidKey);
            return sb.ToString();
        }

        internal static bool TryDecode(string raw, out ScenePreset scene)
        {
            scene = null;
            if (string.IsNullOrWhiteSpace(raw)) return false;

            InputProfile p = new InputProfile();
            string id = null, name = null, note = "";
            string[] tokens = raw.Split(';');
            foreach (string token in tokens)
            {
                int eq = token.IndexOf('=');
                if (eq <= 0) continue;
                string key = token.Substring(0, eq).Trim();
                string val;
                try { val = Uri.UnescapeDataString(token.Substring(eq + 1)); }
                catch { continue; }

                switch (key)
                {
                    case "id": id = val.Trim(); break;
                    case "name": name = val.Trim(); break;
                    case "note": note = val.Trim(); break;
                    case "page": if (!string.IsNullOrEmpty(val)) p.Page = val; break;
                    case "left": if (!string.IsNullOrEmpty(val)) p.Left = val; break;
                    case "right": if (!string.IsNullOrEmpty(val)) p.Right = val; break;
                    case "caps": if (!string.IsNullOrEmpty(val)) p.CapsLock = val; break;
                    case "ret": if (!string.IsNullOrEmpty(val)) p.ReturnKey = val; break;
                    case "lang": if (!string.IsNullOrEmpty(val)) p.Language = val; break;
                    case "punct": if (!string.IsNullOrEmpty(val)) p.Punct = val; break;
                    case "trad": if (!string.IsNullOrEmpty(val)) p.Traditional = val; break;
                    case "full": if (!string.IsNullOrEmpty(val)) p.FullShape = val; break;
                    case "opencc": if (!string.IsNullOrEmpty(val)) p.TradOpencc = val; break;
                    case "red_en": if (!string.IsNullOrEmpty(val)) p.ReduceEnglish = val; break;
                    case "emoji": p.Emoji = val == "1"; break;
                    case "kao": p.Kaomoji = val == "1"; break;
                    case "native": p.Native = val == "1"; break;
                    case "digit": p.SmartDigitPunct = val == "1"; break;
                    case "comp": p.WordCompletion = val == "1"; break;
                    case "udict": p.UserDict = val == "1"; break;
                    case "en_udict": p.EnUserDict = val == "1"; break;
                    case "single": p.SearchSingleChar = val == "1"; break;
                    case "comma": p.CommaPage = val == "1"; break;
                    case "expand": p.ExpandMenu = val == "1"; break;
                    case "ctrl_l": if (!string.IsNullOrEmpty(val)) p.ControlLeft = val; break;
                    case "ctrl_r": if (!string.IsNullOrEmpty(val)) p.ControlRight = val; break;
                    case "sel_char": if (!string.IsNullOrEmpty(val)) p.SelectCharKey = val; break;
                    case "br_page": p.BracketPage = val == "1"; break;
                    case "lw_cnt": if (!string.IsNullOrEmpty(val)) p.LongWordCount = val; break;
                    case "lw_idx": if (!string.IsNullOrEmpty(val)) p.LongWordIdx = val; break;
                    case "re_idx": if (!string.IsNullOrEmpty(val)) p.ReduceEnglishIdx = val; break;
                    case "en_q": if (!string.IsNullOrEmpty(val)) p.EnQuality = val; break;
                    case "max_s": if (!string.IsNullOrEmpty(val)) p.MaxSentences = val; break;
                    case "t_tips": if (!string.IsNullOrEmpty(val)) p.TradTips = val; break;
                    case "sent": p.EnableSentence = val == "1"; break;
                    case "cnen_c": p.CnEnCompletion = val == "1"; break;
                    case "cp_c": p.CustomPhraseCompletion = val == "1"; break;
                    case "k_date": if (!string.IsNullOrEmpty(val)) p.DateKey = val; break;
                    case "k_time": if (!string.IsNullOrEmpty(val)) p.TimeKey = val; break;
                    case "k_week": if (!string.IsNullOrEmpty(val)) p.WeekKey = val; break;
                    case "k_dt": if (!string.IsNullOrEmpty(val)) p.DateTimeKey = val; break;
                    case "k_ts": if (!string.IsNullOrEmpty(val)) p.TimestampKey = val; break;
                    case "k_nl": if (!string.IsNullOrEmpty(val)) p.LunarKey = val; break;
                    case "k_uuid": if (!string.IsNullOrEmpty(val)) p.UuidKey = val; break;
                }
            }
            if (string.IsNullOrWhiteSpace(name)) return false;
            scene = new ScenePreset { Id = id, Name = name, Note = note, Profile = p };
            return true;
        }

        private static void AppendField(StringBuilder sb, string key, string value)
        {
            if (sb.Length > 0) sb.Append(';');
            sb.Append(key).Append('=').Append(Uri.EscapeDataString(value ?? ""));
        }

        private static void AppendBool(StringBuilder sb, string key, bool value)
        {
            if (sb.Length > 0) sb.Append(';');
            sb.Append(key).Append('=').Append(value ? '1' : '0');
        }
    }

    // Only touch keys owned by the input panel. Preserve comments and other Rime patches.
    internal sealed class InputConfig
    {
        private readonly ConfigFile defaults, ice;
        private readonly string schemaPath;

        // Legacy Wolfff explicitly replaced the inherited list with F4 alone.
        // Only edit a simple block list (preserving its list indentation). Never flatten inline arrays or custom structures.
        private const string Hotkeys = @"(?m)^(?<keyIndent>[ \t]+)(?:""switcher/hotkeys""|'switcher/hotkeys'|switcher/hotkeys)[ \t]*:[ \t]*(?:#[^\r\n]*)?\r?\n(?:[ \t]*#[^\r\n]*\r?\n)*(?<keys>(?<indent>[ \t]+)-[ \t]+[^\r\n]+(?:\r?\n|\z)(?:(?:[ \t]*#[^\r\n]*\r?\n)*(?:\k<indent>-[ \t]+[^\r\n]+(?:\r?\n|\z)))*)";
        private const string BindingsPlusBlock = @"(?m)^(?<header>(?<keyIndent>[ \t]+)(?:""key_binder/bindings/\+""|'key_binder/bindings/\+'|key_binder/bindings/\+)[ \t]*:[ \t]*(?:#[^\r\n]*)?\r?\n)(?<items>(?:[ \t]*#[^\r\n]*\r?\n)*(?<indent>[ \t]+)-[ \t]+[^\r\n]+(?:\r?\n|\z)(?:(?:[ \t]*#[^\r\n]*\r?\n)*(?:\k<indent>-[ \t]+[^\r\n]+(?:\r?\n|\z)))*)";
        private const string CommaBindingPattern = @"(?m)^[ \t]+-[ \t]+\{[^\r\n]*(?:accept[ \t]*:[ \t]*(?:""comma""|'comma'|comma)(?=[ \t,}])[^\r\n]*send[ \t]*:[ \t]*(?:""Page_Up""|'Page_Up'|Page_Up)(?=[ \t,}])|send[ \t]*:[ \t]*(?:""Page_Up""|'Page_Up'|Page_Up)(?=[ \t,}])[^\r\n]*accept[ \t]*:[ \t]*(?:""comma""|'comma'|comma)(?=[ \t,}]))[^\r\n]*\}[ \t]*(?:#[^\r\n]*)?(?:\r?\n|\z)";
        private const string PeriodBindingPattern = @"(?m)^[ \t]+-[ \t]+\{[^\r\n]*(?:accept[ \t]*:[ \t]*(?:""period""|'period'|period)(?=[ \t,}])[^\r\n]*send[ \t]*:[ \t]*(?:""Page_Down""|'Page_Down'|Page_Down)(?=[ \t,}])|send[ \t]*:[ \t]*(?:""Page_Down""|'Page_Down'|Page_Down)(?=[ \t,}])[^\r\n]*accept[ \t]*:[ \t]*(?:""period""|'period'|period)(?=[ \t,}]))[^\r\n]*\}[ \t]*(?:#[^\r\n]*)?(?:\r?\n|\z)";
        private const string BracketLeftBindingPattern = @"(?m)^[ \t]+-[ \t]+\{[^\r\n]*(?:accept[ \t]*:[ \t]*(?:""bracketleft""|'bracketleft'|bracketleft)(?=[ \t,}])[^\r\n]*send[ \t]*:[ \t]*(?:""Page_Up""|'Page_Up'|Page_Up)(?=[ \t,}])|send[ \t]*:[ \t]*(?:""Page_Up""|'Page_Up'|Page_Up)(?=[ \t,}])[^\r\n]*accept[ \t]*:[ \t]*(?:""bracketleft""|'bracketleft'|bracketleft)(?=[ \t,}]))[^\r\n]*\}[ \t]*(?:#[^\r\n]*)?(?:\r?\n|\z)";
        private const string BracketRightBindingPattern = @"(?m)^[ \t]+-[ \t]+\{[^\r\n]*(?:accept[ \t]*:[ \t]*(?:""bracketright""|'bracketright'|bracketright)(?=[ \t,}])[^\r\n]*send[ \t]*:[ \t]*(?:""Page_Down""|'Page_Down'|Page_Down)(?=[ \t,}])|send[ \t]*:[ \t]*(?:""Page_Down""|'Page_Down'|Page_Down)(?=[ \t,}])[^\r\n]*accept[ \t]*:[ \t]*(?:""bracketright""|'bracketright'|bracketright)(?=[ \t,}]))[^\r\n]*\}[ \t]*(?:#[^\r\n]*)?(?:\r?\n|\z)";

        public readonly bool CanEditHotkeys, AlternateMenu;
        public readonly bool CanEditCommaPage;
        public readonly bool CanEditKaomoji;
        public readonly InputProfile Profile;
        private readonly string hotkeyIndent;

        private const string PageKey = "menu/page_size";
        private const string LeftKey = "ascii_composer/switch_key/Shift_L";
        private const string RightKey = "ascii_composer/switch_key/Shift_R";
        private const string ControlLeftKey = "ascii_composer/switch_key/Control_L";
        private const string ControlRightKey = "ascii_composer/switch_key/Control_R";
        private const string GoodOldCapsKey = "ascii_composer/good_old_caps_lock";
        private const string CapsKey = "ascii_composer/switch_key/Caps_Lock";
        private const string FoldOptionsKey = "switcher/fold_options";
        private const string DigitSepActionKey = "punctuator/digit_separator_action";
        private const string SelectFirstCharKey = "key_binder/select_first_character";
        private const string SelectLastCharKey = "key_binder/select_last_character";

        private const string ReturnKeyName = "editor/bindings/Return";
        private const string LanguageKey = "switches/@0/reset";
        private const string PunctKey = "switches/@1/reset";
        private const string TraditionalKey = "switches/@2/reset";
        private const string EmojiKey = "switches/@3/reset";
        private const string FullShapeKey = "switches/@4/reset";
        private const string SearchSingleKey = "switches/@5/reset";
        private const string TradOpenccKey = "traditionalize/opencc_config";
        private const string TradTipsKey = "traditionalize/tips";
        private const string ReduceEnglishKey = "reduce_english_filter/mode";
        private const string ReduceEnglishIdxKey = "reduce_english_filter/idx";
        private const string LongWordCountKey = "long_word_filter/count";
        private const string LongWordIdxKey = "long_word_filter/idx";
        private const string EnQualityKey = "melt_eng/initial_quality";
        private const string MaxSentencesKey = "translator/max_sentences";
        private const string EnableSentenceKey = "translator/enable_sentence";
        private const string WordCompletionKey = "translator/enable_word_completion";
        private const string UserDictKey = "translator/enable_user_dict";
        private const string EnUserDictKey = "melt_eng/enable_user_dict";
        private const string CnEnCompletionKey = "cn_en/enable_completion";
        private const string CustomPhraseCompletionKey = "custom_phrase/enable_completion";
        private const string DateTriggerKey = "date_translator/date";
        private const string TimeTriggerKey = "date_translator/time";
        private const string WeekTriggerKey = "date_translator/week";
        private const string DateTimeTriggerKey = "date_translator/datetime";
        private const string TimestampTriggerKey = "date_translator/timestamp";
        private const string LunarTriggerKey = "lunar";
        private const string UuidTriggerKey = "uuid";
        private const string NativeKey = "wolfff/native_punct";
        private const string KaoPattern = @"(?m)(^    name: kaomoji[ \t]*\r?\n(?:    [^\r\n]*\r?\n)*?    reset:[ \t]*)([01])(?=[ \t]*(?:#.*)?\r?$)";

        public string Page { get { return Profile.Page; } }
        public string Left { get { return Profile.Left; } }
        public string Right { get { return Profile.Right; } }
        public string Language { get { return Profile.Language; } }
        public bool Emoji { get { return Profile.Emoji; } }
        public bool Kaomoji { get { return Profile.Kaomoji; } }
        public bool Native { get { return Profile.Native; } }

        private static string DecodeSelectCharMode(string first, string last)
        {
            if (first == null && last == null) return "brackets";
            string f = first ?? "bracketleft";
            string l = last ?? "bracketright";
            if (f == "" && l == "") return "off";
            if (f == "bracketleft" && l == "bracketright") return "brackets";
            if (f == "minus" && l == "equal") return "minus_equal";
            if (f == "comma" && l == "period") return "comma_period";
            return f + "/" + l;
        }

        public InputConfig(string directory)
        {
            schemaPath = Path.Combine(directory, "rime_ice.schema.yaml");
            defaults = new ConfigFile(Path.Combine(directory, "default.custom.yaml"));
            ice = new ConfigFile(Path.Combine(directory, "rime_ice.custom.yaml"));

            Match match = Regex.Match(defaults.Text ?? "", Hotkeys);
            Group keys = match.Groups["keys"];
            string keyIndent = match.Groups["keyIndent"].Value;
            string indent = match.Groups["indent"].Value;
            bool validBlock = keys.Success && indent.Length >= keyIndent.Length;
            hotkeyIndent = validBlock ? indent : "";
            string escapedIndent = Regex.Escape(hotkeyIndent);
            CanEditHotkeys = validBlock && Regex.IsMatch(keys.Value, @"(?m)^" + escapedIndent + @"-[ \t]+(?:""F4""|'F4'|F4)[ \t]*(?:#[^\r\n]*)?\r?$");
            AlternateMenu = validBlock && Regex.IsMatch(keys.Value, @"(?m)^" + escapedIndent + @"-[ \t]+(?:""Control\+grave""|'Control\+grave'|Control\+grave)[ \t]*(?:#[^\r\n]*)?(?:\r?\n|\z)");

            bool hasPlusKey = YamlPatch.HasKey(defaults.Text, "key_binder/bindings/+");
            bool hasFullBindings = YamlPatch.HasKey(defaults.Text, "key_binder/bindings");
            bool commaPage = false;
            bool bracketPage = false;
            if (hasPlusKey)
            {
                Match bm = Regex.Match(defaults.Text ?? "", BindingsPlusBlock);
                bool validBindingsBlock = bm.Success && bm.Groups["indent"].Value.Length >= bm.Groups["keyIndent"].Value.Length;
                CanEditCommaPage = validBindingsBlock;
                if (validBindingsBlock)
                {
                    string items = bm.Groups["items"].Value;
                    commaPage = Regex.IsMatch(items, CommaBindingPattern) && Regex.IsMatch(items, PeriodBindingPattern);
                    bracketPage = Regex.IsMatch(items, BracketLeftBindingPattern) && Regex.IsMatch(items, BracketRightBindingPattern);
                }
            }
            else if (!hasFullBindings)
            {
                CanEditCommaPage = true;
            }
            else
            {
                CanEditCommaPage = false;
            }

            bool goodOldCaps = YamlPatch.ReadBool(defaults.Text, GoodOldCapsKey, true);
            string rawCaps = YamlPatch.ReadString(defaults.Text, CapsKey) ?? "clear";
            string digitAction = YamlPatch.ReadString(defaults.Text, DigitSepActionKey);
            string selFirst = YamlPatch.ReadString(defaults.Text, SelectFirstCharKey);
            string selLast = YamlPatch.ReadString(defaults.Text, SelectLastCharKey);
            MatchCollection kaoMatches = Regex.Matches(ice.Text ?? "", KaoPattern);
            CanEditKaomoji = kaoMatches.Count == 1;

            Profile = new InputProfile
            {
                Page = YamlPatch.ReadString(defaults.Text, PageKey) ?? "9",
                Left = YamlPatch.ReadString(defaults.Text, LeftKey) ?? "commit_code",
                Right = YamlPatch.ReadString(defaults.Text, RightKey) ?? "commit_code",
                ControlLeft = YamlPatch.ReadString(defaults.Text, ControlLeftKey) ?? "noop",
                ControlRight = YamlPatch.ReadString(defaults.Text, ControlRightKey) ?? "noop",
                CapsLock = goodOldCaps ? "upper" : rawCaps,
                ExpandMenu = !YamlPatch.ReadBool(defaults.Text, FoldOptionsKey, true),
                SmartDigitPunct = !string.Equals(digitAction, "commit", StringComparison.OrdinalIgnoreCase),
                SelectCharKey = DecodeSelectCharMode(selFirst, selLast),
                CommaPage = commaPage,
                BracketPage = bracketPage,

                ReturnKey = YamlPatch.ReadString(ice.Text, ReturnKeyName) ?? "commit_raw_input",
                Language = YamlPatch.ReadString(ice.Text, LanguageKey) ?? "remember",
                Punct = YamlPatch.ReadString(ice.Text, PunctKey) ?? "remember",
                Traditional = YamlPatch.ReadString(ice.Text, TraditionalKey) ?? "remember",
                FullShape = YamlPatch.ReadString(ice.Text, FullShapeKey) ?? "remember",
                TradOpencc = YamlPatch.ReadString(ice.Text, TradOpenccKey) ?? "s2t.json",
                TradTips = YamlPatch.ReadString(ice.Text, TradTipsKey) ?? "none",
                ReduceEnglish = YamlPatch.ReadString(ice.Text, ReduceEnglishKey) ?? "custom",
                ReduceEnglishIdx = YamlPatch.ReadString(ice.Text, ReduceEnglishIdxKey) ?? "2",
                LongWordCount = YamlPatch.ReadString(ice.Text, LongWordCountKey) ?? "2",
                LongWordIdx = YamlPatch.ReadString(ice.Text, LongWordIdxKey) ?? "4",
                EnQuality = YamlPatch.ReadString(ice.Text, EnQualityKey) ?? "1.1",
                MaxSentences = YamlPatch.ReadString(ice.Text, MaxSentencesKey) ?? "1",
                Emoji = YamlPatch.ReadString(ice.Text, EmojiKey) != "0",
                Kaomoji = CanEditKaomoji ? kaoMatches[0].Groups[2].Value != "0" : false,
                Native = YamlPatch.ReadBool(ice.Text, NativeKey, false),
                WordCompletion = YamlPatch.ReadBool(ice.Text, WordCompletionKey, true),
                EnableSentence = YamlPatch.ReadBool(ice.Text, EnableSentenceKey, true),
                UserDict = YamlPatch.ReadBool(ice.Text, UserDictKey, true),
                EnUserDict = YamlPatch.ReadBool(ice.Text, EnUserDictKey, false),
                CnEnCompletion = YamlPatch.ReadBool(ice.Text, CnEnCompletionKey, true),
                CustomPhraseCompletion = YamlPatch.ReadBool(ice.Text, CustomPhraseCompletionKey, false),
                SearchSingleChar = YamlPatch.ReadString(ice.Text, SearchSingleKey) == "1",
                DateKey = YamlPatch.ReadString(ice.Text, DateTriggerKey) ?? "rq",
                TimeKey = YamlPatch.ReadString(ice.Text, TimeTriggerKey) ?? "sj",
                WeekKey = YamlPatch.ReadString(ice.Text, WeekTriggerKey) ?? "xq",
                DateTimeKey = YamlPatch.ReadString(ice.Text, DateTimeTriggerKey) ?? "dt",
                TimestampKey = YamlPatch.ReadString(ice.Text, TimestampTriggerKey) ?? "ts",
                LunarKey = YamlPatch.ReadString(ice.Text, LunarTriggerKey) ?? "nl",
                UuidKey = YamlPatch.ReadString(ice.Text, UuidTriggerKey) ?? "uuid"
            };
        }

        private const string FiltersBlock = @"(?m)^(?<keyIndent>[ \t]+)(?:""engine/filters""|'engine/filters'|engine/filters)[ \t]*:[ \t]*(?:#[^\r\n]*)?\r?\n(?:[ \t]*#[^\r\n]*\r?\n)*(?<items>(?<indent>[ \t]+)-[ \t]+[^\r\n]+(?:\r?\n|\z)(?:(?:[ \t]*#[^\r\n]*\r?\n)*(?:\k<indent>-[ \t]+[^\r\n]+(?:\r?\n|\z)))*)";
        private const string PhrasePosPattern = @"(?m)^[ \t]*(?:-[ \t]+|""engine/filters[^""]*""[ \t]*:|'engine/filters[^']*'[ \t]*:|engine/filters[^\r\n:]*:)[ \t]*[""']?lua_filter@\*phrase_pos[""']?[ \t]*(?:#[^\r\n]*)?\r?$";

        private static string EnsurePhrasePosFilter(string iceText)
        {
            if (string.IsNullOrWhiteSpace(iceText)) throw new InvalidDataException("请先安装或合并 rime_ice.custom.yaml 模板，再设置候选位置。");
            if (Regex.IsMatch(iceText, PhrasePosPattern)) return iceText;
            string nl = iceText.Contains("\r\n") ? "\r\n" : "\n";
            Match m = Regex.Match(iceText, FiltersBlock);
            if (m.Success && m.Groups["indent"].Value.Length >= m.Groups["keyIndent"].Value.Length)
            {
                Group items = m.Groups["items"];
                string indent = m.Groups["indent"].Value;
                string prefix = items.Value.EndsWith("\n", StringComparison.Ordinal) ? "" : nl;
                return iceText.Insert(items.Index + items.Length, prefix + indent + "- lua_filter@*phrase_pos" + nl);
            }
            if (YamlPatch.HasKey(iceText, "engine/filters/@after last") || YamlPatch.HasKey(iceText, "engine/filters"))
                throw new InvalidDataException("已有自定义滤镜占用挂载位置，请先在 engine/filters 中手动添加 lua_filter@*phrase_pos。");
            return YamlPatch.PatchString(iceText, "engine/filters/@after last", "lua_filter@*phrase_pos");
        }

        private static string PatchPagingPair(string d, bool enable, string prevKey, string nextKey,
            string prevPattern, string nextPattern)
        {
            string nl = d.Contains("\r\n") ? "\r\n" : "\n";
            Match bm = Regex.Match(d, BindingsPlusBlock);
            bool hasBlock = bm.Success && bm.Groups["indent"].Value.Length >= bm.Groups["keyIndent"].Value.Length;
            if (hasBlock)
            {
                Group items = bm.Groups["items"];
                string indent = bm.Groups["indent"].Value;
                if (enable)
                {
                    StringBuilder add = new StringBuilder();
                    if (!Regex.IsMatch(items.Value, prevPattern))
                        add.Append(indent).Append("- { when: has_menu, accept: ").Append(prevKey).Append(", send: Page_Up }").Append(nl);
                    if (!Regex.IsMatch(items.Value, nextPattern))
                        add.Append(indent).Append("- { when: has_menu, accept: ").Append(nextKey).Append(", send: Page_Down }").Append(nl);
                    if (add.Length == 0) return d;
                    string prefix = items.Value.EndsWith("\n", StringComparison.Ordinal) ? "" : nl;
                    return d.Insert(items.Index + items.Length, prefix + add.ToString());
                }
                string cleaned = Regex.Replace(items.Value, prevPattern, "");
                cleaned = Regex.Replace(cleaned, nextPattern, "");
                if (!Regex.IsMatch(cleaned, @"(?m)^[ \t]+-[ \t]+"))
                {
                    return d.Remove(bm.Index, bm.Length);
                }
                return d.Remove(items.Index, items.Length).Insert(items.Index, cleaned);
            }
            if (!enable) return d;
            string block = "  \"key_binder/bindings/+\":" + nl
                + "    - { when: has_menu, accept: " + prevKey + ", send: Page_Up }" + nl
                + "    - { when: has_menu, accept: " + nextKey + ", send: Page_Down }";
            Match patchMatch = Regex.Match(d, "(?m)^patch:[^\\r\\n]*");
            if (patchMatch.Success)
            {
                int insertPos = patchMatch.Index + patchMatch.Length;
                return d.Insert(insertPos, nl + block);
            }
            return "patch:" + nl + block + nl + d;
        }

        private static readonly HashSet<string> YamlReservedScalars = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "true", "false", "yes", "no", "on", "off", "y", "n", "null"
        };

        private static string PatchOptionalString(string yaml, string key, string nextVal, string schemaDefault)
        {
            return nextVal == schemaDefault ? YamlPatch.RemoveKey(yaml, key) : YamlPatch.PatchString(yaml, key, nextVal);
        }

        // Quote YAML 1.1 boolean/null/numeric trigger words so yaml-cpp always parses them as strings.
        private static string PatchTriggerString(string yaml, string key, string nextVal, string schemaDefault)
        {
            if (nextVal == schemaDefault) return YamlPatch.RemoveKey(yaml, key);
            if (YamlReservedScalars.Contains(nextVal) || Regex.IsMatch(nextVal, "^[0-9._-]+$"))
                return YamlPatch.PatchScalar(yaml, key, YamlPatch.Quote(nextVal), "\"(?:[^\"\\\\]|\\\\.)*\"|'(?:[^']|'')*'|[^#\\r\\n]*?");
            return YamlPatch.PatchString(yaml, key, nextVal);
        }

        public bool PreparePhrasePos(Action<ConfigFile, string> add)
        {
            string updated = EnsurePhrasePosFilter(ice.Text);
            if (updated == ice.Text) return false;
            add(ice, updated);
            return true;
        }

        private static void VerifySwitchIndex(MatchCollection switches, int index, string expectedName)
        {
            if (switches.Count <= index || switches[index].Groups[1].Value != expectedName)
                throw new InvalidDataException("雾凇开关顺序已变化，已停止保存。");
        }

        public void PrepareChanges(InputProfile next, bool alternateMenu, bool ensurePhrasePos, Action<ConfigFile, string> add)
        {
            if (next == null) throw new ArgumentNullException("next");
            string d = defaults.Text, i = ice.Text;
            if (d == null || i == null) throw new InvalidDataException("缺少个人配置文件，请检查用户目录。");

            if (CanEditHotkeys && AlternateMenu != alternateMenu)
            {
                Group keys = Regex.Match(d, Hotkeys).Groups["keys"];
                string gravePattern = @"(?m)^" + Regex.Escape(hotkeyIndent) + @"-[ \t]+(?:""Control\+grave""|'Control\+grave'|Control\+grave)[ \t]*(?:#[^\r\n]*)?(?:\r?\n|\z)";
                string updated = alternateMenu
                    ? hotkeyIndent + "- Control+grave" + (d.Contains("\r\n") ? "\r\n" : "\n") + keys.Value
                    : Regex.Replace(keys.Value, gravePattern, "");
                d = d.Remove(keys.Index, keys.Length).Insert(keys.Index, updated);
            }
            if (Profile.Page != next.Page) d = YamlPatch.PatchString(d, PageKey, next.Page);
            if (Profile.Left != next.Left) d = YamlPatch.PatchString(d, LeftKey, next.Left);
            if (Profile.Right != next.Right) d = YamlPatch.PatchString(d, RightKey, next.Right);
            if (Profile.ControlLeft != next.ControlLeft) d = PatchOptionalString(d, ControlLeftKey, next.ControlLeft, "noop");
            if (Profile.ControlRight != next.ControlRight) d = PatchOptionalString(d, ControlRightKey, next.ControlRight, "noop");
            if (Profile.CapsLock != next.CapsLock)
            {
                if (next.CapsLock == "upper")
                {
                    d = YamlPatch.PatchBool(d, GoodOldCapsKey, true);
                }
                else
                {
                    d = YamlPatch.PatchBool(d, GoodOldCapsKey, false);
                    d = YamlPatch.PatchString(d, CapsKey, next.CapsLock);
                }
            }
            if (Profile.ExpandMenu != next.ExpandMenu)
                d = YamlPatch.PatchBool(d, FoldOptionsKey, !next.ExpandMenu);
            if (Profile.SmartDigitPunct != next.SmartDigitPunct)
                d = next.SmartDigitPunct ? YamlPatch.RemoveKey(d, DigitSepActionKey) : YamlPatch.PatchString(d, DigitSepActionKey, "commit");
            if (Profile.SelectCharKey != next.SelectCharKey)
            {
                if (next.SelectCharKey == "brackets")
                {
                    d = YamlPatch.RemoveKey(d, SelectFirstCharKey);
                    d = YamlPatch.RemoveKey(d, SelectLastCharKey);
                }
                else if (next.SelectCharKey == "minus_equal")
                {
                    d = YamlPatch.PatchString(d, SelectFirstCharKey, "minus");
                    d = YamlPatch.PatchString(d, SelectLastCharKey, "equal");
                }
                else if (next.SelectCharKey == "comma_period")
                {
                    d = YamlPatch.PatchString(d, SelectFirstCharKey, "comma");
                    d = YamlPatch.PatchString(d, SelectLastCharKey, "period");
                }
                else if (next.SelectCharKey == "off")
                {
                    d = YamlPatch.PatchString(d, SelectFirstCharKey, "");
                    d = YamlPatch.PatchString(d, SelectLastCharKey, "");
                }
                else if (next.SelectCharKey != null && next.SelectCharKey.Contains("/"))
                {
                    string[] pair = next.SelectCharKey.Split(new char[] { '/' }, 2);
                    d = YamlPatch.PatchString(d, SelectFirstCharKey, pair[0]);
                    d = YamlPatch.PatchString(d, SelectLastCharKey, pair[1]);
                }
            }
            if (CanEditCommaPage && Profile.CommaPage != next.CommaPage)
                d = PatchPagingPair(d, next.CommaPage, "comma", "period", CommaBindingPattern, PeriodBindingPattern);
            if (CanEditCommaPage && Profile.BracketPage != next.BracketPage)
                d = PatchPagingPair(d, next.BracketPage, "bracketleft", "bracketright", BracketLeftBindingPattern, BracketRightBindingPattern);

            bool chLang = Profile.Language != next.Language;
            bool chPunct = Profile.Punct != next.Punct;
            bool chTrad = Profile.Traditional != next.Traditional;
            bool chEmoji = Profile.Emoji != next.Emoji;
            bool chFull = Profile.FullShape != next.FullShape;
            bool chSingle = Profile.SearchSingleChar != next.SearchSingleChar;
            if (chLang || chPunct || chTrad || chEmoji || chFull || chSingle)
            {
                if (!File.Exists(schemaPath))
                    throw new InvalidDataException("找不到 rime_ice.schema.yaml，无法校验雾凇开关顺序，已停止保存。");
                string schema = File.ReadAllText(schemaPath);
                string block = Regex.Match(schema, @"(?m)^switches:[^\r\n]*\r?\n(?:(?:[ \t#][^\r\n]*)?\r?\n)*").Value;
                MatchCollection switches = Regex.Matches(block, @"(?m)^  - name: (\w+)");
                if (chLang) VerifySwitchIndex(switches, 0, "ascii_mode");
                if (chPunct) VerifySwitchIndex(switches, 1, "ascii_punct");
                if (chTrad) VerifySwitchIndex(switches, 2, "traditionalization");
                if (chEmoji) VerifySwitchIndex(switches, 3, "emoji");
                if (chFull) VerifySwitchIndex(switches, 4, "full_shape");
                if (chSingle) VerifySwitchIndex(switches, 5, "search_single_char");
            }

            if (chLang) i = PatchOptionalString(i, LanguageKey, next.Language, "remember");
            if (chPunct) i = PatchOptionalString(i, PunctKey, next.Punct, "remember");
            if (chTrad) i = PatchOptionalString(i, TraditionalKey, next.Traditional, "remember");
            if (chEmoji) i = next.Emoji ? YamlPatch.RemoveKey(i, EmojiKey) : YamlPatch.PatchString(i, EmojiKey, "0");
            if (chFull) i = PatchOptionalString(i, FullShapeKey, next.FullShape, "remember");
            if (chSingle) i = next.SearchSingleChar ? YamlPatch.PatchString(i, SearchSingleKey, "1") : YamlPatch.RemoveKey(i, SearchSingleKey);

            if (Profile.TradOpencc != next.TradOpencc) i = PatchOptionalString(i, TradOpenccKey, next.TradOpencc, "s2t.json");
            if (Profile.TradTips != next.TradTips) i = PatchOptionalString(i, TradTipsKey, next.TradTips, "none");
            if (Profile.ReduceEnglish != next.ReduceEnglish) i = PatchOptionalString(i, ReduceEnglishKey, next.ReduceEnglish, "custom");
            if (Profile.ReduceEnglishIdx != next.ReduceEnglishIdx) i = PatchOptionalString(i, ReduceEnglishIdxKey, next.ReduceEnglishIdx, "2");
            if (Profile.LongWordCount != next.LongWordCount) i = PatchOptionalString(i, LongWordCountKey, next.LongWordCount, "2");
            if (Profile.LongWordIdx != next.LongWordIdx) i = PatchOptionalString(i, LongWordIdxKey, next.LongWordIdx, "4");
            if (Profile.EnQuality != next.EnQuality) i = PatchOptionalString(i, EnQualityKey, next.EnQuality, "1.1");
            if (Profile.MaxSentences != next.MaxSentences) i = PatchOptionalString(i, MaxSentencesKey, next.MaxSentences, "1");
            if (Profile.ReturnKey != next.ReturnKey) i = PatchOptionalString(i, ReturnKeyName, next.ReturnKey, "commit_raw_input");

            if (Profile.WordCompletion != next.WordCompletion)
                i = next.WordCompletion ? YamlPatch.RemoveKey(i, WordCompletionKey) : YamlPatch.PatchBool(i, WordCompletionKey, false);
            if (Profile.EnableSentence != next.EnableSentence)
                i = next.EnableSentence ? YamlPatch.RemoveKey(i, EnableSentenceKey) : YamlPatch.PatchBool(i, EnableSentenceKey, false);
            if (Profile.UserDict != next.UserDict)
                i = next.UserDict ? YamlPatch.RemoveKey(i, UserDictKey) : YamlPatch.PatchBool(i, UserDictKey, false);
            if (Profile.EnUserDict != next.EnUserDict)
                i = next.EnUserDict ? YamlPatch.PatchBool(i, EnUserDictKey, true) : YamlPatch.RemoveKey(i, EnUserDictKey);
            if (Profile.CnEnCompletion != next.CnEnCompletion)
                i = next.CnEnCompletion ? YamlPatch.RemoveKey(i, CnEnCompletionKey) : YamlPatch.PatchBool(i, CnEnCompletionKey, false);
            if (Profile.CustomPhraseCompletion != next.CustomPhraseCompletion)
                i = next.CustomPhraseCompletion ? YamlPatch.PatchBool(i, CustomPhraseCompletionKey, true) : YamlPatch.RemoveKey(i, CustomPhraseCompletionKey);
            if (Profile.Native != next.Native)
                i = next.Native ? YamlPatch.PatchBool(i, NativeKey, true) : YamlPatch.RemoveKey(i, NativeKey);

            if (Profile.DateKey != next.DateKey) i = PatchTriggerString(i, DateTriggerKey, next.DateKey, "rq");
            if (Profile.TimeKey != next.TimeKey) i = PatchTriggerString(i, TimeTriggerKey, next.TimeKey, "sj");
            if (Profile.WeekKey != next.WeekKey) i = PatchTriggerString(i, WeekTriggerKey, next.WeekKey, "xq");
            if (Profile.DateTimeKey != next.DateTimeKey) i = PatchTriggerString(i, DateTimeTriggerKey, next.DateTimeKey, "dt");
            if (Profile.TimestampKey != next.TimestampKey) i = PatchTriggerString(i, TimestampTriggerKey, next.TimestampKey, "ts");
            if (Profile.LunarKey != next.LunarKey) i = PatchTriggerString(i, LunarTriggerKey, next.LunarKey, "nl");
            if (Profile.UuidKey != next.UuidKey) i = PatchTriggerString(i, UuidTriggerKey, next.UuidKey, "uuid");

            if (CanEditKaomoji && Profile.Kaomoji != next.Kaomoji)
            {
                if (Regex.Matches(i, KaoPattern).Count != 1) throw new InvalidDataException("无法定位颜文字开关，已停止保存。");
                i = Regex.Replace(i, KaoPattern, "${1}" + (next.Kaomoji ? "1" : "0"));
            }
            if (ensurePhrasePos) i = EnsurePhrasePosFilter(i);
            if (d != defaults.Text) add(defaults, d);
            if (i != ice.Text) add(ice, i);
        }

        public static bool ApplySceneToDisk(string userDir, ScenePreset scene)
        {
            if (scene == null || scene.Profile == null) throw new ArgumentNullException("scene");
            InputConfig cfg = new InputConfig(userDir);
            if (cfg.Profile.EqualsProfile(scene.Profile, cfg.CanEditCommaPage, cfg.CanEditKaomoji))
                return false;
            var changes = new List<KeyValuePair<ConfigFile, string>>();
            cfg.PrepareChanges(scene.Profile, cfg.AlternateMenu, false,
                delegate(ConfigFile file, string text) { changes.Add(new KeyValuePair<ConfigFile, string>(file, text)); });
            if (changes.Count == 0) return false;
            ConfigFile.SaveAll(changes);
            return true;
        }
    }
}
