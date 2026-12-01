using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OceanExplorer
{
    /// <summary>Right display: head-up radar with rotating sweep, land echoes, range rings and fading target blips.</summary>
    public class RadarDisplay : MonoBehaviour
    {
        public BoatController boat;
        public ChartDisplay chart;
        public float[] ranges = { 926f, 1852f, 3704f };
        public int rangeIndex = 1;
        public float sweepPeriod = 2.4f;
        public Color phosphor = new Color(0.35f, 1f, 0.55f);

        RectTransform scope, sweep, landRt;
        RawImage land;
        TextMeshProUGUI header, footer;
        readonly List<TextMeshProUGUI> ringLabels = new List<TextMeshProUGUI>();
        readonly Dictionary<RadarTarget, Image> blips = new Dictionary<RadarTarget, Image>();
        readonly Dictionary<RadarTarget, float> lastHit = new Dictionary<RadarTarget, float>();
        float sweepAngle;
        float prevSweep;

        // Last displayed values: texts are rebuilt only when they change
        int shownRange = -1, shownHeading = int.MinValue, shownSpeed = int.MinValue;
        int shownCount = -1, shownDist = int.MinValue, shownBearing = int.MinValue;
        RadarTarget shownClosest;
        bool footerShown;

        void Start() => Build();

        void Build()
        {
            var rt = (RectTransform)transform;
            float w = rt.rect.width, h = rt.rect.height;
            UIKit.Image(rt, "Background", UIKit.VerticalGradient(new Color(0.02f, 0.07f, 0.06f), new Color(0.0f, 0.02f, 0.02f)), Color.white).rectTransform.Stretch();

            float d = h * 0.86f;
            var maskImg = UIKit.Image(rt, "Scope", UIKit.Circle(512, 2f), new Color(0.01f, 0.06f, 0.04f));
            maskImg.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-w * 0.12f, -h * 0.02f), new Vector2(d, d));
            maskImg.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            scope = maskImg.rectTransform;

            land = UIKit.Rect("Land", scope).gameObject.AddComponent<RawImage>();
            landRt = land.rectTransform;
            landRt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d * 1.42f, d * 1.42f));
            land.color = new Color(phosphor.r, phosphor.g, phosphor.b, 0.75f);
            land.raycastTarget = false;

            for (int i = 1; i <= 3; i++)
            {
                var ring = UIKit.Image(scope, "Ring" + i, UIKit.Ring(512, 3f), new Color(phosphor.r, phosphor.g, phosphor.b, 0.3f));
                ring.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * d * i / 3f);
                var lbl = UIKit.Text(scope, "RingLabel" + i, "", h * 0.03f, new Color(phosphor.r, phosphor.g, phosphor.b, 0.7f), TextAlignmentOptions.Left);
                lbl.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(d * i / 6f * 0.72f, d * i / 6f * 0.7f), new Vector2(h * 0.2f, h * 0.05f));
                ringLabels.Add(lbl);
            }
            var headingLine = UIKit.Image(scope, "HeadingLine", null, new Color(phosphor.r, phosphor.g, phosphor.b, 0.6f));
            headingLine.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(2f, d * 0.5f));

            sweep = UIKit.Image(scope, "Sweep", UIKit.RadarSweep(), phosphor).rectTransform;
            sweep.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d, d));

            var own = UIKit.Image(scope, "Own", UIKit.BoatIcon(), Color.white);
            own.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(h * 0.03f, h * 0.05f));

            var bezel = UIKit.Image(rt, "Bezel", UIKit.Ring(512, 6f), new Color(0.6f, 0.75f, 0.7f, 0.5f));
            bezel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), scope.anchoredPosition, new Vector2(d + 8f, d + 8f));

            header = UIKit.Text(rt, "Header", "", h * 0.042f, phosphor, TextAlignmentOptions.TopRight, FontStyles.Bold);
            header.rectTransform.Stretch(w * 0.62f, w * 0.03f, h * 0.05f, h * 0.5f);
            footer = UIKit.Text(rt, "Footer", "", h * 0.036f, new Color(0.7f, 0.9f, 0.8f), TextAlignmentOptions.BottomRight);
            footer.rectTransform.Stretch(w * 0.62f, w * 0.03f, h * 0.45f, h * 0.05f);
        }

        void Update()
        {
            if (boat == null || scope == null) return;
            var kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame && GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
                rangeIndex = (rangeIndex + 1) % ranges.Length;
            float range = ranges[rangeIndex];
            float heading = boat.HeadingDeg;
            float radius = scope.rect.width * 0.5f;

            prevSweep = sweepAngle;
            sweepAngle = Mathf.Repeat(sweepAngle + 360f * Time.deltaTime / sweepPeriod, 360f);
            sweep.localEulerAngles = new Vector3(0f, 0f, -sweepAngle);

            // Land echoes: north-up chart texture rotated so the bow points up
            if (chart != null && chart.LandMask != null)
            {
                land.texture = chart.LandMask;
                Vector3 c = boat.transform.position;
                float span = range * 1.42f;
                land.uvRect = new Rect((c.x - chart.worldMin - span * 0.5f) / chart.worldSize, (c.z - chart.worldMin - span * 0.5f) / chart.worldSize, span / chart.worldSize, span / chart.worldSize);
                landRt.localEulerAngles = new Vector3(0f, 0f, heading);
            }

            if (rangeIndex != shownRange)
                for (int i = 0; i < ringLabels.Count; i++)
                    ringLabels[i].text = (range * (i + 1) / 3f / 1852f).ToString("0.0#");

            int count = 0;
            RadarTarget closest = null;
            float closestDist = float.MaxValue;
            float hr = heading * Mathf.Deg2Rad;
            foreach (var t in RadarTarget.All)
            {
                if (t == null) continue;
                Vector3 rel = t.transform.position - boat.transform.position;
                rel.y = 0f;
                float dist = rel.magnitude;
                bool inRange = dist < range;
                if (!blips.TryGetValue(t, out var blip))
                {
                    blip = UIKit.Image(scope, "Blip", UIKit.Circle(32, 10f), phosphor);
                    blips[t] = blip;
                }
                blip.gameObject.SetActive(inRange);
                if (!inRange) continue;
                count++;
                if (t.kind == RadarTargetKind.Vessel && dist < closestDist) { closestDist = dist; closest = t; }

                float x = rel.x * Mathf.Cos(hr) - rel.z * Mathf.Sin(hr);
                float z = rel.x * Mathf.Sin(hr) + rel.z * Mathf.Cos(hr);
                Vector2 p = new Vector2(x, z) / range * radius;
                blip.rectTransform.anchoredPosition = p;
                float s = t.kind == RadarTargetKind.Vessel ? radius * 0.07f : radius * 0.04f;
                blip.rectTransform.sizeDelta = new Vector2(s, s);

                float ang = Mathf.Repeat(Mathf.Atan2(x, z) * Mathf.Rad2Deg, 360f);
                bool swept = prevSweep <= sweepAngle ? ang > prevSweep && ang <= sweepAngle : ang > prevSweep || ang <= sweepAngle;
                if (swept) lastHit[t] = Time.time;
                lastHit.TryGetValue(t, out float hit);
                float age = Time.time - hit;
                float a = Mathf.Clamp01(1f - age / (sweepPeriod * 1.1f));
                var col = t.kind == RadarTargetKind.Vessel ? new Color(1f, 0.85f, 0.3f) : phosphor;
                col.a = 0.15f + a * 0.85f;
                blip.color = col;
            }

            int hdg = Mathf.RoundToInt(heading), spd = Mathf.RoundToInt(boat.SpeedKnots * 10f);
            if (rangeIndex != shownRange || hdg != shownHeading || spd != shownSpeed)
            {
                shownRange = rangeIndex; shownHeading = hdg; shownSpeed = spd;
                header.text = $"RADAR  ·  HEAD-UP\n<size=80%>PORTÉE {range / 1852f:0.0} NM  ( R )\nCAP {hdg:000}°  ·  {spd / 10f:0.0} kn</size>";
            }
            int distKey = closest != null ? Mathf.RoundToInt(closestDist / 1852f * 100f) : -1;
            int brgKey = closest != null ? Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(closest.transform.position.x - boat.transform.position.x, closest.transform.position.z - boat.transform.position.z) * Mathf.Rad2Deg, 360f)) : -1;
            if (!footerShown || count != shownCount || closest != shownClosest || distKey != shownDist || brgKey != shownBearing)
            {
                footerShown = true; shownCount = count; shownClosest = closest; shownDist = distKey; shownBearing = brgKey;
                string traffic = closest != null ? $"NAVIRE {closest.label}\n{distKey / 100f:0.00} NM  ·  RLT {brgKey:000}°" : "Aucun navire proche";
                footer.text = $"CIBLES : {count}\n{traffic}";
            }
        }
    }
}
