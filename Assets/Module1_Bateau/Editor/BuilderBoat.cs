using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanExplorer.EditorTools
{
    public static partial class SimulatorSceneBuilder
    {
        public class BoatRig
        {
            public GameObject root;
            public BoatController controller;
            public BoatDamage damage;
            public Transform cabinAnchor, helmAnchor;
            public HumanoidRig driver, supervisor;
            public DriverAgent driverAgent;
            public SupervisorAgent supervisorAgent;
            public AudioSource supervisorVoice, driverVoice;
            public RectTransform engineScreen, chartScreen, radarScreen;
            public Light searchlight, cabinLight;
        }

        const float FloorY = 1.33f;
        const float RoofY = 3.38f;

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayerRecursive(c.gameObject, layer);
        }

        static TextMeshPro Label3D(Transform parent, string text, Vector3 pos, Vector3 euler, Vector2 size, Color color, float maxSize = 0.5f)
        {
            var go = Obj("Label_" + text, parent, pos, euler);
            var t = go.AddComponent<TextMeshPro>();
            t.text = text;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.fontStyle = FontStyles.Bold;
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.01f;
            t.fontSizeMax = maxSize;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = size;
            return t;
        }

        static DashButton Button(Transform dash, Mats m, string name, DashAction action, Material capMat, Vector3 pos, string label, string hint, bool mushroom = false)
        {
            var root = Obj("Btn_" + name, dash, pos);
            root.layer = LayerInteractable;
            AddBoxCollider(root, new Vector3(0.1f, 0.07f, 0.085f), new Vector3(0, 0.02f, 0), true);
            Box("Base", root.transform, new Vector3(0.095f, 0.02f, 0.078f), m.black, Vector3.zero, default, 0.25f);
            GameObject cap;
            if (mushroom)
            {
                cap = Obj("Cap", root.transform, new Vector3(0, 0.02f, 0));
                Cyl("Stem", cap.transform, 0.018f, 0.018f, 0.025f, m.black, Vector3.zero, default, 12);
                MeshObj("Head", cap.transform, Persist(MeshFactory.RoundedBox(new Vector3(0.075f, 0.03f, 0.075f), 0.9f, 12)), capMat, new Vector3(0, 0.03f, 0));
            }
            else cap = Box("Cap", root.transform, new Vector3(0.078f, 0.024f, 0.06f), capMat, new Vector3(0, 0.018f, 0), default, 0.3f);
            var led = Box("Led", root.transform, new Vector3(0.012f, 0.008f, 0.012f), m.ledOff, new Vector3(0.036f, 0.014f, -0.03f), default, 1f);
            Label3D(root.transform, label, new Vector3(0, 0.002f, 0.058f), new Vector3(90, 0, 0), new Vector2(0.11f, 0.024f), new Color(0.85f, 0.88f, 0.9f), 0.25f);
            var b = root.AddComponent<DashButton>();
            b.action = action;
            b.cap = cap.transform;
            b.led = led.GetComponent<Renderer>();
            b.label = label;
            b.hint = hint;
            b.highlightRenderers = cap.GetComponentsInChildren<Renderer>();
            return b;
        }

        static RectTransform Screen(Transform housing, Mats m, string name, float x, float w, float h)
        {
            Box(name + "_Bezel", housing, new Vector3(w + 0.035f, h + 0.035f, 0.03f), m.screenBezel, new Vector3(x, 0f, -0.08f), default, 0.08f);
            Box(name + "_Glass", housing, new Vector3(w, h, 0.004f), m.screenOff, new Vector3(x, 0f, -0.097f), default, 0.02f);
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(housing, false);
            var rt = (RectTransform)go.transform;
            rt.localPosition = new Vector3(x, 0f, -0.1005f);
            rt.localRotation = Quaternion.identity;
            float px = 1000f;
            rt.sizeDelta = new Vector2(px, px * h / w);
            rt.localScale = Vector3.one * (w / px);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var scaler = go.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 3f;
            return rt;
        }

        static ParticleSystem Particles(string name, Transform parent, Vector3 pos, Vector3 euler, Material mat, float lifeMin, float lifeMax, float speedMin, float speedMax,
            float sizeMin, float sizeMax, float gravity, int max, Color color, bool horizontal, ParticleSystemShapeType shape, Vector3 shapeScale, float growth = 2f, float coneAngle = 20f)
        {
            var go = Obj(name, parent, pos, euler);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var sh = ps.shape;
            sh.shapeType = shape;
            sh.scale = shapeScale;
            sh.angle = coneAngle;
            sh.radius = 0.3f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, growth));
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = horizontal ? ParticleSystemRenderMode.HorizontalBillboard : ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = horizontal ? 10f : 0f;
            return ps;
        }

        static BoatRig CreatePlayerBoat(Mats m)
        {
            var rig = new BoatRig();
            var boat = Obj("PlayerBoat_Explorer", null, PlayerStart);
            boat.layer = LayerBoat;
            rig.root = boat;
            var t = boat.transform;

            // ---------------------------------------------------------- hull
            var hs = ResearchHull;
            var hull = MeshObj("Hull", t, Persist(MeshFactory.Hull(hs, -1.2f, 1.8f)), m.hull, new Vector3(0f, 0f, HullOffset));
            var colHs = hs;
            colHs.stations = 12;
            var hullCol = hull.AddComponent<MeshCollider>();
            hullCol.sharedMesh = Persist(MeshFactory.Hull(colHs));
            hullCol.convex = true;
            MeshObj("Deck", t, Persist(MeshFactory.HullDeck(hs, 0f, 0.05f, 0.6f)), m.deck, new Vector3(0f, 0f, HullOffset));

            // ---------------------------------------------------------- wheelhouse
            var cab = Obj("Wheelhouse", t);
            var c = cab.transform;
            float zBack = -1.9f, zFront = 1.72f, cabLen = zFront - zBack, zMid = (zFront + zBack) * 0.5f;
            Box("Floor", c, new Vector3(2.9f, 0.08f, cabLen), m.teak, new Vector3(0, FloorY - 0.04f, zMid), default, 0.03f);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 1.45f;
                Box("SideLower", c, new Vector3(0.08f, 1.04f, cabLen), m.gelcoat, new Vector3(x, FloorY + 0.52f, zMid), default, 0.04f);
                Box("SideUpper", c, new Vector3(0.08f, 0.2f, cabLen), m.gelcoat, new Vector3(x, RoofY - 0.1f, zMid), default, 0.04f);
                MeshObj("SideGlass", c, Persist(MeshFactory.RoundedBox(new Vector3(0.012f, 0.84f, cabLen - 0.1f), 0.05f, 6)), m.glass, new Vector3(x, FloorY + 1.46f, zMid), default, null, false);
                foreach (float z in new[] { zBack + 0.05f, -0.55f, 0.65f, zFront - 0.05f })
                    Box("Post", c, new Vector3(0.09f, 0.86f, 0.08f), m.gelcoat, new Vector3(x, FloorY + 1.46f, z), default, 0.1f);
                Box("Trim", c, new Vector3(0.12f, 0.05f, cabLen), m.dashTrim, new Vector3(x, FloorY + 1.04f, zMid), default, 0.3f);
            }
            Box("BackLower", c, new Vector3(2.98f, 1.04f, 0.08f), m.gelcoat, new Vector3(0, FloorY + 0.52f, zBack), default, 0.04f);
            Box("BackUpper", c, new Vector3(2.98f, 0.2f, 0.08f), m.gelcoat, new Vector3(0, RoofY - 0.1f, zBack), default, 0.04f);
            MeshObj("BackGlass", c, Persist(MeshFactory.RoundedBox(new Vector3(2.85f, 0.84f, 0.012f), 0.05f, 6)), m.glass, new Vector3(0, FloorY + 1.46f, zBack), default, null, false);
            Box("BackPost", c, new Vector3(0.08f, 0.86f, 0.09f), m.gelcoat, new Vector3(0, FloorY + 1.46f, zBack), default, 0.1f);
            Box("FrontLower", c, new Vector3(2.98f, 1.04f, 0.08f), m.gelcoat, new Vector3(0, FloorY + 0.52f, zFront), default, 0.04f);

            // Raked windshield (3 panes, 4 mullions)
            float wsBottom = FloorY + 1.04f, wsTopZ = 1.3f;
            Vector3 wsCenter = new Vector3(0f, (wsBottom + RoofY) * 0.5f, (zFront + wsTopZ) * 0.5f);
            float wsLen = Vector2.Distance(new Vector2(wsBottom, zFront), new Vector2(RoofY, wsTopZ));
            float rake = -Mathf.Atan2(zFront - wsTopZ, RoofY - wsBottom) * Mathf.Rad2Deg;
            var ws = Obj("Windshield", c, wsCenter, new Vector3(rake, 0, 0));
            foreach (float x in new[] { -0.965f, 0f, 0.965f })
                MeshObj("Pane", ws.transform, Persist(MeshFactory.RoundedBox(new Vector3(0.9f, wsLen, 0.012f), 0.03f, 6)), m.glass, new Vector3(x, 0, 0), default, null, false);
            foreach (float x in new[] { -1.44f, -0.483f, 0.483f, 1.44f })
                Box("Mullion", ws.transform, new Vector3(0.07f, wsLen + 0.04f, 0.07f), m.dashTrim, new Vector3(x, 0, 0), default, 0.2f);
            foreach (float x in new[] { -0.965f, 0f, 0.965f })
                Box("Wiper", ws.transform, new Vector3(0.02f, 0.55f, 0.012f), m.black, new Vector3(x + 0.12f, -wsLen * 0.5f + 0.32f, -0.02f), new Vector3(0, 0, -62f), 0.3f);

            // Roof, headliner, grab rails, overhead console
            Box("Roof", c, new Vector3(3.15f, 0.12f, cabLen + 0.55f), m.gelcoat, new Vector3(0, RoofY + 0.06f, zMid + 0.12f), default, 0.08f);
            // Invisible thick shadow casters: thin panels let sunlight leak through with shadow bias
            void Blocker(string name, Vector3 size, Vector3 pos)
            {
                var b = Box(name, c, size, m.gelcoat, pos, default, 0.02f);
                b.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            }
            Blocker("ShadowBlock_Roof", new Vector3(3.3f, 0.5f, cabLen + 0.7f), new Vector3(0, RoofY + 0.37f, zMid + 0.12f));
            Blocker("ShadowBlock_Left", new Vector3(0.4f, 1.0f, cabLen), new Vector3(-1.69f, FloorY + 0.52f, zMid));
            Blocker("ShadowBlock_Right", new Vector3(0.4f, 1.0f, cabLen), new Vector3(1.69f, FloorY + 0.52f, zMid));
            Blocker("ShadowBlock_Back", new Vector3(3.3f, 1.0f, 0.4f), new Vector3(0, FloorY + 0.52f, zBack - 0.24f));
            Blocker("ShadowBlock_Front", new Vector3(3.3f, 1.0f, 0.4f), new Vector3(0, FloorY + 0.52f, zFront + 0.24f));
            Box("Headliner", c, new Vector3(2.8f, 0.03f, cabLen - 0.1f), m.headliner, new Vector3(0, RoofY - 0.015f, zMid), default, 0.1f);
            Tube("GrabRail_R", c, new Vector3(0.8f, RoofY - 0.13f, -0.6f), new Vector3(0.8f, RoofY - 0.13f, 1.0f), 0.016f, m.chrome);
            Tube("GrabRail_L", c, new Vector3(-0.95f, RoofY - 0.13f, -0.6f), new Vector3(-0.95f, RoofY - 0.13f, 1.0f), 0.016f, m.chrome);
            foreach (float z in new[] { -0.6f, 1.0f })
            {
                Tube("Bracket", c, new Vector3(0.8f, RoofY - 0.13f, z), new Vector3(0.8f, RoofY, z), 0.012f, m.chrome);
                Tube("Bracket", c, new Vector3(-0.95f, RoofY - 0.13f, z), new Vector3(-0.95f, RoofY, z), 0.012f, m.chrome);
            }
            var railTarget = Obj("SupervisorHandTarget", c, new Vector3(0.8f, RoofY - 0.13f, 0.28f));
            var over = Box("OverheadConsole", c, new Vector3(0.9f, 0.12f, 0.35f), m.dashBlack, new Vector3(-0.2f, RoofY - 0.07f, 1.05f), default, 0.15f);
            Box("VHF", over.transform, new Vector3(0.3f, 0.08f, 0.02f), m.screenBezel, new Vector3(-0.2f, -0.01f, -0.18f), default, 0.2f);
            Box("VHFDisplay", over.transform, new Vector3(0.12f, 0.04f, 0.005f), m.lampYellow, new Vector3(-0.25f, -0.01f, -0.19f), default, 0.1f);
            Box("Switches", over.transform, new Vector3(0.3f, 0.06f, 0.02f), m.dashTrim, new Vector3(0.2f, -0.01f, -0.18f), default, 0.2f);
            var cabinLightGo = Obj("CabinLight", c, new Vector3(0, RoofY - 0.32f, -0.3f));
            var cabinLight = cabinLightGo.AddComponent<Light>();
            cabinLight.type = LightType.Point;
            cabinLight.range = 3.6f;
            cabinLight.intensity = 0.55f;
            cabinLight.color = new Color(1f, 0.88f, 0.72f);
            cabinLight.shadows = LightShadows.None;
            cabinLight.enabled = false; // switched on at night by DayNightController

            // Back bench, extinguisher, life ring
            Box("Bench", c, new Vector3(2.0f, 0.46f, 0.45f), m.leather, new Vector3(0, FloorY + 0.23f, zBack + 0.3f), default, 0.2f);
            Box("BenchBack", c, new Vector3(2.0f, 0.5f, 0.12f), m.leather, new Vector3(0, FloorY + 0.7f, zBack + 0.1f), new Vector3(-8, 0, 0), 0.25f);
            Cyl("Extinguisher", c, 0.06f, 0.06f, 0.42f, m.buoyRed, new Vector3(1.32f, FloorY + 0.1f, zBack + 0.15f), default, 12);
            MeshObj("LifeRing", c, Persist(MeshFactory.Torus(0.28f, 0.07f, 32, 10)), m.orange, new Vector3(0, FloorY + 1.0f, zBack - 0.08f), new Vector3(90, 0, 0));

            // ---------------------------------------------------------- helm console
            var dash = Obj("Dashboard", c).transform;
            Box("ConsoleUpper", dash, new Vector3(2.86f, 0.42f, 0.75f), m.dashBlack, new Vector3(0, FloorY + 0.66f, 1.33f), default, 0.05f);
            Box("ConsoleFootwell", dash, new Vector3(2.86f, 0.46f, 0.5f), m.dashBlack, new Vector3(0, FloorY + 0.23f, 1.46f), default, 0.05f);
            Box("DashTop", dash, new Vector3(2.88f, 0.035f, 0.77f), m.dashTrim, new Vector3(0, FloorY + 0.87f, 1.33f), default, 0.1f);
            Box("DashEdge", dash, new Vector3(2.9f, 0.05f, 0.05f), m.leatherDark, new Vector3(0, FloorY + 0.86f, 0.955f), default, 0.6f);
            Tube("Footrest", dash, new Vector3(-0.85f, FloorY + 0.14f, 1.12f), new Vector3(-0.25f, FloorY + 0.14f, 1.12f), 0.02f, m.chrome);

            var housing = Box("ScreenHousing", dash, new Vector3(2.72f, 0.58f, 0.16f), m.dashBlack, new Vector3(0, FloorY + 1.17f, 1.56f), new Vector3(20, 0, 0), 0.06f).transform;
            Box("Visor", housing, new Vector3(2.76f, 0.04f, 0.22f), m.dashTrim, new Vector3(0, 0.3f, -0.05f), default, 0.2f);
            rig.engineScreen = Screen(housing, m, "Screen_Engine", -0.9f, 0.76f, 0.47f);
            rig.chartScreen = Screen(housing, m, "Screen_Chart", 0f, 0.86f, 0.52f);
            rig.radarScreen = Screen(housing, m, "Screen_Radar", 0.9f, 0.76f, 0.47f);
            float dashY = FloorY + 0.89f;

            // Compass binnacle
            var compass = Obj("Compass", dash, new Vector3(0.05f, dashY, 1.18f));
            Cyl("Base", compass.transform, 0.1f, 0.085f, 0.06f, m.black, Vector3.zero, default, 24);
            var card = Obj("Card", compass.transform, new Vector3(0, 0.075f, 0));
            MeshObj("Disc", card.transform, Persist(MeshFactory.Disc(0.078f, 40)), m.carbon, Vector3.zero);
            var faceGo = new GameObject("Face", typeof(RectTransform));
            faceGo.transform.SetParent(card.transform, false);
            var face = (RectTransform)faceGo.transform;
            face.localPosition = new Vector3(0, 0.002f, 0);
            face.localRotation = Quaternion.Euler(90, 0, 0);
            face.sizeDelta = new Vector2(300, 300);
            face.localScale = Vector3.one * (0.15f / 300f);
            faceGo.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            faceGo.AddComponent<UnityEngine.UI.CanvasScaler>().dynamicPixelsPerUnit = 4f;
            MeshObj("Dome", compass.transform, Persist(MeshFactory.RoundedBox(new Vector3(0.2f, 0.2f, 0.2f), 1f, 20)), m.glass, new Vector3(0, 0.06f, 0), default, null, false);
            Box("Lubber", compass.transform, new Vector3(0.006f, 0.025f, 0.012f), m.buoyRed, new Vector3(0, 0.085f, 0.085f), default, 0.3f);
            var cc = compass.AddComponent<CompassCard>();
            cc.card = card.transform;
            cc.face = face;

            // Throttle lever
            var leverRoot = Obj("ThrottleLever", dash, new Vector3(-0.15f, dashY, 1.07f));
            leverRoot.layer = LayerInteractable;
            Box("Housing", leverRoot.transform, new Vector3(0.11f, 0.07f, 0.24f), m.dashTrim, new Vector3(0, 0.035f, 0), default, 0.3f);
            Box("Slot", leverRoot.transform, new Vector3(0.025f, 0.01f, 0.2f), m.black, new Vector3(0, 0.07f, 0), default, 0.5f);
            var pivot = Obj("Pivot", leverRoot.transform, new Vector3(0, 0.07f, 0));
            Cyl("Arm", pivot.transform, 0.011f, 0.011f, 0.17f, m.chrome, Vector3.zero, default, 10);
            var knob = MeshObj("Knob", pivot.transform, Persist(MeshFactory.RoundedBox(new Vector3(0.07f, 0.045f, 0.045f), 0.8f, 12)), m.knobRed, new Vector3(0, 0.18f, 0));
            Label3D(leverRoot.transform, "AR", new Vector3(0.075f, 0.072f, -0.08f), new Vector3(90, 0, 0), new Vector2(0.04f, 0.02f), new Color(1f, 0.7f, 0.3f), 0.2f);
            Label3D(leverRoot.transform, "N", new Vector3(0.075f, 0.072f, 0f), new Vector3(90, 0, 0), new Vector2(0.04f, 0.02f), Color.white, 0.2f);
            Label3D(leverRoot.transform, "AV", new Vector3(0.075f, 0.072f, 0.08f), new Vector3(90, 0, 0), new Vector2(0.04f, 0.02f), new Color(0.4f, 1f, 0.6f), 0.2f);
            AddBoxCollider(leverRoot, new Vector3(0.13f, 0.3f, 0.3f), new Vector3(0, 0.15f, 0), true);
            var lever = leverRoot.AddComponent<ThrottleLever>();
            lever.pivot = pivot.transform;
            lever.handle = knob.transform;
            lever.label = "MANETTE DES GAZ";
            lever.hint = "Glisser vers le haut/bas ou molette : régime et sens de marche";
            lever.highlightRenderers = new[] { knob.GetComponent<Renderer>() };

            // Steering wheel
            var driverRoot = new Vector3(-0.55f, FloorY, 0.5f);
            var wheelRoot = Obj("SteeringWheel", c, new Vector3(-0.55f, FloorY + 0.97f, 0.88f), new Vector3(-60f, 0f, 0f));
            wheelRoot.layer = LayerInteractable;
            Cyl("Shaft", wheelRoot.transform, 0.025f, 0.03f, 0.2f, m.dashTrim, new Vector3(0, -0.2f, 0), default, 12);
            Box("HelmPod", dash, new Vector3(0.22f, 0.12f, 0.2f), m.dashTrim, new Vector3(-0.55f, dashY - 0.01f, 1.02f), new Vector3(-30, 0, 0), 0.3f);
            var spin = Obj("Spin", wheelRoot.transform);
            var rim = MeshObj("Rim", spin.transform, Persist(MeshFactory.Torus(0.2f, 0.017f, 48, 12)), m.leatherDark);
            Cyl("Hub", spin.transform, 0.045f, 0.04f, 0.05f, m.chrome, Vector3.zero, default, 20, true);
            for (int i = 0; i < 3; i++)
            {
                float a = (90f + i * 120f) * Mathf.Deg2Rad;
                Tube("Spoke", spin.transform, Vector3.zero, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.19f, 0.009f, m.chrome, 8);
            }
            var gripRoot = Obj("GripRoot", wheelRoot.transform);
            var gripL = Obj("Grip_L", gripRoot.transform, new Vector3(-0.17f, 0.03f, 0.1f));
            var gripR = Obj("Grip_R", gripRoot.transform, new Vector3(0.17f, 0.03f, 0.1f));
            AddBoxCollider(wheelRoot, new Vector3(0.46f, 0.1f, 0.46f), Vector3.zero, true);
            var wheel = wheelRoot.AddComponent<SteeringWheel>();
            wheel.wheel = spin.transform;
            wheel.gripRoot = gripRoot.transform;
            wheel.leftGrip = gripL.transform;
            wheel.rightGrip = gripR.transform;
            wheel.label = "BARRE (VOLANT)";
            wheel.hint = "Glisser horizontalement pour tourner la barre";
            wheel.highlightRenderers = new[] { rim.GetComponent<Renderer>() };

            // Buttons
            var engineBtn = Button(dash, m, "Engine", DashAction.EngineToggle, m.buttonGreen, new Vector3(-1.22f, dashY, 1.06f), "MOTEUR", "Démarrer / arrêter le moteur (manette au neutre)");
            var emergencyBtn = Button(dash, m, "Emergency", DashAction.Emergency, m.buttonRed, new Vector3(-1.02f, dashY, 1.06f), "URGENCE", "Arrêt d'urgence : coupe le moteur et met la manette au neutre", true);
            var hornBtn = Button(dash, m, "Horn", DashAction.Horn, m.buttonGrey, new Vector3(-1.22f, dashY, 1.25f), "KLAXON", "Signal sonore (maintenir)");
            var lightsBtn = Button(dash, m, "Lights", DashAction.Lights, m.buttonBlue, new Vector3(-1.02f, dashY, 1.25f), "FEUX", "Feux de navigation");
            Button(dash, m, "SteerPort", DashAction.SteerPort, m.buttonRed, new Vector3(-0.44f, dashY, 1.28f), "◄ BÂBORD", "Tourner la barre à gauche (maintenir)");
            Button(dash, m, "SteerCenter", DashAction.SteerCenter, m.buttonGrey, new Vector3(-0.32f, dashY, 1.28f), "BARRE 0", "Remettre la barre au centre");
            Button(dash, m, "SteerStbd", DashAction.SteerStarboard, m.buttonGreen, new Vector3(-0.2f, dashY, 1.28f), "TRIBORD ►", "Tourner la barre à droite (maintenir)");
            var telegraph = Obj("Telegraph", dash, new Vector3(0.6f, dashY, 1.06f)).transform;
            Button(telegraph, m, "Astern", DashAction.TelegraphAstern, m.buttonAmber, new Vector3(-0.3f, 0, 0), "AR", "Machine arrière");
            Button(telegraph, m, "Stop", DashAction.TelegraphStop, m.buttonRed, new Vector3(-0.15f, 0, 0), "STOP", "Stoppez les machines (neutre)");
            Button(telegraph, m, "Slow", DashAction.TelegraphSlow, m.buttonGreen, new Vector3(0f, 0, 0), "LENTE", "En avant lente (≈ 5 nœuds)");
            Button(telegraph, m, "Half", DashAction.TelegraphHalf, m.buttonGreen, new Vector3(0.15f, 0, 0), "DEMI", "En avant demi (≈ 13 nœuds)");
            Button(telegraph, m, "Full", DashAction.TelegraphFull, m.buttonGreen, new Vector3(0.3f, 0, 0), "TOUTE", "En avant toute (≈ 26 nœuds)");
            Label3D(telegraph, "TRANSMETTEUR D'ORDRES", new Vector3(0, 0.002f, -0.07f), new Vector3(90, 0, 0), new Vector2(0.6f, 0.025f), new Color(1f, 0.78f, 0.3f), 0.3f);
            var autoBtn = Button(dash, m, "Autopilot", DashAction.Autopilot, m.buttonAmber, new Vector3(0.3f, dashY, 1.27f), "PILOTE AUTO", "Pilote automatique : maintien du cap actuel");
            Button(dash, m, "Demo", DashAction.DemoMode, m.buttonBlue, new Vector3(0.45f, dashY, 1.27f), "PILOTE IA", "Mode démonstration : l'agent pilote exécute les ordres du superviseur");
            Button(dash, m, "Camera", DashAction.CameraNext, m.buttonGrey, new Vector3(0.6f, dashY, 1.27f), "CAMÉRA", "Changer de point de vue");
            Button(dash, m, "DayNight", DashAction.DayNight, m.buttonBlue, new Vector3(0.75f, dashY, 1.27f), "JOUR/NUIT", "Basculer entre le jour et la nuit");
            // Decorative knobs / handset
            for (int i = 0; i < 4; i++) Cyl("Knob", dash, 0.018f, 0.016f, 0.025f, m.chrome, new Vector3(0.9f + i * 0.09f, dashY, 1.27f), default, 12);
            Box("Handset", dash, new Vector3(0.07f, 0.04f, 0.17f), m.black, new Vector3(1.22f, dashY + 0.02f, 1.08f), new Vector3(0, 15, 0), 0.6f);
            Box("Grabbar", dash, new Vector3(0.9f, 0.02f, 0.02f), m.chrome, new Vector3(0.75f, dashY + 0.05f, 0.97f), default, 0.6f);

            // ---------------------------------------------------------- seats
            Cyl("SeatPost", c, 0.06f, 0.07f, 0.66f, m.chrome, new Vector3(-0.55f, FloorY, 0.42f), default, 16);
            Box("SeatBolster", c, new Vector3(0.5f, 0.12f, 0.4f), m.leather, new Vector3(-0.55f, FloorY + 0.7f, 0.44f), new Vector3(-6, 0, 0), 0.35f);
            Box("SeatBack", c, new Vector3(0.48f, 0.55f, 0.1f), m.leather, new Vector3(-0.55f, FloorY + 1.02f, 0.2f), new Vector3(-10, 0, 0), 0.35f);
            Box("SeatPiping", c, new Vector3(0.5f, 0.02f, 0.41f), m.leatherDark, new Vector3(-0.55f, FloorY + 0.64f, 0.44f), new Vector3(-6, 0, 0), 0.3f);

            // ---------------------------------------------------------- crew
            var styleDriver = new HumanoidFactory.Style
            {
                skin = m.skin2, top = m.grey, bottom = m.denim, shoes = m.shoes, hair = m.hairBrown, accent = m.orange, accentGold = m.gold,
                white = m.white, dark = m.black, eyes = m.eyes, lifeVest = true, headset = true, ponytail = true, height = 0.97f,
            };
            rig.driver = BuildRocketbox("Pilot_Female_01", "f168", "Agent1_Pilote", c, driverRoot, 0f, 1.68f, true);
            if (rig.driver == null)
            {
                rig.driver = HumanoidFactory.Build("Agent1_Pilote", c, styleDriver, true);
                rig.driver.transform.localPosition = driverRoot;
            }
            var styleSup = new HumanoidFactory.Style
            {
                skin = m.skin, top = m.navy, bottom = m.navy, shoes = m.black, hair = m.hair, accent = m.navy, accentGold = m.gold,
                white = m.white, dark = m.black, eyes = m.eyes, captainCap = true, beard = true, epaulettes = true, height = 1.02f,
            };
            rig.supervisor = BuildRocketbox("Pilot_Male_02", "m151", "Agent2_Capitaine", c, new Vector3(0.98f, FloorY, 0.12f), -22f, 1.8f, false);
            if (rig.supervisor == null)
            {
                rig.supervisor = HumanoidFactory.Build("Agent2_Capitaine", c, styleSup, false);
                rig.supervisor.transform.localPosition = new Vector3(0.98f, FloorY, 0.12f);
                rig.supervisor.transform.localRotation = Quaternion.Euler(0f, -22f, 0f);
            }

            rig.supervisorVoice = VoiceSource(rig.supervisor.head);
            rig.driverVoice = VoiceSource(rig.driver.head);

            // ---------------------------------------------------------- roof equipment
            var roof = Obj("RoofEquipment", t).transform;
            float ry = RoofY + 0.12f;
            BuildResearchFitOut(rig, t, m, zBack, zFront);
            var radarAnt = Box("RadarAntenna", roof, new Vector3(1.1f, 0.08f, 0.14f), m.black, new Vector3(0, ry + 1.32f, zBack + 0.4f), default, 0.4f);
            Cyl("Searchlight", roof, 0.11f, 0.11f, 0.18f, m.black, new Vector3(0, ry + 0.1f, 1.1f), new Vector3(90, 0, 0), 16, true);
            var beamGo = Obj("SearchlightBeam", roof, new Vector3(0, ry + 0.1f, 1.22f), new Vector3(6f, 0f, 0f));
            rig.searchlight = beamGo.AddComponent<Light>();
            rig.searchlight.type = LightType.Spot;
            rig.searchlight.range = 160f;
            rig.searchlight.spotAngle = 28f;
            rig.searchlight.innerSpotAngle = 12f;
            rig.searchlight.intensity = 12f;
            rig.searchlight.color = new Color(1f, 0.95f, 0.85f);
            rig.searchlight.shadows = LightShadows.None;
            rig.searchlight.enabled = false;
            Cyl("HornL", roof, 0.04f, 0.09f, 0.32f, m.chrome, new Vector3(0.45f, ry + 0.08f, 1.2f), new Vector3(90, 0, 0), 12, true);
            Cyl("HornR", roof, 0.04f, 0.09f, 0.32f, m.chrome, new Vector3(0.6f, ry + 0.08f, 1.2f), new Vector3(90, 0, 0), 12, true);

            var navR = Box("NavLight_Port", roof, new Vector3(0.08f, 0.08f, 0.12f), m.lampRed, new Vector3(-1.55f, RoofY - 0.15f, 1.35f), default, 0.5f);
            var navG = Box("NavLight_Stbd", roof, new Vector3(0.08f, 0.08f, 0.12f), m.lampGreen, new Vector3(1.55f, RoofY - 0.15f, 1.35f), default, 0.5f);
            var navW = Box("NavLight_Mast", roof, new Vector3(0.1f, 0.1f, 0.1f), m.lampWhite, new Vector3(0, ry + 2.25f, zBack + 0.33f), default, 0.6f);
            var navS = Box("NavLight_Stern", t, new Vector3(0.12f, 0.08f, 0.06f), m.lampWhite, new Vector3(0, DeckY(HullAft + 0.3f) + 0.15f, HullAft - 0.03f), default, 0.5f);
            var lights = new List<Light>();
            // Only the stern light gets a real light source (outside, behind the cabin), the others are emissive only
            var sternLight = navS.AddComponent<Light>();
            sternLight.type = LightType.Point;
            sternLight.range = 4f;
            sternLight.intensity = 1f;
            sternLight.shadows = LightShadows.None;
            sternLight.enabled = false;
            lights.Add(sternLight);

            // ---------------------------------------------------------- inboard shafts, propellers, rudders
            var outboards = new List<Transform>();
            var props = new List<Transform>();
            for (int side = -1; side <= 1; side += 2)
            {
                Tube("Shaft", t, new Vector3(side * 0.6f, -0.55f, HullAft + 2.2f), new Vector3(side * 0.6f, -0.78f, HullAft + 0.55f), 0.035f, m.steel, 10);
                var prop = Obj(side < 0 ? "Propeller_L" : "Propeller_R", t, new Vector3(side * 0.6f, -0.8f, HullAft + 0.5f));
                Cyl("Hub", prop.transform, 0.06f, 0.06f, 0.14f, m.gold, Vector3.zero, new Vector3(90f, 0f, 0f), 12, true);
                for (int b = 0; b < 4; b++)
                    Box("Blade", prop.transform, new Vector3(0.12f, 0.26f, 0.02f), m.gold, Quaternion.Euler(0, 0, b * 90f) * new Vector3(0, 0.15f, 0), new Vector3(20f, 0, b * 90f), 0.4f);
                var rudder = Obj(side < 0 ? "Rudder_L" : "Rudder_R", t, new Vector3(side * 0.6f, -0.4f, HullAft + 0.15f));
                Box("Blade", rudder.transform, new Vector3(0.05f, 0.6f, 0.42f), m.navy, new Vector3(0f, -0.35f, -0.12f), default, 0.3f);
                Cyl("Stock", rudder.transform, 0.03f, 0.03f, 0.4f, m.steel, Vector3.zero, default, 8);
                outboards.Add(rudder.transform);
                props.Add(prop.transform);
            }

            // ---------------------------------------------------------- physics
            var rb = boat.AddComponent<Rigidbody>();
            rb.mass = 11000f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            AddBoxCollider(cab, new Vector3(2.98f, 2.1f, 3.7f), new Vector3(0, 2.4f, zMid));
            var buoy = boat.AddComponent<Buoyancy>();
            buoy.gridSize = new Vector2(3.0f, 12.0f);
            buoy.gridCount = new Vector2Int(3, 8);
            buoy.gridY = -0.5f;
            buoy.gridCenter = new Vector3(0, 0, HullOffset - 0.3f);
            buoy.restDepth = 0.5f;
            buoy.airDrag = 0f;
            buoy.waterDrag = 0.02f; // hull resistance is modelled by BoatController
            buoy.waterAngularDrag = 0.6f;
            buoy.BuildGrid();
            var ctrl = boat.AddComponent<BoatController>();
            ctrl.groundMask = 1;
            ctrl.maxThrust = 30000f;
            ctrl.forwardDragQuad = 122f;
            ctrl.forwardDragLinear = 540f;
            ctrl.lateralDragQuad = 2900f;
            ctrl.lateralDragLinear = 7200f;
            ctrl.rudderYawCoef = 7200f;
            ctrl.lateralCenterOffset = HullOffset - 1.2f;
            ctrl.centerOfMass = new Vector3(0f, -0.25f, HullOffset - 0.3f);
            ctrl.inertia = new Vector3(183000f, 196000f, 20000f);
            ctrl.propellerLocal = new Vector3(0f, -0.8f, HullAft + 0.5f);
            ctrl.planingPitch = 6f;
            ctrl.planingLift = 0.06f;
            rig.controller = ctrl;
            var dmg = boat.AddComponent<BoatDamage>();
            rig.damage = dmg;
            var input = boat.AddComponent<HelmInput>();
            input.boat = ctrl;

            // ---------------------------------------------------------- effects & audio
            var fx = boat.AddComponent<BoatEffects>();
            fx.boat = ctrl;
            var bowL = Particles("BowSpray", t, new Vector3(0f, 0.25f, HullBow - 1.2f), new Vector3(-45f, 0f, 0f), m.particleSoft, 0.6f, 1.1f, 2.5f, 5.5f, 0.2f, 0.6f, 1f, 500, new Color(1f, 1f, 1f, 0.4f), false, ParticleSystemShapeType.Cone, Vector3.one, 2.5f, 55f);
            fx.bowSpray = bowL;
            fx.sideFoams = new[]
            {
                Particles("SideFoam_L", t, new Vector3(-2.05f, 0f, 0.8f), Vector3.zero, m.particleFoam, 2.5f, 4f, 0.4f, 1.4f, 0.8f, 1.7f, 0f, 700, new Color(1f, 1f, 1f, 0.45f), true, ParticleSystemShapeType.Box, new Vector3(0.2f, 0.05f, 4.5f), 2.6f),
                Particles("SideFoam_R", t, new Vector3(2.05f, 0f, 0.8f), Vector3.zero, m.particleFoam, 2.5f, 4f, 0.4f, 1.4f, 0.8f, 1.7f, 0f, 700, new Color(1f, 1f, 1f, 0.45f), true, ParticleSystemShapeType.Box, new Vector3(0.2f, 0.05f, 4.5f), 2.6f),
            };
            fx.sternWake = Particles("SternWake", t, new Vector3(0f, 0f, HullAft - 1.6f), Vector3.zero, m.particleFoam, 6f, 10f, 0.1f, 0.4f, 1.6f, 2.8f, 0f, 1800, new Color(1f, 1f, 1f, 0.38f), true, ParticleSystemShapeType.Box, new Vector3(3.0f, 0.05f, 0.6f), 3.2f);
            fx.propWash = Particles("PropWash", t, new Vector3(0f, -0.2f, HullAft - 1.5f), Vector3.zero, m.particleFoam, 1.2f, 2f, 0.5f, 2f, 0.5f, 1.1f, 0f, 400, new Color(1f, 1f, 1f, 0.55f), true, ParticleSystemShapeType.Box, new Vector3(1.4f, 0.05f, 0.3f), 2.2f);
            var impact = Particles("ImpactSpray", null, Vector3.zero, Vector3.zero, m.particleSoft, 0.6f, 1.2f, 3f, 8f, 0.3f, 1.1f, 1.2f, 300, new Color(1f, 1f, 1f, 0.8f), false, ParticleSystemShapeType.Sphere, Vector3.one, 2f);
            impact.transform.SetParent(t, false);
            dmg.impactSpray = impact;

            var audio = boat.AddComponent<BoatAudio>();
            audio.boat = ctrl;
            audio.engineRoom = Obj("EngineRoom", t, new Vector3(0, 0.6f, HullAft + 3f)).transform;
            audio.bow = Obj("BowAudio", t, new Vector3(0, 0.4f, HullBow - 1.2f)).transform;
            audio.hornPoint = Obj("HornPoint", t, new Vector3(0.5f, ry + 0.1f, 1.2f)).transform;
            audio.cabin = Obj("CabinAudio", c, new Vector3(0, FloorY + 1.2f, 1.1f)).transform;

            var vis = boat.AddComponent<BoatVisuals>();
            vis.boat = ctrl;
            vis.outboards = outboards.ToArray();
            vis.propellers = props.ToArray();
            vis.radarAntenna = radarAnt.transform;
            vis.navLightRenderers = new[] { navR.GetComponent<Renderer>(), navG.GetComponent<Renderer>(), navW.GetComponent<Renderer>(), navS.GetComponent<Renderer>() };
            vis.navLightColors = new[] { new Color(1f, 0.1f, 0.08f), new Color(0.1f, 1f, 0.2f), new Color(1f, 0.95f, 0.85f), new Color(1f, 0.95f, 0.85f) };
            vis.navLights = lights.ToArray();
            vis.cabinLight = cabinLight;
            rig.cabinLight = cabinLight;

            // ---------------------------------------------------------- anchors & agents
            rig.cabinAnchor = Obj("CameraAnchor_Cabin", t, new Vector3(0.1f, FloorY + 1.69f, -1.45f), new Vector3(9f, 0f, 0f)).transform;
            rig.helmAnchor = Obj("CameraAnchor_Helm", t, new Vector3(-0.55f, FloorY + 1.5f, 0.72f), new Vector3(6f, 0f, 0f)).transform;
            var lookAhead = Obj("LookAhead", t, new Vector3(-0.3f, 2.6f, 60f)).transform;

            var drv = rig.driver.gameObject.AddComponent<DriverAgent>();
            drv.rig = rig.driver;
            drv.boat = ctrl;
            drv.wheel = wheel;
            drv.lever = lever;
            drv.engineButton = engineBtn.transform;
            drv.hornButton = hornBtn.transform;
            drv.lightsButton = lightsBtn.transform;
            drv.autopilotButton = autoBtn.transform;
            drv.emergencyButton = emergencyBtn.transform;
            drv.telegraphPanel = telegraph;
            drv.supervisorHead = rig.supervisor.head;
            drv.lookAhead = lookAhead;
            drv.dashboardGlances = new Transform[] { rig.engineScreen, rig.chartScreen, compass.transform };
            drv.obstacleMask = 1;
            rig.driverAgent = drv;

            var sup = rig.supervisor.gameObject.AddComponent<SupervisorAgent>();
            sup.rig = rig.supervisor;
            sup.boat = ctrl;
            sup.damage = dmg;
            sup.driverHead = rig.driver.head;
            sup.grabRail = railTarget.transform;
            sup.lookAhead = lookAhead;
            sup.obstacleMask = 1;
            rig.supervisorAgent = sup;

            // ---------------------------------------------------------- instruments
            var engineDisp = rig.engineScreen.gameObject.AddComponent<EngineDisplay>();
            engineDisp.boat = ctrl;
            engineDisp.damage = dmg;
            var chart = rig.chartScreen.gameObject.AddComponent<ChartDisplay>();
            chart.boat = ctrl;
            var radar = rig.radarScreen.gameObject.AddComponent<RadarDisplay>();
            radar.boat = ctrl;
            radar.chart = chart;

            // Layers: whole boat on "Boat", controls on "Interactable"
            SetLayerRecursive(boat, LayerBoat);
            foreach (var i in boat.GetComponentsInChildren<Interactable>(true)) SetLayerRecursive(i.gameObject, LayerInteractable);
            foreach (var cv in boat.GetComponentsInChildren<Canvas>(true)) SetLayerRecursive(cv.gameObject, 5);
            DisableSmallPartShadows(boat);
            return rig;
        }

        /// <summary>Small or thin fittings (buttons, rails, fenders...) stop casting shadows; hull, cabin structure, A-frame and crew keep theirs.</summary>
        static void DisableSmallPartShadows(GameObject boat)
        {
            const float maxLength = 0.78f;    // compact parts: longest side, in metres
            const float maxThickness = 0.065f; // long thin parts (rails, cables, rods): second longest side
            foreach (var r in boat.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.shadowCastingMode != ShadowCastingMode.On || r.GetComponentInParent<HumanoidRig>(true) != null) continue;
                var filter = r.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                var size = Vector3.Scale(filter.sharedMesh.bounds.size, r.transform.lossyScale);
                float x = Mathf.Abs(size.x), y = Mathf.Abs(size.y), z = Mathf.Abs(size.z);
                float longest = Mathf.Max(x, y, z);
                float second = x + y + z - longest - Mathf.Min(x, y, z);
                if (longest <= maxLength || second <= maxThickness) r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static AudioSource VoiceSource(Transform head)
        {
            var src = head.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0.75f;
            src.minDistance = 2f;
            src.maxDistance = 30f;
            src.priority = 10;
            src.volume = 1f;
            return src;
        }
    }
}
