using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace AmazingBricks
{
    /// <summary>Semantic colour tokens. UI components reference tokens, never raw colours.</summary>
    public enum ColorToken
    {
        Background = 0,
        BackgroundSecondary = 1,
        Surface = 2,
        Hairline = 3,
        TextPrimary = 4,
        TextSecondary = 5,
        TextOnAction = 6,
        BrickPurple = 7,
        BrickPurpleDeep = 8,
        BrickMint = 9,
        BrickMintDeep = 10,
        Coral = 11,
        CoralShade = 12,
        ActionPrimary = 13,
        ActionPrimaryShade = 14,
        ActionSecondary = 15,
        ActionSecondaryShade = 16,
        ActionShare = 17,
        ActionShareShade = 18,
        Reward = 19,
        RewardShade = 20,
        Disabled = 21,
        DisabledShade = 22,
        Scrim = 23,
        Shadow = 24,
        PlayerInk = 25,
        SurfaceShade = 26
    }

    public enum FontWeightToken
    {
        Light = 0,
        Regular = 1,
        Medium = 2,
        SemiBold = 3,
        Bold = 4,
        ExtraBold = 5
    }

    /// <summary>Typographic roles. Each maps to a weight, size, tracking and case.</summary>
    public enum TextStyleToken
    {
        Display = 0,
        ScreenTitle = 1,
        ScoreHero = 2,
        Score = 3,
        HudScore = 4,
        Body = 5,
        Label = 6,
        Button = 7,
        ButtonSmall = 8,
        Caption = 9,
        Badge = 10
    }

    [Serializable]
    public struct ColorTokenEntry
    {
        public ColorToken token;
        public Color color;

        public ColorTokenEntry(ColorToken token, string hex, float alpha = 1f)
        {
            this.token = token;
            ColorUtility.TryParseHtmlString(hex, out color);
            color.a = alpha;
        }
    }

    [Serializable]
    public struct TextStyleEntry
    {
        public TextStyleToken token;
        public FontWeightToken weight;
        public float size;
        [Tooltip("TMP character spacing (1/100 em).")]
        public float characterSpacing;
        public bool uppercase;

        public TextStyleEntry(TextStyleToken token, FontWeightToken weight, float size, float characterSpacing, bool uppercase)
        {
            this.token = token;
            this.weight = weight;
            this.size = size;
            this.characterSpacing = characterSpacing;
            this.uppercase = uppercase;
        }
    }

    /// <summary>Shared component dimensions (1080x1920 reference canvas units).</summary>
    [Serializable]
    public struct ComponentMetrics
    {
        public Vector2 primaryButtonSize;
        public Vector2 secondaryButtonSize;
        public float iconButtonSize;
        public float primaryLedgeDepth;
        public float secondaryLedgeDepth;
        public float cardRadius;
        public float buttonRadius;
        public float primaryIconSize;
        public float secondaryIconSize;
        public float iconButtonGlyphSize;
        public float contentSpacing;
    }

    /// <summary>Motion tokens (seconds, unscaled time).</summary>
    [Serializable]
    public struct MotionTokens
    {
        public float panelFade;
        public float panelStagger;
        public float panelElementDuration;
        public float buttonSpring;
        public float scorePop;
        public float countUpMin;
        public float countUpMax;
        public float medalReveal;
        public float gameOverEntranceDelay;
    }

    [CreateAssetMenu(fileName = "UITheme", menuName = "Brick Rush/UI Theme")]
    public class UIThemeConfig : ScriptableObject
    {
        public const string ResourcePath = "UITheme";

        public static event Action ThemeChanged;

        private static UIThemeConfig _active;

        [Header("Colour Tokens")]
        public ColorTokenEntry[] colors = DefaultColors();

        [Header("Typography (Manrope)")]
        [Tooltip("Indexed by FontWeightToken: Light, Regular, Medium, SemiBold, Bold, ExtraBold.")]
        public TMP_FontAsset[] fontWeights = new TMP_FontAsset[6];
        public TextStyleEntry[] textStyles = DefaultTextStyles();

        [Header("Spacing Scale")]
        public float spaceXS = 8f;
        public float spaceS = 16f;
        public float spaceM = 24f;
        public float spaceL = 32f;
        public float spaceXL = 48f;
        public float spaceXXL = 64f;

        [Header("Components")]
        public ComponentMetrics metrics = DefaultMetrics();

        [Header("Motion")]
        public MotionTokens motion = DefaultMotion();

        private Dictionary<ColorToken, Color> _colorLookup;
        private Dictionary<TextStyleToken, TextStyleEntry> _styleLookup;

        public static UIThemeConfig Active
        {
            get
            {
                if (_active == null)
                {
                    _active = Resources.Load<UIThemeConfig>(ResourcePath);
                }
                return _active;
            }
        }

        public Color GetColor(ColorToken token, float alpha = 1f)
        {
            if (_colorLookup == null || _colorLookup.Count != (colors?.Length ?? 0))
            {
                RebuildLookups();
            }

            Color c = _colorLookup != null && _colorLookup.TryGetValue(token, out Color found) ? found : Color.magenta;
            c.a *= alpha;
            return c;
        }

        public TextStyleEntry GetTextStyle(TextStyleToken token)
        {
            if (_styleLookup == null || _styleLookup.Count != (textStyles?.Length ?? 0))
            {
                RebuildLookups();
            }

            return _styleLookup != null && _styleLookup.TryGetValue(token, out TextStyleEntry entry)
                ? entry
                : new TextStyleEntry(token, FontWeightToken.Regular, 36f, 0f, false);
        }

        public TMP_FontAsset GetFont(FontWeightToken weight)
        {
            int i = (int)weight;
            if (fontWeights == null || i < 0 || i >= fontWeights.Length)
            {
                return null;
            }

            if (fontWeights[i] != null)
            {
                return fontWeights[i];
            }

            // Fall back to the nearest available weight so text never renders with a missing font.
            for (int d = 1; d < fontWeights.Length; d++)
            {
                if (i - d >= 0 && fontWeights[i - d] != null) return fontWeights[i - d];
                if (i + d < fontWeights.Length && fontWeights[i + d] != null) return fontWeights[i + d];
            }

            return null;
        }

        public void ApplyTextStyle(TMP_Text text, TextStyleToken token)
        {
            if (text == null)
            {
                return;
            }

            TextStyleEntry style = GetTextStyle(token);
            TMP_FontAsset font = GetFont(style.weight);
            if (font != null)
            {
                text.font = font;
            }

            text.fontSize = style.size;
            text.characterSpacing = style.characterSpacing;
            text.fontStyle = style.uppercase ? FontStyles.UpperCase : FontStyles.Normal;
        }

        public void ResetToDefaults()
        {
            colors = DefaultColors();
            textStyles = DefaultTextStyles();
            metrics = DefaultMetrics();
            motion = DefaultMotion();
            spaceXS = 8f;
            spaceS = 16f;
            spaceM = 24f;
            spaceL = 32f;
            spaceXL = 48f;
            spaceXXL = 64f;
            RebuildLookups();
        }

        private void OnEnable()
        {
            RebuildLookups();
        }

        private void OnValidate()
        {
            RebuildLookups();
            ThemeChanged?.Invoke();
        }

        private void RebuildLookups()
        {
            _colorLookup = new Dictionary<ColorToken, Color>();
            if (colors != null)
            {
                foreach (ColorTokenEntry e in colors)
                {
                    _colorLookup[e.token] = e.color;
                }
            }

            _styleLookup = new Dictionary<TextStyleToken, TextStyleEntry>();
            if (textStyles != null)
            {
                foreach (TextStyleEntry e in textStyles)
                {
                    _styleLookup[e.token] = e;
                }
            }
        }

        public static ColorTokenEntry[] DefaultColors()
        {
            return new[]
            {
                new ColorTokenEntry(ColorToken.Background, "#FCFBFD"),
                new ColorTokenEntry(ColorToken.BackgroundSecondary, "#F5F1F8"),
                new ColorTokenEntry(ColorToken.Surface, "#FFFFFF"),
                new ColorTokenEntry(ColorToken.Hairline, "#DDD6E8"),
                new ColorTokenEntry(ColorToken.TextPrimary, "#232129"),
                new ColorTokenEntry(ColorToken.TextSecondary, "#888391"),
                new ColorTokenEntry(ColorToken.TextOnAction, "#FFFFFF"),
                new ColorTokenEntry(ColorToken.BrickPurple, "#C793C4"),
                new ColorTokenEntry(ColorToken.BrickPurpleDeep, "#A56DA2"),
                new ColorTokenEntry(ColorToken.BrickMint, "#B4F0D0"),
                new ColorTokenEntry(ColorToken.BrickMintDeep, "#6CCFA0"),
                new ColorTokenEntry(ColorToken.Coral, "#F06462"),
                new ColorTokenEntry(ColorToken.CoralShade, "#C83F3E"),
                new ColorTokenEntry(ColorToken.ActionPrimary, "#78C864"),
                new ColorTokenEntry(ColorToken.ActionPrimaryShade, "#4D9E3B"),
                new ColorTokenEntry(ColorToken.ActionSecondary, "#7A9BF5"),
                new ColorTokenEntry(ColorToken.ActionSecondaryShade, "#4E6ED1"),
                new ColorTokenEntry(ColorToken.ActionShare, "#5EC2F2"),
                new ColorTokenEntry(ColorToken.ActionShareShade, "#2E92C9"),
                new ColorTokenEntry(ColorToken.Reward, "#F7B928"),
                new ColorTokenEntry(ColorToken.RewardShade, "#CF8B11"),
                new ColorTokenEntry(ColorToken.Disabled, "#E4DFEC"),
                new ColorTokenEntry(ColorToken.DisabledShade, "#C7C0D4"),
                new ColorTokenEntry(ColorToken.Scrim, "#1B1726", 0.56f),
                new ColorTokenEntry(ColorToken.Shadow, "#2A2238"),
                new ColorTokenEntry(ColorToken.PlayerInk, "#232129"),
                new ColorTokenEntry(ColorToken.SurfaceShade, "#C8C0D6")
            };
        }

        public static TextStyleEntry[] DefaultTextStyles()
        {
            return new[]
            {
                new TextStyleEntry(TextStyleToken.Display, FontWeightToken.Light, 128f, 2f, true),
                new TextStyleEntry(TextStyleToken.ScreenTitle, FontWeightToken.Bold, 80f, 5f, true),
                new TextStyleEntry(TextStyleToken.ScoreHero, FontWeightToken.ExtraBold, 176f, -2f, false),
                new TextStyleEntry(TextStyleToken.Score, FontWeightToken.ExtraBold, 96f, -1f, false),
                new TextStyleEntry(TextStyleToken.HudScore, FontWeightToken.ExtraBold, 144f, -2f, false),
                new TextStyleEntry(TextStyleToken.Body, FontWeightToken.SemiBold, 40f, 0f, false),
                new TextStyleEntry(TextStyleToken.Label, FontWeightToken.Bold, 27f, 12f, true),
                new TextStyleEntry(TextStyleToken.Button, FontWeightToken.ExtraBold, 48f, 5f, true),
                new TextStyleEntry(TextStyleToken.ButtonSmall, FontWeightToken.ExtraBold, 36f, 5f, true),
                new TextStyleEntry(TextStyleToken.Caption, FontWeightToken.Bold, 25f, 8f, true),
                new TextStyleEntry(TextStyleToken.Badge, FontWeightToken.ExtraBold, 28f, 8f, true)
            };
        }

        public static ComponentMetrics DefaultMetrics()
        {
            return new ComponentMetrics
            {
                primaryButtonSize = new Vector2(600f, 138f),
                secondaryButtonSize = new Vector2(300f, 114f),
                iconButtonSize = 120f,
                primaryLedgeDepth = 12f,
                secondaryLedgeDepth = 10f,
                cardRadius = 40f,
                buttonRadius = 64f,
                primaryIconSize = 48f,
                secondaryIconSize = 38f,
                iconButtonGlyphSize = 54f,
                contentSpacing = 18f
            };
        }

        public static MotionTokens DefaultMotion()
        {
            return new MotionTokens
            {
                panelFade = 0.24f,
                panelStagger = 0.06f,
                panelElementDuration = 0.36f,
                buttonSpring = 20f,
                scorePop = 0.22f,
                countUpMin = 0.45f,
                countUpMax = 1.1f,
                medalReveal = 0.55f,
                gameOverEntranceDelay = 0.4f
            };
        }
    }
}
