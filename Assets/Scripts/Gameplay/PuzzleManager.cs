using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeonMindLab
{
    /// <summary>
    /// Owns the live level: builds the neon room + puzzle objects from a
    /// LevelDefinition (no prefabs needed), tracks objectives, timer and
    /// win/lose. Win = laser target energised + plates loaded + circuits
    /// connected, held for 0.6s (so a passing platform cannot fake a win).
    /// </summary>
    public class PuzzleManager : MonoBehaviour
    {
        public static PuzzleManager Instance { get; private set; }

        public event Action<LevelDefinition> LevelStarted;
        public event Action<int, float> LevelCompleted;   // stars, time
        public event Action LevelFailed;                  // Time Attack timeout

        public LevelDefinition CurrentLevel { get; private set; }
        public GameMode Mode { get; private set; } = GameMode.Relax;
        public bool IsPlaying { get; private set; }
        public float ElapsedSeconds { get; private set; }
        public float TimeRemaining => CurrentLevel == null ? 0f
            : Mathf.Max(0f, CurrentLevel.TimeLimitSeconds - ElapsedSeconds);
        public List<PuzzleObject> Objects { get; } = new List<PuzzleObject>();
        public LaserTarget Target { get; private set; }
        /// <summary>Controller for tile modes (Number/Cube/Alphabet/Memory/Projectile).</summary>
        public ModePuzzleController ModeController { get; private set; }

        private Transform _levelRoot;
        private LaserSystem _laser;
        private float _winHoldTimer;
        private bool _finished;
        /// <summary>Set before a resume-start so it does not count as a new attempt.</summary>
        public bool SuppressNextAttempt;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        /// <summary>Starts a campaign level only if sequentially unlocked.</summary>
        public bool StartLevel(int levelIndex, GameMode mode)
        {
            if (levelIndex >= 1 && levelIndex <= LevelGenerator.CampaignLevelCount
                && SaveSystem.Instance != null
                && !SaveSystem.Instance.IsLevelUnlocked(levelIndex))
            {
                Debug.LogWarning("[NeonMindLab] Level " + levelIndex
                    + " is locked. Complete level " + (levelIndex - 1) + " first.");
                return false;
            }
            StartLevel(LevelGenerator.GetLevel(levelIndex), mode);
            return true;
        }

        /// <summary>Starts one level (1..10) of any of the 10 puzzle modes,
        /// only if sequentially unlocked inside that mode.</summary>
        public bool StartModeLevel(PuzzleModeType puzzleMode, int modeLevel, GameMode mode)
        {
            if (SaveSystem.Instance != null
                && !SaveSystem.Instance.IsModeLevelUnlocked(puzzleMode, modeLevel))
            {
                Debug.LogWarning("[NeonMindLab] " + puzzleMode + " level " + modeLevel
                    + " is locked. Complete level " + (modeLevel - 1) + " first.");
                return false;
            }
            StartLevel(LevelGenerator.GetModeLevel(puzzleMode, modeLevel), mode);
            return true;
        }

        public void StartProcedural(int seed, GameMode mode)
        {
            StartLevel(LevelGenerator.GenerateRandom(seed), mode);
        }

        public void StartLevel(LevelDefinition level, GameMode mode)
        {
            // Defence in depth: no caller can jump straight into a locked
            // campaign/mode level. Procedural levels (ModeLevel 0, index
            // beyond the campaign) are endless extras, not locked levels.
            if (SaveSystem.Instance != null && level != null)
            {
                bool locked = level.ModeLevel > 0
                    ? !SaveSystem.Instance.IsModeLevelUnlocked(level.Mode, level.ModeLevel)
                    : level.Index >= 1 && level.Index <= LevelGenerator.CampaignLevelCount
                      && !SaveSystem.Instance.IsLevelUnlocked(level.Index);
                if (locked)
                {
                    Debug.LogWarning("[NeonMindLab] Locked level cannot be started: "
                        + level.Title);
                    return;
                }
            }
            ClearLevel();
            CurrentLevel = level;
            Mode = mode;
            ElapsedSeconds = 0f;
            _winHoldTimer = 0f;
            _finished = false;
            IsPlaying = true;

            _levelRoot = new GameObject("Level_" + level.Index).transform;
            BuildRoom(level);
            if (level.RequireLaser) BuildEmitterAndTarget(level);
            foreach (ObjectPlacement placement in level.Objects) BuildObject(placement);
            WireCircuits();
            if (ModeCatalog.UsesTileController(level.Mode))
            {
                var modeGo = new GameObject("ModePuzzle_" + level.Mode);
                modeGo.transform.SetParent(_levelRoot, false);
                ModeController = modeGo.AddComponent<ModePuzzleController>();
                ModeController.Init(level, _levelRoot, Accent());
            }

            LevelProgress progress = level.ModeLevel > 0 && SaveSystem.Instance != null
                ? SaveSystem.Instance.GetModeLevelProgress(level.Mode, level.ModeLevel)
                : SaveSystem.Instance?.GetProgress(level.Index);
            if (progress != null && !SuppressNextAttempt) { progress.Attempts++; SaveSystem.Instance.Save(); }
            SuppressNextAttempt = false;
            AIAssistant.Instance?.OnLevelStarted(level);
            LevelStarted?.Invoke(level);
        }

        public void RestartLevel()
        {
            if (CurrentLevel == null) return;
            if (CurrentLevel.ModeLevel > 0)
                StartModeLevel(CurrentLevel.Mode, CurrentLevel.ModeLevel, Mode);
            else
                StartLevel(CurrentLevel.Index, Mode);
        }

        public void StopLevel()
        {
            IsPlaying = false;
            ClearLevel();
        }

        /// <summary>
        /// Captures the live level (timer, every puzzle object's position /
        /// yaw / circuit state, tile-mode progress) for mid-level resume.
        /// </summary>
        public InProgressState CaptureInProgress()
        {
            if (CurrentLevel == null || !IsPlaying || _finished) return null;
            var state = new InProgressState
            {
                Has = true,
                LevelIndex = CurrentLevel.Index,
                ModeLevel = CurrentLevel.ModeLevel,
                Mode = CurrentLevel.Mode,
                GameMode = Mode,
                ElapsedSeconds = ElapsedSeconds,
                Seed = CurrentLevel.Seed,
                Title = CurrentLevel.Title
            };
            foreach (PuzzleObject obj in Objects)
            {
                if (obj == null || obj.Placement == null) continue;
                state.Objects.Add(new ObjectState
                {
                    Id = obj.Placement.Id,
                    Position = obj.transform.position,
                    Yaw = obj.transform.eulerAngles.y,
                    Connected = obj is CircuitNode node && node.Connected
                });
            }
            if (ModeController != null) ModeController.CaptureState(state);
            return state;
        }

        /// <summary>Restores a captured snapshot onto the freshly built level.</summary>
        public void RestoreInProgress(InProgressState state)
        {
            if (state == null || !state.Has || CurrentLevel == null) return;
            ElapsedSeconds = Mathf.Max(0f, state.ElapsedSeconds);
            foreach (ObjectState saved in state.Objects)
            {
                foreach (PuzzleObject obj in Objects)
                {
                    if (obj == null || obj.Placement == null || obj.Placement.Id != saved.Id) continue;
                    obj.transform.position = saved.Position;
                    obj.transform.rotation = Quaternion.Euler(0f, saved.Yaw, 0f);
                    if (obj.Body != null && !obj.Body.isKinematic)
                    {
                        obj.Body.velocity = Vector3.zero;
                        obj.Body.angularVelocity = Vector3.zero;
                    }
                    if (obj is CircuitNode node) node.SetConnected(saved.Connected);
                }
            }
            if (ModeController != null) ModeController.RestoreState(state);
        }

        private void Update()
        {
            if (!IsPlaying || _finished || CurrentLevel == null) return;
            if (UIManager.Instance != null && UIManager.Instance.State == GameState.Paused) return;

            ElapsedSeconds += Time.deltaTime;

            if (Mode == GameMode.TimeAttack && ElapsedSeconds >= CurrentLevel.TimeLimitSeconds)
            {
                _finished = true;
                IsPlaying = false;
                SoundManager.Instance?.PlayFail();
                VoiceAssistant.Instance?.SpeakTimeUp();
                LevelFailed?.Invoke();
                return;
            }

            if (ObjectivesMet())
            {
                _winHoldTimer += Time.deltaTime;
                if (_winHoldTimer >= 0.6f) CompleteLevel();
            }
            else _winHoldTimer = 0f;
        }

        public bool ObjectivesMet()
        {
            if (CurrentLevel == null) return false;
            if (ModeController != null) return ModeController.IsSolved;
            if (CurrentLevel.RequireLaser && (Target == null || !Target.IsEnergised)) return false;

            int plates = 0;
            int circuits = 0;
            foreach (PuzzleObject obj in Objects)
            {
                if (obj is WeightPlate plate && plate.IsSatisfied) plates++;
                if (obj is CircuitNode node && node.Connected) circuits++;
            }
            return plates >= CurrentLevel.RequiredCratesOnPlates
                && circuits >= CurrentLevel.RequiredCircuits;
        }

        /// <summary>Human-readable objective checklist for the HUD.</summary>
        public string ObjectiveSummary()
        {
            if (CurrentLevel == null) return "";
            if (ModeController != null) return ModeController.ObjectiveText;
            var lines = new List<string>();
            if (CurrentLevel.RequireLaser)
                lines.Add((Target != null && Target.IsEnergised ? "[x] " : "[ ] ") + "Energise the target");
            if (CurrentLevel.RequiredCratesOnPlates > 0)
            {
                int done = 0;
                foreach (PuzzleObject o in Objects) if (o is WeightPlate p && p.IsSatisfied) done++;
                lines.Add((done >= CurrentLevel.RequiredCratesOnPlates ? "[x] " : "[ ] ")
                    + "Load pressure plate (" + done + "/" + CurrentLevel.RequiredCratesOnPlates + ")");
            }
            if (CurrentLevel.RequiredCircuits > 0)
            {
                int done = 0;
                foreach (PuzzleObject o in Objects) if (o is CircuitNode n && n.Connected) done++;
                lines.Add((done >= CurrentLevel.RequiredCircuits ? "[x] " : "[ ] ")
                    + "Connect circuits (" + done + "/" + CurrentLevel.RequiredCircuits + ")");
            }
            return string.Join("\n", lines);
        }

        private void CompleteLevel()
        {
            _finished = true;
            IsPlaying = false;
            int stars = ElapsedSeconds <= CurrentLevel.ThreeStarSeconds ? 3
                      : ElapsedSeconds <= CurrentLevel.TwoStarSeconds ? 2 : 1;
            // Adaptive difficulty: struggling players keep stars a little easier.
            if (AIAssistant.Instance != null && AIAssistant.Instance.AssistLevel >= 3 && stars < 3)
                stars = Mathf.Min(3, stars + 1);

            SaveSystem.Instance?.RecordCompletion(CurrentLevel, stars, ElapsedSeconds);
            AIAssistant.Instance?.OnLevelCompleted(ElapsedSeconds, CurrentLevel.TimeLimitSeconds);
            SoundManager.Instance?.PlaySuccess();
            VoiceAssistant.Instance?.SpeakWin(); // "Hurray, you did it!"
            LevelCompleted?.Invoke(stars, ElapsedSeconds);
        }

        // ---- construction ------------------------------------------------
        private void ClearLevel()
        {
            Objects.Clear();
            Target = null;
            ModeController = null;
            PhysicsManager.Instance?.ClearLevel();
            if (_levelRoot != null) Destroy(_levelRoot.gameObject);
            _levelRoot = null;
        }

        private Color Accent()
        {
            // Each puzzle mode has its own pure vibrant theme colour; the
            // equipped skin only tints the menu backdrop (no level loaded).
            if (CurrentLevel != null) return ModeCatalog.Accent(CurrentLevel.Mode);
            string skinId = SaveSystem.Instance != null ? SaveSystem.Instance.Data.SelectedSkinId : "skin_cyan";
            return SkinCatalog.Find(skinId).Accent;
        }

        private Color Secondary() => CurrentLevel != null
            ? ModeCatalog.Secondary(CurrentLevel.Mode) : BrainPalette.Yellow;

        private GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale,
            Color color, float emission = 0f, bool collider = true, bool glass = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().material = NeonMaterials.Get(color, emission, glass);
            if (!collider) Destroy(go.GetComponent<Collider>());
            return go;
        }

        private void BuildRoom(LevelDefinition level)
        {
            float w = level.RoomWidth, d = level.RoomDepth;
            Color accent = Accent();

            Box("Floor", _levelRoot, new Vector3(0f, -0.25f, 0f), new Vector3(w, 0.5f, d), NeonMaterials.LabFloor);
            // Rainbow floor grid: every line a different pure colour.
            int gi = 0;
            for (float x = -w / 2f; x <= w / 2f; x += 2f)
                Box("GridX", _levelRoot, new Vector3(x, 0.01f, 0f), new Vector3(0.06f, 0.02f, d),
                    BrainPalette.Cycle(gi++), 0.8f, collider: false);
            for (float z = -d / 2f; z <= d / 2f; z += 2f)
                Box("GridZ", _levelRoot, new Vector3(0f, 0.01f, z), new Vector3(w, 0.02f, 0.06f),
                    BrainPalette.Cycle(gi++), 0.8f, collider: false);
            // Colourful corner blocks framing the room.
            Vector3[] corners = { new Vector3(-w/2f, 0.5f, d/2f), new Vector3(w/2f, 0.5f, d/2f),
                                  new Vector3(-w/2f, 0.5f, -d/2f), new Vector3(w/2f, 0.5f, -d/2f) };
            for (int i = 0; i < corners.Length; i++)
                Box("CornerBlock", _levelRoot, corners[i], Vector3.one, BrainPalette.Cycle(i * 3), 0.7f, collider: false);

            // Light glass walls with soft trim (real-time shadows come from the sun light).
            Box("WallBack", _levelRoot, new Vector3(0f, 1.5f, d / 2f), new Vector3(w, 3f, 0.2f), accent, 0f, glass: true);
            // Front wall is visual only: its collider would block every
            // mouse raycast (drag/click) from the camera outside the room.
            Box("WallFront", _levelRoot, new Vector3(0f, 1.5f, -d / 2f), new Vector3(w, 3f, 0.2f), accent, 0f, collider: false, glass: true);
            Box("WallLeft", _levelRoot, new Vector3(-w / 2f, 1.5f, 0f), new Vector3(0.2f, 3f, d), accent, 0f, glass: true);
            Box("WallRight", _levelRoot, new Vector3(w / 2f, 1.5f, 0f), new Vector3(0.2f, 3f, d), accent, 0f, glass: true);
            Box("TrimBack", _levelRoot, new Vector3(0f, 3f, d / 2f), new Vector3(w, 0.12f, 0.24f), accent, 1.2f, collider: false);
            Box("TrimFront", _levelRoot, new Vector3(0f, 3f, -d / 2f), new Vector3(w, 0.12f, 0.24f), Secondary(), 1.2f, collider: false);
            Box("TrimLeft", _levelRoot, new Vector3(-w / 2f, 3f, 0f), new Vector3(0.24f, 0.12f, d), Secondary(), 1.2f, collider: false);
            Box("TrimRight", _levelRoot, new Vector3(w / 2f, 3f, 0f), new Vector3(0.24f, 0.12f, d), accent, 1.2f, collider: false);
            // Glowing floor border in the mode's two theme colours.
            Box("FloorBorderBack", _levelRoot, new Vector3(0f, 0.04f, d / 2f - 0.15f), new Vector3(w, 0.08f, 0.18f), accent, 1.6f, collider: false);
            Box("FloorBorderFront", _levelRoot, new Vector3(0f, 0.04f, -d / 2f + 0.15f), new Vector3(w, 0.08f, 0.18f), Secondary(), 1.6f, collider: false);
            Box("FloorBorderLeft", _levelRoot, new Vector3(-w / 2f + 0.15f, 0.04f, 0f), new Vector3(0.18f, 0.08f, d), Secondary(), 1.6f, collider: false);
            Box("FloorBorderRight", _levelRoot, new Vector3(w / 2f - 0.15f, 0.04f, 0f), new Vector3(0.18f, 0.08f, d), accent, 1.6f, collider: false);
            // Mode-coloured key light over the play area.
            var lightGo = new GameObject("ModeKeyLight");
            lightGo.transform.SetParent(_levelRoot, false);
            lightGo.transform.localPosition = new Vector3(0f, 6f, -2f);
            var keyLight = lightGo.AddComponent<Light>();
            keyLight.type = LightType.Point;
            keyLight.color = accent;
            keyLight.intensity = 0.9f;
            keyLight.range = 22f;
        }

        private void BuildEmitterAndTarget(LevelDefinition level)
        {
            Color accent = Accent();
            var emitter = new GameObject("LaserEmitter");
            emitter.transform.SetParent(_levelRoot, false);
            emitter.transform.position = level.EmitterPosition;
            Box("EmitterBody", emitter.transform, Vector3.zero, new Vector3(0.5f, 0.5f, 0.5f), NeonMaterials.Crate, 0.4f);
            var lens = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lens.name = "EmitterLens";
            lens.transform.SetParent(emitter.transform, false);
            lens.transform.localPosition = level.EmitterDirection * 0.35f;
            lens.transform.localScale = Vector3.one * 0.28f;
            lens.GetComponent<Renderer>().material = NeonMaterials.Get(accent, 3f);
            Destroy(lens.GetComponent<Collider>()); // beam must leave the lens

            var laserGo = new GameObject("Laser");
            laserGo.transform.SetParent(_levelRoot, false);
            _laser = laserGo.AddComponent<LaserSystem>();
            _laser.SetBeam(level.EmitterPosition + level.EmitterDirection * 0.55f,
                           level.EmitterDirection, accent);

            var targetGo = new GameObject("LaserTarget");
            targetGo.transform.SetParent(_levelRoot, false);
            targetGo.transform.position = level.TargetPosition;
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "TargetOrb";
            orb.transform.SetParent(targetGo.transform, false);
            orb.transform.localScale = Vector3.one * 0.7f;
            orb.GetComponent<Renderer>().material = NeonMaterials.Get(NeonMaterials.Danger, 1f);
            Box("TargetStand", targetGo.transform, new Vector3(0f, -0.85f, 0f),
                new Vector3(0.18f, 1.1f, 0.18f), NeonMaterials.Crate);
            Target = targetGo.AddComponent<LaserTarget>();
        }

        private void BuildObject(ObjectPlacement p)
        {
            Color accent = Accent();
            var go = new GameObject(p.Id);
            go.transform.SetParent(_levelRoot, false);
            go.transform.position = p.Position;
            go.transform.rotation = Quaternion.Euler(0f, p.Yaw, 0f);
            PuzzleObject obj = null;

            switch (p.Kind)
            {
                case PuzzleObjectKind.Mirror:
                {
                    Box("MirrorBase", go.transform, new Vector3(0f, 0.25f, 0f),
                        new Vector3(0.7f, 0.5f, 0.7f), NeonMaterials.Crate, 0.3f);
                    GameObject face = Box("MirrorFace", go.transform, new Vector3(0f, 1.2f, 0f),
                        new Vector3(1.4f, 1.4f, 0.08f), NeonMaterials.MirrorFace, 0.6f);
                    Box("MirrorFrame", go.transform, new Vector3(0f, 1.95f, 0f),
                        new Vector3(1.5f, 0.1f, 0.12f), accent, 1.6f, collider: false);
                    Box("MirrorFrameBottom", go.transform, new Vector3(0f, 0.45f, 0f),
                        new Vector3(1.5f, 0.1f, 0.12f), Secondary(), 1.6f, collider: false);
                    Box("MirrorFrameL", go.transform, new Vector3(-0.72f, 1.2f, 0f),
                        new Vector3(0.1f, 1.5f, 0.12f), accent, 1.6f, collider: false);
                    Box("MirrorFrameR", go.transform, new Vector3(0.72f, 1.2f, 0f),
                        new Vector3(0.1f, 1.5f, 0.12f), Secondary(), 1.6f, collider: false);
                    var mirror = go.AddComponent<Mirror>();
                    mirror.Face = face.transform;
                    obj = mirror;
                    break;
                }
                case PuzzleObjectKind.Crate:
                {
                    Box("CrateBody", go.transform, Vector3.zero, Vector3.one * 0.9f,
                        BrainPalette.Cycle(Mathf.Abs(p.Id.GetHashCode())), 0.55f); // each crate a pure colour
                    Box("CrateTrim", go.transform, Vector3.zero, new Vector3(0.94f, 0.16f, 0.94f), accent, 1.4f, collider: false);
                    Box("CrateTrimTop", go.transform, new Vector3(0f, 0.42f, 0f), new Vector3(0.94f, 0.1f, 0.94f), Secondary(), 1.4f, collider: false);
                    Box("CrateTrimBottom", go.transform, new Vector3(0f, -0.42f, 0f), new Vector3(0.94f, 0.1f, 0.94f), Color.white, 1.0f, collider: false);
                    var body = go.AddComponent<Rigidbody>();
                    body.mass = p.Mass;
                    obj = go.AddComponent<DraggableCrate>();
                    break;
                }
                case PuzzleObjectKind.Blocker:
                {
                    Box("BlockerBody", go.transform, Vector3.zero, new Vector3(1.1f, 1.5f, 1.1f),
                        NeonMaterials.Danger, 0.7f);
                    var body = go.AddComponent<Rigidbody>();
                    body.mass = p.Mass;
                    body.constraints = RigidbodyConstraints.FreezeRotation;
                    obj = go.AddComponent<Blocker>();
                    PhysicsManager.Instance?.Track(body);
                    break;
                }
                case PuzzleObjectKind.WeightPlate:
                {
                    var plate = Box("Plate", go.transform, new Vector3(0f, 0.08f, 0f),
                        new Vector3(1.6f, 0.16f, 1.6f), BrainPalette.Yellow, 0.7f);
                    plate.GetComponent<Collider>().isTrigger = true;
                    var wp = go.AddComponent<WeightPlate>();
                    wp.RequiredMass = p.Mass;
                    obj = wp;
                    break;
                }
                case PuzzleObjectKind.CircuitNode:
                {
                    Box("NodeBase", go.transform, new Vector3(0f, 0.3f, 0f),
                        new Vector3(0.6f, 0.6f, 0.6f), NeonMaterials.Crate, 0.3f);
                    var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    orb.name = "NodeOrb";
                    orb.transform.SetParent(go.transform, false);
                    orb.transform.localPosition = new Vector3(0f, 0.85f, 0f);
                    orb.transform.localScale = Vector3.one * 0.45f;
                    orb.GetComponent<Renderer>().material = NeonMaterials.Get(accent, 1.2f);
                    obj = go.AddComponent<CircuitNode>();
                    break;
                }
                case PuzzleObjectKind.GravityZone:
                {
                    var volume = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    volume.name = "GravityVolume";
                    volume.transform.SetParent(go.transform, false);
                    volume.transform.localPosition = new Vector3(0f, 1.5f, 0f);
                    volume.transform.localScale = new Vector3(p.GravityRadius * 2f, 1.5f, p.GravityRadius * 2f);
                    volume.GetComponent<Renderer>().material =
                        NeonMaterials.Get(p.GravityStrength < 0f ? accent : NeonMaterials.Danger, 0.8f, glass: true);
                    Destroy(volume.GetComponent<Collider>());
                    // Rising/falling particles sell the gravity direction.
                    var particles = volume.AddComponent<ParticleSystem>();
                    ParticleSystem.MainModule main = particles.main;
                    main.startLifetime = 1.6f;
                    main.startSpeed = p.GravityStrength < 0f ? 1.4f : -1.4f;
                    main.startSize = 0.07f;
                    main.startColor = accent;
                    ParticleSystem.ShapeModule shape = particles.shape;
                    shape.shapeType = ParticleSystemShapeType.Cylinder;
                    shape.radius = p.GravityRadius * 0.8f;
                    obj = go.AddComponent<GravityZone>();
                    break;
                }
                case PuzzleObjectKind.MovingPlatform:
                {
                    Box("PlatformDeck", go.transform, Vector3.zero, new Vector3(2.2f, 0.25f, 2.2f),
                        NeonMaterials.Crate, 0.4f);
                    Box("PlatformTrim", go.transform, new Vector3(0f, 0.16f, 0f),
                        new Vector3(2.3f, 0.06f, 2.3f), accent, 1.8f, collider: false);
                    go.AddComponent<Rigidbody>();
                    obj = go.AddComponent<MovingPlatform>();
                    break;
                }
            }

            if (obj != null)
            {
                obj.Init(p);
                Objects.Add(obj);
            }
        }

        private void WireCircuits()
        {
            CircuitNode previous = null;
            foreach (PuzzleObject obj in Objects)
            {
                if (obj is CircuitNode node)
                {
                    if (previous != null) previous.Next = node;
                    previous = node;
                }
            }
        }
    }
}
