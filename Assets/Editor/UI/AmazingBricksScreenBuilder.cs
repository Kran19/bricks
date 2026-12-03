using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace AmazingBricks.Editor
{
    /// <summary>
    /// Builds the reusable component prefab library (Assets/Prefabs/UI/Components) and the five screen
    /// prefabs (Assets/Prefabs/UI/Screens). Screens are composed from nested component prefab instances.
    /// </summary>
    public static class ScreenBuilder
    {
        public const string ComponentDir = "Assets/Prefabs/UI/Components";
        public const string ScreenDir = "Assets/Prefabs/UI/Screens";

        private static readonly Dictionary<string, GameObject> Components = new Dictionary<string, GameObject>();

        private static UIThemeConfig Theme => UIFactory.Theme;
        private static UiArt Art => UIFactory.Art;

        // ================================================================== component library

        public static void BuildComponentLibrary(Transform staging)
        {
            Directory.CreateDirectory(ComponentDir);
            Components.Clear();

            Save(UIFactory.TactileButton("PrimaryButton", staging, ButtonVariant.Primary, "PLAY", Art.iconPlay,
                ColorToken.ActionPrimary, ColorToken.ActionPrimaryShade, true).gameObject);
            Save(UIFactory.TactileButton("SecondaryButton", staging, ButtonVariant.Secondary, "HOME", Art.iconHome,
                ColorToken.ActionSecondary, ColorToken.ActionSecondaryShade).gameObject);
            Save(UIFactory.IconButton("IconButton", staging, Art.iconPause).gameObject);
            Save(UIFactory.IconToggle("SoundToggle", staging, Art.iconSpeakerOn, Art.iconSpeakerOff).gameObject);
            Save(UIFactory.IconToggle("MusicToggle", staging, Art.iconMusicOn, Art.iconMusicOff).gameObject);
            Save(UIFactory.MedalBadge("MedalBadge", staging, 140f).gameObject);
            Save(UIFactory.NewBestBadge("NewBestBadge", staging).gameObject);
            Save(BuildScoreCard(staging));
            Save(BuildBestScoreCard(staging));
            Save(BuildRewardCard(staging));
        }

        private static void Save(GameObject go)
        {
            string path = $"{ComponentDir}/{go.name}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Components[go.name] = prefab;
            Object.DestroyImmediate(go);
        }

        public static GameObject Instance(string component, Transform parent, string instanceName = null)
        {
            if (!Components.TryGetValue(component, out GameObject prefab) || prefab == null)
            {
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ComponentDir}/{component}.prefab");
                Components[component] = prefab;
            }

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (!string.IsNullOrEmpty(instanceName)) go.name = instanceName;
            return go;
        }

        private static T Find<T>(GameObject root, string path) where T : Component
        {
            Transform t = root.transform.Find(path);
            return t != null ? t.GetComponent<T>() : null;
        }

        private static GameObject BuildScoreCard(Transform parent)
        {
            RectTransform card = UIFactory.Card("ScoreCard", parent, new Vector2(880f, 380f), "SCORE", out _);
            TextMeshProUGUI value = UIFactory.Text("Value", card, "0", TextStyleToken.ScoreHero, ColorToken.TextPrimary);
            UIFactory.Place(value.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -36f), new Vector2(760f, 210f));
            value.gameObject.AddComponent<ScoreCountUp>();
            return card.gameObject;
        }

        private static GameObject BuildBestScoreCard(Transform parent)
        {
            RectTransform card = UIFactory.Card("BestScoreCard", parent, new Vector2(428f, 340f), "BEST SCORE", out _);
            TextMeshProUGUI value = UIFactory.Text("Value", card, "0", TextStyleToken.Score, ColorToken.TextPrimary);
            UIFactory.Place(value.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(380f, 120f));
            TextMeshProUGUI caption = UIFactory.Text("Caption", card, "PERSONAL RECORD", TextStyleToken.Caption, ColorToken.TextSecondary);
            UIFactory.Place(caption.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(380f, 36f));
            return card.gameObject;
        }

        private static GameObject BuildRewardCard(Transform parent)
        {
            RectTransform card = UIFactory.Card("RewardCard", parent, new Vector2(428f, 340f), "REWARD", out _);
            GameObject badge = Instance("MedalBadge", card, "MedalBadge");
            UIFactory.Place(badge.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(108f, 108f));

            TextMeshProUGUI caption = UIFactory.Text("Caption", card, "GOLD", TextStyleToken.Caption, ColorToken.TextPrimary);
            UIFactory.Place(caption.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 88f), new Vector2(380f, 34f));

            const float track = 264f;
            Image trackImg = UIFactory.Sliced("ProgressTrack", card, Art.accentBar, ColorToken.BackgroundSecondary);
            UIFactory.Place(trackImg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 58f), new Vector2(track, 12f));
            trackImg.pixelsPerUnitMultiplier = 24f / 12f;
            Image fill = UIFactory.Sliced("Fill", trackImg.transform, Art.accentBar, ColorToken.Reward);
            UIFactory.Place(fill.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(track * 0.5f, 12f), new Vector2(0f, 0.5f));
            fill.pixelsPerUnitMultiplier = 24f / 12f;

            TextMeshProUGUI next = UIFactory.Text("NextReward", card, "PLATINUM AT 30", TextStyleToken.Caption, ColorToken.TextSecondary);
            next.fontSize = 22f;
            UIFactory.Place(next.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(380f, 28f));
            return card.gameObject;
        }

        private static ThemedButton Btn(string component, Transform parent, string name, Vector2 anchor, Vector2 pos,
            string label, Sprite icon, ColorToken face, ColorToken ledge, ColorToken content = ColorToken.TextOnAction)
        {
            GameObject go = Instance(component, parent, name);
            RectTransform r = go.GetComponent<RectTransform>();
            r.anchorMin = anchor;
            r.anchorMax = anchor;
            r.anchoredPosition = pos;
            ThemedButton tb = go.GetComponent<ThemedButton>();
            tb.SetLabel(label);
            tb.SetIcon(icon);
            if (tb.Icon != null) tb.Icon.gameObject.SetActive(icon != null);
            tb.SetTokens(face, ledge, content);
            return tb;
        }

        private static ThemedButton IconBtn(Transform parent, string name, Sprite icon, Vector2 anchor, Vector2 pos)
        {
            GameObject go = Instance("IconButton", parent, name);
            RectTransform r = go.GetComponent<RectTransform>();
            r.anchorMin = anchor;
            r.anchorMax = anchor;
            r.anchoredPosition = pos;
            ThemedButton tb = go.GetComponent<ThemedButton>();
            tb.SetIcon(icon);
            return tb;
        }

        private static ThemedIconToggle Toggle(string component, Transform parent, string name, Vector2 anchor, Vector2 pos)
        {
            GameObject go = Instance(component, parent, name);
            RectTransform r = go.GetComponent<RectTransform>();
            r.anchorMin = anchor;
            r.anchorMax = anchor;
            r.anchoredPosition = pos;
            return go.GetComponent<ThemedIconToggle>();
        }

        private static RectTransform Group(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            GameObject g = UIFactory.Obj(name, parent);
            RectTransform r = UIFactory.Rect(g);
            UIFactory.Place(r, new Vector2(0.5f, 0.5f), pos, size);
            return r;
        }

        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        private static readonly Vector2 TopRight = new Vector2(1f, 1f);
        private static readonly Vector2 TopCenter = new Vector2(0.5f, 1f);

        // ================================================================== SCREEN 01: MAIN MENU

        public static MainMenuController BuildMainMenu(Transform parent)
        {
            GameObject root = UIFactory.Obj("MainMenuPanel", parent);
            UIFactory.Stretch(UIFactory.Rect(root));
            CanvasGroup cg = root.AddComponent<CanvasGroup>();
            UIFactory.Backdrop("Background", root.transform, ColorToken.Background);

            var floating = new List<FloatingDecorAnimator.FloatingItem>(UIFactory.DecorBricks(root.transform, true));

            // Hero: floating faceted diamond with a breathing ground shadow
            Image heroShadow = UIFactory.Img("HeroShadow", root.transform, Art.circleDisc, ColorToken.Shadow, 0.13f);
            UIFactory.Place(heroShadow.rectTransform, Center, new Vector2(0f, 466f), new Vector2(156f, 22f));
            Image hero = UIFactory.Art_("HeroDiamond", root.transform, Art.diamond);
            UIFactory.Place(hero.rectTransform, Center, new Vector2(0f, 604f), new Vector2(204f, 204f));
            floating.Add(new FloatingDecorAnimator.FloatingItem { target = hero.rectTransform, amplitudeY = 16f, speed = 2.1f, rotationAmplitude = 4f });
            floating.Add(new FloatingDecorAnimator.FloatingItem { target = heroShadow.rectTransform, speed = 2.1f, scaleAmplitude = -0.18f });
            root.AddComponent<FloatingDecorAnimator>().Configure(floating.ToArray());

            Image logo = UIFactory.Art_("Wordmark", root.transform, Art.wordmark);
            UIFactory.Place(logo.rectTransform, Center, new Vector2(0f, 270f), new Vector2(780f, 397f));

            ThemedButton play = Btn("PrimaryButton", root.transform, "PlayButton", Center, new Vector2(0f, -40f),
                "PLAY", Art.iconPlay, ColorToken.ActionPrimary, ColorToken.ActionPrimaryShade);

            RectTransform secondary = Group("SecondaryRow", root.transform, new Vector2(0f, -218f), new Vector2(632f, 112f));
            ThemedButton rate = Btn("SecondaryButton", secondary, "RateButton", Center, new Vector2(-166f, 0f),
                "RATE", Art.iconStar, ColorToken.Coral, ColorToken.CoralShade);
            ThemedButton share = Btn("SecondaryButton", secondary, "ShareButton", Center, new Vector2(166f, 0f),
                "SHARE", Art.iconShare, ColorToken.ActionShare, ColorToken.ActionShareShade);

            ThemedButton help = IconBtn(root.transform, "SettingsButton", Art.iconSettings, TopLeft, new Vector2(104f, -104f));
            ThemedIconToggle sound = Toggle("SoundToggle", root.transform, "SoundToggle", TopRight, new Vector2(-240f, -104f));
            ThemedIconToggle music = Toggle("MusicToggle", root.transform, "MusicToggle", TopRight, new Vector2(-104f, -104f));

            RectTransform cards = Group("CardsRow", root.transform, new Vector2(0f, -566f), new Vector2(880f, 340f));
            GameObject best = Instance("BestScoreCard", cards, "BestScoreCard");
            UIFactory.Place(best.GetComponent<RectTransform>(), Center, new Vector2(-226f, 0f), new Vector2(428f, 340f));
            GameObject reward = Instance("RewardCard", cards, "RewardCard");
            UIFactory.Place(reward.GetComponent<RectTransform>(), Center, new Vector2(226f, 0f), new Vector2(428f, 340f));

            UIPanelAnimator animator = root.AddComponent<UIPanelAnimator>();
            animator.Configure(cg, new[] { logo.rectTransform, play.GetComponent<RectTransform>(), secondary, cards });
            animator.ConfigureTiming(Theme.motion.panelFade, Theme.motion.panelStagger, Theme.motion.panelElementDuration);

            MainMenuController ctrl = root.AddComponent<MainMenuController>();
            ctrl.ConfigureReferences(
                root, animator, play.Button, rate, share, help.Button, sound, music,
                Find<TextMeshProUGUI>(best, "Value"),
                reward.GetComponentInChildren<MedalBadgeView>(),
                Find<TextMeshProUGUI>(reward, "Caption"),
                Find<TextMeshProUGUI>(reward, "NextReward"),
                Find<RectTransform>(reward, "ProgressTrack/Fill"),
                264f);
            return ctrl;
        }

        // ================================================================== SCREEN 02: HOW TO PLAY

        public static TutorialController BuildTutorial(Transform parent)
        {
            GameObject root = UIFactory.Obj("TutorialPanel", parent);
            UIFactory.Stretch(UIFactory.Rect(root));

            // ---- Phase 1: illustrated instructions
            GameObject instructions = UIFactory.Obj("HowToPlay", root.transform);
            UIFactory.Stretch(UIFactory.Rect(instructions));
            CanvasGroup icg = instructions.AddComponent<CanvasGroup>();
            UIFactory.Backdrop("Background", instructions.transform, ColorToken.Background);
            instructions.AddComponent<FloatingDecorAnimator>().Configure(UIFactory.DecorBricks(instructions.transform));

            RectTransform header = Group("Header", instructions.transform, new Vector2(0f, 740f), new Vector2(900f, 140f));
            TextMeshProUGUI title = UIFactory.Text("Title", header, "HOW TO PLAY", TextStyleToken.ScreenTitle, ColorToken.TextPrimary);
            UIFactory.Place(title.rectTransform, Center, new Vector2(0f, 20f), new Vector2(900f, 100f));
            RectTransform accent = UIFactory.AccentPair(header, "Accent", 200f);
            UIFactory.Place(accent, Center, new Vector2(0f, -50f), new Vector2(200f, 10f));
            FitAccent(accent);

            RectTransform illus = Group("Illustration", instructions.transform, new Vector2(0f, 170f), new Vector2(900f, 820f));
            Brick(illus, "GateLeft", Art.purpleBrick, new Vector2(-300f, 330f), new Vector2(320f, 62f));
            Brick(illus, "GateRight", Art.purpleBrick, new Vector2(300f, 330f), new Vector2(320f, 62f));
            Brick(illus, "BrickA", Art.mintBrick, new Vector2(-350f, 30f), new Vector2(62f, 62f));
            Brick(illus, "BrickB", Art.mintBrick, new Vector2(370f, 120f), new Vector2(56f, 56f));

            Image ghostL = UIFactory.Img("GhostLeft", illus, Art.diamondShape, ColorToken.TextSecondary, 0.34f);
            UIFactory.Place(ghostL.rectTransform, Center, new Vector2(-280f, 150f), new Vector2(84f, 84f));
            Image ghostR = UIFactory.Img("GhostRight", illus, Art.diamondShape, ColorToken.TextSecondary, 0.34f);
            UIFactory.Place(ghostR.rectTransform, Center, new Vector2(280f, 150f), new Vector2(84f, 84f));

            Image[] leftDots = UIFactory.DottedArc(illus, "LeftArc", ColorToken.BrickPurpleDeep, new Vector2(-26f, -64f), new Vector2(-150f, 330f), new Vector2(-276f, 206f), 15, 10f, 15f);
            Image[] rightDots = UIFactory.DottedArc(illus, "RightArc", ColorToken.BrickMintDeep, new Vector2(26f, -64f), new Vector2(150f, 330f), new Vector2(276f, 206f), 15, 10f, 15f);

            Image heroShadow = UIFactory.Img("HeroShadow", illus, Art.circleDisc, ColorToken.Shadow, 0.10f);
            UIFactory.Place(heroShadow.rectTransform, Center, new Vector2(0f, -258f), new Vector2(130f, 20f));
            Image hero = UIFactory.Art_("Diamond", illus, Art.diamond);
            UIFactory.Place(hero.rectTransform, Center, new Vector2(0f, -150f), new Vector2(170f, 170f));

            Image traveler = UIFactory.Img("Traveler", illus, Art.diamondShape, ColorToken.TextPrimary, 0.9f, false);
            UIFactory.Place(traveler.rectTransform, Center, Vector2.zero, new Vector2(52f, 52f));
            illus.gameObject.AddComponent<TrajectoryDotsAnimator>().Configure(leftDots, rightDots, traveler.rectTransform, traveler);

            BuildDirectionRow(illus, new Vector2(0f, -360f), true, out _, out _);

            TextMeshProUGUI body = UIFactory.Text("Instruction", instructions.transform,
                "Tap to jump. Time your moves.\nBeat your best score.", TextStyleToken.Body, ColorToken.TextPrimary);
            body.lineSpacing = 12f;
            UIFactory.Place(body.rectTransform, Center, new Vector2(0f, -400f), new Vector2(900f, 120f));

            ThemedButton cont = Btn("PrimaryButton", instructions.transform, "ContinueButton", Center, new Vector2(0f, -640f),
                "CONTINUE", null, ColorToken.ActionPrimary, ColorToken.ActionPrimaryShade);

            UIPanelAnimator ianim = instructions.AddComponent<UIPanelAnimator>();
            ianim.Configure(icg, new[] { header, illus, body.rectTransform, cont.GetComponent<RectTransform>() });
            ianim.ConfigureTiming(Theme.motion.panelFade, Theme.motion.panelStagger, Theme.motion.panelElementDuration);

            // ---- Phase 2: ready cue over gameplay (non-blocking, aligned with playerStartPosition y = -3.20)
            GameObject ready = UIFactory.Obj("ReadyCue", root.transform);
            UIFactory.Stretch(UIFactory.Rect(ready));
            CanvasGroup rcg = ready.AddComponent<CanvasGroup>();
            rcg.blocksRaycasts = false;
            rcg.interactable = false;

            RectTransform cue = Group("Cue", ready.transform, new Vector2(0f, -614f), new Vector2(900f, 520f));
            Image rgL = UIFactory.Img("GhostLeft", cue, Art.diamondShape, ColorToken.TextSecondary, 0.22f);
            UIFactory.Place(rgL.rectTransform, Center, new Vector2(-240f, 165f), new Vector2(60f, 60f));
            Image rgR = UIFactory.Img("GhostRight", cue, Art.diamondShape, ColorToken.TextSecondary, 0.22f);
            UIFactory.Place(rgR.rectTransform, Center, new Vector2(240f, 165f), new Vector2(60f, 60f));
            Image[] rl = UIFactory.DottedArc(cue, "LeftArc", ColorToken.BrickPurpleDeep, new Vector2(-18f, 56f), new Vector2(-110f, 320f), new Vector2(-232f, 192f), 13, 8f, 12f);
            Image[] rr = UIFactory.DottedArc(cue, "RightArc", ColorToken.BrickPurpleDeep, new Vector2(18f, 56f), new Vector2(110f, 320f), new Vector2(232f, 192f), 13, 8f, 12f);
            cue.gameObject.AddComponent<TrajectoryDotsAnimator>().Configure(rl, rr, null, null);

            BuildDirectionRow(cue, new Vector2(0f, -124f), false, out RectTransform leftArrow, out RectTransform rightArrow);
            TextMeshProUGUI hint = UIFactory.Text("Hint", cue, "TAP LEFT OR RIGHT TO JUMP", TextStyleToken.Caption, ColorToken.TextSecondary);
            UIFactory.Place(hint.rectTransform, Center, new Vector2(0f, -204f), new Vector2(700f, 40f));
            ready.SetActive(false);

            TutorialController ctrl = root.AddComponent<TutorialController>();
            ctrl.ConfigureReferences(root, instructions, ianim, ready, rcg, cont.Button, leftArrow, rightArrow);
            root.SetActive(false);
            return ctrl;
        }

        private static void Brick(Transform parent, string name, Sprite sprite, Vector2 pos, Vector2 size)
        {
            Image img = UIFactory.Art_(name, parent, sprite);
            img.preserveAspect = false;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = UIFactory.BrickUiPixelsPerUnitMultiplier;
            UIFactory.Place(img.rectTransform, Center, pos, size);
        }

        /// <summary>[◀ LEFT]  ( TAP )  [RIGHT ▶] direction indicators.</summary>
        private static void BuildDirectionRow(Transform parent, Vector2 pos, bool withLabels, out RectTransform leftArrow, out RectTransform rightArrow)
        {
            RectTransform row = Group("DirectionRow", parent, pos, new Vector2(620f, 150f));

            GameObject pill = UIFactory.Obj("TapPill", row);
            RectTransform pr = UIFactory.Rect(pill);
            UIFactory.Place(pr, Center, Vector2.zero, new Vector2(236f, 90f));
            UIFactory.Shadow(pill.transform, 28f, 8f, 0.85f);
            UIFactory.PillBorder(pill.transform, 90f, 3f);
            Image pillFace = UIFactory.Sliced("Surface", pill.transform, Art.badgePill, ColorToken.Surface);
            UIFactory.Stretch(pillFace.rectTransform);
            pillFace.pixelsPerUnitMultiplier = 96f / 90f;
            TextMeshProUGUI tap = UIFactory.Text("Label", pill.transform, "TAP", TextStyleToken.Button, ColorToken.TextPrimary);
            UIFactory.Stretch(tap.rectTransform);
            pill.AddComponent<PulseScale>().Configure(0.06f, Vector2.zero, 4.2f);

            Image l = UIFactory.Art_("ArrowLeft", row, Art.arrowLeft);
            UIFactory.Place(l.rectTransform, Center, new Vector2(-220f, 0f), new Vector2(60f, 60f));
            Image r = UIFactory.Art_("ArrowRight", row, Art.arrowRight);
            UIFactory.Place(r.rectTransform, Center, new Vector2(220f, 0f), new Vector2(60f, 60f));
            leftArrow = l.rectTransform;
            rightArrow = r.rectTransform;

            if (withLabels)
            {
                l.gameObject.AddComponent<PulseScale>().Configure(0f, new Vector2(-8f, 0f), 5.2f);
                r.gameObject.AddComponent<PulseScale>().Configure(0f, new Vector2(8f, 0f), 5.2f);
                TextMeshProUGUI ll = UIFactory.Text("LeftLabel", row, "LEFT", TextStyleToken.Caption, ColorToken.TextSecondary);
                UIFactory.Place(ll.rectTransform, Center, new Vector2(-220f, -62f), new Vector2(160f, 34f));
                TextMeshProUGUI rl = UIFactory.Text("RightLabel", row, "RIGHT", TextStyleToken.Caption, ColorToken.TextSecondary);
                UIFactory.Place(rl.rectTransform, Center, new Vector2(220f, -62f), new Vector2(160f, 34f));
            }
        }

        private static void FitAccent(RectTransform accent)
        {
            foreach (Image img in accent.GetComponentsInChildren<Image>())
            {
                img.pixelsPerUnitMultiplier = 24f / Mathf.Max(1f, accent.sizeDelta.y);
            }
        }

        // ================================================================== SCREEN 03: GAMEPLAY HUD

        public static GameplayHudController BuildHud(Transform parent)
        {
            GameObject root = UIFactory.Obj("GameplayHUD", parent);
            UIFactory.Stretch(UIFactory.Rect(root));

            ThemedButton pause = IconBtn(root.transform, "PauseButton", Art.iconPause, TopLeft, new Vector2(104f, -104f));
            pause.gameObject.AddComponent<CanvasGroup>();

            TextMeshProUGUI score = UIFactory.Text("Score", root.transform, "0", TextStyleToken.HudScore, ColorToken.TextPrimary);
            UIFactory.Place(score.rectTransform, TopCenter, new Vector2(0f, -150f), new Vector2(600f, 170f));

            GameObject chip = UIFactory.Obj("BestChip", root.transform);
            RectTransform chipRect = UIFactory.Rect(chip);
            UIFactory.Place(chipRect, TopCenter, new Vector2(0f, -268f), new Vector2(264f, 60f));
            UIFactory.Shadow(chip.transform, 26f, 6f, 0.72f);
            UIFactory.PillBorder(chip.transform, 60f, 2.5f);
            Image chipBg = UIFactory.Sliced("Surface", chip.transform, Art.badgePill, ColorToken.Surface, 0.98f, false);
            UIFactory.Stretch(chipBg.rectTransform);
            chipBg.pixelsPerUnitMultiplier = 96f / 60f;
            GameObject chipRow = UIFactory.Obj("Content", chip.transform);
            UIFactory.Stretch(UIFactory.Rect(chipRow), 18f, 0f, 18f, 0f);
            UIFactory.Row(chipRow, 10f);
            Image crown = UIFactory.Img("Icon", chipRow.transform, Art.iconCrown, ColorToken.Reward, 1f, false);
            crown.preserveAspect = true;
            UIFactory.Fixed(crown.gameObject, 28f, 28f);
            TextMeshProUGUI chipText = UIFactory.Text("Label", chipRow.transform, "BEST 0", TextStyleToken.Caption, ColorToken.TextSecondary, TextAlignmentOptions.Center, false);

            GameObject toast = UIFactory.Obj("Toast", root.transform);
            RectTransform toastRect = UIFactory.Rect(toast);
            UIFactory.Place(toastRect, TopCenter, new Vector2(0f, -352f), new Vector2(460f, 64f));
            CanvasGroup toastGroup = toast.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;
            Image toastBg = UIFactory.Sliced("Surface", toast.transform, Art.badgePill, ColorToken.TextPrimary, 0.9f);
            UIFactory.Stretch(toastBg.rectTransform);
            toastBg.pixelsPerUnitMultiplier = 96f / 64f;
            TextMeshProUGUI toastText = UIFactory.Text("Label", toast.transform, "SPEED UP", TextStyleToken.Caption, ColorToken.TextOnAction);
            UIFactory.Stretch(toastText.rectTransform);

            // Coach hint (first-play tutorial): white pill in the lower third, never blocks taps.
            GameObject hint = UIFactory.Obj("CoachHint", root.transform);
            RectTransform hintRect = UIFactory.Rect(hint);
            UIFactory.Place(hintRect, new Vector2(0.5f, 0f), new Vector2(0f, 300f), new Vector2(860f, 84f));
            CanvasGroup hintGroup = hint.AddComponent<CanvasGroup>();
            hintGroup.alpha = 0f;
            hintGroup.blocksRaycasts = false;
            hintGroup.interactable = false;
            UIFactory.Shadow(hint.transform, 28f, 6f, 0.65f);
            UIFactory.PillBorder(hint.transform, 84f, 2.5f);
            Image hintBg = UIFactory.Sliced("Surface", hint.transform, Art.badgePill, ColorToken.Surface, 0.98f);
            UIFactory.Stretch(hintBg.rectTransform);
            hintBg.pixelsPerUnitMultiplier = 96f / 84f;
            hintBg.raycastTarget = false;
            TextMeshProUGUI hintText = UIFactory.Text("Label", hint.transform, TutorialCoach.HintClimb, TextStyleToken.Caption, ColorToken.TextPrimary);
            UIFactory.Stretch(hintText.rectTransform, 30f, 0f, 30f, 0f);
            hintText.enableAutoSizing = true;
            hintText.fontSizeMin = 18f;
            hintText.fontSizeMax = 26f;
            hintText.raycastTarget = false;

            GameplayHudController ctrl = root.AddComponent<GameplayHudController>();
            ctrl.ConfigureReferences(Theme, root, score.rectTransform, score, chip, chipRect, chipBg, chipText, crown,
                pause.Button, toastGroup, toastRect, toastText);
            ctrl.ConfigureHint(hintGroup, hintText);
            root.SetActive(false);
            return ctrl;
        }

        // ================================================================== SETTINGS OVERLAY

        public static SettingsController BuildSettings(Transform parent)
        {
            GameObject root = UIFactory.Obj("SettingsPanel", parent);
            UIFactory.Stretch(UIFactory.Rect(root));
            CanvasGroup cg = root.AddComponent<CanvasGroup>();
            Image scrim = UIFactory.Backdrop("Scrim", root.transform, ColorToken.Scrim, 1f, true);
            Button scrimButton = scrim.gameObject.AddComponent<Button>();
            scrimButton.transition = Selectable.Transition.None;

            GameObject card = UIFactory.Obj("Card", root.transform);
            RectTransform cr = UIFactory.Rect(card);
            UIFactory.Place(cr, Center, Vector2.zero, new Vector2(800f, 860f));
            UIFactory.Shadow(card.transform, 44f, 16f, 0.92f);
            Image surface = UIFactory.Sliced("Surface", card.transform, Art.softCardSurface, ColorToken.Surface);
            UIFactory.Stretch(surface.rectTransform);
            RectTransform accents = UIFactory.AccentPair(card.transform, "Accents", 0f, 12f);
            accents.anchorMin = new Vector2(0f, 1f);
            accents.anchorMax = new Vector2(1f, 1f);
            accents.offsetMin = new Vector2(56f, -42f);
            accents.offsetMax = new Vector2(-56f, -30f);
            FitAccent(accents);

            TextMeshProUGUI title = UIFactory.Text("Title", card.transform, "SETTINGS", TextStyleToken.ScreenTitle, ColorToken.TextPrimary);
            UIFactory.Place(title.rectTransform, TopCenter, new Vector2(0f, -130f), new Vector2(700f, 100f));

            ThemedButton close = IconBtn(card.transform, "CloseButton", Art.iconClose, TopRight, new Vector2(-74f, -128f));
            close.GetComponent<RectTransform>().localScale = Vector3.one * 0.8f;

            const float rowY = 100f;
            ThemedIconToggle sound = Toggle("SoundToggle", card.transform, "SoundToggle", Center, new Vector2(-220f, rowY));
            ThemedIconToggle music = Toggle("MusicToggle", card.transform, "MusicToggle", Center, new Vector2(0f, rowY));
            ThemedIconToggle haptics = Toggle("SoundToggle", card.transform, "HapticsToggle", Center, new Vector2(220f, rowY));
            Image hapticsIcon = Find<Image>(haptics.gameObject, "Icon");
            Image hapticsBg = Find<Image>(haptics.gameObject, "Surface");
            haptics.Configure(Theme, hapticsBg, hapticsIcon, Art.iconHapticsOn, Art.iconHapticsOff);

            string[] labels = { "SOUND", "MUSIC", "HAPTICS" };
            for (int i = 0; i < 3; i++)
            {
                TextMeshProUGUI l = UIFactory.Text(labels[i] + "Label", card.transform, labels[i], TextStyleToken.Caption, ColorToken.TextSecondary);
                UIFactory.Place(l.rectTransform, Center, new Vector2(-220f + 220f * i, rowY - 96f), new Vector2(200f, 34f));
            }

            Image divider = UIFactory.Img("Divider", card.transform, Art.whiteSquare, ColorToken.Hairline);
            UIFactory.Place(divider.rectTransform, Center, new Vector2(0f, -70f), new Vector2(620f, 3f));

            ThemedButton howTo = Btn("PrimaryButton", card.transform, "HowToPlayButton", Center, new Vector2(0f, -200f),
                "HOW TO PLAY", Art.iconHelp, ColorToken.ActionSecondary, ColorToken.ActionSecondaryShade);

            TextMeshProUGUI version = UIFactory.Text("Version", card.transform, "BRICK RUSH · v" + Application.version, TextStyleToken.Caption, ColorToken.TextSecondary);
            version.fontSize = 22f;
            UIFactory.Place(version.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(600f, 30f));

            UIPanelAnimator animator = root.AddComponent<UIPanelAnimator>();
            animator.Configure(cg, new[] { cr }, 0f, -24f, 0.9f);
            animator.ConfigureTiming(0.18f, 0f, 0.32f);

            SettingsController ctrl = root.AddComponent<SettingsController>();
            ctrl.ConfigureReferences(root, animator, close.Button, scrimButton, howTo.Button, sound, music, haptics);
            root.SetActive(false);
            return ctrl;
        }

        // ================================================================== SCREEN 04: PAUSE

        public static PauseMenuController BuildPause(Transform parent)
        {
            GameObject root = UIFactory.Obj("PauseOverlay", parent);
            UIFactory.Stretch(UIFactory.Rect(root));
            CanvasGroup cg = root.AddComponent<CanvasGroup>();
            UIFactory.Backdrop("Scrim", root.transform, ColorToken.Scrim, 1f, true);

            GameObject card = UIFactory.Obj("Card", root.transform);
            RectTransform cr = UIFactory.Rect(card);
            UIFactory.Place(cr, Center, new Vector2(0f, 0f), new Vector2(800f, 920f));
            UIFactory.Shadow(card.transform, 44f, 16f, 0.92f);
            Image surface = UIFactory.Sliced("Surface", card.transform, Art.softCardSurface, ColorToken.Surface);
            UIFactory.Stretch(surface.rectTransform);
            RectTransform accents = UIFactory.AccentPair(card.transform, "Accents", 0f, 12f);
            accents.anchorMin = new Vector2(0f, 1f);
            accents.anchorMax = new Vector2(1f, 1f);
            accents.offsetMin = new Vector2(56f, -42f);
            accents.offsetMax = new Vector2(-56f, -30f);
            FitAccent(accents);

            TextMeshProUGUI title = UIFactory.Text("Title", card.transform, "PAUSED", TextStyleToken.ScreenTitle, ColorToken.TextPrimary);
            UIFactory.Place(title.rectTransform, TopCenter, new Vector2(0f, -130f), new Vector2(700f, 100f));
            TextMeshProUGUI sub = UIFactory.Text("Subtitle", card.transform, "TAKE A BREATH", TextStyleToken.Caption, ColorToken.TextSecondary);
            UIFactory.Place(sub.rectTransform, TopCenter, new Vector2(0f, -196f), new Vector2(700f, 36f));

            ThemedButton resume = Btn("PrimaryButton", card.transform, "ResumeButton", Center, new Vector2(0f, 116f),
                "RESUME", Art.iconPlay, ColorToken.ActionPrimary, ColorToken.ActionPrimaryShade);
            ThemedButton restart = Btn("SecondaryButton", card.transform, "RestartButton", Center, new Vector2(-158f, -60f),
                "RESTART", Art.iconRestart, ColorToken.ActionSecondary, ColorToken.ActionSecondaryShade);
            ThemedButton home = Btn("SecondaryButton", card.transform, "HomeButton", Center, new Vector2(158f, -60f),
                "HOME", Art.iconHome, ColorToken.Surface, ColorToken.SurfaceShade, ColorToken.TextPrimary);

            Image divider = UIFactory.Img("Divider", card.transform, Art.whiteSquare, ColorToken.Hairline);
            UIFactory.Place(divider.rectTransform, Center, new Vector2(0f, -176f), new Vector2(620f, 3f));

            ThemedIconToggle sound = Toggle("SoundToggle", card.transform, "SoundToggle", Center, new Vector2(-130f, -272f));
            ThemedIconToggle music = Toggle("MusicToggle", card.transform, "MusicToggle", Center, new Vector2(130f, -272f));
            TextMeshProUGUI sl = UIFactory.Text("SoundLabel", card.transform, "SOUND", TextStyleToken.Caption, ColorToken.TextSecondary);
            UIFactory.Place(sl.rectTransform, Center, new Vector2(-130f, -366f), new Vector2(220f, 34f));
            TextMeshProUGUI ml = UIFactory.Text("MusicLabel", card.transform, "MUSIC", TextStyleToken.Caption, ColorToken.TextSecondary);
            UIFactory.Place(ml.rectTransform, Center, new Vector2(130f, -366f), new Vector2(220f, 34f));

            UIPanelAnimator animator = root.AddComponent<UIPanelAnimator>();
            animator.Configure(cg, new[] { cr }, 0f, -24f, 0.9f);
            animator.ConfigureTiming(0.18f, 0f, 0.32f);

            PauseMenuController ctrl = root.AddComponent<PauseMenuController>();
            ctrl.ConfigureReferences(root, animator, resume.Button, restart.Button, home.Button, sound, music);
            root.SetActive(false);
            return ctrl;
        }

        // ================================================================== SCREEN 05: GAME OVER

        public static GameOverController BuildGameOver(Transform parent)
        {
            GameObject root = UIFactory.Obj("GameOverPanel", parent);
            UIFactory.Stretch(UIFactory.Rect(root));
            CanvasGroup cg = root.AddComponent<CanvasGroup>();
            UIFactory.Backdrop("Background", root.transform, ColorToken.Background);
            root.AddComponent<FloatingDecorAnimator>().Configure(UIFactory.DecorBricks(root.transform));

            RectTransform header = Group("Header", root.transform, new Vector2(0f, 706f), new Vector2(900f, 140f));
            TextMeshProUGUI title = UIFactory.Text("Title", header, "GAME OVER", TextStyleToken.ScreenTitle, ColorToken.TextPrimary);
            UIFactory.Place(title.rectTransform, Center, new Vector2(0f, 20f), new Vector2(900f, 100f));
            RectTransform accent = UIFactory.AccentPair(header, "Accent", 200f);
            UIFactory.Place(accent, Center, new Vector2(0f, -50f), new Vector2(200f, 10f));
            FitAccent(accent);

            GameObject scoreCard = Instance("ScoreCard", root.transform, "ScoreCard");
            UIFactory.Place(scoreCard.GetComponent<RectTransform>(), Center, new Vector2(0f, 330f), new Vector2(880f, 380f));

            GameObject newBest = Instance("NewBestBadge", root.transform, "NewBestBadge");
            UIFactory.Place(newBest.GetComponent<RectTransform>(), Center, new Vector2(0f, 520f), new Vector2(300f, 66f));
            newBest.SetActive(false);

            RectTransform row = Group("ResultsRow", root.transform, new Vector2(0f, -46f), new Vector2(880f, 340f));
            GameObject best = Instance("BestScoreCard", row, "BestScoreCard");
            UIFactory.Place(best.GetComponent<RectTransform>(), Center, new Vector2(-226f, 0f), new Vector2(428f, 340f));
            Find<TextMeshProUGUI>(best, "Label").text = "BEST";
            Find<TextMeshProUGUI>(best, "Caption").text = "ALL TIME";
            GameObject reward = Instance("RewardCard", row, "RewardCard");
            UIFactory.Place(reward.GetComponent<RectTransform>(), Center, new Vector2(226f, 0f), new Vector2(428f, 340f));
            reward.transform.Find("ProgressTrack").gameObject.SetActive(false);
            reward.transform.Find("NextReward").gameObject.SetActive(false);
            RectTransform caption = Find<RectTransform>(reward, "Caption");
            caption.anchoredPosition = new Vector2(0f, 48f);
            RectTransform badge = Find<RectTransform>(reward, "MedalBadge");
            badge.anchoredPosition = new Vector2(0f, -6f);
            badge.sizeDelta = new Vector2(126f, 126f);

            ThemedButton again = Btn("PrimaryButton", root.transform, "PlayAgainButton", Center, new Vector2(0f, -372f),
                "PLAY AGAIN", Art.iconRestart, ColorToken.ActionPrimary, ColorToken.ActionPrimaryShade);

            RectTransform actions = Group("ActionsRow", root.transform, new Vector2(0f, -548f), new Vector2(632f, 112f));
            ThemedButton home = Btn("SecondaryButton", actions, "HomeButton", Center, new Vector2(-166f, 0f),
                "HOME", Art.iconHome, ColorToken.ActionSecondary, ColorToken.ActionSecondaryShade);
            ThemedButton share = Btn("SecondaryButton", actions, "ShareButton", Center, new Vector2(166f, 0f),
                "SHARE", Art.iconShare, ColorToken.ActionShare, ColorToken.ActionShareShade);

            CelebrationBurst burst = UIFactory.Celebration(root.transform);

            UIPanelAnimator animator = root.AddComponent<UIPanelAnimator>();
            animator.Configure(cg, new[] { header, scoreCard.GetComponent<RectTransform>(), row, again.GetComponent<RectTransform>(), actions },
                Theme.motion.gameOverEntranceDelay);
            animator.ConfigureTiming(Theme.motion.panelFade, Theme.motion.panelStagger, Theme.motion.panelElementDuration);

            TextMeshProUGUI scoreValue = Find<TextMeshProUGUI>(scoreCard, "Value");
            GameOverController ctrl = root.AddComponent<GameOverController>();
            ctrl.ConfigureReferences(Theme, root, animator, scoreValue, scoreValue.GetComponent<ScoreCountUp>(),
                Find<TextMeshProUGUI>(best, "Value"), reward.GetComponentInChildren<MedalBadgeView>(),
                Find<TextMeshProUGUI>(reward, "Caption"), newBest, newBest.GetComponent<RectTransform>(), burst,
                again.Button, home.Button, share);
            root.SetActive(false);
            return ctrl;
        }

        // ================================================================== prefab helpers

        public static GameObject SaveScreen(GameObject screenRoot)
        {
            Directory.CreateDirectory(ScreenDir);
            string path = $"{ScreenDir}/{screenRoot.name}.prefab";
            return PrefabUtility.SaveAsPrefabAssetAndConnect(screenRoot, path, InteractionMode.AutomatedAction);
        }

        public static GameObject InstantiateScreen(string name, Transform parent)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ScreenDir}/{name}.prefab");
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        }
    }
}
