using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NeonMindLab
{
    /// <summary>
    /// All UI built in code (no prefabs to wire): animated main menu over the
    /// 3D lab, level select (50 levels + procedural), settings, leaderboard,
    /// skin shop, HUD (timer/objectives/coins), pause and level-complete.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }
        public GameState State { get; private set; } = GameState.MainMenu;

        private Canvas _canvas;
        private Font _font;
        private readonly Dictionary<GameState, GameObject> _panels = new Dictionary<GameState, GameObject>();
        private Text _hudTimer, _hudObjectives, _hudCoins, _hudLevel, _hintText, _menuCoins;
        private Text _menuPlayer, _leaderboardTitle, _profileError;
        private AnimatedProfileFrame _menuFrame, _profileFrame, _leaderboardFrame, _completeFrame;
        private Text _profileFrameLabel, _leaderboardFrameLabel;
        private InputField _profileNameInput, _profileAgeInput;
        private Button _profileBackButton;
        private bool _profileFromSettings;
        private Image _hudAccentStrip;
        private readonly List<Text> _modeCardStars = new List<Text>();
        private Text _completeText, _leaderboardText, _settingsInfo;
        private Text _musicToggleText, _sfxToggleText, _musicVolumeText, _sfxVolumeText, _voiceToggleText, _tunesToggleText;
        private Text _resolutionText, _qualityText, _fullscreenText;
        private Slider _musicSlider, _sfxSlider;
        private bool _refreshingSettings; // guards slider callbacks during refresh
        private GameObject _hudRoot;
        private GameMode _selectedMode = GameMode.Relax;
        private PuzzleModeType _selectedPuzzleMode = PuzzleModeType.Number;
        private Text _modeLevelTitle, _modeLevelDesc, _menuModeLabel;
        private readonly List<Button> _modeButtons = new List<Button>();
        private readonly List<Button> _modeLevelButtons = new List<Button>();
        private float _menuPulse;
        private Button _nextLevelButton;
        private bool _lastRunCompleted;
        // Modern homepage + professional shell (loading / transitions / menus)
        private readonly List<Text> _homeCardStars = new List<Text>();
        private Button _continueButton;
        private Text _continueText;
        private GameObject _loadingRoot, _modalRoot, _helpRoot;
        private CanvasGroup _loadingGroup, _modalGroup, _helpGroup;
        private RectTransform _loadingFill;
        private Text _loadingTitle, _loadingStatus, _loadingTip, _loadingPercent, _toastText;
        private readonly List<RectTransform> _loadingBlocks = new List<RectTransform>();
        private readonly List<Vector2> _loadingBlockBase = new List<Vector2>();
        private Image _fadeImage;
        private Coroutine _panelAnim, _fadeAnim, _loadingAnim, _toastAnim;
        private bool _loading, _settingsFromPause, _quitFromPause;
        private float _autosaveTimer;
        private static readonly string[] LoadingTips =
        {
            "Tip: Q / E rotates a selected mirror. H asks NOVA for a hint.",
            "Tip: Esc pauses. R restarts. M toggles music. F toggles fullscreen.",
            "Tip: Progress auto-saves - an unfinished level resumes where you left it.",
            "Tip: Levels unlock one by one. Complete a level to open the next.",
            "Tip: F2 shows all keyboard shortcuts. F1 opens advanced features.",
            "Tip: In Memory Pattern, press M to watch the pattern again."
        };

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildCanvas();
            BuildProfile();
            BuildMainMenu();
            BuildModeSelect();
            BuildModeLevelSelect();
            BuildLevelSelect();
            BuildSettings();
            BuildLeaderboard();
            BuildHud();
            BuildPause();
            BuildComplete();
            BuildLoadingOverlay(); // startup splash, on top of every panel
            BuildModalAndHelp();   // exit confirmation + shortcuts help
            BuildFadeAndToast();   // screen transitions + saved toast
        }

        private void Start()
        {
            PuzzleManager.Instance.LevelCompleted += OnLevelCompleted;
            PuzzleManager.Instance.LevelFailed += OnLevelFailed;
            AIAssistant.Instance.HintGiven += text => { if (_hintText != null) _hintText.text = text; };
            if (VoiceAssistant.Instance != null)
                VoiceAssistant.Instance.LineSpoken += text =>
                { if (_hintText != null) _hintText.text = "\u266a " + text; }; // voice line on screen
            ShowState(SaveSystem.Instance != null && SaveSystem.Instance.HasProfile
                ? GameState.MainMenu : GameState.Profile); // profile before homepage
            StartCoroutine(StartupSequence()); // professional boot animation
        }

        private IEnumerator StartupSequence()
        {
            yield return LoadingSequence("BRAIN BLOCKS", 2.4f,
                new[] { "Loading puzzle lab...", "Loading 10 game modes...",
                        "Loading your progress...", "Ready!" });
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) AutosaveInProgress();
        }

        private void OnApplicationQuit() => AutosaveInProgress();

        private void Update()
        {
            _menuPulse += Time.deltaTime;
            HandleShortcuts();
            AnimateLoadingBlocks();
            if (State == GameState.Playing && !_loading)
            {
                _autosaveTimer += Time.unscaledDeltaTime;
                if (_autosaveTimer >= 2f) { _autosaveTimer = 0f; AutosaveInProgress(); }
            }
            if (State == GameState.Playing && PuzzleManager.Instance != null && PuzzleManager.Instance.IsPlaying)
            {
                float t = PuzzleManager.Instance.Mode == GameMode.TimeAttack
                    ? PuzzleManager.Instance.TimeRemaining
                    : PuzzleManager.Instance.ElapsedSeconds;
                _hudTimer.text = FormatTime(t);
                _hudTimer.color = PuzzleManager.Instance.Mode == GameMode.TimeAttack && t < 15f
                    ? NeonMaterials.Danger : new Color(0.94f,0.97f,1f);
                _hudObjectives.text = PuzzleManager.Instance.ObjectiveSummary();
                _hudCoins.text = "Coins: " + SaveSystem.Instance.Data.Coins
                               + "   Stars: " + SaveSystem.Instance.TotalStars;
            }
        }

        public static string FormatTime(float seconds)
        {
            int m = Mathf.FloorToInt(seconds / 60f);
            int s = Mathf.FloorToInt(seconds % 60f);
            return m.ToString("00") + ":" + s.ToString("00");
        }

        public void ShowState(GameState state)
        {
            // First launch: name + age profile is required before homepage.
            if (state != GameState.Profile && SaveSystem.Instance != null
                && !SaveSystem.Instance.HasProfile)
                state = GameState.Profile;
            State = state;
            foreach (KeyValuePair<GameState, GameObject> kv in _panels)
                kv.Value.SetActive(kv.Key == state);
            _hudRoot.SetActive(state == GameState.Playing || state == GameState.Paused);
            Time.timeScale = (state == GameState.Paused || _loading
                || (state == GameState.Settings && _settingsFromPause)) ? 0f : 1f;
            if (_menuCoins != null && SaveSystem.Instance != null)
                _menuCoins.text = "Coins: " + SaveSystem.Instance.Data.Coins
                                + "    Stars: " + SaveSystem.Instance.TotalStars
                                + " / " + SaveSystem.Instance.MaxStars;
            if (state == GameState.Leaderboard) RefreshLeaderboard();
            if (state == GameState.LevelSelect) RefreshLevelButtons();
            if (state == GameState.ModeSelect) RefreshModeButtons();
            if (state == GameState.ModeLevelSelect) RefreshModeLevelButtons();
            if (state == GameState.Settings) RefreshSettingsInfo();
            if (state == GameState.MainMenu) RefreshHome();
            if (state == GameState.Profile) RefreshProfile();
            // Smooth professional transition: fade veil + panel settle-in.
            if (!_loading && _fadeImage != null)
            {
                if (_fadeAnim != null) StopCoroutine(_fadeAnim);
                _fadeAnim = StartCoroutine(FadeVeil());
            }
            GameObject active = null;
            if (_panels.TryGetValue(state, out GameObject found)) active = found;
            else if (state == GameState.Playing) active = _hudRoot;
            if (active != null)
            {
                if (_panelAnim != null) StopCoroutine(_panelAnim);
                _panelAnim = StartCoroutine(AnimatePanelIn(active));
            }
            // Background music plays in the menu and during gameplay alike.
            SoundManager.Instance?.EnsureMusicPlaying();
        }

        public void TogglePause()
        {
            if (State == GameState.Playing) ShowState(GameState.Paused);
            else if (State == GameState.Paused) ShowState(GameState.Playing);
        }

        public void PlayLevel(int index)
        {
            // Sequential unlocks: locked levels cannot be selected directly.
            if (SaveSystem.Instance != null && !SaveSystem.Instance.IsLevelUnlocked(index))
            {
                SoundManager.Instance?.PlayFail();
                ShowState(GameState.LevelSelect); // locked buttons show LOCKED
                return;
            }
            InProgressState resume = MatchingResume(index, 0);
            if (resume != null) PuzzleManager.Instance.SuppressNextAttempt = true;
            if (!PuzzleManager.Instance.StartLevel(index, _selectedMode))
            {
                ShowState(GameState.LevelSelect);
                return;
            }
            if (resume != null) PuzzleManager.Instance.RestoreInProgress(resume);
            LevelDefinition level = PuzzleManager.Instance.CurrentLevel;
            if (_hudAccentStrip != null) _hudAccentStrip.color = ModeCatalog.Accent(level.Mode);
            _hudLevel.text = "Level " + level.Index + " - " + level.Title
                           + "\n" + level.Brief;
            _hintText.text = resume != null ? "Resumed where you left off." : "";
            ShowState(GameState.Playing);
            ShowLevelLoading(level.Title, resume != null);
        }

        /// <summary>Starts a level of one of the 10 puzzle modes.</summary>
        public void PlayModeLevel(PuzzleModeType puzzleMode, int modeLevel)
        {
            _selectedPuzzleMode = puzzleMode;
            // Sequential unlocks inside every puzzle mode.
            if (SaveSystem.Instance != null
                && !SaveSystem.Instance.IsModeLevelUnlocked(puzzleMode, modeLevel))
            {
                SoundManager.Instance?.PlayFail();
                ShowState(puzzleMode == PuzzleModeType.LaserMirrors
                    ? GameState.LevelSelect : GameState.ModeLevelSelect);
                return;
            }
            InProgressState resume = MatchingResume(0, modeLevel, puzzleMode);
            if (resume != null) PuzzleManager.Instance.SuppressNextAttempt = true;
            if (!PuzzleManager.Instance.StartModeLevel(puzzleMode, modeLevel, _selectedMode))
            {
                ShowState(puzzleMode == PuzzleModeType.LaserMirrors
                    ? GameState.LevelSelect : GameState.ModeLevelSelect);
                return;
            }
            if (resume != null) PuzzleManager.Instance.RestoreInProgress(resume);
            LevelDefinition level = PuzzleManager.Instance.CurrentLevel;
            if (_hudAccentStrip != null) _hudAccentStrip.color = ModeCatalog.Accent(level.Mode);
            _hudLevel.text = level.Title + "\n" + level.Brief;
            _hintText.text = resume != null ? "Resumed where you left off." : "";
            ShowState(GameState.Playing);
            ShowLevelLoading(level.Title, resume != null);
        }

        private void OnLevelCompleted(int stars, float time)
        {
            _lastRunCompleted = true; // completing N has unlocked N+1
            SaveSystem.Instance?.ClearInProgress();
            if (_nextLevelButton != null) _nextLevelButton.interactable = true;
            ProfileFrameTier? unlocked = SaveSystem.Instance?.CheckFrameUnlock();
            _completeText.text = "LEVEL COMPLETE\n\n"
                + new string('*', stars) + new string('-', 3 - stars)
                + "\nTime: " + FormatTime(time)
                + "\nCoins: " + SaveSystem.Instance.Data.Coins
                + (unlocked.HasValue
                    ? "\n\nNEW PROFILE FRAME UNLOCKED: "
                      + ProfileFrames.Name(unlocked.Value) + "!"
                    : "\n" + ProfileFrames.ProgressText(SaveSystem.Instance.TotalStars));
            RefreshFrameWidgets();
            if (unlocked.HasValue)
            {
                SoundManager.Instance?.PlaySuccess();
                VoiceAssistant.Instance?.Speak("Amazing! You unlocked the "
                    + ProfileFrames.Name(unlocked.Value) + " profile frame!");
            }
            ShowState(GameState.LevelComplete);
        }

        private void OnLevelFailed()
        {
            _lastRunCompleted = false; // failing must not unlock/skip to next
            SaveSystem.Instance?.ClearInProgress();
            if (_nextLevelButton != null) _nextLevelButton.interactable = false;
            AIAssistant.Instance?.OnLevelFailed();
            _completeText.text = "TIME UP\n\nThe lab resets... try Relax mode or use a hint (H).";
            ShowState(GameState.LevelComplete);
        }

        // ---- construction helpers ---------------------------------------
        private void BuildCanvas()
        {
            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }
            var go = new GameObject("UICanvas");
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f); // scales crisply to 4K
            scaler.matchWidthOrHeight = 0.5f;
            scaler.dynamicPixelsPerUnit = 4f; // sharp text/cards at 3840x2160
            go.AddComponent<GraphicRaycaster>();
        }

        private GameObject Panel(GameState state, Color background)
        {
            var go = new GameObject(state + "Panel");
            go.transform.SetParent(_canvas.transform, false);
            var img = go.AddComponent<Image>();
            img.color = background;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            go.AddComponent<CanvasGroup>(); // fade / settle-in transitions
            _panels[state] = go;
            return go;
        }

        private Text Label(Transform parent, string text, int size, Vector2 pos,
            Vector2 sizeDelta, TextAnchor anchor = TextAnchor.MiddleCenter, Color? color = null)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            var label = go.AddComponent<Text>();
            label.font = _font;
            label.fontSize = size;
            label.text = text;
            label.alignment = anchor;
            label.color = color ?? new Color(0.94f, 0.97f, 1f); // clear light text on deep indigo
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            // Truncate (never spill/merge into neighbouring labels) and
            // auto-shrink long text to fit its own box on any resolution.
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.lineSpacing = 1.15f;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = size;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            return label;
        }


        private static Sprite _roundedSprite;
        /// <summary>Runtime-generated rounded-rect sprite (Dribbble-style cards).</summary>
        private static Sprite RoundedSprite()
        {
            if (_roundedSprite != null) return _roundedSprite;
            const int s = 128, r = 28;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int dx = Mathf.Max(r - x, x - (s - 1 - r));
                int dy = Mathf.Max(r - y, y - (s - 1 - r));
                float a = (dx <= 0 || dy <= 0 || dx * dx + dy * dy <= r * r) ? 1f : 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            _roundedSprite = Sprite.Create(tex, new Rect(0, 0, s, s),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(r, r, r, r));
            return _roundedSprite;
        }

        private Button MakeButton(Transform parent, string text, Vector2 pos, Vector2 size,
            UnityEngine.Events.UnityAction onClick, int fontSize = 30, Color? color = null)
        {
            var go = new GameObject("Button_" + text);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            // Pure vibrant button colour (caller picks per mode/action);
            // default cycles by name so no screen is one dull colour.
            Color accent = color ?? BrainPalette.Cycle(Mathf.Abs(text.GetHashCode()));
            img.sprite = RoundedSprite(); img.type = Image.Type.Sliced;
            img.color = accent;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            shadow.effectDistance = new Vector2(0f, -6f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = img;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.Lerp(accent, Color.white, 0.35f);
            colors.pressedColor = Color.Lerp(accent, Color.black, 0.25f);
            colors.selectedColor = Color.Lerp(accent, Color.white, 0.2f);
            colors.disabledColor = new Color(0.35f, 0.35f, 0.45f, 0.7f); // locked = grey
            button.colors = colors;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Text btnLabel = Label(go.transform, text, fontSize, Vector2.zero,
                new Vector2(Mathf.Max(40f, size.x - 28f), Mathf.Max(24f, size.y - 14f)));
            btnLabel.fontStyle = FontStyle.Bold;
            // Dark text on bright yellow/lime, white elsewhere.
            btnLabel.color = (accent == BrainPalette.Yellow || accent == BrainPalette.Lime)
                ? new Color(0.10f, 0.08f, 0.25f) : Color.white;
            button.onClick.AddListener(() =>
            {
                SoundManager.Instance?.PlayClick();
                onClick?.Invoke();
            });
            go.AddComponent<ButtonAnimator>(); // hover grow / press squash
            return button;
        }

        /// <summary>Decorative pure-colour rounded block (homepage art).</summary>
        private void DecorBlock(Transform parent, Vector2 pos, Vector2 size, Color color, float rot = 0f)
        {
            var go = new GameObject("DecorBlock");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = RoundedSprite(); img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            rt.localRotation = Quaternion.Euler(0f, 0f, rot);
        }

        private static void SetButtonColor(Button b, Color color)
        {
            if (b == null) return;
            Image img = b.GetComponent<Image>();
            if (img != null) img.color = color;
            ColorBlock c = b.colors;
            c.highlightedColor = Color.Lerp(color, Color.white, 0.35f);
            c.pressedColor = Color.Lerp(color, Color.black, 0.25f);
            b.colors = c;
            Text label = b.GetComponentInChildren<Text>();
            if (label != null)
                label.color = (color == BrainPalette.Yellow || color == BrainPalette.Lime)
                    ? new Color(0.10f, 0.08f, 0.25f) : Color.white;
        }

        /// <summary>Modern glass card (rounded, soft shadow) for the new homepage.</summary>
        private GameObject Card(Transform parent, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject("Card");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = RoundedSprite(); img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.40f);
            shadow.effectDistance = new Vector2(0f, -8f);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private static readonly string[] HomeBlurbs =
        {
            "Reflect the laser to the target", "Find the missing number",
            "Match the colour pattern", "Spell the hidden word",
            "Bend gravity, move the crates", "Power every circuit node",
            "Exact weight on the plates", "Ride the moving platform",
            "Watch, remember, repeat", "Aim the arc, hit the target"
        };

        /// <summary>Polished procedural icon for a puzzle mode (card art).</summary>
        private void ModeIconImage(Transform parent, PuzzleModeType mode, Vector2 pos, float size)
        {
            var go = new GameObject("ModeIcon_" + mode);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = ModeIconFactory.Get(mode);
            img.preserveAspect = true;
            img.raycastTarget = false;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            shadow.effectDistance = new Vector2(0f, -5f);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(size, size);
        }

        private InputField MakeInput(Transform parent, Vector2 pos, Vector2 size,
            string placeholder, bool numeric)
        {
            var go = new GameObject(numeric ? "AgeInput" : "NameInput");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = RoundedSprite(); img.type = Image.Type.Sliced;
            img.color = new Color(1f, 1f, 1f, 0.96f);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Text text = Label(go.transform, "", 34, Vector2.zero,
                new Vector2(size.x - 36f, size.y - 12f), TextAnchor.MiddleLeft,
                new Color(0.08f, 0.06f, 0.30f));
            text.resizeTextForBestFit = false;
            text.raycastTarget = false;
            Text hint = Label(go.transform, placeholder, 30, Vector2.zero,
                new Vector2(size.x - 36f, size.y - 12f), TextAnchor.MiddleLeft,
                new Color(0.45f, 0.45f, 0.60f));
            hint.resizeTextForBestFit = false;
            hint.raycastTarget = false;
            var input = go.AddComponent<InputField>();
            input.textComponent = text;
            input.placeholder = hint;
            input.characterLimit = numeric ? 3 : 24;
            input.contentType = numeric
                ? InputField.ContentType.IntegerNumber : InputField.ContentType.Name;
            input.lineType = InputField.LineType.SingleLine;
            return input;
        }

        /// <summary>Refreshes every animated profile frame from the save
        /// (homepage, profile, leaderboard, level-complete).</summary>
        private void RefreshFrameWidgets()
        {
            if (SaveSystem.Instance == null) return;
            string name = SaveSystem.Instance.HasProfile
                ? SaveSystem.Instance.Data.PlayerName : "?";
            int stars = SaveSystem.Instance.TotalStars;
            if (_menuFrame != null) _menuFrame.SetProfile(name, stars);
            if (_profileFrame != null) _profileFrame.SetProfile(name, stars);
            if (_leaderboardFrame != null) _leaderboardFrame.SetProfile(name, stars);
            if (_completeFrame != null) _completeFrame.SetProfile(name, stars);
            string line = "Lv " + ProfileFrames.PlayerLevel(stars) + "  -  "
                        + ProfileFrames.ProgressText(stars);
            if (_profileFrameLabel != null) _profileFrameLabel.text = line;
            if (_leaderboardFrameLabel != null) _leaderboardFrameLabel.text = line;
        }

        /// <summary>First-launch player profile: name + age required before
        /// the homepage. Also used to edit the profile from Settings.</summary>
        private void BuildProfile()
        {
            GameObject panel = Panel(GameState.Profile, new Color(0.05f, 0.04f, 0.22f, 0.98f));
            for (int i = 0; i < 10; i++)
                DecorBlock(panel.transform, new Vector2(-864f + i * 192f, 532f),
                    new Vector2(184f, 14f), BrainPalette.Cycle(i));
            for (int i = 0; i < ModeCatalog.All.Length; i++)
                ModeIconImage(panel.transform, ModeCatalog.All[i],
                    new Vector2(-720f + i * 160f, -452f), 104f);
            Card(panel.transform, new Vector2(0f, 30f), new Vector2(880f, 760f),
                new Color(0.10f, 0.08f, 0.34f, 0.97f));
            Label(panel.transform, "BRAIN BLOCKS", 66, new Vector2(0f, 330f),
                new Vector2(800f, 84f), TextAnchor.MiddleCenter, BrainPalette.Yellow)
                .fontStyle = FontStyle.Bold;
            Label(panel.transform, "PLAYER PROFILE", 46, new Vector2(0f, 252f),
                new Vector2(800f, 64f), TextAnchor.MiddleCenter, Color.white)
                .fontStyle = FontStyle.Bold;
            Label(panel.transform, "Enter your name and age to start playing",
                27, new Vector2(0f, 196f), new Vector2(800f, 44f),
                TextAnchor.MiddleCenter, BrainPalette.Cyan);
            Label(panel.transform, "YOUR NAME", 28, new Vector2(-300f, 122f),
                new Vector2(260f, 44f), TextAnchor.MiddleLeft, Color.white)
                .fontStyle = FontStyle.Bold;
            _profileNameInput = MakeInput(panel.transform, new Vector2(0f, 62f),
                new Vector2(680f, 76f), "e.g. Ali Muzamil", false);
            Label(panel.transform, "YOUR AGE", 28, new Vector2(-300f, -22f),
                new Vector2(260f, 44f), TextAnchor.MiddleLeft, Color.white)
                .fontStyle = FontStyle.Bold;
            _profileAgeInput = MakeInput(panel.transform, new Vector2(0f, -82f),
                new Vector2(680f, 76f), "e.g. 20", true);
            _profileError = Label(panel.transform, "", 26, new Vector2(0f, -152f),
                new Vector2(800f, 44f), TextAnchor.MiddleCenter, BrainPalette.Red);
            _profileError.fontStyle = FontStyle.Bold;
            MakeButton(panel.transform, "CONFIRM", new Vector2(0f, -232f),
                new Vector2(520f, 88f), ConfirmProfile, 40, BrainPalette.Green);
            // Animated profile frame preview (upgrades with stars).
            _profileFrame = AnimatedProfileFrame.Create(panel.transform,
                new Vector2(655f, 150f), 300f, _font);
            Label(panel.transform, "YOUR PROFILE FRAME", 30, new Vector2(655f, -40f),
                new Vector2(460f, 46f), TextAnchor.MiddleCenter, BrainPalette.Yellow)
                .fontStyle = FontStyle.Bold;
            _profileFrameLabel = Label(panel.transform, "", 25, new Vector2(655f, -92f),
                new Vector2(500f, 76f), TextAnchor.MiddleCenter, Color.white);
            Label(panel.transform,
                "Bronze 0*  -  Silver 30*  -  Gold 90*\nDiamond 180*  -  Legendary 300*",
                23, new Vector2(655f, -168f), new Vector2(500f, 70f),
                TextAnchor.MiddleCenter, BrainPalette.Cyan);
            _profileBackButton = MakeButton(panel.transform, "BACK",
                new Vector2(0f, -322f), new Vector2(320f, 64f), () =>
                {
                    _profileFromSettings = false;
                    ShowState(GameState.Settings);
                }, 28, BrainPalette.Blue);
        }

        private void RefreshProfile()
        {
            if (SaveSystem.Instance == null) return;
            bool has = SaveSystem.Instance.HasProfile;
            if (_profileNameInput != null)
                _profileNameInput.text = has ? SaveSystem.Instance.Data.PlayerName : "";
            if (_profileAgeInput != null)
                _profileAgeInput.text = has ? SaveSystem.Instance.Data.PlayerAge.ToString() : "";
            if (_profileError != null) _profileError.text = "";
            if (_profileBackButton != null)
                _profileBackButton.gameObject.SetActive(_profileFromSettings && has);
            RefreshFrameWidgets();
        }

        private void ConfirmProfile()
        {
            string error = SaveSystem.Instance.SetProfile(
                _profileNameInput != null ? _profileNameInput.text : "",
                _profileAgeInput != null ? _profileAgeInput.text : "");
            if (error != null)
            {
                if (_profileError != null) _profileError.text = error;
                SoundManager.Instance?.PlayFail();
                return; // stay on profile until name + age are valid
            }
            SoundManager.Instance?.PlaySuccess();
            bool backToSettings = _profileFromSettings;
            _profileFromSettings = false;
            ShowState(backToSettings ? GameState.Settings : GameState.MainMenu);
        }

        private void BuildMainMenu()
        {
            // Modern homepage: left hero panel + right grid of 10 colourful
            // mode preview cards (one per game, each in its own pure theme
            // colour). Clean typography, no logo, no footer, no overlap.
            GameObject panel = Panel(GameState.MainMenu, new Color(0.05f, 0.04f, 0.22f, 0.94f));

            // Soft oversized colour blocks behind everything (depth, modern).
            DecorBlock(panel.transform, new Vector2(-850f, 430f), new Vector2(360f, 360f),
                new Color(0.55f, 0f, 1f, 0.30f), 18f);
            DecorBlock(panel.transform, new Vector2(870f, -430f), new Vector2(400f, 400f),
                new Color(0f, 0.80f, 1f, 0.25f), -14f);
            DecorBlock(panel.transform, new Vector2(880f, 450f), new Vector2(260f, 260f),
                new Color(1f, 0.12f, 0.62f, 0.25f), 24f);
            // Thin rainbow line across the very top (all 10 mode colours).
            for (int i = 0; i < 10; i++)
                DecorBlock(panel.transform, new Vector2(-864f + i * 192f, 532f),
                    new Vector2(184f, 14f), BrainPalette.Cycle(i));

            // ---- Left hero panel ----
            Card(panel.transform, new Vector2(-635f, -6f), new Vector2(590f, 972f),
                new Color(0.10f, 0.08f, 0.34f, 0.92f));
            for (int i = 0; i < 10; i++) // colour ticks on the hero card
                DecorBlock(panel.transform, new Vector2(-872f + i * 53f, 452f),
                    new Vector2(44f, 16f), BrainPalette.Cycle(i));
            Label(panel.transform, "BRAIN", 96, new Vector2(-635f, 372f),
                new Vector2(540f, 116f), TextAnchor.MiddleCenter, Color.white)
                .fontStyle = FontStyle.Bold;
            Label(panel.transform, "BLOCKS", 96, new Vector2(-635f, 272f),
                new Vector2(540f, 116f), TextAnchor.MiddleCenter, BrainPalette.Yellow)
                .fontStyle = FontStyle.Bold;
            Label(panel.transform, "10 puzzle games  -  physics  -  lasers  -  AI",
                25, new Vector2(-635f, 196f), new Vector2(540f, 40f),
                TextAnchor.MiddleCenter, BrainPalette.Cyan);
            Card(panel.transform, new Vector2(-635f, 138f), new Vector2(500f, 54f),
                new Color(1f, 1f, 1f, 0.10f));
            _menuCoins = Label(panel.transform, "", 27, new Vector2(-635f, 138f),
                new Vector2(500f, 48f), TextAnchor.MiddleCenter, Color.white);

            _menuFrame = AnimatedProfileFrame.Create(panel.transform,
                new Vector2(-852f, 92f), 84f, _font);
            _menuPlayer = Label(panel.transform, "", 25, new Vector2(-590f, 92f),
                new Vector2(430f, 56f), TextAnchor.MiddleLeft, BrainPalette.Lime);
            _menuPlayer.fontStyle = FontStyle.Bold;
            MakeButton(panel.transform, "PLAY", new Vector2(-635f, 24f),
                new Vector2(500f, 92f), () => ShowState(GameState.ModeSelect),
                48, BrainPalette.Green);
            // Continue an unfinished level (hidden until progress exists).
            _continueButton = MakeButton(panel.transform, "CONTINUE",
                new Vector2(-635f, -52f), new Vector2(500f, 66f),
                ContinueInProgress, 28, BrainPalette.Orange);
            _continueText = _continueButton.GetComponentInChildren<Text>();
            MakeButton(panel.transform, "LEADERBOARD", new Vector2(-765f, -128f),
                new Vector2(240f, 72f), () => ShowState(GameState.Leaderboard),
                24, BrainPalette.Pink);
            MakeButton(panel.transform, "SETTINGS", new Vector2(-505f, -128f),
                new Vector2(240f, 72f), () =>
                {
                    _settingsFromPause = false;
                    ShowState(GameState.Settings);
                }, 26, BrainPalette.Blue);
            MakeButton(panel.transform, "MODE: RELAX / TIME ATTACK",
                new Vector2(-635f, -214f), new Vector2(500f, 66f), () =>
                {
                    _selectedMode = _selectedMode == GameMode.Relax
                        ? GameMode.TimeAttack : GameMode.Relax;
                    if (_menuModeLabel != null) _menuModeLabel.text = "Mode: " + _selectedMode;
                }, 23, BrainPalette.Purple);
            _menuModeLabel = Label(panel.transform, "Mode: Relax", 25,
                new Vector2(-635f, -272f), new Vector2(500f, 38f),
                TextAnchor.MiddleCenter, BrainPalette.Lime);
            MakeButton(panel.transform, "SHORTCUTS (F2)", new Vector2(-765f, -348f),
                new Vector2(240f, 62f), () => ShowHelp(true), 21, BrainPalette.Teal);
            MakeButton(panel.transform, "QUIT", new Vector2(-505f, -348f),
                new Vector2(240f, 62f), () => ShowQuitConfirmation(false),
                26, BrainPalette.Red);
            Label(panel.transform, "Pick a game card, or press PLAY",
                23, new Vector2(-635f, -428f), new Vector2(540f, 38f),
                TextAnchor.MiddleCenter, new Color(0.80f, 0.85f, 1f));

            // ---- Right: 10 mode preview cards (2 columns x 5 rows) ----
            Label(panel.transform, "CHOOSE YOUR GAME", 44, new Vector2(315f, 452f),
                new Vector2(1200f, 60f), TextAnchor.MiddleLeft, Color.white)
                .fontStyle = FontStyle.Bold;
            Label(panel.transform, "Every game has its own colours, levels and stars",
                24, new Vector2(315f, 408f), new Vector2(1200f, 38f),
                TextAnchor.MiddleLeft, BrainPalette.Cyan);
            _homeCardStars.Clear();
            for (int i = 0; i < ModeCatalog.All.Length; i++)
            {
                PuzzleModeType mode = ModeCatalog.All[i];
                int col = i % 2, row = i / 2;
                Vector2 pos = new Vector2(col == 0 ? 12f : 618f, 318f - row * 142f);
                Color accent = ModeCatalog.Accent(mode);
                Button card = MakeButton(panel.transform, "", pos,
                    new Vector2(586f, 128f), () =>
                    {
                        _selectedPuzzleMode = mode;
                        ShowState(mode == PuzzleModeType.LaserMirrors
                            ? GameState.LevelSelect : GameState.ModeLevelSelect);
                    }, 24, new Color(0.13f, 0.11f, 0.40f, 0.96f));
                // Accent bar + icon block in the mode's pure colour.
                DecorBlock(card.transform, new Vector2(-281f, 0f),
                    new Vector2(16f, 104f), accent);
                ModeIconImage(card.transform, mode, new Vector2(-216f, 0f), 104f);
                DecorBlock(card.transform, new Vector2(0f, 58f),
                    new Vector2(540f, 8f), accent); // glossy top accent line
                string name = ModeCatalog.DisplayName(mode);
                int dot = name.IndexOf(". ");
                if (dot >= 0) name = name.Substring(dot + 2);
                Label(card.transform, name, 32, new Vector2(28f, 30f),
                    new Vector2(380f, 46f), TextAnchor.MiddleLeft, Color.white)
                    .fontStyle = FontStyle.Bold;
                Label(card.transform, HomeBlurbs[i], 22, new Vector2(28f, -24f),
                    new Vector2(380f, 42f), TextAnchor.MiddleLeft,
                    new Color(0.82f, 0.86f, 1f));
                Text stars = Label(card.transform, "", 24, new Vector2(228f, 30f),
                    new Vector2(118f, 42f), TextAnchor.MiddleRight, BrainPalette.Yellow);
                stars.fontStyle = FontStyle.Bold;
                Label(card.transform, "10 levels", 20, new Vector2(228f, -24f),
                    new Vector2(118f, 38f), TextAnchor.MiddleRight,
                    ModeCatalog.Secondary(mode));
                _homeCardStars.Add(stars);
            }
            Card(panel.transform, new Vector2(315f, -432f), new Vector2(1192f, 72f),
                new Color(1f, 1f, 1f, 0.08f));
            Label(panel.transform,
                "Daily challenge  -  NOVA voice hints  -  auto-save resume  -  Esc pause  -  F2 shortcuts",
                23, new Vector2(315f, -432f), new Vector2(1160f, 44f),
                TextAnchor.MiddleCenter, Color.white);
        }

        /// <summary>Refreshes homepage stars + Continue button from the save.</summary>
        private void RefreshHome()
        {
            if (SaveSystem.Instance == null) return;
            for (int i = 0; i < _homeCardStars.Count && i < ModeCatalog.All.Length; i++)
            {
                PuzzleModeType mode = ModeCatalog.All[i];
                int max = mode == PuzzleModeType.LaserMirrors
                    ? LevelGenerator.CampaignLevelCount * 3
                    : ModeCatalog.LevelsPerMode * 3;
                _homeCardStars[i].text = SaveSystem.Instance.ModeStars(mode) + "/" + max + " *";
            }
            if (_menuPlayer != null)
                _menuPlayer.text = SaveSystem.Instance.HasProfile
                    ? SaveSystem.Instance.Data.PlayerName
                      + "  (Age " + SaveSystem.Instance.Data.PlayerAge + ")\nLv "
                      + ProfileFrames.PlayerLevel(SaveSystem.Instance.TotalStars)
                      + "  -  " + ProfileFrames.Name(SaveSystem.Instance.CurrentFrameTier)
                      + " frame" : "";
            RefreshFrameWidgets();
            InProgressState ip = SaveSystem.Instance.Data.InProgress;
            bool has = ip != null && ip.Has;
            if (_continueButton != null) _continueButton.gameObject.SetActive(has);
            if (has && _continueText != null)
                _continueText.text = "CONTINUE: " + ip.Title;
        }


        private readonly List<Button> _levelButtons = new List<Button>();


        // ---- 10 puzzle modes ---------------------------------------------
        private void BuildModeSelect()
        {
            // Professional mode gallery: same polished cards/icons as homepage.
            GameObject panel = Panel(GameState.ModeSelect, new Color(0.05f, 0.04f, 0.22f, 0.97f));
            for (int i = 0; i < 10; i++)
                DecorBlock(panel.transform, new Vector2(-864f + i * 192f, 532f),
                    new Vector2(184f, 14f), BrainPalette.Cycle(i));
            Label(panel.transform, "CHOOSE YOUR GAME", 58, new Vector2(0f, 462f),
                new Vector2(1100f, 80f), TextAnchor.MiddleCenter, Color.white)
                .fontStyle = FontStyle.Bold;
            Label(panel.transform, "10 puzzle games - each with its own colours, icon, levels and stars",
                25, new Vector2(0f, 410f), new Vector2(1400f, 40f),
                TextAnchor.MiddleCenter, BrainPalette.Cyan);
            _modeCardStars.Clear();
            for (int i = 0; i < ModeCatalog.All.Length; i++)
            {
                PuzzleModeType mode = ModeCatalog.All[i];
                int col = i % 2, row = i / 2;
                Vector2 pos = new Vector2(col == 0 ? -455f : 455f, 318f - row * 140f);
                Color accent = ModeCatalog.Accent(mode);
                Button card = MakeButton(panel.transform, "", pos,
                    new Vector2(860f, 124f), () =>
                    {
                        _selectedPuzzleMode = mode;
                        ShowState(mode == PuzzleModeType.LaserMirrors
                            ? GameState.LevelSelect : GameState.ModeLevelSelect);
                    }, 24, new Color(0.13f, 0.11f, 0.40f, 0.96f));
                DecorBlock(card.transform, new Vector2(-414f, 0f),
                    new Vector2(16f, 100f), accent);
                ModeIconImage(card.transform, mode, new Vector2(-338f, 0f), 104f);
                DecorBlock(card.transform, new Vector2(0f, 56f),
                    new Vector2(800f, 8f), accent);
                string name = ModeCatalog.DisplayName(mode);
                Label(card.transform, name, 33, new Vector2(20f, 30f),
                    new Vector2(560f, 46f), TextAnchor.MiddleLeft, Color.white)
                    .fontStyle = FontStyle.Bold;
                Label(card.transform, HomeBlurbs[i], 23, new Vector2(20f, -24f),
                    new Vector2(560f, 42f), TextAnchor.MiddleLeft,
                    new Color(0.82f, 0.86f, 1f));
                Text stars = Label(card.transform, "", 25, new Vector2(330f, 30f),
                    new Vector2(170f, 42f), TextAnchor.MiddleRight, BrainPalette.Yellow);
                stars.fontStyle = FontStyle.Bold;
                Label(card.transform, mode == PuzzleModeType.LaserMirrors
                        ? "50 levels" : "10 levels", 21, new Vector2(330f, -24f),
                    new Vector2(170f, 38f), TextAnchor.MiddleRight,
                    ModeCatalog.Secondary(mode));
                _modeButtons.Add(card);
                _modeCardStars.Add(stars);
            }
            MakeButton(panel.transform, "BACK", new Vector2(0f, -452f),
                new Vector2(320f, 66f), () => ShowState(GameState.MainMenu),
                28, BrainPalette.Red);
        }

        private void RefreshModeButtons()
        {
            for (int i = 0; i < _modeCardStars.Count && i < ModeCatalog.All.Length; i++)
            {
                PuzzleModeType mode = ModeCatalog.All[i];
                int max = mode == PuzzleModeType.LaserMirrors
                    ? LevelGenerator.CampaignLevelCount * 3
                    : ModeCatalog.LevelsPerMode * 3;
                _modeCardStars[i].text = SaveSystem.Instance.ModeStars(mode)
                    + "/" + max + " *";
            }
        }

        private void BuildModeLevelSelect()
        {
            GameObject panel = Panel(GameState.ModeLevelSelect, new Color(0.07f, 0.05f, 0.28f, 0.97f));
            _modeLevelTitle = Label(panel.transform, "", 60, new Vector2(0f, 450f), new Vector2(1200f, 86f));
            _modeLevelDesc = Label(panel.transform, "", 26, new Vector2(0f, 378f), new Vector2(1400f, 62f));
            for (int i = 1; i <= ModeCatalog.LevelsPerMode; i++)
            {
                int level = i;
                int col = (i - 1) % 5, row = (i - 1) / 5;
                Vector2 pos = new Vector2(-560f + col * 280f, 230f - row * 220f);
                Button b = MakeButton(panel.transform, i.ToString(), pos,
                    new Vector2(240f, 170f),
                    () => PlayModeLevel(_selectedPuzzleMode, level), 44);
                _modeLevelButtons.Add(b);
            }
            MakeButton(panel.transform, "BACK TO MODES", new Vector2(0f, -320f), new Vector2(420f, 70f),
                () => ShowState(GameState.ModeSelect));
            MakeButton(panel.transform, "MAIN MENU", new Vector2(0f, -410f), new Vector2(340f, 62f),
                () => ShowState(GameState.MainMenu));
        }

        private void RefreshModeLevelButtons()
        {
            _modeLevelTitle.text = ModeCatalog.DisplayName(_selectedPuzzleMode);
            _modeLevelDesc.text = ModeCatalog.Description(_selectedPuzzleMode)
                + "\nStars " + SaveSystem.Instance.ModeStars(_selectedPuzzleMode)
                + "/" + (ModeCatalog.LevelsPerMode * 3)
                + "  -  complete a level to unlock the next";
            for (int i = 0; i < _modeLevelButtons.Count; i++)
            {
                LevelProgress p = SaveSystem.Instance.GetModeLevelProgress(
                    _selectedPuzzleMode, i + 1);
                bool unlocked = SaveSystem.Instance.IsModeLevelUnlocked(
                    _selectedPuzzleMode, i + 1);
                _modeLevelButtons[i].interactable = unlocked;
                SetButtonColor(_modeLevelButtons[i], unlocked
                    ? ModeCatalog.TileColor(_selectedPuzzleMode, i)
                    : new Color(0.35f, 0.35f, 0.45f));
                Text label = _modeLevelButtons[i].GetComponentInChildren<Text>();
                if (label != null && p != null)
                    label.text = (i + 1) + (p.Stars > 0 ? "\n" + new string('*', p.Stars) : "")
                        + (unlocked ? "" : "\nLOCKED");
            }
        }

        private void BuildLevelSelect()
        {
            GameObject panel = Panel(GameState.LevelSelect, new Color(0.07f, 0.05f, 0.28f, 0.97f));
            Label(panel.transform, "SELECT LEVEL", 64, new Vector2(0f, 460f), new Vector2(900f, 90f));
            Label(panel.transform, "Only Level 1 is open at first - complete a level to unlock the next",
                27, new Vector2(0f, 405f), new Vector2(1400f, 44f));
            for (int i = 1; i <= LevelGenerator.CampaignLevelCount; i++)
            {
                int index = i;
                int col = (i - 1) % 10;
                int row = (i - 1) / 10;
                Vector2 pos = new Vector2(-675f + col * 150f, 320f - row * 120f);
                Button b = MakeButton(panel.transform, i.ToString(), pos, new Vector2(128f, 96f),
                    () => PlayLevel(index), 34);
                _levelButtons.Add(b);
            }
            MakeButton(panel.transform, "AI PROCEDURAL LEVEL", new Vector2(-260f, -360f), new Vector2(480f, 72f),
                () =>
                {
                    SaveSystem.Instance?.ClearInProgress();
                    PuzzleManager.Instance.StartProcedural(Random.Range(1, 100000), _selectedMode);
                    _hudLevel.text = PuzzleManager.Instance.CurrentLevel.Title + "\n"
                                   + PuzzleManager.Instance.CurrentLevel.Brief;
                    _hintText.text = "";
                    ShowState(GameState.Playing);
                    ShowLevelLoading(PuzzleManager.Instance.CurrentLevel.Title, false);
                }, 28);
            MakeButton(panel.transform, "BACK", new Vector2(260f, -360f), new Vector2(300f, 72f),
                () => ShowState(GameState.MainMenu));
        }

        private void RefreshLevelButtons()
        {
            for (int i = 0; i < _levelButtons.Count; i++)
            {
                LevelProgress p = SaveSystem.Instance.GetProgress(i + 1);
                bool unlocked = SaveSystem.Instance.IsLevelUnlocked(i + 1);
                _levelButtons[i].interactable = unlocked;
                SetButtonColor(_levelButtons[i], unlocked
                    ? BrainPalette.Cycle(i) : new Color(0.35f, 0.35f, 0.45f));
                Text label = _levelButtons[i].GetComponentInChildren<Text>();
                if (label != null && p != null)
                {
                    label.fontSize = unlocked ? 34 : 21;
                    label.text = (i + 1)
                        + (p.Stars > 0 ? "\n" + new string('*', p.Stars) : "")
                        + (unlocked ? "" : "\nLOCKED");
                }
            }
        }

        private void BuildSettings()
        {
            GameObject panel = Panel(GameState.Settings, new Color(0.07f, 0.05f, 0.28f, 0.97f));
            Label(panel.transform, "SETTINGS", 64, new Vector2(0f, 450f), new Vector2(900f, 90f));
            _settingsInfo = Label(panel.transform, "", 24, new Vector2(0f, 378f), new Vector2(1500f, 64f));

            // --- Background music: On/Off toggle + volume slider ---------
            Label(panel.transform, "BACKGROUND MUSIC", 30, new Vector2(-520f, 305f),
                new Vector2(300f, 50f), TextAnchor.MiddleLeft);
            Button musicToggle = MakeButton(panel.transform, "MUSIC: ON",
                new Vector2(-150f, 305f), new Vector2(260f, 62f), () =>
                {
                    bool on = !SaveSystem.Instance.Data.MusicEnabled;
                    SoundManager.Instance?.SetMusicEnabled(on); // saves + stops/starts music
                    RefreshSettingsInfo();
                }, 28);
            _musicToggleText = musicToggle.GetComponentInChildren<Text>();
            _musicSlider = MakeSlider(panel.transform, new Vector2(220f, 305f),
                new Vector2(460f, 44f), value =>
                {
                    if (_refreshingSettings) return;
                    SoundManager.Instance?.SetMusicVolume(value); // saves + applies live
                    RefreshSettingsInfo();
                });
            _musicVolumeText = Label(panel.transform, "", 28, new Vector2(540f, 305f),
                new Vector2(140f, 50f));

            // --- Sound effects: On/Off toggle + volume slider ------------
            Label(panel.transform, "SOUND EFFECTS", 30, new Vector2(-520f, 230f),
                new Vector2(300f, 50f), TextAnchor.MiddleLeft);
            Button sfxToggle = MakeButton(panel.transform, "SFX: ON",
                new Vector2(-150f, 230f), new Vector2(260f, 62f), () =>
                {
                    bool on = !SaveSystem.Instance.Data.SfxEnabled;
                    SoundManager.Instance?.SetSfxEnabled(on); // saves + mutes/unmutes SFX
                    RefreshSettingsInfo();
                }, 28);
            _sfxToggleText = sfxToggle.GetComponentInChildren<Text>();
            _sfxSlider = MakeSlider(panel.transform, new Vector2(220f, 230f),
                new Vector2(460f, 44f), value =>
                {
                    if (_refreshingSettings) return;
                    SoundManager.Instance?.SetSfxVolume(value); // saves + applies live
                    RefreshSettingsInfo();
                });
            _sfxVolumeText = Label(panel.transform, "", 28, new Vector2(540f, 230f),
                new Vector2(140f, 50f));

            // --- Click tunes: On/Off toggle (buttons + gameplay clicks) --
            Label(panel.transform, "CLICK TUNES", 30, new Vector2(-520f, 155f),
                new Vector2(300f, 50f), TextAnchor.MiddleLeft);
            Button tunesToggle = MakeButton(panel.transform, "TUNES: ON",
                new Vector2(-150f, 155f), new Vector2(260f, 62f), () =>
                {
                    bool on = !SaveSystem.Instance.Data.TunesEnabled;
                    SoundManager.Instance?.SetTunesEnabled(on); // saves immediately
                    // Turning ON: button tune was muted, so confirm audibly now.
                    if (on) SoundManager.Instance?.PlayClick();
                    RefreshSettingsInfo();
                }, 28);
            _tunesToggleText = tunesToggle.GetComponentInChildren<Text>();
            Label(panel.transform, "Tune on every button + gameplay click", 24,
                new Vector2(330f, 155f), new Vector2(620f, 50f), TextAnchor.MiddleLeft);

            // --- Female voice assistant: On/Off toggle -------------------
            Label(panel.transform, "VOICE ASSISTANT", 30, new Vector2(-520f, 80f),
                new Vector2(300f, 50f), TextAnchor.MiddleLeft);
            Button voiceToggle = MakeButton(panel.transform, "VOICE: ON",
                new Vector2(-150f, 80f), new Vector2(260f, 62f), () =>
                {
                    bool on = !SaveSystem.Instance.Data.VoiceEnabled;
                    SoundManager.Instance?.SetVoiceEnabled(on); // saves immediately
                    RefreshSettingsInfo();
                    if (on) VoiceAssistant.Instance?.Speak("Voice assistant on.", VoiceKind.Info);
                }, 28);
            _voiceToggleText = voiceToggle.GetComponentInChildren<Text>();
            Label(panel.transform, "Female voice: wrong / win / tips", 24,
                new Vector2(330f, 80f), new Vector2(620f, 50f), TextAnchor.MiddleLeft);

            // --- Graphics: HD / Full HD / 4K + quality + fullscreen -------
            Label(panel.transform, "GRAPHICS", 30, new Vector2(-520f, 5f),
                new Vector2(300f, 50f), TextAnchor.MiddleLeft);
            Button resButton = MakeButton(panel.transform, "Full HD 1920x1080",
                new Vector2(-60f, 5f), new Vector2(320f, 62f), () =>
                {
                    // Cycle HD -> Full HD -> QHD -> 4K
                    var opts = new[] { (1280, 720, "HD"), (1920, 1080, "Full HD"),
                        (2560, 1440, "QHD"), (3840, 2160, "4K") };
                    SaveData d = SaveSystem.Instance.Data;
                    int i = System.Array.FindIndex(opts, o => o.Item1 == d.ResolutionWidth);
                    var next = opts[(i + 1) % opts.Length];
                    d.ResolutionWidth = next.Item1; d.ResolutionHeight = next.Item2;
                    SaveSystem.Instance.Save();
                    GameBootstrap.ApplyDisplaySettings();
                    RefreshSettingsInfo();
                }, 26);
            _resolutionText = resButton.GetComponentInChildren<Text>();
            Button qualityButton = MakeButton(panel.transform, "QUALITY: ULTRA",
                new Vector2(290f, 5f), new Vector2(320f, 62f), () =>
                {
                    SaveData d = SaveSystem.Instance.Data;
                    d.QualityLevel = (d.QualityLevel + 1) % 4; // Low/Medium/High/Ultra
                    SaveSystem.Instance.Save();
                    GameBootstrap.ApplyDisplaySettings();
                    RefreshSettingsInfo();
                }, 26);
            _qualityText = qualityButton.GetComponentInChildren<Text>();
            Button fsButton = MakeButton(panel.transform, "FULLSCREEN: ON",
                new Vector2(610f, 5f), new Vector2(280f, 62f), () =>
                {
                    SaveData d = SaveSystem.Instance.Data;
                    d.Fullscreen = !d.Fullscreen;
                    SaveSystem.Instance.Save();
                    GameBootstrap.ApplyDisplaySettings();
                    RefreshSettingsInfo();
                }, 24);
            _fullscreenText = fsButton.GetComponentInChildren<Text>();

            MakeButton(panel.transform, "EDIT PROFILE", new Vector2(-675f, -70f), new Vector2(360f, 60f), () =>
            {
                _profileFromSettings = true;
                ShowState(GameState.Profile);
            }, 26, BrainPalette.Green);
            MakeButton(panel.transform, "BLOOM ON/OFF", new Vector2(-225f, -70f), new Vector2(360f, 60f), () =>
            {
                SaveSystem.Instance.Data.BloomEnabled = !SaveSystem.Instance.Data.BloomEnabled;
                SaveSystem.Instance.Save();
                GameBootstrap.ApplyPostProcessing();
                RefreshSettingsInfo();
            }, 26);
            MakeButton(panel.transform, "ADVANCED (F1)", new Vector2(675f, -70f), new Vector2(360f, 60f), () =>
            {
                AdvancedHub.ShowPanel = true;
            }, 24, BrainPalette.Purple);
            MakeButton(panel.transform, "RESET SAVE", new Vector2(225f, -70f), new Vector2(360f, 60f), () =>
            {
                SaveSystem.Instance.ResetAll();
                SoundManager.Instance?.ApplyVolumes(); // defaults: music/SFX/tunes on again
                GameBootstrap.ApplyPostProcessing();
                RefreshSettingsInfo();
                _profileFromSettings = false;
                ShowState(GameState.Profile); // profile cleared: ask again
            }, 26);

            Label(panel.transform, "SKINS (click to buy / equip)", 34, new Vector2(0f, -145f), new Vector2(900f, 50f));
            for (int i = 0; i < SkinCatalog.All.Length; i++)
            {
                SkinDefinition skin = SkinCatalog.All[i];
                Vector2 pos = new Vector2(-625f + i * 250f, -245f);
                MakeButton(panel.transform, skin.DisplayName + "\n" + skin.PriceCoins + " coins",
                    pos, new Vector2(230f, 96f), () =>
                    {
                        if (SaveSystem.Instance.TryBuySkin(skin))
                        {
                            SoundManager.Instance?.PlaySuccess();
                            if (PuzzleManager.Instance.CurrentLevel != null)
                                PuzzleManager.Instance.RestartLevel();
                        }
                        else SoundManager.Instance?.PlayFail();
                        RefreshSettingsInfo();
                    }, 24, skin.Accent);
            }
            MakeButton(panel.transform, "BACK", new Vector2(0f, -375f), new Vector2(300f, 72f),
                () => ShowState(_settingsFromPause ? GameState.Paused : GameState.MainMenu));
        }

        /// <summary>Code-built uGUI volume slider (background, fill, handle).</summary>
        private Slider MakeSlider(Transform parent, Vector2 pos, Vector2 size,
            UnityEngine.Events.UnityAction<float> onChanged)
        {
            Color accent = SkinCatalog.Find(SaveSystem.Instance != null
                ? SaveSystem.Instance.Data.SelectedSkinId : "skin_cyan").Accent;

            var go = new GameObject("VolumeSlider");
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            // Track background
            var bg = new GameObject("Background");
            bg.transform.SetParent(go.transform, false);
            Image bgImg = bg.AddComponent<Image>();
            bgImg.color = new Color(0.15f, 0.12f, 0.45f, 0.95f);
            RectTransform bgRt = bg.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.35f);
            bgRt.anchorMax = new Vector2(1f, 0.65f);
            bgRt.offsetMin = bgRt.offsetMax = Vector2.zero;

            // Fill area + fill (coloured portion left of the handle)
            var fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(go.transform, false);
            RectTransform faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.35f);
            faRt.anchorMax = new Vector2(1f, 0.65f);
            faRt.offsetMin = new Vector2(6f, 0f);
            faRt.offsetMax = new Vector2(-6f, 0f);
            var fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            Image fillImg = fill.AddComponent<Image>();
            fillImg.color = accent;
            RectTransform fillRt = fill.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(1f, 1f);
            fillRt.offsetMin = fillRt.offsetMax = Vector2.zero;

            // Handle slide area + handle knob
            var handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(go.transform, false);
            RectTransform haRt = handleArea.AddComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(14f, 0f);
            haRt.offsetMax = new Vector2(-14f, 0f);
            var handle = new GameObject("Handle");
            handle.transform.SetParent(handleArea.transform, false);
            Image handleImg = handle.AddComponent<Image>();
            handleImg.color = BrainPalette.Yellow;
            RectTransform handleRt = handle.GetComponent<RectTransform>();
            handleRt.sizeDelta = new Vector2(28f, 0f);
            handleRt.anchorMin = new Vector2(0f, 0f);
            handleRt.anchorMax = new Vector2(0f, 1f);

            Slider slider = go.AddComponent<Slider>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.targetGraphic = handleImg;
            slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        private void RefreshSettingsInfo()
        {
            if (_settingsInfo == null || SaveSystem.Instance == null) return;
            SaveData d = SaveSystem.Instance.Data;
            _refreshingSettings = true; // setting slider values must not re-save
            if (_musicToggleText != null)
                _musicToggleText.text = "MUSIC: " + (d.MusicEnabled ? "ON" : "OFF");
            if (_sfxToggleText != null)
                _sfxToggleText.text = "SFX: " + (d.SfxEnabled ? "ON" : "OFF");
            if (_voiceToggleText != null)
                _voiceToggleText.text = "VOICE: " + (d.VoiceEnabled ? "ON" : "OFF");
            if (_tunesToggleText != null)
                _tunesToggleText.text = "TUNES: " + (d.TunesEnabled ? "ON" : "OFF");
            if (_musicSlider != null)
            {
                _musicSlider.value = Mathf.Clamp01(d.MusicVolume);
                _musicSlider.interactable = d.MusicEnabled;
            }
            if (_sfxSlider != null)
            {
                _sfxSlider.value = Mathf.Clamp01(d.SfxVolume);
                _sfxSlider.interactable = d.SfxEnabled;
            }
            _refreshingSettings = false;
            if (_musicVolumeText != null)
                _musicVolumeText.text = Mathf.RoundToInt(Mathf.Clamp01(d.MusicVolume) * 100) + "%";
            if (_sfxVolumeText != null)
                _sfxVolumeText.text = Mathf.RoundToInt(Mathf.Clamp01(d.SfxVolume) * 100) + "%";
            if (_resolutionText != null)
                _resolutionText.text = (d.ResolutionWidth >= 3840 ? "4K " :
                    d.ResolutionWidth >= 2560 ? "QHD " :
                    d.ResolutionWidth >= 1920 ? "Full HD " : "HD ")
                    + d.ResolutionWidth + "x" + d.ResolutionHeight;
            if (_qualityText != null)
                _qualityText.text = "QUALITY: " + new[] { "LOW", "MEDIUM", "HIGH", "ULTRA" }
                    [Mathf.Clamp(d.QualityLevel, 0, 3)];
            if (_fullscreenText != null)
                _fullscreenText.text = "FULLSCREEN: " + (d.Fullscreen ? "ON" : "OFF");
            _settingsInfo.text = "Music " + (d.MusicEnabled ? "ON" : "OFF") + " "
                + Mathf.RoundToInt(d.MusicVolume * 100) + "%   |   SFX "
                + (d.SfxEnabled ? "ON" : "OFF") + " "
                + Mathf.RoundToInt(d.SfxVolume * 100) + "%   |   Tunes " + (d.TunesEnabled ? "ON" : "OFF")
                + "   |   Voice " + (d.VoiceEnabled ? "ON" : "OFF")
                + "\nBloom " + (d.BloomEnabled ? "ON" : "OFF")
                + "   |   Coins " + d.Coins
                + "   |   Skin " + SkinCatalog.Find(d.SelectedSkinId).DisplayName
                + "   |   AI difficulty " + d.AdaptiveDifficultyLevel + "/10";
        }

        private void BuildLeaderboard()
        {
            GameObject panel = Panel(GameState.Leaderboard, new Color(0.07f, 0.05f, 0.28f, 0.97f));
            _leaderboardTitle = Label(panel.transform, "LEADERBOARD", 64, new Vector2(0f, 450f), new Vector2(900f, 90f));
            _leaderboardFrame = AnimatedProfileFrame.Create(panel.transform,
                new Vector2(-720f, 270f), 240f, _font);
            _leaderboardFrameLabel = Label(panel.transform, "", 25,
                new Vector2(-720f, 92f), new Vector2(420f, 84f),
                TextAnchor.MiddleCenter, BrainPalette.Yellow);
            _leaderboardFrameLabel.fontStyle = FontStyle.Bold;
            _leaderboardText = Label(panel.transform, "", 27, new Vector2(190f, 40f),
                new Vector2(1150f, 620f), TextAnchor.UpperCenter);
            MakeButton(panel.transform, "BACK", new Vector2(0f, -420f), new Vector2(300f, 72f),
                () => ShowState(GameState.MainMenu));
        }

        private void RefreshLeaderboard()
        {
            if (_leaderboardTitle != null)
                _leaderboardTitle.text = SaveSystem.Instance.HasProfile
                    ? "LEADERBOARD - " + SaveSystem.Instance.Data.PlayerName : "LEADERBOARD";
            var lines = new List<string> { "Best runs on this PC (stars / coins / date)", "" };
            foreach (LeaderboardEntry e in SaveSystem.Instance.Data.Leaderboard)
                lines.Add("[" + ProfileFrames.Name(ProfileFrames.TierForStars(
                        Mathf.Max(e.TotalStars,
                            ProfileFrames.StarThresholds[Mathf.Clamp(e.FrameTier, 0, 4)])))
                    + "] " + e.PlayerName + "   |   " + e.TotalStars + " stars   |   "
                    + e.Coins + " coins   |   " + e.DateIso);
            if (SaveSystem.Instance.Data.Leaderboard.Count == 0)
                lines.Add("No completed levels yet. Be the first.");
            _leaderboardText.text = string.Join("\n", lines);
            RefreshFrameWidgets();
        }

        private void BuildHud()
        {
            _hudRoot = new GameObject("HUD");
            _hudRoot.transform.SetParent(_canvas.transform, false);
            _hudRoot.AddComponent<CanvasGroup>();
            RectTransform rt = _hudRoot.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

            Card(_hudRoot.transform, new Vector2(0f, 492f), new Vector2(380f, 78f),
                new Color(0.07f, 0.05f, 0.30f, 0.88f));
            Card(_hudRoot.transform, new Vector2(-590f, 452f), new Vector2(700f, 128f),
                new Color(0.07f, 0.05f, 0.30f, 0.82f));
            Card(_hudRoot.transform, new Vector2(610f, 452f), new Vector2(660f, 128f),
                new Color(0.07f, 0.05f, 0.30f, 0.82f));
            Card(_hudRoot.transform, new Vector2(0f, -428f), new Vector2(1540f, 84f),
                new Color(0.07f, 0.05f, 0.30f, 0.82f));
            GameObject strip = Card(_hudRoot.transform, new Vector2(0f, 532f),
                new Vector2(1920f, 14f), BrainPalette.Teal);
            _hudAccentStrip = strip.GetComponent<Image>();
            _hudTimer = Label(_hudRoot.transform, "00:00", 48, new Vector2(0f, 492f), new Vector2(360f, 62f));
            _hudTimer.fontStyle = FontStyle.Bold;
            _hudLevel = Label(_hudRoot.transform, "", 25, new Vector2(-590f, 438f),
                new Vector2(680f, 104f), TextAnchor.UpperLeft);
            _hudObjectives = Label(_hudRoot.transform, "", 25, new Vector2(610f, 398f),
                new Vector2(640f, 118f), TextAnchor.UpperRight);
            _hudCoins = Label(_hudRoot.transform, "", 26, new Vector2(610f, 492f),
                new Vector2(640f, 44f), TextAnchor.MiddleRight);
            _hintText = Label(_hudRoot.transform, "", 27, new Vector2(0f, -428f),
                new Vector2(1500f, 72f), TextAnchor.MiddleCenter,
                BrainPalette.Yellow); // bright yellow hint text

            MakeButton(_hudRoot.transform, "HINT (H)", new Vector2(-800f, -495f), new Vector2(220f, 58f),
                () => AIAssistant.Instance?.GiveHint(), 26, BrainPalette.Green);
            MakeButton(_hudRoot.transform, "RESET (R)", new Vector2(-560f, -495f), new Vector2(220f, 58f),
                RestartCurrentLevel, 26, BrainPalette.Orange);
            MakeButton(_hudRoot.transform, "PAUSE", new Vector2(800f, -495f), new Vector2(220f, 58f),
                () => TogglePause(), 26, BrainPalette.Red);
        }

        private void BuildPause()
        {
            // Professional pause menu: Resume / Restart / Settings / Home / Quit.
            GameObject panel = Panel(GameState.Paused, new Color(0.04f, 0.03f, 0.18f, 0.88f));
            Card(panel.transform, new Vector2(0f, 0f), new Vector2(640f, 880f),
                new Color(0.10f, 0.08f, 0.34f, 0.97f));
            for (int i = 0; i < 10; i++)
                DecorBlock(panel.transform, new Vector2(-270f + i * 60f, 398f),
                    new Vector2(50f, 16f), BrainPalette.Cycle(i));
            Label(panel.transform, "PAUSED", 72, new Vector2(0f, 322f),
                new Vector2(560f, 96f), TextAnchor.MiddleCenter, Color.white)
                .fontStyle = FontStyle.Bold;
            Label(panel.transform, "Progress auto-saved", 24, new Vector2(0f, 258f),
                new Vector2(560f, 40f), TextAnchor.MiddleCenter, BrainPalette.Lime);
            MakeButton(panel.transform, "RESUME", new Vector2(0f, 178f),
                new Vector2(500f, 84f), () => ShowState(GameState.Playing),
                36, BrainPalette.Green);
            MakeButton(panel.transform, "RESTART LEVEL", new Vector2(0f, 72f),
                new Vector2(500f, 76f), RestartCurrentLevel, 30, BrainPalette.Orange);
            MakeButton(panel.transform, "SETTINGS", new Vector2(0f, -28f),
                new Vector2(500f, 76f), () =>
                {
                    _settingsFromPause = true; // Back returns to pause, game stays frozen
                    ShowState(GameState.Settings);
                }, 30, BrainPalette.Blue);
            MakeButton(panel.transform, "HOME", new Vector2(-132f, -128f),
                new Vector2(244f, 72f), GoHome, 28, BrainPalette.Teal);
            MakeButton(panel.transform, "QUIT GAME", new Vector2(132f, -128f),
                new Vector2(244f, 72f), () => ShowQuitConfirmation(true),
                26, BrainPalette.Red);
            Label(panel.transform,
                "Esc resume  -  R restart  -  H hint  -  M music  -  F fullscreen  -  F2 all shortcuts",
                21, new Vector2(0f, -222f), new Vector2(580f, 72f),
                TextAnchor.MiddleCenter, new Color(0.82f, 0.86f, 1f));
        }

        private void BuildComplete()
        {
            GameObject panel = Panel(GameState.LevelComplete, new Color(0.07f, 0.05f, 0.28f, 0.96f));
            _completeFrame = AnimatedProfileFrame.Create(panel.transform,
                new Vector2(0f, 418f), 150f, _font);
            _completeText = Label(panel.transform, "", 40, new Vector2(0f, 205f), new Vector2(1200f, 330f));
            _nextLevelButton = MakeButton(panel.transform, "NEXT LEVEL", new Vector2(0f, -40f), new Vector2(420f, 80f), () =>
            {
                if (!_lastRunCompleted) return; // failed run: next stays locked
                LevelDefinition current = PuzzleManager.Instance.CurrentLevel;
                if (current != null && current.ModeLevel > 0)
                {
                    if (current.ModeLevel < ModeCatalog.LevelsPerMode)
                        PlayModeLevel(current.Mode, current.ModeLevel + 1);
                    else
                        ShowState(GameState.ModeSelect); // mode finished: pick another game
                    return;
                }
                int next = current != null ? current.Index + 1 : 1;
                if (next > LevelGenerator.CampaignLevelCount)
                {
                    SaveSystem.Instance?.ClearInProgress();
                    PuzzleManager.Instance.StartProcedural(Random.Range(1, 100000), _selectedMode);
                    _hudLevel.text = PuzzleManager.Instance.CurrentLevel.Title + "\n"
                                   + PuzzleManager.Instance.CurrentLevel.Brief;
                    _hintText.text = "";
                    ShowState(GameState.Playing);
                    ShowLevelLoading(PuzzleManager.Instance.CurrentLevel.Title, false);
                }
                else PlayLevel(next);
            }, 34);
            MakeButton(panel.transform, "REPLAY", new Vector2(0f, -140f), new Vector2(420f, 72f),
                RestartCurrentLevel);
            MakeButton(panel.transform, "MAIN MENU", new Vector2(0f, -230f), new Vector2(420f, 72f),
                GoHome);
        }

        // ---- professional shell: loading, transitions, menus, shortcuts --

        private void BuildLoadingOverlay()
        {
            _loadingRoot = new GameObject("LoadingOverlay");
            _loadingRoot.transform.SetParent(_canvas.transform, false);
            var bg = _loadingRoot.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.04f, 0.22f, 1f); // full-screen splash
            RectTransform rt = _loadingRoot.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            _loadingGroup = _loadingRoot.AddComponent<CanvasGroup>();

            // Ten bouncing colour blocks, one per game mode.
            _loadingBlocks.Clear(); _loadingBlockBase.Clear();
            for (int i = 0; i < 10; i++)
            {
                Vector2 pos = new Vector2(-486f + i * 108f, 190f);
                var go = new GameObject("LoadBlock");
                go.transform.SetParent(_loadingRoot.transform, false);
                var img = go.AddComponent<Image>();
                img.sprite = RoundedSprite(); img.type = Image.Type.Sliced;
                img.color = BrainPalette.Cycle(i);
                img.raycastTarget = false;
                RectTransform brt = go.GetComponent<RectTransform>();
                brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
                brt.anchoredPosition = pos;
                brt.sizeDelta = new Vector2(88f, 88f);
                _loadingBlocks.Add(brt);
                _loadingBlockBase.Add(pos);
            }
            _loadingTitle = Label(_loadingRoot.transform, "BRAIN BLOCKS", 84,
                new Vector2(0f, 40f), new Vector2(1400f, 110f),
                TextAnchor.MiddleCenter, Color.white);
            _loadingTitle.fontStyle = FontStyle.Bold;
            _loadingStatus = Label(_loadingRoot.transform, "Loading...", 30,
                new Vector2(0f, -52f), new Vector2(1200f, 48f),
                TextAnchor.MiddleCenter, BrainPalette.Cyan);
            // Progress track + fill (fill grows left to right).
            Card(_loadingRoot.transform, new Vector2(0f, -140f), new Vector2(920f, 36f),
                new Color(1f, 1f, 1f, 0.14f));
            var fillGo = new GameObject("ProgressFill");
            fillGo.transform.SetParent(_loadingRoot.transform, false);
            var fillImg = fillGo.AddComponent<Image>();
            fillImg.sprite = RoundedSprite(); fillImg.type = Image.Type.Sliced;
            fillImg.color = BrainPalette.Green;
            fillImg.raycastTarget = false;
            _loadingFill = fillGo.GetComponent<RectTransform>();
            _loadingFill.anchorMin = _loadingFill.anchorMax = new Vector2(0.5f, 0.5f);
            _loadingFill.pivot = new Vector2(0f, 0.5f);
            _loadingFill.anchoredPosition = new Vector2(-450f, -140f);
            _loadingFill.sizeDelta = new Vector2(0f, 28f);
            _loadingPercent = Label(_loadingRoot.transform, "0%", 28,
                new Vector2(0f, -196f), new Vector2(300f, 44f),
                TextAnchor.MiddleCenter, Color.white);
            _loadingTip = Label(_loadingRoot.transform, LoadingTips[0], 26,
                new Vector2(0f, -290f), new Vector2(1400f, 48f),
                TextAnchor.MiddleCenter, BrainPalette.Yellow);
        }

        private void AnimateLoadingBlocks()
        {
            if (_loadingRoot == null || !_loadingRoot.activeSelf) return;
            float t = Time.unscaledTime;
            for (int i = 0; i < _loadingBlocks.Count; i++)
            {
                float wave = Mathf.Sin(t * 5f + i * 0.65f);
                _loadingBlocks[i].anchoredPosition =
                    _loadingBlockBase[i] + new Vector2(0f, wave * 26f);
                float scale = 1f + wave * 0.10f;
                _loadingBlocks[i].localScale = new Vector3(scale, scale, 1f);
                _loadingBlocks[i].localRotation =
                    Quaternion.Euler(0f, 0f, wave * 7f);
            }
        }

        private IEnumerator LoadingSequence(string title, float seconds, string[] stages)
        {
            _loading = true;
            _loadingRoot.SetActive(true);
            _loadingRoot.transform.SetAsLastSibling();
            _loadingGroup.alpha = 1f;
            _loadingGroup.blocksRaycasts = true;
            _loadingTitle.text = title;
            _loadingTip.text = LoadingTips[Random.Range(0, LoadingTips.Length)];
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(elapsed / seconds);
                float eased = p * p * (3f - 2f * p); // smoothstep
                _loadingFill.sizeDelta = new Vector2(900f * eased, 28f);
                _loadingPercent.text = Mathf.RoundToInt(eased * 100f) + "%";
                int stage = Mathf.Min(stages.Length - 1,
                    Mathf.FloorToInt(p * stages.Length));
                _loadingStatus.text = stages[stage];
                yield return null;
            }
            _loadingFill.sizeDelta = new Vector2(900f, 28f);
            _loadingPercent.text = "100%";
            // Fade the splash away, then hand control back.
            float fade = 0f;
            while (fade < 0.35f)
            {
                fade += Time.unscaledDeltaTime;
                _loadingGroup.alpha = 1f - Mathf.Clamp01(fade / 0.35f);
                yield return null;
            }
            _loadingRoot.SetActive(false);
            _loadingGroup.blocksRaycasts = false;
            _loading = false;
            Time.timeScale = State == GameState.Paused
                || (State == GameState.Settings && _settingsFromPause) ? 0f : 1f;
        }

        /// <summary>Level loading screen with tip + progress (timer frozen).</summary>
        private void ShowLevelLoading(string levelTitle, bool resumed)
        {
            Time.timeScale = 0f; // level timer must not run during loading
            if (_loadingAnim != null) StopCoroutine(_loadingAnim);
            _loadingAnim = StartCoroutine(LoadingSequence(
                resumed ? "RESUMING LEVEL" : "LOADING LEVEL", 1.1f,
                new[] { levelTitle, "Building puzzle...", "Ready!" }));
        }

        private void BuildFadeAndToast()
        {
            var go = new GameObject("FadeVeil");
            go.transform.SetParent(_canvas.transform, false);
            _fadeImage = go.AddComponent<Image>();
            _fadeImage.color = new Color(0.03f, 0.02f, 0.14f, 0f);
            _fadeImage.raycastTarget = false;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

            var toast = Card(_canvas.transform, new Vector2(0f, -478f),
                new Vector2(520f, 58f), new Color(0.08f, 0.35f, 0.16f, 0.95f));
            toast.name = "Toast";
            _toastText = Label(toast.transform, "", 25, Vector2.zero,
                new Vector2(500f, 50f), TextAnchor.MiddleCenter, Color.white);
            toast.SetActive(false);
            _toastText.transform.parent.gameObject.SetActive(false);
            // Keep a handle through the label's parent card.
            _toastRoot = toast;
        }

        private GameObject _toastRoot;

        private IEnumerator FadeVeil()
        {
            float t = 0f;
            while (t < 0.28f)
            {
                t += Time.unscaledDeltaTime;
                float a = 0.45f * (1f - Mathf.Clamp01(t / 0.28f));
                _fadeImage.color = new Color(0.03f, 0.02f, 0.14f, a);
                yield return null;
            }
            _fadeImage.color = new Color(0.03f, 0.02f, 0.14f, 0f);
        }

        private IEnumerator AnimatePanelIn(GameObject panel)
        {
            CanvasGroup group = panel.GetComponent<CanvasGroup>();
            RectTransform rt = panel.GetComponent<RectTransform>();
            float t = 0f;
            while (t < 0.30f)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / 0.30f);
                float eased = 1f - (1f - p) * (1f - p); // ease-out
                if (group != null) group.alpha = eased;
                if (rt != null)
                {
                    float scale = 0.985f + 0.015f * eased;
                    rt.localScale = new Vector3(scale, scale, 1f);
                }
                yield return null;
            }
            if (group != null) group.alpha = 1f;
            if (rt != null) rt.localScale = Vector3.one;
        }

        private void ShowToast(string message)
        {
            if (_toastRoot == null) return;
            _toastText.text = message;
            _toastRoot.SetActive(true);
            _toastRoot.transform.SetAsLastSibling();
            if (_toastAnim != null) StopCoroutine(_toastAnim);
            _toastAnim = StartCoroutine(HideToast());
        }

        private IEnumerator HideToast()
        {
            yield return new WaitForSecondsRealtime(1.8f);
            if (_toastRoot != null) _toastRoot.SetActive(false);
        }

        private void BuildModalAndHelp()
        {
            // Exit confirmation modal (dims the game, blocks clicks behind).
            _modalRoot = new GameObject("QuitModal");
            _modalRoot.transform.SetParent(_canvas.transform, false);
            var dim = _modalRoot.AddComponent<Image>();
            dim.color = new Color(0.02f, 0.01f, 0.10f, 0.78f);
            RectTransform rt = _modalRoot.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            _modalGroup = _modalRoot.AddComponent<CanvasGroup>();
            Card(_modalRoot.transform, Vector2.zero, new Vector2(760f, 460f),
                new Color(0.10f, 0.08f, 0.34f, 0.98f));
            Label(_modalRoot.transform, "QUIT BRAIN BLOCKS?", 46, new Vector2(0f, 138f),
                new Vector2(680f, 70f), TextAnchor.MiddleCenter, Color.white)
                .fontStyle = FontStyle.Bold;
            Label(_modalRoot.transform,
                "Your progress is auto-saved.\nAn unfinished level will resume next time.",
                27, new Vector2(0f, 52f), new Vector2(680f, 90f),
                TextAnchor.MiddleCenter, BrainPalette.Cyan);
            MakeButton(_modalRoot.transform, "CANCEL", new Vector2(-185f, -92f),
                new Vector2(320f, 80f), () => ShowQuitConfirmation(false, hide: true),
                30, BrainPalette.Green);
            MakeButton(_modalRoot.transform, "QUIT", new Vector2(185f, -92f),
                new Vector2(320f, 80f), QuitGame, 30, BrainPalette.Red);
            _modalRoot.SetActive(false);

            // Shortcuts help overlay (F2).
            _helpRoot = new GameObject("ShortcutsHelp");
            _helpRoot.transform.SetParent(_canvas.transform, false);
            var dim2 = _helpRoot.AddComponent<Image>();
            dim2.color = new Color(0.02f, 0.01f, 0.10f, 0.82f);
            RectTransform rt2 = _helpRoot.GetComponent<RectTransform>();
            rt2.anchorMin = Vector2.zero; rt2.anchorMax = Vector2.one;
            rt2.offsetMin = Vector2.zero; rt2.offsetMax = Vector2.zero;
            _helpGroup = _helpRoot.AddComponent<CanvasGroup>();
            Card(_helpRoot.transform, Vector2.zero, new Vector2(980f, 820f),
                new Color(0.10f, 0.08f, 0.34f, 0.98f));
            Label(_helpRoot.transform, "KEYBOARD SHORTCUTS", 48, new Vector2(0f, 338f),
                new Vector2(880f, 72f), TextAnchor.MiddleCenter, Color.white)
                .fontStyle = FontStyle.Bold;
            Label(_helpRoot.transform,
                "Esc  -  Pause / Resume / Back\n" +
                "R  -  Restart level        H  -  Hint from NOVA\n" +
                "M  -  Music on/off (Memory: replay pattern)\n" +
                "F  -  Fullscreen on/off    V  -  Voice on/off\n" +
                "T  -  Click tunes on/off   F1  -  Advanced panel\n" +
                "F2  -  This help           1-9, 0  -  Jump to a game (menu)\n" +
                "W A S D  -  Pan camera     Q / E  -  Rotate mirror\n" +
                "Mouse drag  -  Move objects   Right-drag  -  Orbit   Wheel  -  Zoom\n" +
                "Arrows + Space  -  Aim and fire (Projectile Lab)",
                29, new Vector2(0f, 40f), new Vector2(900f, 520f),
                TextAnchor.MiddleCenter, new Color(0.90f, 0.93f, 1f));
            MakeButton(_helpRoot.transform, "CLOSE (Esc)", new Vector2(0f, -330f),
                new Vector2(340f, 72f), () => ShowHelp(false), 28, BrainPalette.Green);
            _helpRoot.SetActive(false);
        }

        private void ShowQuitConfirmation(bool fromPause, bool hide = false)
        {
            if (hide)
            {
                _modalRoot.SetActive(false);
                return;
            }
            _quitFromPause = fromPause;
            AutosaveInProgress();
            _modalRoot.SetActive(true);
            _modalRoot.transform.SetAsLastSibling();
            StartCoroutine(AnimatePanelIn(_modalRoot));
        }

        private void QuitGame()
        {
            AutosaveInProgress();
            SaveSystem.Instance?.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void ShowHelp(bool show)
        {
            _helpRoot.SetActive(show);
            if (show)
            {
                _helpRoot.transform.SetAsLastSibling();
                StartCoroutine(AnimatePanelIn(_helpRoot));
            }
        }

        private bool ModalOpen => _modalRoot != null && _modalRoot.activeSelf;
        private bool HelpOpen => _helpRoot != null && _helpRoot.activeSelf;

        private void HandleShortcuts()
        {
            if (_loading) return;
            if (Input.GetKeyDown(KeyCode.F2)) { ShowHelp(!HelpOpen); return; }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (ModalOpen) { _modalRoot.SetActive(false); return; }
                if (HelpOpen) { ShowHelp(false); return; }
                if (State == GameState.Playing) { AutosaveInProgress(); ShowState(GameState.Paused); }
                else if (State == GameState.Paused) ShowState(GameState.Playing);
                else if (State == GameState.Settings)
                    ShowState(_settingsFromPause ? GameState.Paused : GameState.MainMenu);
                else if (State == GameState.Profile && _profileFromSettings)
                { _profileFromSettings = false; ShowState(GameState.Settings); }
            else if (State != GameState.MainMenu && State != GameState.Profile) ShowState(GameState.MainMenu);
                else ShowQuitConfirmation(false);
                return;
            }
            if (ModalOpen || HelpOpen) return;
            if (Input.GetKeyDown(KeyCode.F))
            {
                SaveData d = SaveSystem.Instance.Data;
                d.Fullscreen = !d.Fullscreen;
                SaveSystem.Instance.Save();
                GameBootstrap.ApplyDisplaySettings();
                ShowToast("Fullscreen " + (d.Fullscreen ? "ON" : "OFF"));
                if (State == GameState.Settings) RefreshSettingsInfo();
            }
            if (Input.GetKeyDown(KeyCode.M))
            {
                bool memoryReplay = State == GameState.Playing
                    && PuzzleManager.Instance != null
                    && PuzzleManager.Instance.CurrentLevel != null
                    && PuzzleManager.Instance.CurrentLevel.Mode == PuzzleModeType.Memory;
                if (!memoryReplay)
                {
                    bool on = !SaveSystem.Instance.Data.MusicEnabled;
                    SoundManager.Instance?.SetMusicEnabled(on);
                    ShowToast("Music " + (on ? "ON" : "OFF"));
                    if (State == GameState.Settings) RefreshSettingsInfo();
                }
            }
            if (Input.GetKeyDown(KeyCode.V))
            {
                bool on = !SaveSystem.Instance.Data.VoiceEnabled;
                SoundManager.Instance?.SetVoiceEnabled(on);
                ShowToast("Voice " + (on ? "ON" : "OFF"));
                if (State == GameState.Settings) RefreshSettingsInfo();
            }
            if (Input.GetKeyDown(KeyCode.T))
            {
                bool on = !SaveSystem.Instance.Data.TunesEnabled;
                SoundManager.Instance?.SetTunesEnabled(on);
                if (on) SoundManager.Instance?.PlayClick();
                ShowToast("Click tunes " + (on ? "ON" : "OFF"));
                if (State == GameState.Settings) RefreshSettingsInfo();
            }
            if (State == GameState.Playing || State == GameState.Paused)
            {
                if (Input.GetKeyDown(KeyCode.R)) RestartCurrentLevel();
                if (Input.GetKeyDown(KeyCode.H) && State == GameState.Playing)
                    AIAssistant.Instance?.GiveHint();
            }
            // 1-9, 0 jump straight to a game from the menus.
            if (State == GameState.MainMenu || State == GameState.ModeSelect)
            {
                for (int i = 0; i < 10; i++)
                {
                    KeyCode key = i < 9 ? KeyCode.Alpha1 + i : KeyCode.Alpha0;
                    if (!Input.GetKeyDown(key)) continue;
                    _selectedPuzzleMode = ModeCatalog.All[i];
                    ShowState(_selectedPuzzleMode == PuzzleModeType.LaserMirrors
                        ? GameState.LevelSelect : GameState.ModeLevelSelect);
                    break;
                }
            }
        }

        // ---- in-progress auto-save / resume -------------------------------

        private InProgressState MatchingResume(int levelIndex, int modeLevel,
            PuzzleModeType mode = PuzzleModeType.LaserMirrors)
        {
            InProgressState ip = SaveSystem.Instance != null
                ? SaveSystem.Instance.Data.InProgress : null;
            if (ip == null || !ip.Has) return null;
            bool match = modeLevel > 0
                ? ip.ModeLevel == modeLevel && ip.Mode == mode
                : ip.ModeLevel == 0 && ip.LevelIndex == levelIndex;
            return match ? ip : null;
        }

        private void AutosaveInProgress()
        {
            if (SaveSystem.Instance == null || PuzzleManager.Instance == null) return;
            if (State != GameState.Playing && State != GameState.Paused) return;
            InProgressState state = PuzzleManager.Instance.CaptureInProgress();
            if (state != null) SaveSystem.Instance.SaveInProgress(state);
        }

        private void ContinueInProgress()
        {
            InProgressState ip = SaveSystem.Instance?.Data.InProgress;
            if (ip == null || !ip.Has) return;
            _selectedMode = ip.GameMode;
            if (ip.ModeLevel > 0) PlayModeLevel(ip.Mode, ip.ModeLevel);
            else if (ip.LevelIndex > LevelGenerator.CampaignLevelCount)
            {
                // Procedural level: rebuild from its seed, then restore.
                PuzzleManager.Instance.SuppressNextAttempt = true;
                PuzzleManager.Instance.StartProcedural(ip.Seed, _selectedMode);
                PuzzleManager.Instance.RestoreInProgress(ip);
                _hudLevel.text = PuzzleManager.Instance.CurrentLevel.Title + "\n"
                               + PuzzleManager.Instance.CurrentLevel.Brief;
                _hintText.text = "Resumed where you left off.";
                ShowState(GameState.Playing);
                ShowLevelLoading(PuzzleManager.Instance.CurrentLevel.Title, true);
            }
            else PlayLevel(ip.LevelIndex);
        }

        /// <summary>Explicit restart: clears the resume snapshot, fresh level.</summary>
        private void RestartCurrentLevel()
        {
            if (PuzzleManager.Instance == null || PuzzleManager.Instance.CurrentLevel == null)
                return;
            SaveSystem.Instance?.ClearInProgress();
            PuzzleManager.Instance.RestartLevel();
            _hintText.text = "";
            ShowState(GameState.Playing);
            ShowLevelLoading(PuzzleManager.Instance.CurrentLevel.Title, false);
        }

        /// <summary>Home: auto-save first so the level can be continued later.</summary>
        private void GoHome()
        {
            AutosaveInProgress();
            _settingsFromPause = false;
            PuzzleManager.Instance.StopLevel();
            PuzzleManager.Instance.StartLevel(1, GameMode.Relax); // menu backdrop lab
            ShowState(GameState.MainMenu);
            if (SaveSystem.Instance != null
                && SaveSystem.Instance.Data.InProgress != null
                && SaveSystem.Instance.Data.InProgress.Has)
                ShowToast("Progress saved - CONTINUE resumes your level");
        }

    }

    /// <summary>
    /// Menu button juice: hover grow, press squash, smooth spring back.
    /// Uses unscaled time so it animates even while the game is paused.
    /// </summary>
    public class ButtonAnimator : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        private float _target = 1f;
        private float _current = 1f;

        public void OnPointerEnter(PointerEventData e) => _target = 1.045f;
        public void OnPointerExit(PointerEventData e) => _target = 1f;
        public void OnPointerDown(PointerEventData e) => _target = 0.96f;
        public void OnPointerUp(PointerEventData e) => _target = 1.045f;

        private void Update()
        {
            _current = Mathf.Lerp(_current, _target,
                1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            transform.localScale = new Vector3(_current, _current, 1f);
        }

        private void OnDisable()
        {
            _current = _target = 1f;
            transform.localScale = Vector3.one;
        }
    }
}
