using UnityEngine;

namespace OceanExplorer
{
    /// <summary>Tileable procedural textures (noise, normal maps, foam, terrain and material textures).</summary>
    public static class TextureFactory
    {
        // ------------------------------------------------------------------ periodic noise
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 982451653;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffffff) / (float)0xffffff;
            }
        }

        static int Wrap(int v, int p) => ((v % p) + p) % p;

        /// <summary>Value noise that tiles with integer period <paramref name="period"/>.</summary>
        public static float PeriodicNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            float ux = fx * fx * (3f - 2f * fx), uy = fy * fy * (3f - 2f * fy);
            float a = Hash(Wrap(x0, period), Wrap(y0, period), seed);
            float b = Hash(Wrap(x0 + 1, period), Wrap(y0, period), seed);
            float c = Hash(Wrap(x0, period), Wrap(y0 + 1, period), seed);
            float d = Hash(Wrap(x0 + 1, period), Wrap(y0 + 1, period), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        /// <summary>Tileable fractal noise in [0,1] for uv in [0,1).</summary>
        public static float Fbm(float u, float v, int basePeriod, int octaves, int seed, float gain = 0.5f)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            int period = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * PeriodicNoise(u * period, v * period, period, seed + o * 31);
                norm += amp;
                amp *= gain;
                period *= 2;
            }
            return sum / norm;
        }

        /// <summary>Tileable cellular noise. Returns (F1, F2) distances in cell units.</summary>
        public static Vector2 Cellular(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            float f1 = 10f, f2 = 10f;
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                int gx = cx + i, gy = cy + j;
                int wx = Wrap(gx, cells), wy = Wrap(gy, cells);
                float px = gx + Hash(wx, wy, seed);
                float py = gy + Hash(wx, wy, seed + 17);
                float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                if (d < f1) { f2 = f1; f1 = d; }
                else if (d < f2) f2 = d;
            }
            return new Vector2(f1, f2);
        }

        static Texture2D New(int size, bool linear, string name, TextureFormat format = TextureFormat.RGBA32)
        {
            var tex = new Texture2D(size, size, format, true, linear)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            };
            return tex;
        }

        // ------------------------------------------------------------------ height -> normal
        public static Texture2D NormalFromHeight(float[,] h, float strength, string name)
        {
            int size = h.GetLength(0);
            var tex = New(size, true, name);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float l = h[Wrap(x - 1, size), y], r = h[Wrap(x + 1, size), y];
                float d = h[x, Wrap(y - 1, size)], u = h[x, Wrap(y + 1, size)];
                var n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                px[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Choppy wind-wave detail normal map for the ocean surface.</summary>
        public static Texture2D OceanNormal(int size = 512)
        {
            var h = new float[size, size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                // Directionally stretched noise gives wind-driven ripples
                float a = Fbm(u, v, 6, 5, 11, 0.55f);
                float b = Fbm(u + v * 0.3f, v, 12, 4, 23, 0.5f);
                float ridged = 1f - Mathf.Abs(Fbm(u, v, 8, 4, 41) * 2f - 1f);
                h[x, y] = a * 0.55f + b * 0.3f + ridged * ridged * 0.35f;
            }
            return NormalFromHeight(h, size / 18f, "T_OceanNormal");
        }

        public static Texture2D Foam(int size = 512)
        {
            var tex = New(size, true, "T_Foam");
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                Vector2 c = Cellular(u, v, 14, 5);
                Vector2 c2 = Cellular(u, v, 37, 9);
                float web = 1f - Mathf.Clamp01((c.y - c.x) * 4.5f);
                float bubbles = 1f - Mathf.Clamp01((c2.y - c2.x) * 3f);
                float n = Fbm(u, v, 8, 4, 77);
                float f = Mathf.Clamp01(web * 0.7f + bubbles * 0.45f + (n - 0.5f) * 0.6f);
                px[y * size + x] = new Color(f, f, f, f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D SoftCircle(int size = 128, float hardness = 0.2f)
        {
            var tex = New(size, false, "T_SoftCircle");
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((1f - d) / Mathf.Max(0.01f, 1f - hardness));
                a = a * a * (3f - 2f * a);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Foam particle sprite: soft blob with cellular holes.</summary>
        public static Texture2D FoamParticle(int size = 128)
        {
            var tex = New(size, false, "T_FoamParticle");
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                float dx = u * 2f - 1f, dy = v * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float edge = Mathf.Pow(Mathf.Clamp01(1f - d), 1.4f);
                float n = Fbm(u, v, 4, 4, 5);
                float n2 = Fbm(u, v, 9, 3, 11);
                Vector2 c = Cellular(u, v, 7, 3);
                float bubbles = Mathf.Clamp01(c.x * 1.4f);
                float a = Mathf.Clamp01(edge * Mathf.Clamp01((n * 0.75f + n2 * 0.45f) * 1.7f - 0.55f) * (0.6f + 0.4f * bubbles) * 1.6f);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Vertical paint scheme for the hull: antifouling, boot stripe, topsides. Alpha = smoothness.</summary>
        public static Texture2D HullPaint(float uvMinY, float uvMaxY, float waterline, Color bottom, Color stripe, Color topsides, Color sheerStripe)
        {
            const int h = 1024;
            // u = position along the hull, v = height: paint bands + weathering (scum line, run-off streaks, chips)
            const int w = 1024;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = "T_HullPaint", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float worldY = Mathf.Lerp(uvMinY, uvMaxY, v);
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float n = Fbm(u * 2f, v * 2f, 16, 4, 71);
                    float wobble = (Fbm(u, 0.5f, 64, 2, 73) - 0.5f) * 0.03f;
                    Color c;
                    float smooth;
                    if (worldY < waterline + 0.04f + wobble) { c = bottom * (0.8f + n * 0.35f); smooth = 0.18f + n * 0.1f; }
                    else if (worldY < waterline + 0.20f) { c = stripe; smooth = 0.75f; }
                    else if (worldY < waterline + 0.26f) { c = topsides; smooth = 0.8f; }
                    else if (worldY > 0.82f && worldY < 0.9f) { c = sheerStripe; smooth = 0.78f; }
                    else { c = topsides; smooth = 0.82f; }
                    // Brown-green scum just above the waterline
                    float scum = Mathf.Clamp01(1f - Mathf.Abs(worldY - (waterline + 0.3f + wobble)) / 0.09f) * Mathf.Clamp01(n * 1.6f - 0.3f);
                    c = Color.Lerp(c, new Color(0.42f, 0.4f, 0.28f), scum * 0.45f);
                    // Vertical run-off streaks from the deck edge
                    float streak = Mathf.Pow(Fbm(u * 1f, v * 0.06f, 180, 3, 77), 3f) * Mathf.Clamp01((worldY - waterline - 0.3f) / 0.6f);
                    c = Color.Lerp(c, c * new Color(0.82f, 0.78f, 0.7f), Mathf.Clamp01(streak * 2.2f) * 0.6f);
                    // Fine grime / paint variation
                    c *= 0.95f + n * 0.07f;
                    smooth *= 0.85f + n * 0.2f - streak * 0.3f;
                    c.a = Mathf.Clamp01(smooth);
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Research-vessel livery (u = along the hull, v = height): navy lower hull, white pinstripe,
        /// cyan + navy stripes, white topsides, dark rubbing strake at the sheer, plus weathering. Alpha = smoothness.
        /// </summary>
        public static Texture2D ResearchHullPaint(float uvMinY, float uvMaxY)
        {
            const int w = 1024, h = 1024;
            var navy = new Color(0.04f, 0.1f, 0.3f);
            var cyan = new Color(0.1f, 0.62f, 0.85f);
            var white = new Color(0.94f, 0.95f, 0.96f);
            var strake = new Color(0.18f, 0.2f, 0.23f);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = "T_ResearchHull", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float wy = Mathf.Lerp(uvMinY, uvMaxY, v);
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float n = Fbm(u * 2f, v * 2f, 16, 4, 71);
                    // Stripes sweep slightly upward towards the bow like on the reference vessel
                    float sweep = Mathf.Pow(u, 3f) * 0.35f;
                    float y0 = wy - sweep;
                    Color c;
                    float smooth;
                    if (y0 < 0.42f) { c = navy * (0.92f + n * 0.12f); smooth = 0.7f; }
                    else if (y0 < 0.47f) { c = white; smooth = 0.8f; }
                    else if (y0 < 0.55f) { c = cyan; smooth = 0.8f; }
                    else if (y0 < 0.58f) { c = navy; smooth = 0.8f; }
                    else { c = white; smooth = 0.82f; }
                    if (wy > 0.9f && wy < 1.0f + sweep * 0.2f && wy - sweep * 0.9f > 0.88f) { c = strake; smooth = 0.5f; }
                    if (wy < -0.05f) { c = Color.Lerp(navy, new Color(0.12f, 0.1f, 0.12f), 0.5f) * (0.9f + n * 0.1f); smooth = 0.3f; }
                    // Weathering: scum line, run-off streaks, small scuffs
                    float scum = Mathf.Clamp01(1f - Mathf.Abs(wy - 0.06f) / 0.08f) * Mathf.Clamp01(n * 1.6f - 0.3f);
                    c = Color.Lerp(c, new Color(0.35f, 0.38f, 0.3f), scum * 0.35f);
                    float streak = Mathf.Pow(Fbm(u, v * 0.06f, 180, 3, 77), 3f) * Mathf.Clamp01((wy - 0.6f) / 0.4f);
                    c = Color.Lerp(c, c * new Color(0.8f, 0.78f, 0.72f), Mathf.Clamp01(streak * 2.2f) * 0.55f);
                    c *= 0.96f + n * 0.06f;
                    c.a = Mathf.Clamp01(smooth * (0.85f + n * 0.2f) - streak * 0.25f);
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // ------------------------------------------------------------------ vegetation cards
        static void DrawBlade(Color[] px, int size, float baseX, float height, float width, float bend, Color baseCol, Color tipCol)
        {
            int steps = Mathf.CeilToInt(height * size);
            for (int s = 0; s < steps; s++)
            {
                float t = s / (float)steps;
                float y = t * height * size;
                float x = baseX * size + bend * size * t * t;
                float w = Mathf.Max(0.6f, width * size * (1f - t * 0.92f));
                Color c = Color.Lerp(baseCol * 0.55f, tipCol, Mathf.Pow(t, 0.7f));
                for (int dx = -Mathf.CeilToInt(w); dx <= Mathf.CeilToInt(w); dx++)
                {
                    int ix = Mathf.RoundToInt(x) + dx, iy = Mathf.RoundToInt(y);
                    if (ix < 0 || ix >= size || iy < 0 || iy >= size) continue;
                    float edge = Mathf.Clamp01(w - Mathf.Abs(dx) + 0.5f);
                    // Midrib shading gives the blade some volume
                    float rib = 1f - Mathf.Abs(dx) / (w + 1f) * 0.35f;
                    var col = c * rib;
                    col.a = Mathf.Max(px[iy * size + ix].a, edge);
                    px[iy * size + ix] = col;
                }
            }
        }

        /// <summary>Alpha-tested grass tuft for terrain detail rendering.</summary>
        public static Texture2D GrassBlades(int size, int seed, Color baseCol, Color tipCol)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "T_Grass", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(baseCol.r, baseCol.g, baseCol.b, 0f);
            var rnd = new System.Random(seed);
            int blades = 46;
            for (int b = 0; b < blades; b++)
            {
                float bx = 0.12f + (float)rnd.NextDouble() * 0.76f;
                float h = 0.45f + (float)rnd.NextDouble() * 0.53f;
                float bend = ((float)rnd.NextDouble() - 0.5f) * 0.35f;
                var tint = Color.Lerp(tipCol, baseCol, (float)rnd.NextDouble() * 0.6f);
                if (rnd.NextDouble() < 0.15) tint = Color.Lerp(tint, new Color(0.78f, 0.7f, 0.42f), 0.6f);
                DrawBlade(px, size, bx, h, 0.006f + (float)rnd.NextDouble() * 0.006f, bend, baseCol, tint);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Conifer branch card (top view): woody stem with needle sprays. Alpha = coverage.</summary>
        public static Texture2D PineBranchCard(int size, int seed)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "T_PineBranch", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            var dark = new Color(0.07f, 0.16f, 0.08f);
            var light = new Color(0.2f, 0.34f, 0.14f);
            for (int i = 0; i < px.Length; i++) px[i] = new Color(dark.r, dark.g, dark.b, 0f);
            var rnd = new System.Random(seed);
            void Line(float x0, float y0, float x1, float y1, float width, Color c)
            {
                int steps = Mathf.CeilToInt(Vector2.Distance(new Vector2(x0, y0), new Vector2(x1, y1)) * size * 1.5f) + 1;
                for (int s = 0; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    float x = Mathf.Lerp(x0, x1, t) * size, y = Mathf.Lerp(y0, y1, t) * size;
                    float w = width * size;
                    for (int dy = -Mathf.CeilToInt(w); dy <= Mathf.CeilToInt(w); dy++)
                    for (int dx = -Mathf.CeilToInt(w); dx <= Mathf.CeilToInt(w); dx++)
                    {
                        int ix = Mathf.RoundToInt(x) + dx, iy = Mathf.RoundToInt(y) + dy;
                        if (ix < 0 || ix >= size || iy < 0 || iy >= size) continue;
                        float a = Mathf.Clamp01(w - Mathf.Sqrt(dx * dx + dy * dy) + 0.6f);
                        if (a <= px[iy * size + ix].a) continue;
                        var col = c;
                        col.a = a;
                        px[iy * size + ix] = col;
                    }
                }
            }
            // Main stem along +Y (card length), twigs with needles on both sides
            for (int twig = 0; twig < 26; twig++)
            {
                float y = 0.06f + twig / 26f * 0.88f;
                float len = (0.38f - Mathf.Abs(y - 0.45f) * 0.45f) * (0.8f + (float)rnd.NextDouble() * 0.4f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float ex = 0.5f + side * len, ey = y + len * 0.55f;
                    for (int n = 0; n < 16; n++)
                    {
                        float t = n / 16f;
                        float nx = Mathf.Lerp(0.5f, ex, t), ny = Mathf.Lerp(y, ey, t);
                        float nl = 0.035f * (1f - t * 0.5f);
                        var nc = Color.Lerp(dark, light, (float)rnd.NextDouble() * 0.8f + t * 0.2f);
                        Line(nx, ny, nx + side * nl * 0.5f, ny + nl, 0.0035f, nc);
                        Line(nx, ny, nx - side * nl * 0.2f, ny + nl, 0.0035f, nc * 0.9f);
                    }
                    Line(0.5f, y, ex, ey, 0.004f, new Color(0.22f, 0.15f, 0.09f));
                }
            }
            Line(0.5f, 0f, 0.5f, 0.97f, 0.008f, new Color(0.25f, 0.17f, 0.1f));
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Broadleaf foliage card: overlapping ovate leaves with veins.</summary>
        public static Texture2D LeafClusterCard(int size, int seed)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "T_LeafCluster", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            var baseCol = new Color(0.12f, 0.24f, 0.08f);
            for (int i = 0; i < px.Length; i++) px[i] = new Color(baseCol.r, baseCol.g, baseCol.b, 0f);
            var rnd = new System.Random(seed);
            for (int l = 0; l < 70; l++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)rnd.NextDouble()) * 0.36f;
                float cx = 0.5f + Mathf.Cos(a) * d, cy = 0.5f + Mathf.Sin(a) * d;
                float rot = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float len = 0.06f + (float)rnd.NextDouble() * 0.035f, wid = len * 0.45f;
                var col = Color.Lerp(new Color(0.1f, 0.22f, 0.07f), new Color(0.32f, 0.46f, 0.16f), (float)rnd.NextDouble());
                int r = Mathf.CeilToInt(len * size);
                for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int ix = Mathf.RoundToInt(cx * size) + dx, iy = Mathf.RoundToInt(cy * size) + dy;
                    if (ix < 0 || ix >= size || iy < 0 || iy >= size) continue;
                    float lx = (dx * Mathf.Cos(rot) + dy * Mathf.Sin(rot)) / size;
                    float ly = (-dx * Mathf.Sin(rot) + dy * Mathf.Cos(rot)) / size;
                    float e = (lx * lx) / (len * len) + (ly * ly) / (wid * wid * (1f - lx / len * 0.6f));
                    if (e > 1f) continue;
                    float vein = Mathf.Abs(ly) < 0.0025f ? 0.75f : 1f;
                    var c = col * vein * (0.85f + 0.15f * (1f - e));
                    c.a = Mathf.Clamp01((1f - e) * 6f);
                    px[iy * size + ix] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D BarkAlbedo(int size = 256)
        {
            var tex = New(size, false, "T_Bark");
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                float ridges = Fbm(u, v * 0.15f, 12, 3, 61);
                float n = Fbm(u, v, 8, 4, 63);
                float t = Mathf.Pow(ridges, 2f) * 0.7f + n * 0.3f;
                var c = Color.Lerp(new Color(0.12f, 0.08f, 0.06f), new Color(0.42f, 0.33f, 0.25f), t);
                c.a = 0.2f;
                px[y * size + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Wildflower tuft: stems and leaves with coloured flower heads.</summary>
        public static Texture2D Wildflowers(int size, int seed, Color petal)
        {
            var leaf = new Color(0.3f, 0.42f, 0.15f);
            var tex = GrassBlades(size, seed + 100, leaf, new Color(0.5f, 0.6f, 0.25f));
            var px = tex.GetPixels();
            var rnd = new System.Random(seed);
            for (int f = 0; f < 7; f++)
            {
                float cx = (0.15f + (float)rnd.NextDouble() * 0.7f) * size;
                float cy = (0.55f + (float)rnd.NextDouble() * 0.38f) * size;
                float r = size * (0.035f + (float)rnd.NextDouble() * 0.025f);
                DrawBlade(px, size, cx / size, cy / size, 0.004f, 0f, leaf, leaf);
                for (int y = -(int)r - 1; y <= r + 1; y++)
                for (int x = -(int)r - 1; x <= r + 1; x++)
                {
                    int ix = (int)cx + x, iy = (int)cy + y;
                    if (ix < 0 || ix >= size || iy < 0 || iy >= size) continue;
                    float d = Mathf.Sqrt(x * x + y * y);
                    float ang = Mathf.Atan2(y, x);
                    float petals = r * (0.75f + 0.25f * Mathf.Cos(ang * 5f));
                    if (d > petals) continue;
                    Color c = d < r * 0.28f ? new Color(0.25f, 0.18f, 0.05f) : petal * (0.8f + 0.2f * (1f - d / r));
                    c.a = 1f;
                    px[iy * size + ix] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // ------------------------------------------------------------------ surfaces
        public static Texture2D Albedo(int size, Color a, Color b, int period, int seed, float contrast = 1f, string name = "T_Albedo", float detail = 0.3f)
        {
            var tex = New(size, false, name);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                float n = Fbm(u, v, period, 6, seed);
                float d = Fbm(u, v, period * 8, 3, seed + 99);
                float t = Mathf.Clamp01((n - 0.5f) * 2f * contrast + 0.5f + (d - 0.5f) * detail);
                Color c = Color.Lerp(a, b, t);
                px[y * size + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D RockAlbedo(int size = 512)
        {
            var tex = New(size, false, "T_Rock");
            var px = new Color[size * size];
            var dark = new Color(0.22f, 0.21f, 0.2f);
            var mid = new Color(0.43f, 0.41f, 0.38f);
            var light = new Color(0.62f, 0.6f, 0.56f);
            var moss = new Color(0.28f, 0.32f, 0.2f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                float n = Fbm(u, v, 4, 6, 3);
                Vector2 c = Cellular(u, v, 9, 7);
                float cracks = Mathf.Clamp01((c.y - c.x) * 6f);
                float strata = Mathf.Sin((v * 22f + n * 6f) * Mathf.PI) * 0.5f + 0.5f;
                Color col = Color.Lerp(dark, mid, n);
                col = Color.Lerp(col, light, strata * 0.25f * n);
                col *= Mathf.Lerp(0.55f, 1f, cracks);
                float m = Mathf.Clamp01((Fbm(u, v, 3, 4, 19) - 0.55f) * 4f);
                col = Color.Lerp(col, moss, m * 0.5f);
                col.a = 0.2f + cracks * 0.1f;
                px[y * size + x] = col;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D Wood(int size = 512, Color light = default, Color dark = default)
        {
            if (light == default) light = new Color(0.62f, 0.42f, 0.24f);
            if (dark == default) dark = new Color(0.36f, 0.21f, 0.1f);
            var tex = New(size, false, "T_Wood");
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                float n = Fbm(u, v, 3, 5, 51);
                float grain = Mathf.Sin((u * 40f + n * 8f + Fbm(u, v, 16, 2, 9) * 2f) * Mathf.PI);
                float t = Mathf.Pow(grain * 0.5f + 0.5f, 3f);
                // Plank seams every 1/6
                float seam = Mathf.Abs(Mathf.Repeat(u * 6f, 1f) - 0.5f) > 0.485f ? 0.45f : 1f;
                Color c = Color.Lerp(light, dark, t * 0.7f + n * 0.3f) * seam;
                c.a = 0.55f;
                px[y * size + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Anti-slip deck pattern (height used as normal map).</summary>
        public static Texture2D NonSkidNormal(int size = 256)
        {
            var h = new float[size, size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                Vector2 c = Cellular(u, v, 24, 13);
                h[x, y] = Mathf.Clamp01(1f - c.x * 1.6f) + Fbm(u, v, 32, 2, 4) * 0.25f;
            }
            return NormalFromHeight(h, size / 10f, "T_NonSkid_N");
        }

        public static Texture2D DetailNormal(int size, int period, float strength, int seed, string name)
        {
            var h = new float[size, size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                h[x, y] = Fbm((float)x / size, (float)y / size, period, 5, seed);
            return NormalFromHeight(h, strength, name);
        }
    }
}
