using System.Collections.Generic;
using UnityEngine;

namespace OceanExplorer
{
    public enum RadarTargetKind { Buoy, Vessel, Rock, Landmark }

    /// <summary>Anything that shows up on the radar / chart plotter.</summary>
    public class RadarTarget : MonoBehaviour
    {
        public static readonly List<RadarTarget> All = new List<RadarTarget>();
        public string label = "Cible";
        public RadarTargetKind kind = RadarTargetKind.Buoy;
        public Color chartColor = Color.white;
        public bool showOnChart = true;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);
    }
}
