using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OceanExplorer.Module2
{
    // Petit relais pour un bouton du quiz : prévient M2_Quiz quand le rayon d'une manette (XRI UI)
    // entre sur le bouton ou en sort. Les clics passent par le composant Button du même objet.
    public class M2_QuizButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action onEnter;   // Appelé quand la manette survole le bouton
        public Action onExit;    // Appelé quand la manette quitte le bouton

        public void OnPointerEnter(PointerEventData eventData) { if (onEnter != null) onEnter(); }
        public void OnPointerExit(PointerEventData eventData) { if (onExit != null) onExit(); }
    }
}