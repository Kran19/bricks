using System;
using UnityEngine;
using UnityEngine.UI;

namespace AmazingBricks
{
    /// <summary>Sound / Music style icon toggle with On, Off and Disabled visuals and a pop on change.</summary>
    [RequireComponent(typeof(Button))]
    public class ThemedIconToggle : MonoBehaviour
    {
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private Image background;
        [SerializeField] private Image icon;
        [SerializeField] private Sprite onSprite;
        [SerializeField] private Sprite offSprite;
        [SerializeField] private TMPro.TMP_Text stateLabel;
        [SerializeField] private string onText = "ON";
        [SerializeField] private string offText = "OFF";
        [SerializeField] private bool isOn = true;

        private float _popTimer;
        private Button _button;

        public event Action Clicked;

        public bool IsOn => isOn;
        public Button Button => _button != null ? _button : (_button = GetComponent<Button>());

        public void Configure(UIThemeConfig themeConfig, Image bg, Image iconImage, Sprite on, Sprite off, TMPro.TMP_Text label = null)
        {
            theme = themeConfig;
            background = bg;
            icon = iconImage;
            onSprite = on;
            offSprite = off;
            stateLabel = label;
            ApplyVisuals();
        }

        private void Awake()
        {
            Button.onClick.RemoveListener(HandleClick);
            Button.onClick.AddListener(HandleClick);
        }

        private void OnDestroy()
        {
            if (_button != null) _button.onClick.RemoveListener(HandleClick);
        }

        private void HandleClick() => Clicked?.Invoke();

        public void SetIsOn(bool value, bool animate)
        {
            bool changed = value != isOn;
            isOn = value;
            ApplyVisuals();
            if (changed && animate && Application.isPlaying)
            {
                _popTimer = 0.2f;
            }
        }

        public void ApplyVisuals()
        {
            UIThemeConfig t = theme != null ? theme : UIThemeConfig.Active;
            if (t == null) return;

            if (icon != null)
            {
                icon.sprite = isOn ? onSprite : offSprite;
                icon.color = isOn ? t.GetColor(ColorToken.TextPrimary) : t.GetColor(ColorToken.TextSecondary, 0.8f);
            }

            if (background != null)
            {
                background.color = isOn ? t.GetColor(ColorToken.Surface) : t.GetColor(ColorToken.BackgroundSecondary);
            }

            if (stateLabel != null)
            {
                stateLabel.text = isOn ? onText : offText;
                stateLabel.color = isOn ? t.GetColor(ColorToken.TextPrimary) : t.GetColor(ColorToken.TextSecondary);
            }
        }

        private void Update()
        {
            if (_popTimer <= 0f || icon == null) return;
            _popTimer = Mathf.Max(0f, _popTimer - Mathf.Min(Time.unscaledDeltaTime, 0.05f));
            float s = 1f + 0.22f * Mathf.Sin(_popTimer / 0.2f * Mathf.PI);
            icon.rectTransform.localScale = Vector3.one * s;
        }
    }
}
