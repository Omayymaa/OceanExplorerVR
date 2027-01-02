using System.Collections;
using System.Text.RegularExpressions;
using OceanExplorer;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Interface VR : une tablette tenue par la main gauche (Canvas World Space).
// En haut : l'etape et l'ordre en cours. En bas : comment l'executer.
// Quand le superviseur dit autre chose (alerte, felicitations), sa phrase remplace la consigne
// pendant qu'il parle, puis la consigne revient : la voix et la tablette disent la meme chose.
// Accueil : un seul bouton, commencer au debut et rejouer a la fin (viser + grip, clic gauche, F ou Entree).
// Apparence : tout le decor (cadre, logo, panneaux, bouton) est dans une seule image, T_Tablette.
// La tablette coute donc un rectangle + le texte.
// Rien n'est colle a l'ecran. Mise a jour par evenements, pas a chaque image.
public class TabletteSuperviseur : MonoBehaviour
{
    [SerializeField] Transform tete;
    [SerializeField] BoatController bateau;
    [SerializeField] TMP_Text etape;
    [SerializeField] TMP_Text ordre;
    [SerializeField] TMP_Text consigne;
    [Tooltip("Clavier : pendant l'accueil, la tablette se place devant les yeux (gauche/droite, haut/bas, distance).")]
    public Vector3 accueilDevantLesYeux = new Vector3(0f, 0.195f, 0.68f);
    [Tooltip("Clavier : la meme chose dans la cabine, plus bas pour que le toit ne cache pas le titre.")]
    public Vector3 accueilEnCabine = new Vector3(0f, 0.05f, 0.62f);
    [Tooltip("Clavier : agrandissement pendant l'accueil. La tablette doit etre plus loin que la main, sinon le rayon ne la touche pas.")]
    public float tailleAccueil = 2.6f;

    string etapeActuelle = "";
    float prochainGuide;
    string consigneActuelle = "Le superviseur va te donner tes ordres";
    HapticImpulsePlayer vibration;
    VoiceSystem voix;
    VoiceLine phraseAffichee;
    Coroutine temporaire;
    GameObject accueil, bouton;
    TMP_Text titreAccueil, sousTitre, texteBouton;
    Vector3 placeMain, tailleMain;

    void Start()
    {
        vibration = GetComponentInParent<HapticImpulsePlayer>();
        voix = VoiceSystem.Instance;
        placeMain = transform.localPosition;
        tailleMain = transform.localScale;
        CreerBouton();
        MontrerAccueil("Ocean Explorer", "Suis les ordres du superviseur", "Commencer la mission\nde pilotage");
        MissionManager.Instance.StepStarted += OnOrdre;
        MissionManager.Instance.StepCompleted += OnFait;
        MissionManager.Instance.Finished += OnFin;
        bateau.Refused += OnRefus;
        if (voix != null) { voix.LineStarted += OnPhrase; voix.LineFinished += OnPhraseFinie; }
    }

    void OnDestroy()
    {
        if (MissionManager.Instance != null)
        {
            MissionManager.Instance.StepStarted -= OnOrdre;
            MissionManager.Instance.StepCompleted -= OnFait;
            MissionManager.Instance.Finished -= OnFin;
        }
        if (bateau != null) bateau.Refused -= OnRefus;
        if (voix != null) { voix.LineStarted -= OnPhrase; voix.LineFinished -= OnPhraseFinie; }
    }

    // ------------------------------------------------------------------ accueil
    // Les 3 morceaux de l'image : ecran de mission, ecran d'accueil, bouton eclaire (quand on le vise)
    public static readonly Rect ZoneMission = new Rect(0f, 784f / 1440f, 1f, 656f / 1440f);
    static readonly Rect ZoneAccueil = new Rect(0f, 128f / 1440f, 1f, 656f / 1440f);
    static readonly Rect ZoneBouton = new Rect(4f / 1024f, 14f / 1440f, 356f / 1024f, 101f / 1440f);
    RawImage decor;

