using System;
using UnityEngine;

namespace NeonMindLab
{
    /// <summary>
    /// AI hint system + adaptive difficulty.
    ///
    /// Hints: tracks player activity (drags, rotations, clicks) and puzzle
    /// progress. If the player makes no progress for HintDelaySeconds
    /// (30s by default, less when struggling), it analyses every object
    /// against its known solution and gives a step-by-step hint about the
    /// single most-wrong object, highlighting it in the world.
    ///
    /// Adaptive difficulty: a frustration index from completion time vs par,
    /// failures and hints used moves AdaptiveDifficultyLevel (1..10).
    /// Higher assist = earlier hints, stronger rotation snapping, easier stars.
    /// </summary>
    public class AIAssistant : MonoBehaviour
    {
        public static AIAssistant Instance { get; private set; }

        public event Action<string> HintGiven;

        public float BaseHintDelaySeconds = 30f;
        public int HintsUsedThisLevel { get; private set; }

        /// <summary>0 = no assist ... 4 = maximum assist (derived from difficulty).</summary>
        public int AssistLevel
        {
            get
            {
                int diff = SaveSystem.Instance != null ? SaveSystem.Instance.Data.AdaptiveDifficultyLevel : 5;
                return Mathf.Clamp(6 - diff, 0, 4); // difficulty 2 -> assist 4, difficulty 6+ -> 0
            }
        }

        public float RotationSnapDegrees => AssistLevel >= 3 ? 15f : AssistLevel >= 1 ? 5f : 0f;

        private LevelDefinition _level;
        private float _lastProgressTime;
        private float _lastHintTime = -100f;
        private float _bestError = float.MaxValue;
        private int _hintStep;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public void OnLevelStarted(LevelDefinition level)
        {
            _level = level;
            HintsUsedThisLevel = 0;
            _hintStep = 0;
            _bestError = TotalSolutionError();
            _lastProgressTime = Time.time;
            _lastHintTime = -100f;
        }

        /// <summary>Call on any meaningful player interaction.</summary>
        public void NotifyPlayerAction()
        {
            float error = TotalSolutionError();
            if (error < _bestError - 0.05f)
            {
                _bestError = error;
                _lastProgressTime = Time.time; // real progress resets the stuck timer
            }
        }

        private void Update()
        {
            if (_level == null || PuzzleManager.Instance == null || !PuzzleManager.Instance.IsPlaying) return;
            float delay = BaseHintDelaySeconds - AssistLevel * 4f; // 30s down to 14s
            if (Time.time - _lastProgressTime >= delay && Time.time - _lastHintTime >= delay)
                GiveHint(auto: true);
        }

        /// <summary>Manual hint (H key / Hint button) or automatic stuck hint.</summary>
        public string GiveHint(bool auto = false)
        {
            if (_level == null) return "";
            _lastHintTime = Time.time;
            _lastProgressTime = Time.time;
            HintsUsedThisLevel++;
            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.Data.TotalHintsUsed++;
                SaveSystem.Instance.Save();
            }

            string text = BuildHintText();
            SoundManager.Instance?.PlayHint();
            VoiceAssistant.Instance?.SpeakTip(SpokenTip(text)); // female voice guidance
            HintGiven?.Invoke(text);
            return text;
        }

        private string BuildHintText()
        {
            _hintStep++;

            // Step 1: general principle for this level.
            if (_hintStep == 1) return "AI: " + _level.Hint;

            // Tile modes (Number/Cube/Alphabet/Memory/Projectile) know their
            // own next step; physics modes fall through to object analysis.
            if (PuzzleManager.Instance.ModeController != null)
                return PuzzleManager.Instance.ModeController.HintText();

            // Step 2+: point at the most-wrong object, increasingly specific.
            PuzzleObject worst = null;
            float worstError = 0.15f;
            foreach (PuzzleObject obj in PuzzleManager.Instance.Objects)
            {
                float err = obj.SolutionError();
                if (err > worstError) { worstError = err; worst = obj; }
            }

            // Circuits have no transform error; check them explicitly.
            foreach (PuzzleObject obj in PuzzleManager.Instance.Objects)
            {
                if (obj is CircuitNode node && !node.Connected)
                {
                    HighlightOnly(node);
                    return "AI: A circuit node is still dark. Click it to connect the circuit.";
                }
            }
            foreach (PuzzleObject obj in PuzzleManager.Instance.Objects)
            {
                if (obj is WeightPlate plate && !plate.IsSatisfied)
                    return "AI: The pressure plate needs " + plate.RequiredMass.ToString("0.0")
                         + " kg. It currently carries " + plate.CurrentMass.ToString("0.0")
                         + " kg. Drag crates onto it - mass adds up.";
            }

            if (worst == null)
                return "AI: Everything looks aligned. Check the target - the beam may be blocked by a platform or blocker.";

            HighlightOnly(worst);
            ObjectPlacement p = worst.Placement;
            if (_hintStep == 2)
                return "AI: Focus on the highlighted " + FriendlyName(p.Kind) + ". It is the furthest from its solution.";
            if (p.Kind == PuzzleObjectKind.Mirror)
            {
                float delta = Mathf.DeltaAngle(worst.transform.eulerAngles.y, p.SolutionYaw);
                string dir = delta > 0f ? "counter-clockwise (Q)" : "clockwise (E)";
                return "AI: Rotate the highlighted mirror " + Mathf.Abs(delta).ToString("0")
                     + " degrees " + dir + ". Solution angle is " + p.SolutionYaw.ToString("0") + " degrees.";
            }
            if (p.Kind == PuzzleObjectKind.Blocker)
                return "AI: Drag the highlighted blocker out of the beam path, toward the back wall.";
            return "AI: Move the highlighted " + FriendlyName(p.Kind) + " to its glowing solution spot.";
        }

