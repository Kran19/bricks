using UnityEngine;
using UnityEngine.UI;

namespace AmazingBricks
{
    /// <summary>Shared medal presentation rules (tier captions and soft backing tints).</summary>
    public static class MedalStyle
    {
        public static Color GetBackingColor(RewardMedalType medal)
        {
            switch (medal)
            {
                case RewardMedalType.Bronze: return new Color(0.988f, 0.925f, 0.875f, 1f);
                case RewardMedalType.Silver: return new Color(0.925f, 0.941f, 0.973f, 1f);
                case RewardMedalType.Gold: return new Color(1.000f, 0.953f, 0.835f, 1f);
                case RewardMedalType.Platinum: return new Color(0.910f, 0.957f, 1.000f, 1f);
                default: return new Color(0.961f, 0.945f, 0.973f, 1f);
            }
        }

        public static string GetCaption(RewardMedalType medal)
        {
            switch (medal)
            {
                case RewardMedalType.Bronze: return "BRONZE";
                case RewardMedalType.Silver: return "SILVER";
                case RewardMedalType.Gold: return "GOLD";
                case RewardMedalType.Platinum: return "PLATINUM";
                default: return "NO MEDAL YET";
            }
        }
    }

    /// <summary>Reusable MedalBadge component view: backing disc + medal + reveal animation.</summary>
    public class MedalBadgeView : MonoBehaviour
    {
        [SerializeField] private Image backing;
        [SerializeField] private Image medal;
        [SerializeField] private MedalReveal reveal;
        [SerializeField] private MedalSpriteSet sprites = new MedalSpriteSet();

        public RewardMedalType Current { get; private set; }

        public void Configure(Image backingImage, Image medalImage, MedalReveal medalReveal, MedalSpriteSet medalSprites)
        {
            backing = backingImage;
            medal = medalImage;
            reveal = medalReveal;
            sprites = medalSprites;
        }

        public void SetMedal(RewardMedalType type, bool animate, float delay = 0f)
        {
            Current = type;
            if (medal != null && sprites != null)
            {
                Sprite s = sprites.GetSprite(type);
                medal.sprite = s;
                medal.enabled = s != null;
            }

            if (backing != null)
            {
                backing.color = MedalStyle.GetBackingColor(type);
            }

            if (reveal != null)
            {
                if (animate && type != RewardMedalType.None)
                {
                    reveal.Play(delay);
                }
                else
                {
                    reveal.SnapToRest();
                }
            }
        }
    }
}
