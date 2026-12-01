using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanExplorer.EditorTools
{
    /// <summary>
    /// Third-party assets: Poly Haven CC0 scanned materials / models and Microsoft Rocketbox (MIT) characters.
    /// Converts Poly Haven "ARM" maps (AO, roughness, metal) into the URP packed layout
    /// (R = metallic, G = occlusion, B = height, A = smoothness) used by both Lit materials and terrain layers.
    /// Everything falls back to the procedural assets when a folder is missing.
    /// </summary>
    public static partial class SimulatorSceneBuilder
    {
        const string ThirdParty = Root + "/ThirdParty";
        const string PHDir = ThirdParty + "/PolyHaven";
        const string PHGen = GenDir + "/PolyHaven";
        const string RBDir = ThirdParty + "/Rocketbox";

        public class PHSet
        {
            public Texture2D albedo, normal, mask;
            public bool cutout;
        }

        static readonly Dictionary<string, PHSet> phSets = new Dictionary<string, PHSet>();
        static readonly Dictionary<string, Material> phMaterials = new Dictionary<string, Material>();

        static string PHFolder(string id, bool model) => $"{PHDir}/{(model ? "Models" : "Textures")}/{id}";
        public static bool HasPH(string id, bool model = false) => File.Exists($"{PHFolder(id, model)}/{id}_diff.jpg");

        static Texture2D ReadImage(string path, bool linear)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, linear);
            t.LoadImage(File.ReadAllBytes(path));
            if (t.format == TextureFormat.RGBA32) return t;
            // LoadImage switches JPEGs to RGB24: copy into RGBA32 so an alpha channel can be written
            var rgba = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false, linear);
            rgba.SetPixels32(t.GetPixels32());
            rgba.Apply();
            Object.DestroyImmediate(t);
            return rgba;
        }

        static void ConfigureTexture(string path, bool normal, bool linear, int maxSize = 2048, bool alpha = false)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp == null) return;
            bool dirty = false;
            void Set<T>(T current, T value, System.Action<T> apply)
            {
                if (!EqualityComparer<T>.Default.Equals(current, value)) { apply(value); dirty = true; }
            }
            Set(imp.textureType, normal ? TextureImporterType.NormalMap : TextureImporterType.Default, v => imp.textureType = v);
            Set(imp.sRGBTexture, !linear && !normal, v => imp.sRGBTexture = v);
            Set(imp.maxTextureSize, maxSize, v => imp.maxTextureSize = v);
            Set(imp.anisoLevel, 8, v => imp.anisoLevel = v);
            Set(imp.mipmapEnabled, true, v => imp.mipmapEnabled = v);
            Set(imp.alphaIsTransparency, alpha, v => imp.alphaIsTransparency = v);
            Set(imp.textureCompression, TextureImporterCompression.CompressedHQ, v => imp.textureCompression = v);
            if (alpha) Set(imp.mipMapsPreserveCoverage, true, v => imp.mipMapsPreserveCoverage = v);
            if (dirty) imp.SaveAndReimport();
        }

        /// <summary>Writes a generated PNG once (skipped if already present) and returns its configured asset.</summary>
        static Texture2D WriteGenerated(string name, Texture2D tex, bool linear, bool alpha)
        {
            Directory.CreateDirectory(PHGen);
            string path = $"{PHGen}/{name}.png";
            if (!File.Exists(path))
            {
                File.WriteAllBytes(path, tex.EncodeToPNG());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            Object.DestroyImmediate(tex);
            ConfigureTexture(path, false, linear, 2048, alpha);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Loads (and converts once) a Poly Haven texture set.</summary>
        public static PHSet PH(string id, bool model = false, float smoothnessScale = 1f)
        {
            string key = id + (model ? "_m" : "_t");
            if (phSets.TryGetValue(key, out var cached) && cached.albedo != null) return cached;
            string f = PHFolder(id, model);
            var set = new PHSet();
            string diff = $"{f}/{id}_diff.jpg", nor = $"{f}/{id}_nor_gl.jpg", arm = $"{f}/{id}_arm.jpg", alpha = $"{f}/{id}_alpha.png";

            if (File.Exists(alpha))
            {
                // Plants: merge the alpha map into the albedo for alpha clipping
                string outName = id + "_diff_alpha";
                if (!File.Exists($"{PHGen}/{outName}.png"))
                {
                    var d = ReadImage(diff, false);
                    var a = ReadImage(alpha, true);
                    if (a.width != d.width) a = Resize(a, d.width, d.height);
                    var dp = d.GetPixels32();
                    var ap = a.GetPixels32();
                    for (int i = 0; i < dp.Length; i++) dp[i].a = ap[i].r;
                    d.SetPixels32(dp);
                    d.Apply();
                    Object.DestroyImmediate(a);
                    set.albedo = WriteGenerated(outName, d, false, true);
                }
                else set.albedo = WriteGenerated(outName, new Texture2D(1, 1), false, true);
                set.cutout = true;
            }
            else
            {
                ConfigureTexture(diff, false, false);
                set.albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(diff);
            }

            if (File.Exists(nor))
            {
                ConfigureTexture(nor, true, true);
                set.normal = AssetDatabase.LoadAssetAtPath<Texture2D>(nor);
            }

            if (File.Exists(arm))
            {
                string maskName = id + "_mask";
                if (!File.Exists($"{PHGen}/{maskName}.png"))
                {
                    var src = ReadImage(arm, true);
                    var px = src.GetPixels32();
                    for (int i = 0; i < px.Length; i++)
                    {
                        byte ao = px[i].r, rough = px[i].g, metal = px[i].b;
                        px[i] = new Color32(metal > 200 ? metal : (byte)0, ao, 128, (byte)Mathf.Clamp((255 - rough) * smoothnessScale, 0, 255));
                    }
                    src.SetPixels32(px);
                    src.Apply();
                    set.mask = WriteGenerated(maskName, src, true, false);
                }
                else set.mask = WriteGenerated(maskName, new Texture2D(1, 1), true, false);
            }
            phSets[key] = set;
            return set;
        }

        static Texture2D Resize(Texture2D src, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var dst = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            dst.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            dst.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(src);
            return dst;
        }

        /// <summary>URP Lit material from a Poly Haven set. <paramref name="metresPerTile"/> matches the metre-based UVs.</summary>
        public static Material PHLit(string name, string id, float metresPerTile, Color tint, bool model = false, float normalScale = 1f, float smoothness = 1f)
        {
            if (phMaterials.TryGetValue(name, out var existing) && existing != null) return existing;
            var set = PH(id, model);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            mat.SetColor("_BaseColor", tint);
            mat.SetTexture("_BaseMap", set.albedo);
            float tile = metresPerTile > 0f ? 1f / metresPerTile : 1f;
            mat.SetTextureScale("_BaseMap", new Vector2(tile, tile));
            if (set.normal != null)
            {
                mat.SetTexture("_BumpMap", set.normal);
                mat.SetFloat("_BumpScale", normalScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (set.mask != null)
            {
                mat.SetTexture("_MetallicGlossMap", set.mask);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetTexture("_OcclusionMap", set.mask);
                mat.SetFloat("_OcclusionStrength", 1f);
                mat.EnableKeyword("_OCCLUSIONMAP");
            }
            mat.SetFloat("_Smoothness", smoothness);
            if (set.cutout)
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.45f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetFloat("_Cull", 0f);
                mat.doubleSidedGI = true;
                mat.renderQueue = (int)RenderQueue.AlphaTest;
                mat.SetOverrideTag("RenderType", "TransparentCutout");
            }
            mat.enableInstancing = true;
            SaveMat(mat);
            phMaterials[name] = mat;
            return mat;
        }

        static TerrainLayer PHLayer(string name, string id, float tile, float normalScale = 1f, Vector4? tint = null)
        {
            var set = PH(id);
            var l = new TerrainLayer
            {
                name = name,
                diffuseTexture = set.albedo,
                normalMapTexture = set.normal,
                normalScale = normalScale,
                maskMapTexture = set.mask,
                tileSize = new Vector2(tile, tile),
                smoothness = 1f,
                metallic = 0f,
            };
            if (tint.HasValue) l.diffuseRemapMax = tint.Value;
            l.maskMapRemapMin = Vector4.zero;
            l.maskMapRemapMax = Vector4.one;
            string path = $"{GenDir}/{name}.terrainlayer";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(l, path);
            return l;
        }

        // ------------------------------------------------------------------ Poly Haven models
        /// <summary>Imported model with its scanned material. Returns null when the asset is not present.</summary>
        public static GameObject PHModel(string id, float smoothness = 1f)
        {
            string fbx = $"{PHFolder(id, true)}/{id}.fbx";
            if (!File.Exists(fbx)) return null;
            var imp = (ModelImporter)AssetImporter.GetAtPath(fbx);
            if (imp != null && (imp.materialImportMode != ModelImporterMaterialImportMode.None || imp.animationType != ModelImporterAnimationType.None))
            {
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.animationType = ModelImporterAnimationType.None;
                imp.importCameras = false;
                imp.importLights = false;
                imp.SaveAndReimport();
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            // Models without their own LOD levels (the plants): Unity generates lighter Mesh LODs at import,
            // picked automatically with the distance
            if (imp != null && model != null && model.GetComponent<LODGroup>() == null && !imp.generateMeshLods)
            {
                imp.generateMeshLods = true;
                imp.maximumMeshLod = 4;
                imp.SaveAndReimport();
                model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            }
            return model;
        }

        /// <summary>Scattered scans are secondary objects: LOD levels heavier than this are dropped when a lighter one exists.</summary>
        const int MaxScatterTriangles = 20000;

        static int Triangles(Renderer[] renderers)
        {
            int n = 0;
            foreach (var r in renderers)
            {
                var mf = r != null ? r.GetComponent<MeshFilter>() : null;
                if (mf == null || mf.sharedMesh == null) continue;
                for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) n += (int)mf.sharedMesh.GetIndexCount(s) / 3;
            }
            return n;
        }

        /// <summary>Removes the leading LOD levels above <see cref="MaxScatterTriangles"/> (e.g. boulder_01 LOD0 = 66k triangles).</summary>
        static void DropHeavyLods(GameObject go)
        {
            var lod = go.GetComponent<LODGroup>();
            if (lod == null) return;
            var lods = lod.GetLODs();
            int first = 0;
            while (first < lods.Length - 1 && Triangles(lods[first].renderers) > MaxScatterTriangles) first++;
            if (first == 0) return;
            for (int i = 0; i < first; i++)
                foreach (var r in lods[i].renderers)
                    if (r != null && r.gameObject != go) Object.DestroyImmediate(r.gameObject);
            var kept = new LOD[lods.Length - first];
            System.Array.Copy(lods, first, kept, 0, kept.Length);
            lod.SetLODs(kept);
        }

        /// <summary>Places a Poly Haven model instance with its material, distance culling and optional collider.</summary>
        public static GameObject PlacePH(string id, Transform parent, Vector3 pos, float yaw, float scale, float cullScreenSize = 0.012f, bool collider = false, Color? tint = null, bool shadows = true)
        {
            var model = PHModel(id);
            if (model == null) return null;
            var mat = PHLit("PH_" + id, id, 0f, tint ?? Color.white, true);
            var go = (GameObject)Object.Instantiate(model);
            go.name = id;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            DropHeavyLods(go);
            var renderers = go.GetComponentsInChildren<Renderer>();
            foreach (var r in renderers)
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            var lod = go.GetComponent<LODGroup>();
            if (lod == null)
            {
                lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(cullScreenSize, renderers) });
            }
            else
            {
                // Keep the model's own LODs, just cull it when it becomes tiny on screen
                var lods = lod.GetLODs();
                if (lods.Length > 0 && lods[lods.Length - 1].screenRelativeTransitionHeight < cullScreenSize)
                {
                    lods[lods.Length - 1].screenRelativeTransitionHeight = cullScreenSize;
                    for (int i = lods.Length - 2; i >= 0; i--)
                        lods[i].screenRelativeTransitionHeight = Mathf.Max(lods[i].screenRelativeTransitionHeight, lods[i + 1].screenRelativeTransitionHeight + 0.001f);
                    lod.SetLODs(lods);
                }
            }
            lod.RecalculateBounds();
            if (collider)
            {
                var b = new Bounds(go.transform.position, Vector3.zero);
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                var box = go.AddComponent<BoxCollider>();
                box.center = go.transform.InverseTransformPoint(b.center);
                var size = go.transform.InverseTransformVector(b.size * 0.85f);
                box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                var o = go.AddComponent<Obstacle>();
                o.displayName = "les rochers";
                o.hardness = 1.2f;
            }
            return go;
        }

        // ------------------------------------------------------------------ Rocketbox characters
        public static bool HasRocketbox(string name) => File.Exists($"{RBDir}/{name}/Export/{name}.fbx");

        static Material RocketboxMaterial(string avatar, string part, string prefix)
        {
            string tex = $"{RBDir}/{avatar}/Textures/{prefix}_{part}";
            string color = tex + "_color.tga", normal = tex + "_normal.tga", spec = tex + "_specular.tga";
            if (!File.Exists(color)) return null;
            string key = $"RB_{avatar}_{part}";
            if (phMaterials.TryGetValue(key, out var existing) && existing != null) return existing;

            ConfigureTexture(color, false, false, 2048, true);
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(color);
            if (avatar == FairBlondeAvatar && (part == "head" || part == "body")) albedo = RecolorFairBlonde(color, avatar, part);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = key };
            mat.SetTexture("_BaseMap", albedo);
            mat.SetColor("_BaseColor", Color.white);
            if (File.Exists(normal))
            {
                ConfigureTexture(normal, true, true);
                mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
                mat.SetFloat("_BumpScale", 1f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (File.Exists(spec))
            {
                // Rocketbox specular (grey level) -> URP smoothness in the alpha of a metallic/gloss map
                string outName = $"{avatar}_{part}_gloss";
                Texture2D gloss;
                if (!File.Exists($"{PHGen}/{outName}.png"))
                {
                    var s = LoadTga(spec);
                    var px = s.GetPixels32();
                    for (int i = 0; i < px.Length; i++)
                    {
                        float lum = (px[i].r + px[i].g + px[i].b) / (3f * 255f);
                        px[i] = new Color32(0, 255, 0, (byte)Mathf.Clamp(40 + lum * 230f, 0, 255));
                    }
                    s.SetPixels32(px);
                    s.Apply();
                    gloss = WriteGenerated(outName, s, true, false);
                }
                else gloss = WriteGenerated(outName, new Texture2D(1, 1), true, false);
                mat.SetTexture("_MetallicGlossMap", gloss);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Smoothness", 0.85f);
            }
            if (HasCutoutAlpha(albedo))
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.4f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetFloat("_Cull", 0f);
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            SaveMat(mat);
            phMaterials[key] = mat;
            return mat;
        }

        /// <summary>The pilot is given fair skin and blonde hair by recolouring her scanned textures.</summary>
        const string FairBlondeAvatar = "Pilot_Female_01";

        static Texture2D RecolorFairBlonde(string tgaPath, string avatar, string part)
        {
            string outName = $"{avatar}_{part}_fair_blonde";
            if (File.Exists($"{PHGen}/{outName}.png")) return WriteGenerated(outName, new Texture2D(1, 1), false, true);
            var src = LoadTga(tgaPath);
            int w = src.width, h = src.height;
            var px = src.GetPixels();
            var darkGold = new Color(0.42f, 0.3f, 0.14f);
            var lightGold = new Color(0.96f, 0.84f, 0.56f);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                var c = px[i];
                Color.RGBToHSV(c, out float hue, out float sat, out float val);
                bool warm = hue < 0.12f || hue > 0.97f;
                if (!warm || val < 0.03f) continue;
                // Head atlas: mouth interior / eyeball (lower-left) and the face itself never become hair
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                bool mouthEyes = part == "head" && u < 0.36f && v < 0.42f;
                float fx = (u - 0.5f) / 0.2f, fy = (v - 0.66f) / 0.21f;
                float face = Mathf.Clamp01((1.15f - Mathf.Sqrt(fx * fx + fy * fy)) / 0.25f);

                float hair = part == "head" && !mouthEyes ? Mathf.Clamp01((0.62f - val) / 0.17f) * Mathf.Clamp01((sat - 0.18f) / 0.15f) * (1f - face) : 0f;
                if (hair > 0f)
                {
                    float l = Mathf.Clamp01((val - 0.08f) / 0.5f);
                    var blonde = Color.Lerp(darkGold, lightGold, Mathf.Pow(l, 0.8f));
                    c = Color.Lerp(c, blonde, hair);
                }
                float skin = Mathf.Clamp01((val - 0.45f) / 0.15f) * Mathf.Clamp01((sat - 0.15f) / 0.1f) * (1f - hair);
                if (skin > 0f)
                {
                    Color.RGBToHSV(c, out hue, out sat, out val);
                    var fair = Color.HSVToRGB(Mathf.Repeat(hue - 0.008f, 1f), sat * 0.9f, Mathf.Min(1f, val * 1.08f + 0.02f));
                    c = Color.Lerp(c, new Color(fair.r, fair.g, fair.b, c.a), skin);
                }
                px[i] = c;
            }
            var outTex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            outTex.SetPixels(px);
            outTex.Apply();
            Object.DestroyImmediate(src);
            return WriteGenerated(outName, outTex, false, true);
        }

        static Texture2D LoadTga(string assetPath)
        {
            // Read through the importer to avoid writing a TGA decoder
            var imp = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            bool wasReadable = imp.isReadable;
            var comp = imp.textureCompression;
            if (!wasReadable || comp != TextureImporterCompression.Uncompressed)
            {
                imp.isReadable = true;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            var src = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            var copy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false, true);
            copy.SetPixels32(src.GetPixels32());
            copy.Apply();
            imp.isReadable = false;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
            return copy;
        }

        static bool HasCutoutAlpha(Texture2D tex)
        {
            string path = AssetDatabase.GetAssetPath(tex);
            if (!path.EndsWith(".tga")) return false;
            var t = LoadTga(path);
            var px = t.GetPixels32();
            int transparent = 0;
            for (int i = 0; i < px.Length; i += 37)
                if (px[i].a < 100) transparent++;
            Object.DestroyImmediate(t);
            float ratio = transparent / (px.Length / 37f);
            return ratio > 0.02f && ratio < 0.95f;
        }

        /// <summary>
        /// Instantiates a Rocketbox character, maps its humanoid bones into a HumanoidRig,
        /// creates PBR materials and authors the base pose (seated or standing).
        /// Returns null when the character has not been downloaded.
        /// </summary>
        static HumanoidRig BuildRocketbox(string avatar, string prefix, string name, Transform parent, Vector3 localPos, float yaw, float height, bool seated)
        {
            if (!HasRocketbox(avatar)) return null;
            string fbx = $"{RBDir}/{avatar}/Export/{avatar}.fbx";
            var imp = (ModelImporter)AssetImporter.GetAtPath(fbx);
            // Materials are imported only to keep their names (body / head / hat); they are replaced below
            if (imp.animationType != ModelImporterAnimationType.Human || imp.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription)
            {
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
                imp.importBlendShapes = true;
                imp.SaveAndReimport();
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var inst = (GameObject)Object.Instantiate(model, root);
            inst.name = avatar;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;

            var animator = inst.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            {
                Debug.LogWarning($"[Ocean Explorer] {avatar}: humanoid avatar invalid, keeping the procedural agent.");
                Object.DestroyImmediate(root.gameObject);
                return null;
            }

            // Face +Z of the agent root
            Transform B(HumanBodyBones b) => animator.GetBoneTransform(b);
            Vector3 l = B(HumanBodyBones.LeftUpperLeg).position, r = B(HumanBodyBones.RightUpperLeg).position;
            Vector3 right = (r - l);
            right.y = 0f;
            Vector3 facing = Vector3.Cross(right.normalized, Vector3.up);
            inst.transform.rotation = Quaternion.FromToRotation(facing, root.forward) * inst.transform.rotation;

            // Scale to the wanted height (feet on the floor)
            var smrs = inst.GetComponentsInChildren<SkinnedMeshRenderer>();
            var bounds = new Bounds(inst.transform.position, Vector3.zero);
            foreach (var s in smrs) bounds.Encapsulate(s.bounds);
            float k = height / Mathf.Max(0.1f, bounds.size.y);
            inst.transform.localScale *= k;
            bounds = new Bounds(inst.transform.position, Vector3.zero);
            foreach (var s in smrs) bounds.Encapsulate(s.bounds);
            inst.transform.position += Vector3.up * (root.position.y - bounds.min.y);

            // Materials by name (body / head / hat / hair ...)
            foreach (var s in smrs)
            {
                s.updateWhenOffscreen = true;
                var mats = s.sharedMaterials;
                var mesh = s.sharedMesh;
                for (int i = 0; i < mats.Length; i++)
                {
                    string matName = (mats[i] != null ? mats[i].name : mesh.name).ToLowerInvariant();
                    string part = matName.Contains("head") ? "head" : matName.Contains("hat") || matName.Contains("cap") ? "hat" : matName.Contains("opacity") || matName.Contains("hair") || matName.Contains("lash") ? "opacity" : "body";
                    mats[i] = RocketboxMaterial(avatar, part, prefix) ?? RocketboxMaterial(avatar, "body", prefix);
                }
                s.sharedMaterials = mats;
            }
            animator.enabled = false;

            var rig = root.gameObject.AddComponent<HumanoidRig>();
            rig.hips = B(HumanBodyBones.Hips);
            rig.spine = B(HumanBodyBones.Spine);
            rig.chest = B(HumanBodyBones.Chest) ?? B(HumanBodyBones.Spine);
            rig.neck = B(HumanBodyBones.Neck);
            rig.head = B(HumanBodyBones.Head);
            rig.jaw = B(HumanBodyBones.Jaw);
            rig.leftUpperArm = B(HumanBodyBones.LeftUpperArm);
            rig.leftLowerArm = B(HumanBodyBones.LeftLowerArm);
            rig.leftHand = B(HumanBodyBones.LeftHand);
            rig.rightUpperArm = B(HumanBodyBones.RightUpperArm);
            rig.rightLowerArm = B(HumanBodyBones.RightLowerArm);
            rig.rightHand = B(HumanBodyBones.RightHand);
            rig.leftUpperLeg = B(HumanBodyBones.LeftUpperLeg);
            rig.leftLowerLeg = B(HumanBodyBones.LeftLowerLeg);
            rig.leftFoot = B(HumanBodyBones.LeftFoot);
            rig.rightUpperLeg = B(HumanBodyBones.RightUpperLeg);
            rig.rightLowerLeg = B(HumanBodyBones.RightLowerLeg);
            rig.rightFoot = B(HumanBodyBones.RightFoot);
            rig.hideHeadByScale = true;
            rig.headRenderers = new Renderer[0];

            // Relaxed arms instead of the T-pose (IK refines them at runtime)
            Vector3 down = Vector3.down, fwd = root.forward, side = root.right;
            HumanoidRig.AimSegment(rig.leftUpperArm, rig.leftLowerArm, (down * 0.95f - side * 0.18f).normalized);
            HumanoidRig.AimSegment(rig.rightUpperArm, rig.rightLowerArm, (down * 0.95f + side * 0.18f).normalized);
            HumanoidRig.AimSegment(rig.leftLowerArm, rig.leftHand, (down + fwd * 0.25f).normalized);
            HumanoidRig.AimSegment(rig.rightLowerArm, rig.rightHand, (down + fwd * 0.25f).normalized);

            if (seated)
            {
                // Leaning on the high helm bolster, feet on the footrest
                Vector3 hp = rig.hips.position;
                rig.hips.position = new Vector3(hp.x, root.position.y + 0.78f, hp.z - 0.05f);
                HumanoidRig.AimSegment(rig.leftUpperLeg, rig.leftLowerLeg, (fwd * 0.93f + down * 0.37f - side * 0.06f).normalized);
                HumanoidRig.AimSegment(rig.rightUpperLeg, rig.rightLowerLeg, (fwd * 0.93f + down * 0.37f + side * 0.06f).normalized);
                HumanoidRig.AimSegment(rig.leftLowerLeg, rig.leftFoot, (down * 0.97f + fwd * 0.25f).normalized);
                HumanoidRig.AimSegment(rig.rightLowerLeg, rig.rightFoot, (down * 0.97f + fwd * 0.25f).normalized);
                HumanoidRig.Rotate(rig.spine, side, 6f);
            }
            return rig;
        }
    }
}
