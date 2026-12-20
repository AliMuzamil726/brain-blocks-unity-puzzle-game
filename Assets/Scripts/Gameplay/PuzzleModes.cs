using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NeonMindLab
{
    /// <summary>One clickable 3D tile/pad/cube used by the tile puzzle modes.</summary>
    public class ModeTile : MonoBehaviour
    {
        public int Id;
        public string Value = "";
        public Renderer Rend;
        public TextMesh Label;
        public Color BaseColor = Color.white; // this tile's own pure colour
        public Vector3 BaseScale = Vector3.one;

        public void SetColor(Color color, float emission = 0.7f)
        {
            if (Rend != null) Rend.material = NeonMaterials.Get(color, emission);
        }

        public void SetLabel(string text)
        {
            Value = text;
            if (Label != null) Label.text = text;
        }
    }

    /// <summary>Trigger on the projectile target: a ball hit solves the level.</summary>
    public class ModeTargetHit : MonoBehaviour
    {
        public ModePuzzleController Owner;
        private void OnTriggerEnter(Collider other)
        {
            if (Owner != null && other.GetComponent<Rigidbody>() != null)
                Owner.OnProjectileHitTarget();
        }
    }

    /// <summary>
    /// Builds and runs the five "tile" puzzle modes inside the neon room:
    ///   2 Number Puzzle      - sequence / maths, click the missing number
    ///   3 Cube Puzzle        - click cubes to cycle colours, match pattern
    ///   4 Alphabet Puzzle    - click scrambled letters in spelling order
    ///   9 Memory Pattern     - watch pads flash, repeat the sequence
    ///  10 Projectile Lab     - angle/power aiming with trajectory preview
    /// Everything is code-generated (boxes + TextMesh labels), consistent with
    /// the rest of the game: no prefabs or imported assets. PuzzleManager
    /// polls <see cref="IsSolved"/>; AIAssistant asks <see cref="HintText"/>.
    /// Modes 1/5/6/7/8 reuse the laser/crate/circuit/gravity/platform objects.
    /// </summary>
    public class ModePuzzleController : MonoBehaviour
    {
        public bool IsSolved { get; private set; }
        public string ObjectiveText { get; private set; } = "";

        private LevelDefinition _level;
        private Transform _root;
        private Color _accent;
        private System.Random _rng;
        private TextMesh _board;
        private readonly List<ModeTile> _tiles = new List<ModeTile>();
        private int _mistakes;

        // Number mode state
        private int _round, _roundsTotal, _correctAnswer;
        private string _sequenceRule = "";

        // Cube mode state
        private int[] _cubeCurrent, _cubeTarget;
        // Pure vibrant cube colours (8): red blue green yellow orange purple pink teal.
        private static readonly Color[] CubePalette =
        {
            BrainPalette.Red, BrainPalette.Blue, BrainPalette.Green, BrainPalette.Yellow,
            BrainPalette.Orange, BrainPalette.Purple, BrainPalette.Pink, BrainPalette.Teal
        };
        private int _paletteSize = 3;

        // Alphabet mode state
        private string _word = "";
        private int _letterProgress;
        private readonly HashSet<int> _usedLetters = new HashSet<int>();

        // Memory mode state
        private readonly List<int> _sequence = new List<int>();
        private int _memoryInput, _memoryRoundsDone;
        private bool _showingPattern;

        // Projectile mode state
        private float _angle = 45f, _power = 13f;
        private Vector3 _muzzle, _targetPos;
        private LineRenderer _preview;
        private GameObject _ball;
        private float _ballAge;
        private int _shots;

        private static readonly string[] Words =
        {
            "NEON", "LASER", "PRISM", "GRAVITY", "CIRCUIT",
            "QUANTUM", "PLATFORM", "VELOCITY", "REFRACTION", "LABORATORY"
        };

        public void Init(LevelDefinition level, Transform root, Color accent)
        {
            _level = level;
            _root = root;
            _accent = ModeCatalog.Accent(level.Mode);
            _rng = new System.Random(9000 + (int)level.Mode * 1000 + level.ModeLevel * 77);
            BuildBoard(ModeCatalog.DisplayName(level.Mode));
            // Mode-coloured key light so tiles/objects glow in the mode theme.
            var lightGo = new GameObject("ModeAccentLight");
            lightGo.transform.SetParent(_root, false);
            lightGo.transform.localPosition = new Vector3(0f, 5.5f, -3.5f);
            var accentLight = lightGo.AddComponent<Light>();
            accentLight.type = LightType.Point;
            accentLight.color = _accent;
            accentLight.intensity = 1.1f;
            accentLight.range = 18f;
            switch (level.Mode)
            {
                case PuzzleModeType.Number: BuildNumber(); break;
                case PuzzleModeType.Cube: BuildCube(); break;
                case PuzzleModeType.Alphabet: BuildAlphabet(); break;
                case PuzzleModeType.Memory: BuildMemory(); break;
                case PuzzleModeType.Projectile: BuildProjectile(); break;
            }
        }

        // ---- shared construction helpers --------------------------------
        private GameObject Box(string name, Vector3 pos, Vector3 scale, Color color,
            float emission = 0.5f, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(_root, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().material = NeonMaterials.Get(color, emission);
            if (!collider) Destroy(go.GetComponent<Collider>());
            return go;
        }

        private TextMesh MakeText(string text, Vector3 pos, float size, Color color)
        {
            var go = new GameObject("ModeText");
            go.transform.SetParent(_root, false);
            go.transform.localPosition = pos;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            return tm;
        }

        private void BuildBoard(string title)
        {
            Box("ModeBoard", new Vector3(0f, 3.6f, 3.2f), new Vector3(11f, 2.2f, 0.25f),
                BrainPalette.DeepIndigo, 0.25f, collider: false);
            Box("ModeBoardTrim", new Vector3(0f, 4.75f, 3.2f), new Vector3(11.2f, 0.12f, 0.3f),
                ModeCatalog.Secondary(_level.Mode), 2f, collider: false);
            Box("ModeBoardTrimBottom", new Vector3(0f, 2.48f, 3.2f), new Vector3(11.2f, 0.12f, 0.3f),
                _accent, 2f, collider: false);
            Box("ModeBoardSideL", new Vector3(-5.55f, 3.6f, 3.2f), new Vector3(0.12f, 2.3f, 0.3f),
                _accent, 1.6f, collider: false);
            Box("ModeBoardSideR", new Vector3(5.55f, 3.6f, 3.2f), new Vector3(0.12f, 2.3f, 0.3f),
                ModeCatalog.Secondary(_level.Mode), 1.6f, collider: false);
            MakeText(title, new Vector3(0f, 4.25f, 2.95f), 0.16f, _accent);
            _board = MakeText("", new Vector3(0f, 3.35f, 2.95f), 0.22f, Color.white);
        }

        private ModeTile MakeTile(int id, Vector3 pos, Vector3 scale, string label, Color color)
        {
            // Dark frame/backplate + glossy top highlight: professional tile.
            Box("ModeTileFrame_" + id, pos + new Vector3(0f, 0f, 0.16f),
                new Vector3(scale.x + 0.16f, scale.y + 0.16f, scale.z * 0.7f),
                BrainPalette.DeepIndigo, 0.35f, collider: false);
            Box("ModeTileGloss_" + id,
                pos + new Vector3(0f, scale.y * 0.38f, -scale.z * 0.5f - 0.03f),
                new Vector3(scale.x * 0.82f, scale.y * 0.16f, 0.04f),
                Color.white, 1.1f, collider: false);
            GameObject go = Box("ModeTile_" + id, pos, scale, color, 0.7f);
            var tile = go.AddComponent<ModeTile>();
            tile.Id = id;
            tile.BaseColor = color;
            tile.BaseScale = scale;
            tile.Rend = go.GetComponent<Renderer>();
            tile.Label = MakeText(label, pos + new Vector3(0f, 0f, -scale.z * 0.5f - 0.06f),
                0.2f, Color.white);
            tile.Value = label;
            _tiles.Add(tile);
            return tile;
        }

        /// <summary>Colourful particle burst (correct / wrong / solved).</summary>
        private void Burst(Vector3 pos, Color color, int count = 26)
        {
            var go = new GameObject("ModeBurst");
            go.transform.SetParent(_root, false);
            go.transform.localPosition = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = false;
            main.duration = 0.6f;
            main.startLifetime = 0.75f;
            main.startSpeed = 3.2f;
            main.startSize = 0.11f;
            main.startColor = color;
            main.gravityModifier = 0.35f;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
                renderer.material = NeonMaterials.Get(color, 2f);
            ps.Play();
            Destroy(go, 1.6f);
        }

        private IEnumerator PunchTile(ModeTile tile)
        {
            if (tile == null) yield break;
            Vector3 baseScale = tile.BaseScale;
            for (float e = 0f; e < 0.22f; e += Time.deltaTime)
            {
                float s = 1f + 0.16f * Mathf.Sin(e / 0.22f * Mathf.PI);
                tile.transform.localScale = baseScale * s;
                yield return null;
            }
            tile.transform.localScale = baseScale;
        }

        private void Solve()
        {
            if (IsSolved) return;
            IsSolved = true;
            ObjectiveText = "[x] Puzzle solved!";
            if (_board != null) _board.text = "SOLVED!";
            for (int i = 0; i < 5; i++)
                Burst(new Vector3(-4f + i * 2f, 2.6f, -0.6f),
                    BrainPalette.Cycle(i), 34); // confetti in pure colours
            SoundManager.Instance?.PlaySuccess();
            AIAssistant.Instance?.NotifyPlayerAction();
        }

        private void Mistake(ModeTile tile)
        {
            _mistakes++;
            if (tile != null)
            {
                StartCoroutine(FlashTile(tile, NeonMaterials.Danger));
                StartCoroutine(PunchTile(tile));
                Burst(tile.transform.localPosition + Vector3.back * 0.5f,
                    NeonMaterials.Danger, 16);
            }
            SoundManager.Instance?.PlayFail();
            VoiceAssistant.Instance?.SpeakWrong(); // "Oops, try again."
            AIAssistant.Instance?.NotifyPlayerAction();
        }

        private IEnumerator FlashTile(ModeTile tile, Color color)
        {
            Color restore = tile.BaseColor;
            tile.SetColor(color, 2f);
            yield return new WaitForSeconds(0.35f);
            if (!IsSolved) tile.SetColor(restore, 0.7f);
        }

        // ---- input --------------------------------------------------------
        private void Update()
        {
            if (IsSolved) return;
            if (UIManager.Instance != null && UIManager.Instance.State != GameState.Playing) return;

            if (_level.Mode == PuzzleModeType.Projectile) UpdateProjectile();
            if (_level.Mode == PuzzleModeType.Memory && Input.GetKeyDown(KeyCode.M)
                && !_showingPattern)
                StartCoroutine(ShowPattern());

            if (!Input.GetMouseButtonDown(0)) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            SoundManager.Instance?.PlayGameplayClick(); // tune on tile/gameplay click
            Camera cam = Camera.main;
            if (cam == null) return;
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            // RaycastAll + nearest tile: glass/trim must never swallow clicks.
            RaycastHit[] hits = Physics.RaycastAll(ray, 100f);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                ModeTile tile = hit.collider.GetComponentInParent<ModeTile>();
                if (tile != null) { OnTileClicked(tile); return; }
            }
        }

        private void OnTileClicked(ModeTile tile)
        {
            switch (_level.Mode)
            {
                case PuzzleModeType.Number: ClickNumber(tile); break;
                case PuzzleModeType.Cube: ClickCube(tile); break;
                case PuzzleModeType.Alphabet: ClickAlphabet(tile); break;
                case PuzzleModeType.Memory: ClickMemory(tile); break;
            }
            AIAssistant.Instance?.NotifyPlayerAction();
        }

        // ---- 2. Number Puzzle ---------------------------------------------
        private void BuildNumber()
        {
            _roundsTotal = 3;
            for (int i = 0; i < 4; i++)
                MakeTile(i, new Vector3(-4.5f + i * 3f, 1.1f, 0f),
                    new Vector3(2.2f, 1.6f, 0.4f), "?", ModeCatalog.TileColor(_level.Mode, i));
            NextNumberRound();
        }

        private void NextNumberRound()
        {
            int lvl = _level.ModeLevel;
            int type = (lvl + _round) % 4;
            var seq = new List<int>();
            if (type == 0) // arithmetic
            {
                int start = _rng.Next(2, 15), step = _rng.Next(2, 4 + lvl);
                for (int i = 0; i < 5; i++) seq.Add(start + step * i);
                _correctAnswer = start + step * 5;
                _sequenceRule = "each step adds " + step;
            }
            else if (type == 1) // geometric
            {
                int start = _rng.Next(1, 5), ratio = lvl >= 6 ? 3 : 2;
                int v = start;
                for (int i = 0; i < 5; i++) { seq.Add(v); v *= ratio; }
                _correctAnswer = v;
                _sequenceRule = "each step multiplies by " + ratio;
            }
            else if (type == 2) // squares + offset
            {
                int offset = _rng.Next(0, 6);
                for (int i = 1; i <= 5; i++) seq.Add(i * i + offset);
                _correctAnswer = 36 + offset;
                _sequenceRule = "square numbers" + (offset > 0 ? " plus " + offset : "");
            }
            else // fibonacci-like
            {
                int a = _rng.Next(1, 6), b = _rng.Next(2, 8);
                seq.Add(a); seq.Add(b);
                for (int i = 0; i < 3; i++) { int c = a + b; seq.Add(c); a = b; b = c; }
                _correctAnswer = a + b;
                _sequenceRule = "each number is the sum of the two before it";
            }

            _board.text = string.Join(", ", seq) + ", ?";
            ObjectiveText = "[ ] Round " + (_round + 1) + "/" + _roundsTotal
                          + ": click the missing number";

            var choices = new List<int> { _correctAnswer };
            while (choices.Count < 4)
            {
                int wrong = _correctAnswer + _rng.Next(-9, 10);
                if (wrong != _correctAnswer && wrong > 0 && !choices.Contains(wrong))
                    choices.Add(wrong);
            }
            Shuffle(choices);
            for (int i = 0; i < 4; i++)
            {
                _tiles[i].SetLabel(choices[i].ToString());
                _tiles[i].SetColor(_tiles[i].BaseColor, 0.9f);
            }
        }

        private void ClickNumber(ModeTile tile)
        {
            int picked;
            if (!int.TryParse(tile.Value, out picked)) return;
            if (picked != _correctAnswer) { Mistake(tile); return; }
            tile.SetColor(NeonMaterials.Success, 1.8f);
            StartCoroutine(PunchTile(tile));
            Burst(tile.transform.localPosition + Vector3.back * 0.5f, NeonMaterials.Success);
            _round++;
            if (_round >= _roundsTotal) Solve();
            else NextNumberRound();
        }

        // ---- 3. Cube Puzzle ------------------------------------------------
        private void BuildCube()
        {
            int size = _level.ModeLevel <= 3 ? 2 : 3;
            _paletteSize = Mathf.Clamp(3 + _level.ModeLevel / 3, 3, CubePalette.Length);
            int count = size * size;
            _cubeCurrent = new int[count];
            _cubeTarget = new int[count];
            float spacing = 1.7f;
            float offset = (size - 1) * spacing * 0.5f;
            for (int i = 0; i < count; i++)
            {
                int col = i % size, row = i / size;
                _cubeTarget[i] = _rng.Next(0, _paletteSize);
                _cubeCurrent[i] = _rng.Next(0, _paletteSize);
                if (_cubeCurrent[i] == _cubeTarget[i] && i % 2 == 0)
                    _cubeCurrent[i] = (_cubeCurrent[i] + 1) % _paletteSize;
                Vector3 pos = new Vector3(-2.2f - offset + col * spacing,
                                          2.4f - row * spacing, 0f);
                ModeTile tile = MakeTile(i, pos, Vector3.one * 1.35f, "",
                    CubePalette[_cubeCurrent[i]]);
                tile.Label.text = "";
                // Reference (target) mini-cube on the right.
                Box("CubeTarget_" + i,
                    new Vector3(3.4f - offset * 0.55f + col * spacing * 0.55f,
                                2.7f - row * spacing * 0.55f, 0f),
                    Vector3.one * 0.7f, CubePalette[_cubeTarget[i]], 0.9f, collider: false);
            }
            MakeText("TARGET", new Vector3(3.4f, 3.9f, 0f), 0.14f, _accent);
            _board.text = "Match the pattern";
            UpdateCubeObjective();
        }

        private void UpdateCubeObjective()
        {
            int wrong = 0;
            for (int i = 0; i < _cubeCurrent.Length; i++)
                if (_cubeCurrent[i] != _cubeTarget[i]) wrong++;
            ObjectiveText = "[ ] Cubes to fix: " + wrong + "/" + _cubeCurrent.Length;
            if (wrong == 0) Solve();
        }

        private void ClickCube(ModeTile tile)
        {
            _cubeCurrent[tile.Id] = (_cubeCurrent[tile.Id] + 1) % _paletteSize;
            tile.BaseColor = CubePalette[_cubeCurrent[tile.Id]];
            tile.SetColor(tile.BaseColor, 0.9f);
            StartCoroutine(PunchTile(tile));
            UpdateCubeObjective();
        }

        // ---- 4. Alphabet Puzzle --------------------------------------------
        private void BuildAlphabet()
        {
            _word = Words[Mathf.Clamp(_level.ModeLevel - 1, 0, Words.Length - 1)];
            var letters = new List<char>(_word.ToCharArray());
            // Shuffle until it differs from the word (when possible).
            for (int attempt = 0; attempt < 20; attempt++)
            {
                Shuffle(letters);
                if (new string(letters.ToArray()) != _word) break;
            }
            int perRow = 5;
            for (int i = 0; i < letters.Count; i++)
            {
                int col = i % perRow, row = i / perRow;
                Vector3 pos = new Vector3(-3.6f + col * 1.8f, 1.9f - row * 1.8f, 0f);
                MakeTile(i, pos, new Vector3(1.45f, 1.45f, 0.4f),
                    letters[i].ToString(), ModeCatalog.TileColor(_level.Mode, i));
            }
            UpdateAlphabetBoard();
        }

        private void UpdateAlphabetBoard()
        {
            string shown = "";
            for (int i = 0; i < _word.Length; i++)
                shown += (i < _letterProgress ? _word[i].ToString() : "_") + " ";
            _board.text = shown.Trim();
            ObjectiveText = "[ ] Spell the word (" + _letterProgress + "/"
                          + _word.Length + " letters)";
        }

        private void ClickAlphabet(ModeTile tile)
        {
            if (_usedLetters.Contains(tile.Id)) return;
            if (tile.Value == _word[_letterProgress].ToString())
            {
                _usedLetters.Add(tile.Id);
                tile.SetColor(NeonMaterials.Success, 1.6f);
                StartCoroutine(PunchTile(tile));
                Burst(tile.transform.localPosition + Vector3.back * 0.5f, NeonMaterials.Success);
                _letterProgress++;
                UpdateAlphabetBoard();
                if (_letterProgress >= _word.Length) Solve();
            }
            else
            {
                Mistake(tile);
                _letterProgress = 0;
                _usedLetters.Clear();
                foreach (ModeTile t in _tiles) t.SetColor(t.BaseColor, 0.9f);
                UpdateAlphabetBoard();
            }
        }

        // ---- 9. Memory Pattern ---------------------------------------------
        private void BuildMemory()
        {
            for (int i = 0; i < 9; i++)
            {
                int col = i % 3, row = i / 3;
                MakeTile(i, new Vector3(-2f + col * 2f, 2.6f - row * 1.9f, 0f),
                    new Vector3(1.6f, 1.6f, 0.4f), "", ModeCatalog.TileColor(_level.Mode, i));
                _tiles[i].Label.text = "";
            }
            NextMemoryRound();
        }

        private void NextMemoryRound()
        {
            int length = 3 + (_level.ModeLevel + 1) / 2 + _memoryRoundsDone;
            _sequence.Clear();
            for (int i = 0; i < length; i++) _sequence.Add(_rng.Next(0, 9));
            _memoryInput = 0;
            _board.text = "Watch the pattern...";
            ObjectiveText = "[ ] Round " + (_memoryRoundsDone + 1)
                          + "/2 - repeat " + length + " pads (M = replay)";
            StartCoroutine(ShowPattern());
        }

        private IEnumerator ShowPattern()
        {
            _showingPattern = true;
            yield return new WaitForSeconds(0.7f);
            foreach (int pad in _sequence)
            {
                _tiles[pad].SetColor(Color.white, 2.4f);
                SoundManager.Instance?.PlayAt(_tiles[pad].transform.position, true);
                yield return new WaitForSeconds(0.45f);
                _tiles[pad].SetColor(_tiles[pad].BaseColor, 0.9f);
                yield return new WaitForSeconds(0.22f);
            }
            _board.text = "Your turn!";
            _showingPattern = false;
        }

        private void ClickMemory(ModeTile tile)
        {
            if (_showingPattern) return;
            if (tile.Id == _sequence[_memoryInput])
            {
                StartCoroutine(FlashTile(tile, NeonMaterials.Success));
                _memoryInput++;
                if (_memoryInput >= _sequence.Count)
                {
                    _memoryRoundsDone++;
                    if (_memoryRoundsDone >= 2) Solve();
                    else NextMemoryRound();
                }
            }
            else
            {
                Mistake(tile);
                _memoryInput = 0;
                _board.text = "Wrong pad - watch again";
                StartCoroutine(ShowPattern());
            }
        }

        // ---- 10. Projectile Lab --------------------------------------------
        private void BuildProjectile()
        {
            int lvl = _level.ModeLevel;
            _muzzle = new Vector3(-6f, 1.1f, 0f);
            _targetPos = new Vector3(3.5f + lvl * 0.3f, 1f + (lvl % 4) * 0.8f, 0f);

            // Cannon: base + barrel (barrel pitch follows the aim angle).
            Box("CannonBase", new Vector3(-6f, 0.45f, 0f), new Vector3(1.1f, 0.9f, 1.1f),
                BrainPalette.Blue, 0.7f);
            GameObject barrel = Box("CannonBarrel", _muzzle, new Vector3(1.5f, 0.34f, 0.34f),
                _accent, 1.2f, collider: false);
            barrel.name = "CannonBarrel";

            // Target orb on a stand, with a generous trigger.
            Box("ProjectileStand", new Vector3(_targetPos.x, _targetPos.y * 0.5f, 0f),
                new Vector3(0.22f, _targetPos.y, 0.22f), BrainPalette.Purple, 0.7f);
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "ProjectileTarget";
            orb.transform.SetParent(_root, false);
            orb.transform.localPosition = _targetPos;
            orb.transform.localScale = Vector3.one * 1.1f;
            orb.GetComponent<Renderer>().material = NeonMaterials.Get(NeonMaterials.Danger, 1.4f);
            Destroy(orb.GetComponent<Collider>());
            var trigger = orb.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 0.85f;
            orb.AddComponent<ModeTargetHit>().Owner = this;
            for (int i = 0; i < 10; i++) // glowing ring of orbs around target
            {
                float a = i / 10f * Mathf.PI * 2f;
                var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dot.name = "TargetRingDot";
                dot.transform.SetParent(_root, false);
                dot.transform.localPosition = _targetPos
                    + new Vector3(Mathf.Cos(a) * 0.95f, Mathf.Sin(a) * 0.95f, 0f);
                dot.transform.localScale = Vector3.one * 0.18f;
                dot.GetComponent<Renderer>().material =
                    NeonMaterials.Get(BrainPalette.Cycle(i), 1.8f);
                Destroy(dot.GetComponent<Collider>());
            }

            var previewGo = new GameObject("TrajectoryPreview");
            previewGo.transform.SetParent(_root, false);
            _preview = previewGo.AddComponent<LineRenderer>();
            _preview.widthMultiplier = 0.06f;
            _preview.material = NeonMaterials.Get(_accent, 2f);
            _board.text = "Hit the target";
            UpdateProjectileHud();
            RefreshPreview();
        }

        private Vector3 LaunchVelocity()
        {
            float rad = _angle * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * _power;
        }

        private void RefreshPreview()
        {
            if (_preview == null || PhysicsManager.Instance == null) return;
            List<Vector3> points = PhysicsManager.Instance.PredictTrajectory(
                _muzzle, LaunchVelocity(), 44, 0.07f);
            _preview.positionCount = points.Count;
            _preview.SetPositions(points.ToArray());
            Transform barrel = _root.Find("CannonBarrel");
            if (barrel != null)
            {
                barrel.localRotation = Quaternion.Euler(0f, 0f, _angle);
                barrel.localPosition = _muzzle + LaunchVelocity().normalized * 0.55f;
            }
        }

        private void UpdateProjectileHud()
        {
            ObjectiveText = "[ ] Angle " + _angle.ToString("0") + " deg   Power "
                          + _power.ToString("0.0") + "   Shots " + _shots
                          + "\nArrows aim, Space fires";
        }

        private void UpdateProjectile()
        {
            bool changed = false;
            if (Input.GetKey(KeyCode.UpArrow)) { _angle += 30f * Time.deltaTime; changed = true; }
            if (Input.GetKey(KeyCode.DownArrow)) { _angle -= 30f * Time.deltaTime; changed = true; }
            if (Input.GetKey(KeyCode.RightArrow)) { _power += 8f * Time.deltaTime; changed = true; }
            if (Input.GetKey(KeyCode.LeftArrow)) { _power -= 8f * Time.deltaTime; changed = true; }
            if (changed)
            {
                _angle = Mathf.Clamp(_angle, 10f, 80f);
                _power = Mathf.Clamp(_power, 6f, 22f);
                RefreshPreview();
                UpdateProjectileHud();
            }
            if (Input.GetKeyDown(KeyCode.Space) && _ball == null) Fire();
            if (_ball != null)
            {
                _ballAge += Time.deltaTime;
                if (_ballAge > 4f || _ball.transform.position.y < -1f)
                {
                    Destroy(_ball);
                    _ball = null;
                    _board.text = "Missed - adjust and fire again";
                }
            }
        }

        private void Fire()
        {
            _shots++;
            _ballAge = 0f;
            _ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _ball.name = "ProjectileBall";
            _ball.transform.SetParent(_root, false);
            _ball.transform.localPosition = _muzzle + LaunchVelocity().normalized * 0.8f;
            _ball.transform.localScale = Vector3.one * 0.42f;
            _ball.GetComponent<Renderer>().material = NeonMaterials.Get(_accent, 2f);
            var body = _ball.AddComponent<Rigidbody>();
            body.mass = 1f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.velocity = LaunchVelocity();
            PhysicsManager.Instance?.Track(body);
            SoundManager.Instance?.PlayAt(_muzzle, true);
            UpdateProjectileHud();
            AIAssistant.Instance?.NotifyPlayerAction();
        }

        public void OnProjectileHitTarget()
        {
            if (_ball != null) { Destroy(_ball); _ball = null; }
            Solve();
        }

        // ---- mid-level resume (capture / restore) -------------------------
        /// <summary>Writes this mode's live progress into the resume snapshot.</summary>
        public void CaptureState(InProgressState state)
        {
            state.Mistakes = _mistakes;
            switch (_level.Mode)
            {
                case PuzzleModeType.Number:
                    state.Round = _round;
                    state.CorrectAnswer = _correctAnswer;
                    state.BoardText = _board != null ? _board.text : "";
                    state.RuleText = _sequenceRule;
                    state.Ints.Clear();
                    foreach (ModeTile t in _tiles)
                        if (int.TryParse(t.Value, out int v)) state.Ints.Add(v);
                    break;
                case PuzzleModeType.Cube:
                    state.Ints.Clear();
                    if (_cubeCurrent != null) state.Ints.AddRange(_cubeCurrent);
                    break;
                case PuzzleModeType.Alphabet:
                    state.Round = _letterProgress;
                    state.Text = "";
                    foreach (ModeTile t in _tiles) state.Text += t.Value;
                    state.Ints2.Clear();
                    state.Ints2.AddRange(_usedLetters);
                    break;
                case PuzzleModeType.Memory:
                    state.Round = _memoryRoundsDone;
                    state.Ints.Clear();
                    state.Ints.AddRange(_sequence);
                    break;
                case PuzzleModeType.Projectile:
                    state.Angle = _angle; state.Power = _power; state.Shots = _shots;
                    break;
            }
        }

        /// <summary>Restores progress captured by <see cref="CaptureState"/>.</summary>
        public void RestoreState(InProgressState state)
        {
            if (state == null) return;
            _mistakes = state.Mistakes;
            switch (_level.Mode)
            {
                case PuzzleModeType.Number:
                    _round = Mathf.Clamp(state.Round, 0, _roundsTotal);
                    _correctAnswer = state.CorrectAnswer;
                    _sequenceRule = state.RuleText ?? "";
                    if (_board != null) _board.text = state.BoardText ?? "";
                    for (int i = 0; i < _tiles.Count && i < state.Ints.Count; i++)
                    {
                        _tiles[i].SetLabel(state.Ints[i].ToString());
                        _tiles[i].SetColor(_tiles[i].BaseColor, 0.9f);
                    }
                    ObjectiveText = "[ ] Round " + (_round + 1) + "/" + _roundsTotal
                                  + ": click the missing number (resumed)";
                    if (_round >= _roundsTotal) Solve();
                    break;
                case PuzzleModeType.Cube:
                    if (_cubeCurrent != null)
                        for (int i = 0; i < _cubeCurrent.Length && i < state.Ints.Count; i++)
                        {
                            _cubeCurrent[i] = Mathf.Clamp(state.Ints[i], 0, _paletteSize - 1);
                            _tiles[i].SetColor(CubePalette[_cubeCurrent[i]], 0.9f);
                        }
                    UpdateCubeObjective();
                    break;
                case PuzzleModeType.Alphabet:
                    // Tile letters were shuffled at build time; restore the
                    // exact order + which letters were already used.
                    if (!string.IsNullOrEmpty(state.Text))
                        for (int i = 0; i < _tiles.Count && i < state.Text.Length; i++)
                            _tiles[i].SetLabel(state.Text[i].ToString());
                    _letterProgress = Mathf.Clamp(state.Round, 0, _word.Length);
                    _usedLetters.Clear();
                    foreach (int id in state.Ints2) _usedLetters.Add(id);
                    foreach (ModeTile t in _tiles)
                        t.SetColor(_usedLetters.Contains(t.Id)
                            ? NeonMaterials.Success : t.BaseColor, 0.9f);
                    UpdateAlphabetBoard();
                    if (_letterProgress >= _word.Length) Solve();
                    break;
                case PuzzleModeType.Memory:
                    _memoryRoundsDone = Mathf.Clamp(state.Round, 0, 2);
                    if (state.Ints.Count > 0)
                    {
                        _sequence.Clear(); _sequence.AddRange(state.Ints);
                    }
                    _memoryInput = 0;
                    ObjectiveText = "[ ] Round " + (_memoryRoundsDone + 1)
                                  + "/2 - repeat " + _sequence.Count + " pads (M = replay)";
                    StartCoroutine(ShowPattern()); // replay so resume is fair
                    break;
                case PuzzleModeType.Projectile:
                    _angle = Mathf.Clamp(state.Angle, 10f, 80f);
                    _power = Mathf.Clamp(state.Power, 6f, 22f);
                    _shots = state.Shots;
                    UpdateProjectileHud();
                    RefreshPreview();
                    break;
            }
        }

        // ---- AI hints --------------------------------------------------------
        /// <summary>Mode-specific hint used by AIAssistant (staged after the
        /// general level hint). Reveals the rule/next step, never auto-solves.</summary>
        public string HintText()
        {
            switch (_level.Mode)
            {
                case PuzzleModeType.Number:
                    return "AI: This sequence follows one rule - " + _sequenceRule
                         + ". Apply it once more to get the missing number.";
                case PuzzleModeType.Cube:
                {
                    int wrong = 0;
                    for (int i = 0; i < _cubeCurrent.Length; i++)
                        if (_cubeCurrent[i] != _cubeTarget[i]) wrong++;
                    return "AI: " + wrong + " cube(s) still differ from the TARGET pattern. "
                         + "Clicking a cube cycles its colour forward.";
                }
                case PuzzleModeType.Alphabet:
                    return "AI: The word has " + _word.Length + " letters and starts with '"
                         + _word[0] + "'. Next letter you need: '"
                         + _word[Mathf.Min(_letterProgress, _word.Length - 1)] + "'.";
                case PuzzleModeType.Memory:
                    return "AI: Press M to watch the pattern again. It has "
                         + _sequence.Count + " pads; you are at step "
                         + (_memoryInput + 1) + ".";
                case PuzzleModeType.Projectile:
                {
                    Vector3 v = PhysicsManager.VelocityToHit(_muzzle, _targetPos, 1.25f);
                    float angle = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
                    return "AI: Try about " + angle.ToString("0") + " degrees at power "
                         + v.magnitude.ToString("0.0") + ". Watch where the dotted arc ends.";
                }
                default:
                    return "AI: " + _level.Hint;
            }
        }

        private void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(0, i + 1);
                T tmp = list[i]; list[i] = list[j]; list[j] = tmp;
            }
        }
    }
}
