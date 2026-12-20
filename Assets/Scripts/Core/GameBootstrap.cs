using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NeonMindLab
{
    /// <summary>
    /// Creates the whole game at runtime (camera, lights, URP post-processing
    /// volume with Bloom/Vignette/MotionBlur, managers, UI) so ANY empty scene
    /// becomes BRAIN BLOCKS. The Editor menu can also bake a proper scene.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        private static bool _created;
        private static Volume _volume;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (_created || FindObjectOfType<GameBootstrap>() != null) return;
            _created = true;
            var go = new GameObject("NeonMindLab");
            DontDestroyOnLoad(go);
            go.AddComponent<GameBootstrap>();
        }

        private void Awake()
        {
            SetupCameraAndLights();
            SetupPostProcessing();

            // Order matters: save -> sound -> physics -> AI -> puzzle -> input -> UI.
            gameObject.AddComponent<SaveSystem>();
            ApplyDisplaySettings(); // HD / Full HD / 4K + quality from save
            gameObject.AddComponent<SoundManager>();
            gameObject.AddComponent<VoiceAssistant>(); // female voice tips/win/wrong
            gameObject.AddComponent<PhysicsManager>();
            gameObject.AddComponent<AIAssistant>();
            gameObject.AddComponent<PuzzleManager>();
            PlayerController player = gameObject.AddComponent<PlayerController>();
            player.Cam = Camera.main;
            player.FrameMenu();
            gameObject.AddComponent<AdvancedHub>(); // F1 advanced features
            gameObject.AddComponent<UIManager>();
        }

        private void Start()
        {
            // Level 1 lab as the animated 3D main-menu backdrop.
            PuzzleManager.Instance.StartLevel(1, GameMode.Relax);
            UIManager.Instance.ShowState(GameState.MainMenu);
        }

        private void SetupCameraAndLights()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
            }
            // Music/SFX need exactly one AudioListener; a scene camera may lack one.
            if (cam.GetComponent<AudioListener>() == null && FindObjectOfType<AudioListener>() == null)
                cam.gameObject.AddComponent<AudioListener>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BrainPalette.DeepIndigo; // deep indigo: pure colours pop
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 120f;
            cam.allowHDR = true;
            UniversalAdditionalCameraData urp = cam.GetUniversalAdditionalCameraData();
            if (urp != null)
            {
                urp.renderPostProcessing = true;
                urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            }
            cam.transform.position = new Vector3(8f, 11f, -14f);
            cam.transform.LookAt(new Vector3(0f, 0.8f, 0f));

            // Key light with real-time shadows + coloured neon fills.
            CreateLight("Sun", LightType.Directional, new Color(1f, 0.99f, 0.96f), 0.95f,
                new Vector3(8f, 14f, -6f), Quaternion.Euler(52f, -32f, 0f), shadows: true);
            CreateLight("FillBlue", LightType.Point, BrainPalette.Blue, 0.9f,
                new Vector3(-7f, 4f, 4f), Quaternion.identity, shadows: false, range: 22f);
            CreateLight("FillPink", LightType.Point, BrainPalette.Pink, 0.8f,
                new Vector3(7f, 4f, -4f), Quaternion.identity, shadows: false, range: 22f);
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.75f); // bright ambient, saturated colours
            RenderSettings.reflectionIntensity = 1f;
        }

        private static void CreateLight(string name, LightType type, Color color, float intensity,
            Vector3 position, Quaternion rotation, bool shadows, float range = 10f)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            go.transform.rotation = rotation;
            var light = go.AddComponent<Light>();
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            if (shadows)
            {
                light.shadowStrength = 0.45f; // soft shadows, clean look
                light.shadowBias = 0.03f;
            }
        }

        private void SetupPostProcessing()
        {
            var go = new GameObject("GlobalVolume");
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _volume.profile = profile;

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.85f); // vivid colour glow
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.72f);
            bloom.clamp.Override(4f); // caps HDR blow-out / flicker on low-end GPUs

            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.08f);
            vignette.smoothness.Override(0.55f);

            MotionBlur motionBlur = profile.Add<MotionBlur>(true);
            motionBlur.intensity.Override(0.12f);
            motionBlur.clamp.Override(0.05f);

            ColorAdjustments color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.12f);
            color.saturation.Override(28f); // pure vibrant colours, no dull/pastel look
            color.contrast.Override(10f);
        }

        /// <summary>
        /// Applies saved display settings: HD 1280x720, Full HD 1920x1080,
        /// QHD 2560x1440 or 4K 3840x2160, plus quality (Ultra = 8x MSAA,
        /// full-res textures, anisotropic filtering, crisp shadows).
        /// </summary>
        public static void ApplyDisplaySettings()
        {
            SaveData d = SaveSystem.Instance != null ? SaveSystem.Instance.Data : new SaveData();
            int w = Mathf.Clamp(d.ResolutionWidth, 1280, 3840);
            int h = Mathf.Clamp(d.ResolutionHeight, 720, 2160);
            Screen.SetResolution(w, h, d.Fullscreen
                ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            int q = Mathf.Clamp(d.QualityLevel, 0, 3); // Low/Medium/High/Ultra
            QualitySettings.antiAliasing = q == 3 ? 8 : q == 2 ? 4 : q == 1 ? 2 : 0;
            QualitySettings.globalTextureMipmapLimit = q >= 2 ? 0 : 1; // full-res textures on High/Ultra
            QualitySettings.anisotropicFiltering = q >= 2
                ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Enable;
            QualitySettings.shadowResolution = q == 3 ? ShadowResolution.VeryHigh
                : q == 2 ? ShadowResolution.High : ShadowResolution.Medium;
            QualitySettings.shadowDistance = q >= 2 ? 60f : 35f;
            QualitySettings.vSyncCount = 1;
            if (Camera.main != null)
            {
                Camera.main.allowHDR = q >= 1;
                var urp = Camera.main.GetUniversalAdditionalCameraData();
                if (urp != null)
                    urp.antialiasing = q >= 2
                        ? AntialiasingMode.SubpixelMorphologicalAntiAliasing
                        : AntialiasingMode.FastApproximateAntialiasing;
            }
        }

        /// <summary>Called from Settings when the player toggles Bloom.</summary>
        public static void ApplyPostProcessing()
        {
            if (_volume == null || _volume.profile == null) return;
            bool enabled = SaveSystem.Instance == null || SaveSystem.Instance.Data.BloomEnabled;
            if (_volume.profile.TryGet(out Bloom bloom)) bloom.active = enabled;
        }
    }
}
