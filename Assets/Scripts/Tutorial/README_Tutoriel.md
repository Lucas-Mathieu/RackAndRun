# Tutoriel

Parcours linéaire vers la droite, dans le décor du niveau 1 de la jungle. Le joueur a **son arme dès le départ** (celle de la difficulté), mais le cadre de l'arme est caché : il tire à volonté, sans incident ni rechargement. Il apprend, une instruction à la fois :

| # | Étape | Instruction (modifiable) | Réussie quand… |
|---|---|---|---|
| 1 | Se déplacer | `{MoveLeft} {MoveRight} : se déplacer` | il a parcouru 3 m |
| 2 | Sauter | `{Jump} : sauter` | il saute (talus de 2 cases) |
| 3 | Monter sur une plateforme | `{Jump} : saute sur la plateforme` | il se pose sur une planche |
| 4 | Descendre d'une plateforme | `{Down} : descends de la plateforme` | il traverse la passerelle vers le bas |
| 5 | S'accroupir | `Maintiens {Crouch} pour passer sous les troncs` | il s'accroupit |
| 6 | Sauter les épines | `{Jump} : saute par-dessus les épines` | il a dépassé la fosse |
| 7 | Rebondir | `{Jump} : saute sur le champignon pour rebondir` | il se pose sur le plateau haut |
| 8 | Tirer | `{Attack} : tire sur les cibles pour ouvrir le passage` | les 3 cibles sont détruites (la porte s'ouvre) |
| 9 | Incident | dans la zone suivante, le premier tir enraye l'arme | voir ci-dessous |

Une instruction apparaît quand le joueur entre dans sa zone et disparaît quand l'action est faite ou quand il sort de la zone.

## Partie arme (`TutorialWeaponTraining`)

Après la première porte, le premier tir provoque un incident scénarisé, une fois le cycle de l'arme fini : double alimentation pour le Glock et le M16, double alimentation du tube pour le M590 (pomper ne suffit pas). Ces incidents ne se règlent pas tout seuls ; réglables dans **Magazine Malfunction** et **Shotgun Malfunction**. Le cadre de l'arme entre en glissant depuis la droite et rogne la zone de jeu (`SplitScreenLayout.WeaponZoneReveal`). Ensuite, une leçon à la fois, texte bref et pièces concernées en surbrillance orange (`RackRunWeapon.SetGuideHighlights`) :

| Arme | Leçons |
|---|---|
| Glock 17 | débloquer l'incident, vider l'arme, éjecter le chargeur (bouton, ou en le faisant glisser hors de l'arme), insérer le chargeur plein, relâcher la glissière |
| M16 | idem (arrêtoir de culasse ou levier d'armement), puis sélecteur sur sûreté et retour en tir |
| M590 | débloquer l'incident, tirer et pomper, garnir le tube, pomper pour chambrer, sûreté mise puis retirée |

Rien n'est automatisé pendant les leçons : les munitions d'entraînement (`RackRunWeapon.PracticeAmmo`) sont coupées à l'incident. Si le joueur cause un autre incident, son texte passe avant la leçon. Les leçons finies, la dernière porte s'ouvre quand ses trois cibles sont détruites. Derrière, la porte de fin de niveau (`LevelExit`, copie du Goal_Shrine du niveau 1) mène au 1er niveau (`Demo_JungleMap`) et termine le tutoriel.

## Scène

- `Assets/Scenes/Tutoriel_Jungle.unity`, construite par **Tools › Rack & Run › Créer la scène Tutoriel (jungle)** (`Assets/Editor/TutorialSceneBuilder.cs`). Elle est copiée de `Demo_JungleMap` (décor, tuiles, joueur, zone de l'arme), puis vidée de ses ennemis et redessinée avec les mêmes tuiles.
- **Reconstruire la scène efface les réglages faits à la main dedans.** Le tracé se change dans le constructeur ; les textes et réglages, dans les composants après reconstruction.
- Tester directement : **Tools › Preview › 4 - Parcours du tutoriel**. Relancer le menu arrête le Play mode.

## Scripts (`RackAndRun.Tutorial`)

| Script | Rôle |
|---|---|
| `TutorialManager` | Chef d'orchestre : fin du tutoriel, scène suivante. Gère aussi un départ sans arme (option **Start Unarmed** de la zone de l'arme, plus utilisée par le constructeur). |
| `TutorialWeaponTraining` | Cadre de l'arme caché et tir à volonté, incident scénarisé, entrée du cadre, leçons de manipulation. |
| `TutorialSkipButton` | Bouton « Passer le tutoriel » en haut à droite de la zone de jeu (suit le cadre de l'arme), deux confirmations, puis la scène suivante. Manette : Affichage, ou curseur + RT ; A = oui, B = non. |
| `TutorialTarget` | Cible d'entraînement (un point de vie, calque Enemy), dessinée au lancement. |
| `TutorialGate` | Mur de tuiles effacé quand ses cibles sont détruites (et, au besoin, après `Unlock()`). |
| `TutorialPromptTrigger` | Une zone (Collider2D) = une instruction + l'action qui la réussit (`TutorialGoal`). |
| `TutorialPromptDisplay` | Bandeau en haut de la zone de jeu. Les touches sont dessinées dans des encadrés. |
| `InputPromptResolver` | Remplace les jetons `{Jump}`, `{MoveRight}`… par les vraies touches : touches redéfinies dans les options, disposition du clavier (AZERTY), manette, noms en français. Mise à jour en direct. |
| `EmptyWeaponZonePanel`, `WeaponPickup` | Départ sans arme et arme au sol : plus placés par le constructeur, gardés pour une autre scène. |
| `TutorialProgress` | Mémorise (PlayerPrefs) que le tutoriel est terminé. |

Jetons disponibles : `{MoveLeft}`, `{MoveRight}`, `{Up}`, `{Down}`, `{Jump}`, `{Crouch}`, `{Attack}`, `{Interact}` (saisir une pièce de l'arme), `{SwitchZone}` (LT, manette), `{Skip}`, ou n'importe quelle action avec `{Map/Action}` / `{Map/Action:partie}`. Ne jamais écrire une touche en dur dans un texte.

## Ce qui a été touché ailleurs

- `WeaponZoneController` : option **Start Unarmed** et méthode `Equip()`, qui donne l'arme de la difficulté.
- `HeldWeaponVisual` : rien en main tant que le joueur n'a pas d'arme.
- `LevelSession` : option **Infinite Lives**. Une mort ramène au dernier checkpoint du tutoriel, sans compteur de vies.
- `PlayerController` : propriété `FaceCrosshair`.
- `MainMenu` : « Jouer » lance la cinématique d'ouverture (champ **Intro Scene**), qui enchaîne sur le tutoriel (champ **Tutorial Scene**), puis le premier niveau.

## Morts et checkpoints

Le système de mort habituel est utilisé, en vies infinies. Le tutoriel a trois checkpoints : avant les épines (index 1), avant le champignon (index 2) et après la première porte (index 3). Une mort pendant la partie arme reprend au troisième, l'incident se redéclenche au premier tir. Une mort avant le premier repart du début du tutoriel, jamais de la cinématique.

## Brancher la suite (point d'entrée)

À la fin (porte de fin de niveau passée, événement `LevelExit.Entered`), `TutorialManager` :

1. donne l'arme si le joueur n'en avait pas (`WeaponZoneController.Equip()`) ;
2. marque le tutoriel comme fait (`TutorialProgress`) ;
3. déclenche l'événement C# `TutorialManager.TutorialCompleted` et l'UnityEvent **On Tutorial Completed** (Inspector, objet `Tutoriel`) ;
4. la porte charge le 1er niveau (son champ **Next Scene**). Si le tutoriel est terminé par code (`CompleteTutorial()`), **Next Scene** du `TutorialManager` est chargée après **Next Scene Delay** (3 s).

Pour enchaîner sur autre chose (dialogue, cinématique, autre niveau) :

- par code : `TutorialManager.TutorialCompleted += MaMethode;` (penser à se désabonner) ;
- dans l'Inspector : ajouter un appel dans **On Tutorial Completed** et vider **Next Scene** si l'enchaînement s'en charge.

`TutorialManager.Current.CompleteTutorial()` termine le tutoriel depuis un autre script.

## Rejouer le tutoriel

« Jouer » au menu principal lance toujours la cinématique d'ouverture (`Intro`, à passer en maintenant Échap ou Menu), puis le tutoriel ; son bouton « Passer le tutoriel » mène directement au niveau suivant.
