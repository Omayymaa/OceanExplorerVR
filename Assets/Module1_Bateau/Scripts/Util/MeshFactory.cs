using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanExplorer
{
    /// <summary>Procedural meshes used to build the whole simulator without external assets.</summary>
    public static class MeshFactory
    {
        // ------------------------------------------------------------------ ocean
        /// <summary>
        /// Square grid that is uniform in the centre and stretches towards the horizon.
        /// </summary>
        public static Mesh OceanGrid(int n = 300, float innerHalf = 240f, float outerHalf = 4000f, float uniformT = 0.4f)
        {
            int verts = (n + 1) * (n + 1);
            var v = new Vector3[verts];
            float b = (outerHalf - innerHalf) / Mathf.Pow(1f - uniformT, 3f);
            float Map(float t)
            {
                float s = Mathf.Sign(t);
                float a = Mathf.Abs(t);
                return s * (innerHalf * a + b * Mathf.Pow(Mathf.Max(0f, a - uniformT), 3f));
            }
            for (int z = 0; z <= n; z++)
            {
                float tz = -1f + 2f * z / n;
                float pz = Map(tz);
                for (int x = 0; x <= n; x++)
                {
                    float tx = -1f + 2f * x / n;
                    v[z * (n + 1) + x] = new Vector3(Map(tx), 0f, pz);
                }
            }
            var tris = new int[n * n * 6];
            int k = 0;
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int i0 = z * (n + 1) + x;
                int i1 = i0 + 1;
                int i2 = i0 + (n + 1);
                int i3 = i2 + 1;
                tris[k++] = i0; tris[k++] = i2; tris[k++] = i1;
                tris[k++] = i1; tris[k++] = i2; tris[k++] = i3;
            }
            var mesh = new Mesh { name = "OceanGrid", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = v;
            mesh.triangles = tris;
            var normals = new Vector3[verts];
            for (int i = 0; i < verts; i++) normals[i] = Vector3.up;
            mesh.normals = normals;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(outerHalf * 2f, 60f, outerHalf * 2f));
            return mesh;
        }

        // ------------------------------------------------------------------ rounded box
        /// <summary>Superellipsoid: exponent near 0 = box, 1 = ellipsoid. Great for soft, realistic shapes.</summary>
        public static Mesh RoundedBox(Vector3 size, float roundness = 0.2f, int segments = 24)
        {
            float e = Mathf.Clamp(roundness, 0.02f, 1f);
            int lon = segments * 2, lat = segments;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            Vector3 half = size * 0.5f;
            for (int y = 0; y <= lat; y++)
            {
                float v = (float)y / lat;
                float phi = Mathf.Lerp(-Mathf.PI / 2f, Mathf.PI / 2f, v);
                for (int x = 0; x <= lon; x++)
                {
                    float u = (float)x / lon;
                    float theta = u * Mathf.PI * 2f;
                    float cp = SPow(Mathf.Cos(phi), e), sp = SPow(Mathf.Sin(phi), e);
                    float ct = SPow(Mathf.Cos(theta), e), st = SPow(Mathf.Sin(theta), e);
                    verts.Add(new Vector3(half.x * cp * ct, half.y * sp, half.z * cp * st));
                    uvs.Add(new Vector2(u * 2f, v));
                }
            }
            for (int y = 0; y < lat; y++)
            for (int x = 0; x < lon; x++)
            {
                int a = y * (lon + 1) + x;
                int b = a + lon + 1;
                tris.Add(a); tris.Add(b); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
            }
            var mesh = new Mesh { name = "RoundedBox" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            WeldSeamNormals(mesh);
            BoxProjectUVs(mesh);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Plain box (24 vertices, hard edges) with metre-based UVs. Used for flat panels.</summary>
        public static Mesh Box(Vector3 size)
        {
            Vector3 h = size * 0.5f;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            void Face(Vector3 n, Vector3 u, Vector3 v)
            {
                Vector3 c = Vector3.Scale(n, h);
                Vector3 du = Vector3.Scale(u, h), dv = Vector3.Scale(v, h);
                int i = verts.Count;
                verts.Add(c - du - dv); verts.Add(c - du + dv); verts.Add(c + du + dv); verts.Add(c + du - dv);
                for (int k = 0; k < 4; k++) normals.Add(n);
                tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            Face(Vector3.up, Vector3.right, Vector3.forward);
            Face(Vector3.down, Vector3.forward, Vector3.right);
            Face(Vector3.right, Vector3.forward, Vector3.up);
            Face(Vector3.left, Vector3.up, Vector3.forward);
            Face(Vector3.forward, Vector3.up, Vector3.right);
            Face(Vector3.back, Vector3.right, Vector3.up);
            var mesh = new Mesh { name = "Box" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            BoxProjectUVs(mesh);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Planar UVs (in metres) along the dominant normal axis, so textures keep a real-world scale.</summary>
        public static void BoxProjectUVs(Mesh mesh)
        {
            var v = mesh.vertices;
            var n = mesh.normals;
            var uv = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                float ax = Mathf.Abs(n[i].x), ay = Mathf.Abs(n[i].y), az = Mathf.Abs(n[i].z);
                if (ay >= ax && ay >= az) uv[i] = new Vector2(v[i].x, v[i].z);
                else if (ax >= az) uv[i] = new Vector2(v[i].z, v[i].y);
                else uv[i] = new Vector2(v[i].x, v[i].y);
            }
            mesh.uv = uv;
        }

        static float SPow(float v, float e) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e);

        // Averages normals of vertices that share a position (removes UV seams in shading).
        static void WeldSeamNormals(Mesh mesh)
        {
            var verts = mesh.vertices;
            var normals = mesh.normals;
            var map = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 10000f), Mathf.RoundToInt(p.y * 10000f), Mathf.RoundToInt(p.z * 10000f));
            for (int i = 0; i < verts.Length; i++)
            {
                var key = Key(verts[i]);
                map.TryGetValue(key, out var n);
                map[key] = n + normals[i];
            }
            for (int i = 0; i < verts.Length; i++) normals[i] = map[Key(verts[i])].normalized;
            mesh.normals = normals;
        }

        // ------------------------------------------------------------------ cylinder / cone
        public static Mesh Cylinder(float radiusBottom, float radiusTop, float height, int segments = 32, bool caps = true, bool centered = false)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float y0 = centered ? -height * 0.5f : 0f;
            float y1 = y0 + height;
            float slope = (radiusBottom - radiusTop) / Mathf.Max(height, 0.0001f);
            for (int i = 0; i <= segments; i++)
            {
                float u = (float)i / segments;
                float a = u * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var n = new Vector3(dir.x, slope, dir.z).normalized;
                verts.Add(dir * radiusBottom + Vector3.up * y0); normals.Add(n); uvs.Add(new Vector2(u, 0f));
                verts.Add(dir * radiusTop + Vector3.up * y1); normals.Add(n); uvs.Add(new Vector2(u, 1f));
            }
            for (int i = 0; i < segments; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(c); tris.Add(b); tris.Add(d);
            }
            if (caps)
            {
                AddCap(verts, normals, uvs, tris, y0, radiusBottom, segments, false);
                if (radiusTop > 0.0001f) AddCap(verts, normals, uvs, tris, y1, radiusTop, segments, true);
            }
            var mesh = new Mesh { name = "Cylinder" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddCap(List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris, float y, float r, int segments, bool top)
        {
            int center = verts.Count;
            var n = top ? Vector3.up : Vector3.down;
            verts.Add(new Vector3(0f, y, 0f)); normals.Add(n); uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segments; i++)
            {
                float a = (float)i / segments * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r)); normals.Add(n);
                uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < segments; i++)
            {
                if (top) { tris.Add(center); tris.Add(center + i + 2); tris.Add(center + i + 1); }
                else { tris.Add(center); tris.Add(center + i + 1); tris.Add(center + i + 2); }
            }
        }

        // ------------------------------------------------------------------ torus
        public static Mesh Torus(float majorRadius, float minorRadius, int majorSegments = 48, int minorSegments = 16, float arcDegrees = 360f)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float arc = arcDegrees * Mathf.Deg2Rad;
            for (int i = 0; i <= majorSegments; i++)
            {
                float u = (float)i / majorSegments;
                float a = u * arc;
                var center = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * majorRadius;
                var outward = center.normalized;
                for (int j = 0; j <= minorSegments; j++)
                {
                    float v = (float)j / minorSegments;
                    float b = v * Mathf.PI * 2f;
                    var n = outward * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    verts.Add(center + n * minorRadius);
                    normals.Add(n);
                    uvs.Add(new Vector2(u * 4f, v));
                }
            }
            for (int i = 0; i < majorSegments; i++)
            for (int j = 0; j < minorSegments; j++)
            {
                int a = i * (minorSegments + 1) + j;
                int b = a + minorSegments + 1;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(b); tris.Add(a + 1); tris.Add(b + 1);
            }
            var mesh = new Mesh { name = "Torus" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ hull
        public struct HullSettings
        {
            public float length, halfBeam, sheerMid, sheerBow, keelDepth, chineHeight, transomKeel;
            public int stations;

            public static HullSettings Default => new HullSettings
            {
                length = 10f, halfBeam = 1.7f, sheerMid = 1.0f, sheerBow = 1.55f, keelDepth = -0.75f,
                chineHeight = -0.12f, transomKeel = -0.55f, stations = 48,
            };
        }

        public static float HullHalfBeam(in HullSettings s, float u)
        {
            float w = s.halfBeam;
            if (u < 0.12f) return w * Mathf.Lerp(0.93f, 1f, u / 0.12f);
            if (u > 0.5f)
            {
                float t = (u - 0.5f) / 0.5f;
                return w * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t * t * 0.98f - t * t * 0.02f)) * (1f - Mathf.Pow(t, 6f) * 0.9f);
            }
            return w;
        }

        public static float HullSheerY(in HullSettings s, float u) => s.sheerMid + (s.sheerBow - s.sheerMid) * Mathf.Pow(u, 2.4f);

        public static float HullKeelY(in HullSettings s, float u)
        {
            float k = Mathf.Lerp(s.transomKeel, s.keelDepth, Mathf.Clamp01(u / 0.35f));
            if (u > 0.68f) k += (s.sheerBow - 0.05f - s.keelDepth) * Mathf.Pow((u - 0.68f) / 0.32f, 2.2f);
            return k;
        }

        static void HullSection(in HullSettings s, float u, List<Vector2> bottom, List<Vector2> side)
        {
            bottom.Clear();
            side.Clear();
            float sw = HullHalfBeam(s, u);
            float sy = HullSheerY(s, u);
            float ky = HullKeelY(s, u);
            float cw = sw * Mathf.Lerp(0.86f, 0.55f, Mathf.Clamp01((u - 0.55f) / 0.45f));
            float cy = s.chineHeight + Mathf.Max(0f, (u - 0.55f) / 0.45f) * Mathf.Max(0f, (u - 0.55f) / 0.45f) * (sy - 0.3f - s.chineHeight);
            cy = Mathf.Max(cy, ky + 0.02f);
            if (cy > sy - 0.05f) cy = sy - 0.05f;
            const int bottomSeg = 5, sideSeg = 6;
            for (int i = 0; i <= bottomSeg; i++)
            {
                float t = (float)i / bottomSeg;
                // Slightly convex V bottom
                float x = cw * t;
                float y = Mathf.Lerp(ky, cy, t) - Mathf.Sin(t * Mathf.PI) * 0.04f;
                bottom.Add(new Vector2(x, y));
            }
            for (int i = 0; i <= sideSeg; i++)
            {
                float t = (float)i / sideSeg;
                // Flared topsides
                float x = Mathf.Lerp(cw, sw, Mathf.Sqrt(t));
                float y = Mathf.Lerp(cy, sy, t);
                side.Add(new Vector2(x, y));
            }
        }

        /// <summary>Planing hull with hard chine. UV.y encodes height so a stripe texture gives antifouling/boot stripe/topsides.</summary>
        public static Mesh Hull(HullSettings s, float uvMinY = -1f, float uvMaxY = 2f)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            var bottom = new List<Vector2>();
            var side = new List<Vector2>();
            int stations = Mathf.Max(8, s.stations);
            float z0 = -s.length * 0.5f;

            // Strips: 0 = starboard bottom, 1 = starboard side, 2 = port bottom, 3 = port side
            for (int strip = 0; strip < 4; strip++)
            {
                bool port = strip >= 2;
                bool isSide = strip % 2 == 1;
                int start = verts.Count;
                int count = 0;
                for (int st = 0; st <= stations; st++)
                {
                    float u = (float)st / stations;
                    float z = z0 + u * s.length;
                    HullSection(s, u, bottom, side);
                    var pts = isSide ? side : bottom;
                    count = pts.Count;
                    foreach (var p in pts)
                    {
                        float x = port ? -p.x : p.x;
                        verts.Add(new Vector3(x, p.y, z));
                        uvs.Add(new Vector2(u, Mathf.InverseLerp(uvMinY, uvMaxY, p.y)));
                    }
                }
                for (int st = 0; st < stations; st++)
                for (int j = 0; j < count - 1; j++)
                {
                    int a = start + st * count + j;
                    int b = a + 1;
                    int c = a + count + 1;
                    int d = a + count;
                    if (!port) { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(d); }
                    else { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(a); tris.Add(d); tris.Add(c); }
                }
            }

            // Transom
            HullSection(s, 0f, bottom, side);
            var ring = new List<Vector3>();
            for (int i = side.Count - 1; i >= 0; i--) ring.Add(new Vector3(-side[i].x, side[i].y, z0));
            for (int i = bottom.Count - 1; i >= 1; i--) ring.Add(new Vector3(-bottom[i].x, bottom[i].y, z0));
            for (int i = 0; i < bottom.Count; i++) ring.Add(new Vector3(bottom[i].x, bottom[i].y, z0));
            for (int i = 1; i < side.Count; i++) ring.Add(new Vector3(side[i].x, side[i].y, z0));
            int centerIdx = verts.Count;
            float cy = (HullSheerY(s, 0f) + HullKeelY(s, 0f)) * 0.5f;
            verts.Add(new Vector3(0f, cy, z0));
            uvs.Add(new Vector2(0f, Mathf.InverseLerp(uvMinY, uvMaxY, cy)));
            int ringStart = verts.Count;
            foreach (var p in ring)
            {
                verts.Add(p);
                uvs.Add(new Vector2(0f, Mathf.InverseLerp(uvMinY, uvMaxY, p.y)));
            }
            for (int i = 0; i < ring.Count - 1; i++)
            {
                tris.Add(centerIdx); tris.Add(ringStart + i + 1); tris.Add(ringStart + i);
            }
            int last = ringStart + ring.Count - 1;
            tris.Add(centerIdx); tris.Add(ringStart); tris.Add(last);

            var mesh = new Mesh { name = "Hull" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Cambered deck that closes the hull at sheer height.</summary>
        public static Mesh HullDeck(HullSettings s, float inset = 0.0f, float camber = 0.08f, float uvScale = 0.5f)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            int stations = Mathf.Max(8, s.stations);
            const int across = 12;
            float z0 = -s.length * 0.5f;
            for (int st = 0; st <= stations; st++)
            {
                float u = (float)st / stations;
                float z = z0 + u * s.length;
                float w = Mathf.Max(0f, HullHalfBeam(s, u) - inset);
                float y = HullSheerY(s, u);
                for (int i = 0; i <= across; i++)
                {
                    float t = -1f + 2f * i / across;
                    float x = t * w;
                    verts.Add(new Vector3(x, y + camber * (1f - t * t), z));
                    uvs.Add(new Vector2(x * uvScale, z * uvScale));
                }
            }
            for (int st = 0; st < stations; st++)
            for (int i = 0; i < across; i++)
            {
                int a = st * (across + 1) + i;
                int b = a + across + 1;
                int c = b + 1;
                int d = a + 1;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(a); tris.Add(c); tris.Add(d);
            }
            var mesh = new Mesh { name = "Deck" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ rocks
        public static Mesh Rock(int seed, float radius = 1f, int subdivisions = 3, float roughness = 0.35f, float flatten = 0.75f)
        {
            var mesh = Icosphere(subdivisions);
            var verts = mesh.vertices;
            var rnd = new System.Random(seed);
            Vector3 offset = new Vector3((float)rnd.NextDouble() * 100f, (float)rnd.NextDouble() * 100f, (float)rnd.NextDouble() * 100f);
            Vector3 stretch = new Vector3(0.8f + (float)rnd.NextDouble() * 0.6f, flatten, 0.8f + (float)rnd.NextDouble() * 0.6f);
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = verts[i];
                float n = 0f, amp = 1f, freq = 1.3f, norm = 0f;
                for (int o = 0; o < 4; o++)
                {
                    n += amp * Noise3(p * freq + offset);
                    norm += amp;
                    amp *= 0.5f;
                    freq *= 2.1f;
                }
                n /= norm;
                float r = radius * (1f + (n - 0.5f) * 2f * roughness);
                p = Vector3.Scale(p * r, stretch);
                if (p.y < -radius * 0.25f) p.y = Mathf.Lerp(p.y, -radius * 0.25f, 0.7f);
                verts[i] = p;
            }
            mesh.vertices = verts;
            var uvs = new Vector2[verts.Length];
            for (int i = 0; i < verts.Length; i++)
                uvs[i] = new Vector2(verts[i].x * 0.35f + verts[i].z * 0.2f, verts[i].y * 0.35f + verts[i].z * 0.15f);
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            mesh.name = "Rock_" + seed;
            return mesh;
        }

        public static Mesh Icosphere(int subdivisions)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var verts = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;
            var faces = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            var cache = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
                if (cache.TryGetValue(key, out int idx)) return idx;
                verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
                cache[key] = verts.Count - 1;
                return verts.Count - 1;
            }
            for (int s = 0; s < subdivisions; s++)
            {
                var next = new List<int>();
                for (int i = 0; i < faces.Count; i += 3)
                {
                    int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                faces = next;
            }
            var mesh = new Mesh { name = "Icosphere" };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ misc
        public static Mesh Disc(float radius, int segments = 64)
        {
            var verts = new List<Vector3> { Vector3.zero };
            var uvs = new List<Vector2> { new Vector2(0.5f, 0.5f) };
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = (float)i / segments * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 1; i <= segments; i++) { tris.Add(0); tris.Add(i + 1); tris.Add(i); }
            var mesh = new Mesh { name = "Disc" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Gable roof (triangular prism) of the given footprint and ridge height.</summary>
        public static Mesh GableRoof(float width, float depth, float height, float overhang = 0.25f)
        {
            float hw = width * 0.5f + overhang, hd = depth * 0.5f + overhang;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }
            var r0 = new Vector3(0, height, -hd);
            var r1 = new Vector3(0, height, hd);
            Quad(new Vector3(-hw, 0, -hd), new Vector3(-hw, 0, hd), r1, r0);
            Quad(new Vector3(hw, 0, hd), new Vector3(hw, 0, -hd), r0, r1);
            Tri(new Vector3(-hw, 0, -hd), r0, new Vector3(hw, 0, -hd));
            Tri(new Vector3(hw, 0, hd), r1, new Vector3(-hw, 0, hd));
            var mesh = new Mesh { name = "GableRoof" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            var uv = new Vector2[verts.Count];
            for (int i = 0; i < verts.Count; i++) uv[i] = new Vector2(verts[i].x + verts[i].z, verts[i].y + verts[i].z);
            mesh.uv = uv;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Double sided triangle sail with a belly. Each side has its own vertices so normals stay valid.</summary>
        public static Mesh Sail(Vector3 tack, Vector3 head, Vector3 clew, float belly = 0.25f)
        {
            const int res = 10;
            var grid = new List<Vector3>();
            var gridUv = new List<Vector2>();
            Vector3 normal = Vector3.Cross(head - tack, clew - tack).normalized;
            for (int i = 0; i <= res; i++)
            for (int j = 0; j <= res - i; j++)
            {
                float a = (float)i / res, b = (float)j / res;
                float c = 1f - a - b;
                grid.Add(tack + (head - tack) * a + (clew - tack) * b + normal * belly * 12f * a * b * c);
                gridUv.Add(new Vector2(b, a));
            }
            int Index(int i, int j)
            {
                int idx = 0;
                for (int k = 0; k < i; k++) idx += res - k + 1;
                return idx + j;
            }
            var front = new List<int>();
            for (int i = 0; i < res; i++)
            for (int j = 0; j < res - i; j++)
            {
                int a = Index(i, j), b = Index(i + 1, j), c = Index(i, j + 1);
                front.AddRange(new[] { a, b, c });
                if (j < res - i - 1) front.AddRange(new[] { b, Index(i + 1, j + 1), c });
            }
            int n = grid.Count;
            var verts = new List<Vector3>(grid);
            verts.AddRange(grid);
            var uvs = new List<Vector2>(gridUv);
            uvs.AddRange(gridUv);
            var tris = new List<int>(front);
            for (int t = 0; t < front.Count; t += 3) tris.AddRange(new[] { front[t] + n, front[t + 2] + n, front[t + 1] + n });
            var mesh = new Mesh { name = "Sail" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ card trees
        /// <summary>
        /// Game-style tree made of a bark trunk (submesh 0) and alpha-tested foliage cards (submesh 1).
        /// Foliage normals point away from the crown centre so the canopy is lit as a volume.
        /// </summary>
        public static Mesh CardTree(bool pine, int seed, float height)
        {
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var trunkTris = new List<int>();
            var leafTris = new List<int>();

            // Trunk (slightly bent)
            const int seg = 9, rings = 6;
            float baseR = height * (pine ? 0.022f : 0.03f);
            float trunkH = pine ? height * 0.97f : height * 0.62f;
            Vector3 bend = new Vector3(R() - 0.5f, 0f, R() - 0.5f) * height * 0.05f;
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                Vector3 c = new Vector3(0f, t * trunkH, 0f) + bend * t * t;
                float rad = Mathf.Lerp(baseR * (r == 0 ? 1.35f : 1f), baseR * 0.2f, t);
                for (int s = 0; s <= seg; s++)
                {
                    float a = s / (float)seg * Mathf.PI * 2f;
                    var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    verts.Add(c + n * rad);
                    normals.Add(n);
                    uvs.Add(new Vector2(s / (float)seg * 2f, t * trunkH * 0.5f));
                }
            }
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < seg; s++)
            {
                int a = r * (seg + 1) + s, b = a + seg + 1;
                trunkTris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }

            Vector3 crown = pine ? new Vector3(0f, height * 0.55f, 0f) : new Vector3(0f, height * 0.68f, 0f);
            void Card(Vector3 origin, Vector3 dir, Vector3 side, float length, float width)
            {
                int i = verts.Count;
                Vector3 hw = side.normalized * width * 0.5f;
                Vector3 tip = origin + dir.normalized * length;
                var quad = new[] { origin - hw, origin + hw, tip + hw, tip - hw };
                var quv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
                for (int k = 0; k < 4; k++)
                {
                    verts.Add(quad[k]);
                    var n = (quad[k] - crown);
                    n.y = n.y * 0.6f + Mathf.Abs(n.magnitude) * 0.35f;
                    normals.Add(n.normalized);
                    uvs.Add(quv[k]);
                }
                // double sided
                leafTris.AddRange(new[] { i, i + 3, i + 2, i, i + 2, i + 1 });
                leafTris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            if (pine)
            {
                int whorls = 14;
                for (int w = 0; w < whorls; w++)
                {
                    float t = Mathf.Lerp(0.18f, 0.96f, w / (float)(whorls - 1));
                    float y = t * trunkH;
                    Vector3 c = new Vector3(0f, y, 0f) + bend * t * t;
                    float len = Mathf.Lerp(height * 0.27f, height * 0.05f, Mathf.Pow(t, 0.9f)) * (0.85f + R() * 0.3f);
                    int branches = 6 + rnd.Next(3);
                    float off = R() * 360f;
                    for (int b = 0; b < branches; b++)
                    {
                        float a = (off + b * 360f / branches + (R() - 0.5f) * 25f) * Mathf.Deg2Rad;
                        var outDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        float droop = Mathf.Lerp(-0.45f, -0.05f, t) + (R() - 0.5f) * 0.15f;
                        var dir = (outDir + Vector3.up * droop).normalized;
                        var side = Vector3.Cross(dir, Vector3.up);
                        Card(c, dir, side, len, len * 0.7f);
                        var side2 = Quaternion.AngleAxis(65f, dir) * side;
                        Card(c + Vector3.up * 0.05f, dir, side2, len * 0.9f, len * 0.5f);
                    }
                }
                var top = new Vector3(0f, trunkH, 0f) + bend;
                Card(top - Vector3.up * height * 0.12f, Vector3.up, Vector3.right, height * 0.16f, height * 0.08f);
                Card(top - Vector3.up * height * 0.12f, Vector3.up, Vector3.forward, height * 0.16f, height * 0.08f);
            }
            else
            {
                // A few main limbs then a canopy of leaf cluster cards inside an ellipsoid
                for (int l = 0; l < 4; l++)
                {
                    float a = (l * 90f + R() * 40f) * Mathf.Deg2Rad;
                    Vector3 o = new Vector3(0f, trunkH * (0.75f + R() * 0.2f), 0f) + bend;
                    Vector3 e = o + new Vector3(Mathf.Cos(a), 0.9f, Mathf.Sin(a)).normalized * height * 0.3f;
                    int i = verts.Count;
                    for (int s = 0; s <= 6; s++)
                    {
                        float aa = s / 6f * Mathf.PI * 2f;
                        var axis = (e - o).normalized;
                        var p1 = Vector3.Cross(axis, Vector3.up).normalized;
                        var p2 = Vector3.Cross(axis, p1);
                        var n = p1 * Mathf.Cos(aa) + p2 * Mathf.Sin(aa);
                        verts.Add(o + n * baseR * 0.45f); normals.Add(n); uvs.Add(new Vector2(s / 6f, 0f));
                        verts.Add(e + n * baseR * 0.12f); normals.Add(n); uvs.Add(new Vector2(s / 6f, 2f));
                    }
                    for (int s = 0; s < 6; s++)
                    {
                        int a0 = i + s * 2;
                        trunkTris.AddRange(new[] { a0, a0 + 1, a0 + 2, a0 + 2, a0 + 1, a0 + 3 });
                    }
                }
                Vector3 radii = new Vector3(height * 0.32f, height * 0.25f, height * 0.32f);
                for (int c = 0; c < 70; c++)
                {
                    var p = new Vector3(R() * 2f - 1f, R() * 2f - 1f, R() * 2f - 1f);
                    if (p.sqrMagnitude > 1f) { c--; continue; }
                    p = Vector3.Scale(p.normalized * Mathf.Pow(p.magnitude, 0.5f), radii) + crown;
                    var dir = new Vector3(R() - 0.5f, R() * 0.6f + 0.2f, R() - 0.5f).normalized;
                    var side = Vector3.Cross(dir, new Vector3(R() - 0.5f, 0.2f, R() - 0.5f)).normalized;
                    float s2 = height * (0.18f + R() * 0.08f);
                    Card(p - dir * s2 * 0.5f, dir, side, s2, s2);
                }
            }

            var mesh = new Mesh { name = pine ? "PineCards" : "BroadleafCards" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(trunkTris, 0);
            mesh.SetTriangles(leafTris, 1);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ noise helpers
        static float Hash(int x, int y, int z)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + z * 1274126177;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffffff) / (float)0xffffff;
            }
        }

        public static float Noise3(Vector3 p)
        {
            int x0 = Mathf.FloorToInt(p.x), y0 = Mathf.FloorToInt(p.y), z0 = Mathf.FloorToInt(p.z);
            float fx = p.x - x0, fy = p.y - y0, fz = p.z - z0;
            float ux = fx * fx * (3 - 2 * fx), uy = fy * fy * (3 - 2 * fy), uz = fz * fz * (3 - 2 * fz);
            float L(int dx, int dy, int dz) => Hash(x0 + dx, y0 + dy, z0 + dz);
            float x00 = Mathf.Lerp(L(0, 0, 0), L(1, 0, 0), ux);
            float x10 = Mathf.Lerp(L(0, 1, 0), L(1, 1, 0), ux);
            float x01 = Mathf.Lerp(L(0, 0, 1), L(1, 0, 1), ux);
            float x11 = Mathf.Lerp(L(0, 1, 1), L(1, 1, 1), ux);
            return Mathf.Lerp(Mathf.Lerp(x00, x10, uy), Mathf.Lerp(x01, x11, uy), uz);
        }
    }
}
