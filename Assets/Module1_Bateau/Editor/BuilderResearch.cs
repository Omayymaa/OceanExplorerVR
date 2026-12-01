using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace OceanExplorer.EditorTools
{
    /// <summary>
    /// Oceanographic research vessel fit-out: A-frame crane, winch, nets, ROV, fishing rods, cases,
    /// dive platform, rails, lifebuoys, fenders, mast, radar dome and floodlights.
    /// Boat local space: waterline y = 0, bow +Z, the hull spans z = HullAft .. HullAft + HullLength.
    /// </summary>
    public static partial class SimulatorSceneBuilder
    {
        public const float HullLength = 14f;
        public const float HullOffset = -2f;              // hull centre (boat local z)
        public static float HullAft => HullOffset - HullLength * 0.5f;   // -9
        public static float HullBow => HullOffset + HullLength * 0.5f;   //  5

        public static MeshFactory.HullSettings ResearchHull => new MeshFactory.HullSettings
        {
            length = HullLength, halfBeam = 2.1f, sheerMid = 1.0f, sheerBow = 1.45f, keelDepth = -0.95f,
            chineHeight = -0.18f, transomKeel = -0.7f, stations = 56,
        };

        static float HullU(float z) => Mathf.Clamp01((z - HullAft) / HullLength);

        /// <summary>Deck surface height at boat-local z (near the centreline).</summary>
        static float DeckY(float z) => MeshFactory.HullSheerY(ResearchHull, HullU(z)) + 0.05f;

        static float DeckHalfWidth(float z) => MeshFactory.HullHalfBeam(ResearchHull, HullU(z));

        static Material resNet, resRope, resRov, resCase, resCaseGrey, resOrangeCase, resTank, resLogo;

        static void ResearchMaterials(Mats m)
        {
            resNet = Lit("M_FishingNet", new Color(0.08f, 0.32f, 0.26f), 0.2f, 0f, null, null, 1f, null, null, false);
            resRope = Lit("M_RopeYellow", new Color(0.9f, 0.72f, 0.08f), 0.35f);
            resRov = Lit("M_RovYellow", new Color(0.95f, 0.72f, 0.05f), 0.65f);
            resCase = Lit("M_CaseBlack", new Color(0.06f, 0.065f, 0.07f), 0.45f);
            resCaseGrey = Lit("M_CaseGrey", new Color(0.42f, 0.45f, 0.48f), 0.45f);
            resOrangeCase = Lit("M_CaseOrange", new Color(0.9f, 0.38f, 0.06f), 0.5f);
            resTank = Lit("M_DiveTank", new Color(0.9f, 0.82f, 0.12f), 0.7f, 0.3f);
        }

        static GameObject LifeRing(Transform parent, Mats m, Vector3 pos, Vector3 euler)
        {
            var ring = Obj("LifeRing", parent, pos, euler);
            MeshObj("Ring", ring.transform, Persist(MeshFactory.Torus(0.3f, 0.075f, 32, 10)), m.orange, Vector3.zero, new Vector3(90f, 0f, 0f));
            for (int i = 0; i < 4; i++)
                Box("Band", ring.transform, new Vector3(0.07f, 0.17f, 0.17f), m.white, Quaternion.Euler(0, 0, i * 90f + 45f) * new Vector3(0.3f, 0f, 0f), new Vector3(0, 0, i * 90f + 45f), 0.3f);
            return ring;
        }

        static void Fender(Transform parent, Mats m, Vector3 pos)
        {
            var f = Obj("Fender", parent, pos);
            MeshObj("Body", f.transform, Persist(MeshFactory.RoundedBox(new Vector3(0.26f, 0.7f, 0.26f), 0.85f, 14)), m.white, Vector3.zero);
            MeshObj("CapTop", f.transform, Persist(MeshFactory.RoundedBox(new Vector3(0.2f, 0.12f, 0.2f), 0.8f, 10)), m.navy, new Vector3(0, 0.33f, 0));
            MeshObj("CapBottom", f.transform, Persist(MeshFactory.RoundedBox(new Vector3(0.2f, 0.12f, 0.2f), 0.8f, 10)), m.navy, new Vector3(0, -0.33f, 0));
            Tube("Line", f.transform, new Vector3(0, 0.38f, 0), new Vector3(0, 0.95f, 0.05f), 0.008f, m.white, 6);
        }

        /// <summary>Two-rail stainless guard rail following the sheer between zFrom and zTo on one side.</summary>
        static void SideRail(Transform parent, Mats m, int side, float zFrom, float zTo, float inset = 0.12f)
        {
            int n = Mathf.Max(2, Mathf.RoundToInt((zTo - zFrom) / 1.1f));
            Vector3 prevTop = Vector3.zero, prevMid = Vector3.zero;
            for (int i = 0; i <= n; i++)
            {
                float z = Mathf.Lerp(zFrom, zTo, i / (float)n);
                float x = side * Mathf.Max(0.08f, DeckHalfWidth(z) - inset);
                float y = MeshFactory.HullSheerY(ResearchHull, HullU(z));
                var bottom = new Vector3(x, y, z);
                var top = bottom + Vector3.up * 1.0f;
                var mid = bottom + Vector3.up * 0.5f;
                Tube("Stanchion", parent, bottom, top, 0.018f, m.chrome, 8);
                if (i > 0)
                {
                    Tube("Rail", parent, prevTop, top, 0.022f, m.chrome, 8);
                    Tube("MidRail", parent, prevMid, mid, 0.014f, m.chrome, 8);
                }
                prevTop = top;
                prevMid = mid;
            }
        }

        static void BuildResearchFitOut(BoatRig rig, Transform t, Mats m, float cabBack, float cabFront)
        {
            ResearchMaterials(m);
            var fit = Obj("ResearchFitOut", t).transform;
            float aft = HullAft, bow = HullBow;

            // ---------------- livery lettering
            var navyText = new Color(0.04f, 0.1f, 0.3f);
            foreach (int side in new[] { -1, 1 })
            {
                float z = -3.6f;
                float x = side * (DeckHalfWidth(z) + 0.02f);
                var label = Label3D(fit, "OCEAN EXPLORER", new Vector3(x, 0.72f, z), new Vector3(0f, side > 0 ? -90f : 90f, 0f), new Vector2(4.2f, 0.5f), navyText, 4f);
                label.fontStyle = FontStyles.Bold | FontStyles.Italic;
                // Wave emblem in front of the name (towards the bow)
                Label3D(fit, "≈", new Vector3(x, 0.74f, z + 2.45f), new Vector3(0f, side > 0 ? -90f : 90f, 0f), new Vector2(0.6f, 0.6f), new Color(0.1f, 0.55f, 0.85f), 6f);
            }
            var stern = Label3D(fit, "OCEAN EXPLORER  ·  PORT-EXPLORER", new Vector3(0f, 0.55f, aft - 0.02f), new Vector3(0f, 180f, 0f), new Vector2(3.4f, 0.25f), navyText, 2f);
            stern.fontStyle = FontStyles.Bold;

            // ---------------- rails, lifebuoys, fenders
            foreach (int side in new[] { -1, 1 })
            {
                SideRail(fit, m, side, aft + 0.3f, cabBack - 0.2f);          // aft work deck
                SideRail(fit, m, side, cabFront + 0.2f, bow - 0.35f, 0.15f);  // foredeck
            }
            float sternDeck = DeckY(aft + 0.3f);
            Tube("SternRail_L", fit, new Vector3(-DeckHalfWidth(aft + 0.3f) + 0.12f, sternDeck + 0.95f, aft + 0.3f), new Vector3(-0.55f, sternDeck + 0.95f, aft + 0.3f), 0.022f, m.chrome);
            Tube("SternRail_R", fit, new Vector3(DeckHalfWidth(aft + 0.3f) - 0.12f, sternDeck + 0.95f, aft + 0.3f), new Vector3(0.55f, sternDeck + 0.95f, aft + 0.3f), 0.022f, m.chrome);
            Tube("SternPost_L", fit, new Vector3(-0.55f, sternDeck, aft + 0.3f), new Vector3(-0.55f, sternDeck + 0.95f, aft + 0.3f), 0.02f, m.chrome);
            Tube("SternPost_R", fit, new Vector3(0.55f, sternDeck, aft + 0.3f), new Vector3(0.55f, sternDeck + 0.95f, aft + 0.3f), 0.02f, m.chrome);
            LifeRing(fit, m, new Vector3(-1.4f, sternDeck + 0.7f, aft + 0.25f), new Vector3(0f, 0f, 0f));
            LifeRing(fit, m, new Vector3(DeckHalfWidth(-4.5f) - 0.06f, DeckY(-4.5f) + 0.6f, -4.5f), new Vector3(0f, 90f, 0f));
            LifeRing(fit, m, new Vector3(-(DeckHalfWidth(-4.5f) - 0.06f), DeckY(-4.5f) + 0.6f, -4.5f), new Vector3(0f, -90f, 0f));
            foreach (int side in new[] { -1, 1 })
                foreach (float z in new[] { -7.0f, -6.1f, -0.55f })
                    Fender(fit, m, new Vector3(side * (DeckHalfWidth(z) + 0.15f), 0.55f, z));

            // ---------------- stern dive platform, steps and ladder
            var platform = Obj("DivePlatform", fit, new Vector3(0f, 0.38f, aft - 0.7f));
            Box("Deck", platform.transform, new Vector3(3.8f, 0.12f, 1.4f), m.deck, Vector3.zero, default, 0.05f);
            Box("Edge", platform.transform, new Vector3(3.85f, 0.06f, 0.06f), m.chrome, new Vector3(0f, 0.03f, -0.7f), default, 0.5f);
            // Steps from the platform up over the transom to the work deck
            for (int s = 0; s < 3; s++)
                Box("Step", fit, new Vector3(1.0f, 0.12f, 0.35f), m.deck, new Vector3(0f, 0.55f + s * 0.18f, aft - 0.35f + 0.3f * s), default, 0.05f);
            var ladder = Obj("DiveLadder", fit, new Vector3(1.3f, 0.44f, aft - 1.35f));
            Tube("RailL", ladder.transform, new Vector3(-0.22f, 0.9f, 0f), new Vector3(-0.22f, -1.25f, -0.05f), 0.02f, m.chrome);
            Tube("RailR", ladder.transform, new Vector3(0.22f, 0.9f, 0f), new Vector3(0.22f, -1.25f, -0.05f), 0.02f, m.chrome);
            for (int r = 0; r < 5; r++)
                Box("Rung", ladder.transform, new Vector3(0.44f, 0.03f, 0.06f), m.chrome, new Vector3(0f, -0.2f - r * 0.24f, -0.01f * r), default, 0.4f);
            AddBoxCollider(platform, new Vector3(3.9f, 0.4f, 1.5f), new Vector3(0f, -0.1f, 0f));

            // ---------------- A-frame crane at the stern
            var aFrame = Obj("AFrame", fit);
            float aBase = aft + 1.0f;
            float baseY = DeckY(aBase);
            var topL = new Vector3(-1.25f, baseY + 3.6f, aft - 0.35f);
            var topR = new Vector3(1.25f, baseY + 3.6f, aft - 0.35f);
            Tube("LegL", aFrame.transform, new Vector3(-1.75f, baseY, aBase), topL, 0.11f, m.steel, 12);
            Tube("LegR", aFrame.transform, new Vector3(1.75f, baseY, aBase), topR, 0.11f, m.steel, 12);
            Box("Crossbar", aFrame.transform, new Vector3(2.75f, 0.28f, 0.28f), m.steel, (topL + topR) * 0.5f + Vector3.up * 0.1f, default, 0.12f);
            foreach (int side in new[] { -1, 1 })
            {
                Box("Foot", aFrame.transform, new Vector3(0.4f, 0.12f, 0.5f), m.steel, new Vector3(side * 1.75f, baseY + 0.06f, aBase), default, 0.1f);
                Tube("Ram", aFrame.transform, new Vector3(side * 1.7f, baseY + 0.1f, aBase + 1.3f), Vector3.Lerp(new Vector3(side * 1.75f, baseY, aBase), side < 0 ? topL : topR, 0.45f), 0.05f, m.chrome, 10);
                Cyl("Floodlight", aFrame.transform, 0.1f, 0.13f, 0.16f, m.black, (side < 0 ? topL : topR) + new Vector3(0f, 0.28f, 0.15f), new Vector3(70f, 0f, 0f), 12, true);
            }
            var blockPos = (topL + topR) * 0.5f - Vector3.up * 0.25f;
            Cyl("Sheave", aFrame.transform, 0.2f, 0.2f, 0.08f, m.metalDark, blockPos, new Vector3(0f, 0f, 90f), 20, true);
            Tube("Cable", aFrame.transform, blockPos, blockPos - Vector3.up * 1.4f, 0.012f, m.metalDark, 6);
            MeshObj("Hook", aFrame.transform, Persist(MeshFactory.Torus(0.1f, 0.02f, 24, 8, 270f)), m.buoyYellow, blockPos - Vector3.up * 1.5f, new Vector3(90f, 0f, 0f));
            AddBoxCollider(aFrame, new Vector3(3.8f, 3.6f, 1.6f), new Vector3(0f, baseY + 1.8f, aft + 0.3f));

            // ---------------- winch with yellow cable
            float wz = aft + 3.0f;
            float wy = DeckY(wz);
            var winch = Obj("Winch", fit, new Vector3(0f, wy, wz));
            Box("Base", winch.transform, new Vector3(1.4f, 0.25f, 0.8f), m.steel, new Vector3(0f, 0.12f, 0f), default, 0.08f);
            Box("FrameL", winch.transform, new Vector3(0.08f, 0.8f, 0.7f), m.steel, new Vector3(-0.55f, 0.6f, 0f), default, 0.1f);
            Box("FrameR", winch.transform, new Vector3(0.08f, 0.8f, 0.7f), m.steel, new Vector3(0.55f, 0.6f, 0f), default, 0.1f);
            Cyl("Drum", winch.transform, 0.2f, 0.2f, 1.0f, m.steel, new Vector3(0f, 0.65f, 0f), new Vector3(0f, 0f, 90f), 24, true);
            Cyl("CableWrap", winch.transform, 0.32f, 0.32f, 0.82f, resRope, new Vector3(0f, 0.65f, 0f), new Vector3(0f, 0f, 90f), 28, true);
            Cyl("FlangeL", winch.transform, 0.42f, 0.42f, 0.04f, m.steel, new Vector3(-0.45f, 0.65f, 0f), new Vector3(0f, 0f, 90f), 28, true);
            Cyl("FlangeR", winch.transform, 0.42f, 0.42f, 0.04f, m.steel, new Vector3(0.45f, 0.65f, 0f), new Vector3(0f, 0f, 90f), 28, true);
            Cyl("Motor", winch.transform, 0.2f, 0.2f, 0.4f, m.navy, new Vector3(0.78f, 0.65f, 0f), new Vector3(0f, 0f, 90f), 20, true);
            Tube("CableRun", winch.transform, new Vector3(0f, 0.95f, -0.2f), blockPos - new Vector3(0f, wy, wz), 0.012f, resRope, 6);

            // ---------------- nets with floats, ROV, tanks, cases
            var nets = Obj("NetPile", fit, new Vector3(-1.05f, DeckY(aft + 2.0f), aft + 2.0f));
            MeshObj("Net", nets.transform, Persist(MeshFactory.Rock(311, 0.8f, 3, 0.35f, 0.55f)), resNet, new Vector3(0f, 0.3f, 0f), default, new Vector3(1.1f, 1f, 1.2f));
            var floatMesh = Persist(MeshFactory.RoundedBox(new Vector3(0.22f, 0.22f, 0.22f), 1f, 12));
            for (int f = 0; f < 7; f++)
            {
                float a = f / 7f * Mathf.PI * 2f;
                MeshObj("Float", nets.transform, floatMesh, m.orange, new Vector3(Mathf.Cos(a) * 0.45f, 0.62f + Mathf.Sin(a * 2f) * 0.06f, Mathf.Sin(a) * 0.5f));
            }

            var rov = Obj("ROV", fit, new Vector3(1.05f, DeckY(aft + 2.1f), aft + 2.1f), new Vector3(0f, 15f, 0f));
            Box("Cradle", rov.transform, new Vector3(1.0f, 0.12f, 1.2f), m.metalDark, new Vector3(0f, 0.06f, 0f), default, 0.1f);
            Box("Body", rov.transform, new Vector3(0.8f, 0.45f, 1.05f), resRov, new Vector3(0f, 0.45f, 0f), default, 0.35f);
            Box("Skid", rov.transform, new Vector3(0.9f, 0.08f, 1.1f), m.black, new Vector3(0f, 0.2f, 0f), default, 0.3f);
            foreach (int s in new[] { -1, 1 })
            {
                Cyl("Thruster", rov.transform, 0.1f, 0.1f, 0.3f, m.black, new Vector3(s * 0.5f, 0.45f, -0.25f), new Vector3(90f, 0f, 0f), 16, true);
                Tube("FrameBar", rov.transform, new Vector3(s * 0.45f, 0.2f, -0.55f), new Vector3(s * 0.45f, 0.7f, 0.55f), 0.025f, m.black, 8);
            }
            MeshObj("CameraDome", rov.transform, Persist(MeshFactory.RoundedBox(new Vector3(0.22f, 0.22f, 0.22f), 1f, 16)), m.glass, new Vector3(0f, 0.45f, 0.55f), default, null, false);
            Cyl("Light_L", rov.transform, 0.05f, 0.05f, 0.08f, m.lampWhite, new Vector3(-0.25f, 0.55f, 0.53f), new Vector3(90f, 0f, 0f), 12, true);
            Cyl("Light_R", rov.transform, 0.05f, 0.05f, 0.08f, m.lampWhite, new Vector3(0.25f, 0.55f, 0.53f), new Vector3(90f, 0f, 0f), 12, true);
            MeshObj("Tether", rov.transform, Persist(MeshFactory.Torus(0.28f, 0.03f, 32, 8)), resRope, new Vector3(0f, 0.72f, -0.15f));

            float tz = cabBack - 0.55f;
            var rack = Obj("DiveTanks", fit, new Vector3(-1.45f, DeckY(tz), tz));
            Box("Rack", rack.transform, new Vector3(0.3f, 0.8f, 0.9f), m.steel, new Vector3(-0.12f, 0.4f, 0f), default, 0.1f);
            for (int i = 0; i < 3; i++)
            {
                Cyl("Tank", rack.transform, 0.09f, 0.09f, 0.75f, resTank, new Vector3(0.05f, 0.02f, -0.28f + i * 0.28f), default, 16);
                Cyl("Valve", rack.transform, 0.03f, 0.03f, 0.1f, m.chrome, new Vector3(0.05f, 0.77f, -0.28f + i * 0.28f), default, 8);
            }

            var cases = Obj("EquipmentCases", fit, new Vector3(0.5f, DeckY(tz - 0.6f), tz - 0.6f));
            var caseMats = new[] { resCase, resCaseGrey, resCase, resOrangeCase, resCaseGrey };
            var casePos = new[] { new Vector3(0f, 0.2f, 0f), new Vector3(0.62f, 0.2f, 0.05f), new Vector3(0.3f, 0.58f, 0.02f), new Vector3(-0.55f, 0.15f, -0.5f), new Vector3(0.9f, 0.55f, -0.05f) };
            var caseSize = new[] { new Vector3(0.6f, 0.4f, 0.45f), new Vector3(0.55f, 0.4f, 0.45f), new Vector3(0.7f, 0.36f, 0.42f), new Vector3(0.5f, 0.3f, 0.35f), new Vector3(0.45f, 0.3f, 0.4f) };
            for (int i = 0; i < caseMats.Length; i++)
            {
                var cs = Box("Case", cases.transform, caseSize[i], caseMats[i], casePos[i], new Vector3(0f, i * 7f - 10f, 0f), 0.15f);
                Box("Latch", cs.transform, new Vector3(0.08f, 0.05f, 0.02f), m.metalDark, new Vector3(-caseSize[i].x * 0.25f, 0.05f, caseSize[i].z * 0.5f), default, 0.3f);
                Box("Latch", cs.transform, new Vector3(0.08f, 0.05f, 0.02f), m.metalDark, new Vector3(caseSize[i].x * 0.25f, 0.05f, caseSize[i].z * 0.5f), default, 0.3f);
            }

            // ---------------- fishing rods in holders on the wheelhouse back
            for (int i = 0; i < 3; i++)
            {
                float x = 0.75f + i * 0.22f;
                var holder = new Vector3(x, RoofY - 0.2f, cabBack - 0.08f);
                Cyl("RodHolder", fit, 0.035f, 0.035f, 0.35f, m.chrome, holder - Vector3.up * 0.2f, new Vector3(-12f, 0f, 0f), 10);
                var tip = holder + new Vector3(0.15f + i * 0.05f, 2.6f, -0.65f);
                Tube("Rod", fit, holder - Vector3.up * 0.3f, tip, 0.012f, m.black, 6);
                Cyl("Reel", fit, 0.06f, 0.06f, 0.06f, m.gold, holder + new Vector3(0f, 0.25f, -0.08f), new Vector3(0f, 0f, 90f), 14, true);
            }

            // ---------------- foredeck: windlass, cleats, anchor
            float fz = bow - 1.1f;
            Box("Windlass", fit, new Vector3(0.45f, 0.3f, 0.5f), m.metalDark, new Vector3(0f, DeckY(fz) + 0.15f, fz), default, 0.25f);
            Cyl("Gypsy", fit, 0.12f, 0.12f, 0.6f, m.steel, new Vector3(0f, DeckY(fz) + 0.3f, fz), new Vector3(0f, 0f, 90f), 16, true);
            Box("Anchor", fit, new Vector3(0.2f, 0.1f, 0.5f), m.steel, new Vector3(0f, DeckY(bow - 0.2f) + 0.02f, bow - 0.2f), new Vector3(-12f, 0f, 0f), 0.3f);
            foreach (int side in new[] { -1, 1 })
                Cyl("Cleat", fit, 0.05f, 0.06f, 0.08f, m.chrome, new Vector3(side * 0.6f, DeckY(fz - 0.5f), fz - 0.5f), default, 10);

            // ---------------- roof: navy trim, mast, radar dome, beacon, floodlights
            float ry = RoofY + 0.12f;
            float zMid = (cabBack + cabFront) * 0.5f;
            Box("RoofTrim", fit, new Vector3(3.2f, 0.06f, cabFront - cabBack + 0.6f), m.navy, new Vector3(0f, RoofY + 0.03f, zMid + 0.12f), default, 0.05f);
            var mast = Obj("Mast", fit, new Vector3(0f, ry, cabBack + 0.5f));
            Tube("Pole", mast.transform, Vector3.zero, new Vector3(0f, 2.6f, -0.2f), 0.07f, m.white, 12);
            Box("Crossbar", mast.transform, new Vector3(1.4f, 0.08f, 0.12f), m.white, new Vector3(0f, 1.9f, -0.15f), default, 0.3f);
            Box("Platform", mast.transform, new Vector3(0.5f, 0.06f, 0.4f), m.white, new Vector3(0f, 1.2f, -0.1f), default, 0.2f);
            Cyl("Beacon", mast.transform, 0.07f, 0.07f, 0.15f, m.orange, new Vector3(0f, 2.62f, -0.2f), default, 12);
            Tube("Whip_L", mast.transform, new Vector3(-0.65f, 1.9f, -0.15f), new Vector3(-0.7f, 4.4f, -0.25f), 0.012f, m.white, 6);
            Tube("Whip_R", mast.transform, new Vector3(0.65f, 1.9f, -0.15f), new Vector3(0.7f, 3.8f, -0.25f), 0.012f, m.black, 6);
            Cyl("DomePedestal", fit, 0.18f, 0.16f, 0.3f, m.white, new Vector3(0.7f, ry, zMid + 0.2f), default, 20);
            MeshObj("RadarDome", fit, Persist(MeshFactory.RoundedBox(new Vector3(1.0f, 0.42f, 1.0f), 0.75f, 20)), m.white, new Vector3(0.7f, ry + 0.48f, zMid + 0.2f));
            foreach (var p in new[] { new Vector3(-1.4f, ry + 0.05f, cabFront + 0.1f), new Vector3(1.4f, ry + 0.05f, cabFront + 0.1f), new Vector3(-1.4f, ry + 0.05f, cabBack + 0.05f), new Vector3(1.4f, ry + 0.05f, cabBack + 0.05f) })
            {
                bool front = p.z > zMid;
                var fl = Obj("Floodlight", fit, p, new Vector3(front ? 10f : 170f, 0f, 0f));
                Box("Housing", fl.transform, new Vector3(0.22f, 0.18f, 0.12f), m.black, new Vector3(0f, 0.12f, 0f), default, 0.2f);
                Box("Lens", fl.transform, new Vector3(0.18f, 0.14f, 0.02f), m.lampOff, new Vector3(0f, 0.12f, 0.065f), default, 0.2f);
                Tube("Bracket", fl.transform, Vector3.zero, new Vector3(0f, 0.08f, 0f), 0.02f, m.metalDark, 6);
            }
        }
    }
}
