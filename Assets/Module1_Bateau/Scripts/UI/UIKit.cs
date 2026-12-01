using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OceanExplorer
{
    /// <summary>Runtime uGUI construction helpers and procedural sprites for the HUD and the dashboard screens.</summary>
    public static class UIKit
    {
        public static readonly Color Accent = new Color(0.25f, 0.82f, 1f);
        public static readonly Color AccentWarm = new Color(1f, 0.78f, 0.3f);
        public static readonly Color Danger = new Color(1f, 0.36f, 0.3f);
        public static readonly Color Ok = new Color(0.35f, 1f, 0.6f);
        public static readonly Color Panel = new Color(0.03f, 0.06f, 0.09f, 0.78f);
        public static readonly Color PanelLight = new Color(0.08f, 0.13f, 0.18f, 0.85f);
        public static readonly Color TextDim = new Color(0.62f, 0.72f, 0.8f);

        static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

        // ------------------------------------------------------------------ sprites
        static Sprite Cached(string key, System.Func<Sprite> make)
        {
            if (Sprites.TryGetValue(key, out var s) && s != null) return s;
            s = make();
            Sprites[key] = s;
            return s;
        }

        static Texture2D Tex(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        }

        /// <summary>9-sliced rounded rectangle.</summary>
        public static Sprite Rounded(int radius = 16)
        {
            return Cached("round" + radius, () =>
            {
                int size = radius * 2 + 4;
                var tex = Tex(size, size);
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
                tex.SetPixels(px);
                tex.Apply();
                float b = radius + 1;
                return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            });
        }

        /// <summary>9-sliced rounded outline.</summary>
        public static Sprite RoundedOutline(int radius = 16, float thickness = 2f)
        {
            return Cached($"outline{radius}_{thickness}", () =>
            {
                int size = radius * 2 + 4;
                var tex = Tex(size, size);
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float outer = Mathf.Clamp01(radius - d + 0.5f);
                    float inner = Mathf.Clamp01(radius - thickness - d + 0.5f);
                    px[y * size + x] = new Color(1f, 1f, 1f, outer - inner);
                }
                tex.SetPixels(px);
                tex.Apply();
                float b = radius + 1;
                return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            });
        }

        public static Sprite Circle(int size = 128, float softness = 1.5f)
        {
            return Cached($"circle{size}_{softness}", () =>
            {
                var tex = Tex(size, size);
                var px = new Color[size * size];
                float r = size * 0.5f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((r - d) / softness));
                }
                tex.SetPixels(px);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            });
        }

        public static Sprite Ring(int size = 256, float thickness = 3f)
        {
            return Cached($"ring{size}_{thickness}", () =>
            {
                var tex = Tex(size, size);
                var px = new Color[size * size];
                float r = size * 0.5f - 1f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f));
                    float a = Mathf.Clamp01(thickness * 0.5f - Mathf.Abs(d - (r - thickness * 0.5f)) + 0.5f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
                tex.SetPixels(px);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            });
        }

        /// <summary>Gauge face: tick marks along an arc from <paramref name="startDeg"/> sweeping <paramref name="sweepDeg"/> clockwise.</summary>
        public static Sprite GaugeTicks(int majorTicks, int minorPerMajor, float startDeg = 225f, float sweepDeg = 270f, int size = 512)
        {
            return Cached($"ticks{majorTicks}_{minorPerMajor}_{startDeg}_{sweepDeg}", () =>
            {
                var tex = Tex(size, size);
                var px = new Color[size * size];
                float c = size * 0.5f;
                float rOuter = c - 4f;
                int total = (majorTicks - 1) * minorPerMajor;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c, dy = y + 0.5f - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg; // 0 = up, clockwise positive
                    float rel = Mathf.Repeat(ang - (startDeg - 360f), 360f);
                    float a = 0f;
                    if (rel <= sweepDeg + 0.5f)
                    {
                        float t = rel / sweepDeg * total;
                        int nearest = Mathf.RoundToInt(t);
                        float angDist = Mathf.Abs(t - nearest) * sweepDeg / total * Mathf.Deg2Rad * d;
                        bool major = nearest % minorPerMajor == 0;
                        float len = major ? size * 0.075f : size * 0.04f;
                        float width = major ? 2.6f : 1.4f;
                        if (d < rOuter && d > rOuter - len) a = Mathf.Clamp01(width - angDist + 0.5f) * (major ? 1f : 0.6f);
                        // thin arc line
                        a = Mathf.Max(a, Mathf.Clamp01(1.2f - Mathf.Abs(d - rOuter + 1f)) * 0.5f);
                    }
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
                tex.SetPixels(px);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            });
        }

        /// <summary>Thick arc band used with Image.Filled (radial 360) for gauge fills.</summary>
        public static Sprite ArcBand(float thicknessRatio = 0.09f, int size = 512)
        {
            return Cached($"arcband{thicknessRatio}", () =>
            {
                var tex = Tex(size, size);
                var px = new Color[size * size];
                float c = size * 0.5f;
                float rOuter = c - size * 0.1f;
                float rInner = rOuter - size * thicknessRatio;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
                    float a = Mathf.Clamp01(Mathf.Min(rOuter - d, d - rInner) + 0.5f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
                tex.SetPixels(px);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            });
        }

        /// <summary>Radar sweep: conic gradient trailing behind the "up" direction.</summary>
        public static Sprite RadarSweep(int size = 512)
        {
            return Cached("sweep", () =>
            {
                var tex = Tex(size, size);
                var px = new Color[size * size];
                float c = size * 0.5f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c, dy = y + 0.5f - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg; // 0 = up, clockwise
                    float behind = Mathf.Repeat(-ang, 360f); // degrees behind the beam
                    float a = d < c - 2f ? Mathf.Pow(Mathf.Clamp01(1f - behind / 70f), 2.2f) * 0.55f : 0f;
                    if (behind < 1.2f && d < c - 2f) a = 0.9f;
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
                tex.SetPixels(px);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            });
        }

        /// <summary>Boat icon (arrow-like hull silhouette) pointing up.</summary>
        public static Sprite BoatIcon(int size = 64)
        {
            return Cached("boaticon", () =>
            {
                var tex = Tex(size, size);
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size;
                    float half = v < 0.65f ? 0.42f : 0.42f * Mathf.Sqrt(Mathf.Max(0f, 1f - (v - 0.65f) / 0.35f));
                    bool inside = v > 0.06f && v < 0.98f && Mathf.Abs(u) < half;
                    float edge = inside ? Mathf.Clamp01((half - Mathf.Abs(u)) * size * 0.5f) : 0f;
                    px[y * size + x] = new Color(1f, 1f, 1f, edge);
                }
                tex.SetPixels(px);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            });
        }

        public static Sprite Triangle(int size = 64)
        {
            return Cached("triangle", () =>
            {
                var tex = Tex(size, size);
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size;
                    float half = (1f - v) * 0.9f;
                    float a = Mathf.Clamp01((half - Mathf.Abs(u)) * size * 0.5f) * Mathf.Clamp01(v * size * 0.5f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
                tex.SetPixels(px);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            });
        }

        public static Sprite VerticalGradient(Color top, Color bottom)
        {
            return Cached($"grad{top}{bottom}", () =>
            {
                var tex = Tex(2, 64);
                for (int y = 0; y < 64; y++)
                {
                    var c = Color.Lerp(bottom, top, y / 63f);
                    tex.SetPixel(0, y, c);
                    tex.SetPixel(1, y, c);
                }
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, 2, 64), new Vector2(0.5f, 0.5f), 100f);
            });
        }

        // ------------------------------------------------------------------ elements
        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.layer = parent != null ? parent.gameObject.layer : 5;
            return (RectTransform)go.transform;
        }

        public static RectTransform Place(this RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static Image Image(Transform parent, string name, Sprite sprite, Color color, bool raycast = false)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sprite != null && sprite.border != Vector4.zero) img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Left, FontStyles style = FontStyles.Normal)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        public static Button Button(Transform parent, string name, string label, float fontSize, Color color, UnityEngine.Events.UnityAction onClick)
        {
            var img = Image(parent, name, Rounded(14), color, true);
            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            btn.onClick.AddListener(onClick);
            var t = Text(img.transform, "Label", label, fontSize, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            t.rectTransform.Stretch();
            return btn;
        }

        public static string Compass(float heading)
        {
            string[] names = { "N", "NE", "E", "SE", "S", "SO", "O", "NO" };
            return names[Mathf.RoundToInt(Mathf.Repeat(heading, 360f) / 45f) % 8];
        }
    }
}
