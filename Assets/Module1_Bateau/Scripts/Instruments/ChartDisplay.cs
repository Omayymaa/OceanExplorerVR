using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OceanExplorer
{
    /// <summary>
    /// Centre display: GPS chart plotter. The nautical chart (depth shading, isobaths, land relief)
    /// is generated from the terrain at start. Kept simple on purpose: the boat in the centre, always pointing up,
    /// and one line to the current objective. The map turns with the boat, so right on the screen is right outside.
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
        [Tooltip("Largeur de mer visible sur l'ecran, en metres.")] public float largeurVue = 360f;

        public Texture2D ChartTexture { get; private set; }
        public Texture2D LandMask { get; private set; }

        RectTransform mapArea, carte;
        RawImage map;
        RectTransform boatIcon, targetRing;
        Image trait;
        TextMeshProUGUI orderText, infoText, guideText;
        float prochainTexte;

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
            // La carte est un carre plus grand que l'ecran : elle tourne sans laisser de coin vide
            carte = UIKit.Rect("Carte", mapArea);
            float cote = Mathf.Sqrt(w * w + h * h);
            carte.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(cote, cote));
            map = carte.gameObject.AddComponent<RawImage>();
            map.texture = ChartTexture;
            map.raycastTarget = false;

            trait = UIKit.Image(carte, "Trait", null, UIKit.AccentWarm);
            trait.rectTransform.pivot = new Vector2(0f, 0.5f);
            targetRing = UIKit.Image(carte, "Target", UIKit.Ring(128, 8f), UIKit.AccentWarm).rectTransform;
            targetRing.sizeDelta = new Vector2(h * 0.11f, h * 0.11f);
            boatIcon = UIKit.Image(mapArea, "Boat", UIKit.BoatIcon(), Color.white).rectTransform;
            boatIcon.sizeDelta = new Vector2(h * 0.07f, h * 0.11f);
            var halo = UIKit.Image(boatIcon, "Halo", UIKit.Circle(64, 20f), new Color(1f, 0.3f, 0.2f, 0.5f));
            halo.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(h * 0.09f, h * 0.09f));
            halo.transform.SetAsFirstSibling();

            var top = UIKit.Image(rt, "TopBar", null, new Color(0.02f, 0.05f, 0.08f, 0.92f));
            top.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, h * 0.12f));
            UIKit.Text(top.transform, "Title", "GPS", h * 0.045f, UIKit.Accent, TextAlignmentOptions.Left, FontStyles.Bold).rectTransform.Stretch(w * 0.025f);
            orderText = UIKit.Text(top.transform, "Order", "", h * 0.05f, UIKit.AccentWarm, TextAlignmentOptions.Right, FontStyles.Bold);
            orderText.rectTransform.Stretch(w * 0.25f, w * 0.025f);

            var bottom = UIKit.Image(rt, "BottomBar", null, new Color(0.02f, 0.05f, 0.08f, 0.92f));
            bottom.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, h * 0.13f));
            guideText = UIKit.Text(bottom.transform, "Guide", "", h * 0.075f, UIKit.AccentWarm, TextAlignmentOptions.Left, FontStyles.Bold);
            guideText.rectTransform.Stretch(w * 0.025f, w * 0.35f);
            infoText = UIKit.Text(bottom.transform, "Info", "", h * 0.06f, Color.white, TextAlignmentOptions.Right, FontStyles.Bold);
            infoText.rectTransform.Stretch(w * 0.6f, w * 0.025f);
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
            float echelle = mapArea.rect.width / largeurVue;        // points d'ecran par metre
            Vector3 c = boat.transform.position;
            float vue = carte.rect.width / echelle;
            map.uvRect = new Rect((c.x - worldMin - vue * 0.5f) / worldSize, (c.z - worldMin - vue * 0.5f) / worldSize, vue / worldSize, vue / worldSize);
            carte.localEulerAngles = new Vector3(0f, 0f, boat.HeadingDeg);      // l'avant du bateau est toujours en haut
            boatIcon.anchoredPosition = Vector2.zero;

            var mission = MissionManager.Instance;
            var target = mission != null ? mission.TargetPosition : null;
            targetRing.gameObject.SetActive(target.HasValue);
            trait.gameObject.SetActive(target.HasValue);
            if (target.HasValue)
            {
                Vector2 p = new Vector2(target.Value.x - c.x, target.Value.z - c.z) * echelle;
                targetRing.anchoredPosition = p;
                targetRing.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 4f) * 0.15f);
                SetLine(trait, Vector2.zero, p, mapArea.rect.height * 0.012f, UIKit.AccentWarm);
            }

            if (Time.time < prochainTexte) return;
            prochainTexte = Time.time + 0.5f;
            var step = mission != null ? mission.Current : null;
            orderText.text = step != null ? step.title : "";
            guideText.text = GuideObjectif.Texte();
            infoText.text = $"{boat.SpeedKnots:0} nœuds";
        }
    }
}
