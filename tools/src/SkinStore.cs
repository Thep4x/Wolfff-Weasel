using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media;

namespace RimeBar
{
    public class WeaselSkin : INotifyPropertyChanged
    {
        private string _id;
        private string _name;
        private string _author;
        private string _colorFormat;
        private bool _isActiveLight;
        private bool _isActiveDark;
        private bool _isBuiltIn;
        private readonly List<KeyValuePair<string, string>> _properties = new List<KeyValuePair<string, string>>();
        private SolidColorBrush _swatchBack;
        private SolidColorBrush _swatchBorder;
        private SolidColorBrush _swatchHiliteBack;
        private SolidColorBrush _swatchAccent;

        public string Id { get { return _id; } set { _id = value; OnPropertyChanged("Id"); } }
        public string Name { get { return _name; } set { _name = value; OnPropertyChanged("Name"); OnPropertyChanged("DisplayName"); } }
        public string Author { get { return _author; } set { _author = value; OnPropertyChanged("Author"); } }
        public string ColorFormat { get { return _colorFormat; } set { _colorFormat = value; OnPropertyChanged("ColorFormat"); NotifyColorsChanged(); } }

        public bool IsBuiltIn
        {
            get { return _isBuiltIn; }
            set { _isBuiltIn = value; OnPropertyChanged("IsBuiltIn"); OnPropertyChanged("GroupName"); }
        }

        public string GroupName
        {
            get { return _isBuiltIn ? "小狼毫默认" : "自定义皮肤"; }
        }

        public bool IsActiveLight
        {
            get { return _isActiveLight; }
            set { _isActiveLight = value; OnPropertyChanged("IsActiveLight"); OnPropertyChanged("StatusBadge"); }
        }

        public bool IsActiveDark
        {
            get { return _isActiveDark; }
            set { _isActiveDark = value; OnPropertyChanged("IsActiveDark"); OnPropertyChanged("StatusBadge"); }
        }

        public string DisplayName
        {
            get { return string.IsNullOrWhiteSpace(_name) ? _id : _name; }
        }

        public string StatusBadge
        {
            get
            {
                if (_isActiveLight && _isActiveDark) return "默认 / 深色";
                if (_isActiveLight) return "当前默认";
                if (_isActiveDark) return "深色模式";
                return "";
            }
        }

        public List<KeyValuePair<string, string>> Properties { get { return _properties; } }

        public SolidColorBrush SwatchBack
        {
            get
            {
                if (_swatchBack == null) _swatchBack = Theme.FrozenBrush(GetColor("back_color", Colors.White));
                return _swatchBack;
            }
        }

        public SolidColorBrush SwatchBorder
        {
            get
            {
                if (_swatchBorder == null) _swatchBorder = Theme.FrozenBrush(GetColor("border_color", GetColor("back_color", Color.FromRgb(211, 216, 230))));
                return _swatchBorder;
            }
        }

        public SolidColorBrush SwatchHiliteBack
        {
            get
            {
                if (_swatchHiliteBack == null) _swatchHiliteBack = Theme.FrozenBrush(GetColor("hilited_candidate_back_color", GetColor("hilited_back_color", Color.FromRgb(226, 230, 248))));
                return _swatchHiliteBack;
            }
        }

        public SolidColorBrush SwatchAccent
        {
            get
            {
                if (_swatchAccent == null)
                {
                    Color c = GetColor("hilited_mark_color",
                        GetColor("hilited_label_color",
                        GetColor("hilited_candidate_label_color",
                        GetColor("hilited_candidate_text_color", Color.FromRgb(114, 135, 253)))));
                    _swatchAccent = Theme.FrozenBrush(c);
                }
                return _swatchAccent;
            }
        }

        public string GetProp(string key)
        {
            for (int i = 0; i < _properties.Count; i++)
            {
                if (string.Equals(_properties[i].Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return _properties[i].Value;
                }
            }
            return null;
        }

        public void SetPropSilent(string key, string value)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            string cleanKey = key.Trim();
            string cleanVal = (value ?? "").Trim();

            if (cleanKey.Equals("name", StringComparison.OrdinalIgnoreCase))
            {
                _name = cleanVal;
                return;
            }
            if (cleanKey.Equals("author", StringComparison.OrdinalIgnoreCase))
            {
                _author = cleanVal;
                return;
            }
            if (cleanKey.Equals("color_format", StringComparison.OrdinalIgnoreCase))
            {
                _colorFormat = cleanVal.ToLowerInvariant();
                return;
            }

            for (int i = 0; i < _properties.Count; i++)
            {
                if (string.Equals(_properties[i].Key, cleanKey, StringComparison.OrdinalIgnoreCase))
                {
                    _properties[i] = new KeyValuePair<string, string>(cleanKey, cleanVal);
                    return;
                }
            }
            _properties.Add(new KeyValuePair<string, string>(cleanKey, cleanVal));
        }

