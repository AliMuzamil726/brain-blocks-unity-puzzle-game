using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NeonMindLab
{
    /// <summary>
    /// JSON save system. Writes atomically (temp file + replace) to
    /// Application.persistentDataPath/neon_mind_lab_save.json so a crash
    /// mid-write cannot corrupt progress. Auto-saves on level complete,
    /// purchases and settings changes via <see cref="Save"/>.
    /// </summary>
    public class SaveSystem : MonoBehaviour
    {
        public static SaveSystem Instance { get; private set; }
        public SaveData Data { get; private set; }

        private string SavePath => Path.Combine(Application.persistentDataPath, "neon_mind_lab_save.json");

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Load();
        }

        public void Load()
        {
            try
            {
                if (File.Exists(SavePath))
                {
                    string json = File.ReadAllText(SavePath);
                    Data = JsonUtility.FromJson<SaveData>(json);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveSystem] Load failed, starting fresh: " + e.Message);
            }
            if (Data == null) Data = new SaveData();
            // Migrate older saves: v<3 had no music/SFX toggles, default them ON
            // (JsonUtility leaves missing bool fields false, which would mute the game).
            if (Data.Version < 3)
            {
                Data.MusicEnabled = true;
                Data.SfxEnabled = true;
            }
            if (Data.Version < 4) Data.VoiceEnabled = true; // v4 voice toggle, default ON
            if (Data.Version < 5) // v5 display: default Full HD + Ultra quality
            {
                Data.ResolutionWidth = 1920; Data.ResolutionHeight = 1080;
                Data.QualityLevel = 3; Data.Fullscreen = true;
            }
            if (Data.Version < 6) Data.TunesEnabled = true; // v6 click tunes, default ON
            if (Data.InProgress == null) Data.InProgress = new InProgressState(); // v7 resume
            Data.Version = 9; // v8 profile fields; v9 profile frames (tier raised below)
            Data.MusicVolume = Mathf.Clamp01(Data.MusicVolume);
            Data.SfxVolume = Mathf.Clamp01(Data.SfxVolume);
            EnsureLevelEntries();
            // v9: existing players keep the frame their stars already earn.
            Data.HighestFrameTier = Mathf.Max(Data.HighestFrameTier,
                (int)ProfileFrames.TierForStars(TotalStars));
        }

        public void Save()
        {
            try
            {
                string json = JsonUtility.ToJson(Data, true);
                string tmp = SavePath + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(SavePath)) File.Replace(tmp, SavePath, null);
                else File.Move(tmp, SavePath);
            }
            catch (Exception e)
            {
                Debug.LogError("[SaveSystem] Save failed: " + e.Message);
            }
        }

        public void ResetAll()
        {
            Data = new SaveData();
            EnsureLevelEntries();
            Save();
        }

        /// <summary>True once the first-launch profile (name + age) is confirmed.</summary>
        public bool HasProfile => Data != null && Data.ProfileConfirmed
            && !string.IsNullOrWhiteSpace(Data.PlayerName)
            && Data.PlayerAge >= 4 && Data.PlayerAge <= 120;

        /// <summary>Validates and saves the player profile. Returns an error
        /// message, or null on success. Name: 2-24 chars (letters, spaces,
        /// '.', '-' or apostrophe). Age: whole number 4-120.</summary>
        public string SetProfile(string name, string ageText)
        {
            string clean = (name ?? "").Trim();
            while (clean.Contains("  ")) clean = clean.Replace("  ", " ");
            if (clean.Length < 2 || clean.Length > 24)
                return "Please enter your name (2-24 characters).";
            foreach (char ch in clean)
                if (!char.IsLetter(ch) && ch != ' ' && ch != '.' && ch != '-' && ch != '\'')
                    return "Name can use letters, spaces, . - and ' only.";
            int age;
            if (!int.TryParse((ageText ?? "").Trim(), out age) || age < 4 || age > 120)
                return "Please enter a valid age (4-120).";
            Data.PlayerName = clean;
            Data.PlayerAge = age;
            Data.ProfileConfirmed = true;
            // Keep existing leaderboard rows under the player's real name.
            foreach (LeaderboardEntry e in Data.Leaderboard) e.PlayerName = clean;
            Save();
            return null;
        }

        private void EnsureLevelEntries()
        {
            for (int i = 1; i <= LevelGenerator.CampaignLevelCount; i++)
            {
                if (GetProgress(i) == null)
                    Data.Levels.Add(new LevelProgress { LevelIndex = i, Unlocked = i == 1 });
            }
            EnsureModeEntries();
            NormalizeSequentialUnlocks();
        }

        /// <summary>
        /// Sequential progression, enforced on every load/reset: only level 1
        /// starts unlocked (campaign and each puzzle mode). Level N+1 is
        /// unlocked only when every level up to N has been completed, so a
        /// locked level can never be selected directly and an inconsistent
        /// or hand-edited save is repaired back to the sequential chain.
        /// </summary>
        public void NormalizeSequentialUnlocks()
        {
            bool chainOpen = true; // level 1 is always unlocked
            for (int i = 1; i <= LevelGenerator.CampaignLevelCount; i++)
            {
                LevelProgress lp = GetProgress(i);
                if (lp == null) continue;
                lp.Unlocked = chainOpen;
                if (!IsCompleted(lp)) chainOpen = false;
            }
            foreach (PuzzleModeType mode in ModeCatalog.All)
            {
                if (mode == PuzzleModeType.LaserMirrors) continue; // campaign above
                chainOpen = true;
                for (int i = 1; i <= ModeCatalog.LevelsPerMode; i++)
                {
                    LevelProgress lp = GetModeLevelProgress(mode, i);
                    if (lp == null) continue;
                    lp.Unlocked = chainOpen;
                    if (!IsCompleted(lp)) chainOpen = false;
                }
            }
        }

        private static bool IsCompleted(LevelProgress lp)
            => lp != null && (lp.Completions > 0 || lp.Stars > 0);

        /// <summary>True if campaign level may be started (1, or previous completed).</summary>
        public bool IsLevelUnlocked(int levelIndex)
        {
            if (levelIndex < 1 || levelIndex > LevelGenerator.CampaignLevelCount) return false;
            if (levelIndex == 1) return true;
            LevelProgress prev = GetProgress(levelIndex - 1);
            LevelProgress self = GetProgress(levelIndex);
            return IsCompleted(prev) && self != null && self.Unlocked;
        }

        /// <summary>True if a puzzle-mode level may be started sequentially.</summary>
        public bool IsModeLevelUnlocked(PuzzleModeType mode, int modeLevel)
        {
            if (mode == PuzzleModeType.LaserMirrors) return IsLevelUnlocked(modeLevel);
            if (modeLevel < 1 || modeLevel > ModeCatalog.LevelsPerMode) return false;
            if (modeLevel == 1) return true;
            LevelProgress prev = GetModeLevelProgress(mode, modeLevel - 1);
            LevelProgress self = GetModeLevelProgress(mode, modeLevel);
            return IsCompleted(prev) && self != null && self.Unlocked;
        }

        /// <summary>Creates per-mode progress (modes 2..10; laser uses campaign).</summary>
        private void EnsureModeEntries()
        {
            if (Data.Modes == null) Data.Modes = new List<ModeProgress>();
            foreach (PuzzleModeType mode in ModeCatalog.All)
            {
                if (mode == PuzzleModeType.LaserMirrors) continue;
                ModeProgress mp = GetModeProgress(mode);
                if (mp == null)
                {
                    mp = new ModeProgress { ModeId = ModeCatalog.Id(mode) };
                    Data.Modes.Add(mp);
                }
                if (mp.Levels == null) mp.Levels = new List<LevelProgress>();
                for (int i = 1; i <= ModeCatalog.LevelsPerMode; i++)
                {
                    bool exists = false;
                    foreach (LevelProgress lp in mp.Levels) if (lp.LevelIndex == i) exists = true;
                    if (!exists)
                        mp.Levels.Add(new LevelProgress { LevelIndex = i, Unlocked = i == 1 });
                }
            }
        }

        public ModeProgress GetModeProgress(PuzzleModeType mode)
        {
            if (Data.Modes == null) return null;
            foreach (ModeProgress mp in Data.Modes)
                if (mp.ModeId == ModeCatalog.Id(mode)) return mp;
            return null;
        }

        public LevelProgress GetModeLevelProgress(PuzzleModeType mode, int modeLevel)
        {
            if (mode == PuzzleModeType.LaserMirrors) return GetProgress(modeLevel);
            ModeProgress mp = GetModeProgress(mode);
            if (mp == null) return null;
            foreach (LevelProgress lp in mp.Levels)
                if (lp.LevelIndex == modeLevel) return lp;
            return null;
        }

        /// <summary>Stars earned inside one mode (laser = campaign stars).</summary>
        public int ModeStars(PuzzleModeType mode)
        {
            int stars = 0;
            if (mode == PuzzleModeType.LaserMirrors)
            {
                foreach (LevelProgress lp in Data.Levels) stars += lp.Stars;
                return stars;
            }
            ModeProgress mp = GetModeProgress(mode);
            if (mp != null) foreach (LevelProgress lp in mp.Levels) stars += lp.Stars;
            return stars;
        }

        /// <summary>Maximum stars: 50 campaign x3 + 9 modes x10 levels x3.</summary>
        public int MaxStars => LevelGenerator.CampaignLevelCount * 3
                             + (ModeCatalog.All.Length - 1) * ModeCatalog.LevelsPerMode * 3;

        public LevelProgress GetProgress(int levelIndex)
        {
            foreach (LevelProgress p in Data.Levels)
                if (p.LevelIndex == levelIndex) return p;
            return null;
        }

        /// <summary>Animated profile frame tier earned by total stars.</summary>
        public ProfileFrameTier CurrentFrameTier => ProfileFrames.TierForStars(TotalStars);

        /// <summary>Levels completed across campaign + all modes.</summary>
        public int CompletedLevels
        {
            get
            {
                int n = 0;
                foreach (LevelProgress lp in Data.Levels) if (IsCompleted(lp)) n++;
                foreach (PuzzleModeType mode in ModeCatalog.All)
                {
                    if (mode == PuzzleModeType.LaserMirrors) continue;
                    ModeProgress mp = GetModeProgress(mode);
                    if (mp != null) foreach (LevelProgress lp in mp.Levels)
                        if (IsCompleted(lp)) n++;
                }
                return n;
            }
        }

        /// <summary>Call after stars change: returns the newly unlocked frame
        /// tier, or null if no upgrade. Persists HighestFrameTier.</summary>
        public ProfileFrameTier? CheckFrameUnlock()
        {
            ProfileFrameTier tier = CurrentFrameTier;
            if ((int)tier <= Data.HighestFrameTier) return null;
            Data.HighestFrameTier = (int)tier;
            Save();
            return tier;
        }

        public int TotalStars
        {
            get
            {
                int s = 0;
                foreach (PuzzleModeType mode in ModeCatalog.All) s += ModeStars(mode);
                return s;
            }
        }

        /// <summary>Records a completion, awards stars/coins, unlocks next level + rooms.</summary>
        public void RecordCompletion(int levelIndex, int stars, float timeSeconds, int coinReward)
        {
            // Procedural levels (index > campaign) award coins but have no
            // sequential unlock chain and must not create level entries.
            if (levelIndex > LevelGenerator.CampaignLevelCount)
            {
                Data.Coins += coinReward;
                Save();
                return;
            }
            if (!IsLevelUnlocked(levelIndex)) return; // locked: cannot complete/skip ahead
            LevelProgress p = GetProgress(levelIndex);
            if (p == null) return; // EnsureLevelEntries creates all campaign entries
            p.Completions++;
            bool firstClear = p.Stars == 0;
            p.Stars = Mathf.Max(p.Stars, stars);
            if (p.BestTimeSeconds < 0f || timeSeconds < p.BestTimeSeconds) p.BestTimeSeconds = timeSeconds;

            // Full reward first clear, half on replay so grinding still pays a little.
            Data.Coins += firstClear ? coinReward : coinReward / 2;

            // Completing N unlocks exactly N+1 (chain re-checked in full).
            NormalizeSequentialUnlocks();

            // New lab rooms every 10 levels.
            string room = "room_lab_" + (levelIndex / 10 + 1).ToString("00");
            if (!Data.UnlockedRooms.Contains(room)) Data.UnlockedRooms.Add(room);

            Data.Leaderboard.Add(new LeaderboardEntry
            {
                PlayerName = HasProfile ? Data.PlayerName : "Player",
                TotalStars = TotalStars,
                FrameTier = (int)CurrentFrameTier,
                Coins = Data.Coins,
                DateIso = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
            });
            Data.Leaderboard.Sort((a, b) => b.TotalStars.CompareTo(a.TotalStars));
            if (Data.Leaderboard.Count > 20) Data.Leaderboard.RemoveRange(20, Data.Leaderboard.Count - 20);
            Save();
        }

        /// <summary>Records a completion for any level, routing mode levels
        /// to their per-mode progress so stars save per mode.</summary>
        public void RecordCompletion(LevelDefinition level, int stars, float timeSeconds)
        {
            if (level.Mode == PuzzleModeType.LaserMirrors || level.ModeLevel <= 0)
            {
                RecordCompletion(level.Index, stars, timeSeconds, level.CoinReward);
                return;
            }
            if (!IsModeLevelUnlocked(level.Mode, level.ModeLevel)) return;
            LevelProgress p = GetModeLevelProgress(level.Mode, level.ModeLevel);
            if (p == null) return;
            p.Completions++;
            bool firstClear = p.Stars == 0;
            p.Stars = Mathf.Max(p.Stars, stars);
            if (p.BestTimeSeconds < 0f || timeSeconds < p.BestTimeSeconds) p.BestTimeSeconds = timeSeconds;
            Data.Coins += firstClear ? level.CoinReward : level.CoinReward / 2;
            // Completing mode level N unlocks exactly N+1 in that mode.
            NormalizeSequentialUnlocks();
            Data.Leaderboard.Add(new LeaderboardEntry
            {
                PlayerName = HasProfile ? Data.PlayerName : "Player",
                TotalStars = TotalStars,
                FrameTier = (int)CurrentFrameTier,
                Coins = Data.Coins,
                DateIso = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
            });
            Data.Leaderboard.Sort((a, b) => b.TotalStars.CompareTo(a.TotalStars));
            if (Data.Leaderboard.Count > 20) Data.Leaderboard.RemoveRange(20, Data.Leaderboard.Count - 20);
            Save();
        }

        /// <summary>Stores mid-level progress (auto-save / resume).</summary>
        public void SaveInProgress(InProgressState state)
        {
            Data.InProgress = state ?? new InProgressState();
            Save();
        }

        /// <summary>Clears mid-level progress (complete / fail / restart).</summary>
        public void ClearInProgress()
        {
            if (Data.InProgress == null || !Data.InProgress.Has) return;
            Data.InProgress = new InProgressState();
            Save();
        }

        public bool TryBuySkin(SkinDefinition skin)
        {
            if (Data.UnlockedSkinIds.Contains(skin.Id)) { Data.SelectedSkinId = skin.Id; Save(); return true; }
            if (Data.Coins < skin.PriceCoins) return false;
            Data.Coins -= skin.PriceCoins;
            Data.UnlockedSkinIds.Add(skin.Id);
            Data.SelectedSkinId = skin.Id;
            Save();
            return true;
        }
    }
}
