using UnityEngine;

namespace OceanExplorer
{
    /// <summary>Slowly rotating lighthouse lamp.</summary>
    public class Rotator : MonoBehaviour
    {
        public Vector3 degreesPerSecond = new Vector3(0f, 30f, 0f);
        void Update() => transform.Rotate(degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
