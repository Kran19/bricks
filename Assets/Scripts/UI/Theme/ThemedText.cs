using TMPro;
using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Binds a TextMeshPro text to a typographic style token (font weight, size, tracking, case)
    /// and an optional colour token. Applied in the Editor and baked into serialized data.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(TMP_Text))]
    public class ThemedText : MonoBehaviour
    {
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private TextStyleToken style = TextStyleToken.Body;
        [SerializeField] private bool applyColor = true;
        [SerializeField] private ColorToken color = ColorToken.TextPrimary;
        [Range(0f, 1f)] [SerializeField] private float alpha = 1f;

        public TextStyleToken Style => style;

        public void Configure(UIThemeConfig themeConfig, TextStyleToken textStyle, ColorToken colorToken, bool bindColor = true, float alphaMultiplier = 1f)
        {
            theme = themeConfig;
            style = textStyle;
            color = colorToken;
            applyColor = bindColor;
            alpha = alphaMultiplier;
            Apply();
        }

        public void Apply()
        {
            UIThemeConfig t = theme != null ? theme : UIThemeConfig.Active;
            TMP_Text text = GetComponent<TMP_Text>();
            if (t == null || text == null)
            {
                return;
            }

            t.ApplyTextStyle(text, style);
            if (applyColor)
            {
                text.color = t.GetColor(color, alpha);
            }
        }

#if UNITY_EDITOR
        private void OnEnable()
        {
            if (!Application.isPlaying)
            {
                UIThemeConfig.ThemeChanged += Apply;
            }
        }

        private void OnDisable()
        {
            UIThemeConfig.ThemeChanged -= Apply;
        }

        private void OnValidate()
        {
            if (!Application.isPlaying)
            {
                Apply();
            }
        }
#endif
    }
}
