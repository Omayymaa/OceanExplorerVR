using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OceanExplorer
{
    /// <summary>Gimballed magnetic compass: the card stays level and north-aligned with a damped swing.</summary>
    public class CompassCard : MonoBehaviour
    {
        public Transform card;
        public RectTransform face;
        public float damping = 2.5f;
        float yaw;
        float yawVel;

        void Start()
        {
            if (face != null) BuildFace();
        }

        void BuildFace()
        {
            float r = face.rect.width * 0.5f;
            UIKit.Image(face, "Disc", UIKit.Circle(256, 2f), new Color(0.06f, 0.07f, 0.08f)).rectTransform.Stretch();
            for (int i = 0; i < 72; i++)
            {
                float a = i * 5f;
                bool major = i % 6 == 0;
                var tick = UIKit.Image(face, "Tick", null, new Color(0.95f, 0.95f, 0.9f, major ? 1f : 0.6f));
                tick.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(major ? 3f : 1.5f, r * (major ? 0.16f : 0.09f)));
                tick.rectTransform.localEulerAngles = new Vector3(0f, 0f, -a);
                tick.rectTransform.anchoredPosition = Quaternion.Euler(0f, 0f, -a) * new Vector3(0f, r * 0.97f, 0f);
            }
            string[] labels = { "N", "NE", "E", "SE", "S", "SO", "O", "NO" };
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f;
                bool cardinal = i % 2 == 0;
                var t = UIKit.Text(face, labels[i], labels[i], r * (cardinal ? 0.24f : 0.14f), i == 0 ? new Color(1f, 0.3f, 0.25f) : Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                t.rectTransform.sizeDelta = new Vector2(r * 0.5f, r * 0.3f);
                t.rectTransform.anchoredPosition = Quaternion.Euler(0f, 0f, -a) * new Vector3(0f, r * 0.62f, 0f);
                t.rectTransform.localEulerAngles = new Vector3(0f, 0f, -a);
            }
        }

        void LateUpdate()
        {
            if (card == null) return;
            // The card is north-seeking: its world yaw stays 0 with a little lag/overshoot
            float target = 0f;
            float boatYaw = transform.eulerAngles.y;
            float rel = Mathf.DeltaAngle(boatYaw, target);
            yaw = Mathf.SmoothDampAngle(yaw, rel, ref yawVel, 1f / damping);
            card.rotation = Quaternion.Euler(0f, boatYaw + yaw, 0f);
        }
    }
}
