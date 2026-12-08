using UnityEngine;

namespace OceanExplorer.Module4
{
    // Vaguelettes réalistes : une normal map est générée par script puis animée.
    // - Sur Water  : vagues qui bougent et reflets brillants du soleil
    // - Sur Seabed : rides de sable immobiles (Scroll Speed = 0)
    [RequireComponent(typeof(Renderer))]
    public class M4_ProceduralRipples : MonoBehaviour
    {
        [Header("Forme des vaguelettes")]
        public int textureSize = 256;
        public float tiling = 25f;              // nombre de répétitions sur la surface
        public float bumpStrength = 0.8f;       // relief
        [Range(0f, 1f)] public float smoothness = 0.9f;   // brillance (0.9 eau, 0.2 sable)

        [Header("Animation")]
        public Vector2 scrollSpeed = new Vector2(0.03f, 0.015f);   // (0, 0) pour le sable

        Material mat;
        Vector2 offset;

        void Start()
        {
            mat = GetComponent<Renderer>().material;
            mat.SetTexture("_BumpMap", MakeNormalMap());
            mat.SetFloat("_BumpScale", bumpStrength);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Smoothness", smoothness);

            // En URP Lit, toutes les textures partagent le tiling de _BaseMap
            mat.SetTextureScale("_BaseMap", Vector2.one * tiling);
        }

        void Update()
        {
            if (scrollSpeed == Vector2.zero) return;

            // Transformation de texture : les vagues avancent, avec un léger va-et-vient
            offset += scrollSpeed * Time.deltaTime;
            Vector2 sway = new Vector2(Mathf.Sin(Time.time * 0.5f), Mathf.Cos(Time.time * 0.4f)) * 0.01f;
            mat.SetTextureOffset("_BaseMap", offset + sway);
        }

        // Relief "vagues" fait de sinusoïdes (raccord parfait quand la texture se répète)
        float Height(float u, float v)
        {
            float t = 2f * Mathf.PI;
            return Mathf.Sin(t * (3 * u + 2 * v)) * 0.50f
                 + Mathf.Sin(t * (-2 * u + 5 * v)) * 0.30f
                 + Mathf.Sin(t * (7 * u - 3 * v)) * 0.15f
                 + Mathf.Sin(t * (11 * u + 9 * v)) * 0.05f;
        }

        Texture2D MakeNormalMap()
        {
            int n = textureSize;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            float e = 1f / n;

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float u = x * e, v = y * e;
                    float dx = (Height(u + e, v) - Height(u - e, v)) * 0.5f;
                    float dy = (Height(u, v + e) - Height(u, v - e)) * 0.5f;
                    Vector3 nrm = new Vector3(-dx * 8f, -dy * 8f, 1f).normalized;
                    float nx = nrm.x * 0.5f + 0.5f;
                    float ny = nrm.y * 0.5f + 0.5f;
                    // r et a = X, g = Y : lisible dans les deux formats de normal map
                    tex.SetPixel(x, y, new Color(nx, ny, 1f, nx));
                }
            }
            tex.Apply(true);
            return tex;
        }
    }
}