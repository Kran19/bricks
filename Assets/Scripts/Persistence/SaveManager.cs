using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace AmazingBricks
{
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 3;

        /// <summary>Schema version. Files written before versioning deserialize as 0 and are migrated.</summary>
        public int version = CurrentVersion;
        public int bestScore;
        public bool soundEnabled = true;
        public bool musicEnabled = true;
        public bool hapticsEnabled = true;
        /// <summary>The illustrated HOW TO PLAY screen has been seen.</summary>
        public bool howToPlaySeen;
        /// <summary>The player has completed the interactive tutorial (scored the required points once).</summary>
        public bool tutorialCompleted;
        public int gamesPlayed;
        /// <summary>Cumulative obstacles passed across all runs.</summary>
        public int totalObstaclesPassed;
        /// <summary>Highest score difficulty band reached (cast of <see cref="DifficultyTier"/>).</summary>
        public int bestTierReached;
        /// <summary>Integrity checksum of the fields above (detects truncated/corrupted/hand-edited files).</summary>
        public string checksum;

        public string ComputeChecksum()
        {
            string canonical = version >= 3
                ? $"{version}|{bestScore}|{soundEnabled}|{musicEnabled}|{hapticsEnabled}|{howToPlaySeen}|{tutorialCompleted}|{gamesPlayed}|{totalObstaclesPassed}|{bestTierReached}|AB"
                : $"{version}|{bestScore}|{soundEnabled}|{musicEnabled}|{hapticsEnabled}|{howToPlaySeen}|{tutorialCompleted}|{gamesPlayed}|AB";
            uint hash = 2166136261;
            byte[] bytes = Encoding.UTF8.GetBytes(canonical);
            for (int i = 0; i < bytes.Length; i++)
            {
                hash ^= bytes[i];
                hash *= 16777619;
            }

            return hash.ToString("x8");
        }
    }

    /// <summary>
    /// Versioned local persistence. JSON file in <c>Application.persistentDataPath</c> written atomically
    /// (temp file + rotate with backup), with a checksum, automatic recovery from the backup, migration of
    /// older schema versions, and a PlayerPrefs mirror as last-resort fallback.
    /// </summary>
    public class SaveManager : MonoBehaviour
    {
        private const string PrefBestScore = "AmazingBricks_BestScore";
        private const string PrefSoundEnabled = "AmazingBricks_SoundEnabled";
        private const string PrefMusicEnabled = "AmazingBricks_MusicEnabled";
        private const string PrefHapticsEnabled = "AmazingBricks_HapticsEnabled";
        private const string PrefTutorialCompleted = "AmazingBricks_TutorialCompleted";
        private const string PrefHowToPlaySeen = "AmazingBricks_HowToPlaySeen";
        private const string DefaultFileName = "amazing_bricks_save.json";

        private SaveData _data = new SaveData();
        private string _customFilePath;
        private bool _usePlayerPrefsBackup = true;
        private bool _isLoaded;

        public int BestScore => _data.bestScore;
        public bool SoundEnabled => _data.soundEnabled;
        public bool MusicEnabled => _data.musicEnabled;
        public bool HapticsEnabled => _data.hapticsEnabled;
        public bool TutorialCompleted => _data.tutorialCompleted;
        public bool HowToPlaySeen => _data.howToPlaySeen;
        public int GamesPlayed => _data.gamesPlayed;
        public int TotalObstaclesPassed => Mathf.Max(0, _data.totalObstaclesPassed);
        public DifficultyTier BestTierReached => (DifficultyTier)Mathf.Clamp(_data.bestTierReached, 0, (int)DifficultyTier.Master);
        public int LoadedVersion { get; private set; }
        /// <summary>Where the last <see cref="Load"/> got its data from (diagnostics/tests).</summary>
        public string LoadSource { get; private set; } = "defaults";

        /// <summary>
        /// Automated tests only: redirects every SaveManager to this file and disables the PlayerPrefs mirror,
        /// so tests never read or overwrite real player data.
        /// </summary>
        public static string TestPathOverride;

        private bool UsePlayerPrefs => _usePlayerPrefsBackup && string.IsNullOrEmpty(TestPathOverride);

        public string SaveFilePath =>
            !string.IsNullOrEmpty(_customFilePath)
                ? _customFilePath
                : !string.IsNullOrEmpty(TestPathOverride)
                    ? TestPathOverride
                    : Path.Combine(Application.persistentDataPath, DefaultFileName);

        public string BackupFilePath => SaveFilePath + ".bak";

        public void ConfigureForTesting(string customFilePath, bool usePlayerPrefsBackup = false)
        {
            _customFilePath = customFilePath;
            _usePlayerPrefsBackup = usePlayerPrefsBackup;
            _isLoaded = false;
        }

        public void Load()
        {
            _data = new SaveData();
            LoadSource = "defaults";
            LoadedVersion = SaveData.CurrentVersion;

            if (TryReadFile(SaveFilePath, out SaveData main))
            {
                _data = main;
                LoadSource = "file";
            }
            else if (TryReadFile(BackupFilePath, out SaveData backup))
            {
                _data = backup;
                LoadSource = "backup";
                Debug.LogWarning("[SaveManager] Primary save unreadable; restored from backup.");
            }
            else if (UsePlayerPrefs && PlayerPrefs.HasKey(PrefBestScore))
            {
                _data.bestScore = Mathf.Max(0, PlayerPrefs.GetInt(PrefBestScore, 0));
                _data.soundEnabled = PlayerPrefs.GetInt(PrefSoundEnabled, 1) != 0;
                _data.musicEnabled = PlayerPrefs.GetInt(PrefMusicEnabled, 1) != 0;
                _data.hapticsEnabled = PlayerPrefs.GetInt(PrefHapticsEnabled, 1) != 0;
                _data.tutorialCompleted = PlayerPrefs.GetInt(PrefTutorialCompleted, 0) != 0;
                _data.howToPlaySeen = PlayerPrefs.GetInt(PrefHowToPlaySeen, _data.tutorialCompleted ? 1 : 0) != 0;
                LoadSource = "playerprefs";
            }

            _data.bestScore = Mathf.Max(0, _data.bestScore);
            _data.gamesPlayed = Mathf.Max(0, _data.gamesPlayed);
            _isLoaded = true;

            if (LoadedVersion < SaveData.CurrentVersion && LoadSource != "defaults")
            {
                Save(); // persist the migrated schema
            }
        }

        public void EnsureLoaded()
        {
            if (!_isLoaded) Load();
        }

        public void SetBestScore(int newBestScore)
        {
            EnsureLoaded();
            int clamped = Mathf.Max(0, newBestScore);
            if (clamped > _data.bestScore)
            {
                _data.bestScore = clamped;
                Save();
            }
        }

        public void RecordRunStats(int obstaclesPassedThisRun, DifficultyTier tierReached)
        {
            EnsureLoaded();
            bool changed = false;
            if (obstaclesPassedThisRun > 0)
            {
                _data.totalObstaclesPassed += obstaclesPassedThisRun;
                changed = true;
            }

            int tierInt = (int)tierReached;
            if (tierInt > _data.bestTierReached)
            {
                _data.bestTierReached = tierInt;
                changed = true;
            }

            if (changed) Save();
        }

        // EnsureLoaded must run before taking a ref to a field of _data (Load replaces the instance).
        public void SetSoundEnabled(bool enabled) { EnsureLoaded(); SetFlag(ref _data.soundEnabled, enabled); }
        public void SetMusicEnabled(bool enabled) { EnsureLoaded(); SetFlag(ref _data.musicEnabled, enabled); }
        public void SetHapticsEnabled(bool enabled) { EnsureLoaded(); SetFlag(ref _data.hapticsEnabled, enabled); }
        public void SetTutorialCompleted(bool completed) { EnsureLoaded(); SetFlag(ref _data.tutorialCompleted, completed); }
        public void SetHowToPlaySeen(bool seen) { EnsureLoaded(); SetFlag(ref _data.howToPlaySeen, seen); }

        public void IncrementGamesPlayed()
        {
            EnsureLoaded();
            _data.gamesPlayed++;
            Save();
        }

        private void SetFlag(ref bool field, bool value)
        {
            if (field == value) return;
            field = value;
            Save();
        }

        public void ResetAllData()
        {
            _data = new SaveData();
            _isLoaded = true;
            Save();
        }

        public void Save()
        {
            _data.version = SaveData.CurrentVersion;
            _data.checksum = _data.ComputeChecksum();

            try
            {
                string path = SaveFilePath;
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                string json = JsonUtility.ToJson(_data, true);
                string tempPath = path + ".tmp";
                File.WriteAllText(tempPath, json);

                // Rotate: current -> .bak, temp -> current. A crash at any point leaves a readable file.
                if (File.Exists(path))
                {
                    string backup = BackupFilePath;
                    if (File.Exists(backup)) File.Delete(backup);
                    File.Move(path, backup);
                }

                File.Move(tempPath, path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Could not write JSON save file: {ex.Message}");
            }

            if (UsePlayerPrefs)
            {
                PlayerPrefs.SetInt(PrefBestScore, _data.bestScore);
                PlayerPrefs.SetInt(PrefSoundEnabled, _data.soundEnabled ? 1 : 0);
                PlayerPrefs.SetInt(PrefMusicEnabled, _data.musicEnabled ? 1 : 0);
                PlayerPrefs.SetInt(PrefHapticsEnabled, _data.hapticsEnabled ? 1 : 0);
                PlayerPrefs.SetInt(PrefTutorialCompleted, _data.tutorialCompleted ? 1 : 0);
                PlayerPrefs.SetInt(PrefHowToPlaySeen, _data.howToPlaySeen ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        private bool TryReadFile(string path, out SaveData loaded)
        {
            loaded = null;
            try
            {
                if (!File.Exists(path)) return false;
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return false;

                SaveData data = JsonUtility.FromJson<SaveData>(json);
                if (data == null) return false;

                bool hasVersionField = json.Contains("\"version\"");
                int version = hasVersionField ? data.version : 0;

                if (version >= 2)
                {
                    if (string.IsNullOrEmpty(data.checksum) || data.checksum != data.ComputeChecksum())
                    {
                        Debug.LogWarning($"[SaveManager] Checksum mismatch in {Path.GetFileName(path)}; ignoring file.");
                        return false;
                    }

                    if (version < 3)
                    {
                        data.totalObstaclesPassed = Mathf.Max(0, data.totalObstaclesPassed);
                        data.bestTierReached = Mathf.Max(0, data.bestTierReached);
                    }
                }
                else
                {
                    // v0/v1 (pre-versioning): no checksum; migrate new fields from what we know.
                    data.hapticsEnabled = true;
                    data.howToPlaySeen = data.tutorialCompleted;
                    data.totalObstaclesPassed = 0;
                    data.bestTierReached = 0;
                }

                if (version > SaveData.CurrentVersion)
                {
                    Debug.LogWarning($"[SaveManager] Save version {version} is newer than supported {SaveData.CurrentVersion}; reading known fields.");
                }

                LoadedVersion = version;
                loaded = data;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Failed reading {Path.GetFileName(path)}: {ex.Message}");
                return false;
            }
        }
    }
}
