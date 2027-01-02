# Module 1 : navigation et pilotage du bateau (VR)

Le joueur monte à bord, range le matériel de sécurité, démarre le moteur, puis suit les 10 ordres du superviseur jusqu'au retour au quai.

**Scène :** `Assets/Module1_Bateau/Scenes/NavigationSimulator_Manuel.unity`
**Versions :** Unity 6000.6.2f1, XRI 3.6.1

## Commandes

| Manette | Action | Clavier (test sans casque) |
|---|---|---|
| Stick gauche | Marcher ; au volant, moteur allumé : gaz et direction | Z Q S D |
| Stick droit, gauche / droite | Tourner la vue de 45° | J / L |
| Stick droit, vers l'avant puis relâcher | Se téléporter | I |
| Grip | Prendre un objet, appuyer sur un bouton | F ou clic gauche |
| A | Moteur | E |
| B | STOP | B |

Entrée : commencer. Échap : pause. R : recommencer (en pause ou à la fin).

## Pour l'intégration
* Ajouter la scène dans *Build Profiles > Scene List*.
* Le casque demande le paquet OpenXR 1.18.1 (déjà dans la branche `integration`).
* Le dossier `Samples/.../XR Interaction Simulator` (test au clavier) est le même que dans `module4-peche`.
* Les couches d'interaction 1, 2 et 3 servent aux trois pièces (trousse, radio, clé). Le module 4 utilise les mêmes numéros dans sa propre scène : ne pas mélanger les pièces des deux modules dans une seule scène.
* Les réglages graphiques VR sont appliqués par `Scripts/XR/OptimisationVR.cs`, seulement dans cette scène.

## Crédits
* Poly Haven (polyhaven.com) : textures et modèles, licence CC0.
* Microsoft Rocketbox : personnages, licence MIT (fichier dans `ThirdParty/Rocketbox`).
* Voix : ElevenLabs.
