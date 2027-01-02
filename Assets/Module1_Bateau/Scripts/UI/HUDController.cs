using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OceanExplorer
{
    /// <summary>
    /// Screen-space HUD built at runtime: current order of the supervisor, subtitles of both agents,
    /// telemetry, mission progress, waypoint marker, notifications, control tooltip, menus.
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public class HUDController : MonoBehaviour
    {
        public static HUDController Instance { get; private set; }

        public BoatController boat;
        public BoatDamage damage;
        public Camera cam;

        RectTransform root, hudGroup;
        CanvasGroup hudCanvasGroup;
        // order card
        RectTransform orderCard;
        TextMeshProUGUI orderTitle, orderObjective, orderStep;
        Image orderAccent;
        float orderPulse;
        // subtitles
        CanvasGroup subtitleGroup;
        TextMeshProUGUI subtitleSpeaker, subtitleText;
        Image subtitleBar;
        // telemetry
        TextMeshProUGUI telSpeed, telDetails, telTelegraph;
        // mission
        TextMeshProUGUI missionTitle, missionInfo;
        Image missionProgress;
        // marker
        RectTransform marker;
        Image markerIcon;
        TextMeshProUGUI markerText;
        // direction guide (under the order card)
        RectTransform guide, guideArrow;
        TextMeshProUGUI guideText;
        int shownGuideDir = int.MinValue, shownGuideDist = int.MinValue;
        // tooltip
        RectTransform tooltip;
        TextMeshProUGUI tooltipText;
        // toasts
        RectTransform toastRoot;
        readonly List<(CanvasGroup group, float time)> toasts = new List<(CanvasGroup, float)>();
        // panels
        GameObject menuPanel, pausePanel, endPanel, helpPanel;
        TextMeshProUGUI endTitle, endBody;
        TextMeshProUGUI hintBar, demoBadge;
        bool hudVisible = true;

        // Texts are refreshed 10 times per second, and only when the displayed value changed
        const float TextRefreshInterval = 0.1f;
        float textTimer;
        int shownStep = -1, shownStepCount = -1;
        int shownSpeed = int.MinValue, shownTelegraph = -1, shownEngine = -1;
        int shownHeading = int.MinValue, shownDepth = int.MinValue, shownHull = int.MinValue, shownRudder = int.MinValue;
        int shownDepthWarn = -1, shownHullLevel = -1, shownCamMode = int.MinValue;
        int shownMin = -1, shownSec = -1, shownScore = int.MinValue, shownCollisions = -1;
        int shownMarkerDist = int.MinValue;
        bool shownMarkerOff;
        string shownTargetName;
        Interactable shownTooltip;

        void Awake()
        {
            Instance = this;
            root = (RectTransform)transform;
            Build();
        }

        void OnEnable()
        {
            SimEvents.Notification += Toast;
        }

        void OnDisable()
        {
            SimEvents.Notification -= Toast;
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (VoiceSystem.Instance != null)
            {
                VoiceSystem.Instance.LineStarted += OnLineStarted;
                VoiceSystem.Instance.LineFinished += OnLineFinished;
            }
            if (MissionManager.Instance != null) MissionManager.Instance.StepStarted += OnStepStarted;
            if (GameManager.Instance != null) GameManager.Instance.StateChanged += OnStateChanged;
            if (boat != null) boat.Refused += msg => Toast(msg, UIKit.AccentWarm);
            OnStateChanged(GameManager.Instance != null ? GameManager.Instance.State : GameState.Playing);
            // Key labels depend on the keyboard layout only: built once
            hintBar.text = $"<b>F1</b> Aide   <b>{DashButton.KeyName("c")}</b> Caméra   <b>{DashButton.KeyName("g")}</b> Pilote IA   <b>Clic droit</b> Regarder   <b>Échap</b> Pause";
        }

        // ------------------------------------------------------------------ build
        static RectTransform Panel(Transform parent, string name, Color color, int radius = 18)
        {
            var img = UIKit.Image(parent, name, UIKit.Rounded(radius), color);
            return img.rectTransform;
        }

        void Build()
        {
            hudGroup = UIKit.Rect("HUD", root);
            hudGroup.Stretch();
            hudCanvasGroup = hudGroup.gameObject.AddComponent<CanvasGroup>();
            hudCanvasGroup.blocksRaycasts = false;

            // Order card (top centre)
            orderCard = Panel(hudGroup, "OrderCard", UIKit.Panel);
            orderCard.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(760, 132));
            orderAccent = UIKit.Image(orderCard, "Accent", UIKit.Rounded(6), UIKit.AccentWarm);
            orderAccent.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(8, -28));
            var badge = UIKit.Text(orderCard, "Badge", "ORDRE DU CAPITAINE", 18, UIKit.AccentWarm, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            badge.characterSpacing = 6f;
            badge.rectTransform.Stretch(40, 30, 16, 90);
            orderStep = UIKit.Text(orderCard, "Step", "", 18, UIKit.TextDim, TextAlignmentOptions.TopRight, FontStyles.Bold);
            orderStep.rectTransform.Stretch(40, 30, 16, 90);
            orderTitle = UIKit.Text(orderCard, "Title", "", 40, Color.white, TextAlignmentOptions.Left, FontStyles.Bold);
            orderTitle.rectTransform.Stretch(40, 30, 40, 40);
            orderObjective = UIKit.Text(orderCard, "Objective", "", 21, UIKit.TextDim, TextAlignmentOptions.BottomLeft);
            orderObjective.rectTransform.Stretch(40, 30, 90, 14);

            // Subtitles (bottom centre)
            var sub = Panel(hudGroup, "Subtitles", new Color(0.02f, 0.04f, 0.06f, 0.82f), 16);
            sub.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(1100, 104));
            subtitleGroup = sub.gameObject.AddComponent<CanvasGroup>();
            subtitleGroup.alpha = 0f;
            subtitleBar = UIKit.Image(sub, "Bar", UIKit.Rounded(4), UIKit.AccentWarm);
            subtitleBar.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(6, -24));
            subtitleSpeaker = UIKit.Text(sub, "Speaker", "", 19, UIKit.AccentWarm, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            subtitleSpeaker.characterSpacing = 5f;
            subtitleSpeaker.rectTransform.Stretch(34, 24, 12, 60);
            subtitleText = UIKit.Text(sub, "Text", "", 27, Color.white, TextAlignmentOptions.TopLeft);
            subtitleText.rectTransform.Stretch(34, 24, 40, 8);

            // Telemetry (top right)
            var tel = Panel(hudGroup, "Telemetry", UIKit.Panel);
            tel.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24, -24), new Vector2(330, 170));
            telSpeed = UIKit.Text(tel, "Speed", "", 54, Color.white, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            telSpeed.rectTransform.Stretch(24, 100, 10, 90);
            telSpeed.textWrappingMode = TextWrappingModes.NoWrap;
            telTelegraph = UIKit.Text(tel, "Telegraph", "", 17, UIKit.Ok, TextAlignmentOptions.TopRight, FontStyles.Bold);
            telTelegraph.rectTransform.Stretch(170, 20, 20, 90);
            telDetails = UIKit.Text(tel, "Details", "", 19, UIKit.TextDim, TextAlignmentOptions.BottomLeft);
            telDetails.rectTransform.Stretch(24, 20, 80, 14);

            // Mission (top left)
            var mis = Panel(hudGroup, "Mission", UIKit.Panel);
            mis.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24, -24), new Vector2(440, 128));
            var brand = UIKit.Text(mis, "Brand", "OCEAN EXPLORER", 16, UIKit.Accent, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            brand.characterSpacing = 8f;
            brand.rectTransform.Stretch(22, 18, 14, 90);
            missionTitle = UIKit.Text(mis, "Title", "", 24, Color.white, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            missionTitle.rectTransform.Stretch(22, 18, 38, 50);
            missionInfo = UIKit.Text(mis, "Info", "", 18, UIKit.TextDim, TextAlignmentOptions.BottomLeft);
            missionInfo.rectTransform.Stretch(22, 18, 70, 26);
            var track = UIKit.Image(mis, "Track", UIKit.Rounded(4), new Color(1, 1, 1, 0.1f));
            track.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(-44, 6));
            missionProgress = UIKit.Image(track.transform, "Fill", UIKit.Rounded(4), UIKit.Accent);
            missionProgress.rectTransform.Stretch();
            missionProgress.type = Image.Type.Filled;
            missionProgress.fillMethod = Image.FillMethod.Horizontal;

            // Waypoint marker
            marker = UIKit.Rect("Marker", hudGroup);
            marker.sizeDelta = new Vector2(46, 46);
            markerIcon = UIKit.Image(marker, "Icon", UIKit.Ring(128, 10f), UIKit.AccentWarm);
            markerIcon.rectTransform.Stretch();
            markerText = UIKit.Text(marker, "Dist", "", 18, UIKit.AccentWarm, TextAlignmentOptions.Center, FontStyles.Bold);
            markerText.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(240, 50));

            // Direction guide: arrow relative to the boat + plain words (turn left / right / straight on)
            guide = Panel(hudGroup, "Guide", UIKit.Panel, 16);
            guide.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -170), new Vector2(460, 70));
            var arrowImg = UIKit.Image(guide, "Arrow", UIKit.Triangle(), UIKit.AccentWarm);
            guideArrow = arrowImg.rectTransform;
            guideArrow.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(46, 0), new Vector2(40, 40));
            guideText = UIKit.Text(guide, "Text", "", 26, Color.white, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            guideText.textWrappingMode = TextWrappingModes.NoWrap;
            guideText.rectTransform.Stretch(86, 16, 6, 6);

            // Toasts (right)
            toastRoot = UIKit.Rect("Toasts", hudGroup);
            toastRoot.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24, -214), new Vector2(420, 400));

            // Tooltip
            tooltip = Panel(hudGroup, "Tooltip", new Color(0.02f, 0.05f, 0.08f, 0.92f), 12);
            tooltip.pivot = new Vector2(0f, 1f);
            tooltip.anchorMin = tooltip.anchorMax = Vector2.zero;
            tooltip.sizeDelta = new Vector2(380, 92);
            tooltipText = UIKit.Text(tooltip, "Text", "", 19, Color.white, TextAlignmentOptions.TopLeft);
            tooltipText.rectTransform.Stretch(16, 12, 10, 8);
            tooltip.gameObject.SetActive(false);

            // Bottom hint bar
            hintBar = UIKit.Text(hudGroup, "Hints", "", 17, new Color(1, 1, 1, 0.55f), TextAlignmentOptions.BottomLeft);
            hintBar.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(24, 14), new Vector2(560, 60));
            demoBadge = UIKit.Text(hudGroup, "Demo", "● PILOTE IA ACTIF", 20, new Color(0.55f, 0.6f, 1f), TextAlignmentOptions.BottomRight, FontStyles.Bold);
            demoBadge.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 14), new Vector2(400, 40));

            BuildMenu();
            BuildPause();
            BuildEnd();
            BuildHelp();
        }

        RectTransform Overlay(string name, out GameObject go)
        {
            var dim = UIKit.Image(root, name, null, new Color(0.0f, 0.02f, 0.04f, 0.55f), true);
            dim.rectTransform.Stretch();
            go = dim.gameObject;
            return dim.rectTransform;
        }

        void BuildMenu()
        {
            var o = Overlay("Menu", out menuPanel);
            var card = Panel(o, "Card", new Color(0.02f, 0.05f, 0.08f, 0.9f), 24);
            card.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(90, 0), new Vector2(720, 760));
            var brand = UIKit.Text(card, "Brand", "OCEAN EXPLORER VR", 22, UIKit.Accent, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            brand.characterSpacing = 10f;
            brand.rectTransform.Stretch(56, 40, 48, 650);
            var title = UIKit.Text(card, "Title", "Simulateur de navigation", 56, Color.white, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            title.rectTransform.Stretch(56, 40, 86, 520);
            var body = UIKit.Text(card, "Body",
                "Vous êtes aux commandes de la vedette <b>Explorer</b>. Dans la cabine, le <color=#FFC84D><b>capitaine</b></color> (superviseur) donne les ordres " +
                "et le <color=#40D0FF><b>pilote</b></color> (conducteur) les répète et les exécute avec le tableau de bord.\n\n" +
                "Mission en 13 étapes : monter à bord, préparer le bateau, sortir du port, entrer dans la réserve marine, passer le phare puis revenir accoster au ponton, " +
                "en respectant les limites de vitesse et sans toucher les obstacles.",
                22, UIKit.TextDim, TextAlignmentOptions.TopLeft);
            body.rectTransform.Stretch(56, 50, 250, 250);
            var b1 = UIKit.Button(card, "Start", "►  COMMENCER LA MISSION", 26, new Color(0.1f, 0.55f, 0.85f), () => GameManager.Instance?.StartMission());
            ((RectTransform)b1.transform).Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 172), new Vector2(-112, 76));
            var b3 = UIKit.Button(card, "Help", "COMMANDES (F1)", 22, new Color(1f, 1f, 1f, 0.12f), ToggleHelp);
            ((RectTransform)b3.transform).Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 76), new Vector2(-112, 66));
            var foot = UIKit.Text(card, "Foot", "Entrée : commencer  ·  Unity 6  ·  URP", 16, new Color(1, 1, 1, 0.35f), TextAlignmentOptions.Bottom);
            foot.rectTransform.Stretch(40, 40, 700, 22);
        }

        void BuildPause()
        {
            var o = Overlay("Pause", out pausePanel);
            var card = Panel(o, "Card", new Color(0.02f, 0.05f, 0.08f, 0.92f), 24);
            card.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 430));
            UIKit.Text(card, "Title", "PAUSE", 48, Color.white, TextAlignmentOptions.Top, FontStyles.Bold).rectTransform.Stretch(20, 20, 40, 300);
            var b1 = UIKit.Button(card, "Resume", "REPRENDRE (Échap)", 24, new Color(0.1f, 0.55f, 0.85f), () => GameManager.Instance?.TogglePause());
            ((RectTransform)b1.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -140), new Vector2(400, 66));
            var b2 = UIKit.Button(card, "Restart", "RECOMMENCER (R)", 22, new Color(1f, 1f, 1f, 0.12f), () => GameManager.Instance?.Restart());
            ((RectTransform)b2.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -222), new Vector2(400, 62));
            var b3 = UIKit.Button(card, "Quit", "QUITTER", 22, new Color(1f, 1f, 1f, 0.12f), () => GameManager.Instance?.Quit());
            ((RectTransform)b3.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -300), new Vector2(400, 62));
        }

        void BuildEnd()
        {
            var o = Overlay("End", out endPanel);
            var card = Panel(o, "Card", new Color(0.02f, 0.05f, 0.08f, 0.92f), 24);
            card.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 560));
            endTitle = UIKit.Text(card, "Title", "", 48, Color.white, TextAlignmentOptions.Top, FontStyles.Bold);
            endTitle.rectTransform.Stretch(30, 30, 44, 420);
            endBody = UIKit.Text(card, "Body", "", 26, UIKit.TextDim, TextAlignmentOptions.Top);
            endBody.rectTransform.Stretch(50, 50, 140, 160);
            var b1 = UIKit.Button(card, "Restart", "RECOMMENCER (R)", 24, new Color(0.1f, 0.55f, 0.85f), () => GameManager.Instance?.Restart());
            ((RectTransform)b1.transform).Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(-100, 70));
        }

        void BuildHelp()
        {
            var card = Panel(root, "Help", new Color(0.02f, 0.05f, 0.08f, 0.94f), 24);
            card.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-60, 0), new Vector2(640, 820));
            helpPanel = card.gameObject;
            var title = UIKit.Text(card, "Title", "COMMANDES", 34, Color.white, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            title.rectTransform.Stretch(40, 30, 32, 740);
            string K(string k) => DashButton.KeyName(k);
            string row(string key, string action) => $"<color=#40D0FF><b>{key}</b></color><pos=38%>{action}\n";
            string text =
                "<color=#FFC84D><b>TABLEAU DE BORD</b></color>\n" +
                row("Clic gauche", "Appuyer sur un bouton du tableau de bord") +
                row("Glisser", "Manette des gaz (vertical) · Barre (horizontal)") +
                row("Clic droit + souris", "Regarder autour de soi") +
                row("Molette", "Zoom · Manette (survol)") +
                "\n<color=#FFC84D><b>PILOTAGE</b></color>\n" +
                row(K("e"), "Démarrer / arrêter le moteur") +
                row($"{K("w")} / {K("s")}", "Manette : cran suivant / précédent") +
                row("1 · 2 · 3 · 4 · 5", "Arrière · Stop · Lente · Demi · Toute") +
                row($"{K("a")} / {K("d")}", "Tourner la barre bâbord / tribord") +
                row(K("x"), "Barre au centre") +
                row("Espace", "Klaxon") +
                row($"{K("l")} · {K("p")} · {K("b")}", "Feux · Pilote auto · Arrêt d'urgence") +
                "\n<color=#FFC84D><b>VUE & SIMULATION</b></color>\n" +
                row(K("c"), "Changer de caméra (cabine, poste, extérieur)") +
                row(K("g"), "Mode démonstration : le pilote IA conduit") +
                row(K("n"), "Jour / nuit") +
                row("+ / -  ·  R", "Zoom carte GPS · Portée radar") +
                row($"{K("m")} · F1 · F2", "Couper les voix · Aide · Masquer l'interface") +
                row("Échap", "Pause");
            var body = UIKit.Text(card, "Body", text, 21, Color.white, TextAlignmentOptions.TopLeft);
            body.lineSpacing = 6f;
            body.rectTransform.Stretch(40, 30, 90, 30);
            helpPanel.SetActive(false);
        }

        // ------------------------------------------------------------------ events
        public void ToggleHelp() => helpPanel.SetActive(!helpPanel.activeSelf);

        public void ToggleHud()
        {
            hudVisible = !hudVisible;
            hudCanvasGroup.alpha = hudVisible ? 1f : 0f;
        }

        void OnStateChanged(GameState s)
        {
            menuPanel.SetActive(s == GameState.Menu);
            pausePanel.SetActive(s == GameState.Paused);
            endPanel.SetActive(s == GameState.Ended);
            hudGroup.gameObject.SetActive(s != GameState.Menu);
            if (s == GameState.Ended) FillEnd();
        }

        void FillEnd()
        {
            var m = MissionManager.Instance;
            if (m == null) return;
            bool ok = m.Completed;
            endTitle.text = ok ? "<color=#5CFF9A>MISSION ACCOMPLIE</color>" : (m.Failed ? "<color=#FF5C4D>MISSION ÉCHOUÉE</color>" : "FIN DE SESSION");
            int min = Mathf.FloorToInt(m.Elapsed / 60f), sec = Mathf.FloorToInt(m.Elapsed % 60f);
            float hull = damage != null ? damage.Hull : 100f;
            endBody.text =
                $"<size=120%><color=#FFFFFF><b>{(ok ? m.FinalScore : 0)}</b> pts</color>   ·   Note <color=#FFC84D><b>{(ok ? m.Grade : "—")}</b></color></size>\n\n" +
                $"Durée  <color=#FFFFFF>{min}:{sec:00}</color>\n" +
                $"Collisions  <color=#FFFFFF>{m.Collisions}</color>\n" +
                $"Pénalités  <color=#FFFFFF>{m.Penalties}</color>\n" +
                $"État de la coque  <color=#FFFFFF>{hull:0} %</color>";
        }

        void OnStepStarted(MissionStep step, int index)
        {
            orderTitle.text = step.title;
            orderObjective.text = step.objective;
            orderPulse = 1f;
        }

        void OnLineStarted(VoiceLine line)
        {
            var lib = VoiceSystem.Instance != null ? VoiceSystem.Instance.library : null;
            bool sup = line.speaker == Speaker.Supervisor;
            Color c = sup ? UIKit.AccentWarm : UIKit.Accent;
            subtitleSpeaker.text = lib != null ? lib.SpeakerName(line.speaker) : line.speaker.ToString();
            subtitleSpeaker.color = c;
            subtitleBar.color = c;
            subtitleText.text = line.text;
        }

        void OnLineFinished(VoiceLine line) { }

        public void Toast(string message, Color color)
        {
            var p = Panel(toastRoot, "Toast", new Color(0.02f, 0.05f, 0.08f, 0.88f), 12);
            p.pivot = new Vector2(1f, 1f);
            p.anchorMin = p.anchorMax = new Vector2(1f, 1f);
            p.sizeDelta = new Vector2(420, 62);
            var bar = UIKit.Image(p, "Bar", UIKit.Rounded(3), color);
            bar.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(5, -18));
            var t = UIKit.Text(p, "Text", message, 19, Color.white, TextAlignmentOptions.MidlineLeft);
            t.rectTransform.Stretch(26, 14, 6, 6);
            var g = p.gameObject.AddComponent<CanvasGroup>();
            toasts.Insert(0, (g, Time.unscaledTime));
            while (toasts.Count > 5)
            {
                Destroy(toasts[toasts.Count - 1].group.gameObject);
                toasts.RemoveAt(toasts.Count - 1);
            }
        }

        // ------------------------------------------------------------------ update
        void Update()
        {
            UpdateToasts();
            if (boat == null) return;
            var mission = MissionManager.Instance;
            var voice = VoiceSystem.Instance;

            // Subtitles
            float targetAlpha = voice != null && voice.Current != null ? 1f : 0f;
            subtitleGroup.alpha = Mathf.MoveTowards(subtitleGroup.alpha, targetAlpha, Time.unscaledDeltaTime * (targetAlpha > 0f ? 8f : 2.5f));

            textTimer -= Time.unscaledDeltaTime;
            bool refresh = textTimer <= 0f;
            if (refresh) textTimer = TextRefreshInterval;

            // Order card
            bool hasOrder = mission != null && mission.Current != null;
            orderCard.gameObject.SetActive(hasOrder);
            if (refresh)
            {
                if (hasOrder && (mission.CurrentIndex != shownStep || mission.steps.Count != shownStepCount))
                {
                    shownStep = mission.CurrentIndex;
                    shownStepCount = mission.steps.Count;
                    orderStep.text = $"ÉTAPE {shownStep + 1} / {shownStepCount}";
                }
            }
            orderPulse = Mathf.MoveTowards(orderPulse, 0f, Time.deltaTime * 1.5f);
            orderCard.localScale = Vector3.one * (1f + orderPulse * orderPulse * 0.06f);
            orderAccent.color = Color.Lerp(UIKit.AccentWarm, Color.white, orderPulse);

            // Telemetry
            if (refresh)
            {
                var tg = boat.TelegraphSetting;
                int k = Mathf.RoundToInt(boat.SpeedKnots * 10f);
                if (k != shownSpeed) { shownSpeed = k; telSpeed.text = $"{k / 10f:0.0}<size=45%> kn</size>"; }
                int engine = boat.EngineOn ? 1 : 0;
                if ((int)tg != shownTelegraph || engine != shownEngine)
                {
                    shownTelegraph = (int)tg;
                    shownEngine = engine;
                    telTelegraph.text = BoatController.TelegraphShort[(int)tg] + (boat.EngineOn ? "" : "\n<color=#FF5C4D>MOTEUR ARRÊTÉ</color>");
                    telTelegraph.color = tg == Telegraph.Stop ? UIKit.Danger : (tg == Telegraph.Astern ? UIKit.AccentWarm : UIKit.Ok);
                }
                float hull = damage != null ? damage.Hull : 100f;
                int heading = Mathf.RoundToInt(boat.HeadingDeg), depth = Mathf.RoundToInt(boat.DepthUnderBoat);
                int hullShown = Mathf.RoundToInt(hull), rudder = Mathf.RoundToInt(boat.RudderAngle);
                int depthWarn = boat.DepthUnderBoat < 3.5f ? 1 : 0;
                int hullLevel = hull > 60f ? 0 : (hull > 30f ? 1 : 2);
                int camIndex = CameraRig.Instance != null ? (int)CameraRig.Instance.mode : -1;
                if (heading != shownHeading || depth != shownDepth || hullShown != shownHull || rudder != shownRudder ||
                    depthWarn != shownDepthWarn || hullLevel != shownHullLevel || camIndex != shownCamMode)
                {
                    shownHeading = heading; shownDepth = depth; shownHull = hullShown; shownRudder = rudder;
                    shownDepthWarn = depthWarn; shownHullLevel = hullLevel; shownCamMode = camIndex;
                    string depthCol = depthWarn == 1 ? "#FF5C4D" : "#FFFFFF";
                    string hullCol = hullLevel == 0 ? "#FFFFFF" : (hullLevel == 1 ? "#FFC84D" : "#FF5C4D");
                    var camMode = camIndex >= 0 ? CameraRig.ModeNames[camIndex] : "";
                    telDetails.text = $"CAP <color=#FFFFFF>{heading:000}° {UIKit.Compass(heading)}</color>   PROF <color={depthCol}>{depth} m</color>\n" +
                                      $"COQUE <color={hullCol}>{hullShown}%</color>   BARRE <color=#FFFFFF>{rudder:+0;-0;0}°</color>   <color=#7FA0B0>{camMode}</color>";
                }
            }

            // Mission panel
            if (mission != null)
            {
                if (refresh)
                {
                    missionTitle.text = mission.missionName;
                    int min = Mathf.FloorToInt(mission.Elapsed / 60f), sec = Mathf.FloorToInt(mission.Elapsed % 60f);
                    if (min != shownMin || sec != shownSec || mission.Score != shownScore || mission.Collisions != shownCollisions)
                    {
                        shownMin = min; shownSec = sec; shownScore = mission.Score; shownCollisions = mission.Collisions;
                        missionInfo.text = $"Temps {min}:{sec:00}   ·   Score {mission.Score}   ·   Collisions {mission.Collisions}";
                    }
                }
                missionProgress.fillAmount = mission.steps.Count > 0 ? Mathf.Clamp01((mission.CurrentIndex) / (float)mission.steps.Count) : 0f;
                if (mission.Completed) missionProgress.fillAmount = 1f;
            }

            UpdateMarker(mission, refresh);
            UpdateGuide(mission, refresh);
            UpdateTooltip();

            demoBadge.gameObject.SetActive(DriverAgent.Instance != null && DriverAgent.Instance.DemoMode);
        }

        void UpdateMarker(MissionManager mission, bool refreshText)
        {
            var target = mission != null ? mission.TargetPosition : null;
            if (cam == null) cam = Camera.main;
            if (!target.HasValue || cam == null)
            {
                marker.gameObject.SetActive(false);
                return;
            }
            marker.gameObject.SetActive(true);
            Vector3 world = target.Value + Vector3.up * 3f;
            Vector3 sp = cam.WorldToScreenPoint(world);
            float scale = root.rect.width / Mathf.Max(1f, Screen.width);
            Vector2 screen = new Vector2(Screen.width, Screen.height);
            bool behind = sp.z < 0f;
            Vector2 p = new Vector2(sp.x, sp.y);
            if (behind) p = screen - p;
            Vector2 margin = new Vector2(60f, 90f);
            bool off = behind || p.x < margin.x || p.x > screen.x - margin.x || p.y < margin.y || p.y > screen.y - margin.y;
            if (off)
            {
                Vector2 c = screen * 0.5f;
                Vector2 dir = (p - c);
                if (dir.sqrMagnitude < 1f) dir = Vector2.up;
                float k = Mathf.Min((c.x - margin.x) / Mathf.Abs(dir.x + 1e-4f), (c.y - margin.y) / Mathf.Abs(dir.y + 1e-4f));
                p = c + dir * k;
                markerIcon.sprite = UIKit.Triangle();
                marker.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            }
            else
            {
                markerIcon.sprite = UIKit.Ring(128, 10f);
                marker.localEulerAngles = Vector3.zero;
            }
            marker.anchorMin = marker.anchorMax = Vector2.zero;
            marker.anchoredPosition = p * scale;
            if (refreshText)
            {
                int dist = Mathf.RoundToInt(Vector3.Distance(boat.transform.position, target.Value));
                string targetName = mission.TargetName;
                if (off != shownMarkerOff || dist != shownMarkerDist || !ReferenceEquals(targetName, shownTargetName))
                {
                    shownMarkerOff = off; shownMarkerDist = dist; shownTargetName = targetName;
                    markerText.text = off ? $"{dist} m" : $"{targetName}\n{dist} m";
                }
            }
            // Keep the distance readable when the off-screen arrow is rotated
            markerText.rectTransform.localEulerAngles = -marker.localEulerAngles;
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.08f;
            markerIcon.rectTransform.localScale = Vector3.one * pulse;
        }

        /// <summary>Arrow + plain-language hint telling the player which way to turn to reach the current target.</summary>
        void UpdateGuide(MissionManager mission, bool refreshText)
        {
            var target = mission != null ? mission.TargetPosition : null;
            if (!target.HasValue)
            {
                guide.gameObject.SetActive(false);
                return;
            }
            guide.gameObject.SetActive(true);
            Vector3 to = target.Value - boat.transform.position;
            to.y = 0f;
            float bearing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float rel = Mathf.DeltaAngle(boat.HeadingDeg, bearing); // > 0 : target on the right
            // UI rotation is counter-clockwise, the triangle points up by default
            guideArrow.localEulerAngles = new Vector3(0f, 0f, -rel);

            if (!refreshText) return;
            // -2 hard left, -1 left, 0 straight on, 1 right, 2 hard right, 3 turn around
            int dir;
            float a = Mathf.Abs(rel);
            if (a > 140f) dir = 3;
            else if (a < 15f) dir = 0;
            else dir = (rel > 0f ? 1 : -1) * (a > 60f ? 2 : 1);
            int dist = Mathf.RoundToInt(to.magnitude / 10f) * 10;
            if (dir == shownGuideDir && dist == shownGuideDist) return;
            shownGuideDir = dir;
            shownGuideDist = dist;
            string words;
            switch (dir)
            {
                case 0: words = "<color=#5CFF9A>Tout droit</color>"; break;
                case 1: words = "Un peu à droite"; break;
                case 2: words = "Tourne à droite"; break;
                case -1: words = "Un peu à gauche"; break;
                case -2: words = "Tourne à gauche"; break;
                default: words = "<color=#FFC84D>Fais demi-tour</color>"; break;
            }
            guideText.text = $"{words}   <size=75%><color=#9FB4C0>{dist} m</color></size>";
        }

        void UpdateTooltip()
        {
            var hovered = CabinInteractor.Instance != null ? CabinInteractor.Instance.Hovered : null;
            tooltip.gameObject.SetActive(hovered != null);
            if (hovered == null || Mouse.current == null) return;
            if (hovered != shownTooltip)
            {
                shownTooltip = hovered;
                string key = hovered.HotkeyHint;
                tooltipText.text = $"<b><color=#40D0FF>{hovered.label}</color></b>   <size=80%><color=#9FB3C2>{key}</color></size>\n<size=85%>{hovered.hint}</size>";
            }
            float scale = root.rect.width / Mathf.Max(1f, Screen.width);
            Vector2 m = Mouse.current.position.ReadValue() * scale;
            tooltip.anchoredPosition = m + new Vector2(24f, -18f);
        }

        void UpdateToasts()
        {
            float y = 0f;
            for (int i = toasts.Count - 1; i >= 0; i--)
            {
                var (g, t) = toasts[i];
                if (g == null) { toasts.RemoveAt(i); continue; }
                float age = Time.unscaledTime - t;
                if (age > 5f)
                {
                    Destroy(g.gameObject);
                    toasts.RemoveAt(i);
                }
            }
            for (int i = 0; i < toasts.Count; i++)
            {
                var (g, t) = toasts[i];
                float age = Time.unscaledTime - t;
                g.alpha = Mathf.Clamp01(age * 6f) * Mathf.Clamp01((5f - age) * 2f);
                var rt = (RectTransform)g.transform;
                rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, new Vector2(0f, -y), Time.unscaledDeltaTime * 12f);
                y += 70f;
            }
        }
    }
}
