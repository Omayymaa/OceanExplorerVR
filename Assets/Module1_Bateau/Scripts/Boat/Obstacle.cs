using UnityEngine;

namespace OceanExplorer
{
    /// <summary>Obstacle est un composant personnalisé
    /// qu'on ajoute aux objets de la scène pour leur attribuer des caractéristiques,
    /// notamment leur dureté. Cette dureté est utilisée par BoatDamage pour adapter les dégâts du bateau selon la nature de l'obstacle.</summary>
    public class Obstacle : MonoBehaviour
    {
        public string displayName = "Obstacle";
        [Tooltip("1 = rock / quay, 0.3 = soft buoy fender.")]
        public float hardness = 1f;
    }
}
