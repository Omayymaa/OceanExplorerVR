using UnityEngine;
using UnityEngine.InputSystem;

namespace OceanExplorer.Module4
{
    // Test sans casque : la touche T téléporte le joueur d'une ancre à l'autre.
    // (Avec un vrai casque, on utilise le joystick et l'arc de téléportation.)
    // À placer sur XR Origin (XR Rig).
    public class M4_TeleportKeys : MonoBehaviour
    {
        public Transform[] anchors;   // Ancre_Avant, Ancre_Arriere
        int index = -1;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.tKey.wasPressedThisFrame) return;
            if (anchors == null || anchors.Length == 0) return;

            index = (index + 1) % anchors.Length;
            Transform a = anchors[index];

            // Transformation : le joueur prend la position et la direction de l'ancre
            transform.position = a.position;
            transform.rotation = Quaternion.Euler(0f, a.eulerAngles.y, 0f);
        }
    }
}