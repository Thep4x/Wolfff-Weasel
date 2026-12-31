using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace RimeBar
{
    public class FontPresetItem
    {
        public string DisplayName { get; set; }
        public string MainFontFace { get; set; }
        public string SecondaryFontFace { get; set; }
        public override string ToString() { return DisplayName ?? ""; }
    }

    public class WeaselStyleSettings
    {
        public const string DefaultWin11MainFont = "Segoe UI Emoji:23:23, Segoe UI Emoji:2a:2a, Segoe UI Emoji:30:39, Segoe UI Emoji:fe0f:fe0f, Segoe UI Emoji:20e3:20e3, Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI Emoji, Segoe UI Symbol";
        public const string DefaultSecondaryFont = "Segoe UI Variable Text, Microsoft YaHei UI";

        public static readonly FontPresetItem[] FontPresets = new FontPresetItem[]
        {
            new FontPresetItem
            {
                DisplayName = "Win11 默认（微软雅黑 UI + Emoji）",
                MainFontFace = DefaultWin11MainFont,
                SecondaryFontFace = DefaultSecondaryFont
            },
            new FontPresetItem
            {
                DisplayName = "苹果苹方风（PingFang SC + 雅黑回退）",
                MainFontFace = "PingFang SC, SF Pro Text, Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI Emoji",
                SecondaryFontFace = "PingFang SC, SF Pro Text, Segoe UI Variable Text, Microsoft YaHei UI"
            },
            new FontPresetItem
            {
                DisplayName = "微软雅黑 UI（Microsoft YaHei UI）",
                MainFontFace = "Microsoft YaHei UI, Segoe UI Emoji, Segoe UI Symbol",
                SecondaryFontFace = "Microsoft YaHei UI"
            },
            new FontPresetItem
            {
                DisplayName = "思源黑体（Noto Sans CJK SC）",
                MainFontFace = "Noto Sans CJK SC, Source Han Sans SC, Microsoft YaHei UI, Segoe UI Emoji",
                SecondaryFontFace = "Noto Sans CJK SC, Source Han Sans SC, Microsoft YaHei UI"
            },
            new FontPresetItem
            {
                DisplayName = "霞鹜文楷（LXGW WenKai）",
                MainFontFace = "LXGW WenKai Screen, LXGW WenKai, Microsoft YaHei UI, Segoe UI Emoji",
                SecondaryFontFace = "LXGW WenKai Screen, LXGW WenKai, Microsoft YaHei UI"
            },
            new FontPresetItem
            {
                DisplayName = "等线（DengXian）",
                MainFontFace = "DengXian, Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI Emoji",
                SecondaryFontFace = "DengXian, Segoe UI Variable Text, Microsoft YaHei UI"
            },
            new FontPresetItem
            {
                DisplayName = "宋体（SimSun）",
                MainFontFace = "SimSun, Microsoft YaHei UI, Segoe UI Emoji",
                SecondaryFontFace = "SimSun, Microsoft YaHei UI"
            }
        };

        public bool Horizontal;
        public bool InlinePreedit;
        public string FontFace;
        public string LabelFontFace;
        public string CommentFontFace;
        public int FontPoint;
        public int LabelFontPoint;
        public int CommentFontPoint;
        public int LineSpacing;
        public int Spacing;
        public int CandidateSpacing;
        public int HiliteSpacing;
        public int MarginX;
        public int MarginY;
        public int HilitePaddingX;
        public int HilitePaddingY;
        public int CornerRadius;
        public int RoundCorner;
        public int BorderWidth;
        public int ShadowRadius;

        public WeaselStyleSettings()
        {
            ResetToDefaults();
        }

        public void ResetToDefaults()
        {
            Horizontal = true;
            InlinePreedit = true;
            FontFace = DefaultWin11MainFont;
            LabelFontFace = DefaultSecondaryFont;
            CommentFontFace = DefaultSecondaryFont;
            FontPoint = 15;
            LabelFontPoint = 14;
            CommentFontPoint = 13;
            LineSpacing = 0;
            Spacing = 13;
            CandidateSpacing = 26;
            HiliteSpacing = 8;
            MarginX = 12;
            MarginY = 8;
            HilitePaddingX = 9;
            HilitePaddingY = 5;
            CornerRadius = 8;
            RoundCorner = 6;
            BorderWidth = 1;
            ShadowRadius = 5;
        }

        public static WeaselStyleSettings ParseFromYaml(string text)
        {
            WeaselStyleSettings s = new WeaselStyleSettings();
            if (string.IsNullOrEmpty(text)) return s;

            s.Horizontal = YamlPatch.ReadBool(text, "style/horizontal", s.Horizontal);
            s.InlinePreedit = YamlPatch.ReadBool(text, "style/inline_preedit", s.InlinePreedit);

            string ff = YamlPatch.ReadString(text, "style/font_face");
            if (!string.IsNullOrWhiteSpace(ff)) s.FontFace = ff;
            string lff = YamlPatch.ReadString(text, "style/label_font_face");
            if (!string.IsNullOrWhiteSpace(lff)) s.LabelFontFace = lff;
            string cff = YamlPatch.ReadString(text, "style/comment_font_face");
            if (!string.IsNullOrWhiteSpace(cff)) s.CommentFontFace = cff;

            s.FontPoint = YamlPatch.ReadInt(text, "style/font_point", s.FontPoint, 8, 36);
            s.LabelFontPoint = YamlPatch.ReadInt(text, "style/label_font_point", s.LabelFontPoint, 8, 36);
            s.CommentFontPoint = YamlPatch.ReadInt(text, "style/comment_font_point", s.CommentFontPoint, 8, 36);

            s.LineSpacing = YamlPatch.ReadInt(text, "style/layout/linespacing", s.LineSpacing, 0, 120);
            s.Spacing = YamlPatch.ReadInt(text, "style/layout/spacing", s.Spacing, 0, 40);
            s.CandidateSpacing = YamlPatch.ReadInt(text, "style/layout/candidate_spacing", s.CandidateSpacing, 0, 80);
            s.HiliteSpacing = YamlPatch.ReadInt(text, "style/layout/hilite_spacing", s.HiliteSpacing, 0, 40);
            s.MarginX = YamlPatch.ReadInt(text, "style/layout/margin_x", s.MarginX, 0, 40);
            s.MarginY = YamlPatch.ReadInt(text, "style/layout/margin_y", s.MarginY, 0, 40);
            s.HilitePaddingX = YamlPatch.ReadInt(text, "style/layout/hilite_padding_x", s.HilitePaddingX, 0, 32);
            s.HilitePaddingY = YamlPatch.ReadInt(text, "style/layout/hilite_padding_y", s.HilitePaddingY, 0, 24);
            s.CornerRadius = YamlPatch.ReadInt(text, "style/layout/corner_radius", s.CornerRadius, 0, 32);
            s.RoundCorner = YamlPatch.ReadInt(text, "style/layout/round_corner", s.RoundCorner, 0, 32);
            s.BorderWidth = YamlPatch.ReadInt(text, "style/layout/border_width", s.BorderWidth, 0, 8);
            s.ShadowRadius = YamlPatch.ReadInt(text, "style/layout/shadow_radius", s.ShadowRadius, 0, 24);
            return s;
        }

        public static string PatchWeaselCustomContent(string text, WeaselStyleSettings s)
        {
            if (s == null) return text;
            if (string.IsNullOrWhiteSpace(text)) text = "patch:\n";

            text = YamlPatch.PatchBool(text, "style/horizontal", s.Horizontal);
            text = YamlPatch.PatchBool(text, "style/inline_preedit", s.InlinePreedit);

            string mainFont = string.IsNullOrWhiteSpace(s.FontFace) ? DefaultWin11MainFont : s.FontFace.Trim();
            string labelFont = string.IsNullOrWhiteSpace(s.LabelFontFace) ? DefaultSecondaryFont : s.LabelFontFace.Trim();
            string commentFont = string.IsNullOrWhiteSpace(s.CommentFontFace) ? labelFont : s.CommentFontFace.Trim();

            text = YamlPatch.PatchString(text, "style/font_face", mainFont);
            text = YamlPatch.PatchString(text, "style/label_font_face", labelFont);
            text = YamlPatch.PatchString(text, "style/comment_font_face", commentFont);

            text = YamlPatch.PatchInt(text, "style/font_point", Clamp(s.FontPoint, 8, 36));
            text = YamlPatch.PatchInt(text, "style/label_font_point", Clamp(s.LabelFontPoint, 8, 36));
            text = YamlPatch.PatchInt(text, "style/comment_font_point", Clamp(s.CommentFontPoint, 8, 36));

            const string layoutPrefix = "style/layout/";
            text = YamlPatch.PatchInt(text, "style/layout/border_width", Clamp(s.BorderWidth, 0, 8), layoutPrefix);
            text = YamlPatch.PatchInt(text, "style/layout/corner_radius", Clamp(s.CornerRadius, 0, 32), layoutPrefix);
            text = YamlPatch.PatchInt(text, "style/layout/round_corner", Clamp(s.RoundCorner, 0, 32), layoutPrefix);
            text = YamlPatch.PatchInt(text, "style/layout/margin_x", Clamp(s.MarginX, 0, 40), layoutPrefix);
            text = YamlPatch.PatchInt(text, "style/layout/margin_y", Clamp(s.MarginY, 0, 40), layoutPrefix);
            text = YamlPatch.PatchInt(text, "style/layout/candidate_spacing", Clamp(s.CandidateSpacing, 0, 80), layoutPrefix);
            text = YamlPatch.PatchInt(text, "style/layout/hilite_spacing", Clamp(s.HiliteSpacing, 0, 40), layoutPrefix);
            text = YamlPatch.PatchInt(text, "style/layout/hilite_padding_x", Clamp(s.HilitePaddingX, 0, 32), layoutPrefix);
            text = YamlPatch.PatchInt(text, "style/layout/hilite_padding_y", Clamp(s.HilitePaddingY, 0, 24), layoutPrefix);
            text = YamlPatch.PatchInt(text, "style/layout/shadow_radius", Clamp(s.ShadowRadius, 0, 24), layoutPrefix);

            // Keep optional linespacing / spacing clean: update if already present or explicitly non-default.
            int lineSp = Clamp(s.LineSpacing, 0, 120);
            if (lineSp != 0 || YamlPatch.HasKey(text, "style/layout/linespacing"))
                text = YamlPatch.PatchInt(text, "style/layout/linespacing", lineSp, layoutPrefix);
            int preSp = Clamp(s.Spacing, 0, 40);
            if (preSp != 13 || YamlPatch.HasKey(text, "style/layout/spacing"))
                text = YamlPatch.PatchInt(text, "style/layout/spacing", preSp, layoutPrefix);

            return text;
        }

        public static FontFamily ResolvePreviewFontFamily(string weaselFontFace, FontFamily fallback)
        {
            if (string.IsNullOrWhiteSpace(weaselFontFace)) return fallback;
            string[] parts = weaselFontFace.Split(',');
            List<string> cleaned = new List<string>();
            foreach (string raw in parts)
            {
                string p = raw.Trim();
                if (string.IsNullOrEmpty(p)) continue;
                // Skip Weasel Unicode-range directives like "Segoe UI Emoji:23:23"
                if (p.IndexOf(':') >= 0) continue;
                cleaned.Add(p);
            }
            if (cleaned.Count == 0) return fallback;
            try { return new FontFamily(string.Join(", ", cleaned.ToArray())); }
            catch { return fallback; }
        }

        private static int Clamp(int val, int min, int max)
        {
            return Math.Max(min, Math.Min(max, val));
        }
    }
}
