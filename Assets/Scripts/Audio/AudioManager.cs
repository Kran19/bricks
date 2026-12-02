using System;
using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Sound effects and music. Three pre-allocated sources (SFX, pitched jump, music); one-shots never allocate.
    /// Preferences persist through <see cref="SaveManager"/>.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        [Header("Audio Sources")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioSource jumpSource;
        [SerializeField] private AudioSource musicSource;

        [Header("Audio Clips")]
        [SerializeField] private AudioClip jumpClip;
        [SerializeField] private AudioClip scoreClip;
        [SerializeField] private AudioClip collisionClip;
        [SerializeField] private AudioClip buttonClip;
        [SerializeField] private AudioClip backgroundMusicClip;
        [SerializeField] private AudioClip newRecordClip;
        [SerializeField] private AudioClip gameOverClip;
        [SerializeField] private AudioClip levelUpClip;

        [Header("Volumes")]
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.85f;
        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.32f;
        [Range(0f, 0.2f)] [SerializeField] private float jumpPitchVariation = 0.06f;

        private SaveManager _saveManager;
        private uint _rngState = 2463534242u;

        public bool SoundEnabled { get; private set; } = true;
        public bool MusicEnabled { get; private set; } = true;
        /// <summary>Count of one-shots actually played (diagnostics/tests).</summary>
        public int PlayedSfxCount { get; private set; }
        public string LastPlayedClip { get; private set; }

        public event Action<bool, bool> OnAudioPreferencesChanged;

        public void Initialize(SaveManager saveManager, GameConfig config = null)
        {
            _saveManager = saveManager;
            if (config != null)
            {
                sfxVolume = config.sfxVolume;
                musicVolume = config.musicVolume;
                jumpPitchVariation = config.jumpPitchVariation;
            }

            EnsureAudioSources();

            if (_saveManager != null)
            {
                _saveManager.EnsureLoaded();
                SoundEnabled = _saveManager.SoundEnabled;
                MusicEnabled = _saveManager.MusicEnabled;
            }

            ApplyAudioStates();
            OnAudioPreferencesChanged?.Invoke(SoundEnabled, MusicEnabled);
        }

        public void ConfigureClips(AudioClip jump, AudioClip score, AudioClip collision, AudioClip button, AudioClip music)
        {
            jumpClip = jump;
            scoreClip = score;
            collisionClip = collision;
            buttonClip = button;
            backgroundMusicClip = music;
            EnsureAudioSources();
            ApplyAudioStates();
        }

        public void ConfigureExtraClips(AudioClip newRecord, AudioClip gameOver, AudioClip levelUp)
        {
            newRecordClip = newRecord;
            gameOverClip = gameOver;
            levelUpClip = levelUp;
        }

        private void EnsureAudioSources()
        {
            if (sfxSource == null) sfxSource = CreateSource(false);
            if (jumpSource == null) jumpSource = CreateSource(false);
            if (musicSource == null) musicSource = CreateSource(true);

            sfxSource.volume = sfxVolume;
            jumpSource.volume = sfxVolume;
            musicSource.volume = musicVolume;
            if (backgroundMusicClip != null && musicSource.clip != backgroundMusicClip)
            {
                musicSource.clip = backgroundMusicClip;
            }
        }

        private AudioSource CreateSource(bool loop)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            return s;
        }

        public void SetSoundEnabled(bool enabled)
        {
            SoundEnabled = enabled;
            _saveManager?.SetSoundEnabled(enabled);
            ApplyAudioStates();
            OnAudioPreferencesChanged?.Invoke(SoundEnabled, MusicEnabled);
        }

        public void ToggleSound()
        {
            SetSoundEnabled(!SoundEnabled);
            if (SoundEnabled) PlayButtonClick();
        }

        public void SetMusicEnabled(bool enabled)
        {
            MusicEnabled = enabled;
            _saveManager?.SetMusicEnabled(enabled);
            ApplyAudioStates();
            OnAudioPreferencesChanged?.Invoke(SoundEnabled, MusicEnabled);
        }

        public void ToggleMusic()
        {
            SetMusicEnabled(!MusicEnabled);
            if (SoundEnabled) PlayButtonClick();
        }

        public void PlayJump()
        {
            if (!SoundEnabled || jumpClip == null) return;
            EnsureAudioSources();
            jumpSource.pitch = 1f + (NextFloat01() * 2f - 1f) * jumpPitchVariation;
            jumpSource.PlayOneShot(jumpClip, sfxVolume * 0.9f);
            Count(jumpClip);
        }

        public void PlayScore() => PlaySfx(scoreClip, 1.0f);
        public void PlayCollision() => PlaySfx(collisionClip, 1.0f);
        public void PlayButtonClick() => PlaySfx(buttonClip, 0.7f);
        public void PlayNewRecord() => PlaySfx(newRecordClip != null ? newRecordClip : scoreClip, 1.0f);
        public void PlayGameOver() => PlaySfx(gameOverClip, 0.9f);
        public void PlayLevelUp() => PlaySfx(levelUpClip != null ? levelUpClip : scoreClip, 0.85f);

        /// <summary>Ducks music while paused / on game over; restores on resume.</summary>
        public void SetMusicDucked(bool ducked)
        {
            if (musicSource != null) musicSource.volume = ducked ? musicVolume * 0.35f : musicVolume;
        }

        private void PlaySfx(AudioClip clip, float scale)
        {
            if (!SoundEnabled || clip == null) return;
            EnsureAudioSources();
            sfxSource.PlayOneShot(clip, sfxVolume * scale);
            Count(clip);
        }

        private void Count(AudioClip clip)
        {
            PlayedSfxCount++;
            LastPlayedClip = clip.name;
        }

        private float NextFloat01()
        {
            // xorshift32: allocation-free, deterministic jitter.
            _rngState ^= _rngState << 13;
            _rngState ^= _rngState >> 17;
            _rngState ^= _rngState << 5;
            return (_rngState & 0xFFFFFF) / 16777216f;
        }

        private void ApplyAudioStates()
        {
            if (sfxSource != null) sfxSource.mute = !SoundEnabled;
            if (jumpSource != null) jumpSource.mute = !SoundEnabled;

            if (musicSource != null)
            {
                musicSource.mute = !MusicEnabled;
                musicSource.volume = musicVolume;

                if (MusicEnabled && backgroundMusicClip != null)
                {
                    if (musicSource.clip != backgroundMusicClip) musicSource.clip = backgroundMusicClip;
                    if (!musicSource.isPlaying) musicSource.Play();
                }
                else if (!MusicEnabled && musicSource.isPlaying)
                {
                    musicSource.Pause();
                }
            }
        }
    }
}
