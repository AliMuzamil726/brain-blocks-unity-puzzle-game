using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NeonMindLab
{
    /// <summary>Profile frame tiers, unlocked as total stars grow.</summary>
    public enum ProfileFrameTier { Bronze = 0, Silver = 1, Gold = 2, Diamond = 3, Legendary = 4 }

    /// <summary>
    /// Animated profile frames: as the player earns stars (levels completed
    /// across all 10 modes, max 420) their profile frame upgrades
    /// Bronze -> Silver -> Gold -> Diamond -> Legendary, each with its own
    /// colours, glow strength and orbiting sparkle particles. The frame is
    /// drawn procedurally (no imported art) and shown on the homepage,
    /// profile screen, leaderboard and level-complete screen.
    /// </summary>
    public static class ProfileFrames
    {
        // Total-star thresholds for each tier (index = tier).
        public static readonly int[] StarThresholds = { 0, 30, 90, 180, 300 };

        public static ProfileFrameTier TierForStars(int totalStars)
        {
            ProfileFrameTier tier = ProfileFrameTier.Bronze;
            for (int i = 0; i < StarThresholds.Length; i++)
                if (totalStars >= StarThresholds[i]) tier = (ProfileFrameTier)i;
            return tier;
        }

        public static string Name(ProfileFrameTier tier) => tier.ToString().ToUpperInvariant();

        /// <summary>Player level shown with the frame: +1 every 10 stars.</summary>
        public static int PlayerLevel(int totalStars) => 1 + Mathf.Max(0, totalStars) / 10;

        public static bool HasNext(ProfileFrameTier tier) => (int)tier < StarThresholds.Length - 1;

        /// <summary>Human progress line, e.g. "GOLD frame - 42 stars to DIAMOND".</summary>
        public static string ProgressText(int totalStars)
        {
            ProfileFrameTier tier = TierForStars(totalStars);
            if (!HasNext(tier))
                return Name(tier) + " frame - max tier unlocked!";
            ProfileFrameTier next = (ProfileFrameTier)((int)tier + 1);
            int left = StarThresholds[(int)next] - totalStars;
            return Name(tier) + " frame - " + left + " stars to " + Name(next);
        }

        public static Color Primary(ProfileFrameTier tier)
        {
            switch (tier)
            {
                case ProfileFrameTier.Bronze: return new Color(1.9f, 0.95f, 0.30f); // HDR bloom
                case ProfileFrameTier.Silver: return new Color(1.7f, 1.85f, 2.2f);
                case ProfileFrameTier.Gold: return new Color(2.4f, 1.75f, 0.10f);
                case ProfileFrameTier.Diamond: return new Color(0.35f, 2.1f, 2.6f);
                default: return new Color(2.8f, 0.45f, 2.4f); // Legendary magenta HDR
            }
        }

        public static Color Secondary(ProfileFrameTier tier)
        {
            switch (tier)
            {
                case ProfileFrameTier.Bronze: return new Color(1f, 0.62f, 0.30f);
                case ProfileFrameTier.Silver: return Color.white;
                case ProfileFrameTier.Gold: return new Color(1f, 0.95f, 0.45f);
                case ProfileFrameTier.Diamond: return new Color(0.65f, 0.45f, 1f);
                default: return new Color(1f, 0.85f, 0.10f); // Legendary gold
            }
        }

        /// <summary>Orbiting sparkles: more (and faster) at higher tiers.</summary>
        public static int ParticleCount(ProfileFrameTier tier) => 4 + (int)tier * 4;
        public static float GlowStrength(ProfileFrameTier tier) => 0.65f + (int)tier * 0.22f; // strong glow

        // ---- procedural frame sprite ------------------------------------
        private const int S = 256;
        private static readonly Dictionary<ProfileFrameTier, Sprite> Cache =
            new Dictionary<ProfileFrameTier, Sprite>();

        /// <summary>Ring frame with tier gems; Diamond/Legendary get a crown,
        /// Legendary also gets side wings. Centre stays transparent so the
        /// avatar disc + initial letter show through.</summary>
        public static Sprite FrameSprite(ProfileFrameTier tier)
        {
            Sprite cached;
            if (Cache.TryGetValue(tier, out cached) && cached != null) return cached;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color[S * S];
            Color primary = Primary(tier), secondary = Secondary(tier);
            const float cx = 128f, cy = 120f, ringR = 86f;

            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                // Main metallic ring: gradient across its thickness + gloss top.
                float ring = Mathf.Clamp01(13f - Mathf.Abs(d - ringR));
                if (ring > 0f)
                {
                    float t = Mathf.Clamp01((d - (ringR - 12f)) / 24f);
                    Color c = Color.Lerp(primary, secondary, t);
                    if (y > cy + 40f) c = Color.Lerp(c, Color.white, 0.35f); // gloss
                    Blend(px, x, y, c, ring);
                }
                // Inner dark rim so the avatar pops.
                float rim = Mathf.Clamp01(4f - Mathf.Abs(d - (ringR - 15f)));
                if (rim > 0f) Blend(px, x, y, new Color(0.08f, 0.06f, 0.30f), rim);
            }

            // Gems around the ring: 4 bronze ... 12 legendary.
            int gems = 4 + (int)tier * 2;
            for (int i = 0; i < gems; i++)
            {
                float a = i * Mathf.PI * 2f / gems + Mathf.PI / 2f;
                float gx = cx + Mathf.Cos(a) * ringR, gy = cy + Mathf.Sin(a) * ringR;
                Disc(px, gx, gy, 11f, i % 2 == 0 ? secondary : Color.white);
                Disc(px, gx, gy, 5f, primary);
            }

            if (tier >= ProfileFrameTier.Diamond) // crown on top
            {
                for (int i = -1; i <= 1; i++)
                {
                    float bx = cx + i * 34f;
                    Tri(px, bx - 17f, 208f, bx + 17f, 208f, bx, 248f,
                        i == 0 ? secondary : primary);
                    Disc(px, bx, 250f, 7f, Color.white);
                }
                Rect(px, cx - 52f, 196f, 104f, 18f, primary);
                Disc(px, cx, 205f, 8f, tier == ProfileFrameTier.Legendary
                    ? BrainPalette.Red : BrainPalette.Cyan);
            }
            if (tier == ProfileFrameTier.Legendary) // rainbow side wings
            {
                for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 4; i++)
                {
                    float wy = 78f + i * 30f;
                    float len = 44f - i * 7f;
                    float x0 = cx + side * (ringR + 6f);
                    Tri(px, x0, wy, x0, wy + 24f, x0 + side * len, wy + 34f,
                        BrainPalette.Cycle(i + (side > 0 ? 4 : 0)));
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, S, S),
                new Vector2(0.5f, 0.5f), 100f);
            Cache[tier] = sprite;
            return sprite;
        }

        private static void Blend(Color[] px, int x, int y, Color c, float a)
        {
            if (x < 0 || y < 0 || x >= S || y >= S || a <= 0f) return;
            Color dst = px[y * S + x];
            Color outC = Color.Lerp(dst, c, Mathf.Clamp01(a));
            outC.a = Mathf.Max(dst.a, Mathf.Clamp01(a));
            px[y * S + x] = outC;
        }

        private static void Disc(Color[] px, float cx, float cy, float r, Color c)
        {
            for (int y = (int)(cy - r - 2); y <= cy + r + 2; y++)
            for (int x = (int)(cx - r - 2); x <= cx + r + 2; x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                Blend(px, x, y, c, Mathf.Clamp01(r + 0.5f - d));
            }
        }

        private static void Rect(Color[] px, float x, float y, float w, float h, Color c)
        {
            for (int j = (int)y; j <= y + h; j++)
            for (int i = (int)x; i <= x + w; i++) Blend(px, i, j, c, 1f);
        }

        private static void Tri(Color[] px, float x0, float y0, float x1, float y1,
                                float x2, float y2, Color c)
        {
            float minX = Mathf.Min(x0, Mathf.Min(x1, x2)) - 2;
            float maxX = Mathf.Max(x0, Mathf.Max(x1, x2)) + 2;
            float minY = Mathf.Min(y0, Mathf.Min(y1, y2)) - 2;
            float maxY = Mathf.Max(y0, Mathf.Max(y1, y2)) + 2;
            for (int y = (int)minY; y <= maxY; y++)
            for (int x = (int)minX; x <= maxX; x++)
            {
                float d1 = (x - x0) * (y1 - y0) - (y - y0) * (x1 - x0);
                float d2 = (x - x1) * (y2 - y1) - (y - y1) * (x2 - x1);
                float d3 = (x - x2) * (y0 - y2) - (y - y2) * (x0 - x2);
                if ((d1 >= 0 && d2 >= 0 && d3 >= 0) || (d1 <= 0 && d2 <= 0 && d3 <= 0))
                    Blend(px, x, y, c, 1f);
            }
        }
    }

    /// <summary>
    /// Live animated profile frame widget: pulsing glow halo, tier ring with
    /// gems/crown/wings, avatar disc with the player's initial, and sparkle
    /// particles orbiting the ring. Higher tiers glow stronger, sparkle more
    /// and pulse faster. Animates on unscaled time (works while paused).
    /// </summary>
    public class AnimatedProfileFrame : MonoBehaviour
    {
        private Image _glow, _glowOuter, _frame, _avatar;
        private Text _initial;
        private readonly List<RectTransform> _sparkles = new List<RectTransform>();
        private readonly List<Image> _sparkleImages = new List<Image>();
        private ProfileFrameTier _tier = ProfileFrameTier.Bronze;
        private float _size = 120f;
        private float _phase;

        /// <summary>Builds the widget under parent at pos with the given size.</summary>
        public static AnimatedProfileFrame Create(Transform parent, Vector2 pos,
                                                  float size, Font font)
        {
            var go = new GameObject("AnimatedProfileFrame");
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(size, size);
            var widget = go.AddComponent<AnimatedProfileFrame>();
            widget._size = size;
            widget.Build(font);
            return widget;
        }

        private Image Layer(string name, float scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(_size * scale, _size * scale);
            return img;
        }

        private void Build(Font font)
        {
            _glowOuter = Layer("GlowOuter", 2.1f);
            _glowOuter.sprite = GlowSprite();
            _glow = Layer("Glow", 1.65f);
            _glow.sprite = GlowSprite();
            _avatar = Layer("Avatar", 0.62f);
            _avatar.sprite = DiscSprite();
            _avatar.rectTransform.anchoredPosition = new Vector2(0f, -_size * 0.03f);
            var labelGo = new GameObject("Initial");
            labelGo.transform.SetParent(transform, false);
            _initial = labelGo.AddComponent<Text>();
            _initial.font = font;
            _initial.alignment = TextAnchor.MiddleCenter;
            _initial.fontStyle = FontStyle.Bold;
            _initial.raycastTarget = false;
            _initial.resizeTextForBestFit = true;
            _initial.resizeTextMinSize = 12;
            RectTransform lrt = labelGo.GetComponent<RectTransform>();
            lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0.5f);
            lrt.anchoredPosition = new Vector2(0f, -_size * 0.03f);
            lrt.sizeDelta = new Vector2(_size * 0.6f, _size * 0.6f);
            _frame = Layer("Frame", 1f);
            for (int i = 0; i < 20; i++) // max sparkles (Legendary), toggled per tier
            {
                Image s = Layer("Sparkle" + i, 0.09f);
                s.sprite = DiscSprite();
                _sparkles.Add(s.rectTransform);
                _sparkleImages.Add(s);
            }
        }

        /// <summary>Sets tier + avatar initial from the player's name/stars.</summary>
        public void SetProfile(string playerName, int totalStars)
        {
            _tier = ProfileFrames.TierForStars(totalStars);
            _frame.sprite = ProfileFrames.FrameSprite(_tier);
            _glow.color = WithAlpha(ProfileFrames.Primary(_tier),
                ProfileFrames.GlowStrength(_tier));
            _glowOuter.color = WithAlpha(ProfileFrames.Secondary(_tier),
                ProfileFrames.GlowStrength(_tier) * 0.55f);
            _avatar.color = Color.Lerp(new Color(0.10f, 0.08f, 0.38f),
                ProfileFrames.Primary(_tier), 0.35f);
            string initial = "?";
            if (!string.IsNullOrWhiteSpace(playerName))
                initial = playerName.Trim().Substring(0, 1).ToUpperInvariant();
            _initial.text = initial;
            _initial.fontSize = Mathf.RoundToInt(_size * 0.34f);
            _initial.resizeTextMaxSize = _initial.fontSize;
            _initial.color = Color.white;
            int count = ProfileFrames.ParticleCount(_tier);
            for (int i = 0; i < _sparkles.Count; i++)
            {
                bool on = i < count;
                _sparkles[i].gameObject.SetActive(on);
                if (on)
                    _sparkleImages[i].color = i % 3 == 0 ? Color.white
                        : i % 3 == 1 ? ProfileFrames.Secondary(_tier) * 1.6f
                                     : ProfileFrames.Primary(_tier);
            }
        }

        private void Update()
        {
            float speed = 1f + (int)_tier * 0.35f; // higher tier = livelier
            _phase += Time.unscaledDeltaTime * speed;
            float pulse = 1f + Mathf.Sin(_phase * 2.6f) * (0.035f + (int)_tier * 0.018f);
            _frame.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
            float glowPulse = 1f + Mathf.Sin(_phase * 2.6f + 0.6f) * 0.18f;
            _glow.rectTransform.localScale = new Vector3(glowPulse, glowPulse, 1f);
            _glow.rectTransform.localRotation =
                Quaternion.Euler(0f, 0f, _phase * 14f); // slow rotating halo
            Color g = _glow.color;
            g.a = ProfileFrames.GlowStrength(_tier)
                * (0.75f + 0.25f * Mathf.Sin(_phase * 3.1f));
            _glow.color = g;
            float outerPulse = 1f + Mathf.Sin(_phase * 2.6f + 1.4f) * 0.24f;
            _glowOuter.rectTransform.localScale = new Vector3(outerPulse, outerPulse, 1f);
            _glowOuter.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -_phase * 10f);
            Color og = _glowOuter.color;
            og.a = ProfileFrames.GlowStrength(_tier) * 0.55f
                * (0.65f + 0.35f * Mathf.Sin(_phase * 3.7f + 1f));
            _glowOuter.color = og;
            int count = ProfileFrames.ParticleCount(_tier);
            for (int i = 0; i < count && i < _sparkles.Count; i++)
            {
                float a = _phase * (0.9f + (int)_tier * 0.18f)
                        + i * Mathf.PI * 2f / count;
                float radius = _size * (0.46f + 0.05f * Mathf.Sin(_phase * 2f + i * 1.7f));
                _sparkles[i].anchoredPosition =
                    new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius - _size * 0.03f);
                float tw = 0.55f + 0.45f * Mathf.Sin(_phase * 4f + i * 2.3f);
                _sparkles[i].localScale = new Vector3(tw, tw, 1f);
                Color c = _sparkleImages[i].color;
                c.a = 0.35f + 0.65f * tw;
                _sparkleImages[i].color = c;
            }
        }

        private static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        private static Sprite _disc, _glowSprite;

        private static Sprite DiscSprite()
        {
            if (_disc != null) return _disc;
            _disc = RadialSprite(1f, 0.92f);
            return _disc;
        }

        private static Sprite GlowSprite()
        {
            if (_glowSprite != null) return _glowSprite;
            _glowSprite = RadialSprite(0.15f, 0f); // soft falloff halo
            return _glowSprite;
        }

        private static Sprite RadialSprite(float innerAlpha, float edgeStart)
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Mathf.Sqrt((x - s / 2f) * (x - s / 2f)
                                   + (y - s / 2f) * (y - s / 2f)) / (s / 2f);
                float a = d <= edgeStart ? innerAlpha
                    : innerAlpha * Mathf.Clamp01(1f - (d - edgeStart)
                        / Mathf.Max(0.001f, 1f - edgeStart));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s),
                new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
