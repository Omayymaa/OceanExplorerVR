# Ocean Explorer VR — Simulateur de navigation et pilotage du bateau

Partie du projet de groupe **Ocean Explorer VR** : *développer le simulateur de navigation et le pilotage du bateau*.
Unity **6000.6.2f1**, URP. L'océan, le ciel, les îles, le port, le bateau, la cabine et l'interface sont générés par code ; les textures scannées, rochers, plantes et les deux personnages sont des assets libres (voir *Crédits*).

## Lancer
1. Ouvrir la scène `Assets/OceanExplorer/Scenes/NavigationSimulator.unity`.
2. **Play** → menu → *Commencer la mission* (ou touche Entrée).
3. Reconstruire toute la scène à tout moment : menu **Ocean Explorer › Construire la scène du simulateur**.

## Ce que demande le prof → où c'est fait
| Consigne | Implémentation |
|---|---|
| Bateau navigable, physique | `Boat/Buoyancy.cs` (flottaison sur 24 points, vagues de Gerstner), `Boat/BoatController.cs` (moteur, régime, inverseur, poussée vectorielle, traînée de coque, gîte en virage, déjaugeage, pilote auto) |
| **Collisions** | `Boat/BoatDamage.cs` : dégâts de coque selon la vitesse d'impact et la dureté (`Obstacle.cs`), son, gerbe d'eau, secousse caméra, échouage. Rochers, jetées, ponton, bouées (physiques et amarrées), navires IA |
| **Triggers** | `Navigation/NavigationZone.cs` (zone portuaire 5 nœuds, réserve marine 8 nœuds, hauts-fonds, ponton) et `Navigation/Checkpoint.cs` (portes de passage de la mission) |
| Vue depuis la cabine avec 2 agents et un tableau de bord | Caméra par défaut dans la timonerie, derrière le pilote (assis à la barre) et le capitaine (debout). `C` change de vue : cabine, poste de pilotage, poursuite, orbite |
| Agent 1 conduit | `Agents/DriverAgent.cs` : mains sur la barre (IK), va chercher la commande utilisée, répète les ordres, et en **mode démonstration (G)** pilote seul en exécutant les ordres |
| Agent 2 supervise et donne les ordres par la voix | `Agents/SupervisorAgent.cs` + `Navigation/MissionManager.cs` : 21 ordres (moteur, feux, transmetteur d'ordres, barre, caps, accostage), rappels, alertes (obstacle, hauts-fonds, vitesse, navire, collision) |
| Voix IA (ElevenLabs) | `Voice/voice_lines.json` (69 répliques), `Editor/ElevenLabsVoiceGenerator.cs` (menu **Ocean Explorer › Voix ElevenLabs**), `Agents/VoiceSystem.cs` (file d'attente, sous-titres, animation de la bouche) |
| Tableau de bord avec boutons de pilotage et de vitesse | 14 boutons 3D cliquables (MOTEUR, URGENCE, KLAXON, FEUX, ◄ BÂBORD / BARRE 0 / TRIBORD ►, AR / STOP / LENTE / DEMI / TOUTE, PILOTE AUTO, PILOTE IA, CAMÉRA), manette des gaz, barre, compas, 3 écrans (moteur, carte GPS, radar) |

## Commandes
Clic gauche sur les boutons du tableau de bord · glisser la manette / la barre · clic droit + souris pour regarder.
Clavier (positions physiques, donc Z/Q/S/D sur AZERTY) : `E` moteur · `Z`/`S` cran de manette · `1-5` AR/STOP/LENTE/DEMI/TOUTE · `Q`/`D` barre · `X` barre au centre · `Espace` klaxon · `L` feux · `P` pilote auto · `B` urgence · `C` caméra · `G` pilote IA · `N` jour / nuit · `+`/`-` zoom carte · `R` portée radar · `M` (touche `,` en AZERTY) couper les voix · `F1` aide · `Échap` pause.

## Voix des agents
* Voix françaises Windows : Paul = capitaine, Julie = pilote (générées par `Tools/generate_placeholder_voices.ps1`).
* Option ElevenLabs : **Ocean Explorer › Voix ElevenLabs** → coller la clé API (ou variable d'environnement `ELEVENLABS_API_KEY`) → *Lister mes voix* → choisir une voix pour chaque agent → *Générer toutes les voix*. Les MP3 remplacent automatiquement les voix Windows.
* Pour modifier un texte : éditer `Voice/voice_lines.json` puis **Ocean Explorer › Mettre à jour la bibliothèque de voix**.

## Structure
`Shaders/` océan (Gerstner, réfraction, écume, diffusion), ciel procédural avec nuages, verre, particules ·
`Scripts/Water` vagues CPU/GPU synchronisées · `Scripts/Boat` physique, collisions, effets, son · `Scripts/Controls` interaction tableau de bord ·
`Scripts/Instruments` écrans · `Scripts/Agents` humanoïdes, IK, voix · `Scripts/Navigation` mission, zones, bouées, trafic · `Scripts/UI` HUD · `Editor/` générateur de scène et ElevenLabs.

## Rendu réaliste
* Matériaux PBR scannés (albédo, normal, AO, rugosité) : rochers, quai, ponton, plancher, façades, tuiles, 5 couches de terrain.
* Prairie dense (herbe + fleurs sauvages), arbres à cartes de feuillage, rochers et buissons scannés le long du parcours.
* Occlusion ambiante (SSAO), sondes de réflexion (port, mer), tonemapping ACES, bloom limité.
* Coque patinée (ligne de flottaison, coulures).

## Le navire : *Ocean Explorer*, navire de recherche marine (14 m)
* Coque blanche à bandes bleu marine, inscription « OCEAN EXPLORER », deux moteurs in-bord (hélices et safrans visibles), 11 t, ~25 nœuds.
* Timonerie : radar (antenne tournante + radôme), GPS/carte, barre, manette des gaz, mât avec feux de navigation et projecteur.
* Pont arrière ouvert : portique en A avec treuil et câble, filets et flotteurs, ROV jaune avec caméra sous-marine, bouteilles de plongée, caisses d'équipement, cannes à pêche.
* Plateforme de plongée avec échelle, garde-corps, bouées couronnes, défenses, guindeau et ancre à l'avant.
* Construit dans `Editor/BuilderResearch.cs` (équipement) et `Editor/BuilderBoat.cs` (coque, cabine, physique).

## Crédits : et
* **Poly Haven** (https://polyhaven.com) — textures et modèles 3D, licence **CC0** (domaine public). Dossier `ThirdParty/PolyHaven`.
* **Microsoft Rocketbox Avatar Library** (https://github.com/microsoft/Microsoft-Rocketbox) — personnages *Pilot_Male_02* (capitaine) et *Pilot_Female_01* (pilote), licence **MIT**. Dossier `ThirdParty/Rocketbox` (licence incluse).

## Proposition pour les 3 séance
1. **10 novembre** — Navigation et physique : flottaison sur les vagues, moteur/manette/barre, collisions (rochers, jetée, bouées) et triggers (zones de vitesse, portes). Montrer la vue extérieure (`C`) et les dégâts de coque.
2. **27 novembre** — Cabine, tableau de bord et agents : boutons cliquables, écrans GPS/radar/moteur, le capitaine qui donne les ordres à la voix et le pilote qui répète et exécute (mode démonstration `G`).
3. **29 décembre** — Mission complète avec voix ElevenLabs, score, et intégration avec les autres parties du groupe (environnement sous-marin, pollution, pêche).