        public void SetProp(string key, string value)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            string cleanKey = key.Trim();
            SetPropSilent(cleanKey, value);
            if (cleanKey.Equals("name", StringComparison.OrdinalIgnoreCase))
            {
                OnPropertyChanged("Name");
                OnPropertyChanged("DisplayName");
            }
            else if (cleanKey.Equals("author", StringComparison.OrdinalIgnoreCase))
            {
                OnPropertyChanged("Author");
            }
            else if (cleanKey.Equals("color_format", StringComparison.OrdinalIgnoreCase))
            {
                OnPropertyChanged("ColorFormat");
                NotifyColorsChanged();
            }
            else
            {
                NotifyColorsChanged();
            }
        }

        public Color GetColor(string key, Color fallback)
        {
            string raw = GetProp(key);
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            Color parsed;
            if (SkinStore.TryParseWeaselColor(raw, ColorFormat, out parsed))
            {
                return parsed;
            }
            return fallback;
        }

        public string FormatPropertiesText()
        {
            StringBuilder sb = new StringBuilder();
            foreach (KeyValuePair<string, string> kv in _properties)
            {
                sb.Append(kv.Key).Append(": ").Append(kv.Value).Append('\n');
            }
            return sb.ToString().TrimEnd('\n');
        }

        public void ReplacePropertiesFromText(string text)
        {
            _properties.Clear();
            if (!string.IsNullOrWhiteSpace(text))
            {
                string[] lines = text.Replace("\r\n", "\n").Split('\n');
                foreach (string rawLine in lines)
                {
                    string k, v;
                    if (SkinStore.TryParseKeyValueLine(rawLine, out k, out v))
                    {
                        SetPropSilent(k, SkinStore.NormalizeColorValue(v));
                    }
                }
            }
            OnPropertyChanged("Name");
            OnPropertyChanged("DisplayName");
            OnPropertyChanged("Author");
            OnPropertyChanged("ColorFormat");
            NotifyColorsChanged();
        }

