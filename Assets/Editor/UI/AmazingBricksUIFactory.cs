using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace AmazingBricks.Editor
{
    /// <summary>All sprites the UI builder needs, loaded once.</summary>
    public sealed class UiArt
    {
        public Sprite softCardSurface, softCardShadow, tactilePillFace, tactilePillShadow, accentBar, roundedSquareBrick,
            badgePill, circleButtonFill, iconButtonSurface, circleDisc, dot, diamondShape, sparkle, shineSweep,
            iconPlay, iconPause, iconRestart, iconStar, iconCrown, iconHome, iconShare, iconSettings, iconHelp,
            iconSpeakerOn, iconSpeakerOff, iconMusicOn, iconMusicOff, arrowLeft, arrowRight,
            iconClose, iconHapticsOn, iconHapticsOff,
            diamond, whiteSquare, purpleBrick, mintBrick, blueBrick, particle, jumpTrail, wordmark, logoMark;

        public MedalSpriteSet medals;

        private static Sprite S(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        public static UiArt Load()
        {
            const string ui = "Assets/Art/UI/";
            const string gp = "Assets/Art/Gameplay/";
            const string md = "Assets/Art/Medals/";
            return new UiArt
            {
                softCardSurface = S(ui + "SoftCardSurface.png"),
                softCardShadow = S(ui + "SoftCardShadow.png"),
                tactilePillFace = S(ui + "TactilePillFace.png"),
                tactilePillShadow = S(ui + "TactilePillShadow.png"),
                accentBar = S(ui + "AccentBar.png"),
                roundedSquareBrick = S(ui + "RoundedSquareBrick.png"),
                badgePill = S(ui + "BadgePill.png"),
                circleButtonFill = S(ui + "CircleButtonFill.png"),
                iconButtonSurface = S(ui + "IconButtonSurface.png"),
                circleDisc = S(ui + "CircleDisc.png"),
                dot = S(ui + "Dot.png"),
                diamondShape = S(ui + "DiamondShape.png"),
                sparkle = S(ui + "Sparkle.png"),
                shineSweep = S(ui + "ShineSweep.png"),
                iconPlay = S(ui + "IconPlay.png"),
                iconPause = S(ui + "IconPause.png"),
                iconRestart = S(ui + "IconRestart.png"),
                iconStar = S(ui + "IconStar.png"),
                iconCrown = S(ui + "IconCrown.png"),
                iconHome = S(ui + "IconHome.png"),
                iconShare = S(ui + "IconShare.png"),
                iconSettings = S(ui + "IconSettings.png"),
                iconHelp = S(ui + "IconHelp.png"),
                iconClose = S(ui + "IconClose.png"),
                iconHapticsOn = S(ui + "IconHapticsOn.png"),
                iconHapticsOff = S(ui + "IconHapticsOff.png"),
                iconSpeakerOn = S(ui + "IconSpeakerOn.png"),
                iconSpeakerOff = S(ui + "IconSpeakerOff.png"),
                iconMusicOn = S(ui + "IconMusicOn.png"),
                iconMusicOff = S(ui + "IconMusicOff.png"),
                arrowLeft = S(ui + "RedArrowLeft.png"),
                arrowRight = S(ui + "RedArrowRight.png"),
                diamond = S(gp + "Diamond.png"),
                whiteSquare = S(gp + "WhiteSquare.png"),
                purpleBrick = S(gp + "PurpleBrick.png"),
                mintBrick = S(gp + "MintBrick.png"),
                blueBrick = S(gp + "BlueBrick.png"),
                particle = S(gp + "Particle.png"),
                jumpTrail = S(gp + "JumpTrail.png"),
                wordmark = S("Assets/Art/Brand/Logo_Wordmark.png"),
                logoMark = S("Assets/Art/Brand/LogoMark.png"),
                medals = new MedalSpriteSet
                {
                    noneMedal = S(md + "MedalNone.png"),
                    bronzeMedal = S(md + "MedalBronze.png"),
                    silverMedal = S(md + "MedalSilver.png"),
                    goldMedal = S(md + "MedalGold.png"),
                    platinumMedal = S(md + "MedalPlatinum.png")
                }
            };
        }
    }

    /// <summary>Low-level uGUI construction helpers. Every colour and text style goes through theme tokens.</summary>
    public static class UIFactory
    {
        public static UIThemeConfig Theme;
        public static UiArt Art;

        // Brick sprites are imported at 384 PPU for world space; scale their 9-slice borders up for UI use.
        public const float BrickUiPixelsPerUnitMultiplier = 0.45f;

        // ------------------------------------------------------------------ primitives

        public static GameObject Obj(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.layer = LayerMask.NameToLayer("UI");
            return go;
        }

        public static RectTransform Rect(GameObject go) => go.GetComponent<RectTransform>();

        public static void Stretch(RectTransform r, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(left, bottom);
            r.offsetMax = new Vector2(-right, -top);
        }

        public static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            r.anchorMin = anchor;
            r.anchorMax = anchor;
            r.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        public static Image Img(string name, Transform parent, Sprite sprite, ColorToken token, float alpha = 1f, bool bindToken = true)
        {
            GameObject go = Obj(name, parent);
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            img.color = Theme.GetColor(token, alpha);
            if (bindToken)
            {
                go.AddComponent<ThemedGraphic>().Configure(Theme, token, alpha);
            }
            return img;
        }

        public static Image Sliced(string name, Transform parent, Sprite sprite, ColorToken token, float alpha = 1f, bool bindToken = true)
        {
            Image img = Img(name, parent, sprite, token, alpha, bindToken);
            img.type = Image.Type.Sliced;
            return img;
        }

        /// <summary>Raw (non-tokenised) image for pre-coloured art: medals, brand, coloured bricks.</summary>
        public static Image Art_(string name, Transform parent, Sprite sprite, float alpha = 1f)
        {
            GameObject go = Obj(name, parent);
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            img.preserveAspect = true;
            img.color = new Color(1f, 1f, 1f, alpha);
            return img;
        }

        public static TextMeshProUGUI Text(
            string name,
            Transform parent,
            string content,
            TextStyleToken style,
            ColorToken color,
            TextAlignmentOptions align = TextAlignmentOptions.Center,
            bool bindColor = true)
        {
            GameObject go = Obj(name, parent);
            TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
            t.text = content;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.extraPadding = true;
            t.raycastTarget = false;
            t.richText = false;
            go.AddComponent<ThemedText>().Configure(Theme, style, color, bindColor);
            return t;
        }

        public static HorizontalLayoutGroup Row(GameObject go, float spacing, TextAnchor align = TextAnchor.MiddleCenter)
        {
            HorizontalLayoutGroup h = go.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = align;
            h.spacing = spacing;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            return h;
        }

        public static void Fixed(GameObject go, float w, float h)
        {
            LayoutElement le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            le.preferredWidth = w;
            le.preferredHeight = h;
            le.minWidth = w;
            le.minHeight = h;
            le.flexibleWidth = 0f;
            le.flexibleHeight = 0f;
        }

        /// <summary>Full-bleed panel background that extends past the safe area (notch / home bar regions).</summary>
        public static Image Backdrop(string name, Transform parent, ColorToken token, float alpha = 1f, bool raycast = true)
        {
            Image bg = Img(name, parent, null, token, alpha);
            bg.raycastTarget = raycast;
            Stretch(bg.rectTransform, -400f, -400f, -400f, -400f);
            return bg;
        }

        public static Image Shadow(Transform parent, float spread = 34f, float drop = 10f, float alpha = 0.85f)
        {
            Image sh = Sliced("Shadow", parent, Art.softCardShadow, ColorToken.Surface, alpha, false);
            sh.color = new Color(1f, 1f, 1f, alpha);
            Stretch(sh.rectTransform, -spread, -spread - drop, -spread, -spread + drop);
            return sh;
        }

        /// <summary>Crisp hairline pill rim behind light pills so white chips pop sharply against white backgrounds.</summary>
        public static Image PillBorder(Transform parent, float height, float stroke = 3f)
        {
            Image border = Sliced("Border", parent, Art.badgePill, ColorToken.Hairline, 1f, true);
            Stretch(border.rectTransform, -stroke, -stroke, -stroke, -stroke);
            border.pixelsPerUnitMultiplier = 96f / Mathf.Max(1f, height + stroke * 2f);
            return border;
        }

        /// <summary>Two-tone purple / mint capsule accent, the signature divider of the design system.</summary>
        public static RectTransform AccentPair(Transform parent, string name, float width, float height = 10f, float gap = 12f)
        {
            GameObject root = Obj(name, parent);
            RectTransform r = Rect(root);
            r.sizeDelta = new Vector2(width, height);

            Image left = Sliced("Purple", root.transform, Art.accentBar, ColorToken.BrickPurple);
            RectTransform lr = left.rectTransform;
            lr.anchorMin = new Vector2(0f, 0f);
            lr.anchorMax = new Vector2(0.5f, 1f);
            lr.offsetMin = Vector2.zero;
            lr.offsetMax = new Vector2(-gap * 0.5f, 0f);

            left.pixelsPerUnitMultiplier = 24f / height;
            Image right = Sliced("Mint", root.transform, Art.accentBar, ColorToken.BrickMint);
            right.pixelsPerUnitMultiplier = 24f / height;
            RectTransform rr = right.rectTransform;
            rr.anchorMin = new Vector2(0.5f, 0f);
            rr.anchorMax = new Vector2(1f, 1f);
            rr.offsetMin = new Vector2(gap * 0.5f, 0f);
            rr.offsetMax = Vector2.zero;
            return r;
        }

        // ------------------------------------------------------------------ components

        /// <summary>Tactile pill button: ambient shadow, 3D bevel ledge, face with icon + label row.</summary>
        public static ThemedButton TactileButton(
            string name,
            Transform parent,
            ButtonVariant variant,
            string label,
            Sprite icon,
            ColorToken face,
            ColorToken ledge,
            bool idlePulse = false)
        {
            ComponentMetrics m = Theme.metrics;
            bool primary = variant == ButtonVariant.Primary;
            Vector2 size = primary ? m.primaryButtonSize : m.secondaryButtonSize;
            float depth = primary ? m.primaryLedgeDepth : m.secondaryLedgeDepth;
            float iconSize = primary ? m.primaryIconSize : m.secondaryIconSize;

            GameObject root = Obj(name, parent);
            RectTransform rr = Rect(root);
            rr.sizeDelta = size;

            Image hit = root.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            hit.raycastTarget = true;

            Image shadow = Shadow(root.transform, 32f, depth + 6f, 0.82f);

            float faceHeight = size.y - depth;
            Image ledgeImg = Sliced("Ledge", root.transform, Art.tactilePillShadow, ledge, 1f, false);
            ledgeImg.pixelsPerUnitMultiplier = 128f / faceHeight;
            Stretch(ledgeImg.rectTransform, 0f, 0f, 0f, depth);

            Image faceImg = Sliced("Face", root.transform, Art.tactilePillFace, face, 1f, false);
            Stretch(faceImg.rectTransform, 0f, depth, 0f, 0f);
            faceImg.pixelsPerUnitMultiplier = 128f / faceHeight;

            GameObject content = Obj("Content", faceImg.transform);
            Stretch(Rect(content), 24f, 0f, 24f, 0f);
            Row(content, m.contentSpacing);

            Image iconImg = null;
            if (icon != null)
            {
                iconImg = Img("Icon", content.transform, icon, ColorToken.TextOnAction, 1f, false);
                iconImg.preserveAspect = true;
                Fixed(iconImg.gameObject, iconSize, iconSize);
            }

            TextMeshProUGUI text = Text("Label", content.transform, label,
                primary ? TextStyleToken.Button : TextStyleToken.ButtonSmall, ColorToken.TextOnAction,
                TextAlignmentOptions.Center, false);

            Button btn = root.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = faceImg;

            ThemedButton tb = root.AddComponent<ThemedButton>();
            tb.Configure(Theme, variant, faceImg, ledgeImg, shadow, iconImg, text, face, ledge, ColorToken.TextOnAction);

            root.AddComponent<UIButtonJuice>().Configure(faceImg.rectTransform, -depth * 0.8f, idlePulse);
            return tb;
        }

        /// <summary>Brick-shaped (squircle) icon button with baked soft shadow.</summary>
        public static ThemedButton IconButton(string name, Transform parent, Sprite icon, ColorToken iconToken = ColorToken.TextPrimary)
        {
            float s = Theme.metrics.iconButtonSize;
            GameObject root = Obj(name, parent);
            Rect(root).sizeDelta = new Vector2(s, s);

            Image hit = root.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            hit.raycastTarget = true;

            Image surface = SquircleSurface(root.transform, s);

            Image glyph = Img("Icon", root.transform, icon, iconToken, 1f, false);
            glyph.preserveAspect = true;
            Place(glyph.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * Theme.metrics.iconButtonGlyphSize);

            Button btn = root.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = surface;

            ThemedButton tb = root.AddComponent<ThemedButton>();
            tb.Configure(Theme, ButtonVariant.Icon, surface, null, null, glyph, null, ColorToken.Surface, ColorToken.Surface, iconToken);
            root.AddComponent<UIButtonJuice>().Configure(null, 0f, false);
            return tb;
        }

        private static Image SquircleSurface(Transform parent, float visibleSize)
        {
            // IconButtonSurface.png: 192px canvas, 140px surface at (26, 20) -> expand so the surface == visibleSize.
            float k = visibleSize / 140f;
            Image surface = Img("Surface", parent, Art.iconButtonSurface, ColorToken.Surface, 1f, false);
            Stretch(surface.rectTransform, -26f * k, -32f * k, -26f * k, -20f * k);
            return surface;
        }

        public static ThemedIconToggle IconToggle(string name, Transform parent, Sprite on, Sprite off)
        {
            float s = Theme.metrics.iconButtonSize;
            GameObject root = Obj(name, parent);
            Rect(root).sizeDelta = new Vector2(s, s);

            Image hit = root.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            hit.raycastTarget = true;

            Image surface = SquircleSurface(root.transform, s);
            Image glyph = Img("Icon", root.transform, on, ColorToken.TextPrimary, 1f, false);
            glyph.preserveAspect = true;
            Place(glyph.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * Theme.metrics.iconButtonGlyphSize);

            Button btn = root.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = surface;

            ThemedIconToggle toggle = root.AddComponent<ThemedIconToggle>();
            toggle.Configure(Theme, surface, glyph, on, off);
            root.AddComponent<UIButtonJuice>().Configure(null, 0f, false);
            return toggle;
        }

        /// <summary>Elevated card shell: shadow + hairline surface + accent pair + uppercase label.</summary>
        public static RectTransform Card(string name, Transform parent, Vector2 size, string label, out TextMeshProUGUI labelText)
        {
            GameObject root = Obj(name, parent);
            RectTransform r = Rect(root);
            r.sizeDelta = size;

            Shadow(root.transform, 38f, 12f, 0.9f);
            Image surface = Sliced("Surface", root.transform, Art.softCardSurface, ColorToken.Surface);
            Stretch(surface.rectTransform);

            RectTransform accents = AccentPair(root.transform, "Accents", 0f, 12f);
            accents.anchorMin = new Vector2(0f, 1f);
            accents.anchorMax = new Vector2(1f, 1f);
            accents.pivot = new Vector2(0.5f, 1f);
            accents.offsetMin = new Vector2(48f, -40f);
            accents.offsetMax = new Vector2(-48f, -28f);

            labelText = Text("Label", root.transform, label, TextStyleToken.Label, ColorToken.TextSecondary);
            Place(labelText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(size.x - 60f, 40f));
            return r;
        }

        public static MedalBadgeView MedalBadge(string name, Transform parent, float size)
        {
            GameObject root = Obj(name, parent);
            Rect(root).sizeDelta = new Vector2(size, size);

            Image backing = Img("Backing", root.transform, Art.circleDisc, ColorToken.BackgroundSecondary, 1f, false);
            Stretch(backing.rectTransform);

            Image medal = Art_("Medal", root.transform, Art.medals.goldMedal);
            Stretch(medal.rectTransform, -size * 0.06f, -size * 0.10f, -size * 0.06f, -size * 0.02f);
            Mask mask = medal.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = true;

            Image shine = Art_("Shine", medal.transform, Art.shineSweep, 0.85f);
            shine.preserveAspect = false;
            Place(shine.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-size, 0f), new Vector2(size * 0.32f, size * 1.6f));
            shine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -22f);
            shine.gameObject.SetActive(false);

            Image sp1 = Img("Sparkle1", root.transform, Art.sparkle, ColorToken.Reward, 1f, false);
            Place(sp1.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(size * 0.42f, size * 0.36f), Vector2.one * size * 0.18f);
            Image sp2 = Img("Sparkle2", root.transform, Art.sparkle, ColorToken.Reward, 1f, false);
            Place(sp2.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-size * 0.44f, -size * 0.18f), Vector2.one * size * 0.12f);
            sp1.color = Theme.GetColor(ColorToken.Reward, 0f);
            sp2.color = Theme.GetColor(ColorToken.Reward, 0f);

            MedalReveal reveal = root.AddComponent<MedalReveal>();
            reveal.Configure(medal.rectTransform, shine.rectTransform, new[] { sp1, sp2 });
            sp1.color = Theme.GetColor(ColorToken.Reward, 0f);
            sp2.color = Theme.GetColor(ColorToken.Reward, 0f);

            MedalBadgeView view = root.AddComponent<MedalBadgeView>();
            view.Configure(backing, medal, reveal, Art.medals);
            return view;
        }

        public static RectTransform NewBestBadge(string name, Transform parent)
        {
            GameObject root = Obj(name, parent);
            RectTransform r = Rect(root);
            r.sizeDelta = new Vector2(300f, 66f);

            Shadow(root.transform, 24f, 6f, 0.72f);
            Image ledge = Sliced("Ledge", root.transform, Art.badgePill, ColorToken.RewardShade);
            Stretch(ledge.rectTransform, 0f, -6f, 0f, 6f);
            ledge.pixelsPerUnitMultiplier = 96f / 66f;
            Image face = Sliced("Face", root.transform, Art.badgePill, ColorToken.Reward);
            Stretch(face.rectTransform);
            face.pixelsPerUnitMultiplier = 96f / 66f;

            GameObject content = Obj("Content", root.transform);
            Stretch(Rect(content), 20f, 0f, 20f, 0f);
            Row(content, 12f);
            Image crown = Img("Crown", content.transform, Art.iconCrown, ColorToken.TextOnAction);
            crown.preserveAspect = true;
            Fixed(crown.gameObject, 32f, 32f);
            Text("Label", content.transform, "NEW BEST", TextStyleToken.Badge, ColorToken.TextOnAction);
            return r;
        }

        public static CelebrationBurst Celebration(Transform parent)
        {
            GameObject go = Obj("CelebrationBurst", parent);
            Stretch(Rect(go));
            CelebrationBurst burst = go.AddComponent<CelebrationBurst>();
            burst.Configure(
                new[] { Art.diamondShape, Art.roundedSquareBrick, Art.dot, Art.sparkle },
                new[]
                {
                    Theme.GetColor(ColorToken.BrickPurple), Theme.GetColor(ColorToken.BrickMint), Theme.GetColor(ColorToken.Reward),
                    Theme.GetColor(ColorToken.Coral), Theme.GetColor(ColorToken.ActionSecondary)
                });
            return burst;
        }

        /// <summary>Soft floating pastel bricks framing a screen.</summary>
        /// <param name="menuLayout">Main menu variant: keeps the corner icon buttons and the lower card row clear.</param>
        public static FloatingDecorAnimator.FloatingItem[] DecorBricks(Transform parent, bool menuLayout = false)
        {
            GameObject root = Obj("PastelDecor", parent);
            Stretch(Rect(root));

            var specs = menuLayout
                ? new (Sprite sprite, Vector2 pos, Vector2 size, float alpha, float rot)[]
                {
                    (Art.purpleBrick, new Vector2(-470f, 690f), new Vector2(300f, 64f), 0.42f, 0f),
                    (Art.mintBrick, new Vector2(-372f, 590f), new Vector2(60f, 60f), 0.5f, 12f),
                    (Art.mintBrick, new Vector2(500f, 690f), new Vector2(280f, 64f), 0.5f, 0f),
                    (Art.purpleBrick, new Vector2(376f, 560f), new Vector2(54f, 54f), 0.36f, -10f),
                    (Art.mintBrick, new Vector2(-500f, -890f), new Vector2(300f, 64f), 0.48f, 0f),
                    (Art.purpleBrick, new Vector2(480f, -900f), new Vector2(280f, 64f), 0.4f, 0f),
                    (Art.purpleBrick, new Vector2(-400f, -800f), new Vector2(50f, 50f), 0.34f, 8f),
                    (Art.mintBrick, new Vector2(410f, -806f), new Vector2(46f, 46f), 0.5f, -14f)
                }
                : new (Sprite sprite, Vector2 pos, Vector2 size, float alpha, float rot)[]
            {
                (Art.purpleBrick, new Vector2(-470f, 820f), new Vector2(300f, 64f), 0.42f, 0f),
                (Art.mintBrick, new Vector2(-370f, 712f), new Vector2(60f, 60f), 0.5f, 12f),
                (Art.mintBrick, new Vector2(500f, 770f), new Vector2(280f, 64f), 0.5f, 0f),
                (Art.purpleBrick, new Vector2(372f, 652f), new Vector2(54f, 54f), 0.36f, -10f),
                (Art.mintBrick, new Vector2(-500f, -820f), new Vector2(300f, 64f), 0.48f, 0f),
                (Art.purpleBrick, new Vector2(480f, -860f), new Vector2(280f, 64f), 0.4f, 0f),
                (Art.purpleBrick, new Vector2(-380f, -720f), new Vector2(50f, 50f), 0.34f, 8f),
                (Art.mintBrick, new Vector2(400f, -748f), new Vector2(46f, 46f), 0.5f, -14f)
            };

            var items = new List<FloatingDecorAnimator.FloatingItem>();
            for (int i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                Image img = Art_($"Brick{i}", root.transform, s.sprite, s.alpha);
                img.preserveAspect = false;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = BrickUiPixelsPerUnitMultiplier;
                Place(img.rectTransform, new Vector2(0.5f, 0.5f), s.pos, s.size);
                img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, s.rot);
                items.Add(new FloatingDecorAnimator.FloatingItem
                {
                    target = img.rectTransform,
                    amplitudeY = 7f + (i % 3) * 2f,
                    amplitudeX = (i % 2 == 0 ? 4f : -4f),
                    speed = 0.8f + (i % 4) * 0.15f,
                    phaseOffset = i * 0.9f,
                    rotationAmplitude = s.size.x < 80f ? 6f : 0f
                });
            }

            return items.ToArray();
        }

        public static Image[] DottedArc(Transform parent, string prefix, ColorToken color, Vector2 p0, Vector2 p1, Vector2 p2, int count, float minSize, float maxSize)
        {
            Image[] dots = new Image[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / (count - 1);
                float u = 1f - t;
                Vector2 pt = u * u * p0 + 2f * u * t * p1 + t * t * p2;
                float size = Mathf.Lerp(minSize, maxSize, Mathf.Sin(t * Mathf.PI));
                Image dot = Img($"{prefix}{i:00}", parent, Art.dot, color, 0.48f, false);
                Place(dot.rectTransform, new Vector2(0.5f, 0.5f), pt, Vector2.one * size);
                dots[i] = dot;
            }
            return dots;
        }
    }
}
