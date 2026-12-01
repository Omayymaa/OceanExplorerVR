using System;
using UnityEngine;

namespace OceanExplorer.EditorTools
{
    /// <summary>
    /// Quantités d'objets naturels placés par SimulatorSceneBuilder.ScatterNature().
    /// Menu : Ocean Explorer > Réglages de la nature. Appliqué à la prochaine construction de la scène.
    /// </summary>
    public class NatureScatterSettings : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            [Tooltip("Dossier du modèle dans ThirdParty/PolyHaven/Models")] public string model;
            [Min(0), Tooltip("Nombre d'objets placés")] public int quantity;

            public Entry(string model, int quantity)
            {
                this.model = model;
                this.quantity = quantity;
            }
        }

        [Header("Rochers (collines et îlots)")]
        public Entry[] rocks =
        {
            new Entry("rock_07", 6),
            new Entry("rock_09", 6),
            new Entry("boulder_01", 8),
            new Entry("rock_09", 6),
            new Entry("rock_07", 7),
            new Entry("rock_09", 7),
            new Entry("stone_01", 7),
        };

        [Header("Rochers côtiers (avec collision)")]
        public Entry[] coastalRocks =
        {
            new Entry("rock_07", 10),
            new Entry("rock_09", 10),
            new Entry("boulder_01", 10),
            new Entry("rock_07", 10),
        };

        [Header("Arbustes")]
        public Entry[] shrubs =
        {
            new Entry("shrub_02", 14),
            new Entry("shrub_04", 15),
            new Entry("fern_02", 7),
        };

        [Header("Fleurs")]
        public Entry[] flowers =
        {
            new Entry("flower_gazania", 12),
            new Entry("dandelion_01", 12),
            new Entry("shrub_sorrel_01", 10),
        };

        [Header("Arbustes isolés (terrain peu pentu, en hauteur)")]
        public Entry[] trees =
        {
            new Entry("shrub_04", 5),
            new Entry("shrub_02", 3),
        };
    }
}
