using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace OceanExplorer.Module4
{
    // Règle de mesure en bois. On pose le poisson dessus (socket) : son museau se cale contre la butée,
    // la ligne rouge se place à la taille minimum de l'espèce et le panneau affiche la taille.
    public class M4_MeasuringBoard : MonoBehaviour
    {
        public M4_FishSocket socket;
        public Transform fishAttach;            // point d'attache du socket, déplacé selon la taille du poisson
        public Transform redLine;               // Ligne_Rouge
        public TMP_Text sizeText;               // « 27 cm »
        public TMP_Text minText;                // « minimum 23 cm »

        [Header("Géométrie (repère de la règle)")]
        public Vector3 zero = new Vector3(-0.30f, 0.62f, 0f);   // le 0 de la règle, contre la butée

        [Header("Affichage")]
        public float measureTime = 0.8f;        // la ligne glisse et la taille s'affiche pendant ce temps
        public Color okColor = new Color(0.16f, 0.42f, 0.25f);
        public Color smallColor = new Color(0.72f, 0.18f, 0.12f);
        public Color neutralColor = new Color(0.28f, 0.17f, 0.09f);

        Coroutine running;

        void OnEnable()
        {
            socket.hoverEntered.AddListener(OnHover);
            socket.selectEntered.AddListener(OnPlaced);
            socket.selectExited.AddListener(OnTaken);
        }

        void OnDisable()
        {
            socket.hoverEntered.RemoveListener(OnHover);
            socket.selectEntered.RemoveListener(OnPlaced);
            socket.selectExited.RemoveListener(OnTaken);
        }

        void Start() { ShowEmpty(); }

        void OnHover(HoverEnterEventArgs args)
        {
            if (!socket.hasSelection) Align(args.interactableObject.transform.GetComponent<M4_LandedFish>());
        }

        // Le poisson est couché sur le côté, museau contre la butée
        void Align(M4_LandedFish fish)
        {
            if (fish == null) return;
            fishAttach.localPosition = zero + new Vector3(fish.NoseOffset, fish.HalfThickness + 0.002f, 0f);
            fishAttach.localRotation = Quaternion.LookRotation(Vector3.left, Vector3.forward);
        }

        void OnPlaced(SelectEnterEventArgs args)
        {
            M4_LandedFish fish = args.interactableObject.transform.GetComponent<M4_LandedFish>();
            if (fish == null) return;
            Align(fish);
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Measure(fish));
        }

        void OnTaken(SelectExitEventArgs args)
        {
            if (running != null) StopCoroutine(running);
            running = null;
            if (isActiveAndEnabled) ShowEmpty();
        }

        IEnumerator Measure(M4_LandedFish fish)
        {
            M4_FishSpecies sp = fish.Species;
            float size = sp.Length, min = sp.legalMinimum;

            redLine.gameObject.SetActive(true);
            sizeText.color = neutralColor;
            sizeText.fontSize = bigSize;
            minText.text = sp.speciesName + " : minimum " + Cm(min) + " cm";

            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / measureTime;
                float k = Mathf.SmoothStep(0f, 1f, t);
                redLine.localPosition = zero + Vector3.right * (min * k);
                sizeText.text = Cm(size * k) + " cm";
                yield return null;
            }

            sizeText.text = Cm(size) + " cm";
            sizeText.color = sp.IsLegal ? okColor : smallColor;
            fish.SetMeasured();
            if (M4_GuideNPC.Instance != null) M4_GuideNPC.Instance.FishMeasured(sp.IsLegal);
            running = null;
        }

        float bigSize;
        void Awake() { bigSize = sizeText.fontSize; }

        void ShowEmpty()
        {
            redLine.gameObject.SetActive(false);
            sizeText.color = neutralColor;
            sizeText.fontSize = bigSize * 0.5f;
            sizeText.text = "Pose ton poisson ici";
            minText.text = "museau contre la butée";
        }

        static int Cm(float meters) { return Mathf.RoundToInt(meters * 100f); }
    }
}
