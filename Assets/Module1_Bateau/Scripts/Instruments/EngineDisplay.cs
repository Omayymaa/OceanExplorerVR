using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OceanExplorer
{
    /// <summary>Left multifunction display: speed and rpm gauges, depth / heading, fuel / temperature / hull bars, status chips.</summary>
    public class EngineDisplay : MonoBehaviour
    {
        public BoatController boat;
        public BoatDamage damage;

        class Gauge
        {
            public Image fill;
            public RectTransform needle;
            public TextMeshProUGUI value;
            public float max;
            public float shown;
        }

        class Bar
        {
            public Image fill;
            public TextMeshProUGUI value;
        }

        Gauge speed, rpm;
        Bar fuel, temp, hull;
        TextMeshProUGUI clock, gear, depthValue, headingValue;
        Image chipEngine, chipLights, chipAuto, chipAi;

        // Last displayed values (rounded as shown): texts are rebuilt only when they change
        int shownSpeed = int.MinValue, shownRpm = int.MinValue, shownFuel = int.MinValue, shownTemp = int.MinValue;
        int shownHull = int.MinValue, shownDepth = int.MinValue, shownHeading = int.MinValue, shownMinute = int.MinValue;
        float clockTimer;

        void Start() => Build();

        void Build()
        {
            var rt = (RectTransform)transform;
            float w = rt.rect.width, h = rt.rect.height;
            UIKit.Image(rt, "Background", UIKit.VerticalGradient(new Color(0.05f, 0.1f, 0.15f), new Color(0.01f, 0.025f, 0.045f)), Color.white).rectTransform.Stretch();

            // Header: title, gear state, clock
            float headerH = h * 0.1f;
            var header = UIKit.Image(rt, "Header", null, new Color(1f, 1f, 1f, 0.05f));
            header.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, headerH));
            UIKit.Text(header.transform, "Title", "MOTEUR", h * 0.045f, UIKit.Accent, TextAlignmentOptions.Left, FontStyles.Bold).rectTransform.Stretch(w * 0.03f);
            gear = UIKit.Text(header.transform, "Gear", "", h * 0.05f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            gear.rectTransform.Stretch(w * 0.2f, w * 0.2f);
            clock = UIKit.Text(header.transform, "Clock", "", h * 0.045f, UIKit.TextDim, TextAlignmentOptions.Right);
            clock.rectTransform.Stretch(0, w * 0.03f);

            // Gauges
            float gs = h * 0.52f;
            float gy = -(headerH + h * 0.03f + gs * 0.5f);
            speed = MakeGauge(rt, "VITESSE", "nœuds", 30f, 7, new Vector2(w * 0.24f, gy), gs, UIKit.Accent);
            rpm = MakeGauge(rt, "RÉGIME", "x1000 tr/min", 5000f, 6, new Vector2(w * 0.76f, gy), gs, UIKit.AccentWarm);

            // Centre column: depth sounder and heading
            float colW = w * 0.2f;
            Readout(rt, "PROFONDEUR", new Vector2(0, gy + gs * 0.2f), colW, h, out depthValue);
            Readout(rt, "CAP", new Vector2(0, gy - gs * 0.2f), colW, h, out headingValue);

            // Bars
            float barY = h * 0.17f;
            fuel = MakeBar(rt, "CARBURANT", new Vector2(w * 0.04f, barY), w * 0.28f, h, new Color(0.35f, 0.9f, 0.55f));
            temp = MakeBar(rt, "TEMP. MOTEUR", new Vector2(w * 0.36f, barY), w * 0.28f, h, UIKit.AccentWarm);
            hull = MakeBar(rt, "COQUE", new Vector2(w * 0.68f, barY), w * 0.28f, h, UIKit.Accent);

            // Status chips
            float chipW = w * 0.21f;
            chipEngine = MakeChip(rt, "MOTEUR", 0, chipW, h);
            chipLights = MakeChip(rt, "FEUX NAV", 1, chipW, h);
            chipAuto = MakeChip(rt, "PILOTE AUTO", 2, chipW, h);
            chipAi = MakeChip(rt, "PILOTE IA", 3, chipW, h);
        }

        void Readout(RectTransform parent, string label, Vector2 pos, float width, float h, out TextMeshProUGUI value)
        {
            var root = UIKit.Rect(label, parent);
            root.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), pos, new Vector2(width, h * 0.17f));
            var l = UIKit.Text(root, "Label", label, h * 0.032f, UIKit.TextDim, TextAlignmentOptions.Top, FontStyles.Bold);
            l.rectTransform.Stretch();
            value = UIKit.Text(root, "Value", "", h * 0.075f, Color.white, TextAlignmentOptions.Bottom, FontStyles.Bold);
            value.rectTransform.Stretch();
        }

        Gauge MakeGauge(RectTransform parent, string label, string unit, float max, int majors, Vector2 pos, float size, Color color)
        {
            var g = new Gauge { max = max };
            var root = UIKit.Rect(label, parent);
            root.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            var track = UIKit.Image(root, "Track", UIKit.ArcBand(), new Color(1f, 1f, 1f, 0.07f));
            track.rectTransform.Stretch();
            SetupArc(track, 0.75f);
            g.fill = UIKit.Image(root, "Fill", UIKit.ArcBand(), color);
            g.fill.rectTransform.Stretch();
            SetupArc(g.fill, 0f);
            var ticks = UIKit.Image(root, "Ticks", UIKit.GaugeTicks(majors, 5), new Color(0.85f, 0.92f, 1f, 0.8f));
            ticks.rectTransform.Stretch();
            for (int i = 0; i < majors; i++)
            {
                float v = i / (float)(majors - 1);
                float ang = (-135f + 270f * v) * Mathf.Deg2Rad;
                float r = size * 0.235f;
                float num = max * v;
                string s = max >= 1000f ? (num / 1000f).ToString("0") : num.ToString("0");
                var t = UIKit.Text(root, "N" + i, s, size * 0.06f, UIKit.TextDim, TextAlignmentOptions.Center);
                t.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(Mathf.Sin(ang) * r, Mathf.Cos(ang) * r), new Vector2(size * 0.12f, size * 0.07f));
            }
            var needle = UIKit.Image(root, "Needle", UIKit.Rounded(4), Color.white);
            needle.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.05f), Vector2.zero, new Vector2(size * 0.016f, size * 0.4f));
            g.needle = needle.rectTransform;
            var hub = UIKit.Image(root, "Hub", UIKit.Circle(), new Color(0.15f, 0.2f, 0.25f));
            hub.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.07f, size * 0.07f));
            g.value = UIKit.Text(root, "Value", "0", size * 0.13f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            g.value.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -size * 0.17f), new Vector2(size * 0.5f, size * 0.15f));
            var u = UIKit.Text(root, "Unit", unit, size * 0.05f, UIKit.TextDim, TextAlignmentOptions.Center);
            u.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -size * 0.28f), new Vector2(size * 0.5f, size * 0.07f));
            var l = UIKit.Text(root, "Label", label, size * 0.06f, color, TextAlignmentOptions.Center, FontStyles.Bold);
            l.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -size * 0.42f), new Vector2(size * 0.5f, size * 0.08f));
            return g;
        }

        static void SetupArc(Image img, float amount)
        {
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Bottom;
            img.fillClockwise = true;
            img.fillAmount = amount;
            img.rectTransform.localEulerAngles = new Vector3(0f, 0f, -45f);
        }

        Bar MakeBar(RectTransform parent, string label, Vector2 pos, float width, float h, Color color)
        {
            var b = new Bar();
            var root = UIKit.Rect(label, parent);
            root.Place(Vector2.zero, Vector2.zero, Vector2.zero, pos, new Vector2(width, h * 0.1f));
            var l = UIKit.Text(root, "Label", label, h * 0.034f, UIKit.TextDim, TextAlignmentOptions.Left, FontStyles.Bold);
            l.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), Vector2.zero, new Vector2(0, h * 0.05f));
            b.value = UIKit.Text(root, "Value", "", h * 0.034f, Color.white, TextAlignmentOptions.Right, FontStyles.Bold);
            b.value.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), Vector2.zero, new Vector2(0, h * 0.05f));
            var bg = UIKit.Image(root, "Track", UIKit.Rounded(6), new Color(1f, 1f, 1f, 0.08f));
            bg.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), Vector2.zero, new Vector2(0, h * 0.03f));
            b.fill = UIKit.Image(bg.transform, "Fill", UIKit.Rounded(6), color);
            b.fill.rectTransform.Stretch();
            b.fill.type = Image.Type.Filled;
            b.fill.fillMethod = Image.FillMethod.Horizontal;
            return b;
        }

        Image MakeChip(RectTransform parent, string label, int index, float width, float h)
        {
            var img = UIKit.Image(parent, label, UIKit.Rounded(10), new Color(1f, 1f, 1f, 0.06f));
            float gap = (((RectTransform)transform).rect.width - width * 4f) / 5f;
            img.rectTransform.Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(gap + index * (width + gap), h * 0.035f), new Vector2(width, h * 0.085f));
            var t = UIKit.Text(img.transform, "Text", label, h * 0.034f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            t.rectTransform.Stretch();
            return img;
        }

        static void SetChip(Image chip, bool on, Color color)
        {
            if (chip == null) return;
            chip.color = on ? new Color(color.r, color.g, color.b, 0.75f) : new Color(1f, 1f, 1f, 0.06f);
        }

        void UpdateGauge(Gauge g, float v)
        {
            g.shown = Mathf.Lerp(g.shown, Mathf.Clamp(v, 0f, g.max), Time.deltaTime * 8f);
            float n = g.shown / g.max;
            g.fill.fillAmount = n * 0.75f;
            g.needle.localEulerAngles = new Vector3(0f, 0f, -(-135f + 270f * n));
        }

        void Update()
        {
            if (boat == null || speed == null) return;
            UpdateGauge(speed, boat.SpeedKnots);
            int k = Mathf.RoundToInt(boat.SpeedKnots * 10f);
            if (k != shownSpeed) { shownSpeed = k; speed.value.text = (k / 10f).ToString("0.0"); }
            UpdateGauge(rpm, boat.Rpm);
            k = Mathf.RoundToInt(boat.Rpm);
            if (k != shownRpm) { shownRpm = k; rpm.value.text = k.ToString(); }

            fuel.fill.fillAmount = boat.Fuel01;
            k = Mathf.RoundToInt(boat.Fuel01 * 100f);
            if (k != shownFuel) { shownFuel = k; fuel.value.text = k + " %"; }
            temp.fill.fillAmount = Mathf.InverseLerp(10f, 110f, boat.EngineTemp);
            k = Mathf.RoundToInt(boat.EngineTemp);
            if (k != shownTemp) { shownTemp = k; temp.value.text = k + " °C"; }
            float hp = damage != null ? damage.Hull : 100f;
            hull.fill.fillAmount = hp / 100f;
            hull.fill.color = hp > 60f ? UIKit.Accent : (hp > 30f ? UIKit.AccentWarm : UIKit.Danger);
            k = Mathf.RoundToInt(hp);
            if (k != shownHull) { shownHull = k; hull.value.text = k + " %"; }

            var tg = boat.TelegraphSetting;
            gear.text = BoatController.TelegraphNames[(int)tg];
            gear.color = tg == Telegraph.Stop ? UIKit.Danger : (tg == Telegraph.Astern ? UIKit.AccentWarm : UIKit.Ok);
            k = boat.DepthUnderBoat >= 99f ? -1 : Mathf.RoundToInt(boat.DepthUnderBoat * 10f);
            if (k != shownDepth) { shownDepth = k; depthValue.text = k < 0 ? "> 99 m" : (k / 10f).ToString("0.0") + " m"; }
            depthValue.color = boat.DepthUnderBoat < 3.5f ? (Mathf.Repeat(Time.time, 0.6f) < 0.3f ? UIKit.Danger : Color.white) : Color.white;
            k = Mathf.RoundToInt(boat.HeadingDeg);
            if (k != shownHeading) { shownHeading = k; headingValue.text = k.ToString("000") + "° " + UIKit.Compass(k); }
            // The clock only needs checking once per second
            clockTimer -= Time.unscaledDeltaTime;
            if (clockTimer <= 0f)
            {
                clockTimer = 1f;
                var now = System.DateTime.Now;
                k = now.Hour * 60 + now.Minute;
                if (k != shownMinute) { shownMinute = k; clock.text = now.ToString("HH:mm"); }
            }

            SetChip(chipEngine, boat.EngineOn || (boat.EngineStarting && Mathf.Repeat(Time.time, 0.4f) < 0.2f), new Color(0.2f, 0.75f, 0.4f));
            SetChip(chipLights, boat.LightsOn, new Color(0.2f, 0.6f, 0.9f));
            SetChip(chipAuto, boat.Autopilot, new Color(0.9f, 0.6f, 0.15f));
            SetChip(chipAi, DriverAgent.Instance != null && DriverAgent.Instance.DemoMode, new Color(0.45f, 0.4f, 0.95f));
        }
    }
}
