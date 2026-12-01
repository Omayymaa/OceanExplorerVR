using System;
using UnityEngine;

namespace OceanExplorer
{
    public struct ImpactInfo
    {
        public float relativeSpeed;
        public float damage;
        public Vector3 point;
        public GameObject other;
        public string otherName;
        public bool severe;
    }

    /// <summary>Static event hub that decouples physics, mission, agents and UI.</summary>
    public static class SimEvents
    {
        public static event Action<ImpactInfo> Impact;
        public static event Action<NavigationZone> ZoneEntered;
        public static event Action<NavigationZone> ZoneExited;
        public static event Action<Checkpoint> CheckpointReached;
        public static event Action<string, Color> Notification;
        public static event Action<int> Penalty;

        public static void RaiseImpact(ImpactInfo info) => Impact?.Invoke(info);
        public static void RaiseZoneEntered(NavigationZone z) => ZoneEntered?.Invoke(z);
        public static void RaiseZoneExited(NavigationZone z) => ZoneExited?.Invoke(z);
        public static void RaiseCheckpoint(Checkpoint c) => CheckpointReached?.Invoke(c);
        public static void Notify(string message, Color color) => Notification?.Invoke(message, color);
        public static void Notify(string message) => Notification?.Invoke(message, new Color(0.45f, 0.85f, 1f));
        public static void RaisePenalty(int points) => Penalty?.Invoke(points);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Impact = null;
            ZoneEntered = null;
            ZoneExited = null;
            CheckpointReached = null;
            Notification = null;
            Penalty = null;
        }
    }
}
