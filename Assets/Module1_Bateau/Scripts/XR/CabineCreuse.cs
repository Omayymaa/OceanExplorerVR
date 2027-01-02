using UnityEngine;

// A placer sur Wheelhouse. Le collider d'origine est un bloc PLEIN : une piece physique
// amenee dans la cabine serait expulsee et pousserait le bateau.
// On le remplace au lancement par un sol, un toit, quatre parois, la console et la banquette.
[RequireComponent(typeof(BoxCollider))]
[DefaultExecutionOrder(-100)]
public class CabineCreuse : MonoBehaviour
{
    void Awake()
    {
        GetComponent<BoxCollider>().enabled = false;
        Ajouter(new Vector3(0f, 1.29f, -0.09f), new Vector3(2.98f, 0.08f, 3.7f));     // sol
        Ajouter(new Vector3(0f, 3.44f, -0.09f), new Vector3(2.98f, 0.1f, 3.7f));      // toit
        Ajouter(new Vector3(-1.45f, 2.4f, -0.09f), new Vector3(0.08f, 2.1f, 3.7f));   // babord
        Ajouter(new Vector3(1.45f, 2.4f, -0.09f), new Vector3(0.08f, 2.1f, 3.7f));    // tribord
        Ajouter(new Vector3(0f, 2.4f, 1.72f), new Vector3(2.98f, 2.1f, 0.08f));       // avant
        Ajouter(new Vector3(0.545f, 2.4f, -1.9f), new Vector3(1.89f, 2.1f, 0.08f));   // arriere, porte a gauche
        Ajouter(new Vector3(0f, 1.77f, 1.33f), new Vector3(2.86f, 0.88f, 0.75f));     // console
        Ajouter(new Vector3(0.55f, 1.56f, -1.6f), new Vector3(1.3f, 0.46f, 0.45f));   // banquette
    }

    void Ajouter(Vector3 centre, Vector3 taille)
    {
        var c = gameObject.AddComponent<BoxCollider>();
        c.center = centre;
        c.size = taille;
    }
}