    void CreerBouton()
    {
        var ecran = consigne.transform.parent;
        accueil = new GameObject("Accueil", typeof(RectTransform));
        accueil.transform.SetParent(ecran, false);
        Placer((RectTransform)accueil.transform, new Vector2(680f, 420f), 0f);
        decor = ecran.Find("Fond").GetComponent<RawImage>();

        titreAccueil = Texte(ordre, "Titre", 66f, Color.white, new Vector2(620f, 84f), 304f);
        sousTitre = Texte(consigne, "Sous_titre", 32f, new Color(0.72f, 0.87f, 0.96f), new Vector2(620f, 50f), 222f);

        bouton = new GameObject("Bouton_Jouer", typeof(RectTransform));
        bouton.transform.SetParent(accueil.transform, false);
        Placer((RectTransform)bouton.transform, new Vector2(500f, 142f), 46f);
        var lueur = new GameObject("Lueur", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        lueur.transform.SetParent(bouton.transform, false);
        Placer(lueur.rectTransform, new Vector2(500f, 142f), 0f);
        lueur.texture = decor.texture;
        lueur.uvRect = ZoneBouton;
        lueur.raycastTarget = false;
        lueur.enabled = false;
        texteBouton = Texte(ordre, "Texte", 42f, Color.white, new Vector2(470f, 130f), 6f);
        texteBouton.transform.SetParent(bouton.transform, false);

        // Le collider sert seulement a viser : il ne pousse rien
        var c = bouton.AddComponent<BoxCollider>();
        c.size = new Vector3(500f, 142f, 60f);
        c.center = new Vector3(0f, 71f, 0f);
        c.excludeLayers = ~0;
        var x = bouton.AddComponent<XRSimpleInteractable>();
        x.hoverEntered.AddListener(_ => lueur.enabled = true);
        x.hoverExited.AddListener(_ => lueur.enabled = false);
        x.selectEntered.AddListener(_ => OnBouton());
        accueil.SetActive(false);
    }

    // Centre en largeur, "bas" = hauteur depuis le bas de l'ecran
    static void Placer(RectTransform r, Vector2 taille, float bas)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0f);
        r.sizeDelta = taille;
        r.anchoredPosition = new Vector2(0f, bas);
    }

    TMP_Text Texte(TMP_Text modele, string nom, float corps, Color couleur, Vector2 taille, float bas)
    {
        var x = Instantiate(modele, accueil.transform);
        x.name = nom;
        x.gameObject.SetActive(true);
        Placer(x.rectTransform, taille, bas);
        x.alignment = TextAlignmentOptions.Center;
        x.fontSizeMax = corps;
        x.fontSizeMin = corps * 0.6f;
        x.color = couleur;
        return x;
    }

    void MontrerAccueil(string titre, string sous, string action)
    {
        Afficher("", "", "");
        titreAccueil.text = titre;
        sousTitre.text = sous;
        texteBouton.text = action;
        accueil.SetActive(true);
        decor.uvRect = ZoneAccueil;
        consigne.gameObject.SetActive(false);
    }

    void CacherBouton()
    {
        if (!accueil.activeSelf) return;
        accueil.SetActive(false);
        consigne.gameObject.SetActive(true);
        decor.uvRect = ZoneMission;
        transform.localPosition = placeMain;
        transform.localScale = tailleMain;
    }

    void OnBouton()
    {
        if (!accueil.activeSelf) return;
        Vibrer();
        BoatAudio.Instance?.PlayUi(ProceduralAudio.Chime(), 0.4f);
        var jeu = GameManager.Instance;
        if (jeu.State == GameState.Menu) jeu.StartMission();
        else jeu.Restart();
    }

    // ------------------------------------------------------------------ ordres
    void OnOrdre(MissionStep s, int i)
    {
        CacherBouton();
        Afficher((i + 1) + " / " + MissionManager.Instance.steps.Count, s.title, s.objective);
        Vibrer();
    }

    void OnFait(MissionStep s, int i) => Afficher((i + 1) + " / " + MissionManager.Instance.steps.Count, s.title, "C'est fait !");

    void OnFin(bool reussi)
    {
        MontrerAccueil(reussi ? "Mission accomplie" : "Mission échouée", reussi ? "Bravo pilote !" : "Le bateau est trop endommagé", "Rejouer\nla mission");
    }

    // ------------------------------------------------------------------ paroles du superviseur
    void OnPhrase(VoiceLine l)
    {
        if (l.speaker != Speaker.Supervisor) return;
        var s = MissionManager.Instance.Current;
        // L'ordre est deja ecrit en grand : inutile de l'ecrire deux fois
        if (l.id == "sup_repeat" || (s != null && s.orderLine == l.id)) { if (l.id == "sup_repeat") Vibrer(); return; }
        Annuler();
        phraseAffichee = l;
        consigne.text = "« " + l.text + " »";
    }

    void OnPhraseFinie(VoiceLine l)
    {
        if (l != phraseAffichee) return;
        phraseAffichee = null;
        consigne.text = consigneActuelle;
    }

    // Le bateau refuse une commande : la raison remplace la consigne quelques secondes
    void OnRefus(string raison)
    {
        Annuler();
        temporaire = StartCoroutine(Refus(PourCasque(raison)));
    }

    IEnumerator Refus(string raison)
    {
        consigne.text = raison;
        yield return new WaitForSeconds(4f);
        temporaire = null;
        consigne.text = consigneActuelle;
    }

    // ------------------------------------------------------------------ affichage
    void Annuler()
    {
        if (temporaire != null) StopCoroutine(temporaire);
        temporaire = null;
        phraseAffichee = null;
    }

    void Afficher(string e, string o, string c)
    {
        Annuler();
        consigneActuelle = PourCasque(c);
        etapeActuelle = e;
        prochainGuide = 0f;
        etape.text = Panneau(e, "");
        ordre.text = o;
        consigne.text = consigneActuelle;
    }

    // Dans le casque, on n'affiche que la commande des manettes
    static string PourCasque(string t) =>
        XRSettings.isDeviceActive ? Regex.Replace(t, @",? ou touches? [^,.]*| \(touche .\)", "") : t;

    void Vibrer()
    {
        if (vibration != null) vibration.SendHapticImpulse(0.4f, 0.15f);
    }

    // Panneau de gauche : le numero de l'ordre, puis le sens et la distance, deux fois par seconde
    void Update()
    {
        if (accueil.activeSelf || Time.time < prochainGuide) return;
        prochainGuide = Time.time + 0.5f;
        string t = Panneau(etapeActuelle, GuideObjectif.Texte());
        if (etape.text != t) etape.text = t;
    }

    static string Panneau(string numero, string guide)
    {
        if (numero.Length == 0) return "";
        string t = numero;
        if (guide.Length == 0) return t;
        int v = guide.IndexOf(", ");
        string sens = v > 0 ? guide.Substring(0, v) : guide, distance = v > 0 ? guide.Substring(v + 2) : "";
        return t + "\n<size=18> </size>\n<size=28><color=#FFC83D>" + sens + "</color></size>\n<size=36>" + distance + "</size>";
    }

    // Toujours tournee vers les yeux, donc lisible quelle que soit la position de la main
    void LateUpdate()
    {
        // Au clavier, la main gauche est au bord de l'image : l'accueil se place devant les yeux
        if (accueil.activeSelf && !XRSettings.isDeviceActive)
        {
            transform.localScale = tailleMain * tailleAccueil;
            transform.position = tete.TransformPoint(tete.IsChildOf(bateau.transform) ? accueilEnCabine : accueilDevantLesYeux);
        }
        Vector3 d = transform.position - tete.position;
        if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d, tete.up);
    }
}
