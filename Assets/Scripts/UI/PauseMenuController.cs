using System;
using UnityEngine;
using UnityEngine.UI;

namespace AmazingBricks
{
    /// <summary>Pause overlay: translucent scrim over the frozen gameplay with Resume / Restart / Home and audio toggles.</summary>
    public class PauseMenuController : MonoBehaviour
    {
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private UIPanelAnimator panelAnimator;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button homeButton;
        [SerializeField] private ThemedIconToggle soundToggle;
        [SerializeField] private ThemedIconToggle musicToggle;

        public event Action OnResumeClicked;
        public event Action OnRestartClicked;
        public event Action OnHomeClicked;
        public event Action OnSoundToggleClicked;
        public event Action OnMusicToggleClicked;

        public bool IsVisible => panelRoot != null && panelRoot.activeSelf;

        public void ConfigureReferences(
            GameObject root,
            UIPanelAnimator animator,
            Button resume,
            Button restart,
            Button home,
            ThemedIconToggle sound,
            ThemedIconToggle music)
        {
            Unbind();
            panelRoot = root;
            panelAnimator = animator;
            resumeButton = resume;
            restartButton = restart;
            homeButton = home;
            soundToggle = sound;
            musicToggle = music;
            Bind();
        }

        private void Awake() => Bind();
        private void OnDestroy() => Unbind();

        private void Bind()
        {
            Unbind();
            if (resumeButton != null) resumeButton.onClick.AddListener(HandleResume);
            if (restartButton != null) restartButton.onClick.AddListener(HandleRestart);
            if (homeButton != null) homeButton.onClick.AddListener(HandleHome);
            if (soundToggle != null) soundToggle.Clicked += HandleSound;
            if (musicToggle != null) musicToggle.Clicked += HandleMusic;
        }

        private void Unbind()
        {
            if (resumeButton != null) resumeButton.onClick.RemoveListener(HandleResume);
            if (restartButton != null) restartButton.onClick.RemoveListener(HandleRestart);
            if (homeButton != null) homeButton.onClick.RemoveListener(HandleHome);
            if (soundToggle != null) soundToggle.Clicked -= HandleSound;
            if (musicToggle != null) musicToggle.Clicked -= HandleMusic;
        }

        public void Show(bool soundEnabled, bool musicEnabled)
        {
            UpdateAudioToggles(soundEnabled, musicEnabled);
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

        public void UpdateAudioToggles(bool soundEnabled, bool musicEnabled)
        {
            if (soundToggle != null) soundToggle.SetIsOn(soundEnabled, IsVisible);
            if (musicToggle != null) musicToggle.SetIsOn(musicEnabled, IsVisible);
        }

        private void HandleResume() => OnResumeClicked?.Invoke();
        private void HandleRestart() => OnRestartClicked?.Invoke();
        private void HandleHome() => OnHomeClicked?.Invoke();
        private void HandleSound() => OnSoundToggleClicked?.Invoke();
        private void HandleMusic() => OnMusicToggleClicked?.Invoke();
    }
}
