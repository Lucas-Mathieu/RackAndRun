# Tutoriel

Parcours linéaire vers la droite, dans le décor du niveau 1 de la jungle. Le joueur commence **sans arme** et apprend, une instruction à la fois :

| # | Étape | Instruction (modifiable) | Réussie quand… |
|---|---|---|---|
| 1 | Se déplacer | `{MoveLeft} {MoveRight} : se déplacer` | il a parcouru 3 m |
| 2 | Sauter | `{Jump} : sauter` | il saute (talus de 2 cases) |
| 3 | Monter sur une plateforme | `{Jump} : saute sur la plateforme` | il se pose sur une planche |
| 4 | Descendre d'une plateforme | `{Down} : descends de la plateforme` | il traverse la passerelle vers le bas |
| 5 | S'accroupir | `Maintiens {Crouch} pour passer sous les troncs` | il s'accroupit |
| 6 | Sauter les épines | `{Jump} : saute par-dessus les épines` | il a dépassé la fosse |
| 7 | Rebondir | `{Jump} : saute sur le champignon pour rebondir` | il se pose sur le plateau haut |
| 8 | Ramasser l'arme | `{MoveRight} : avance jusqu'à l'arme pour la ramasser` | il marche sur l'arme |

Une instruction apparaît quand le joueur entre dans sa zone et disparaît quand l'action est faite ou quand il sort de la zone.

## Scène

- `Assets/Scenes/Tutoriel_Jungle.unity`, construite par **Tools › Rack & Run › Créer la scène Tutoriel (jungle)** (`Assets/Editor/TutorialSceneBuilder.cs`). Elle est copiée de `Demo_JungleMap` (décor, tuiles, joueur, zone de l'arme), puis vidée de ses ennemis et redessinée avec les mêmes tuiles.
- **Reconstruire la scène efface les réglages faits à la main dedans.** Le tracé se change dans le constructeur ; les textes et réglages, dans les composants après reconstruction.
- Tester directement : **Tools › Preview › 4 - Parcours du tutoriel**. Relancer le menu arrête le Play mode.

## Scripts (`RackAndRun.Tutorial`)

| Script | Rôle |
|---|---|
| `TutorialManager` | Chef d'orchestre. Joueur sans arme au départ (pas de viseur, il regarde dans le sens de la marche), fin du tutoriel, scène suivante. |
| `TutorialPromptTrigger` | Une zone (Collider2D) = une instruction + l'action qui la réussit (`TutorialGoal`). |
| `TutorialPromptDisplay` | Bandeau en haut de la zone de jeu. Les touches sont dessinées dans des encadrés. |
| `InputPromptResolver` | Remplace les jetons `{Jump}`, `{MoveRight}`… par les vraies touches : touches redéfinies dans les options, disposition du clavier (AZERTY), manette, noms en français. Mise à jour en direct. |
| `EmptyWeaponZonePanel` | Remplit la zone de l'arme d'un message tant que le joueur n'a pas d'arme. |
| `WeaponPickup` | L'arme au sol, celle de la difficulté choisie (Glock 17, M16 ou M590). On la ramasse en marchant dessus. |
| `TutorialProgress` | Mémorise (PlayerPrefs) que le tutoriel est terminé. |

Jetons disponibles : `{MoveLeft}`, `{MoveRight}`, `{Up}`, `{Down}`, `{Jump}`, `{Crouch}`, `{Attack}`, `{Skip}`, ou n'importe quelle action avec `{Map/Action}` / `{Map/Action:partie}`. Ne jamais écrire une touche en dur dans un texte.

## Ce qui a été touché ailleurs

- `WeaponZoneController` : option **Start Unarmed** et méthode `Equip()`, qui donne l'arme de la difficulté.
- `HeldWeaponVisual` : rien en main tant que le joueur n'a pas d'arme.
- `LevelSession` : option **Infinite Lives**. Une mort ramène au dernier checkpoint du tutoriel, sans compteur de vies.
- `PlayerController` : propriété `FaceCrosshair`.
- `MainMenu` : « Jouer » mène au tutoriel tant qu'il n'a pas été terminé (champ **Tutorial Scene**), puis directement au premier niveau.

## Morts et checkpoints

Le système de mort habituel est utilisé, en vies infinies. Le tutoriel a deux checkpoints : avant les épines (index 1) et avant le champignon (index 2). Une mort avant le premier repart du début du tutoriel, jamais de la cinématique.

## Brancher la suite (point d'entrée)

À la fin (arme ramassée), `TutorialManager` :

1. donne l'arme (`WeaponZoneController.Equip()`) et réactive le viseur ;
2. marque le tutoriel comme fait (`TutorialProgress`) ;
3. déclenche l'événement C# `TutorialManager.TutorialCompleted` et l'UnityEvent **On Tutorial Completed** (Inspector, objet `Tutoriel`) ;
4. après **Next Scene Delay** (3 s), charge **Next Scene** (`Demo_JungleMap` par défaut). Champ vide = on reste dans le tutoriel.

Pour enchaîner sur autre chose (dialogue, cinématique, autre niveau) :

- par code : `TutorialManager.TutorialCompleted += MaMethode;` (penser à se désabonner) ;
- dans l'Inspector : ajouter un appel dans **On Tutorial Completed** et vider **Next Scene** si l'enchaînement s'en charge.

`TutorialManager.Current.CompleteTutorial()` termine le tutoriel depuis un autre script.

## Rejouer le tutoriel

Une fois terminé, il n'est plus proposé. Pour le rejouer depuis le menu principal, utiliser **Tools › Rack & Run › Réinitialiser le tutoriel**, ou appeler `TutorialProgress.Reset()`.
