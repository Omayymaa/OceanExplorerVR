using UnityEngine;
using UnityEngine.InputSystem;

namespace OceanExplorer.Module4
{
    // Vue à la première personne du pêcheur (souris)
    public class FirstPersonFisherman : MonoBehaviour
    {
        [SerializeField] private Transform cameraPivot;   // BoatCamera (enfant du pêcheur)
        [SerializeField] private float sensitivity = 0.1f;
        [SerializeField] private float minPitch = -60f;   // regarder vers le bas
        [SerializeField] private float maxPitch = 70f;    // regarder vers le haut

        private float pitch;

        void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Update()
        {
            if (Mouse.current == null) return;

            Vector2 delta = Mouse.current.delta.ReadValue() * sensitivity;

            // Gauche / droite : tout le pêcheur tourne
            transform.Rotate(0f, delta.x, 0f);

            // Haut / bas : seulement la caméra, avec une limite
            pitch = Mathf.Clamp(pitch - delta.y, minPitch, maxPitch);
            cameraPivot.localEulerAngles = new Vector3(pitch, 0f, 0f);

            // Échap : libérer la souris
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
    }
}