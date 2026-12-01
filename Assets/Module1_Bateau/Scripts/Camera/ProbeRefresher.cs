using UnityEngine;

namespace OceanExplorer
{
    /// <summary>Re-renders a realtime reflection probe at a low rate (cabin probe that travels with the boat).</summary>
    [RequireComponent(typeof(ReflectionProbe))]
    public class ProbeRefresher : MonoBehaviour
    {
        public float interval = 1.5f;
        ReflectionProbe probe;
        float timer;

        void Awake() => probe = GetComponent<ReflectionProbe>();

        void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = interval;
            probe.RenderProbe();
        }
    }
}
