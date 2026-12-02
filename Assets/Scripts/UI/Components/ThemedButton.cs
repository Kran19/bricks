using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AmazingBricks
{
    public enum ButtonVariant
    {
        Primary = 0,
        Secondary = 1,
        Icon = 2
    }

    /// <summary>
    /// Visual state machine for themed buttons: Normal, Pressed, Disabled.
    /// Motion (press depth, spring, idle pulse) lives in <see cref="UIButtonJuice"/>.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class ThemedButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private ButtonVariant variant = ButtonVariant.Primary;

        [Header("Parts")]
        [SerializeField] private Image face;
        [SerializeField] private Image ledge;
        [SerializeField] private Image shadow;
        [SerializeField] private Image icon;
        [SerializeField] private TMPro.TMP_Text label;

        [Header("Tokens")]
        [SerializeField] private ColorToken faceToken = ColorToken.ActionPrimary;
        [SerializeField] private ColorToken ledgeToken = ColorToken.ActionPrimaryShade;
        [SerializeField] private ColorToken contentToken = ColorToken.TextOnAction;

        [Header("State")]
        [Range(0.7f, 1f)] [SerializeField] private float pressedBrightness = 0.92f;

        private Button _button;
        private bool _lastInteractable = true;
        private bool _pressed;
        private bool _initialized;

        public Button Button => _button != null ? _button : (_button = GetComponent<Button>());
        public ButtonVariant Variant => variant;
        public TMPro.TMP_Text Label => label;
        public Image Icon => icon;

        public void Configure(
            UIThemeConfig themeConfig,
            ButtonVariant buttonVariant,
            Image faceImage,
            Image ledgeImage,
            Image shadowImage,
            Image iconImage,
            TMPro.TMP_Text labelText,
            ColorToken face,
            ColorToken ledgeColor,
            ColorToken content)
        {
            theme = themeConfig;
            variant = buttonVariant;
            this.face = faceImage;
            ledge = ledgeImage;
            shadow = shadowImage;
            icon = iconImage;
            label = labelText;
            faceToken = face;
            ledgeToken = ledgeColor;
            contentToken = content;
            ApplyState(true);
        }

        public void SetTokens(ColorToken face, ColorToken ledgeColor, ColorToken content)
        {
            faceToken = face;
            ledgeToken = ledgeColor;
            contentToken = content;
            ApplyState(true);
        }

        public void SetLabel(string text)
        {
            if (label != null)
            {
                label.text = text;
            }
        }

        public void SetIcon(Sprite sprite)
        {
            if (icon != null)
            {
                icon.sprite = sprite;
            }
        }

        public void SetInteractable(bool interactable)
        {
            Button.interactable = interactable;
            ApplyState(true);
        }

        private void Awake()
        {
            _button = GetComponent<Button>();
            _lastInteractable = Button.IsInteractable();
            _initialized = true;
        }

        private void OnEnable()
        {
            _pressed = false;
            if (_initialized)
            {
                ApplyState(true);
            }
        }

        private void LateUpdate()
        {
            bool interactable = Button.IsInteractable();
            if (interactable != _lastInteractable)
            {
                ApplyState(true);
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!Button.IsInteractable())
            {
                return;
            }

            _pressed = true;
            ApplyState(false);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _pressed = false;
            ApplyState(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_pressed)
            {
                _pressed = false;
                ApplyState(false);
            }
        }

        public void ApplyState(bool force)
        {
            UIThemeConfig t = theme != null ? theme : UIThemeConfig.Active;
            if (t == null)
            {
                return;
            }

            bool interactable = Button.IsInteractable();
            _lastInteractable = interactable;

            Color faceColor = interactable ? t.GetColor(faceToken) : t.GetColor(ColorToken.Disabled);
            Color ledgeColor = interactable ? t.GetColor(ledgeToken) : t.GetColor(ColorToken.DisabledShade);
            Color contentColor = interactable ? t.GetColor(contentToken) : t.GetColor(ColorToken.TextSecondary, 0.85f);

            if (_pressed && interactable)
            {
                faceColor = new Color(faceColor.r * pressedBrightness, faceColor.g * pressedBrightness, faceColor.b * pressedBrightness, faceColor.a);
            }

            if (face != null) face.color = faceColor;
            if (ledge != null) ledge.color = ledgeColor;
            if (shadow != null) shadow.color = new Color(1f, 1f, 1f, interactable ? 0.8f : 0.35f);
            if (icon != null) icon.color = contentColor;
            if (label != null) label.color = contentColor;
        }
    }
}