        /// <summary>Short spoken version of a hint, mode-aware:
        /// "Rotate the mirror", "Move it to this side", next letter, etc.</summary>
        private string SpokenTip(string hintText)
        {
            if (_level != null)
            {
                switch (_level.Mode)
                {
                    case PuzzleModeType.Number:
                        return "Look at the pattern. What number comes next?";
                    case PuzzleModeType.Cube:
                        return "Click a cube to change its colour. Match the target pattern.";
                    case PuzzleModeType.Alphabet:
                        return "Click the letters in order to spell the word.";
                    case PuzzleModeType.Memory:
                        return "Press M to watch the pattern again, then repeat it.";
                    case PuzzleModeType.Projectile:
                        return "Adjust the angle and power. Watch the dotted line, then fire.";
                    case PuzzleModeType.Circuit:
                        return "Click each dark node to connect the circuit.";
                    case PuzzleModeType.WeightBalance:
                        return "Drag crates onto the plate until the weight matches.";
                    case PuzzleModeType.Gravity:
                        return "Move the crate into the gravity zone. Let it float to the plate.";
                    case PuzzleModeType.PlatformTiming:
                        return "Wait for the platform, then move the crate onto it.";
                }
            }
            string t = hintText.Replace("AI: ", "");
            if (t.Contains("Rotate the highlighted mirror"))
                return "Rotate the mirror, " + (t.Contains("counter-clockwise") ? "counter-clockwise, with Q." : "clockwise, with E.");
            if (t.Contains("blocker")) return "Move the blocker to this side, out of the beam.";
            if (t.Contains("glowing solution spot")) return "Move it to this side, to the glowing spot.";
            if (t.Contains("circuit node")) return "Click the dark circuit node to connect it.";
            if (t.Contains("pressure plate")) return "Drag crates onto the plate. The mass adds up.";
            if (t.Contains("Focus on the highlighted")) return "Focus on the highlighted object. Move it to this side.";
            return t.Length > 140 ? t.Substring(0, 140) : t;
        }

        private void HighlightOnly(PuzzleObject target)
        {
            Color accent = SkinCatalog.Find(
                SaveSystem.Instance != null ? SaveSystem.Instance.Data.SelectedSkinId : "skin_cyan").Accent;
            foreach (PuzzleObject obj in PuzzleManager.Instance.Objects)
                obj.Highlight(obj == target, accent);
        }

        private static string FriendlyName(PuzzleObjectKind kind)
        {
            switch (kind)
            {
                case PuzzleObjectKind.Mirror: return "mirror";
                case PuzzleObjectKind.Crate: return "crate";
                case PuzzleObjectKind.Blocker: return "blocker";
                case PuzzleObjectKind.CircuitNode: return "circuit node";
                case PuzzleObjectKind.WeightPlate: return "pressure plate";
                case PuzzleObjectKind.GravityZone: return "gravity zone";
                case PuzzleObjectKind.MovingPlatform: return "moving platform";
                default: return "object";
            }
        }

        private float TotalSolutionError()
        {
            if (PuzzleManager.Instance == null) return 0f;
            float total = 0f;
            foreach (PuzzleObject obj in PuzzleManager.Instance.Objects)
                total += obj.SolutionError();
            return total;
        }

        /// <summary>
        /// Adaptive difficulty update after a completion:
        /// fast + no hints -> harder; slow / many hints -> more assist.
        /// </summary>
        public void OnLevelCompleted(float timeSeconds, float parSeconds)
        {
            if (SaveSystem.Instance == null) return;
            int diff = SaveSystem.Instance.Data.AdaptiveDifficultyLevel;
            float ratio = parSeconds > 0f ? timeSeconds / parSeconds : 1f;
            if (ratio < 0.4f && HintsUsedThisLevel == 0) diff++;
            else if (ratio > 0.9f || HintsUsedThisLevel >= 3) diff--;
            SaveSystem.Instance.Data.AdaptiveDifficultyLevel = Mathf.Clamp(diff, 1, 10);
            SaveSystem.Instance.Save();
        }

        public void OnLevelFailed()
        {
            if (SaveSystem.Instance == null) return;
            SaveSystem.Instance.Data.AdaptiveDifficultyLevel =
                Mathf.Clamp(SaveSystem.Instance.Data.AdaptiveDifficultyLevel - 1, 1, 10);
            SaveSystem.Instance.Save();
        }
    }
}
