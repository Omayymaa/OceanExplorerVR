using UnityEngine;

namespace OceanExplorer.Module4
{
    // Un déchet qu'on peut remonter à la place d'un poisson
    [System.Serializable]
    public class M4_TrashOption
    {
        public string displayName = "Bouteille en plastique";
        public GameObject prefab;
        public float scale = 1f;
        [TextArea] public string fact = "Elle met environ 450 ans à se dégrader dans l'océan.";
    }

    // Lien avec le module Pollution : parfois, l'hameçon accroche un déchet
    public class M4_TrashCatcher : MonoBehaviour
    {
        public static M4_TrashCatcher Instance { get; private set; }

        public M4_TrashOption[] trashItems;

        [Header("Fréquence (déchet rare)")]
        public float trashInterval = 12f;                  // toutes les 12 s d'attente...
        [Range(0f, 1f)] public float trashChance = 0.1f;   // ... 10 % de chance d'accrocher un déchet

        public int TrashCollected { get; private set; }

        void Awake()
        {
            Instance = this;
        }

        public M4_TrashOption PickRandom()
        {
            if (trashItems == null || trashItems.Length == 0) return null;
            return trashItems[Random.Range(0, trashItems.Length)];
        }

        // Appelé quand le déchet est remonté sur le bateau
        public void Collected(M4_TrashOption trash)
        {
            TrashCollected++;
            M4_SoundManager.Play(M4_Sound.Trash);
            M4_PecheManager.Instance.ShowMessage(
                "Déchet remonté : " + trash.displayName + ". " + trash.fact +
                "\nDéchets retirés de la mer : " + TrashCollected + "   |   Gâchette pour relancer");
        }
    }
}