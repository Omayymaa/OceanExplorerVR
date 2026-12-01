using System.Collections.Generic;
using UnityEngine;

namespace OceanExplorer
{
    /// <summary>Builds the two crew members (captain/supervisor and pilot/driver) from smooth procedural shapes.</summary>
    public static class HumanoidFactory
    {
        public struct Style
        {
            public Material skin, top, bottom, shoes, hair, accent, accentGold, white, dark, eyes;
            public bool captainCap, beard, epaulettes, lifeVest, headset, ponytail;
            public float height; // scale factor
        }

        static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        static Mesh Shape(Vector3 size, float roundness)
        {
            string key = $"{size.x:0.000}_{size.y:0.000}_{size.z:0.000}_{roundness:0.00}";
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = MeshFactory.RoundedBox(size, roundness, 16);
            m.name = "Body_" + key;
            Cache[key] = m;
            return m;
        }

        static Transform Bone(string name, Transform parent, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        static Renderer Part(string name, Transform parent, Vector3 size, float roundness, Material mat, Vector3 pos, Vector3 euler = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.AddComponent<MeshFilter>().sharedMesh = Shape(size, roundness);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return r;
        }

        public static HumanoidRig Build(string name, Transform parent, Style s, bool seated)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            var rig = root.gameObject.AddComponent<HumanoidRig>();
            var headRenderers = new List<Renderer>();

            // ---------------- skeleton (standing proportions, metres)
            rig.hips = Bone("Hips", root, new Vector3(0f, 0.95f, 0f));
            rig.spine = Bone("Spine", rig.hips, new Vector3(0f, 0.1f, 0f));
            rig.chest = Bone("Chest", rig.spine, new Vector3(0f, 0.2f, 0f));
            rig.neck = Bone("Neck", rig.chest, new Vector3(0f, 0.25f, 0f));
            rig.head = Bone("Head", rig.neck, new Vector3(0f, 0.08f, 0f));
            rig.jaw = Bone("Jaw", rig.head, new Vector3(0f, 0.04f, 0.03f));
            rig.leftUpperArm = Bone("UpperArm_L", rig.chest, new Vector3(-0.2f, 0.2f, 0f));
            rig.leftLowerArm = Bone("LowerArm_L", rig.leftUpperArm, new Vector3(0f, -0.28f, 0f));
            rig.leftHand = Bone("Hand_L", rig.leftLowerArm, new Vector3(0f, -0.26f, 0f));
            rig.rightUpperArm = Bone("UpperArm_R", rig.chest, new Vector3(0.2f, 0.2f, 0f));
            rig.rightLowerArm = Bone("LowerArm_R", rig.rightUpperArm, new Vector3(0f, -0.28f, 0f));
            rig.rightHand = Bone("Hand_R", rig.rightLowerArm, new Vector3(0f, -0.26f, 0f));
            rig.leftUpperLeg = Bone("UpperLeg_L", rig.hips, new Vector3(-0.1f, -0.05f, 0f));
            rig.leftLowerLeg = Bone("LowerLeg_L", rig.leftUpperLeg, new Vector3(0f, -0.43f, 0f));
            rig.leftFoot = Bone("Foot_L", rig.leftLowerLeg, new Vector3(0f, -0.42f, 0f));
            rig.rightUpperLeg = Bone("UpperLeg_R", rig.hips, new Vector3(0.1f, -0.05f, 0f));
            rig.rightLowerLeg = Bone("LowerLeg_R", rig.rightUpperLeg, new Vector3(0f, -0.43f, 0f));
            rig.rightFoot = Bone("Foot_R", rig.rightLowerLeg, new Vector3(0f, -0.42f, 0f));

            // ---------------- body
            Part("Pelvis", rig.hips, new Vector3(0.34f, 0.2f, 0.22f), 0.5f, s.bottom, new Vector3(0f, 0.02f, 0f));
            Part("Belt", rig.hips, new Vector3(0.335f, 0.045f, 0.215f), 0.35f, s.dark, new Vector3(0f, 0.1f, 0f));
            headRenderers.Add(Part("Abdomen", rig.spine, new Vector3(0.31f, 0.24f, 0.2f), 0.55f, s.top, new Vector3(0f, 0.1f, 0f)));
            headRenderers.Add(Part("Chest", rig.chest, new Vector3(0.4f, 0.3f, 0.235f), 0.5f, s.top, new Vector3(0f, 0.12f, 0f)));
            headRenderers.Add(Part("Neck", rig.neck, new Vector3(0.1f, 0.12f, 0.1f), 0.9f, s.skin, new Vector3(0f, 0.03f, 0f)));
            headRenderers.Add(Part("Head", rig.head, new Vector3(0.185f, 0.235f, 0.215f), 0.88f, s.skin, new Vector3(0f, 0.1f, 0.005f)));
            headRenderers.Add(Part("Chin", rig.jaw, new Vector3(0.14f, 0.07f, 0.12f), 0.8f, s.skin, new Vector3(0f, -0.005f, 0.015f)));
            headRenderers.Add(Part("Nose", rig.head, new Vector3(0.032f, 0.055f, 0.05f), 0.8f, s.skin, new Vector3(0f, 0.095f, 0.105f), new Vector3(-10f, 0f, 0f)));
            headRenderers.Add(Part("Ear_L", rig.head, new Vector3(0.025f, 0.06f, 0.04f), 0.8f, s.skin, new Vector3(-0.095f, 0.1f, 0f)));
            headRenderers.Add(Part("Ear_R", rig.head, new Vector3(0.025f, 0.06f, 0.04f), 0.8f, s.skin, new Vector3(0.095f, 0.1f, 0f)));
            for (int i = -1; i <= 1; i += 2)
            {
                headRenderers.Add(Part(i < 0 ? "Eye_L" : "Eye_R", rig.head, new Vector3(0.03f, 0.022f, 0.02f), 0.9f, s.white, new Vector3(0.04f * i, 0.12f, 0.098f)));
                headRenderers.Add(Part(i < 0 ? "Iris_L" : "Iris_R", rig.head, new Vector3(0.014f, 0.014f, 0.01f), 1f, s.eyes, new Vector3(0.04f * i, 0.12f, 0.108f)));
                headRenderers.Add(Part(i < 0 ? "Brow_L" : "Brow_R", rig.head, new Vector3(0.045f, 0.01f, 0.015f), 0.5f, s.hair, new Vector3(0.042f * i, 0.145f, 0.104f), new Vector3(0f, 0f, -8f * i)));
            }
            headRenderers.Add(Part("Mouth", rig.jaw, new Vector3(0.05f, 0.008f, 0.01f), 0.5f, s.dark, new Vector3(0f, 0.022f, 0.074f)));
            headRenderers.Add(Part("Hair", rig.head, new Vector3(0.198f, 0.13f, 0.225f), 0.85f, s.hair, new Vector3(0f, 0.175f, -0.012f)));
            headRenderers.Add(Part("HairBack", rig.head, new Vector3(0.19f, 0.15f, 0.08f), 0.85f, s.hair, new Vector3(0f, 0.1f, -0.085f)));

            // Arms
            foreach (bool left in new[] { true, false })
            {
                float side = left ? -1f : 1f;
                var ua = left ? rig.leftUpperArm : rig.rightUpperArm;
                var la = left ? rig.leftLowerArm : rig.rightLowerArm;
                var hand = left ? rig.leftHand : rig.rightHand;
                Part("Shoulder", ua, new Vector3(0.13f, 0.12f, 0.13f), 0.9f, s.top, new Vector3(0f, -0.02f, 0f));
                Part("UpperArm", ua, new Vector3(0.105f, 0.3f, 0.11f), 0.85f, s.top, new Vector3(0f, -0.14f, 0f));
                Part("LowerArm", la, new Vector3(0.088f, 0.26f, 0.09f), 0.85f, s.top, new Vector3(0f, -0.12f, 0f));
                Part("Cuff", la, new Vector3(0.082f, 0.03f, 0.085f), 0.6f, s.lifeVest ? s.dark : s.accentGold ?? s.top, new Vector3(0f, -0.235f, 0f));
                Part("Palm", hand, new Vector3(0.075f, 0.095f, 0.035f), 0.6f, s.skin, new Vector3(0f, -0.055f, 0.005f));
                Part("Fingers", hand, new Vector3(0.07f, 0.07f, 0.03f), 0.7f, s.skin, new Vector3(0f, -0.115f, 0.015f), new Vector3(25f, 0f, 0f));
                Part("Thumb", hand, new Vector3(0.025f, 0.06f, 0.025f), 0.85f, s.skin, new Vector3(-0.035f * side * -1f, -0.04f, 0.03f), new Vector3(20f, 0f, 25f * side));
            }

            // Legs
            foreach (bool left in new[] { true, false })
            {
                var ul = left ? rig.leftUpperLeg : rig.rightUpperLeg;
                var ll = left ? rig.leftLowerLeg : rig.rightLowerLeg;
                var foot = left ? rig.leftFoot : rig.rightFoot;
                Part("Thigh", ul, new Vector3(0.155f, 0.46f, 0.165f), 0.85f, s.bottom, new Vector3(0f, -0.2f, 0f));
                Part("Shin", ll, new Vector3(0.12f, 0.43f, 0.125f), 0.85f, s.bottom, new Vector3(0f, -0.2f, 0f));
                Part("Shoe", foot, new Vector3(0.105f, 0.085f, 0.27f), 0.45f, s.shoes, new Vector3(0f, -0.035f, 0.055f));
                Part("Sole", foot, new Vector3(0.11f, 0.02f, 0.275f), 0.3f, s.dark, new Vector3(0f, -0.075f, 0.055f));
            }

            // ---------------- accessories
            if (s.captainCap)
            {
                headRenderers.Add(Part("CapCrown", rig.head, new Vector3(0.235f, 0.075f, 0.25f), 0.55f, s.white, new Vector3(0f, 0.245f, -0.005f)));
                headRenderers.Add(Part("CapBand", rig.head, new Vector3(0.205f, 0.045f, 0.225f), 0.7f, s.accent, new Vector3(0f, 0.205f, 0f)));
                headRenderers.Add(Part("CapVisor", rig.head, new Vector3(0.17f, 0.014f, 0.075f), 0.4f, s.dark, new Vector3(0f, 0.192f, 0.115f), new Vector3(12f, 0f, 0f)));
                headRenderers.Add(Part("CapBadge", rig.head, new Vector3(0.04f, 0.03f, 0.01f), 0.6f, s.accentGold, new Vector3(0f, 0.215f, 0.115f)));
            }
            if (s.beard)
            {
                headRenderers.Add(Part("Beard", rig.jaw, new Vector3(0.16f, 0.085f, 0.11f), 0.7f, s.hair, new Vector3(0f, -0.015f, 0.025f)));
                headRenderers.Add(Part("Moustache", rig.head, new Vector3(0.07f, 0.018f, 0.02f), 0.6f, s.hair, new Vector3(0f, 0.065f, 0.105f)));
            }
            if (s.epaulettes)
            {
                Part("Epaulette_L", rig.chest, new Vector3(0.11f, 0.02f, 0.08f), 0.4f, s.accentGold, new Vector3(-0.15f, 0.27f, 0f));
                Part("Epaulette_R", rig.chest, new Vector3(0.11f, 0.02f, 0.08f), 0.4f, s.accentGold, new Vector3(0.15f, 0.27f, 0f));
                Part("Collar", rig.chest, new Vector3(0.13f, 0.06f, 0.05f), 0.6f, s.white, new Vector3(0f, 0.26f, 0.09f), new Vector3(-15f, 0f, 0f));
                Part("Buttons", rig.chest, new Vector3(0.02f, 0.2f, 0.01f), 0.6f, s.accentGold, new Vector3(0.03f, 0.1f, 0.12f));
            }
            if (s.lifeVest)
            {
                headRenderers.Add(Part("LifeVest", rig.chest, new Vector3(0.44f, 0.36f, 0.3f), 0.55f, s.accent, new Vector3(0f, 0.08f, 0.005f)));
                Part("VestStripe1", rig.chest, new Vector3(0.445f, 0.025f, 0.305f), 0.5f, s.white, new Vector3(0f, 0.02f, 0.005f));
                Part("VestStripe2", rig.chest, new Vector3(0.445f, 0.025f, 0.305f), 0.5f, s.white, new Vector3(0f, 0.15f, 0.005f));
                Part("VestCollar", rig.chest, new Vector3(0.3f, 0.07f, 0.22f), 0.8f, s.accent, new Vector3(0f, 0.26f, -0.02f));
            }
            if (s.headset)
            {
                headRenderers.Add(Part("HeadsetBand", rig.head, new Vector3(0.22f, 0.025f, 0.035f), 0.6f, s.dark, new Vector3(0f, 0.235f, 0f)));
                headRenderers.Add(Part("EarCup_L", rig.head, new Vector3(0.04f, 0.075f, 0.07f), 0.8f, s.dark, new Vector3(-0.105f, 0.11f, 0f)));
                headRenderers.Add(Part("EarCup_R", rig.head, new Vector3(0.04f, 0.075f, 0.07f), 0.8f, s.dark, new Vector3(0.105f, 0.11f, 0f)));
                headRenderers.Add(Part("MicBoom", rig.head, new Vector3(0.012f, 0.012f, 0.1f), 0.8f, s.dark, new Vector3(-0.09f, 0.06f, 0.06f), new Vector3(0f, -25f, 0f)));
                headRenderers.Add(Part("Mic", rig.head, new Vector3(0.025f, 0.02f, 0.025f), 0.9f, s.accent, new Vector3(-0.055f, 0.055f, 0.105f)));
            }
            if (s.ponytail)
            {
                headRenderers.Add(Part("Ponytail", rig.head, new Vector3(0.065f, 0.17f, 0.065f), 0.9f, s.hair, new Vector3(0f, 0.08f, -0.13f), new Vector3(-25f, 0f, 0f)));
                headRenderers.Add(Part("HairTie", rig.head, new Vector3(0.05f, 0.025f, 0.05f), 0.8f, s.accent, new Vector3(0f, 0.15f, -0.12f), new Vector3(-25f, 0f, 0f)));
            }

            // ---------------- pose
            if (seated)
            {
                // Leaning on a high helm bolster, feet on the footrest
                rig.hips.localPosition = new Vector3(0f, 0.75f, 0f);
                rig.leftUpperLeg.localRotation = Quaternion.Euler(-68f, -7f, 0f);
                rig.rightUpperLeg.localRotation = Quaternion.Euler(-68f, 7f, 0f);
                rig.leftLowerLeg.localRotation = Quaternion.Euler(55f, 0f, 0f);
                rig.rightLowerLeg.localRotation = Quaternion.Euler(55f, 0f, 0f);
                rig.leftFoot.localRotation = Quaternion.Euler(12f, 0f, 0f);
                rig.rightFoot.localRotation = Quaternion.Euler(12f, 0f, 0f);
                rig.spine.localRotation = Quaternion.Euler(7f, 0f, 0f);
            }
            else
            {
                rig.leftUpperLeg.localRotation = Quaternion.Euler(0f, 0f, -4f);
                rig.rightUpperLeg.localRotation = Quaternion.Euler(0f, 0f, 4f);
                rig.leftFoot.localRotation = Quaternion.Euler(0f, -8f, 0f);
                rig.rightFoot.localRotation = Quaternion.Euler(0f, 8f, 0f);
            }
            rig.leftUpperArm.localRotation = Quaternion.Euler(0f, 0f, -8f);
            rig.rightUpperArm.localRotation = Quaternion.Euler(0f, 0f, 8f);
            rig.leftLowerArm.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            rig.rightLowerArm.localRotation = Quaternion.Euler(-12f, 0f, 0f);

            if (s.height > 0f) root.localScale = Vector3.one * s.height;
            rig.headRenderers = headRenderers.ToArray();
            rig.CaptureRest();
            return rig;
        }
    }
}
