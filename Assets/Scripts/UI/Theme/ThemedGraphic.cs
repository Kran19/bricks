using UnityEngine;
using UnityEngine.UI;

namespace AmazingBricks
{
    /// <summary>
    /// Binds a uGUI Graphic's colour to a theme colour token. Colours are baked into the serialized
    /// Graphic when the theme or token changes in the Editor, so there is zero runtime cost and
    /// controllers remain free to animate colours at runtime.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Graphic))]
    public class ThemedGraphic : MonoBehaviour
    {
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private ColorToken token = ColorToken.Surface;
        [Range(0f, 1f)] [SerializeField] private float alpha = 1f;

        public ColorToken Token => token;

        public void Configure(UIThemeConfig themeConfig, ColorToken colorToken, float alphaMultiplier = 1f)
        {
            theme = themeConfig;
            token = colorToken;
            alpha = alphaMultiplier;
            Apply();
        }

        public void Apply()
        {
            UIThemeConfig t = theme != null ? theme : UIThemeConfig.Active;
            Graphic g = GetComponent<Graphic>();
            if (t != null && g != null)
            {
                g.color = t.GetColor(token, alpha);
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
