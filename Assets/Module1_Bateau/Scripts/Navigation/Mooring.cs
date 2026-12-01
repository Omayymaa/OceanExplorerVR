using UnityEngine;

namespace OceanExplorer
{
    /// <summary>Keeps a floating buoy on station with a horizontal spring (mooring chain).</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Mooring : MonoBehaviour
    {
        public Vector3 anchor;
        public float stiffness = 600f;
        public float damping = 250f;
        public float uprightTorque = 900f;
        Rigidbody rb;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            if (anchor == Vector3.zero) anchor = transform.position;
        }

        void FixedUpdate()
        {
            Vector3 d = anchor - rb.position;
            d.y = 0f;
            Vector3 v = rb.linearVelocity;
            v.y = 0f;
            rb.AddForce(d * stiffness - v * damping, ForceMode.Force);
            // Ballast keeps the buoy upright
            Vector3 axis = Vector3.Cross(transform.up, Vector3.up);
            rb.AddTorque(axis * uprightTorque - rb.angularVelocity * uprightTorque * 0.15f, ForceMode.Force);
        }
    }
}
