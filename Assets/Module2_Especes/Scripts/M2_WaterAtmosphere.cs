using UnityEngine;

namespace OceanExplorer.Module2
{
    // Ambiance de l'eau : la couleur et la densité de la brume changent avec la profondeur
    // (eau claire près de la surface, plus sombre et plus dense en bas), le fond de la caméra
    // prend la couleur de la brume (plus de "mur" ni de vide bleu uni), et des rayons de
    // lumière descendent de la surface. À placer sur l'objet "Diver".
    public class M2_WaterAtmosphere : MonoBehaviour
    {
        [Header("Profondeur (hauteurs dans le monde)")]
        [Tooltip("Hauteur de la surface de l'eau (Y).")]
        public float surfaceY = 25f;
        [Tooltip("Hauteur du fond (Y).")]
        public float floorY = 10f;

        [Header("Brume")]
        public Color surfaceColor = new Color(0.10f, 0.45f, 0.70f);   // Eau claire près de la surface
        public Color deepColor = new Color(0.03f, 0.24f, 0.42f);      // Eau sombre près du fond
        [Tooltip("Densité de la brume près de la surface (plus petit = on voit plus loin).")]
        public float surfaceDensity = 0.018f;
        [Tooltip("Densité de la brume près du fond.")]
        public float deepDensity = 0.03f;
        [Tooltip("Le fond de la caméra prend la couleur de la brume : l'horizon se fond dans l'eau.")]
        public bool matchBackground = true;
        [Tooltip("Distance maximale d'affichage (m) : cache le fond lointain flou.")]
        public float farClip = 120f;

        [Header("Rayons de lumière")]
        public bool lightShafts = true;
        public int shaftCount = 10;
        [Tooltip("Les rayons restent dans ce rayon autour du joueur (m).")]
        public float shaftRadius = 22f;
        [Tooltip("Aucun rayon plus près que cette distance (m) : évite un rayon collé à la caméra.")]
        public float shaftMinDistance = 8f;
        public float shaftHeight = 30f;     // Longueur d'un rayon (m)
        public float shaftWidth = 3f;       // Largeur d'un rayon (m)
        [Range(0f, 0.5f)] public float shaftAlpha = 0.12f;   // Intensité : reste léger

        Transform head;
        Camera cam;
        Transform[] shafts;
        Material[] shaftMats;
        float[] shaftPhase;
        Texture2D shaftTexture;
        Transform shaftRoot;             // Parent des rayons, hors du Diver

        void Start()
        {
            if (lightShafts) BuildShafts();
        }

        void LateUpdate()
        {
            if (cam == null && Camera.main != null)
            {
                cam = Camera.main;
                head = cam.transform;
            }
            if (head == null) return;

            // 0 = fond, 1 = surface
            float t = Mathf.InverseLerp(floorY, surfaceY, head.position.y);
            Color fog = Color.Lerp(deepColor, surfaceColor, t);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = Mathf.Lerp(deepDensity, surfaceDensity, t);

            if (matchBackground)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = fog;
            }
            if (farClip > 0f) cam.farClipPlane = farClip;

            UpdateShafts();
        }

        // ---------- Rayons de lumière ----------

        void BuildShafts()
        {
            Shader sh = Shader.Find("Sprites/Default");   // Shader transparent simple, toujours présent dans l'éditeur
            if (sh == null)
            {
                Debug.LogWarning("M2_WaterAtmosphere : shader Sprites/Default introuvable, rayons désactivés.");
                lightShafts = false;
                return;
            }

            shaftRoot = new GameObject("LightShafts").transform;   // Pas enfant du Diver : échelle 1, aucune déformation
            shaftTexture = MakeShaftTexture();
            shafts = new Transform[shaftCount];
            shaftMats = new Material[shaftCount];
            shaftPhase = new float[shaftCount];

            for (int i = 0; i < shaftCount; i++)
            {
                GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "LightShaft_" + i;
                Destroy(q.GetComponent<Collider>());     // Pas de collision avec les rayons
                q.transform.SetParent(shaftRoot, false);

                var r = q.GetComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;

                shaftMats[i] = new Material(sh) { mainTexture = shaftTexture };
                r.sharedMaterial = shaftMats[i];

                shafts[i] = q.transform;
                shaftPhase[i] = Random.value * 6.28f;
                Place(i, true);
            }
        }

        // Texture : bord doux à gauche et à droite, s'efface en haut et en bas
        Texture2D MakeShaftTexture()
        {
            const int w = 32, h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);                       // 0 = bas, 1 = haut
                float vert = Mathf.SmoothStep(0f, 1f, v);
                // Le haut du rayon s'efface aussi (plus de bord net vu de près ou depuis la surface)
                vert *= Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((v - 0.8f) / 0.2f));
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1) * 2f - 1f;         // -1 à 1
                    float side = Mathf.Clamp01(1f - u * u);
                    side *= side;
                    tex.SetPixel(x, y, new Color(0.85f, 0.95f, 1f, side * vert));
                }
            }
            tex.Apply();
            return tex;
        }

        // Place un rayon au hasard autour du joueur (ou à l'opposé s'il est trop loin)
        void Place(int i, bool anywhere)
        {
            Vector2 dir2 = Random.insideUnitCircle.normalized;
            Vector2 c = dir2 * Random.Range(shaftMinDistance, shaftRadius);   // Jamais collé au joueur
            Vector3 center = head != null ? head.position : transform.position;
            shafts[i].position = new Vector3(center.x + c.x, surfaceY - shaftHeight * 0.5f, center.z + c.y);
            shafts[i].localScale = new Vector3(shaftWidth * Random.Range(0.6f, 1.4f), shaftHeight, 1f);
        }

        void UpdateShafts()
        {
            if (!lightShafts || shafts == null || head == null) return;

            for (int i = 0; i < shafts.Length; i++)
            {
                if (shafts[i] == null) continue;

                // Trop loin du joueur : on le repositionne près de lui
                Vector3 d = shafts[i].position - head.position;
                d.y = 0f;
                if (d.magnitude > shaftRadius * 1.3f) Place(i, false);

                // Toujours tourné vers le joueur (autour de l'axe vertical)
                Vector3 look = head.position - shafts[i].position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                    shafts[i].rotation = Quaternion.LookRotation(-look.normalized, Vector3.up);

                // Léger scintillement lent
                float a = shaftAlpha * (0.65f + 0.35f * Mathf.Sin(Time.time * 0.4f + shaftPhase[i]));
                // Plus on s'approche d'un rayon, plus il s'efface (jamais de grand rideau devant les yeux)
                a *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(shaftMinDistance * 0.5f, shaftMinDistance, d.magnitude));
                shaftMats[i].color = new Color(1f, 1f, 1f, a);
            }
        }

        void OnDestroy()
        {
            if (shaftRoot != null) Destroy(shaftRoot.gameObject);
            if (shaftTexture != null) Destroy(shaftTexture);
            if (shaftMats != null)
                foreach (var m in shaftMats) if (m != null) Destroy(m);
        }
    }
}