using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeonMindLab
{
    /// <summary>How a level is timed. Relax never fails on time.</summary>
    public enum GameMode { Relax, TimeAttack }

    /// <summary>High level screens / states of the game.</summary>
    public enum GameState { Profile, MainMenu, ModeSelect, ModeLevelSelect, LevelSelect, Playing, Paused, LevelComplete, Settings, Leaderboard }

    /// <summary>The 10 puzzle game modes inside BRAIN BLOCKS.</summary>
    public enum PuzzleModeType
    {
        LaserMirrors,   // 1  existing campaign: mirrors + laser reflection
        Number,         // 2  math / number sequences
        Cube,           // 3  3D cube colour-pattern matching
        Alphabet,       // 4  letter / word building
        Gravity,        // 5  gravity-zone physics
        Circuit,        // 6  circuit-node connecting
        WeightBalance,  // 7  mass / balance physics
        PlatformTiming, // 8  moving-platform timing
        Memory,         // 9  memory pattern recall
        Projectile      // 10 trajectory aiming + firing
    }

    public enum PuzzleObjectKind { Mirror, Crate, CircuitNode, WeightPlate, GravityZone, MovingPlatform, Blocker }

    /// <summary>
    /// One placed puzzle object inside a level definition.
    /// SolutionPosition/SolutionYaw describe the known-good state; the AI hint
    /// system compares the live transform against it (levels are generated
    /// "solution first, then scrambled", so a solution always exists).
    /// </summary>
    [Serializable]
    public class ObjectPlacement
    {
        public string Id;
        public PuzzleObjectKind Kind;
        public Vector3 Position;
        public float Yaw;                 // starting (scrambled) yaw in degrees
        public Vector3 SolutionPosition;  // where it belongs
        public float SolutionYaw;         // yaw that solves its part of the puzzle
        public float Mass = 1f;           // crates / weight plates
        public bool Movable = true;
        public bool Rotatable = true;
        public Vector3 MoveAxis = Vector3.right; // moving platforms
        public float MoveDistance = 3f;
        public float MoveSpeed = 1f;
        public float GravityStrength = -18f;     // gravity zones (negative = pull down harder)
        public float GravityRadius = 3.5f;
    }

    /// <summary>Complete, self-contained definition of one level.</summary>
    [Serializable]
    public class LevelDefinition
    {
        public int Index;                       // 1..50 campaign, 51+ procedural, 1000+ mode levels
        public PuzzleModeType Mode = PuzzleModeType.LaserMirrors;
        public int ModeLevel;                   // 1..10 inside a mode, 0 = campaign/procedural
        public string Title;
        public string Brief;                    // shown to the player
        public string Hint;                     // AI assistant base hint
        public int Seed;
        public float RoomWidth = 16f;
        public float RoomDepth = 12f;
        public Vector3 EmitterPosition = new Vector3(-7f, 1.2f, 0f);
        public Vector3 EmitterDirection = Vector3.right;
        public Vector3 TargetPosition = new Vector3(7f, 1.2f, 0f);
        public bool RequireLaser = true;
        public int RequiredCratesOnPlates;      // weight/balance objective
        public int RequiredCircuits;            // circuit nodes to connect
        public float TimeLimitSeconds = 180f;   // Time Attack only
        public float ThreeStarSeconds = 60f;
        public float TwoStarSeconds = 120f;
        public int CoinReward = 50;
        public List<ObjectPlacement> Objects = new List<ObjectPlacement>();
    }

    [Serializable]
    public class LevelProgress
    {
        public int LevelIndex;
        public bool Unlocked;
        public int Stars;
        public float BestTimeSeconds = -1f;
        public int Attempts;
        public int Completions;
    }

    /// <summary>Stars/unlocks for one puzzle mode (10 levels each).</summary>
    [Serializable]
    public class ModeProgress
    {
        public string ModeId;
        public List<LevelProgress> Levels = new List<LevelProgress>();
        public List<ModeProgress> Modes = new List<ModeProgress>(); // modes 2..10 (laser = campaign)
    }

    [Serializable]
    public class LeaderboardEntry
    {
        public string PlayerName = "Player";
        public int TotalStars;
        public int FrameTier; // profile frame tier at that run (0 Bronze..4 Legendary)
        public int Coins;
        public string DateIso;
    }

    /// <summary>Snapshot of one live puzzle object (in-progress resume).</summary>
    [Serializable]
    public class ObjectState
    {
        public string Id;
        public Vector3 Position;
        public float Yaw;
        public bool Connected; // circuit nodes
    }

    /// <summary>
    /// Mid-level progress, auto-saved while playing so an incomplete level
    /// resumes where the player left it (objects, timer, tile-mode state)
    /// instead of restarting from the beginning. Cleared on complete/fail
    /// and on an explicit Restart.
    /// </summary>
    [Serializable]
    public class InProgressState
    {
        public bool Has;
        public int LevelIndex;
        public int ModeLevel;                 // 0 = campaign/procedural
        public PuzzleModeType Mode;
        public GameMode GameMode;
        public float ElapsedSeconds;
        public int Seed;                      // procedural level seed
        public string Title = "";
        public List<ObjectState> Objects = new List<ObjectState>();
        // Tile-mode state (only the fields for the active mode are used).
        public int Round;                     // number/memory rounds done
        public int Mistakes;
        public int CorrectAnswer;             // number puzzle
        public string BoardText = "";         // number sequence / board line
        public string RuleText = "";          // number sequence rule
        public List<int> Ints = new List<int>();   // choices / cube colours / memory sequence
        public List<int> Ints2 = new List<int>();  // used alphabet tiles
        public string Text = "";              // alphabet tile letters in order
        public float Angle = 45f;             // projectile
        public float Power = 13f;
        public int Shots;
    }

    /// <summary>Everything persisted to disk as JSON (SaveSystem).</summary>
    [Serializable]
    public class SaveData
    {
        public int Version = 9; // v2 per-mode, v3 music/SFX, v4 voice, v5 display/4K, v6 tunes, v7 resume, v8 player profile, v9 profile frames
        public string PlayerName = "";   // first-launch profile (required)
        public int PlayerAge;             // validated 4..120
        public bool ProfileConfirmed;     // homepage locked until true
        public int HighestFrameTier;      // best animated profile frame unlocked (0 Bronze..4 Legendary)
        public int Coins;
        public string SelectedSkinId = "skin_cyan";
        public List<string> UnlockedSkinIds = new List<string> { "skin_cyan" };
        public List<string> UnlockedRooms = new List<string> { "room_lab_01" };
        public List<LevelProgress> Levels = new List<LevelProgress>();
        public List<ModeProgress> Modes = new List<ModeProgress>(); // modes 2..10 (laser = campaign)
        public List<LeaderboardEntry> Leaderboard = new List<LeaderboardEntry>();
        public bool MusicEnabled = true;  // background music on/off (Settings toggle)
        public float MusicVolume = 0.6f;  // 0..1 (Settings slider)
        public bool SfxEnabled = true;    // sound effects on/off (Settings toggle)
        public float SfxVolume = 0.8f;    // 0..1 (Settings slider)
        public bool VoiceEnabled = true;  // female voice assistant on/off (Settings toggle)
        public bool TunesEnabled = true;  // button/gameplay click tunes on/off (Settings toggle)
        public float MouseSensitivity = 1f;
        public bool BloomEnabled = true;
        public int ResolutionWidth = 1920;   // up to 3840x2160 (4K) in Settings
        public int ResolutionHeight = 1080;
        public int QualityLevel = 3;         // 0 Low, 1 Medium, 2 High, 3 Ultra/4K
        public bool Fullscreen = true;
        public int AdaptiveDifficultyLevel = 5; // 1 (easiest assist) .. 10 (hardest)
        public int TotalHintsUsed;
        public InProgressState InProgress = new InProgressState(); // mid-level resume
    }

    /// <summary>Pure vibrant palette (no dull/pastel colours) used across UI,
    /// materials and every puzzle mode. Each mode owns a distinct colour.</summary>
    public static class BrainPalette
    {
        public static readonly Color Red    = new Color(1f, 0.10f, 0.12f);
        public static readonly Color Blue   = new Color(0f, 0.35f, 1f);
        public static readonly Color Green  = new Color(0f, 0.82f, 0.22f);
        public static readonly Color Yellow = new Color(1f, 0.85f, 0f);
        public static readonly Color Orange = new Color(1f, 0.45f, 0f);
        public static readonly Color Purple = new Color(0.55f, 0f, 1f);
        public static readonly Color Pink   = new Color(1f, 0.12f, 0.62f);
        public static readonly Color Teal   = new Color(0f, 0.88f, 0.80f);
        public static readonly Color Cyan   = new Color(0f, 0.80f, 1f);
        public static readonly Color Lime   = new Color(0.55f, 1f, 0f);
        public static readonly Color DeepIndigo = new Color(0.07f, 0.05f, 0.28f);
        public static readonly Color[] All =
            { Red, Blue, Green, Yellow, Orange, Purple, Pink, Teal, Cyan, Lime };
        public static Color Cycle(int i) => All[((i % All.Length) + All.Length) % All.Length];
    }

    /// <summary>A purchasable skin: just a pure vibrant accent colour + price.</summary>
    [Serializable]
    public class SkinDefinition
    {
        public string Id;
        public string DisplayName;
        public Color Accent;
        public int PriceCoins;
    }

    public static class SkinCatalog
    {
        public static readonly SkinDefinition[] All =
        {
            new SkinDefinition { Id = "skin_cyan",    DisplayName = "Pure Teal",     Accent = BrainPalette.Teal,   PriceCoins = 0 },
            new SkinDefinition { Id = "skin_magenta", DisplayName = "Pure Pink",     Accent = BrainPalette.Pink,   PriceCoins = 150 },
            new SkinDefinition { Id = "skin_lime",    DisplayName = "Pure Green",    Accent = BrainPalette.Green,  PriceCoins = 300 },
            new SkinDefinition { Id = "skin_amber",   DisplayName = "Pure Orange",   Accent = BrainPalette.Orange, PriceCoins = 500 },
            new SkinDefinition { Id = "skin_violet",  DisplayName = "Pure Purple",   Accent = BrainPalette.Purple, PriceCoins = 800 },
            new SkinDefinition { Id = "skin_white",   DisplayName = "Pure Blue",     Accent = BrainPalette.Blue,   PriceCoins = 1200 },
        };

        public static SkinDefinition Find(string id)
        {
            foreach (SkinDefinition s in All) if (s.Id == id) return s;
            return All[0];
        }
    }


    /// <summary>Catalogue of the 10 puzzle modes: names, briefs, accents.</summary>
    public static class ModeCatalog
    {
        public const int LevelsPerMode = 10;
        public static readonly PuzzleModeType[] All =
        {
            PuzzleModeType.LaserMirrors, PuzzleModeType.Number, PuzzleModeType.Cube,
            PuzzleModeType.Alphabet, PuzzleModeType.Gravity, PuzzleModeType.Circuit,
            PuzzleModeType.WeightBalance, PuzzleModeType.PlatformTiming,
            PuzzleModeType.Memory, PuzzleModeType.Projectile
        };

        public static string Id(PuzzleModeType mode) => mode.ToString();

        public static string DisplayName(PuzzleModeType mode)
        {
            switch (mode)
            {
                case PuzzleModeType.LaserMirrors: return "1. Laser Mirrors";
                case PuzzleModeType.Number: return "2. Number Puzzle";
                case PuzzleModeType.Cube: return "3. Cube Puzzle";
                case PuzzleModeType.Alphabet: return "4. Alphabet Puzzle";
                case PuzzleModeType.Gravity: return "5. Gravity Zones";
                case PuzzleModeType.Circuit: return "6. Circuit Connect";
                case PuzzleModeType.WeightBalance: return "7. Weight Balance";
                case PuzzleModeType.PlatformTiming: return "8. Platform Timing";
                case PuzzleModeType.Memory: return "9. Memory Pattern";
                case PuzzleModeType.Projectile: return "10. Projectile Lab";
                default: return mode.ToString();
            }
        }

        public static string Description(PuzzleModeType mode)
        {
            switch (mode)
            {
                case PuzzleModeType.LaserMirrors: return "50-level campaign: reflect the laser into the target.";
                case PuzzleModeType.Number: return "Sequences and maths: pick the missing number.";
                case PuzzleModeType.Cube: return "Click cubes to cycle colours and match the pattern.";
                case PuzzleModeType.Alphabet: return "Click scrambled letters in order to build the word.";
                case PuzzleModeType.Gravity: return "Use gravity zones to move crates onto plates.";
                case PuzzleModeType.Circuit: return "Connect every circuit node to power the lab.";
                case PuzzleModeType.WeightBalance: return "Balance mass: plates need exact total weight.";
                case PuzzleModeType.PlatformTiming: return "Time the moving platform to deliver the crate.";
                case PuzzleModeType.Memory: return "Watch the flashing pads, then repeat the pattern.";
                case PuzzleModeType.Projectile: return "Aim angle + power, predict the arc, hit the target.";
                default: return "";
            }
        }

        /// <summary>Distinct pure vibrant theme colour for each mode.</summary>
        public static Color Accent(PuzzleModeType mode)
        {
            switch (mode)
            {
                case PuzzleModeType.LaserMirrors: return BrainPalette.Red;
                case PuzzleModeType.Number: return BrainPalette.Blue;
                case PuzzleModeType.Cube: return BrainPalette.Orange;
                case PuzzleModeType.Alphabet: return BrainPalette.Green;
                case PuzzleModeType.Gravity: return BrainPalette.Purple;
                case PuzzleModeType.Circuit: return BrainPalette.Yellow;
                case PuzzleModeType.WeightBalance: return BrainPalette.Pink;
                case PuzzleModeType.PlatformTiming: return BrainPalette.Teal;
                case PuzzleModeType.Memory: return BrainPalette.Cyan;
                case PuzzleModeType.Projectile: return BrainPalette.Lime;
                default: return BrainPalette.Teal;
            }
        }

        /// <summary>Second pure colour paired with Accent (tiles, trims, boards).</summary>
        public static Color Secondary(PuzzleModeType mode)
        {
            switch (mode)
            {
                case PuzzleModeType.LaserMirrors: return BrainPalette.Yellow;
                case PuzzleModeType.Number: return BrainPalette.Cyan;
                case PuzzleModeType.Cube: return BrainPalette.Purple;
                case PuzzleModeType.Alphabet: return BrainPalette.Yellow;
                case PuzzleModeType.Gravity: return BrainPalette.Pink;
                case PuzzleModeType.Circuit: return BrainPalette.Orange;
                case PuzzleModeType.WeightBalance: return BrainPalette.Purple;
                case PuzzleModeType.PlatformTiming: return BrainPalette.Blue;
                case PuzzleModeType.Memory: return BrainPalette.Purple;
                case PuzzleModeType.Projectile: return BrainPalette.Orange;
                default: return BrainPalette.Yellow;
            }
        }

        /// <summary>Multi-colour tile colour: rotates the pure palette,
        /// starting at the mode's own accent so every mode looks distinct
        /// while its tiles/blocks are many bright colours, never one dull tone.</summary>
        public static Color TileColor(PuzzleModeType mode, int index)
        {
            int start = 0;
            for (int i = 0; i < BrainPalette.All.Length; i++)
                if (BrainPalette.All[i] == Accent(mode)) { start = i; break; }
            return BrainPalette.Cycle(start + index);
        }

        /// <summary>Modes played on clickable 3D tiles/pads (ModePuzzleController).</summary>
        public static bool UsesTileController(PuzzleModeType mode) =>
            mode == PuzzleModeType.Number || mode == PuzzleModeType.Cube
            || mode == PuzzleModeType.Alphabet || mode == PuzzleModeType.Memory
            || mode == PuzzleModeType.Projectile;
    }

    /// <summary>Shared material factory (pure vibrant colours, glossy finish) (URP Lit/Unlit with safe fallbacks).</summary>
    public static class NeonMaterials
    {
        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        public static Material Get(Color color, float emission = 0f, bool glass = false)
        {
            string key = color + "|" + emission + "|" + glass;
            Material cached;
            if (Cache.TryGetValue(key, out cached) && cached != null) return cached;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", glass ? 0.05f : 0.05f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", glass ? 0.95f : 0.88f) // glossy toy-block finish;
            if (emission > 0f && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * Mathf.Min(emission, 1.25f)); // vivid glow so pure colours pop
            }
            if (glass)
            {
                // Transparent glass: URP surface type 1 = Transparent.
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                Color c = color; c.a = 0.30f; // tinted coloured glass
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            }
            Cache[key] = mat;
            return mat;
        }

        public static readonly Color LabFloor = new Color(0.10f, 0.08f, 0.38f);   // deep indigo floor: pure colours pop on it
        public static readonly Color LabWall = new Color(0.16f, 0.12f, 0.48f);    // rich indigo walls
        public static readonly Color MirrorFace = new Color(0.65f, 0.95f, 1f);    // bright cyan mirror
        public static readonly Color Crate = BrainPalette.Orange;                // pure orange crates/blocks
        public static readonly Color Danger = BrainPalette.Red;
        public static readonly Color Success = BrainPalette.Green;
    }
}
