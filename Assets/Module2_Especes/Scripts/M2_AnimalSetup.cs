using System;
using UnityEditor;
using UnityEngine;
using OceanExplorer.Module2;

// Outil : crée les fiches (ScriptableObjects) des crabes et des tortues
// et les attache à tous les prefabs "Crab*" et "Turtle*" du dossier Prefabs.
public static class M2_AnimalSetup
{
    const string SoFolder = "Assets/Module2_Especes/Scriptable Object";
    const string PrefabFolder = "Assets/Module2_Especes/Prefabs";

    [MenuItem("OceanExplorer/Module 2/Créer les fiches crabes et tortues")]
    static void Run()
    {
        if (!AssetDatabase.IsValidFolder(SoFolder))
            AssetDatabase.CreateFolder("Assets/Module2_Especes", "Scriptable Object");

        // ----- Les fiches (si elles existent déjà, on garde tes modifications) -----
        var araignee = Make("Species_Araignee_de_mer", s =>
        {
            s.nomCommun = "Araignée de mer"; s.nomScientifique = "Maja squinado"; s.kind = AnimalKind.Crabe;
            s.tailleMinCm = 10f; s.tailleMaxCm = 18f; s.poidsMinKg = 0.5f; s.poidsMaxKg = 2f;
            s.habitat = "Fonds rocheux et sableux"; s.regime = "Omnivore (algues, mollusques, charognes)";
            s.profondeur = "0 - 50 m"; s.protege = false; s.tailleMinPecheCm = 12f;
            s.description = "Grand crabe côtier à carapace épineuse. Sous 12 cm, il est relâché.";
        });
        var bleu = Make("Species_Crabe_bleu", s =>
        {
            s.nomCommun = "Crabe bleu"; s.nomScientifique = "Callinectes sapidus"; s.kind = AnimalKind.Crabe;
            s.tailleMinCm = 12f; s.tailleMaxCm = 20f; s.poidsMinKg = 0.2f; s.poidsMaxKg = 0.5f;
            s.habitat = "Lagunes, estuaires et fonds sableux"; s.regime = "Omnivore (mollusques, poissons, crustacés)";
            s.profondeur = "0 - 30 m"; s.protege = false; s.tailleMinPecheCm = 12f;
            s.description = "Espèce invasive en Méditerranée : sa capture aide à limiter son impact sur les espèces locales.";
        });
        var vert = Make("Species_Crabe_vert", s =>
        {
            s.nomCommun = "Crabe vert"; s.nomScientifique = "Carcinus aestuarii"; s.kind = AnimalKind.Crabe;
            s.tailleMinCm = 4f; s.tailleMaxCm = 7f; s.poidsMinKg = 0.03f; s.poidsMaxKg = 0.1f;
            s.habitat = "Rochers, herbiers et zones peu profondes"; s.regime = "Omnivore (algues, petits mollusques)";
            s.profondeur = "0 - 10 m"; s.protege = false; s.tailleMinPecheCm = 4f;
            s.description = "Petit crabe très commun près des côtes.";
        });
        var caouanne = Make("Species_Tortue_caouanne", s =>
        {
            s.nomCommun = "Tortue caouanne"; s.nomScientifique = "Caretta caretta"; s.kind = AnimalKind.Tortue;
            s.tailleMinCm = 65f; s.tailleMaxCm = 110f; s.poidsMinKg = 70f; s.poidsMaxKg = 180f;
            s.habitat = "Eaux côtières et large, plages de ponte"; s.regime = "Carnivore (crustacés, méduses, mollusques)";
            s.profondeur = "0 - 100 m"; s.protege = true; s.tailleMinPecheCm = 0f;
            s.description = "Espèce protégée : il est interdit de la capturer ou de la déranger.";
        });
        var verte = Make("Species_Tortue_verte", s =>
        {
            s.nomCommun = "Tortue verte"; s.nomScientifique = "Chelonia mydas"; s.kind = AnimalKind.Tortue;
            s.tailleMinCm = 80f; s.tailleMaxCm = 120f; s.poidsMinKg = 100f; s.poidsMaxKg = 200f;
            s.habitat = "Herbiers et eaux chaudes peu profondes"; s.regime = "Herbivore (herbiers marins, algues)";
            s.profondeur = "0 - 40 m"; s.protege = true; s.tailleMinPecheCm = 0f;
            s.description = "Espèce protégée : elle dépend des herbiers marins pour se nourrir.";
        });
        var imbriquee = Make("Species_Tortue_imbriquee", s =>
        {
            s.nomCommun = "Tortue imbriquée"; s.nomScientifique = "Eretmochelys imbricata"; s.kind = AnimalKind.Tortue;
            s.tailleMinCm = 60f; s.tailleMaxCm = 90f; s.poidsMinKg = 40f; s.poidsMaxKg = 80f;
            s.habitat = "Récifs coralliens"; s.regime = "Spongivore (éponges, anémones)";
            s.profondeur = "0 - 20 m"; s.protege = true; s.tailleMinPecheCm = 0f;
            s.description = "Espèce protégée, très menacée.";
        });

        // ----- Attache les fiches aux prefabs selon leur nom -----
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = System.IO.Path.GetFileNameWithoutExtension(path).ToLower();

            M2_AnimalSpecies sp = null;
            if (name.StartsWith("crab"))
                sp = name.Contains("real") ? araignee : name.Contains("violet") ? bleu : vert;
            else if (name.StartsWith("turtle"))
                sp = name.Contains("imbriquee") ? imbriquee : name.Contains("blue") ? verte : caouanne;
            if (sp == null) continue;

            var root = PrefabUtility.LoadPrefabContents(path);
            var id = root.GetComponent<M2_AnimalIdentity>();
            if (id == null) id = root.AddComponent<M2_AnimalIdentity>();
            id.species = sp;
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);

            Debug.Log("[Animaux] " + name + " -> " + sp.nomCommun);
            count++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Animaux] Terminé : " + count + " prefabs mis à jour.");
    }

    // Charge la fiche si elle existe, sinon la crée et la remplit
    static M2_AnimalSpecies Make(string file, Action<M2_AnimalSpecies> fill)
    {
        string path = SoFolder + "/" + file + ".asset";
        var s = AssetDatabase.LoadAssetAtPath<M2_AnimalSpecies>(path);
        if (s == null)
        {
            s = ScriptableObject.CreateInstance<M2_AnimalSpecies>();
            fill(s);
            AssetDatabase.CreateAsset(s, path);
        }
        return s;
    }
}