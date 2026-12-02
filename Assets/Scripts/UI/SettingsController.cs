using System;
using UnityEngine;
using UnityEngine.UI;

namespace AmazingBricks
{
    /// <summary>Settings overlay opened from the main menu: Sound, Music, Haptics, How To Play, Close.</summary>
    public class SettingsController : MonoBehaviour
    {
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private UIPanelAnimator panelAnimator;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button scrimButton;
        [SerializeField] private Button howToPlayButton;
        [SerializeField] private ThemedIconToggle soundToggle;
        [SerializeField] private ThemedIconToggle musicToggle;
        [SerializeField] private ThemedIconToggle hapticsToggle;

        public event Action OnCloseClicked;
        public event Action OnHowToPlayClicked;
        public event Action OnSoundToggleClicked;
        public event Action OnMusicToggleClicked;
        public event Action OnHapticsToggleClicked;

        public bool IsVisible => panelRoot != null && panelRoot.activeSelf;

        public void ConfigureReferences(GameObject root, UIPanelAnimator animator, Button close, Button scrim, Button howToPlay,
            ThemedIconToggle sound, ThemedIconToggle music, ThemedIconToggle haptics)
        {
            Unbind();
            panelRoot = root;
            panelAnimator = animator;
            closeButton = close;
            scrimButton = scrim;
            howToPlayButton = howToPlay;
            soundToggle = sound;
            musicToggle = music;
            hapticsToggle = haptics;
            Bind();
        }

        private void Awake() => Bind();
        private void OnDestroy() => Unbind();

        private void Bind()
        {
            Unbind();
            if (closeButton != null) closeButton.onClick.AddListener(HandleClose);
            if (scrimButton != null) scrimButton.onClick.AddListener(HandleClose);
            if (howToPlayButton != null) howToPlayButton.onClick.AddListener(HandleHowToPlay);
            if (soundToggle != null) soundToggle.Clicked += HandleSound;
            if (musicToggle != null) musicToggle.Clicked += HandleMusic;
            if (hapticsToggle != null) hapticsToggle.Clicked += HandleHaptics;
        }

        private void Unbind()
        {
            if (closeButton != null) closeButton.onClick.RemoveListener(HandleClose);
            if (scrimButton != null) scrimButton.onClick.RemoveListener(HandleClose);
            if (howToPlayButton != null) howToPlayButton.onClick.RemoveListener(HandleHowToPlay);
            if (soundToggle != null) soundToggle.Clicked -= HandleSound;
            if (musicToggle != null) musicToggle.Clicked -= HandleMusic;
            if (hapticsToggle != null) hapticsToggle.Clicked -= HandleHaptics;
        }

        public void Show(bool sound, bool music, bool haptics)
        {
            UpdateToggles(sound, music, haptics);
            if (panelRoot != null) panelRoot.SetActive(true);
            if (panelAnimator != null) panelAnimator.PlayEntrance();
        }

        public void Hide()
        {
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        public void SnapAnimationsToRest()
        {
            if (panelAnimator != null) panelAnimator.SnapToVisible();
        }

        public void UpdateToggles(bool sound, bool music, bool haptics)
        {
            if (soundToggle != null) soundToggle.SetIsOn(sound, IsVisible);
            if (musicToggle != null) musicToggle.SetIsOn(music, IsVisible);
            if (hapticsToggle != null) hapticsToggle.SetIsOn(haptics, IsVisible);
        }

        // Test hooks drive the exact same handlers as the buttons.
        public void ClickClose() => HandleClose();
        public void ClickHowToPlay() => HandleHowToPlay();
        public void ClickHaptics() => HandleHaptics();

        private void HandleClose() => OnCloseClicked?.Invoke();
        private void HandleHowToPlay() => OnHowToPlayClicked?.Invoke();
        private void HandleSound() => OnSoundToggleClicked?.Invoke();
        private void HandleMusic() => OnMusicToggleClicked?.Invoke();
        private void HandleHaptics() => OnHapticsToggleClicked?.Invoke();
    }
}
