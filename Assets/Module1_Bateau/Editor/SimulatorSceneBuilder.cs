using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OceanExplorer.EditorTools
{
    /// 
    /// Construit la scène complète du simulateur de navigation de manière procédurale (menu : Ocean Explorer > Construire la scène).
    /// Tout est généré : textures, matériaux, maillages, terrain, port, bateau, cabine, agents, interface utilisateur.
    ///
    // Classe principale de génération. 'partial' signifie que son code est réparti dans plusieurs fichiers C#.
    public static partial class SimulatorSceneBuilder
    {
        // Chemins des dossiers et assets générés, centralisés pour éviter de les répéter dans le code.
        public const string Root = "Assets/Module1_Bateau";
        const string GenDir = Root + "/Generated";
        const string TexDir = GenDir + "/Textures";
        const string MatDir = GenDir + "/Materials";
        const string PrefabDir = GenDir + "/Prefabs";
        const string MeshAssetPath = GenDir + "/GeneratedMeshes.asset";
        public const string ScenePath = Root + "/Scenes/NavigationSimulator.unity";
        public const int LayerBoat = 8;
        public const int LayerInteractable = 9;

        static readonly HashSet<Mesh> persisted = new HashSet<Mesh>();
        static int meshCounter;

        // Réglages partagés du projet (Assets/Settings, QualitySettings, Time, PlayerSettings, EditorBuildSettings) :
        // modifiés par Build() seulement si cette option est cochée. Stockée dans les EditorPrefs de la machine (pas dans le dépôt), désactivée par défaut.
        const string ApplyProjectSettingsPref = "OceanExplorer.ApplyProjectSettings";
        const string ApplyProjectSettingsMenu = "Ocean Explorer/Appliquer les réglages du projet au build";

        public static bool ApplyProjectSettings
        {
            get => EditorPrefs.GetBool(ApplyProjectSettingsPref, false);
            set => EditorPrefs.SetBool(ApplyProjectSettingsPref, value);
        }

        [MenuItem(ApplyProjectSettingsMenu, priority = 1)]
        static void ToggleApplyProjectSettings() => ApplyProjectSettings = !ApplyProjectSettings;

        [MenuItem(ApplyProjectSettingsMenu, true)]
        static bool ToggleApplyProjectSettingsValidate()
        {
            Menu.SetChecked(ApplyProjectSettingsMenu, ApplyProjectSettings);
            return true;
        }

        [MenuItem("Ocean Explorer/Construire la scène du simulateur", priority = 0)]
        public static void BuildMenu()
        {
            string settings = ApplyProjectSettings
                ? "Les réglages partagés du projet (URP, Quality, Time, Player, Build Settings) SERONT modifiés."
                : "Les réglages partagés du projet ne seront pas modifiés.";
            if (!EditorUtility.DisplayDialog("Ocean Explorer", "Construire (ou reconstruire) la scène NavigationSimulator ?\nLes assets générés seront recréés.\n" + settings, "Construire", "Annuler")) return;
            Debug.Log(Build());
        }
        // Méthode centrale : orchestre toutes les étapes de génération et retourne un journal de construction.
        public static string Build()
        {
            var log = new System.Text.StringBuilder();
            persisted.Clear();
            meshCounter = 0;
            // Prépare les dossiers, les layers et les paramètres du projet avant de créer les objets.
            EnsureFolders();
            EnsureLayers();
            bool applySettings = ApplyProjectSettings;
            if (applySettings) ConfigureProject();
            log.AppendLine(applySettings ? "Project settings applied" : "Project settings skipped (option off)");

            if (File.Exists(MeshAssetPath)) AssetDatabase.DeleteAsset(MeshAssetPath);
            AssetDatabase.CreateAsset(new Mesh { name = "_GeneratedMeshes" }, MeshAssetPath);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var m = CreateMaterials();
            log.AppendLine("Materials ok");

            var sun = CreateLighting(m);
            CreateOcean(m);
            var terrain = CreateTerrain(m);
            log.AppendLine("Terrain ok");
            CreateHarbour(m, terrain);
            ScatterNature(terrain);
            CreateLighthouse(m, terrain);
            CreateRocks(m);
            CreateNavigationMarks(m);
            CreateTraffic(m);
            log.AppendLine("World ok");

            var boat = CreatePlayerBoat(m);
            log.AppendLine("Boat ok");
            // Animator Controllers (Mixamo clips) on the pilot and the captain
            SetupAgentAnimators(boat);
            log.AppendLine("Animators ok");
            CreateSystems(m, boat, terrain, sun);
            log.AppendLine("Systems ok");
            // After CreateSystems: CreateXRRig sets the pilot's head renderers to ShadowsOnly
            log.AppendLine($"Pilot body hidden ({HidePilotBody(boat)} renderers)");
            // XR test: grabbable cube on the dashboard + controller pose logs
            CreateXRTestObjects(m, boat);
            log.AppendLine("XR test ok");
            log.AppendLine($"Shadows off on {DisableSmallShadowCasters(scene)} small objects");

            PersistSceneMeshes(scene);
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            if (applySettings) AddSceneToBuild();
            AssetDatabase.SaveAssets();
            BakeEnvironment();
            log.AppendLine($"Scene saved: {ScenePath} ({meshCounter} meshes)");
            return log.ToString();
        }

        // ------------------------------------------------------------------ project setup
        static void EnsureFolders()
        {
            foreach (var d in new[] { GenDir, TexDir, MatDir, PrefabDir, Root + "/Scenes", Root + "/Audio/Voices" })
            {
                if (AssetDatabase.IsValidFolder(d)) continue;
                string parent = Path.GetDirectoryName(d).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, Path.GetFileName(d));
            }
        }

        static void EnsureLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            void Set(int index, string name)
            {
                var p = layers.GetArrayElementAtIndex(index);
                if (string.IsNullOrEmpty(p.stringValue) || p.stringValue == name) p.stringValue = name;
            }
            Set(LayerBoat, "Boat");
            Set(LayerInteractable, "Interactable");
            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Shared project settings: only called by Build() when ApplyProjectSettings is on.</summary>
        static void ConfigureProject()
        {
            PlayerSettings.productName = "Ocean Explorer - Simulateur de navigation";
            PlayerSettings.companyName = "Ocean Explorer VR";
            Time.fixedDeltaTime = 1f / 60f;
            QualitySettings.vSyncCount = 1;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.shadowCascadeCount = 2;
                urp.supportsCameraDepthTexture = true;
                urp.supportsCameraOpaqueTexture = true;
                urp.supportsHDR = false;
                urp.mainLightShadowmapResolution = 4096;
                EditorUtility.SetDirty(urp);
            }
            // MSAA and shadow distance locked on the PC asset itself, whatever quality level is active (only anti-aliasing left: no post-processing)
            var pcAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (pcAsset != null)
            {
                pcAsset.msaaSampleCount = 2;
                pcAsset.shadowDistance = 40f;
                // No additional light casts shadows (cabin, stern, searchlight, lighthouse beam): no shadow atlas for them
                var so = new SerializedObject(pcAsset);
                var addShadows = so.FindProperty("m_AdditionalLightShadowsSupported");
                if (addShadows != null) addShadows.boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pcAsset);
            }
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath("Assets/Settings/PC_Renderer.asset"))
            {
                if (obj == null || obj.name != "ScreenSpaceAmbientOcclusion") continue;
                var so = new SerializedObject(obj);
                void F(string p, float v) { var prop = so.FindProperty("m_Settings." + p); if (prop != null) prop.floatValue = v; }
                void I(string p, int v) { var prop = so.FindProperty("m_Settings." + p); if (prop != null) prop.intValue = v; }
                F("Intensity", 1.1f);
                F("Radius", 0.45f);
                F("DirectLightingStrength", 0.3f);
                I("Samples", 0);
                I("BlurQuality", 0);
                var active = so.FindProperty("m_Active");
                if (active != null) active.boolValue = false; // SSAO off: avoids the extra depth-normals pass
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>Objects smaller than this (bounds diagonal, metres) cast no shadow: buttons, knobs, screws, small lamps...</summary>
        const float MinShadowCasterSize = 0.25f;

        /// <summary>Their shadow is a few pixels at most but each one is drawn again in every shadow cascade.</summary>
        static int DisableSmallShadowCasters(UnityEngine.SceneManagement.Scene scene)
        {
            int count = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.shadowCastingMode != ShadowCastingMode.On || r.bounds.size.magnitude >= MinShadowCasterSize) continue;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    count++;
                }
            return count;
        }

        /// <summary>
        /// The VR user plays the pilot: every Renderer of Agent1_Pilote is disabled, shadows off.
        /// The GameObject and its scripts (DriverAgent, HumanoidRig, Animator) stay active.
        /// </summary>
        static int HidePilotBody(BoatRig boat)
        {
            if (boat == null || boat.driver == null) return 0;
            int count = 0;
            foreach (var r in boat.driver.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = false;
                r.shadowCastingMode = ShadowCastingMode.Off;
                count++;
            }
            return count;
        }

        static void AddSceneToBuild()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == ScenePath);
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        static void BakeEnvironment()
        {
            var settings = new LightingSettings { name = "OceanLighting", bakedGI = false, realtimeGI = false };
            string path = GenDir + "/OceanLighting.lighting";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(settings, path);
            Lightmapping.lightingSettings = settings;
            Lightmapping.BakeAsync();
        }

        // ------------------------------------------------------------------ meshes
        public static Mesh Persist(Mesh mesh)
        {
            if (mesh == null || persisted.Contains(mesh) || AssetDatabase.Contains(mesh)) return mesh;
            if ((mesh.hideFlags & (HideFlags.DontSaveInEditor | HideFlags.HideAndDontSave)) != 0) return mesh;
            mesh.name = string.IsNullOrEmpty(mesh.name) ? "Mesh" + meshCounter : mesh.name;
            AssetDatabase.AddObjectToAsset(mesh, MeshAssetPath);
            persisted.Add(mesh);
            meshCounter++;
            return mesh;
        }

        static void PersistSceneMeshes(UnityEngine.SceneManagement.Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.GetComponent<TMPro.TMP_Text>() == null) Persist(mf.sharedMesh);
                foreach (var mc in root.GetComponentsInChildren<MeshCollider>(true)) Persist(mc.sharedMesh);
            }
        }

        // ------------------------------------------------------------------ textures
        static Texture2D SaveTexture(Texture2D tex, string name, bool normalMap = false, bool linear = false, bool clamp = false, int maxSize = 1024)
        {
            string path = $"{TexDir}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.sRGBTexture = !linear && !normalMap;
            imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 8;
            imp.filterMode = FilterMode.Trilinear;
            imp.maxTextureSize = maxSize;
            imp.alphaIsTransparency = !linear && !normalMap;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ------------------------------------------------------------------ materials
        public class Mats
        {
            public Material ocean, sky, glass, glassDark, particleSoft, particleFoam;
            public Material hull, deck, gelcoat, gelcoatGrey, dashBlack, dashTrim, carbon, chrome, steel, teak, leather, leatherDark, headliner, rubber;
            public Material buttonGreen, buttonRed, buttonBlue, buttonGrey, buttonAmber, ledOff, knobRed, screenBezel, screenOff;
            public Material skin, skin2, navy, white, gold, black, hair, hairBrown, grey, orange, eyes, khaki, denim, shoes;
            public Material concrete, stone, rock, woodPier, wall, wall2, roof, roof2, windowDark, lighthouseRed, lighthouseWhite, metalDark, metalGreen;
            public Material buoyRed, buoyGreen, buoyYellow, buoyBlack, lampRed, lampGreen, lampWhite, lampYellow, lampOff, sail, trawlerHull, trawlerRed, fender, foliage, foliage2, bark;
            public TerrainLayer[] terrainLayers;
            public Texture2D foamTex, normalTex;
        }

        static Material Lit(string name, Color color, float smoothness, float metallic = 0f, Texture2D albedo = null, Texture2D normal = null,
            float normalScale = 1f, Vector2? tiling = null, Color? emission = null, bool smoothFromAlpha = false)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (albedo != null) mat.SetTexture("_BaseMap", albedo);
            if (tiling.HasValue) mat.SetTextureScale("_BaseMap", tiling.Value);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", normalScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (smoothFromAlpha)
            {
                mat.SetFloat("_SmoothnessTextureChannel", 1f);
                mat.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            }
            mat.enableInstancing = true;
            return SaveMat(mat);
        }

        static Material SaveMat(Material mat)
        {
            string path = $"{MatDir}/{mat.name}.mat";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>Lit material whose emission can be driven per-renderer (hover highlight, LEDs).</summary>
        static Material Emissive(string name, Color color, float smoothness, Color emission, float metallic = 0f) =>
            Lit(name, color, smoothness, metallic, null, null, 1f, null, emission);

        static Mats CreateMaterials()
        {
            var m = new Mats();
            // Textures
            m.normalTex = SaveTexture(TextureFactory.OceanNormal(512), "T_OceanNormal", normalMap: true);
            m.foamTex = SaveTexture(TextureFactory.Foam(512), "T_Foam", linear: true);
            var soft = SaveTexture(TextureFactory.SoftCircle(128), "T_SoftCircle", clamp: true, maxSize: 128);
            var foamP = SaveTexture(TextureFactory.FoamParticle(128), "T_FoamParticle", clamp: true, maxSize: 128);
            var hullTex = SaveTexture(TextureFactory.ResearchHullPaint(-1.2f, 1.8f), "T_HullPaint", clamp: true);
            var wood = SaveTexture(TextureFactory.Wood(512), "T_Wood");
            var woodPier = SaveTexture(TextureFactory.Wood(512, new Color(0.5f, 0.42f, 0.33f), new Color(0.3f, 0.25f, 0.2f)), "T_WoodPier");
            var nonSkid = SaveTexture(TextureFactory.NonSkidNormal(256), "T_NonSkid_N", normalMap: true, maxSize: 256);
            var rockTex = SaveTexture(TextureFactory.RockAlbedo(512), "T_Rock");
            var detailN = SaveTexture(TextureFactory.DetailNormal(256, 8, 18f, 3, "T_DetailN"), "T_DetailN", normalMap: true, maxSize: 256);
            var concrete = SaveTexture(TextureFactory.Albedo(256, new Color(0.56f, 0.55f, 0.52f), new Color(0.7f, 0.69f, 0.66f), 6, 41, 0.8f, "T_Concrete", 0.5f), "T_Concrete", maxSize: 256);
            var sand = SaveTexture(TextureFactory.Albedo(512, new Color(0.76f, 0.68f, 0.5f), new Color(0.88f, 0.8f, 0.62f), 8, 5, 1f, "T_Sand", 0.6f), "T_Sand");
            var grass = SaveTexture(TextureFactory.Albedo(512, new Color(0.24f, 0.33f, 0.14f), new Color(0.42f, 0.47f, 0.23f), 6, 9, 1.2f, "T_Grass", 0.5f), "T_Grass");
            var seabed = SaveTexture(TextureFactory.Albedo(512, new Color(0.55f, 0.52f, 0.4f), new Color(0.7f, 0.66f, 0.5f), 5, 13, 1f, "T_Seabed", 0.7f), "T_Seabed");
            var leatherN = SaveTexture(TextureFactory.DetailNormal(256, 32, 6f, 77, "T_Leather_N"), "T_Leather_N", normalMap: true, maxSize: 256);

            // Water / sky / glass / particles
            m.ocean = new Material(Shader.Find("OceanExplorer/Ocean")) { name = "M_Ocean" };
            m.ocean.SetTexture("_NormalMap", m.normalTex);
            m.ocean.SetTexture("_FoamTex", m.foamTex);
            m.ocean.SetFloat("_NormalStrength", 0.42f);
            m.ocean.SetFloat("_CrestFoam", 0.6f);
            m.ocean.SetFloat("_SSSStrength", 1.0f);
            SaveMat(m.ocean);
            m.sky = SaveMat(new Material(Shader.Find("OceanExplorer/Sky")) { name = "M_Sky" });
            m.glass = SaveMat(new Material(Shader.Find("OceanExplorer/Glass")) { name = "M_Glass" });
            m.glassDark = new Material(Shader.Find("OceanExplorer/Glass")) { name = "M_GlassDark" };
            m.glassDark.SetColor("_Tint", new Color(0.12f, 0.16f, 0.18f));
            m.glassDark.SetFloat("_Opacity", 0.55f);
            SaveMat(m.glassDark);
            m.particleSoft = new Material(Shader.Find("OceanExplorer/Particle")) { name = "M_Spray" };
            m.particleSoft.SetTexture("_MainTex", soft);
            SaveMat(m.particleSoft);
            m.particleFoam = new Material(Shader.Find("OceanExplorer/Particle")) { name = "M_FoamParticle" };
            m.particleFoam.SetTexture("_MainTex", foamP);
            m.particleFoam.SetFloat("_SoftDistance", 0.15f);
            SaveMat(m.particleFoam);

            // Boat
            m.hull = Lit("M_Hull", Color.white, 1f, 0f, hullTex, null, 1f, null, null, true);
            m.deck = Lit("M_Deck", new Color(0.86f, 0.87f, 0.86f), 0.45f, 0f, null, nonSkid, 0.6f, new Vector2(3f, 3f));
            m.gelcoat = Lit("M_Gelcoat", new Color(0.93f, 0.94f, 0.95f), 0.82f);
            m.gelcoatGrey = Lit("M_GelcoatGrey", new Color(0.62f, 0.66f, 0.7f), 0.75f);
            m.dashBlack = Lit("M_DashBlack", new Color(0.06f, 0.065f, 0.07f), 0.35f, 0f, null, detailN, 0.25f, new Vector2(4f, 4f));
            m.dashTrim = Lit("M_DashTrim", new Color(0.16f, 0.17f, 0.19f), 0.55f);
            m.carbon = Lit("M_Carbon", new Color(0.1f, 0.105f, 0.11f), 0.7f, 0.2f);
            m.chrome = Lit("M_Chrome", new Color(0.85f, 0.86f, 0.88f), 0.92f, 1f);
            m.steel = Lit("M_Steel", new Color(0.6f, 0.62f, 0.65f), 0.7f, 1f);
            m.teak = Lit("M_Teak", Color.white, 0.55f, 0f, wood, null, 1f, new Vector2(1.5f, 1.5f), null, true);
            m.leather = Lit("M_Leather", new Color(0.86f, 0.83f, 0.77f), 0.5f);
            m.leatherDark = Lit("M_LeatherDark", new Color(0.08f, 0.08f, 0.085f), 0.45f);
            m.headliner = Lit("M_Headliner", new Color(0.85f, 0.84f, 0.8f), 0.2f);
            m.rubber = Lit("M_Rubber", new Color(0.04f, 0.04f, 0.045f), 0.25f);
            m.screenBezel = Lit("M_ScreenBezel", new Color(0.02f, 0.022f, 0.025f), 0.88f);
            m.screenOff = Lit("M_ScreenGlass", new Color(0.005f, 0.008f, 0.012f), 0.8f);
            m.buttonGreen = Emissive("M_BtnGreen", new Color(0.1f, 0.45f, 0.2f), 0.6f, new Color(0.001f, 0.001f, 0.001f));
            m.buttonRed = Emissive("M_BtnRed", new Color(0.6f, 0.07f, 0.05f), 0.6f, new Color(0.001f, 0.001f, 0.001f));
            m.buttonBlue = Emissive("M_BtnBlue", new Color(0.08f, 0.25f, 0.55f), 0.6f, new Color(0.001f, 0.001f, 0.001f));
            m.buttonGrey = Emissive("M_BtnGrey", new Color(0.2f, 0.21f, 0.23f), 0.55f, new Color(0.001f, 0.001f, 0.001f));
            m.buttonAmber = Emissive("M_BtnAmber", new Color(0.65f, 0.4f, 0.05f), 0.6f, new Color(0.001f, 0.001f, 0.001f));
            m.ledOff = Emissive("M_Led", new Color(0.05f, 0.05f, 0.05f), 0.9f, new Color(0.02f, 0.03f, 0.03f));
            m.knobRed = Emissive("M_KnobRed", new Color(0.55f, 0.04f, 0.03f), 0.75f, new Color(0.001f, 0.001f, 0.001f));
            m.fender = Lit("M_Fender", new Color(0.05f, 0.12f, 0.35f), 0.5f);

            // People
            m.skin = Lit("M_Skin", new Color(0.86f, 0.66f, 0.54f), 0.38f);
            m.skin2 = Lit("M_Skin2", new Color(0.6f, 0.42f, 0.31f), 0.38f);
            m.navy = Lit("M_Navy", new Color(0.05f, 0.08f, 0.18f), 0.3f, 0f, null, leatherN, 0.2f, new Vector2(3f, 3f));
            m.white = Lit("M_White", new Color(0.95f, 0.95f, 0.94f), 0.45f);
            m.gold = Lit("M_Gold", new Color(0.9f, 0.68f, 0.25f), 0.75f, 1f);
            m.black = Lit("M_Black", new Color(0.03f, 0.03f, 0.035f), 0.55f);
            m.hair = Lit("M_HairGrey", new Color(0.55f, 0.54f, 0.52f), 0.3f);
            m.hairBrown = Lit("M_HairBrown", new Color(0.16f, 0.09f, 0.05f), 0.35f);
            m.grey = Lit("M_ClothGrey", new Color(0.24f, 0.26f, 0.29f), 0.25f, 0f, null, leatherN, 0.2f, new Vector2(3f, 3f));
            m.orange = Lit("M_LifeVest", new Color(0.95f, 0.32f, 0.06f), 0.4f);
            m.eyes = Lit("M_Eyes", new Color(0.08f, 0.15f, 0.22f), 0.9f);
            m.khaki = Lit("M_Khaki", new Color(0.55f, 0.5f, 0.38f), 0.3f);
            m.denim = Lit("M_Trousers", new Color(0.12f, 0.14f, 0.2f), 0.25f, 0f, null, leatherN, 0.2f, new Vector2(3f, 3f));
            m.shoes = Lit("M_Shoes", new Color(0.12f, 0.08f, 0.06f), 0.5f);

            // World
            m.concrete = Lit("M_Concrete", Color.white, 0.25f, 0f, concrete, detailN, 0.5f, new Vector2(6f, 6f));
            m.stone = Lit("M_Stone", new Color(0.75f, 0.72f, 0.66f), 0.2f, 0f, rockTex, detailN, 0.8f, new Vector2(2f, 2f));
            m.rock = Lit("M_Rock", Color.white, 0.25f, 0f, rockTex, detailN, 1.2f, new Vector2(1.5f, 1.5f), null, true);
            m.woodPier = Lit("M_WoodPier", Color.white, 0.25f, 0f, woodPier, null, 1f, new Vector2(1f, 4f));
            m.wall = Lit("M_WallWhite", new Color(0.93f, 0.91f, 0.86f), 0.15f, 0f, null, detailN, 0.3f, new Vector2(3f, 3f));
            m.wall2 = Lit("M_WallOchre", new Color(0.88f, 0.74f, 0.52f), 0.15f, 0f, null, detailN, 0.3f, new Vector2(3f, 3f));
            m.roof = Lit("M_RoofTerracotta", new Color(0.66f, 0.3f, 0.18f), 0.25f, 0f, null, detailN, 0.6f, new Vector2(4f, 4f));
            m.roof2 = Lit("M_RoofSlate", new Color(0.25f, 0.28f, 0.32f), 0.35f);
            m.windowDark = Emissive("M_WindowDark", new Color(0.06f, 0.09f, 0.12f), 0.65f, new Color(0.001f, 0.001f, 0.001f));
            m.lighthouseRed = Lit("M_LighthouseRed", new Color(0.7f, 0.08f, 0.06f), 0.55f);
            m.lighthouseWhite = Lit("M_LighthouseWhite", new Color(0.95f, 0.95f, 0.93f), 0.5f);
            m.metalDark = Lit("M_MetalDark", new Color(0.12f, 0.13f, 0.14f), 0.5f, 0.6f);
            m.metalGreen = Lit("M_MetalGreen", new Color(0.12f, 0.25f, 0.2f), 0.45f, 0.4f);
            m.buoyRed = Lit("M_BuoyRed", new Color(0.75f, 0.07f, 0.05f), 0.55f);
            m.buoyGreen = Lit("M_BuoyGreen", new Color(0.05f, 0.5f, 0.2f), 0.55f);
            m.buoyYellow = Lit("M_BuoyYellow", new Color(0.95f, 0.75f, 0.05f), 0.55f);
            m.buoyBlack = Lit("M_BuoyBlack", new Color(0.04f, 0.04f, 0.045f), 0.5f);
            m.lampRed = Emissive("M_LampRed", new Color(0.5f, 0.05f, 0.05f), 0.9f, new Color(3f, 0.2f, 0.15f));
            m.lampGreen = Emissive("M_LampGreen", new Color(0.05f, 0.5f, 0.1f), 0.9f, new Color(0.2f, 3f, 0.4f));
            m.lampWhite = Emissive("M_LampWhite", new Color(0.9f, 0.9f, 0.85f), 0.9f, new Color(3f, 2.8f, 2.4f));
            m.lampOff = Emissive("M_LampOff", new Color(0.85f, 0.85f, 0.8f), 0.9f, new Color(0.15f, 0.14f, 0.12f));
            m.lampYellow = Emissive("M_LampYellow", new Color(0.9f, 0.7f, 0.1f), 0.9f, new Color(3f, 2.2f, 0.3f));
            m.sail = Lit("M_Sail", new Color(0.9f, 0.88f, 0.82f), 0.15f, 0f, null, null, 1f, null, null, false);
            m.trawlerHull = Lit("M_TrawlerHull", new Color(0.08f, 0.2f, 0.42f), 0.6f);
            m.trawlerRed = Lit("M_TrawlerRed", new Color(0.5f, 0.08f, 0.07f), 0.4f);
            m.foliage = Lit("M_Foliage", new Color(0.13f, 0.24f, 0.1f), 0.15f);
            m.foliage2 = Lit("M_Foliage2", new Color(0.22f, 0.31f, 0.12f), 0.15f);
            m.bark = Lit("M_Bark", new Color(0.28f, 0.2f, 0.14f), 0.15f);

            // Terrain layers
            // Scanned CC0 materials (Poly Haven) replace the procedural ones when downloaded
            if (HasPH("seaside_rock")) m.rock = PHLit("M_Rock_Scan", "seaside_rock", 1f, new Color(0.92f, 0.9f, 0.86f));
            if (HasPH("rock_face")) m.stone = PHLit("M_Stone_Scan", "rock_face", 4f, Color.white);
            if (HasPH("concrete_floor_worn_001")) m.concrete = PHLit("M_Concrete_Scan", "concrete_floor_worn_001", 3f, Color.white);
            if (HasPH("weathered_planks")) m.woodPier = PHLit("M_WoodPier_Scan", "weathered_planks", 2.5f, Color.white);
            if (HasPH("wood_floor_deck")) m.teak = PHLit("M_Teak_Scan", "wood_floor_deck", 1.6f, new Color(1f, 0.92f, 0.82f));
            if (HasPH("white_plaster_rough_01"))
            {
                m.wall = PHLit("M_WallWhite_Scan", "white_plaster_rough_01", 3f, new Color(1.5f, 1.47f, 1.42f));
                m.wall2 = PHLit("M_WallOchre_Scan", "white_plaster_rough_01", 3f, new Color(1.5f, 1.22f, 0.85f));
            }
            if (HasPH("clay_roof_tiles")) m.roof = PHLit("M_Roof_Scan", "clay_roof_tiles", 2f, Color.white);
            if (HasPH("leafy_grass") && HasPH("coast_sand_01") && HasPH("rock_face") && HasPH("damp_beach_sand"))
            {
                m.terrainLayers = new[]
                {
                    PHLayer("TL_Sand_Scan", "coast_sand_01", 4f),
                    PHLayer("TL_Grass_Scan", "leafy_grass", 3f, 1f, new Vector4(0.62f, 0.95f, 0.45f, 1f)),
                    PHLayer("TL_Rock_Scan", "rock_face", 8f),
                    PHLayer("TL_Seabed_Scan", "damp_beach_sand", 5f),
                    // No 5th "dirt" layer: URP draws up to 4 layers in a single pass (dirt is merged into grass and rock)
                };
                return m;
            }

            m.terrainLayers = new[]
            {
                SaveLayer("TL_Sand", sand, 12f),
                SaveLayer("TL_Grass", grass, 14f),
                SaveLayer("TL_Rock", rockTex, 18f, detailN),
                SaveLayer("TL_Seabed", seabed, 10f),
            };
            return m;
        }

        static TerrainLayer SaveLayer(string name, Texture2D albedo, float tile, Texture2D normal = null)
        {
            var l = new TerrainLayer { name = name, diffuseTexture = albedo, tileSize = new Vector2(tile, tile), normalMapTexture = normal, smoothness = 0.1f };
            string path = $"{GenDir}/{name}.terrainlayer";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(l, path);
            return l;
        }

        // ------------------------------------------------------------------ generic object helpers
        public static GameObject Obj(string name, Transform parent, Vector3 localPos = default, Vector3 localEuler = default)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            if (parent != null) go.layer = parent.gameObject.layer;
            return go;
        }

        public static GameObject MeshObj(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos = default, Vector3 localEuler = default, Vector3? scale = null, bool shadows = true)
        {
            var go = Obj(name, parent, localPos, localEuler);
            if (scale.HasValue) go.transform.localScale = scale.Value;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        static readonly Dictionary<string, Mesh> shapeCache = new Dictionary<string, Mesh>();

        /// <summary>Rounded box of the given size (cached by size).</summary>
        public static GameObject Box(string name, Transform parent, Vector3 size, Material mat, Vector3 localPos = default, Vector3 localEuler = default, float roundness = 0.12f, bool shadows = true)
        {
            string key = $"rb_{size.x:0.###}_{size.y:0.###}_{size.z:0.###}_{roundness:0.##}";
            if (!shapeCache.TryGetValue(key, out var mesh) || mesh == null)
            {
                // Near-cubic superellipsoids crack along their diagonals: use a real box for flat panels
                // Rounding resolution follows the thinnest side: a 6 cm rail needs 6 segments, not 14 (784 -> 144 triangles)
                int segments = Mathf.Clamp(Mathf.CeilToInt(Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 40f), 6, 14);
                mesh = roundness <= 0.12f ? MeshFactory.Box(size) : MeshFactory.RoundedBox(size, roundness, segments);
                mesh.name = key;
                shapeCache[key] = mesh;
            }
            return MeshObj(name, parent, mesh, mat, localPos, localEuler, null, shadows);
        }

        public static GameObject Cyl(string name, Transform parent, float rBottom, float rTop, float height, Material mat, Vector3 localPos = default, Vector3 localEuler = default, int segments = 24, bool centered = false)
        {
            string key = $"cy_{rBottom:0.###}_{rTop:0.###}_{height:0.###}_{segments}_{centered}";
            if (!shapeCache.TryGetValue(key, out var mesh) || mesh == null)
            {
                mesh = MeshFactory.Cylinder(rBottom, rTop, height, segments, true, centered);
                mesh.name = key;
                shapeCache[key] = mesh;
            }
            return MeshObj(name, parent, mesh, mat, localPos, localEuler);
        }

        /// <summary>Cylinder between two local points (rails, posts, spokes).</summary>
        public static GameObject Tube(string name, Transform parent, Vector3 a, Vector3 b, float radius, Material mat, int segments = 12)
        {
            float len = Vector3.Distance(a, b);
            var go = Cyl(name, parent, radius, radius, len, mat, a, default, segments);
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
            return go;
        }

        public static BoxCollider AddBoxCollider(GameObject go, Vector3 size, Vector3 center = default, bool trigger = false)
        {
            var c = go.AddComponent<BoxCollider>();
            c.size = size;
            c.center = center;
            c.isTrigger = trigger;
            return c;
        }
    }
}
