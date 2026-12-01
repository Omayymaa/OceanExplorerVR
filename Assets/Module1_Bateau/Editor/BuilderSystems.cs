using System.IO;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace OceanExplorer.EditorTools
{
    public static partial class SimulatorSceneBuilder
    {
        public const string VoiceJsonPath = Root + "/Voice/voice_lines.json";
        public const string VoiceLibraryPath = Root + "/Voice/VoiceLibrary.asset";
        public const string VoiceClipDir = Root + "/Audio/Voices";

        [System.Serializable] public class SpeakerInfo { public string displayName; public string elevenLabsVoiceId; public string localVoice; }
        [System.Serializable] public class SpeakersInfo { public SpeakerInfo Supervisor; public SpeakerInfo Driver; }
        [System.Serializable] public class LineEntry { public string id; public string speaker; public string text; }
        [System.Serializable] public class LinesFile { public SpeakersInfo speakers; public LineEntry[] lines; }

        public static LinesFile LoadLines() => JsonUtility.FromJson<LinesFile>(File.ReadAllText(VoiceJsonPath));

        /// <summary>Creates / refreshes the VoiceLibrary asset from the JSON and assigns any clip found in Audio/Voices.</summary>
        [MenuItem("Ocean Explorer/Mettre à jour la bibliothèque de voix", priority = 20)]
        public static VoiceLibrary RefreshVoiceLibrary()
        {
            var data = LoadLines();
            var lib = AssetDatabase.LoadAssetAtPath<VoiceLibrary>(VoiceLibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<VoiceLibrary>();
                AssetDatabase.CreateAsset(lib, VoiceLibraryPath);
            }
            lib.supervisorName = data.speakers.Supervisor.displayName;
            lib.driverName = data.speakers.Driver.displayName;
            if (string.IsNullOrEmpty(lib.supervisorVoiceId)) lib.supervisorVoiceId = data.speakers.Supervisor.elevenLabsVoiceId;
            if (string.IsNullOrEmpty(lib.driverVoiceId)) lib.driverVoiceId = data.speakers.Driver.elevenLabsVoiceId;
            lib.lines.Clear();
            int withClip = 0;
            foreach (var l in data.lines)
            {
                AudioClip clip = null;
                foreach (var ext in new[] { ".mp3", ".wav", ".ogg" })
                {
                    clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{VoiceClipDir}/{l.id}{ext}");
                    if (clip != null) break;
                }
                if (clip != null) withClip++;
                lib.lines.Add(new VoiceLine { id = l.id, speaker = l.speaker == "Driver" ? Speaker.Driver : Speaker.Supervisor, text = l.text, clip = clip });
            }
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Ocean Explorer] Voice library: {lib.lines.Count} lines, {withClip} with audio.");
            return lib;
        }

        static void CreateSystems(Mats m, BoatRig boat, Terrain terrain, Light sun)
        {
            // Camera: XR Origin (XR Rig) of the XRI Starter Assets, at the pilot's eyes
            var cam = CreateXRRig(boat);

            boat.root.GetComponentInChildren<ChartDisplay>().terrain = terrain;

            // Post-processing
            var volGo = new GameObject("PostProcessing");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            string profilePath = GenDir + "/OceanPostProcess.asset";
            if (File.Exists(profilePath)) AssetDatabase.DeleteAsset(profilePath);
            AssetDatabase.CreateAsset(profile, profilePath);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.1f);
            bloom.clamp.Override(8f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(new Color(1f, 0.97f, 0.92f));
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.15f);
            ca.contrast.Override(12f);
            ca.saturation.Override(10f);
            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(4f);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.22f);
            vig.smoothness.Override(0.45f);
            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.98f, 1.0f, 1.04f, 0f));
            foreach (var comp in profile.components) AssetDatabase.AddObjectToAsset(comp, profile);
            EditorUtility.SetDirty(profile);
            vol.sharedProfile = profile;

            // Day / night
            var env = sun.transform.parent.gameObject;
            var moonGo = Obj("Moon", env.transform);
            moonGo.transform.rotation = Quaternion.LookRotation(-(Quaternion.Euler(-42f, 230f, 0f) * Vector3.forward));
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.62f, 0.72f, 1f);
            moon.intensity = 0.35f;
            moon.shadows = LightShadows.Hard; // faint night light: soft filtering is not visible
            moon.shadowStrength = 0.8f;
            moon.shadowBias = 0.02f;
            moon.shadowNormalBias = 0.12f;
            moon.enabled = false;
            var dn = env.AddComponent<DayNightController>();
            dn.sun = sun;
            dn.moon = moon;
            dn.sky = env.GetComponent<SkyController>();
            dn.postProcess = vol;
            dn.searchlight = boat.searchlight;
            dn.cabinLight = boat.cabinLight;
            var beam = GameObject.Find("Lighthouse/Beam");
            dn.lighthouseBeam = beam != null ? beam.GetComponent<Light>() : null;
            dn.nightGlowMaterials = new[] { m.windowDark, m.lampOff };

            // Game systems
            var sim = new GameObject("Simulation");
            var voice = sim.AddComponent<VoiceSystem>();
            voice.library = RefreshVoiceLibrary();
            voice.supervisorSource = boat.supervisorVoice;
            voice.driverSource = boat.driverVoice;
            voice.muteDriver = true; // the VR user plays the pilot: only the captain speaks
            var mission = sim.AddComponent<MissionManager>();
            mission.boat = boat.controller;
            mission.damage = boat.damage;
            mission.steps = MissionManager.DefaultSteps();
            var gm = sim.AddComponent<GameManager>();
            gm.boat = boat.controller;
            gm.mission = mission;

            // HUD creation de navas qui va contenir les element de l'interface UI 
            var hudGo = new GameObject("HUD", typeof(RectTransform));
            hudGo.layer = 5;
            var canvas = hudGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = hudGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            hudGo.AddComponent<GraphicRaycaster>();
            var hud = hudGo.AddComponent<HUDController>();
            hud.boat = boat.controller;
            hud.damage = boat.damage;
            hud.cam = cam;

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<XRUIInputModule>();
        }

        /// <summary>
        /// XR test objects: a 0.15 m grabbable cube on the dashboard within the pilot's reach (left of the helm pod),
        /// and XRControllerDebug on the Left / Right Controller of the XR Origin.
        /// </summary>
        static void CreateXRTestObjects(Mats m, BoatRig boat)
        {
            const float size = 0.15f;
            var dash = boat.root.transform.Find("Wheelhouse/Dashboard");
            if (dash == null) throw new System.InvalidOperationException("Wheelhouse/Dashboard not found on the player boat");

            // On the DashTop (top at FloorY + 0.8875), between the helm pod (x -0.55) and the engine buttons (x -1.02)
            var cube = Box("Cube_Test", dash, Vector3.one * size, m.orange, new Vector3(-0.85f, FloorY + 0.8875f + size * 0.5f, 1.1f));
            var col = cube.AddComponent<BoxCollider>();
            col.size = Vector3.one * size;

            // Kinematic: the dashboard has no collider and the cabin is inside the boat colliders,
            // so a falling cube would drop through or push the boat. Contacts with the "Boat" layer are excluded.
            var rb = cube.AddComponent<Rigidbody>();
            rb.mass = 0.5f;
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.excludeLayers = 1 << LayerBoat;
            col.excludeLayers = 1 << LayerBoat;

            var grab = cube.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = false;
            grab.retainTransformParent = true; // back under the dashboard on release: it keeps moving with the boat

            // Controller pose logs
            var origin = Object.FindFirstObjectByType<XROrigin>(FindObjectsInactive.Include);
            if (origin == null) throw new System.InvalidOperationException("XR Origin not found: CreateSystems must run first");
            foreach (var controllerName in new[] { "Left Controller", "Right Controller" })
            {
                Transform controller = null;
                foreach (var tr in origin.GetComponentsInChildren<Transform>(true))
                    if (tr.name == controllerName) { controller = tr; break; }
                if (controller == null) throw new System.InvalidOperationException(controllerName + " not found in the XR Origin");
                controller.gameObject.AddComponent<XRControllerDebug>();
            }
        }

        const string XRSamplesDir ="Assets/Samples/XR Interaction Toolkit/3.7.0";
        const string XROriginPrefabPath = XRSamplesDir + "/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
        const string XRIDefaultActionsPath = XRSamplesDir + "/Starter Assets/XRI Default Input Actions.inputactions";
        const string XRSimulatorPrefabPath = XRSamplesDir + "/XR Interaction Simulator/XR Interaction Simulator.prefab";

        /// <summary>
        /// Instantiates the XR Origin (XR Rig) as a child of the boat at the pilot's eyes (CameraAnchor_Helm, yaw only),
        /// with locomotion off, plus the XR Interaction Manager, the Input Action Manager and the XR Interaction Simulator.
        /// Returns the XR camera (the only MainCamera and AudioListener of the scene).
        /// </summary>
        static Camera CreateXRRig(BoatRig boat)
        {
            var originPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(XROriginPrefabPath);
            if (originPrefab == null) throw new FileNotFoundException("XR Origin (XR Rig) prefab not found (import the XRI Starter Assets sample)", XROriginPrefabPath);
            var originGo = (GameObject)PrefabUtility.InstantiatePrefab(originPrefab);

            // Child of the boat, on the pilot's eyes; yaw only (the head gives the pitch)
            Transform helm = boat.helmAnchor;
            originGo.transform.SetParent(helm.parent, false);
            // Origin at the pilot's eyes, in the boat's local space (x of CameraAnchor_Helm = -0.55)
            originGo.transform.localPosition = new Vector3(helm.localPosition.x, 3.05f, 0.50f);
            originGo.transform.localRotation = Quaternion.Euler(0f, helm.localEulerAngles.y, 0f);

            // Device mode: the Camera Y Offset is applied (Floor mode would ignore it)
            var origin = originGo.GetComponent<XROrigin>();
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
            origin.CameraYOffset = 0f; // the origin itself is at eye height
            // Same height on the Camera Offset object, so the scene view matches Play mode before XROrigin applies it
            if (origin.CameraFloorOffsetObject != null)
                origin.CameraFloorOffsetObject.transform.localPosition = new Vector3(0f, origin.CameraYOffset, 0f);

            // No locomotion on a moving boat: providers, mediator, body transformer and CharacterController off
            var locomotion = originGo.transform.Find("Locomotion");
            if (locomotion != null) locomotion.gameObject.SetActive(false);
            foreach (var p in originGo.GetComponentsInChildren<LocomotionProvider>(true)) p.enabled = false;
            foreach (var lm in originGo.GetComponentsInChildren<LocomotionMediator>(true)) lm.enabled = false;
            foreach (var bt in originGo.GetComponentsInChildren<XRBodyTransformer>(true)) bt.enabled = false;
            foreach (var cc in originGo.GetComponentsInChildren<CharacterController>(true)) cc.enabled = false;

            // Input Action Manager with the XRI Default Input Actions
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(XRIDefaultActionsPath);
            if (actions == null) throw new FileNotFoundException("XRI Default Input Actions not found", XRIDefaultActionsPath);
            var iam = originGo.GetComponent<InputActionManager>();
            if (iam == null) iam = originGo.AddComponent<InputActionManager>();
            if (iam.actionAssets == null) iam.actionAssets = new System.Collections.Generic.List<InputActionAsset>();
            if (!iam.actionAssets.Contains(actions)) iam.actionAssets.Add(actions);

            // XR camera: same rendering settings as the former Main Camera
            var cam = origin.Camera;
            cam.gameObject.tag = "MainCamera";
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 6000f;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            var camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (camData == null) camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = false;
            // No post-process anti-aliasing (SMAA): the MSAA x2 of the pipeline asset already smooths the edges
            camData.antialiasing = AntialiasingMode.None;
            camData.renderShadows = true;
            if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();

            // The player sees through the pilot's eyes: her head stays hidden (shadows only)
            var driver = boat.driver;
            if (driver.hideHeadByScale && driver.head != null) driver.head.localScale *= 0.001f;
            if (driver.headRenderers != null)
                foreach (var r in driver.headRenderers)
                    if (r != null) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;

            // XR Interaction Manager
            new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();

            // XR Interaction Simulator (editor only: stripped from player builds)
            var simPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(XRSimulatorPrefabPath);
            if (simPrefab == null) throw new FileNotFoundException("XR Interaction Simulator prefab not found (import the XRI sample)", XRSimulatorPrefabPath);
            var simGo = (GameObject)PrefabUtility.InstantiatePrefab(simPrefab);
            simGo.tag = "EditorOnly";

            // The simulator's keyboard head translation (WASD, Q/E) and rotation (arrows) use the same keys as HelmInput:
            // they are switched off so the view stays at the pilot's place. Tab, [ ], and mouse look are kept.
            var simulator = simGo.GetComponentInChildren<XRInteractionSimulator>(true);
            if (simulator == null) throw new System.InvalidOperationException("XRInteractionSimulator component not found in the simulator prefab");
            simulator.translateXInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;
            simulator.translateYInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;
            simulator.translateZInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;
            simulator.keyboardRotationDeltaInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;
            PrefabUtility.RecordPrefabInstancePropertyModifications(simulator);
            EditorUtility.SetDirty(simulator);

            // Only one MainCamera and one AudioListener in the scene
            foreach (var other in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (other != cam && other.CompareTag("MainCamera")) other.tag = "Untagged";
            foreach (var al in Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (al.gameObject != cam.gameObject) Object.DestroyImmediate(al);

            return cam;
        }
    }
}
