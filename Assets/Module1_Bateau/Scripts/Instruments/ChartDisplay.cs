using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OceanExplorer
{
    /// <summary>
    /// Centre display: GPS chart plotter. The nautical chart (depth shading, isobaths, land relief)
    /// is generated from the terrain at start; route, waypoints, buoys, zones and the boat are overlaid.
    /// </summary>
    public class ChartDisplay : MonoBehaviour
    {
        public BoatController boat;
        public Terrain terrain;
        public float worldMin = -2000f;
        public float worldSize = 4000f;
        public int resolution = 768;
        public float[] zoomLevels = { 500f, 1100f, 2400f };
        public int zoom = 1;

        public Texture2D ChartTexture { get; private set; }
        public Texture2D LandMask { get; private set; }

        RectTransform mapArea;
        RawImage map;
        RectTransform boatIcon, targetRing;
        TextMeshProUGUI orderText, infoText, wptText, scaleText;
        readonly List<Image> lines = new List<Image>();
        readonly List<RectTransform> dots = new List<RectTransform>();
        readonly List<Image> dotImages = new List<Image>();
        readonly List<TextMeshProUGUI> dotLabels = new List<TextMeshProUGUI>();
        readonly List<Vector3> routePoints = new List<Vector3>();
        readonly Dictionary<RadarTarget, Image> targetIcons = new Dictionary<RadarTarget, Image>();
        readonly List<(NavigationZone zone, Image img, BoxCollider box)> zoneRects = new List<(NavigationZone, Image, BoxCollider)>();

        void Awake() => GenerateChart();

        void Start() => Build();

        public void GenerateChart()
        {
            if (ChartTexture != null) return;
            int n = resolution;
            ChartTexture = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "Chart" };
            LandMask = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "RadarLand" };
            var heights = new float[n, n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector3 wp = new Vector3(worldMin + (x + 0.5f) / n * worldSize, 0f, worldMin + (y + 0.5f) / n * worldSize);
                heights[x, y] = terrain != null ? terrain.SampleHeight(wp) + terrain.transform.position.y : -40f;
            }
            var px = new Color[n * n];
            var lm = new Color[n * n];
            float cell = worldSize / n;
            Color shallow = new Color(0.62f, 0.86f, 0.93f), mid = new Color(0.27f, 0.55f, 0.8f), deep = new Color(0.07f, 0.2f, 0.42f);
            Color sand = new Color(0.9f, 0.83f, 0.62f), green = new Color(0.56f, 0.66f, 0.42f), high = new Color(0.62f, 0.56f, 0.45f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float h = heights[x, y];
                Color c;
                if (h > 0.2f)
                {
                    c = h < 3f ? sand : Color.Lerp(green, high, Mathf.InverseLerp(10f, 60f, h));
                    // relief shading
                    float hx = heights[Mathf.Min(x + 1, n - 1), y] - heights[Mathf.Max(x - 1, 0), y];
                    float hy = heights[x, Mathf.Min(y + 1, n - 1)] - heights[x, Mathf.Max(y - 1, 0)];
                    float shade = Mathf.Clamp(1f - (hx - hy) / (cell * 2f) * 0.6f, 0.65f, 1.25f);
                    c *= shade;
                    if (Mathf.Repeat(h, 10f) < 0.6f && h > 5f) c *= 0.85f;
                    lm[y * n + x] = new Color(0.35f, 1f, 0.5f, 0.9f);
                }
                else
                {
                    float d = -h;
                    c = d < 10f ? Color.Lerp(shallow, mid, d / 10f) : Color.Lerp(mid, deep, Mathf.InverseLerp(10f, 40f, d));
                    // isobaths every 5 m in shallow water
                    float iso = d < 20f ? Mathf.Abs(Mathf.Repeat(d + 2.5f, 5f) - 2.5f) : 99f;
                    if (iso < 0.25f) c = Color.Lerp(c, Color.white, 0.35f);
                    if (d < 0.8f) c = Color.Lerp(c, new Color(0.3f, 0.3f, 0.25f), 0.6f); // coastline
                    lm[y * n + x] = d < 2f ? new Color(0.35f, 1f, 0.5f, 0.25f) : new Color(0f, 0f, 0f, 0f);
                }
                // 500 m grid
                float wx = worldMin + x * cell, wz = worldMin + y * cell;
                if (Mathf.Abs(Mathf.Repeat(wx, 500f)) < cell || Mathf.Abs(Mathf.Repeat(wz, 500f)) < cell) c = Color.Lerp(c, Color.white, 0.12f);
                c.a = 1f;
                px[y * n + x] = c;
            }
            ChartTexture.SetPixels(px);
            ChartTexture.Apply(true);
            LandMask.SetPixels(lm);
            LandMask.Apply(true);
        }

        void Build()
        {
            var rt = (RectTransform)transform;
            float w = rt.rect.width, h = rt.rect.height;
            UIKit.Image(rt, "Background", null, new Color(0.02f, 0.04f, 0.06f)).rectTransform.Stretch();

            mapArea = UIKit.Rect("MapArea", rt);
            mapArea.Stretch(0, 0, h * 0.12f, h * 0.13f);
            mapArea.gameObject.AddComponent<RectMask2D>();
            map = mapArea.gameObject.AddComponent<RawImage>();
            map.texture = ChartTexture;
            map.raycastTarget = false;

            foreach (var z in NavigationZone.All)
            {
                if (z.type == ZoneType.Dock) continue;
                var img = UIKit.Image(mapArea, "Zone_" + z.zoneId, UIKit.RoundedOutline(10, 3f), new Color(z.chartColor.r, z.chartColor.g, z.chartColor.b, 0.9f));
                var fillImg = UIKit.Image(img.transform, "Fill", UIKit.Rounded(10), new Color(z.chartColor.r, z.chartColor.g, z.chartColor.b, 0.15f));
                fillImg.rectTransform.Stretch();
                zoneRects.Add((z, img, z.GetComponent<BoxCollider>()));
            }

            targetRing = UIKit.Image(mapArea, "Target", UIKit.Ring(128, 8f), UIKit.AccentWarm).rectTransform;
            targetRing.sizeDelta = new Vector2(h * 0.07f, h * 0.07f);
            boatIcon = UIKit.Image(mapArea, "Boat", UIKit.BoatIcon(), Color.white).rectTransform;
            boatIcon.sizeDelta = new Vector2(h * 0.045f, h * 0.07f);
            var halo = UIKit.Image(boatIcon, "Halo", UIKit.Circle(64, 20f), new Color(1f, 0.3f, 0.2f, 0.5f));
            halo.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(h * 0.09f, h * 0.09f));
            halo.transform.SetAsFirstSibling();

            var top = UIKit.Image(rt, "TopBar", null, new Color(0.02f, 0.05f, 0.08f, 0.92f));
            top.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, h * 0.12f));
            UIKit.Text(top.transform, "Title", "GPS · CARTE", h * 0.045f, UIKit.Accent, TextAlignmentOptions.Left, FontStyles.Bold).rectTransform.Stretch(w * 0.025f);
            orderText = UIKit.Text(top.transform, "Order", "", h * 0.05f, UIKit.AccentWarm, TextAlignmentOptions.Right, FontStyles.Bold);
            orderText.rectTransform.Stretch(w * 0.25f, w * 0.025f);

            var bottom = UIKit.Image(rt, "BottomBar", null, new Color(0.02f, 0.05f, 0.08f, 0.92f));
            bottom.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, h * 0.13f));
            infoText = UIKit.Text(bottom.transform, "Info", "", h * 0.042f, Color.white, TextAlignmentOptions.Left, FontStyles.Bold);
            infoText.rectTransform.Stretch(w * 0.025f, w * 0.4f, 0, h * 0.06f);
            wptText = UIKit.Text(bottom.transform, "Wpt", "", h * 0.04f, UIKit.AccentWarm, TextAlignmentOptions.Left);
            wptText.rectTransform.Stretch(w * 0.025f, w * 0.02f, h * 0.065f, 0);
            scaleText = UIKit.Text(bottom.transform, "Scale", "", h * 0.038f, UIKit.TextDim, TextAlignmentOptions.Right);
            scaleText.rectTransform.Stretch(w * 0.6f, w * 0.025f, 0, h * 0.06f);
        }

        Vector2 ToMap(Vector3 world, Vector3 center, float view)
        {
            float size = mapArea.rect.width;
            return new Vector2((world.x - center.x) / view * size, (world.z - center.z) / view * mapArea.rect.width);
        }

        Image Line(int i)
        {
            while (lines.Count <= i)
            {
                var img = UIKit.Image(mapArea, "Route" + lines.Count, null, Color.white);
                img.rectTransform.pivot = new Vector2(0f, 0.5f);
                img.transform.SetSiblingIndex(Mathf.Max(0, boatIcon.GetSiblingIndex() - 1));
                lines.Add(img);
            }
            return lines[i];
        }

        RectTransform Dot(int i)
        {
            while (dots.Count <= i)
            {
                var img = UIKit.Image(mapArea, "Wpt" + dots.Count, UIKit.Circle(32, 2f), UIKit.AccentWarm);
                // Dot i always shows the number i + 1: written once when the dot is created
                var t = UIKit.Text(img.transform, "N", (dots.Count + 1).ToString(), 14f, Color.black, TextAlignmentOptions.Center, FontStyles.Bold);
                t.rectTransform.Stretch();
                dots.Add(img.rectTransform);
                dotImages.Add(img);
                dotLabels.Add(t);
            }
            return dots[i];
        }

        void SetLine(Image img, Vector2 a, Vector2 b, float thickness, Color c)
        {
            img.gameObject.SetActive(true);
            var d = b - a;
            img.rectTransform.anchoredPosition = a;
            img.rectTransform.sizeDelta = new Vector2(d.magnitude, thickness);
            img.rectTransform.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            img.color = c;
        }

        void Update()
        {
            if (boat == null || mapArea == null) return;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame) zoom = Mathf.Max(0, zoom - 1);
                if (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame) zoom = Mathf.Min(zoomLevels.Length - 1, zoom + 1);
            }

            float view = zoomLevels[Mathf.Clamp(zoom, 0, zoomLevels.Length - 1)];
            float aspect = mapArea.rect.height / Mathf.Max(1f, mapArea.rect.width);
            Vector3 c = boat.transform.position;
            map.uvRect = new Rect((c.x - worldMin - view * 0.5f) / worldSize, (c.z - worldMin - view * aspect * 0.5f) / worldSize, view / worldSize, view * aspect / worldSize);
            float h = mapArea.rect.height;

            boatIcon.anchoredPosition = Vector2.zero;
            boatIcon.localEulerAngles = new Vector3(0f, 0f, -boat.HeadingDeg);

            foreach (var (zone, img, box) in zoneRects)
            {
                if (box == null) continue;
                Vector3 center = zone.transform.TransformPoint(box.center);
                Vector3 size = Vector3.Scale(box.size, zone.transform.lossyScale);
                img.rectTransform.anchoredPosition = ToMap(center, c, view);
                float k = mapArea.rect.width / view;
                img.rectTransform.sizeDelta = new Vector2(size.x * k, size.z * k);
            }

            // Route of the remaining mission
            var mission = MissionManager.Instance;
            int li = 0, di = 0;
            if (mission != null && mission.Running)
            {
                mission.RouteFrom(mission.CurrentIndex, routePoints);
                Vector2 prev = Vector2.zero;
                for (int i = 0; i < routePoints.Count; i++)
                {
                    Vector2 p = ToMap(routePoints[i], c, view);
                    SetLine(Line(li++), prev, p, i == 0 ? 4f : 2.5f, i == 0 ? UIKit.AccentWarm : new Color(1f, 1f, 1f, 0.55f));
                    int d = di++;
                    var dot = Dot(d);
                    dot.gameObject.SetActive(true);
                    dot.anchoredPosition = p;
                    dot.sizeDelta = Vector2.one * (i == 0 ? h * 0.05f : h * 0.035f);
                    dotImages[d].color = i == 0 ? UIKit.AccentWarm : new Color(1f, 1f, 1f, 0.8f);
                    dotLabels[d].fontSize = dot.sizeDelta.y * 0.6f;
                    prev = p;
                }
            }
            for (int i = li; i < lines.Count; i++) lines[i].gameObject.SetActive(false);
            for (int i = di; i < dots.Count; i++) dots[i].gameObject.SetActive(false);

            var target = mission != null ? mission.TargetPosition : null;
            targetRing.gameObject.SetActive(target.HasValue);
            if (target.HasValue)
            {
                targetRing.anchoredPosition = ToMap(target.Value, c, view);
                float pulse = 1f + Mathf.Sin(Time.time * 4f) * 0.15f;
                targetRing.localScale = Vector3.one * pulse;
            }

            // Buoys / vessels
            foreach (var t in RadarTarget.All)
            {
                if (t == null || !t.showOnChart) continue;
                if (!targetIcons.TryGetValue(t, out var icon))
                {
                    icon = UIKit.Image(mapArea, "T_" + t.label, t.kind == RadarTargetKind.Vessel ? UIKit.Triangle() : UIKit.Circle(32, 2f), t.chartColor);
                    icon.transform.SetSiblingIndex(boatIcon.GetSiblingIndex());
                    targetIcons[t] = icon;
                }
                icon.rectTransform.anchoredPosition = ToMap(t.transform.position, c, view);
                float s = t.kind == RadarTargetKind.Vessel ? h * 0.04f : h * 0.022f;
                icon.rectTransform.sizeDelta = new Vector2(s, s);
                if (t.kind == RadarTargetKind.Vessel) icon.rectTransform.localEulerAngles = new Vector3(0f, 0f, -t.transform.eulerAngles.y);
            }

            infoText.text = $"SOG {boat.SpeedKnots:0.0} kn   COG {boat.CourseOverGround:000}°   HDG {boat.HeadingDeg:000}°";
            scaleText.text = $"Échelle {view / 1852f:0.00} NM  ( +/- )";
            var step = mission != null ? mission.Current : null;
            orderText.text = step != null ? "ORDRE › " + step.title.ToUpperInvariant() : "";
            if (target.HasValue)
            {
                Vector3 to = target.Value - c;
                to.y = 0f;
                float brg = Mathf.Repeat(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 360f);
                float eta = boat.SpeedKnots > 0.5f ? to.magnitude / (boat.SpeedKnots * 0.5144f) : -1f;
                string etaStr = eta > 0f ? $"   ETA {Mathf.FloorToInt(eta / 60f):0}:{Mathf.FloorToInt(eta % 60f):00}" : "";
                wptText.text = $"WPT › {mission.TargetName}   {to.magnitude / 1852f:0.00} NM   RLT {brg:000}°{etaStr}";
            }
            else wptText.text = "";
        }
    }
}
