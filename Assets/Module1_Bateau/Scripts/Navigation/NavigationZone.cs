using System.Collections.Generic;
using UnityEngine;

namespace OceanExplorer
{
    public enum ZoneType { Harbour, SpeedLimit, MarineReserve, Shallows, Restricted, Dock }

    /// <summary>
    /// Trigger volume with navigation rules (speed limits, protected areas, shallows, docking).
    /// Detects the player boat through its rigidbody and counts overlapping colliders so a
    /// multi-collider hull only fires one enter / exit.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class NavigationZone : MonoBehaviour
    {
        public static readonly List<NavigationZone> All = new List<NavigationZone>();

        public string zoneId = "zone";
        public string displayName = "Zone";
        public ZoneType type = ZoneType.SpeedLimit;
        [Tooltip("0 = no limit")]
        public float speedLimitKnots = 0f;
        public Color chartColor = new Color(1f, 0.85f, 0.2f, 0.25f);
        public int penaltyPerSecond = 2;

        public bool PlayerInside => inside.Count > 0;
        public float TimeInside { get; private set; }
        public float OverSpeedTime { get; private set; }
        public bool OverSpeed { get; private set; }

        readonly HashSet<Collider> inside = new HashSet<Collider>();
        float penaltyAccumulator;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        static bool IsPlayer(Collider other) =>
            other.attachedRigidbody != null && BoatController.Player != null && other.attachedRigidbody == BoatController.Player.Body;

        void OnTriggerEnter(Collider other)
        {
            if (!IsPlayer(other)) return;
            bool wasEmpty = inside.Count == 0;
            inside.Add(other);
            if (wasEmpty)
            {
                TimeInside = 0f;
                OverSpeedTime = 0f;
                SimEvents.RaiseZoneEntered(this);
                string limit = speedLimitKnots > 0f ? $" — vitesse max {speedLimitKnots:0} nœuds" : "";
                SimEvents.Notify($"Entrée : {displayName}{limit}", new Color(1f, 0.82f, 0.3f));
            }
        }

        void OnTriggerExit(Collider other)
        {
            if (!inside.Remove(other) || inside.Count > 0) return;
            OverSpeed = false;
            SimEvents.RaiseZoneExited(this);
            if (type != ZoneType.Dock) SimEvents.Notify($"Sortie : {displayName}");
        }

        void Update()
        {
            inside.RemoveWhere(c => c == null || !c.enabled);
            if (!PlayerInside) return;
            TimeInside += Time.deltaTime;
            var boat = BoatController.Player;
            OverSpeed = speedLimitKnots > 0f && boat != null && boat.SpeedKnots > speedLimitKnots + 0.5f;
            if (OverSpeed)
            {
                OverSpeedTime += Time.deltaTime;
                penaltyAccumulator += penaltyPerSecond * Time.deltaTime;
                if (penaltyAccumulator >= 1f)
                {
                    int p = Mathf.FloorToInt(penaltyAccumulator);
                    penaltyAccumulator -= p;
                    SimEvents.RaisePenalty(p);
                }
            }
        }

        void OnDrawGizmos()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            var c = chartColor;
            c.a = 0.15f;
            Gizmos.color = c;
            Gizmos.DrawCube(box.center, box.size);
            c.a = 0.8f;
            Gizmos.color = c;
            Gizmos.DrawWireCube(box.center, box.size);
        }
    }
}
