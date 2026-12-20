using System.Collections.Generic;
using UnityEngine;

namespace NeonMindLab
{
    /// <summary>
    /// Procedurally drawn, professional mode icons (256x256, anti-aliased
    /// edges via distance-based alpha). No imported art is required: every
    /// one of the 10 puzzle modes gets a distinct pictogram in its own pure
    /// theme colour + paired secondary colour on a deep-indigo rounded tile,
    /// used on the homepage cards, mode-select cards and HUD.
    /// </summary>
    public static class ModeIconFactory
    {
        private const int S = 256;
        private static readonly Dictionary<PuzzleModeType, Sprite> Cache =
            new Dictionary<PuzzleModeType, Sprite>();

        public static Sprite Get(PuzzleModeType mode)
        {
            Sprite cached;
            if (Cache.TryGetValue(mode, out cached) && cached != null) return cached;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color[S * S];
            Color accent = ModeCatalog.Accent(mode);
            Color second = ModeCatalog.Secondary(mode);
            Color ink = new Color(0.06f, 0.04f, 0.26f, 1f);       // deep indigo tile
            Color inkTop = new Color(0.16f, 0.11f, 0.48f, 1f);    // glossy top light

            // Rounded tile with vertical gloss gradient + accent rim.
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = Mathf.Max(34f - x, x - (S - 35f));
                float dy = Mathf.Max(34f - y, y - (S - 35f));
                float d = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f)
                                   + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f));
                float a = Mathf.Clamp01(1.5f - (d - 30f));
                if (dx <= 0f && dy <= 0f) a = 1f;
                Color c = Color.Lerp(ink, inkTop, y / (float)S);
                float rim = Mathf.Clamp01(1f - Mathf.Abs(d - 29f) / 3f);
                if (dx > 0f || dy > 0f) c = Color.Lerp(c, accent, rim * 0.9f);
                c.a = a;
                px[y * S + x] = c;
            }

            var cv = new Canvas(px);
            switch (mode)
            {
                case PuzzleModeType.LaserMirrors:
                    cv.Rect(28, 104, 34, 48, second);                       // emitter
                    cv.Disc(72, 128, 13, Color.white);
                    cv.Line(80, 128, 138, 178, accent, 11);                 // beam up
                    cv.Line(138, 178, 198, 96, accent, 11);                 // reflected
                    cv.Line(118, 158, 158, 198, Color.white, 13);           // mirror
                    cv.Ring(206, 88, 24, 9, second);                        // target
                    cv.Disc(206, 88, 8, Color.white);
                    break;
                case PuzzleModeType.Number:
                    Digit(cv, 1, 52, accent); Digit(cv, 2, 108, second); Digit(cv, 3, 164, Color.white);
                    break;
                case PuzzleModeType.Cube:
                    cv.Tri(128, 196, 58, 156, 128, 116, second);            // top face
                    cv.Tri(128, 196, 198, 156, 128, 116, accent);
                    cv.Tri(58, 156, 58, 72, 128, 32, accent);               // left face
                    cv.Tri(58, 156, 128, 116, 128, 32, Color.Lerp(accent, Color.black, 0.25f));
                    cv.Tri(198, 156, 198, 72, 128, 32, Color.white);        // right face
                    cv.Tri(198, 156, 128, 116, 128, 32, Color.Lerp(second, Color.white, 0.35f));
                    cv.Line(58, 156, 128, 196, Color.white, 5);
                    cv.Line(198, 156, 128, 196, Color.white, 5);
                    cv.Line(128, 116, 128, 32, Color.white, 5);
                    break;
                case PuzzleModeType.Alphabet:
                    cv.Line(58, 52, 104, 204, accent, 17);                  // A
                    cv.Line(104, 204, 150, 52, accent, 17);
                    cv.Line(76, 108, 132, 108, Color.white, 13);
                    cv.Line(168, 52, 168, 204, second, 16);                 // B stem
                    cv.Ring(188, 166, 30, 13, second);
                    cv.Ring(192, 92, 34, 13, second);
                    break;
                case PuzzleModeType.Gravity:
                    cv.Disc(128, 168, 46, accent);                          // planet
                    cv.Ring(128, 168, 62, 8, second);
                    cv.Disc(110, 184, 11, Color.white);
                    Arrow(cv, 66, 96, 66, 40, Color.white);
                    Arrow(cv, 128, 88, 128, 32, second);
                    Arrow(cv, 190, 96, 190, 40, Color.white);
                    break;
                case PuzzleModeType.Circuit:
                    cv.Line(52, 64, 52, 176, accent, 10);
                    cv.Line(52, 176, 128, 176, accent, 10);
                    cv.Line(128, 176, 128, 92, second, 10);
                    cv.Line(128, 92, 204, 92, second, 10);
                    cv.Line(204, 92, 204, 190, accent, 10);
                    Node(cv, 52, 64, accent); Node(cv, 128, 176, Color.white);
                    Node(cv, 204, 190, second); Node(cv, 128, 92, accent);
                    break;
                case PuzzleModeType.WeightBalance:
                    cv.Line(128, 56, 128, 196, Color.white, 12);            // post
                    cv.Line(44, 182, 212, 182, accent, 13);                 // beam
                    cv.Tri(128, 56, 92, 28, 164, 28, second);               // base
                    cv.Line(58, 182, 34, 118, second, 7);
                    cv.Line(58, 182, 82, 118, second, 7);
                    cv.Line(24, 118, 92, 118, accent, 11);                  // left pan
                    cv.Rect(42, 122, 32, 30, Color.white);
                    cv.Line(198, 182, 174, 118, second, 7);
                    cv.Line(198, 182, 222, 118, second, 7);
                    cv.Line(164, 118, 232, 118, accent, 11);                // right pan
                    cv.Disc(198, 138, 18, second);
                    cv.Disc(128, 196, 14, accent);
                    break;
                case PuzzleModeType.PlatformTiming:
                    cv.Rect(34, 84, 188, 24, accent);                       // deck
                    cv.Rect(34, 108, 188, 10, Color.white);
                    cv.Rect(102, 118, 52, 52, second);                      // crate
                    cv.Line(102, 118, 154, 170, Color.white, 7);
                    cv.Line(154, 118, 102, 170, Color.white, 7);
                    Arrow(cv, 58, 52, 112, 52, Color.white);
                    Arrow(cv, 198, 52, 144, 52, second);
                    cv.Line(52, 206, 204, 206, second, 8);                  // track
                    cv.Disc(70, 206, 9, Color.white); cv.Disc(128, 206, 9, accent);
                    cv.Disc(186, 206, 9, Color.white);
                    break;
                case PuzzleModeType.Memory:
                    for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                    {
                        Color col = (r * 3 + c) % 3 == 0 ? accent
                                  : (r * 3 + c) % 3 == 1 ? second : Color.white;
                        if (r == 1 && c == 1) col = Color.white;
                        cv.Rect(48 + c * 58, 48 + r * 58, 46, 46, col);
                    }
                    cv.Ring(128, 128, 34, 8, ink);
                    break;
                case PuzzleModeType.Projectile:
                    for (int i = 0; i <= 10; i++)                           // dotted arc
                    {
                        float t = i / 10f;
                        float x = Mathf.Lerp(58f, 202f, t);
                        float y = 72f + 150f * 4f * t * (1f - t) * 0.72f + 26f * t;
                        cv.Disc(x, y, 8, i % 2 == 0 ? accent : Color.white);
                    }
                    cv.Rect(26, 44, 46, 34, second);                        // cannon
                    cv.Line(58, 72, 96, 104, accent, 17);
                    cv.Disc(48, 40, 15, Color.white);
                    cv.Ring(206, 104, 30, 10, accent);                      // target
                    cv.Ring(206, 104, 16, 7, Color.white);
                    cv.Disc(206, 104, 7, second);
                    break;
            }

            tex.SetPixels(px);
            tex.Apply();
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, S, S),
                new Vector2(0.5f, 0.5f), 100f);
            Cache[mode] = sprite;
            return sprite;
        }

        private static void Node(Canvas cv, float x, float y, Color c)
        {
            cv.Disc(x, y, 19, c);
            cv.Disc(x, y, 8, Color.white);
        }

        private static void Arrow(Canvas cv, float x0, float y0, float x1, float y1, Color c)
        {
            cv.Line(x0, y0, x1, y1, c, 11);
            Vector2 dir = new Vector2(x1 - x0, y1 - y0).normalized;
            Vector2 side = new Vector2(-dir.y, dir.x);
            cv.Tri(x1 + dir.x * 14, y1 + dir.y * 14,
                   x1 + side.x * 15, y1 + side.y * 15,
                   x1 - side.x * 15, y1 - side.y * 15, c);
        }

        /// <summary>Seven-segment style digit (1/2/3) for the Number icon.</summary>
        private static void Digit(Canvas cv, int d, float x, Color c)
        {
            const float w = 40f, top = 196f, mid = 128f, bot = 60f;
            if (d != 1) cv.Line(x, top, x + w, top, c, 13);
            if (d == 2 || d == 3) cv.Line(x + w, top, x + w, mid, c, 13);
            if (d == 1) cv.Line(x + w * 0.5f, top, x + w * 0.5f, bot, c, 13);
            if (d != 1) cv.Line(x, mid, x + w, mid, c, 13);
            if (d == 2) cv.Line(x, mid, x, bot, c, 13);
            if (d == 3) cv.Line(x + w, mid, x + w, bot, c, 13);
            if (d != 1) cv.Line(x, bot, x + w, bot, c, 13);
        }

        /// <summary>Tiny software rasteriser over the icon pixel buffer.</summary>
        private sealed class Canvas
        {
            private readonly Color[] _px;
            public Canvas(Color[] px) { _px = px; }

            private void Blend(int x, int y, Color c, float a)
            {
                if (x < 0 || y < 0 || x >= S || y >= S || a <= 0f) return;
                Color dst = _px[y * S + x];
                Color outC = Color.Lerp(dst, c, Mathf.Clamp01(a));
                outC.a = Mathf.Max(dst.a, Mathf.Clamp01(a));
                _px[y * S + x] = outC;
            }

            public void Disc(float cx, float cy, float r, Color c)
            {
                for (int y = (int)(cy - r - 2); y <= cy + r + 2; y++)
                for (int x = (int)(cx - r - 2); x <= cx + r + 2; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    Blend(x, y, c, Mathf.Clamp01(r + 0.5f - d));
                }
            }

            public void Ring(float cx, float cy, float r, float width, Color c)
            {
                float outer = r + width * 0.5f;
                for (int y = (int)(cy - outer - 2); y <= cy + outer + 2; y++)
                for (int x = (int)(cx - outer - 2); x <= cx + outer + 2; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    Blend(x, y, c, Mathf.Clamp01(width * 0.5f + 0.5f - Mathf.Abs(d - r)));
                }
            }

            public void Rect(float x, float y, float w, float h, Color c)
            {
                for (int j = (int)y - 1; j <= y + h + 1; j++)
                for (int i = (int)x - 1; i <= x + w + 1; i++)
                {
                    float ax = Mathf.Clamp01(Mathf.Min(i - x, x + w - i) + 0.5f);
                    float ay = Mathf.Clamp01(Mathf.Min(j - y, y + h - j) + 0.5f);
                    Blend(i, j, c, Mathf.Min(ax, ay));
                }
            }

            public void Line(float x0, float y0, float x1, float y1, Color c, float width)
            {
                float minX = Mathf.Min(x0, x1) - width, maxX = Mathf.Max(x0, x1) + width;
                float minY = Mathf.Min(y0, y1) - width, maxY = Mathf.Max(y0, y1) + width;
                Vector2 a = new Vector2(x0, y0), b = new Vector2(x1, y1);
                for (int y = (int)minY; y <= maxY; y++)
                for (int x = (int)minX; x <= maxX; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a)
                                            / Mathf.Max(0.001f, (b - a).sqrMagnitude));
                    float d = Vector2.Distance(p, a + (b - a) * t);
                    Blend(x, y, c, Mathf.Clamp01(width * 0.5f + 0.5f - d));
                }
            }

            public void Tri(float x0, float y0, float x1, float y1,
                            float x2, float y2, Color c)
            {
                float minX = Mathf.Min(x0, Mathf.Min(x1, x2)) - 2;
                float maxX = Mathf.Max(x0, Mathf.Max(x1, x2)) + 2;
                float minY = Mathf.Min(y0, Mathf.Min(y1, y2)) - 2;
                float maxY = Mathf.Max(y0, Mathf.Max(y1, y2)) + 2;
                for (int y = (int)minY; y <= maxY; y++)
                for (int x = (int)minX; x <= maxX; x++)
                {
                    float d1 = Edge(x, y, x0, y0, x1, y1);
                    float d2 = Edge(x, y, x1, y1, x2, y2);
                    float d3 = Edge(x, y, x2, y2, x0, y0);
                    bool inside = (d1 >= 0 && d2 >= 0 && d3 >= 0)
                               || (d1 <= 0 && d2 <= 0 && d3 <= 0);
                    if (inside) Blend(x, y, c, 1f);
                }
            }

            private static float Edge(float px, float py, float ax, float ay,
                                      float bx, float by)
                => (px - ax) * (by - ay) - (py - ay) * (bx - ax);
        }
    }
}
