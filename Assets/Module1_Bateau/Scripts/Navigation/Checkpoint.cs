using UnityEngine;

namespace OceanExplorer
{
    /// <summary>
    /// Navigation gate (trigger between two buoys). Raises SimEvents.CheckpointReached when the
    /// player boat crosses it. The mission decides whether it was the expected one.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class Checkpoint : MonoBehaviour
    {
        public string checkpointId = "cp";
        public string displayName = "Point de passage";
        public bool Reached { get; private set; }
        public float lastReachedTime = -100f;

        void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        public void ResetState() => Reached = false;

        void OnTriggerEnter(Collider other)
        {
            if (other.attachedRigidbody == null || BoatController.Player == null || other.attachedRigidbody != BoatController.Player.Body) return;
            if (Time.time - lastReachedTime < 2f) return;
            lastReachedTime = Time.time;
            Reached = true;
            SimEvents.RaiseCheckpoint(this);
        }

        void OnDrawGizmos()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.2f, 1f, 0.6f, 0.25f);
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = new Color(0.2f, 1f, 0.6f, 0.9f);
            Gizmos.DrawWireCube(box.center, box.size);
        }
    }
}
