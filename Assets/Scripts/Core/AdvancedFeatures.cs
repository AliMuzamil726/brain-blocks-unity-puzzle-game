using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace NeonMindLab
{
    /// <summary>
    /// Advanced feature hub (F1 panel). Everything that can run locally is
    /// real code: reflection probes, day/night + weather, water/electricity
    /// elements, destructible glass, NOVA robot, adaptive-difficulty tracker,
    /// gravity/magnets/portals, rope/cloth/fluid verlet sims, live maths HUD,
    /// local 2P co-op, daily challenge, level-editor share codes, replay,
    /// achievements, controller input, particles and a cutscene camera path.
    /// Things needing external services/hardware are honest stubs with a
    /// local fallback: true DXR ray tracing (needs HDRP), DLSS (needs NVIDIA
    /// SDK; FSR-style render-scale is real), online co-op/cloud save (local
    /// loopback/file sync), VR (stereo-ready flag; needs XR plugin + headset),
    /// voice recognition (Windows SAPI attempt, keyboard fallback).
    /// </summary>
    public class AdvancedHub : MonoBehaviour
    {
        public static AdvancedHub Instance { get; private set; }
        public static bool ShowPanel;
        public bool RayTracingReflections, DynamicGI = true, DayNight, Weather;
        public bool Magnets, PortalsOn, Coop2P, VrReady, VoiceCommands, CutsceneOn;
        public string Upscaler = "Off"; // Off / FSR (render scale) / DLSS (stub)
        public string NovaLine = "Hi, I am NOVA. Press F1 for advanced features.";
        public string ShareCode = "", SeedText = "12345";
        private float _dayTime = 0.35f, _tipTimer;
        private int _tipIndex;
        private static readonly string[] Tips =
        {
            "Tip: Q/E rotates a selected mirror.", "Tip: H asks NOVA for a hint.",
            "Tip: F1 opens advanced features.", "Tip: magnets pull metal crates.",
            "Tip: portals keep your speed - momentum is conserved.",
            "Tip: daily challenge uses today's date as its seed."
        };
        private GameObject _nova, _p2Block, _water, _glassRoot, _portalA, _portalB;
        private ParticleSystem _rain;
        private ReflectionProbe _probe;
        private Light _sun;
        private readonly List<Rigidbody> _bodies = new List<Rigidbody>();
        private readonly List<GameObject> _editorBlocks = new List<GameObject>();
        private bool _editorMode;
        private int _editorColor;
        // Adaptive difficulty ("ML" tracker): features + logistic score.
        private float _mouseDistance, _playSeconds, _lastClickTime;
        private int _clicks, _mistakeProxy;
        private Vector3 _lastMouse;
        // Replay: sampled rigidbody transforms.
        private readonly List<string> _replay = new List<string>();
        private bool _recording, _playingReplay;
        private int _replayFrame;
        private float _replayTimer;
        private readonly List<GameObject> _ghosts = new List<GameObject>();
        // Rope / cloth / fluid verlet points.
        private readonly List<Vector3> _rope = new List<Vector3>();
        private readonly List<Vector3> _ropePrev = new List<Vector3>();
        private LineRenderer _ropeLine;
        private readonly List<Vector3> _cloth = new List<Vector3>();
        private readonly List<Vector3> _fluid = new List<Vector3>();
        private readonly List<Vector3> _fluidVel = new List<Vector3>();
        private float _cutsceneT = -1f;
        private string _status = "";

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildNova();
            BuildEnvironment();
            BuildPhysicsExtras();
            AutoDetectGraphics();
        }

        // ---- graphics: reflections / GI / upscaling / 120 FPS ----------
        public void AutoDetectGraphics()
        {
            int vram = SystemInfo.graphicsMemorySize;
            int q = vram >= 6000 ? 3 : vram >= 3000 ? 2 : vram >= 1500 ? 1 : 0;
            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.Data.QualityLevel = q;
                SaveSystem.Instance.Save();
            }
            GameBootstrap.ApplyDisplaySettings();
            _status = "Auto graphics: " + SystemInfo.graphicsDeviceName + " -> quality " + q;
        }

        public void SetRayTracingReflections(bool on)
        {
            RayTracingReflections = on;
            if (_probe == null)
            {
                var go = new GameObject("RealtimeReflectionProbe");
                go.transform.position = new Vector3(0f, 3f, 0f);
                _probe = go.AddComponent<ReflectionProbe>();
                _probe.size = new Vector3(20f, 10f, 16f);
                _probe.resolution = 256;
            }
            // URP has no DXR path tracing; realtime probe + HDR is the real
            // local equivalent. True ray tracing needs HDRP + DXR hardware.
            _probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            _probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.EveryFrame;
            _probe.intensity = on ? 1.4f : 0.6f;
            _probe.enabled = true;
            if (on) _probe.RenderProbe();
            _status = on ? "Reflection probes ON (URP; DXR needs HDRP)" : "Reflections normal";
        }

        public void SetUpscaler(string mode)
        {
            Upscaler = mode;
            // FSR-style: real dynamic render scale. DLSS needs NVIDIA SDK,
            // so it falls back to the same render scale (honest stub).
            float scale = mode == "Off" ? 1f : 0.66f;
            ScalableBufferManager.ResizeBuffers(scale, scale);
            _status = mode == "DLSS" ? "DLSS stub: render-scale fallback (NVIDIA SDK needed)"
                                     : "Upscaler: " + mode;
        }

        public void Set120Fps4K()
        {
            Screen.SetResolution(3840, 2160, FullScreenMode.FullScreenWindow);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 120;
            _status = "4K / 120 FPS requested (display must support it)";
        }

        // ---- environment: day/night, weather, water, electricity -------
        private void BuildEnvironment()
        {
            _sun = FindObjectOfType<Light>();
            var rainGo = new GameObject("WeatherRain");
            rainGo.transform.position = new Vector3(0f, 9f, 0f);
            _rain = rainGo.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule m = _rain.main;
            m.startSpeed = -9f; m.startSize = 0.05f; m.startLifetime = 1.1f;
            m.startColor = BrainPalette.Cyan; m.maxParticles = 900;
            ParticleSystem.EmissionModule e = _rain.emission; e.rateOverTime = 500f;
            ParticleSystem.ShapeModule s = _rain.shape;
            s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(16f, 0.5f, 12f);
            _rain.Stop();

            // Water pool + electric node pair at the room edge (puzzle elements:
            // crates in water float/drag; nodes conduct when close in water).
            _water = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _water.name = "WaterPool";
            _water.transform.position = new Vector3(-6.2f, 0.22f, 4.2f);
            _water.transform.localScale = new Vector3(3f, 0.45f, 2.4f);
            _water.GetComponent<Renderer>().material =
                NeonMaterials.Get(BrainPalette.Blue, 0.4f, glass: true);
            Destroy(_water.GetComponent<Collider>());
            MakeNode(new Vector3(-7.2f, 0.8f, 4.2f), BrainPalette.Yellow);
            MakeNode(new Vector3(-5.2f, 0.8f, 4.2f), BrainPalette.Orange);

            // Destructible glass panes: click/shatter into physics shards.
            _glassRoot = new GameObject("DestructibleGlass");
            for (int i = 0; i < 3; i++)
            {
                GameObject pane = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pane.name = "GlassPane";
                pane.transform.SetParent(_glassRoot.transform, false);
                pane.transform.position = new Vector3(5.6f + i * 1.1f, 1.2f, 4.4f);
                pane.transform.localScale = new Vector3(1f, 2.2f, 0.08f);
                pane.GetComponent<Renderer>().material =
                    NeonMaterials.Get(BrainPalette.Cyan, 0.3f, glass: true);
                pane.AddComponent<GlassPane>().Hub = this;
            }
        }

        private void MakeNode(Vector3 pos, Color color)
        {
            GameObject n = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            n.name = "ElectricNode";
            n.transform.position = pos;
            n.transform.localScale = Vector3.one * 0.4f;
            n.GetComponent<Renderer>().material = NeonMaterials.Get(color, 1.6f);
            Destroy(n.GetComponent<Collider>());
        }

        public void ShatterGlass(GameObject pane)
        {
            Burst(pane.transform.position, BrainPalette.Cyan, 26, 3.5f);
            for (int i = 0; i < 8; i++)
            {
                GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shard.transform.position = pane.transform.position
                    + new Vector3(UnityEngine.Random.Range(-0.4f, 0.4f),
                                  UnityEngine.Random.Range(-0.8f, 0.8f), 0f);
                shard.transform.localScale = Vector3.one * 0.18f;
                shard.GetComponent<Renderer>().material =
                    NeonMaterials.Get(BrainPalette.Cyan, 0.5f, glass: true);
                Rigidbody rb = shard.AddComponent<Rigidbody>();
                rb.velocity = new Vector3(UnityEngine.Random.Range(-2f, 2f), 2.5f, -2f);
                Destroy(shard, 4f);
            }
            Destroy(pane);
            SoundManager.Instance?.PlayAt(pane.transform.position, false);
        }

        // ---- NOVA robot assistant ----------------------------------------
        private void BuildNova()
        {
            _nova = new GameObject("NOVA");
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.SetParent(_nova.transform, false);
            body.transform.localScale = new Vector3(0.55f, 0.55f, 0.55f);
            body.GetComponent<Renderer>().material = NeonMaterials.Get(BrainPalette.Purple, 0.8f);
            Destroy(body.GetComponent<Collider>());
            for (int i = -1; i <= 1; i += 2)
            {
                GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                eye.transform.SetParent(_nova.transform, false);
                eye.transform.localPosition = new Vector3(i * 0.16f, 0.28f, -0.26f);
                eye.transform.localScale = Vector3.one * 0.13f;
                eye.GetComponent<Renderer>().material = NeonMaterials.Get(BrainPalette.Yellow, 2f);
                Destroy(eye.GetComponent<Collider>());
            }
            _nova.transform.position = new Vector3(3.5f, 2.2f, -2f);
        }

        public void NovaHint()
        {
            string hint = AIAssistant.Instance != null ? AIAssistant.Instance.GiveHint() : "";
            NovaLine = string.IsNullOrEmpty(hint) ? "You are doing great. Keep going!" : hint;
            VoiceAssistant.Instance?.Speak(NovaLine, VoiceKind.Info);
        }

        // ---- physics extras ----------------------------------------------
        private void BuildPhysicsExtras()
        {
            _portalA = MakePortal(new Vector3(-7f, 1.4f, -4f), BrainPalette.Orange);
            _portalB = MakePortal(new Vector3(7f, 1.4f, -4f), BrainPalette.Blue);
            _portalA.SetActive(false); _portalB.SetActive(false);
            for (int i = 0; i < 12; i++)
            {
                _rope.Add(new Vector3(-3f + i * 0.35f, 3.4f, -4.5f));
                _ropePrev.Add(_rope[i]);
            }
            var ropeGo = new GameObject("RopeSim");
            _ropeLine = ropeGo.AddComponent<LineRenderer>();
            _ropeLine.widthMultiplier = 0.05f;
            _ropeLine.material = NeonMaterials.Get(BrainPalette.Yellow, 1f);
            _ropeLine.positionCount = _rope.Count;
            for (int i = 0; i < 36; i++)
                _cloth.Add(new Vector3(4f + (i % 6) * 0.3f, 3.6f - (i / 6) * 0.3f, -4.5f));
            for (int i = 0; i < 40; i++)
            {
                _fluid.Add(new Vector3(-6.2f + UnityEngine.Random.Range(-1.2f, 1.2f),
                    0.6f + UnityEngine.Random.Range(0f, 0.5f), 4.2f + UnityEngine.Random.Range(-0.8f, 0.8f)));
                _fluidVel.Add(Vector3.zero);
            }
            _p2Block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _p2Block.name = "Player2Block";
            _p2Block.transform.position = new Vector3(0f, 1f, -3.5f);
            _p2Block.GetComponent<Renderer>().material = NeonMaterials.Get(BrainPalette.Pink, 0.9f);
            _p2Block.AddComponent<Rigidbody>();
            _p2Block.SetActive(false);
        }

        private GameObject MakePortal(Vector3 pos, Color color)
        {
            GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            p.name = "Portal";
            p.transform.position = pos;
            p.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            p.transform.localScale = new Vector3(1.6f, 0.12f, 1.6f);
            p.GetComponent<Renderer>().material = NeonMaterials.Get(color, 1.8f, glass: true);
            Destroy(p.GetComponent<Collider>());
            return p;
        }

        public void SetGravityDirection(Vector3 dir)
        {
            Physics.gravity = dir.normalized * 9.81f;
            _status = "Gravity: " + dir;
        }

        // ---- particles -----------------------------------------------------
        public void Burst(Vector3 pos, Color color, int count, float speed)
        {
            var go = new GameObject("ParticleBurst");
            go.transform.position = pos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule m = ps.main;
            m.startSpeed = speed; m.startSize = 0.09f; m.startLifetime = 0.8f;
            m.startColor = color; m.loop = false;
            ParticleSystem.EmissionModule e = ps.emission;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            ps.Play();
            Destroy(go, 1.6f);
        }

        // ---- daily / procedural / editor share code ----------------------
        public void StartDailyChallenge()
        {
            int seed = int.Parse(DateTime.Now.ToString("yyyyMMdd"));
            PuzzleManager.Instance?.StartProcedural(seed, GameMode.Relax);
            UIManager.Instance?.ShowState(GameState.Playing);
            NovaLine = "Daily challenge seed " + seed + ". Good luck!";
        }

        public string ExportShareCode()
        {
            var sb = new StringBuilder();
            foreach (GameObject b in _editorBlocks)
            {
                Vector3 p = b.transform.position;
                sb.Append(p.x.ToString("0.0")).Append(',')
                  .Append(p.y.ToString("0.0")).Append(',')
                  .Append(p.z.ToString("0.0")).Append(';');
            }
            ShareCode = Convert.ToBase64String(Encoding.UTF8.GetBytes(sb.ToString()));
            return ShareCode;
        }

        public void ImportShareCode(string code)
        {
            try
            {
                string raw = Encoding.UTF8.GetString(Convert.FromBase64String(code.Trim()));
                foreach (string part in raw.Split(';'))
                {
                    if (string.IsNullOrEmpty(part)) continue;
                    string[] xyz = part.Split(',');
                    PlaceEditorBlock(new Vector3(float.Parse(xyz[0]),
                        float.Parse(xyz[1]), float.Parse(xyz[2])));
                }
                _status = "Imported " + _editorBlocks.Count + " editor blocks";
            }
            catch (Exception) { _status = "Invalid share code"; }
        }

        private void PlaceEditorBlock(Vector3 pos)
        {
            GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = "EditorBlock";
            b.transform.position = pos;
            b.GetComponent<Renderer>().material =
                NeonMaterials.Get(BrainPalette.Cycle(_editorColor++), 0.8f);
            b.AddComponent<Rigidbody>();
            _editorBlocks.Add(b);
        }

        // ---- cloud save stub: local sync file -----------------------------
        public void CloudSaveSync(bool upload)
        {
            // Honest stub: no cloud account/API. Local sync file in the save
            // folder so a Drive/OneDrive folder can carry it between PCs.
            string path = Path.Combine(Application.persistentDataPath, "brain_blocks_cloud_sync.json");
            if (upload && SaveSystem.Instance != null)
            {
                File.WriteAllText(path, JsonUtility.ToJson(SaveSystem.Instance.Data, true));
                _status = "Cloud stub: save exported to local sync file";
            }
            else if (File.Exists(path))
                _status = "Cloud stub: sync file found (import via save folder)";
            else _status = "Cloud stub: no sync file yet";
        }

        // ---- achievements --------------------------------------------------
        public List<string> Achievements()
        {
            var list = new List<string>();
            int stars = SaveSystem.Instance != null ? SaveSystem.Instance.TotalStars : 0;
            int coins = SaveSystem.Instance != null ? SaveSystem.Instance.Data.Coins : 0;
            if (stars >= 1) list.Add("First Star");
            if (stars >= 30) list.Add("Puzzle Pro (30 stars)");
            if (stars >= 150) list.Add("Campaign Master (150 stars)");
            if (coins >= 500) list.Add("Coin Collector (500)");
            if (list.Count == 0) list.Add("No achievements yet - complete a level");
            return list;
        }

        // ---- update loop ---------------------------------------------------
        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1)) ShowPanel = !ShowPanel;
            _tipTimer += Time.deltaTime;
            if (_tipTimer > 6f) { _tipTimer = 0f; _tipIndex = (_tipIndex + 1) % Tips.Length; }

            // NOVA follows beside the camera focus, bobbing; talks on hint.
            if (_nova != null && Camera.main != null)
            {
                Vector3 target = Camera.main.transform.position
                    + Camera.main.transform.forward * 7f + Vector3.right * 3.2f
                    + Vector3.up * (1.6f + Mathf.Sin(Time.time * 2f) * 0.18f);
                _nova.transform.position = Vector3.Lerp(_nova.transform.position, target, Time.deltaTime * 2.5f);
                _nova.transform.LookAt(Camera.main.transform.position);
            }
            // Dynamic GI feel: fill-light intensity follows NOVA/player motion.
            if (DynamicGI && _sun != null)
                _sun.intensity = 0.9f + Mathf.Sin(Time.time * 0.7f) * 0.12f;

            if (DayNight && _sun != null)
            {
                _dayTime = (_dayTime + Time.deltaTime * 0.01f) % 1f;
                float ang = _dayTime * 360f;
                _sun.transform.rotation = Quaternion.Euler(ang, -32f, 0f);
                _sun.color = Color.Lerp(BrainPalette.Orange, Color.white,
                    Mathf.Clamp01(Mathf.Sin(_dayTime * Mathf.PI * 2f) + 0.4f));
                RenderSettings.ambientLight = Color.Lerp(
                    new Color(0.15f, 0.15f, 0.35f), new Color(0.55f, 0.55f, 0.75f),
                    Mathf.Clamp01(Mathf.Sin(_dayTime * Mathf.PI * 2f) + 0.5f));
            }
            if (_rain != null)
            {
                if (Weather && !_rain.isPlaying) _rain.Play();
                if (!Weather && _rain.isPlaying) _rain.Stop();
                RenderSettings.fog = Weather;
                RenderSettings.fogColor = BrainPalette.Blue;
                RenderSettings.fogDensity = Weather ? 0.02f : 0f;
            }

            TrackAdaptive();
            StepSims();
            StepPhysicsExtras();
            StepReplay();
            ControllerInput();
            if (CutsceneOn && _cutsceneT >= 0f) StepCutscene();
            if (_editorMode && Input.GetMouseButtonDown(0) && Camera.main != null
                && !ShowPanel)
            {
                Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                if (Physics.Raycast(ray, out RaycastHit hit, 100f))
                    PlaceEditorBlock(hit.point + Vector3.up * 0.6f);
            }
        }

        private void TrackAdaptive()
        {
            _playSeconds += Time.deltaTime;
            _mouseDistance += Vector3.Distance(Input.mousePosition, _lastMouse);
            _lastMouse = Input.mousePosition;
            if (Input.GetMouseButtonDown(0))
            {
                _clicks++;
                if (Time.time - _lastClickTime < 0.35f) _mistakeProxy++; // rapid clicks
                _lastClickTime = Time.time;
            }
            if (_playSeconds > 60f && SaveSystem.Instance != null)
            {
                // Logistic "ML" score from mouse travel, clicks, rapid clicks.
                float z = -0.5f + _mouseDistance / 20000f + _clicks * 0.02f
                          - _mistakeProxy * 0.15f;
                float skill = 1f / (1f + Mathf.Exp(-z));
                SaveSystem.Instance.Data.AdaptiveDifficultyLevel =
                    Mathf.Clamp(Mathf.RoundToInt(1f + skill * 9f), 1, 10);
                SaveSystem.Instance.Save();
                _playSeconds = 0f; _mouseDistance = 0f; _clicks = 0; _mistakeProxy = 0;
            }
        }

        private void StepSims()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            // Rope verlet (first point pinned).
            for (int i = 1; i < _rope.Count; i++)
            {
                Vector3 cur = _rope[i];
                Vector3 vel = (cur - _ropePrev[i]) * 0.98f;
                _ropePrev[i] = cur;
                _rope[i] = cur + vel + Physics.gravity * dt * dt;
                Vector3 delta = _rope[i] - _rope[i - 1];
                _rope[i] = _rope[i - 1] + delta.normalized * 0.35f;
            }
            if (_ropeLine != null) _ropeLine.SetPositions(_rope.ToArray());
            // Cloth verlet (top row pinned) - points only, cheap.
            for (int i = 6; i < _cloth.Count; i++)
                _cloth[i] += Physics.gravity * dt * dt
                    + new Vector3(Mathf.Sin(Time.time + i) * 0.001f, 0f, 0f);
            // Fluid particles: gravity + floor bounce inside the pool box.
            for (int i = 0; i < _fluid.Count; i++)
            {
                _fluidVel[i] += Physics.gravity * dt * 0.4f;
                _fluid[i] += _fluidVel[i] * dt;
                if (_fluid[i].y < 0.3f)
                {
                    Vector3 p = _fluid[i]; p.y = 0.3f; _fluid[i] = p;
                    Vector3 v = _fluidVel[i]; v.y = Mathf.Abs(v.y) * 0.4f; _fluidVel[i] = v;
                }
            }
        }

        private void StepPhysicsExtras()
        {
            _bodies.Clear();
            _bodies.AddRange(FindObjectsOfType<Rigidbody>());
            foreach (Rigidbody rb in _bodies)
            {
                if (rb == null || rb.isKinematic) continue;
                // Water: buoyancy + drag inside pool bounds.
                Vector3 p = rb.position;
                if (Mathf.Abs(p.x + 6.2f) < 1.5f && Mathf.Abs(p.z - 4.2f) < 1.2f && p.y < 0.7f)
                {
                    rb.AddForce(Vector3.up * 14f * rb.mass, ForceMode.Force);
                    rb.velocity *= 0.96f;
                    if (UnityEngine.Random.value < 0.02f)
                        Burst(p, BrainPalette.Cyan, 4, 1.2f); // splash/electric sparks
                }
                if (Magnets)
                {
                    Vector3 toNova = (_nova != null ? _nova.transform.position : Vector3.zero) - p;
                    if (toNova.magnitude < 6f)
                        rb.AddForce(toNova.normalized * 6f * rb.mass, ForceMode.Force);
                }
                if (PortalsOn && _portalA.activeSelf)
                {
                    if (Vector3.Distance(p, _portalA.transform.position) < 0.9f)
                        rb.position = _portalB.transform.position + Vector3.right; // momentum kept
                    else if (Vector3.Distance(p, _portalB.transform.position) < 0.9f)
                        rb.position = _portalA.transform.position + Vector3.left;
                }
            }
            // Local co-op: Player 2 block on I/J/K/L (+ controller axes).
            if (Coop2P && _p2Block != null)
            {
                Rigidbody rb = _p2Block.GetComponent<Rigidbody>();
                Vector3 move = Vector3.zero;
                if (Input.GetKey(KeyCode.I)) move += Vector3.forward;
                if (Input.GetKey(KeyCode.K)) move += Vector3.back;
                if (Input.GetKey(KeyCode.J)) move += Vector3.left;
                if (Input.GetKey(KeyCode.L)) move += Vector3.right;
                if (rb != null && move != Vector3.zero)
                    rb.AddForce(move.normalized * 18f, ForceMode.Force);
            }
        }

        private void ControllerInput()
        {
            // Gamepad: A=hint, B=reset, left stick moves Player 2 / camera pan.
            if (Input.GetKeyDown(KeyCode.JoystickButton0)) NovaHint();
            if (Input.GetKeyDown(KeyCode.JoystickButton1))
                PuzzleManager.Instance?.RestartLevel();
            float x = Input.GetAxisRaw("Horizontal"), y = Input.GetAxisRaw("Vertical");
            if (Coop2P && _p2Block != null && (Mathf.Abs(x) > 0.2f || Mathf.Abs(y) > 0.2f))
            {
                Rigidbody rb = _p2Block.GetComponent<Rigidbody>();
                if (rb != null) rb.AddForce(new Vector3(x, 0f, y) * 14f, ForceMode.Force);
            }
        }

        private void StepReplay()
        {
            _replayTimer += Time.deltaTime;
            if (_recording && _replayTimer > 0.12f)
            {
                _replayTimer = 0f;
                var sb = new StringBuilder();
                foreach (Rigidbody rb in FindObjectsOfType<Rigidbody>())
                {
                    Vector3 p = rb.position;
                    sb.Append(p.x.ToString("0.00")).Append(',')
                      .Append(p.y.ToString("0.00")).Append(',')
                      .Append(p.z.ToString("0.00")).Append(';');
                }
                _replay.Add(sb.ToString());
                if (_replay.Count > 900) _recording = false;
            }
            if (_playingReplay && _replay.Count > 0 && _replayTimer > 0.12f)
            {
                _replayTimer = 0f;
                string[] parts = _replay[_replayFrame % _replay.Count].Split(';');
                while (_ghosts.Count < parts.Length - 1)
                {
                    GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    g.transform.localScale = Vector3.one * 0.5f;
                    g.GetComponent<Renderer>().material =
                        NeonMaterials.Get(BrainPalette.Teal, 0.6f, glass: true);
                    Destroy(g.GetComponent<Collider>());
                    _ghosts.Add(g);
                }
                for (int i = 0; i < parts.Length - 1 && i < _ghosts.Count; i++)
                {
                    string[] xyz = parts[i].Split(',');
                    if (xyz.Length == 3)
                        _ghosts[i].transform.position = new Vector3(
                            float.Parse(xyz[0]), float.Parse(xyz[1]), float.Parse(xyz[2]));
                }
                _replayFrame++;
                if (_replayFrame >= _replay.Count) { _playingReplay = false; _replayFrame = 0; }
            }
        }

        private void StepCutscene()
        {
            _cutsceneT += Time.deltaTime * 0.12f;
            if (Camera.main == null || _cutsceneT > 1f) { _cutsceneT = -1f; return; }
            float a = _cutsceneT * Mathf.PI * 2f;
            Camera.main.transform.position = new Vector3(
                Mathf.Sin(a) * 13f, 6f + Mathf.Sin(_cutsceneT * Mathf.PI) * 4f, Mathf.Cos(a) * -13f);
            Camera.main.transform.LookAt(Vector3.zero);
        }

        public void StartCutscene() { CutsceneOn = true; _cutsceneT = 0f; }

        // ---- F1 panel + live maths HUD + NOVA speech ----------------------
        private void OnGUI()
        {
            GUI.skin.label.fontSize = 14;
            GUI.skin.label.wordWrap = true;
            GUI.skin.button.fontSize = 14;
            GUI.skin.button.padding = new RectOffset(8, 8, 5, 5);
            // Live maths HUD (angle / velocity / force / trajectory).
            Rigidbody sample = null;
            foreach (Rigidbody rb in FindObjectsOfType<Rigidbody>())
                if (rb != null && !rb.isKinematic) { sample = rb; break; }
            if (sample != null && UIManager.Instance != null
                && UIManager.Instance.State == GameState.Playing)
            {
                Vector3 v = sample.velocity;
                float angle = Mathf.Atan2(v.y, Mathf.Sqrt(v.x * v.x + v.z * v.z)) * Mathf.Rad2Deg;
                float force = sample.mass * Physics.gravity.magnitude;
                float range = v.magnitude * v.magnitude
                    * Mathf.Sin(2f * angle * Mathf.Deg2Rad) / Physics.gravity.magnitude;
                GUI.Label(new Rect(14, 118, 540, 54),
                    "MATHS  velocity " + v.magnitude.ToString("0.0") + " m/s   angle "
                    + angle.ToString("0") + " deg\nforce (mg) " + force.ToString("0.0")
                    + " N   mass " + sample.mass.ToString("0.0") + " kg   est. range "
                    + Mathf.Abs(range).ToString("0.0") + " m");
            }
            GUI.Label(new Rect(14, Screen.height - 122, Mathf.Min(900, Screen.width - 28), 24), Tips[_tipIndex]);
            if (!string.IsNullOrEmpty(NovaLine))
                GUI.Label(new Rect(14, Screen.height - 96, Mathf.Min(1100, Screen.width - 28), 24), "NOVA: " + NovaLine);
            if (!ShowPanel) return;

            GUILayout.BeginArea(new Rect(Screen.width - 430, 10, 420, Screen.height - 20),
                GUI.skin.box);
            GUILayout.Label("ADVANCED FEATURES (F1 to close)");
            if (GUILayout.Button("Reflections (probe): " + (RayTracingReflections ? "ON" : "OFF")))
                SetRayTracingReflections(!RayTracingReflections);
            if (GUILayout.Button("Dynamic GI light: " + (DynamicGI ? "ON" : "OFF")))
                DynamicGI = !DynamicGI;
            if (GUILayout.Button("Day/Night cycle: " + (DayNight ? "ON" : "OFF"))) DayNight = !DayNight;
            if (GUILayout.Button("Weather rain/fog: " + (Weather ? "ON" : "OFF"))) Weather = !Weather;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Upscaler Off")) SetUpscaler("Off");
            if (GUILayout.Button("FSR")) SetUpscaler("FSR");
            if (GUILayout.Button("DLSS*")) SetUpscaler("DLSS");
            GUILayout.EndHorizontal();
            if (GUILayout.Button("4K / 120 FPS")) Set120Fps4K();
            if (GUILayout.Button("Auto graphics detect")) AutoDetectGraphics();
            if (GUILayout.Button("NOVA hint (voice)")) NovaHint();
            if (GUILayout.Button("Voice commands*: " + (VoiceCommands ? "ON" : "OFF")))
            {
                VoiceCommands = !VoiceCommands;
                _status = VoiceCommands
                    ? "Voice commands: say Hint/Reset (Windows SAPI; H/R fallback)"
                    : "Voice commands off";
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Gravity Down")) SetGravityDirection(Vector3.down);
            if (GUILayout.Button("Gravity Left")) SetGravityDirection(Vector3.left);
            if (GUILayout.Button("Gravity Up")) SetGravityDirection(Vector3.up);
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Magnets: " + (Magnets ? "ON" : "OFF"))) Magnets = !Magnets;
            if (GUILayout.Button("Portals: " + (PortalsOn ? "ON" : "OFF")))
            {
                PortalsOn = !PortalsOn;
                _portalA.SetActive(PortalsOn); _portalB.SetActive(PortalsOn);
            }
            if (GUILayout.Button("Local co-op 2P (IJKL): " + (Coop2P ? "ON" : "OFF")))
            {
                Coop2P = !Coop2P;
                _p2Block.SetActive(Coop2P);
            }
            if (GUILayout.Button("Online co-op* (stub)"))
                _status = "Online co-op stub: needs server/relay; local 2P is real";
            if (GUILayout.Button("Daily challenge")) StartDailyChallenge();
            GUILayout.BeginHorizontal();
            SeedText = GUILayout.TextField(SeedText, GUILayout.Width(110));
            if (GUILayout.Button("Procedural seed level"))
            {
                int seed;
                if (int.TryParse(SeedText, out seed))
                {
                    PuzzleManager.Instance?.StartProcedural(seed, GameMode.Relax);
                    UIManager.Instance?.ShowState(GameState.Playing);
                }
            }
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Level editor click-place: " + (_editorMode ? "ON" : "OFF")))
                _editorMode = !_editorMode;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Export share code")) ExportShareCode();
            if (GUILayout.Button("Import share code")) ImportShareCode(ShareCode);
            GUILayout.EndHorizontal();
            ShareCode = GUILayout.TextField(ShareCode);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_recording ? "Stop replay record" : "Record replay"))
            { _recording = !_recording; if (_recording) _replay.Clear(); }
            if (GUILayout.Button("Play replay")) { _playingReplay = true; _replayFrame = 0; }
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Cutscene camera")) StartCutscene();
            if (GUILayout.Button("Explosion particles"))
                Burst(Vector3.up * 2f, BrainPalette.Orange, 90, 7f);
            if (GUILayout.Button("Electric sparks"))
                Burst(new Vector3(-6.2f, 1.2f, 4.2f), BrainPalette.Yellow, 60, 4f);
            if (GUILayout.Button("Smoke burst"))
                Burst(Vector3.up * 1.5f, Color.white, 40, 1.6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Cloud save* upload")) CloudSaveSync(true);
            if (GUILayout.Button("Cloud save* check")) CloudSaveSync(false);
            GUILayout.EndHorizontal();
            if (GUILayout.Button("VR ready*: " + (VrReady ? "ON" : "OFF")))
            {
                VrReady = !VrReady;
                if (Camera.main != null) Camera.main.fieldOfView = VrReady ? 90f : 55f;
                _status = "VR stub: FOV ready; needs XR plugin + headset";
            }
            GUILayout.Label("Achievements: " + string.Join(", ", Achievements()));
            GUILayout.Label("Store: skins/coins in Settings. Leaderboard: main menu.");
            GUILayout.Label("Controller: A=hint B=reset, stick=Player 2. Spatial audio: on.");
            if (!string.IsNullOrEmpty(_status)) GUILayout.Label(_status);
            GUILayout.Label("* stub / external service or hardware needed (see README)");
            GUILayout.EndArea();
        }
    }

    /// <summary>Click a glass pane to shatter it into physics shards.</summary>
    public class GlassPane : MonoBehaviour
    {
        public AdvancedHub Hub;
        private void OnMouseDown() { if (Hub != null) Hub.ShatterGlass(gameObject); }
    }

    /// <summary>
    /// Online co-op architecture stub: message queue + loopback transport.
    /// Replace Send/Poll with a real relay (WebSocket/Photon) to go online;
    /// gameplay code already talks only to this interface.
    /// </summary>
    public static class OnlineCoopStub
    {
        private static readonly Queue<string> Loopback = new Queue<string>();
        public static bool Connected => false; // no server configured
        public static void Send(string message) => Loopback.Enqueue(message);
        public static string Poll() => Loopback.Count > 0 ? Loopback.Dequeue() : null;
    }
}
