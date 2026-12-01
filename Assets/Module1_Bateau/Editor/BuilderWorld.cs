using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanExplorer.EditorTools
{
    public static partial class SimulatorSceneBuilder
    {
        // World layout (metres, +Z = north, +X = east). The harbour is on the north coast of the main island.
        public static readonly Vector3 PlayerStart = new Vector3(-55.1f, 0f, -212f);
        static readonly Vector2 MainIsland = new Vector2(0f, -850f);
        static readonly Vector2 LighthouseIslet = new Vector2(1000f, 800f);
        static readonly Vector2 RocksCenter = new Vector2(220f, 150f);
        static readonly Rect ReserveRect = new Rect(560f, 80f, 320f, 280f);
        static Mesh[] rockMeshes;

        // ------------------------------------------------------------------ lighting & sky
        static Light CreateLighting(Mats m)
        {
            var env = Obj("Environment", null);
            var sunGo = Obj("Sun", env.transform);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.88f);
            sun.intensity = 2.1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.92f;
            sun.shadowBias = 0.02f;
            sun.shadowNormalBias = 0.12f;
            Vector3 toSun = Quaternion.Euler(-36f, 145f, 0f) * Vector3.forward;
            sunGo.transform.rotation = Quaternion.LookRotation(-toSun);

            var sky = env.AddComponent<SkyController>();
            sky.sun = sun;
            sky.Apply();

            RenderSettings.skybox = m.sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.05f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.9f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.00042f;

            void Probe(string name, Vector3 pos, Vector3 size, int importance)
            {
                var go = Obj(name, env.transform, pos);
                var p = go.AddComponent<ReflectionProbe>();
                p.mode = ReflectionProbeMode.Baked;
                p.size = size;
                p.resolution = 256;
                p.importance = importance;
                p.boxProjection = false;
                p.hdr = true;
            }
            Probe("Probe_Harbour", new Vector3(0f, 8f, -220f), new Vector3(520f, 90f, 320f), 2);
            Probe("Probe_Sea", new Vector3(400f, 15f, 400f), new Vector3(3000f, 300f, 3000f), 1);
            return sun;
        }

        static void CreateOcean(Mats m)
        {
            var ocean = Obj("Ocean", null);
            var sys = ocean.AddComponent<OceanSystem>();
            var mesh = Persist(MeshFactory.OceanGrid(142, 240f, 4500f, 0.4f));
            var surf = MeshObj("OceanSurface", ocean.transform, mesh, m.ocean, Vector3.zero, Vector3.zero, null, false);
            surf.GetComponent<MeshRenderer>().receiveShadows = true;
            sys.surface = surf.transform;
            sys.snapSize = 2f * 240f / 142f;
        }

        // ------------------------------------------------------------------ terrain
        static float Fbm(float x, float z, int seed, int octaves = 5)
        {
            float sum = 0f, amp = 1f, norm = 0f, f = 1f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Mathf.PerlinNoise(x * f + seed * 17.13f + 100f, z * f + seed * 9.71f + 100f);
                norm += amp;
                amp *= 0.5f;
                f *= 2.03f;
            }
            return sum / norm;
        }

        static float AngularNoise(float ang, int seed)
        {
            float v = 0f;
            for (int k = 1; k <= 5; k++)
                v += Mathf.Sin(ang * (k + 1) + seed * 1.7f * k) / (k * 1.3f);
            return v * 0.5f;
        }

        static float IslandHeight(float x, float z, Vector2 c, float r, float peak, float roughness, int seed, float steep, float noiseMask = 1f)
        {
            float dx = x - c.x, dz = z - c.y;
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            float ang = Mathf.Atan2(dz, dx);
            float rn = r * (1f + roughness * AngularNoise(ang, seed) * noiseMask);
            float d = dist / Mathf.Max(1f, rn);
            if (d >= 1.7f) return -1000f;
            if (d >= 1f)
            {
                float t = Mathf.SmoothStep(0f, 1f, (1.7f - d) / 0.7f);
                return Mathf.Lerp(-32f, -1.5f, t * t);
            }
            float tt = 1f - d;
            float prof = Mathf.Pow(Mathf.SmoothStep(0f, 1f, tt), steep);
            float wx = x + (Fbm(x * 0.004f, z * 0.004f, seed + 11, 3) - 0.5f) * 120f;
            float wz = z + (Fbm(x * 0.004f, z * 0.004f, seed + 17, 3) - 0.5f) * 120f;
            float ridged = 1f - Mathf.Abs(Fbm(wx * 0.006f, wz * 0.006f, seed + 3, 6) * 2f - 1f);
            float gullies = 1f - Mathf.Abs(Fbm(wx * 0.018f, wz * 0.018f, seed + 5, 4) * 2f - 1f);
            float bumps = (Fbm(x * 0.045f, z * 0.045f, seed + 9, 4) - 0.5f) * 2.4f;
            float inland = Mathf.Clamp01(tt * 5f);
            return -1.5f + (peak + 1.5f) * prof + ridged * ridged * 18f * tt * prof - gullies * gullies * 3.5f * prof * inland + bumps * inland;
        }

        static float Box01(float x, float z, float xMin, float xMax, float zMin, float zMax, float fade)
        {
            float fx = Mathf.Min(Mathf.Clamp01((x - xMin) / fade), Mathf.Clamp01((xMax - x) / fade));
            float fz = Mathf.Min(Mathf.Clamp01((z - zMin) / fade), Mathf.Clamp01((zMax - z) / fade));
            float f = Mathf.Min(fx, fz);
            return f * f * (3f - 2f * f);
        }

        public static float WorldHeight(float x, float z)
        {
            float h = -30f + (Fbm(x * 0.0025f, z * 0.0025f, 1, 4) - 0.5f) * 10f;
            float dx = x - MainIsland.x, dz = z - MainIsland.y;
            float ang = Mathf.Atan2(dz, dx) * Mathf.Rad2Deg;
            float harbourMask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(25f, 70f, Mathf.Abs(Mathf.DeltaAngle(ang, 90f))));
            h = Mathf.Max(h, IslandHeight(x, z, MainIsland, 700f, 62f, 0.22f, 1, 1.35f, harbourMask));
            h = Mathf.Max(h, IslandHeight(x, z, LighthouseIslet, 64f, 13f, 0.25f, 2, 0.55f));
            h = Mathf.Max(h, IslandHeight(x, z, new Vector2(-450f, 400f), 118f, 22f, 0.3f, 3, 1.1f));
            h = Mathf.Max(h, IslandHeight(x, z, new Vector2(350f, 720f), 86f, 14f, 0.3f, 4, 0.9f));
            h = Mathf.Max(h, IslandHeight(x, z, new Vector2(-1500f, 1450f), 560f, 72f, 0.25f, 5, 1.2f));
            h = Mathf.Max(h, IslandHeight(x, z, new Vector2(1650f, -1350f), 420f, 48f, 0.3f, 6, 1.2f));
            h = Mathf.Max(h, IslandHeight(x, z, new Vector2(-1650f, -600f), 300f, 35f, 0.35f, 7, 1.1f));

            // Shoal of the "Écueils" (awash rocks marked by the south cardinal buoy)
            float sd = Vector2.Distance(new Vector2(x, z), RocksCenter) / 60f;
            if (sd < 1f) h = Mathf.Max(h, Mathf.Lerp(-30f, 0.4f, Mathf.Pow(1f - sd, 0.7f)) + (Fbm(x * 0.05f, z * 0.05f, 8, 3) - 0.5f) * 2f);

            // Harbour: flat quay / village, dredged basin and approach channel
            float quay = Box01(x, z, -190f, 190f, -330f, -250f, 30f);
            h = Mathf.Lerp(h, 1.6f, quay);
            float basin = Box01(x, z, -112f, 112f, -253f, -110f, 7f);
            h = Mathf.Lerp(h, Mathf.Min(h, -6.5f), basin);
            float channel = Box01(x, z, -55f, 55f, -130f, 40f, 20f);
            h = Mathf.Lerp(h, Mathf.Min(h, -8f), channel);
            return h;
        }

        static Terrain CreateTerrain(Mats m)
        {
            const int res = 1025;
            const float size = 4000f, height = 140f, baseY = -70f;
            var td = new TerrainData { heightmapResolution = res };
            td.size = new Vector3(size, height, size);
            string tdPath = GenDir + "/TerrainData.asset";
            if (File.Exists(tdPath)) AssetDatabase.DeleteAsset(tdPath);
            AssetDatabase.CreateAsset(td, tdPath);
            var heights = new float[res, res];
            for (int iz = 0; iz < res; iz++)
            for (int ix = 0; ix < res; ix++)
            {
                float x = -size * 0.5f + ix / (float)(res - 1) * size;
                float z = -size * 0.5f + iz / (float)(res - 1) * size;
                heights[iz, ix] = Mathf.Clamp01((WorldHeight(x, z) - baseY) / height);
            }
            td.SetHeights(0, 0, heights);

            // Splat map
            int ar = 512;
            td.alphamapResolution = ar;
            td.terrainLayers = m.terrainLayers;
            int layers = m.terrainLayers.Length;
            var alpha = new float[ar, ar, layers];
            for (int iz = 0; iz < ar; iz++)
            for (int ix = 0; ix < ar; ix++)
            {
                float nx = (ix + 0.5f) / ar, nz = (iz + 0.5f) / ar;
                float h = td.GetInterpolatedHeight(nx, nz) + baseY;
                float steep = td.GetSteepness(nx, nz);
                float wx = -size * 0.5f + nx * size, wz = -size * 0.5f + nz * size;
                float n = Fbm(wx * 0.02f, wz * 0.02f, 11, 3);
                float seabed = Mathf.Clamp01((-1.5f - h) / 2f);
                float sand = Mathf.Clamp01(1f - Mathf.Abs(h - 0.5f) / (1.3f + n * 1.2f)) * (1f - seabed);
                if (wz < -262f && wz > -345f && Mathf.Abs(wx) < 200f) sand *= 0.25f; // village: grass and dirt paths
                float rock = Mathf.Clamp01((steep - 24f) / 12f) + Mathf.Clamp01((h - 45f) / 15f);
                rock = Mathf.Clamp01(rock) * (1f - seabed);
                float wet = Mathf.Clamp01(1f - Mathf.Abs(h + 0.4f) / 1.1f) * 0.8f;
                seabed = Mathf.Max(seabed, wet);
                float grass = Mathf.Clamp01(1f - sand - rock - seabed);
                if (h < 1.5f) { sand += grass; grass = 0f; }
                float forest = Mathf.Clamp01((Fbm(wx * 0.004f, wz * 0.004f, 21, 3) - 0.45f) * 8f) * Mathf.Clamp01((h - 4f) / 3f);
                float patches = Mathf.Clamp01((Fbm(wx * 0.03f, wz * 0.03f, 31, 4) - 0.55f) * 4f) * 0.6f;
                float dirt = layers > 4 ? grass * Mathf.Clamp01(forest * 0.45f + patches * 0.5f + Mathf.Clamp01((steep - 18f) / 10f) * 0.4f) : 0f;
                grass -= dirt;
                if (layers <= 4)
                {
                    // Dirt layer merged: its slope share (18-28 degrees) goes to rock, forest floor and patches stay grass
                    float toRock = grass * Mathf.Clamp01((steep - 18f) / 10f) * 0.4f;
                    grass -= toRock;
                    rock += toRock;
                }
                float sum = sand + grass + rock + seabed + dirt + 1e-4f;
                alpha[iz, ix, 0] = sand / sum;
                alpha[iz, ix, 1] = grass / sum;
                alpha[iz, ix, 2] = rock / sum;
                alpha[iz, ix, 3] = seabed / sum;
                if (layers > 4) alpha[iz, ix, 4] = dirt / sum;
            }
            td.SetAlphamaps(0, 0, alpha);

            // Trees
            var pine = MakeTreePrefab("Pine", m, true);
            var oak = MakeTreePrefab("Oak", m, false);
            td.treePrototypes = new[] { new TreePrototype { prefab = pine }, new TreePrototype { prefab = oak } };
            var trees = new List<TreeInstance>();
            var rnd = new System.Random(42);
            for (int i = 0; i < 26000 && trees.Count < 2600; i++)
            {
                float nx = (float)rnd.NextDouble(), nz = (float)rnd.NextDouble();
                float h = td.GetInterpolatedHeight(nx, nz) + baseY;
                if (h < 4f || h > 55f) continue;
                if (td.GetSteepness(nx, nz) > 26f) continue;
                float wx = -size * 0.5f + nx * size, wz = -size * 0.5f + nz * size;
                if (wz > -380f && wz < -200f && Mathf.Abs(wx) < 260f) continue; // keep the village clear
                if (Fbm(wx * 0.004f, wz * 0.004f, 21, 3) < 0.47f) continue;
                bool isPine = h > 18f || rnd.NextDouble() < 0.55;
                float s = 0.8f + (float)rnd.NextDouble() * 0.6f;
                trees.Add(new TreeInstance
                {
                    position = new Vector3(nx, (h - baseY) / height, nz),
                    prototypeIndex = isPine ? 0 : 1,
                    widthScale = s,
                    heightScale = s * (0.9f + (float)rnd.NextDouble() * 0.3f),
                    rotation = (float)rnd.NextDouble() * Mathf.PI * 2f,
                    color = Color.Lerp(new Color(0.8f, 0.85f, 0.75f), Color.white, (float)rnd.NextDouble()),
                    lightmapColor = Color.white,
                });
            }
            td.SetTreeInstances(trees.ToArray(), true);
            AddDetails(td, size, baseY, alpha, layers);
            EditorUtility.SetDirty(td);

            var go = Terrain.CreateTerrainGameObject(td);
            go.name = "Islands";
            go.transform.position = new Vector3(-size * 0.5f, baseY, -size * 0.5f);
            var terrain = go.GetComponent<Terrain>();
            var tmat = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")) { name = "M_Terrain" };
            terrain.materialTemplate = SaveMat(tmat);
            terrain.heightmapPixelError = 3f;
            terrain.basemapDistance = 250f;
            terrain.treeDistance = 1800f;
            terrain.treeBillboardDistance = 1800f;
            terrain.drawInstanced = true;
            terrain.shadowCastingMode = ShadowCastingMode.On;
            terrain.detailObjectDistance = 50f;
            terrain.detailObjectDensity = 0.4f;
            terrain.treeDistance = 600f;
            return terrain;
        }

        static void AddDetails(TerrainData td, float size, float baseY, float[,,] alpha, int layers)
        {
            var grassA = SaveTexture(TextureFactory.GrassBlades(256, 1, new Color(0.36f, 0.48f, 0.18f), new Color(0.72f, 0.78f, 0.42f)), "T_GrassBlades", clamp: true, maxSize: 256);
            var grassB = SaveTexture(TextureFactory.GrassBlades(256, 2, new Color(0.3f, 0.4f, 0.14f), new Color(0.8f, 0.76f, 0.45f)), "T_GrassTall", clamp: true, maxSize: 256);
            var poppy = SaveTexture(TextureFactory.Wildflowers(256, 3, new Color(0.85f, 0.12f, 0.06f)), "T_FlowersRed", clamp: true, maxSize: 256);
            var yellow = SaveTexture(TextureFactory.Wildflowers(256, 4, new Color(0.95f, 0.78f, 0.12f)), "T_FlowersYellow", clamp: true, maxSize: 256);
            var white = SaveTexture(TextureFactory.Wildflowers(256, 5, new Color(0.95f, 0.95f, 0.92f)), "T_FlowersWhite", clamp: true, maxSize: 256);
            DetailPrototype Proto(Texture2D t, float wMin, float wMax, float hMin, float hMax, Color healthy, Color dry) => new DetailPrototype
            {
                prototypeTexture = t,
                renderMode = DetailRenderMode.Grass,
                usePrototypeMesh = false,
                minWidth = wMin, maxWidth = wMax, minHeight = hMin, maxHeight = hMax,
                healthyColor = healthy, dryColor = dry, noiseSpread = 0.35f,
            };
            td.detailPrototypes = new[]
            {
                Proto(grassA, 0.7f, 1.3f, 0.35f, 0.7f, new Color(0.55f, 0.72f, 0.35f), new Color(0.72f, 0.74f, 0.42f)),
                Proto(grassB, 0.8f, 1.5f, 0.6f, 1.1f, new Color(0.5f, 0.66f, 0.3f), new Color(0.75f, 0.72f, 0.42f)),
                Proto(poppy, 0.35f, 0.55f, 0.35f, 0.6f, Color.white, new Color(0.9f, 0.85f, 0.8f)),
                Proto(yellow, 0.35f, 0.55f, 0.3f, 0.5f, Color.white, new Color(0.9f, 0.85f, 0.8f)),
                Proto(white, 0.3f, 0.5f, 0.25f, 0.45f, Color.white, new Color(0.9f, 0.9f, 0.85f)),
            };
            const int res = 2048;
            td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            td.SetDetailResolution(res, 32);
            var maps = new int[5][,];
            for (int i = 0; i < 5; i++) maps[i] = new int[res, res];
            int ar = alpha.GetLength(0);
            for (int iz = 0; iz < res; iz++)
            for (int ix = 0; ix < res; ix++)
            {
                float nx = (ix + 0.5f) / res, nz = (iz + 0.5f) / res;
                float wx = -size * 0.5f + nx * size, wz = -size * 0.5f + nz * size;
                float h = td.GetInterpolatedHeight(nx, nz) + baseY;
                if (h < 2.2f || h > 50f) continue;
                if (wz > -275f && wz < -240f && Mathf.Abs(wx) < 200f) continue; // quay
                float steep = td.GetSteepness(nx, nz);
                if (steep > 30f) continue;
                int ax = Mathf.Min(ar - 1, (int)(nx * ar)), az = Mathf.Min(ar - 1, (int)(nz * ar));
                float grassW = alpha[az, ax, 1] + (layers > 4 ? alpha[az, ax, 4] * 0.35f : 0f);
                if (grassW < 0.2f) continue;
                float clump = Fbm(wx * 0.08f, wz * 0.08f, 41, 3);
                float meadow = Fbm(wx * 0.012f, wz * 0.012f, 43, 3);
                maps[0][iz, ix] = Mathf.RoundToInt(Mathf.Clamp01(grassW * (0.75f + clump)) * 16f);
                maps[1][iz, ix] = Mathf.RoundToInt(Mathf.Clamp01((clump - 0.35f) * 2.5f) * grassW * 10f);
                float flowers = Mathf.Clamp01((meadow - 0.55f) * 6f) * grassW;
                maps[2][iz, ix] = Mathf.RoundToInt(flowers * Mathf.Clamp01((Fbm(wx * 0.05f, wz * 0.05f, 47, 2) - 0.45f) * 5f) * 4f);
                maps[3][iz, ix] = Mathf.RoundToInt(flowers * Mathf.Clamp01((Fbm(wx * 0.05f, wz * 0.05f, 53, 2) - 0.5f) * 5f) * 3f);
                maps[4][iz, ix] = Mathf.RoundToInt(Mathf.Clamp01((meadow - 0.4f) * 3f) * grassW * Mathf.Clamp01((Fbm(wx * 0.07f, wz * 0.07f, 59, 2) - 0.55f) * 6f) * 3f);
            }
            for (int i = 0; i < 5; i++) td.SetDetailLayer(0, 0, i, maps[i]);
        }

        // ------------------------------------------------------------------ scanned nature scatter (Poly Haven)
        const string NatureSettingsPath = Root + "/NatureScatterSettings.asset";

        /// <summary>Loads the scatter quantities, creating the asset with its default values the first time.</summary>
        static NatureScatterSettings LoadNatureSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<NatureScatterSettings>(NatureSettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<NatureScatterSettings>();
                AssetDatabase.CreateAsset(settings, NatureSettingsPath);
                AssetDatabase.SaveAssets();
            }
            return settings;
        }

        [MenuItem("Ocean Explorer/Réglages de la nature", priority = 1)]
        static void SelectNatureSettings()
        {
            Selection.activeObject = LoadNatureSettings();
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        static void ScatterNature(Terrain terrain)
        {
            if (!HasPH("rock_07", true)) return;
            var settings = LoadNatureSettings();
            var root = Obj("Nature_Scanned", null).transform;
            var td = terrain.terrainData;
            // Areas the camera sees up close along the route (w = share of the objects)
            var areas = new (Vector2 c, float r, int w)[]
            {
                (new Vector2(0f, -330f), 260f, 260),      // hills around the village
                (new Vector2(-450f, 400f), 130f, 120),    // western islet
                (new Vector2(350f, 720f), 100f, 90),      // middle islet
                (LighthouseIslet, 70f, 60),              // lighthouse islet
                (new Vector2(-300f, -380f), 200f, 120),   // main island slopes west of the harbour
                (new Vector2(300f, -380f), 200f, 120),    // and east
            };
            int totalWeight = 0;
            foreach (var area in areas) totalWeight += area.w;

            // Random dry-land position, outside the village waterfront
            bool RandomSpot(System.Random rnd, out Vector3 p, out Vector3 normal, out float steep)
            {
                int pick = rnd.Next(totalWeight), k = 0;
                while (pick >= areas[k].w) pick -= areas[k++].w;
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)rnd.NextDouble()) * areas[k].r;
                p = new Vector3(areas[k].c.x + Mathf.Cos(a) * d, 0f, areas[k].c.y + Mathf.Sin(a) * d);
                normal = Vector3.up;
                steep = 0f;
                p.y = GroundY(terrain, p);
                if (p.y < 1.2f) return false;
                if (p.z > -275f && p.z < -240f && Mathf.Abs(p.x) < 200f) return false;
                Vector3 local = p - terrain.transform.position;
                steep = td.GetSteepness(local.x / td.size.x, local.z / td.size.z);
                normal = td.GetInterpolatedNormal(local.x / td.size.x, local.z / td.size.z);
                return true;
            }

            // One random sequence per entry: changing a quantity does not move the other objects
            void Scatter(NatureScatterSettings.Entry[] entries, int seed, System.Func<System.Random, Vector3, float, bool> accepts,
                float sink, float minScale, float scaleRange, float cull, bool alignToGround, bool shadows = true)
            {
                for (int e = 0; e < entries.Length; e++)
                {
                    var entry = entries[e];
                    if (entry.quantity <= 0) continue;
                    if (PHModel(entry.model) == null)
                    {
                        Debug.LogWarning($"[Ocean Explorer] Nature : modèle introuvable « {entry.model} ».");
                        continue;
                    }
                    var rnd = new System.Random(seed + e);
                    int placed = 0;
                    for (int tries = entry.quantity * 200; placed < entry.quantity && tries > 0; tries--)
                    {
                        if (!RandomSpot(rnd, out var p, out var normal, out float steep) || !accepts(rnd, p, steep)) continue;
                        float yaw = (float)rnd.NextDouble() * 360f;
                        var go = PlacePH(entry.model, root, p - Vector3.up * sink, yaw, minScale + (float)rnd.NextDouble() * scaleRange, cull, false, null, shadows);
                        if (alignToGround) go.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal) * go.transform.rotation;
                        placed++;
                    }
                    if (placed < entry.quantity) Debug.LogWarning($"[Ocean Explorer] Nature : {placed}/{entry.quantity} « {entry.model} » placés (pas assez de place).");
                }
            }

            // Rocks favour steep ground, plants only grow on gentle slopes
            Scatter(settings.rocks, 7700, (rnd, p, steep) => steep > 24f || rnd.NextDouble() < 0.3, 0.25f, 1.2f, 2.4f, 0.01f, true);
            Scatter(settings.shrubs, 7800, (rnd, p, steep) => steep <= 24f, 0f, 0.8f, 0.8f, 0.02f, false);
            // Flowers are tiny: their shadow is invisible, so they cast none
            Scatter(settings.flowers, 7900, (rnd, p, steep) => steep <= 24f, 0f, 0.9f, 0.6f, 0.03f, false, false);
            Scatter(settings.trees, 8000, (rnd, p, steep) => p.y > 3f && steep < 18f, 0.1f, 0.8f, 0.5f, 0.015f, false);

            // Coastal boulders at the waterline (visible from the boat), shared between the 3 islets
            var islets = new (Vector2 c, float r)[] { (LighthouseIslet, 58f), (new Vector2(-450f, 400f), 112f), (new Vector2(350f, 720f), 82f) };
            for (int e = 0; e < settings.coastalRocks.Length; e++)
            {
                var entry = settings.coastalRocks[e];
                var rnd = new System.Random(8100 + e);
                for (int i = 0; i < entry.quantity; i++)
                {
                    var (c, r) = islets[(e + i) % islets.Length];
                    float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                    Vector3 p = new Vector3(c.x + Mathf.Cos(a) * r * (0.85f + (float)rnd.NextDouble() * 0.2f), 0f, c.y + Mathf.Sin(a) * r * (0.85f + (float)rnd.NextDouble() * 0.2f));
                    p.y = Mathf.Max(GroundY(terrain, p), -1.5f) - 0.4f;
                    if (PlacePH(entry.model, root, p, (float)rnd.NextDouble() * 360f, 2f + (float)rnd.NextDouble() * 3f, 0.006f, true) == null)
                    {
                        Debug.LogWarning($"[Ocean Explorer] Nature : modèle introuvable « {entry.model} ».");
                        break;
                    }
                }
            }
        }

        static Material treeBark, pineFoliage, leafFoliage;

        static GameObject MakeTreePrefab(string name, Mats m, bool pine)
        {
            if (treeBark == null)
            {
                var bark = SaveTexture(TextureFactory.BarkAlbedo(256), "T_Bark", maxSize: 256);
                treeBark = Lit("M_Bark_Tree", Color.white, 0.15f, 0f, bark, null, 1f, new Vector2(1f, 1f));
                Material Foliage(string matName, Texture2D tex, Color tint)
                {
                    var f = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = matName };
                    f.SetTexture("_BaseMap", tex);
                    f.SetColor("_BaseColor", tint);
                    f.SetFloat("_Smoothness", 0.12f);
                    f.SetFloat("_AlphaClip", 1f);
                    f.SetFloat("_Cutoff", 0.4f);
                    f.EnableKeyword("_ALPHATEST_ON");
                    f.SetFloat("_Cull", 0f);
                    f.doubleSidedGI = true;
                    f.renderQueue = (int)RenderQueue.AlphaTest;
                    f.SetOverrideTag("RenderType", "TransparentCutout");
                    f.enableInstancing = true;
                    return SaveMat(f);
                }
                var pineTex = SaveTexture(TextureFactory.PineBranchCard(512, 7), "T_PineBranch", clamp: true, maxSize: 512);
                var leafTex = SaveTexture(TextureFactory.LeafClusterCard(512, 9), "T_LeafCluster", clamp: true, maxSize: 512);
                pineFoliage = Foliage("M_PineFoliage", pineTex, new Color(0.85f, 0.95f, 0.85f));
                leafFoliage = Foliage("M_LeafFoliage", leafTex, Color.white);
            }
            var root = new GameObject(name);
            var mesh = Persist(MeshFactory.CardTree(pine, pine ? 11 : 13, pine ? 12f : 9f));
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = root.AddComponent<MeshRenderer>();
            r.sharedMaterials = new[] { treeBark, pine ? pineFoliage : leafFoliage };
            string path = $"{PrefabDir}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static float GroundY(Terrain t, Vector3 p) => t.SampleHeight(p) + t.transform.position.y;

        // ------------------------------------------------------------------ harbour & village
        static Mesh RockMesh(int i)
        {
            if (rockMeshes == null || rockMeshes[0] == null)
            {
                rockMeshes = new Mesh[8];
                rockColliders = null;
                for (int k = 0; k < rockMeshes.Length; k++)
                {
                    var mesh = MeshFactory.Rock(100 + k, 1f, 3, 0.32f, 0.7f);
                    // ~390 rocks in the scene: lighter Mesh LODs picked automatically with the distance
                    MeshLodUtility.GenerateMeshLods(mesh, 4);
                    rockMeshes[k] = Persist(mesh);
                }
            }
            return rockMeshes[Mathf.Abs(i) % rockMeshes.Length];
        }

        static Mesh[] rockColliders;

        static Mesh RockColliderMesh(int i)
        {
            if (rockColliders == null || rockColliders[0] == null)
            {
                rockColliders = new Mesh[8];
                for (int k = 0; k < rockColliders.Length; k++) rockColliders[k] = Persist(MeshFactory.Rock(100 + k, 1f, 1, 0.32f, 0.7f));
            }
            return rockColliders[Mathf.Abs(i) % rockColliders.Length];
        }

        static GameObject Rock(string name, Transform parent, Vector3 pos, float scale, Material mat, int seed, bool collider)
        {
            var go = MeshObj(name, parent, RockMesh(seed), mat, pos, new Vector3(0f, seed * 47f % 360f, 0f), Vector3.one * scale);
            if (collider)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = RockColliderMesh(seed);
                mc.convex = true;
                var o = go.AddComponent<Obstacle>();
                o.displayName = "les rochers";
                o.hardness = 1.2f;
            }
            return go;
        }

        static void Jetty(string name, Transform parent, Mats m, Vector3 center, Vector3 size, int seed)
        {
            var j = Obj(name, parent, center);
            Box("Cap", j.transform, new Vector3(size.x, 1.2f, size.z), m.concrete, new Vector3(0f, 2.0f, 0f), default, 0.03f);
            Box("Core", j.transform, new Vector3(size.x - 1f, 8f, size.z - 1f), m.stone, new Vector3(0f, -2.6f, 0f), default, 0.05f);
            AddBoxCollider(j, new Vector3(size.x + 6f, 12f, size.z + 6f), new Vector3(0f, -3.5f, 0f));
            var o = j.AddComponent<Obstacle>();
            o.displayName = "la jetée";
            o.hardness = 1.3f;
            // Armour stones along the sides
            var rnd = new System.Random(seed);
            bool alongX = size.x > size.z;
            float len = alongX ? size.x : size.z;
            for (float t = -len * 0.5f; t <= len * 0.5f; t += 3.2f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float off = (alongX ? size.z : size.x) * 0.5f + 1.2f + (float)rnd.NextDouble() * 1.5f;
                    Vector3 p = alongX ? new Vector3(t, -0.4f + (float)rnd.NextDouble() * 1.1f, side * off) : new Vector3(side * off, -0.4f + (float)rnd.NextDouble() * 1.1f, t);
                    Rock("Armour", j.transform, p, 1.6f + (float)rnd.NextDouble() * 1.4f, m.rock, rnd.Next(), false);
                }
            }
        }

        static void CreateHarbour(Mats m, Terrain terrain)
        {
            var harbour = Obj("Harbour", null);
            // Quay wall along the coast
            var quay = Obj("Quay", harbour.transform, new Vector3(0f, 0f, -258f));
            Box("Wall", quay.transform, new Vector3(380f, 9f, 12f), m.concrete, new Vector3(0f, -2.9f, 0f), default, 0.02f);
            AddBoxCollider(quay, new Vector3(380f, 12f, 12f), new Vector3(0f, -4f, 0f));
            quay.AddComponent<Obstacle>().displayName = "le quai";
            for (float x = -170f; x <= 170f; x += 12f)
                Cyl("Bollard", quay.transform, 0.18f, 0.22f, 0.5f, m.metalDark, new Vector3(x, 1.6f, 5.4f));

            // Breakwaters
            Jetty("Jetty_W", harbour.transform, m, new Vector3(-108f, 0f, -188f), new Vector3(8f, 0f, 130f), 1);
            Jetty("Jetty_WArm", harbour.transform, m, new Vector3(-70f, 0f, -127f), new Vector3(84f, 0f, 8f), 2);
            Jetty("Jetty_E", harbour.transform, m, new Vector3(108f, 0f, -188f), new Vector3(8f, 0f, 130f), 3);
            Jetty("Jetty_EArm", harbour.transform, m, new Vector3(70f, 0f, -127f), new Vector3(84f, 0f, 8f), 4);
            // Small harbour lights at the jetty heads
            HarbourLight(harbour.transform, m, new Vector3(-31f, 2.6f, -127f), m.lampGreen, new Color(0.2f, 3f, 0.4f), 0f);
            HarbourLight(harbour.transform, m, new Vector3(31f, 2.6f, -127f), m.lampRed, new Color(3f, 0.2f, 0.15f), 1.5f);

            // Main pier (the boat starts moored on its east side)
            Pier("Pier_Main", harbour.transform, m, new Vector3(-60f, 0f, -252f), 70f);
            Pier("Pier_East", harbour.transform, m, new Vector3(50f, 0f, -252f), 55f);

            // Moored boats
            MooredBoat(harbour.transform, m, new Vector3(57f, 0f, -222f), 0f, new Color(0.9f, 0.9f, 0.88f), 8.5f, false, 1);
            MooredBoat(harbour.transform, m, new Vector3(43f, 0f, -232f), 180f, new Color(0.1f, 0.3f, 0.5f), 9.5f, false, 2);
            MooredBoat(harbour.transform, m, new Vector3(57f, 0f, -205f), 0f, Color.white, 10f, true, 3);
            MooredBoat(harbour.transform, m, new Vector3(-67f, 0f, -230f), 180f, new Color(0.75f, 0.2f, 0.15f), 8f, false, 4);

            // Village
            var village = Obj("Village", harbour.transform);
            var rnd = new System.Random(7);
            for (int i = 0; i < 26; i++)
            {
                float x = -175f + i * 14f + (float)rnd.NextDouble() * 5f;
                float z = -272f - (float)rnd.NextDouble() * 30f - (i % 3) * 14f;
                Vector3 p = new Vector3(x, 0f, z);
                p.y = GroundY(terrain, p);
                House(village.transform, m, p, rnd);
            }
            // Harbour master's tower
            var tower = Obj("HarbourMaster", village.transform, new Vector3(-20f, 1.6f, -275f));
            Box("Body", tower.transform, new Vector3(6f, 11f, 6f), m.wall, new Vector3(0, 5.5f, 0), default, 0.02f);
            Box("Top", tower.transform, new Vector3(7f, 2.4f, 7f), m.windowDark, new Vector3(0, 12.2f, 0), default, 0.02f);
            MeshObj("Roof", tower.transform, Persist(MeshFactory.GableRoof(7f, 7f, 2f, 0.4f)), m.roof2, new Vector3(0, 13.4f, 0));
            Cyl("Mast", tower.transform, 0.08f, 0.05f, 6f, m.steel, new Vector3(2.5f, 13.4f, 2.5f));
        }

        static void HarbourLight(Transform parent, Mats m, Vector3 pos, Material lamp, Color c, float phase)
        {
            var go = Obj("HarbourLight", parent, pos);
            Cyl("Post", go.transform, 0.5f, 0.4f, 4.5f, m.white, Vector3.zero);
            var l = MeshObj("Lamp", go.transform, Persist(MeshFactory.RoundedBox(new Vector3(0.6f, 0.6f, 0.6f), 1f, 12)), lamp, new Vector3(0, 4.9f, 0));
            var bl = go.AddComponent<BlinkingLight>();
            bl.target = l.GetComponent<Renderer>();
            bl.color = c;
            bl.period = 4f;
            bl.phase = phase;
        }

        static void Pier(string name, Transform parent, Mats m, Vector3 root, float length)
        {
            var pier = Obj(name, parent, root);
            Box("Deck", pier.transform, new Vector3(4f, 0.3f, length), m.woodPier, new Vector3(0f, 1.25f, length * 0.5f), default, 0.02f);
            for (float z = 2f; z <= length; z += 5f)
            {
                Cyl("Pile", pier.transform, 0.2f, 0.2f, 8f, m.bark, new Vector3(-1.8f, -6.5f, z));
                Cyl("Pile", pier.transform, 0.2f, 0.2f, 8f, m.bark, new Vector3(1.8f, -6.5f, z));
                Cyl("Cleat", pier.transform, 0.08f, 0.1f, 0.25f, m.metalDark, new Vector3(1.75f, 1.4f, z + 2.5f));
                Cyl("Fender", pier.transform, 0.16f, 0.16f, 0.9f, m.fender, new Vector3(2.1f, 0.2f, z + 1.2f));
            }
            for (float z = 10f; z <= length; z += 20f)
            {
                Cyl("LampPost", pier.transform, 0.06f, 0.05f, 3.5f, m.metalDark, new Vector3(-1.7f, 1.4f, z));
                MeshObj("Lamp", pier.transform, Persist(MeshFactory.RoundedBox(new Vector3(0.25f, 0.3f, 0.25f), 0.5f, 8)), m.lampOff, new Vector3(-1.7f, 5f, z));
            }
            AddBoxCollider(pier, new Vector3(4.4f, 6f, length), new Vector3(0f, -1.6f, length * 0.5f));
            pier.AddComponent<Obstacle>().displayName = "le ponton";
        }

        static void House(Transform parent, Mats m, Vector3 p, System.Random rnd)
        {
            float w = 6f + (float)rnd.NextDouble() * 4f, d = 6f + (float)rnd.NextDouble() * 3f, h = 4.5f + (float)rnd.Next(0, 2) * 3f;
            var house = Obj("House", parent, p, new Vector3(0f, (float)rnd.Next(-6, 6), 0f));
            Box("Walls", house.transform, new Vector3(w, h + 1f, d), rnd.NextDouble() < 0.6 ? m.wall : m.wall2, new Vector3(0, h * 0.5f - 0.5f, 0), default, 0.02f);
            MeshObj("Roof", house.transform, Persist(MeshFactory.GableRoof(w, d, 2.2f, 0.4f)), m.roof, new Vector3(0, h, 0));
            // Stone plinth, door, framed windows with sills and shutters on every floor, chimney
            Box("Plinth", house.transform, new Vector3(w + 0.12f, 0.7f, d + 0.12f), m.stone, new Vector3(0, -0.15f, 0), default, 0.03f);
            Box("Eave", house.transform, new Vector3(w + 0.25f, 0.18f, d + 0.25f), m.white, new Vector3(0, h - 0.05f, 0), default, 0.05f);
            int floors = Mathf.Max(1, Mathf.RoundToInt((h - 1.5f) / 3f));
            for (int side = -1; side <= 1; side += 2)
            for (int f = 0; f < floors; f++)
            {
                float y = 1.6f + f * 3f;
                for (int i = 0; i < 3; i++)
                {
                    float x = -w * 0.3f + i * w * 0.3f;
                    if (f == 0 && i == 1 && side > 0)
                    {
                        Box("Door", house.transform, new Vector3(1.05f, 2.2f, 0.12f), m.bark, new Vector3(x, 0.95f, side * d * 0.5f), default, 0.04f);
                        Box("DoorFrame", house.transform, new Vector3(1.3f, 2.4f, 0.08f), m.white, new Vector3(x, 1.0f, side * (d * 0.5f - 0.01f)), default, 0.04f, false);
                        continue;
                    }
                    float z = side * d * 0.5f;
                    Box("Frame", house.transform, new Vector3(1.05f, 1.35f, 0.08f), m.white, new Vector3(x, y, z - side * 0.01f), default, 0.05f, false);
                    Box("Window", house.transform, new Vector3(0.85f, 1.15f, 0.1f), m.windowDark, new Vector3(x, y, z), default, 0.05f);
                    Box("Sill", house.transform, new Vector3(1.15f, 0.08f, 0.22f), m.stone, new Vector3(x, y - 0.68f, z + side * 0.06f), default, 0.1f, false);
                    Box("ShutterL", house.transform, new Vector3(0.45f, 1.2f, 0.05f), m.metalGreen, new Vector3(x - 0.75f, y, z + side * 0.04f), default, 0.05f, false);
                    Box("ShutterR", house.transform, new Vector3(0.45f, 1.2f, 0.05f), m.metalGreen, new Vector3(x + 0.75f, y, z + side * 0.04f), default, 0.05f, false);
                }
            }
            Box("Chimney", house.transform, new Vector3(0.6f, 1.6f, 0.6f), m.wall, new Vector3(w * 0.25f, h + 1.4f, 0f), default, 0.05f);
            Box("ChimneyCap", house.transform, new Vector3(0.75f, 0.12f, 0.75f), m.stone, new Vector3(w * 0.25f, h + 2.25f, 0f), default, 0.1f);
        }

        // ------------------------------------------------------------------ boats (static / traffic)
        static GameObject SimpleBoat(string name, Transform parent, Mats m, Color color, float length, bool sail, int seed)
        {
            var go = Obj(name, parent);
            var hs = MeshFactory.HullSettings.Default;
            hs.length = length;
            hs.halfBeam = length * 0.17f;
            hs.sheerMid = 0.75f;
            hs.sheerBow = 1.15f;
            hs.keelDepth = -0.6f;
            hs.stations = 24;
            var hullMat = new Material(m.gelcoat) { name = "M_Hull_" + name };
            hullMat.SetColor("_BaseColor", color);
            SaveMat(hullMat);
            MeshObj("Hull", go.transform, Persist(MeshFactory.Hull(hs)), hullMat);
            MeshObj("Deck", go.transform, Persist(MeshFactory.HullDeck(hs, 0.02f, 0.05f)), m.deck);
            if (sail)
            {
                Cyl("Mast", go.transform, 0.08f, 0.05f, length * 1.35f, m.steel, new Vector3(0, 0.8f, length * 0.12f));
                Box("Cabin", go.transform, new Vector3(length * 0.22f, 0.6f, length * 0.3f), m.gelcoat, new Vector3(0, 1.05f, -length * 0.05f), default, 0.2f);
                var main = Persist(MeshFactory.Sail(new Vector3(0, 1.4f, length * 0.1f), new Vector3(0, length * 1.3f, length * 0.12f), new Vector3(0, 1.5f, -length * 0.35f), 0.4f));
                MeshObj("Mainsail", go.transform, main, m.sail);
                var jib = Persist(MeshFactory.Sail(new Vector3(0, 1.1f, length * 0.47f), new Vector3(0, length * 1.2f, length * 0.14f), new Vector3(0.2f, 1.2f, length * 0.05f), 0.3f));
                MeshObj("Jib", go.transform, jib, m.sail);
                // Rigging: boom, forestay, backstay, shrouds
                Vector3 masthead = new Vector3(0, length * 1.35f + 0.8f, length * 0.12f);
                Tube("Boom", go.transform, new Vector3(0, 1.45f, length * 0.11f), new Vector3(0, 1.5f, -length * 0.36f), 0.05f, m.steel);
                Tube("Forestay", go.transform, new Vector3(0, 1.1f, length * 0.48f), masthead, 0.008f, m.steel, 6);
                Tube("Backstay", go.transform, new Vector3(0, 1.0f, -length * 0.49f), masthead, 0.008f, m.steel, 6);
                Tube("Shroud_L", go.transform, new Vector3(-length * 0.15f, 1.0f, length * 0.1f), masthead, 0.008f, m.steel, 6);
                Tube("Shroud_R", go.transform, new Vector3(length * 0.15f, 1.0f, length * 0.1f), masthead, 0.008f, m.steel, 6);
                Cyl("Pulpit", go.transform, 0.02f, 0.02f, 0.6f, m.steel, new Vector3(0, 1.1f, length * 0.45f));
            }
            else
            {
                Box("Console", go.transform, new Vector3(length * 0.25f, 1.2f, length * 0.22f), m.gelcoat, new Vector3(0, 1.3f, -length * 0.02f), default, 0.2f);
                Box("Screen", go.transform, new Vector3(length * 0.24f, 0.5f, 0.05f), m.glassDark, new Vector3(0, 2.1f, length * 0.08f), new Vector3(-25, 0, 0), 0.1f);
                Box("Bimini", go.transform, new Vector3(length * 0.3f, 0.06f, length * 0.32f), m.navy, new Vector3(0, 2.6f, -length * 0.05f), default, 0.3f);
                Box("Outboard", go.transform, new Vector3(0.45f, 0.8f, 0.5f), m.black, new Vector3(0, 0.5f, -length * 0.5f - 0.2f), default, 0.4f);
            }
            var bob = go.AddComponent<FloatingBob>();
            bob.footprint = new Vector2(hs.halfBeam * 2f, length);
            bob.draft = 0.05f;
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            AddBoxCollider(go, new Vector3(hs.halfBeam * 2f, 2.2f, length), new Vector3(0, 0.3f, 0));
            go.AddComponent<Obstacle>().displayName = "un bateau amarré";
            return go;
        }

        static void MooredBoat(Transform parent, Mats m, Vector3 pos, float yaw, Color color, float length, bool sail, int seed)
        {
            var b = SimpleBoat("Moored_" + seed, parent, m, color, length, sail, seed);
            b.transform.position = pos;
            b.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        static Material wakeMaterial;

        static void CreateTraffic(Mats m)
        {
            wakeMaterial = m.particleFoam;
            var traffic = Obj("Traffic", null);
            // Trawler
            var trawler = Obj("Trawler_MarieGalante", traffic.transform, new Vector3(-300f, 0f, 300f), new Vector3(0, 110f, 0));
            var hs = MeshFactory.HullSettings.Default;
            hs.length = 15f; hs.halfBeam = 2.4f; hs.sheerMid = 1.5f; hs.sheerBow = 2.4f; hs.keelDepth = -1.4f; hs.transomKeel = -1.0f; hs.chineHeight = -0.6f; hs.stations = 30;
            MeshObj("Hull", trawler.transform, Persist(MeshFactory.Hull(hs)), m.trawlerHull);
            MeshObj("Deck", trawler.transform, Persist(MeshFactory.HullDeck(hs, 0.02f, 0.06f)), m.trawlerRed);
            Box("Wheelhouse", trawler.transform, new Vector3(3.2f, 2.6f, 3.6f), m.white, new Vector3(0, 3.1f, 2.5f), default, 0.1f);
            Box("Windows", trawler.transform, new Vector3(3.25f, 0.8f, 3.65f), m.windowDark, new Vector3(0, 3.7f, 2.5f), default, 0.1f);
            Box("Roof", trawler.transform, new Vector3(3.5f, 0.2f, 3.9f), m.trawlerRed, new Vector3(0, 4.5f, 2.5f), default, 0.1f);
            Cyl("Mast", trawler.transform, 0.15f, 0.1f, 9f, m.white, new Vector3(0, 4.5f, 1.5f));
            Tube("Boom_L", trawler.transform, new Vector3(0, 5f, 1.5f), new Vector3(-6f, 3.2f, -1f), 0.08f, m.steel);
            Tube("Boom_R", trawler.transform, new Vector3(0, 5f, 1.5f), new Vector3(6f, 3.2f, -1f), 0.08f, m.steel);
            Box("Gantry", trawler.transform, new Vector3(4f, 3f, 0.3f), m.trawlerRed, new Vector3(0, 3.2f, -6.5f), default, 0.05f);
            SetupTraffic(trawler, "Chalutier Marie-Galante", new Vector2(4.8f, 15f), 7f, new[]
            {
                new Vector3(-300f, 0f, 300f), new Vector3(420f, 0f, -60f), new Vector3(980f, 0f, 260f), new Vector3(420f, 0f, 600f),
            });

            // Sailboat
            var sailboat = SimpleBoat("Voilier_Alize", traffic.transform, m, Color.white, 10f, true, 9);
            sailboat.transform.position = new Vector3(-650f, 0f, 150f);
            Object.DestroyImmediate(sailboat.GetComponent<Obstacle>());
            sailboat.GetComponent<FloatingBob>().heel = 9f;
            SetupTraffic(sailboat, "Voilier Alizé", new Vector2(3.4f, 10f), 4.5f, new[]
            {
                new Vector3(-650f, 0f, 150f), new Vector3(-250f, 0f, 640f), new Vector3(-760f, 0f, 860f),
            });
        }

        static void SetupTraffic(GameObject go, string label, Vector2 footprint, float knots, Vector3[] route)
        {
            var bob = go.GetComponent<FloatingBob>();
            if (bob == null) bob = go.AddComponent<FloatingBob>();
            bob.footprint = footprint;
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            if (go.GetComponent<BoxCollider>() == null) AddBoxCollider(go, new Vector3(footprint.x, 3f, footprint.y), new Vector3(0, 0.5f, 0));
            var o = go.GetComponent<Obstacle>();
            if (o == null) o = go.AddComponent<Obstacle>();
            o.displayName = label;
            o.hardness = 1f;
            var t = go.AddComponent<TrafficBoat>();
            t.route = route;
            t.speedKnots = knots;
            t.wake = Particles("Wake", go.transform, new Vector3(0f, 0f, -footprint.y * 0.52f), Vector3.zero, wakeMaterial, 5f, 8f, 0.1f, 0.3f, 1.2f, 2f, 0f, 800,
                new Color(1f, 1f, 1f, 0.35f), true, ParticleSystemShapeType.Box, new Vector3(footprint.x * 0.7f, 0.05f, 0.5f), 3f);
            var rt = go.AddComponent<RadarTarget>();
            rt.label = label;
            rt.kind = RadarTargetKind.Vessel;
            rt.chartColor = new Color(1f, 0.85f, 0.3f);
        }

        // ------------------------------------------------------------------ lighthouse
        static void CreateLighthouse(Mats m, Terrain terrain)
        {
            Vector3 basePos = new Vector3(LighthouseIslet.x, 0f, LighthouseIslet.y);
            basePos.y = GroundY(terrain, basePos) - 0.5f;
            var lh = Obj("Lighthouse", null, basePos);
            Cyl("Base", lh.transform, 4.2f, 3.8f, 2.5f, m.stone, Vector3.zero, default, 32);
            float y = 2.5f;
            const float segH = 4.2f;
            for (int i = 0; i < 4; i++)
            {
                float r0 = Mathf.Lerp(2.6f, 1.8f, i / 4f), r1 = Mathf.Lerp(2.6f, 1.8f, (i + 1) / 4f);
                Cyl("Tower" + i, lh.transform, r0, r1, segH, i % 2 == 0 ? m.lighthouseWhite : m.lighthouseRed, new Vector3(0, y, 0), default, 32);
                y += segH;
            }
            Cyl("Gallery", lh.transform, 2.5f, 2.5f, 0.3f, m.metalDark, new Vector3(0, y, 0), default, 32);
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                Cyl("Railing", lh.transform, 0.04f, 0.04f, 1f, m.metalDark, new Vector3(Mathf.Cos(a) * 2.4f, y + 0.3f, Mathf.Sin(a) * 2.4f), default, 6);
            }
            MeshObj("RailTop", lh.transform, Persist(MeshFactory.Torus(2.4f, 0.04f, 48, 6)), m.metalDark, new Vector3(0, y + 1.3f, 0));
            var lantern = Cyl("Lantern", lh.transform, 1.5f, 1.5f, 2.2f, m.glass, new Vector3(0, y + 0.3f, 0), default, 24);
            var lamp = MeshObj("Lamp", lh.transform, Persist(MeshFactory.RoundedBox(new Vector3(0.9f, 0.9f, 0.9f), 1f, 12)), m.lampYellow, new Vector3(0, y + 1.4f, 0));
            Cyl("Dome", lh.transform, 1.65f, 0.25f, 1.3f, m.lighthouseRed, new Vector3(0, y + 2.5f, 0), default, 24);
            Cyl("Vent", lh.transform, 0.18f, 0.12f, 0.6f, m.metalDark, new Vector3(0, y + 3.8f, 0), default, 12);
            var beam = Obj("Beam", lh.transform, new Vector3(0, y + 1.4f, 0));
            var spot = beam.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = 300f;
            spot.spotAngle = 12f;
            spot.intensity = 6f;
            spot.color = new Color(1f, 0.92f, 0.7f);
            spot.shadows = LightShadows.None;
            beam.AddComponent<Rotator>().degreesPerSecond = new Vector3(0, 40f, 0);
            var bl = lamp.AddComponent<BlinkingLight>();
            bl.target = lamp.GetComponent<Renderer>();
            bl.color = new Color(4f, 3.2f, 1.2f);
            bl.period = 5f;
            bl.duty = 0.5f;
            // Keeper's house
            var house = Obj("KeeperHouse", lh.transform, new Vector3(7f, 0f, -3f), new Vector3(0, 20f, 0));
            Box("Walls", house.transform, new Vector3(6f, 3.5f, 4.5f), m.lighthouseWhite, new Vector3(0, 1.5f, 0), default, 0.02f);
            MeshObj("Roof", house.transform, Persist(MeshFactory.GableRoof(6f, 4.5f, 1.8f, 0.3f)), m.lighthouseRed, new Vector3(0, 3.25f, 0));
            var rt = lh.AddComponent<RadarTarget>();
            rt.label = "Phare de l'Îlot";
            rt.kind = RadarTargetKind.Landmark;
            rt.chartColor = new Color(1f, 0.95f, 0.5f);
        }

        // ------------------------------------------------------------------ rocks
        static void CreateRocks(Mats m)
        {
            var rocks = Obj("Rocks", null);
            var rnd = new System.Random(5);
            // Écueils (awash rocks near the cardinal buoy)
            for (int i = 0; i < 16; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float r = (float)rnd.NextDouble() * 32f;
                Vector3 p = new Vector3(RocksCenter.x + Mathf.Cos(a) * r, -1.2f + (float)rnd.NextDouble() * 1.4f, RocksCenter.y + Mathf.Sin(a) * r);
                var go = Rock("Ecueil", rocks.transform, p, 2.2f + (float)rnd.NextDouble() * 3.5f, m.rock, rnd.Next(), true);
                go.GetComponent<Obstacle>().displayName = "les écueils";
                if (i % 4 == 0)
                {
                    var t = go.AddComponent<RadarTarget>();
                    t.label = "Écueil";
                    t.kind = RadarTargetKind.Rock;
                    t.chartColor = new Color(0.3f, 0.25f, 0.2f);
                }
            }
            // Rocks around the lighthouse islet
            for (int i = 0; i < 26; i++)
            {
                float a = i / 26f * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.2f;
                float r = 52f + (float)rnd.NextDouble() * 16f;
                Vector3 p = new Vector3(LighthouseIslet.x + Mathf.Cos(a) * r, -1.5f + (float)rnd.NextDouble() * 2f, LighthouseIslet.y + Mathf.Sin(a) * r);
                Rock("IsletRock", rocks.transform, p, 2.5f + (float)rnd.NextDouble() * 3f, m.rock, rnd.Next(), true);
            }
            // Scattered isolated rocks
            Vector3[] isolated = { new Vector3(-250f, -0.8f, 120f), new Vector3(520f, -1f, 520f), new Vector3(650f, -1f, 560f), new Vector3(-120f, -1f, 520f), new Vector3(1180f, -1f, 600f) };
            foreach (var p in isolated)
                for (int k = 0; k < 3; k++)
                    Rock("Rock", rocks.transform, p + new Vector3((float)rnd.NextDouble() * 8f, 0f, (float)rnd.NextDouble() * 8f), 2f + (float)rnd.NextDouble() * 2.5f, m.rock, rnd.Next(), true);
        }

        // ------------------------------------------------------------------ buoys, gates, zones
        enum BuoyKind { Port, Starboard, SouthCardinal, Special }

        static GameObject Buoy(Transform parent, Mats m, string label, BuoyKind kind, Vector3 pos)
        {
            var go = Obj("Buoy_" + label, parent, pos);
            Material body = kind == BuoyKind.Port ? m.buoyRed : kind == BuoyKind.Starboard ? m.buoyGreen : m.buoyYellow;
            if (kind == BuoyKind.SouthCardinal)
            {
                Cyl("Float", go.transform, 0.9f, 0.9f, 0.6f, m.buoyBlack, new Vector3(0, -0.5f, 0), default, 24);
                Cyl("FloatTop", go.transform, 0.9f, 0.9f, 0.4f, m.buoyYellow, new Vector3(0, 0.1f, 0), default, 24);
                Cyl("Pillar", go.transform, 0.35f, 0.3f, 1.2f, m.buoyYellow, new Vector3(0, 0.5f, 0), default, 16);
                Cyl("PillarTop", go.transform, 0.3f, 0.25f, 0.9f, m.buoyBlack, new Vector3(0, 1.7f, 0), default, 16);
                Cyl("Topmark1", go.transform, 0.32f, 0.0f, 0.45f, m.buoyBlack, new Vector3(0, 3.05f, 0), new Vector3(180, 0, 0), 16);
                Cyl("Topmark2", go.transform, 0.32f, 0.0f, 0.45f, m.buoyBlack, new Vector3(0, 3.55f, 0), new Vector3(180, 0, 0), 16);
                Cyl("Pole", go.transform, 0.04f, 0.04f, 1f, m.buoyBlack, new Vector3(0, 2.6f, 0), default, 6);
            }
            else
            {
                Cyl("Float", go.transform, 0.75f, 0.75f, 0.9f, body, new Vector3(0, -0.55f, 0), default, 24);
                Cyl("Tower", go.transform, 0.45f, 0.32f, 1.6f, body, new Vector3(0, 0.35f, 0), default, 16);
                if (kind == BuoyKind.Port) Cyl("Topmark", go.transform, 0.28f, 0.28f, 0.5f, body, new Vector3(0, 2.1f, 0), default, 16);
                else if (kind == BuoyKind.Starboard) Cyl("Topmark", go.transform, 0.35f, 0f, 0.6f, body, new Vector3(0, 2.05f, 0), default, 16);
                else
                {
                    Box("X1", go.transform, new Vector3(0.6f, 0.1f, 0.1f), m.buoyYellow, new Vector3(0, 2.3f, 0), new Vector3(0, 0, 45), 0.2f);
                    Box("X2", go.transform, new Vector3(0.6f, 0.1f, 0.1f), m.buoyYellow, new Vector3(0, 2.3f, 0), new Vector3(0, 0, -45), 0.2f);
                }
                Cyl("Pole", go.transform, 0.04f, 0.04f, 0.6f, m.metalDark, new Vector3(0, 1.95f, 0), default, 6);
            }
            Material lampMat = kind == BuoyKind.Port ? m.lampRed : kind == BuoyKind.Starboard ? m.lampGreen : (kind == BuoyKind.SouthCardinal ? m.lampWhite : m.lampYellow);
            var lamp = MeshObj("Lamp", go.transform, Persist(MeshFactory.RoundedBox(new Vector3(0.22f, 0.3f, 0.22f), 0.8f, 10)), lampMat, new Vector3(0, kind == BuoyKind.SouthCardinal ? 3.95f : 2.55f, 0));
            var bl = go.AddComponent<BlinkingLight>();
            bl.target = lamp.GetComponent<Renderer>();
            bl.color = kind == BuoyKind.Port ? new Color(4f, 0.3f, 0.2f) : kind == BuoyKind.Starboard ? new Color(0.3f, 4f, 0.5f) : kind == BuoyKind.SouthCardinal ? new Color(4f, 4f, 3.5f) : new Color(4f, 3f, 0.4f);
            bl.period = kind == BuoyKind.SouthCardinal ? 15f : 4f;
            bl.duty = kind == BuoyKind.SouthCardinal ? 0.4f : 0.2f;

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 350f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            var buoy = go.AddComponent<Buoyancy>();
            var pts = new List<Vector3> { new Vector3(0, -0.35f, 0) };
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                pts.Add(new Vector3(Mathf.Cos(a) * 0.6f, -0.35f, Mathf.Sin(a) * 0.6f));
            }
            buoy.points = pts.ToArray();
            buoy.restDepth = 0.35f;
            buoy.heaveDamping = 0.35f;
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.8f;
            col.height = 3.4f;
            col.center = new Vector3(0, 0.6f, 0);
            go.AddComponent<Mooring>().anchor = pos;
            var o = go.AddComponent<Obstacle>();
            o.displayName = "la bouée";
            o.hardness = 0.35f;
            var rt = go.AddComponent<RadarTarget>();
            rt.label = label;
            rt.kind = RadarTargetKind.Buoy;
            rt.chartColor = kind == BuoyKind.Port ? new Color(1f, 0.25f, 0.2f) : kind == BuoyKind.Starboard ? new Color(0.2f, 0.9f, 0.35f) : new Color(1f, 0.85f, 0.15f);
            return go;
        }

        static void Gate(Transform parent, string id, string label, Vector3 center, Vector3 size)
        {
            var go = Obj("Gate_" + id, parent, center);
            AddBoxCollider(go, size, Vector3.zero, true);
            var cp = go.AddComponent<Checkpoint>();
            cp.checkpointId = id;
            cp.displayName = label;
        }

        static void Zone(Transform parent, string id, string label, ZoneType type, Vector3 center, Vector3 size, float limit, Color color)
        {
            var go = Obj("Zone_" + id, parent, center);
            AddBoxCollider(go, size, Vector3.zero, true);
            var z = go.AddComponent<NavigationZone>();
            z.zoneId = id;
            z.displayName = label;
            z.type = type;
            z.speedLimitKnots = limit;
            z.chartColor = color;
        }

        static void CreateNavigationMarks(Mats m)
        {
            var marks = Obj("Navigation", null);
            var buoys = Obj("Buoys", marks.transform);
            Buoy(buoys.transform, m, "Chenal vert", BuoyKind.Starboard, new Vector3(-26f, 0f, -110f));
            Buoy(buoys.transform, m, "Chenal rouge", BuoyKind.Port, new Vector3(26f, 0f, -110f));
            Buoy(buoys.transform, m, "Cardinale sud", BuoyKind.SouthCardinal, new Vector3(220f, 0f, 98f));
            Buoy(buoys.transform, m, "Réserve", BuoyKind.Special, new Vector3(720f, 0f, 270f));
            Buoy(buoys.transform, m, "Réserve SO", BuoyKind.Special, new Vector3(ReserveRect.xMin, 0f, ReserveRect.yMin));
            Buoy(buoys.transform, m, "Réserve SE", BuoyKind.Special, new Vector3(ReserveRect.xMax, 0f, ReserveRect.yMin));
            Buoy(buoys.transform, m, "Réserve NE", BuoyKind.Special, new Vector3(ReserveRect.xMax, 0f, ReserveRect.yMax));
            Buoy(buoys.transform, m, "Réserve NO", BuoyKind.Special, new Vector3(ReserveRect.xMin, 0f, ReserveRect.yMax));

            var gates = Obj("Checkpoints", marks.transform);
            Gate(gates.transform, "cp_harbour_gate", "Chenal du port", new Vector3(0f, 0f, -124f), new Vector3(60f, 10f, 14f));
            Gate(gates.transform, "cp_cardinal", "Bouée cardinale sud", new Vector3(220f, 0f, 55f), new Vector3(16f, 10f, 76f));
            Gate(gates.transform, "cp_reserve_gate", "Porte de la réserve", new Vector3(ReserveRect.xMin, 0f, 215f), new Vector3(16f, 10f, 150f));
            Gate(gates.transform, "cp_reserve_buoy", "Bouée de la réserve", new Vector3(720f, 0f, 235f), new Vector3(16f, 10f, 56f));
            Gate(gates.transform, "cp_lighthouse_w", "Phare — passage ouest", new Vector3(870f, 0f, 800f), new Vector3(70f, 10f, 16f));
            Gate(gates.transform, "cp_lighthouse_n", "Phare — passage nord", new Vector3(1000f, 0f, 925f), new Vector3(16f, 10f, 80f));
            Gate(gates.transform, "cp_approach", "Approche du port", new Vector3(-60f, 0f, 40f), new Vector3(130f, 10f, 130f));

            var zones = Obj("Zones", marks.transform);
            Zone(zones.transform, "harbour", "Zone portuaire", ZoneType.Harbour, new Vector3(0f, 0f, -180f), new Vector3(240f, 20f, 160f), 5f, new Color(0.3f, 0.75f, 1f));
            Zone(zones.transform, "reserve", "Réserve marine des Mouettes", ZoneType.MarineReserve, new Vector3(ReserveRect.center.x, 0f, ReserveRect.center.y), new Vector3(ReserveRect.width, 20f, ReserveRect.height), 8f, new Color(0.35f, 1f, 0.55f));
            Zone(zones.transform, "shoals", "Hauts-fonds des Écueils", ZoneType.Shallows, new Vector3(RocksCenter.x, 0f, RocksCenter.y), new Vector3(140f, 20f, 120f), 0f, new Color(1f, 0.4f, 0.3f));
            Zone(zones.transform, "dock", "Ponton d'accostage", ZoneType.Dock, new Vector3(-51f, 0f, -214f), new Vector3(12f, 10f, 46f), 0f, new Color(1f, 1f, 1f));
        }
    }
}
