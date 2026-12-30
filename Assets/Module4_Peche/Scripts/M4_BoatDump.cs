using System.Text;
using UnityEngine;

namespace OceanExplorer.Module4
{
    // Outil : écrit dans la Console la position et la taille de toutes les pièces du bateau
    public class M4_BoatDump : MonoBehaviour
    {
        [ContextMenu("Afficher les mesures du bateau")]
        void Dump()
        {
            StringBuilder sb = new StringBuilder("MESURES BATEAU\n");
            foreach (Transform t in transform)
            {
                MeshFilter mf = t.GetComponent<MeshFilter>();
                string mesh = mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "-";
                sb.AppendLine(t.name + " | pos " + t.localPosition.ToString("F3") +
                              " | rot " + t.localEulerAngles.ToString("F1") +
                              " | scale " + t.localScale.ToString("F3") + " | mesh " + mesh);
            }
            Debug.Log(sb.ToString());
        }
    }
}