        public void NotifyColorsChanged()
        {
            _swatchBack = null;
            _swatchBorder = null;
            _swatchHiliteBack = null;
            _swatchAccent = null;
            OnPropertyChanged("SwatchBack");
            OnPropertyChanged("SwatchBorder");
            OnPropertyChanged("SwatchHiliteBack");
            OnPropertyChanged("SwatchAccent");
        }

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged(string propName)
        {
            if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(propName));
        }
    }

    public static class SkinStore
    {
        private static readonly Regex ValidIdRegex = new Regex("^[A-Za-z0-9_-]+$", RegexOptions.Compiled);
        private static readonly Regex HexColorRegex = new Regex("^(?:0[xX]|#)([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$", RegexOptions.Compiled);
        private static readonly HashSet<string> ColorIndicatorKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "back_color", "border_color", "text_color", "candidate_text_color",
            "hilited_text_color", "hilited_back_color", "hilited_candidate_back_color",
            "hilited_candidate_text_color", "label_color", "comment_text_color", "hilited_mark_color"
        };

        public static bool IsValidSkinId(string id)
        {
            return !string.IsNullOrWhiteSpace(id) && ValidIdRegex.IsMatch(id.Trim());
        }

        public static string NormalizeColorValue(string value)
        {
            string v = (value ?? "").Trim();
            if (v.StartsWith("#") && HexColorRegex.IsMatch(v))
            {
                return "0x" + v.Substring(1).ToUpperInvariant();
            }
            return v;
        }

        // Supports Weasel's three color_format modes:
        // - rgba: 0xRRGGBB (opaque) or 0xRRGGBBAA
        // - argb: 0xRRGGBB (opaque) or 0xAARRGGBB
        // - abgr (default when color_format is omitted): 0xBBGGRR (opaque) or 0xAABBGGRR
        public static bool TryParseWeaselColor(string raw, string colorFormat, out Color color)
        {
            color = Colors.Transparent;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string s = YamlPatch.Unquote(YamlPatch.StripInlineComment(raw)).Trim();
            Match m = HexColorRegex.Match(s);
            if (!m.Success) return false;

            string hex = m.Groups[1].Value;
            string fmt = string.IsNullOrWhiteSpace(colorFormat) ? "abgr" : colorFormat.Trim().ToLowerInvariant();
            try
            {
                if (hex.Length == 6)
                {
                    byte b0 = byte.Parse(hex.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    byte b1 = byte.Parse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    byte b2 = byte.Parse(hex.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    if (fmt == "rgba" || fmt == "argb")
                    {
                        color = Color.FromArgb(255, b0, b1, b2);
                    }
                    else
                    {
                        color = Color.FromArgb(255, b2, b1, b0);
                    }
                    return true;
                }
                else
                {
                    byte b0 = byte.Parse(hex.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    byte b1 = byte.Parse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    byte b2 = byte.Parse(hex.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    byte b3 = byte.Parse(hex.Substring(6, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    if (fmt == "rgba")
                    {
                        color = Color.FromArgb(b3, b0, b1, b2);
                    }
                    else if (fmt == "argb")
                    {
                        color = Color.FromArgb(b0, b1, b2, b3);
                    }
                    else
                    {
                        color = Color.FromArgb(b0, b3, b2, b1);
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static int CountIndent(string line)
        {
            int count = 0;
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] == ' ') count++;
                else if (line[i] == '\t') count += 2;
                else break;
            }
            return count;
        }

        public static bool TryParseKeyValueLine(string rawLine, out string key, out string value)
        {
            key = null;
            value = null;
            string cleaned = YamlPatch.StripInlineComment(rawLine).Trim();
            if (string.IsNullOrEmpty(cleaned) || cleaned.StartsWith("-")) return false;

            int colonIdx = -1;
            bool inSingle = false;
            bool inDouble = false;
            for (int i = 0; i < cleaned.Length; i++)
            {
                char ch = cleaned[i];
                if (ch == '\'' && !inDouble) inSingle = !inSingle;
                else if (ch == '"' && !inSingle && !YamlPatch.IsEscaped(cleaned, i)) inDouble = !inDouble;
                else if (ch == ':' && !inSingle && !inDouble)
                {
                    if (i + 1 == cleaned.Length || char.IsWhiteSpace(cleaned[i + 1]))
                    {
                        colonIdx = i;
                        break;
                    }
                }
            }
            if (colonIdx <= 0) return false;

            key = YamlPatch.Unquote(cleaned.Substring(0, colonIdx)).Trim();
            value = YamlPatch.Unquote(cleaned.Substring(colonIdx + 1)).Trim();
            return !string.IsNullOrEmpty(key);
        }

        // Parses skins from any standard Weasel YAML format:
        // 1) "preset_color_schemes/<id>": ... (weasel.custom.yaml flat patch)
        // 2) preset_color_schemes: / preset_color_schemes/+: with nested <id>: blocks (e.g. xxd.weasel.yaml)
        // 3) Raw <id>: scheme blocks without preset_color_schemes wrapper
        // 4) Bare skin property lines (fallback single scheme with defaultId)
        public static List<WeaselSkin> ParseSkinsFromYaml(string yamlText, string fallbackId)
        {
            List<WeaselSkin> results = new List<WeaselSkin>();
            if (string.IsNullOrWhiteSpace(yamlText)) return results;

            string[] lines = yamlText.Replace("\r\n", "\n").Split('\n');
            Dictionary<string, WeaselSkin> byId = new Dictionary<string, WeaselSkin>(StringComparer.OrdinalIgnoreCase);

            int i = 0;
            while (i < lines.Length)
            {
                string raw = lines[i];
                string trimmed = YamlPatch.StripInlineComment(raw).Trim();
                if (string.IsNullOrEmpty(trimmed)) { i++; continue; }

                int indent = CountIndent(raw);
                string key, val;
                if (!TryParseKeyValueLine(raw, out key, out val)) { i++; continue; }

                // Format 1: "preset_color_schemes/<id>":
                if (key.StartsWith("preset_color_schemes/", StringComparison.OrdinalIgnoreCase)
                    && key != "preset_color_schemes/+" && string.IsNullOrEmpty(val))
                {
                    string schemeId = key.Substring("preset_color_schemes/".Length).Trim();
                    int nextIdx;
                    WeaselSkin skin = ReadSkinBody(lines, i + 1, indent, schemeId, out nextIdx);
                    if (skin != null && IsValidSkinId(skin.Id))
                    {
                        AddOrReplaceSkin(results, byId, skin);
                    }
                    i = nextIdx;
                    continue;
                }

                // Format 2: preset_color_schemes: or preset_color_schemes/+:
                if ((key.Equals("preset_color_schemes", StringComparison.OrdinalIgnoreCase)
                    || key.Equals("preset_color_schemes/+", StringComparison.OrdinalIgnoreCase))
                    && string.IsNullOrEmpty(val))
                {
                    int j = i + 1;
                    while (j < lines.Length)
                    {
                        string childRaw = lines[j];
                        string childTrim = YamlPatch.StripInlineComment(childRaw).Trim();
                        if (string.IsNullOrEmpty(childTrim)) { j++; continue; }
                        int childIndent = CountIndent(childRaw);
                        if (childIndent <= indent) break;

                        string childKey, childVal;
                        if (TryParseKeyValueLine(childRaw, out childKey, out childVal) && string.IsNullOrEmpty(childVal))
                        {
                            int afterBody;
                            WeaselSkin skin = ReadSkinBody(lines, j + 1, childIndent, childKey, out afterBody);
                            if (skin != null && IsValidSkinId(skin.Id))
                            {
                                AddOrReplaceSkin(results, byId, skin);
                            }
                            j = afterBody;
                        }
                        else
                        {
                            j++;
                        }
                    }
                    i = j;
                    continue;
                }

                i++;
            }

            if (results.Count > 0) return results;

            // Format 3: Raw <id>: blocks containing color keys (e.g. snippet copied from a theme repo)
            i = 0;
            while (i < lines.Length)
            {
                string raw = lines[i];
                string trimmed = YamlPatch.StripInlineComment(raw).Trim();
                if (string.IsNullOrEmpty(trimmed)) { i++; continue; }

                int indent = CountIndent(raw);
                string key, val;
                if (TryParseKeyValueLine(raw, out key, out val) && string.IsNullOrEmpty(val) && IsValidSkinId(key)
                    && !key.Equals("patch", StringComparison.OrdinalIgnoreCase)
                    && !key.Equals("style", StringComparison.OrdinalIgnoreCase)
                    && !key.Equals("layout", StringComparison.OrdinalIgnoreCase)
                    && !key.Equals("app_options", StringComparison.OrdinalIgnoreCase)
                    && !key.Equals("customization", StringComparison.OrdinalIgnoreCase))
                {
                    int nextIdx;
                    WeaselSkin skin = ReadSkinBody(lines, i + 1, indent, key, out nextIdx);
                    if (skin != null && HasColorProperties(skin))
                    {
                        AddOrReplaceSkin(results, byId, skin);
                        i = nextIdx;
                        continue;
                    }
                }
                i++;
            }

            if (results.Count > 0) return results;

            // Format 4: Bare key: value lines without a wrapper ID
            string bareId = IsValidSkinId(fallbackId) ? fallbackId.Trim() : "imported_skin";
            WeaselSkin bare = new WeaselSkin { Id = bareId };
            foreach (string raw in lines)
            {
                string k, v;
                if (TryParseKeyValueLine(raw, out k, out v) && !string.IsNullOrEmpty(v))
                {
                    bare.SetPropSilent(k, NormalizeColorValue(v));
                }
            }
            if (HasColorProperties(bare))
            {
                bare.NotifyColorsChanged();
                results.Add(bare);
            }
            return results;
        }

        private static bool HasColorProperties(WeaselSkin skin)
        {
            foreach (KeyValuePair<string, string> kv in skin.Properties)
            {
                if (ColorIndicatorKeys.Contains(kv.Key)) return true;
            }
            return false;
        }

        private static WeaselSkin ReadSkinBody(string[] lines, int startIdx, int parentIndent, string schemeId, out int nextIdx)
        {
            WeaselSkin skin = new WeaselSkin { Id = schemeId.Trim() };
            int i = startIdx;
            while (i < lines.Length)
            {
                string raw = lines[i];
                string trimmed = YamlPatch.StripInlineComment(raw).Trim();
                if (string.IsNullOrEmpty(trimmed)) { i++; continue; }
                int indent = CountIndent(raw);
                if (indent <= parentIndent) break;

                string k, v;
                if (TryParseKeyValueLine(raw, out k, out v) && !string.IsNullOrEmpty(v))
                {
                    skin.SetPropSilent(k, NormalizeColorValue(v));
                }
                i++;
            }
            nextIdx = i;
            if (skin.Properties.Count > 0 || !string.IsNullOrEmpty(skin.Name))
            {
                skin.NotifyColorsChanged();
                return skin;
            }
            return null;
        }

        private static void AddOrReplaceSkin(List<WeaselSkin> list, Dictionary<string, WeaselSkin> map, WeaselSkin skin)
        {
            WeaselSkin existing;
            if (map.TryGetValue(skin.Id, out existing))
            {
                int idx = list.IndexOf(existing);
                if (idx >= 0) list[idx] = skin;
                map[skin.Id] = skin;
            }
            else
            {
                list.Add(skin);
                map[skin.Id] = skin;
            }
        }

        private static bool NeedsYamlQuoting(string v)
        {
            if (string.IsNullOrEmpty(v)) return false;
            char first = v[0], last = v[v.Length - 1];
            if (char.IsWhiteSpace(first) || char.IsWhiteSpace(last)) return true;
            if ("[{*&!%@`>|?,-\"'".IndexOf(first) >= 0) return true;
            return v.IndexOfAny(new[] { ':', '#', '\n', '\r', '"', '\'' }) >= 0;
        }

        // Removes all existing preset_color_schemes blocks while keeping every other setting and comment intact.
        private static string StripExistingSkinBlocks(string text)
        {
            string nl = text.Contains("\r\n") ? "\r\n" : "\n";
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            List<string> kept = new List<string>();

            int i = 0;
            while (i < lines.Length)
            {
                string raw = lines[i];
                string trimmed = raw.Trim();

                // Drop our own section banner comment so it never duplicates on repeated saves.
                if (trimmed.StartsWith("# 主配色：") || trimmed.StartsWith("# 自定义皮肤（可由 RimeBar") || trimmed.StartsWith("# 自定义皮肤（可由 Wolfff"))
                {
                    int peek = i + 1;
                    while (peek < lines.Length && string.IsNullOrWhiteSpace(lines[peek])) peek++;
                    if (peek < lines.Length)
                    {
                        string pk, pv;
                        if (TryParseKeyValueLine(lines[peek], out pk, out pv)
                            && (pk.StartsWith("preset_color_schemes/", StringComparison.OrdinalIgnoreCase)
                                || pk.Equals("preset_color_schemes", StringComparison.OrdinalIgnoreCase)
                                || pk.Equals("preset_color_schemes/+", StringComparison.OrdinalIgnoreCase)))
                        {
                            i++;
                            continue;
                        }
                    }
                }

                string key, val;
                if (TryParseKeyValueLine(raw, out key, out val) && string.IsNullOrEmpty(val)
                    && (key.StartsWith("preset_color_schemes/", StringComparison.OrdinalIgnoreCase)
                        || key.Equals("preset_color_schemes", StringComparison.OrdinalIgnoreCase)
                        || key.Equals("preset_color_schemes/+", StringComparison.OrdinalIgnoreCase)))
                {
                    int blockIndent = CountIndent(raw);
                    int lastChildIdx = i;
                    int j = i + 1;
                    while (j < lines.Length)
                    {
                        string sub = lines[j];
                        if (string.IsNullOrWhiteSpace(sub))
                        {
                            j++;
                            continue;
                        }
                        if (CountIndent(sub) <= blockIndent) break;
                        lastChildIdx = j;
                        j++;
                    }
                    i = lastChildIdx + 1;
                    // Avoid accumulating duplicate blank lines when a blank line already precedes the removed block.
                    if (kept.Count > 0 && string.IsNullOrWhiteSpace(kept[kept.Count - 1]))
                    {
                        while (i < lines.Length && string.IsNullOrWhiteSpace(lines[i])) i++;
                    }
                    continue;
                }

                kept.Add(raw);
                i++;
            }

            while (kept.Count > 0 && string.IsNullOrWhiteSpace(kept[kept.Count - 1]))
            {
                kept.RemoveAt(kept.Count - 1);
            }
            return string.Join(nl, kept.ToArray());
        }

        private static void AppendSkinBlock(StringBuilder sb, WeaselSkin skin, string nl, bool flatPatchKey)
        {
            if (flatPatchKey)
            {
                sb.Append("  \"preset_color_schemes/").Append(skin.Id).Append("\":").Append(nl);
            }
            else
            {
                sb.Append("    ").Append(skin.Id).Append(':').Append(nl);
            }
            string propIndent = flatPatchKey ? "    " : "      ";
            if (!string.IsNullOrWhiteSpace(skin.Name))
                sb.Append(propIndent).Append("name: ").Append(YamlPatch.Quote(skin.Name)).Append(nl);
            if (!string.IsNullOrWhiteSpace(skin.Author))
                sb.Append(propIndent).Append("author: ").Append(YamlPatch.Quote(skin.Author)).Append(nl);
            if (!string.IsNullOrWhiteSpace(skin.ColorFormat))
                sb.Append(propIndent).Append("color_format: ").Append(skin.ColorFormat.ToLowerInvariant()).Append(nl);
            foreach (KeyValuePair<string, string> kv in skin.Properties)
            {
                if (string.IsNullOrWhiteSpace(kv.Key) || string.IsNullOrWhiteSpace(kv.Value)) continue;
                string v = NeedsYamlQuoting(kv.Value) ? YamlPatch.Quote(kv.Value) : kv.Value;
                sb.Append(propIndent).Append(kv.Key).Append(": ").Append(v).Append(nl);
            }
        }

        public static List<WeaselSkin> LoadBuiltInSkins()
        {
            string builtInPath = RimePaths.GetBuiltInWeaselFile();
            if (string.IsNullOrEmpty(builtInPath) || !File.Exists(builtInPath))
            {
                return new List<WeaselSkin>();
            }
            try
            {
                string text = File.ReadAllText(builtInPath, RimePaths.Utf8NoBom);
                List<WeaselSkin> list = ParseSkinsFromYaml(text, null);
                foreach (WeaselSkin s in list)
                {
                    s.IsBuiltIn = true;
                }
                return list;
            }
            catch (Exception ex)
            {
                AppLog.Write("SkinStore.LoadBuiltInSkins", ex);
                return new List<WeaselSkin>();
            }
        }

        public static WeaselSkin FindSkinById(string customYaml, string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            if (!string.IsNullOrEmpty(customYaml))
            {
                WeaselSkin custom = ParseSkinsFromYaml(customYaml, null)
                    .Find(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
                if (custom != null) return custom;
            }
            return LoadBuiltInSkins().Find(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        public static List<WeaselSkin> LoadFromWeaselCustom(string text, out string activeLight, out string activeDark)
        {
            activeLight = null;
            activeDark = null;
            List<WeaselSkin> result = new List<WeaselSkin>();
            HashSet<string> customIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(text))
            {
                activeLight = YamlPatch.ReadString(text, "style/color_scheme");
                activeDark = YamlPatch.ReadString(text, "style/color_scheme_dark");
                List<WeaselSkin> customSkins = ParseSkinsFromYaml(text, null);
                foreach (WeaselSkin s in customSkins)
                {
                    s.IsBuiltIn = false;
                    result.Add(s);
                    customIds.Add(s.Id);
                }
            }

            List<WeaselSkin> builtIns = LoadBuiltInSkins();
            foreach (WeaselSkin b in builtIns)
            {
                if (!customIds.Contains(b.Id))
                {
                    result.Add(b);
                }
            }

            foreach (WeaselSkin s in result)
            {
                s.IsActiveLight = !string.IsNullOrEmpty(activeLight) && s.Id.Equals(activeLight, StringComparison.OrdinalIgnoreCase);
                s.IsActiveDark = !string.IsNullOrEmpty(activeDark) && s.Id.Equals(activeDark, StringComparison.OrdinalIgnoreCase);
            }
            return result;
        }

        internal static string PatchActiveSkins(string baseText, string activeLight, string activeDark)
        {
            if (!string.IsNullOrWhiteSpace(activeLight))
                baseText = YamlPatch.PatchString(baseText, "style/color_scheme", activeLight.Trim());
            if (!string.IsNullOrWhiteSpace(activeDark))
                baseText = YamlPatch.PatchString(baseText, "style/color_scheme_dark", activeDark.Trim());
            else
                baseText = YamlPatch.RemoveKey(baseText, "style/color_scheme_dark");
            return baseText;
        }

        public static string RewriteWeaselCustomContent(string existingText, IEnumerable<WeaselSkin> skins, string activeLight, string activeDark)
        {
            string nl = (!string.IsNullOrEmpty(existingText) && existingText.Contains("\r\n")) ? "\r\n" : "\n";
            string baseText = string.IsNullOrWhiteSpace(existingText) ? "patch:" : StripExistingSkinBlocks(existingText);

            if (!Regex.IsMatch(baseText, "(?m)^patch:"))
            {
                baseText = "patch:" + nl + baseText;
            }

            baseText = PatchActiveSkins(baseText, activeLight, activeDark);

            // Built-in Weasel skins are referenced by ID only and never duplicated into weasel.custom.yaml.
            List<WeaselSkin> validSkins = skins.Where(delegate(WeaselSkin s)
            {
                return s != null && !s.IsBuiltIn && IsValidSkinId(s.Id);
            }).ToList();
            StringBuilder sb = new StringBuilder(baseText.TrimEnd('\r', '\n'));
            if (validSkins.Count > 0)
            {
                sb.Append(nl).Append(nl);
                sb.Append("  # 自定义皮肤（可由 Wolfff「外观皮肤」页导入 / 导出 / 切换）").Append(nl);
                for (int i = 0; i < validSkins.Count; i++)
                {
                    if (i > 0) sb.Append(nl);
                    AppendSkinBlock(sb, validSkins[i], nl, true);
                }
            }
            else
            {
                sb.Append(nl);
            }
            return sb.ToString();
        }

        public static WeaselSkin CreateDefaultSkinTemplate(string id, string displayName)
        {
            WeaselSkin skin = new WeaselSkin
            {
                Id = string.IsNullOrWhiteSpace(id) ? "custom_skin_1" : id.Trim(),
                Name = string.IsNullOrWhiteSpace(displayName) ? "新自定义皮肤" : displayName.Trim(),
                Author = "Custom",
                ColorFormat = "rgba",
                IsBuiltIn = false
            };
            skin.SetPropSilent("back_color", "0xF3F5FA");
            skin.SetPropSilent("border_color", "0xD3D8E6");
            skin.SetPropSilent("shadow_color", "0x4C4F691A");
            skin.SetPropSilent("text_color", "0x4C4F69");
            skin.SetPropSilent("hilited_text_color", "0x5C6CE0");
            skin.SetPropSilent("hilited_back_color", "0xF3F5FA");
            skin.SetPropSilent("prevpage_color", "0x8C8FA1");
            skin.SetPropSilent("nextpage_color", "0x8C8FA1");
            skin.SetPropSilent("candidate_text_color", "0x4C4F69");
            skin.SetPropSilent("label_color", "0x8C8FA1");
            skin.SetPropSilent("comment_text_color", "0x7C7F93");
            skin.SetPropSilent("hilited_candidate_back_color", "0xE2E6F8");
            skin.SetPropSilent("hilited_candidate_border_color", "0xE2E6F8");
            skin.SetPropSilent("hilited_candidate_text_color", "0x2E3148");
            skin.SetPropSilent("hilited_label_color", "0x7287FD");
            skin.SetPropSilent("hilited_comment_text_color", "0x646D9E");
            skin.SetPropSilent("hilited_mark_color", "0x7287FD");
            skin.NotifyColorsChanged();
            return skin;
        }

        public static string ExportSkinsToYaml(IEnumerable<WeaselSkin> skins)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("# 小狼毫自定义皮肤导出文件（可在 Wolfff「外观皮肤」页直接导入）\n");
            sb.Append("patch:\n");
            sb.Append("  preset_color_schemes:\n");
            int idx = 0;
            foreach (WeaselSkin skin in skins)
            {
                if (skin == null || !IsValidSkinId(skin.Id)) continue;
                if (idx > 0) sb.Append('\n');
                AppendSkinBlock(sb, skin, "\n", false);
                idx++;
            }
            return sb.ToString();
        }
    }
}
