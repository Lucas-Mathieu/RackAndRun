# Le niveau souterrain

Le niveau du croquis, « La Mine oubliée », est construit dans `Assets/Scenes/UndergroundMap.unity`.
Tout reste modifiable à la main avec la palette : ajoute, déplace ou efface des tuiles comme tu veux.

## Ce que contient la map (et ce qu'elle ne contient pas)

Le décor : terrain, plateformes, pièges (piques, pieux, lave), lumières, fonds, et les cachettes (tunnels et trous
camouflés) avec leur script d'embuscade. **Aucun joueur et aucun ennemi** : c'est au reste de l'équipe de brancher le
joueur et de mettre les ennemis dans les cachettes. La lave a déjà sa zone `Lava_KillZone`
(dans `UndergroundLevel > Gameplay`), que le jeu reconnaît par son nom comme les zones d'eau de la jungle.

## Le niveau construit

| Zone | x | Ce qu'on y fait |
|------|---|-----------------|
| 1 · Entrée de la mine | 0 à 25 | étais en bois, échafaudage, voie ferrée cassée au-dessus d'une fosse à pieux, entrée de tunnel |
| 2 · Grotte de cristaux | 26 à 51 | trois marches (+1, +2, +2) entre des pieux, piques au plafond, trou camouflé en haut |
| 3 · Donjon | 52 à 77 | fosse à piques sur toute la longueur, deux dalles de pierre, trou camouflé sur le rebord |
| 4 · Cœur de magma | 78 à 107 | bassin de lave et trois piliers, tunnel, puis l'arche de fin |

La fin du niveau est une **arche de pierre** (`UndergroundLevel > Gameplay > Goal_Shrine`, x = 104,5), comme le
portique de la jungle et le temple de l'eau : même nom et même zone de déclenchement (2 × 2,5 cases), pour que le
code de fin de niveau la reconnaisse. Le prefab est dans `Assets/Underground/Prefabs/Goal_Shrine.prefab`.

On marche à y = 1 ; les plateformes montent jusqu'à y = 7 au plus, pour que le joueur ne se cogne jamais au plafond.

### L'ambiance (objet `UndergroundLevel > Lights`)

- **Global Light 2D** : la pénombre bleutée de toute la grotte. Monte son *Intensity* (0,2) pour éclaircir le niveau.
- **Halo caméra** : une lumière douce qui suit l'écran ; le centre reste lisible et les bords s'assombrissent.
- Une lumière par lanterne, torche, cristal, champignon et sur la lave. Le petit script visuel **Light Flicker** les fait vaciller.
- Pour éclairer un décor que tu ajoutes : duplique une lumière voisine (Ctrl/Cmd + D) et place-la dessus.
- Fonds : galeries lointaines et pont de rails sur tréteaux ; les braises flottent partout et des étincelles montent
  de la lave. Des rochers noirs au premier plan existent mais sont désactivés (`Background > 9b_ForegroundRocks`) :
  ils passaient devant le sol comme des ombres décalées.

### Fichiers

- Scène : `Assets/Scenes/UndergroundMap.unity` (calques, collisions, caméra, fonds et lumières réglés)
- Palette : `Assets/Underground/Palette/Underground Palette`
- Croquis du niveau : `Assets/Underground/Croquis_Souterrain.png`

## Cachettes (tunnels et trous camouflés)

Deux prefabs dans `Assets/Underground/Prefabs`, à glisser dans la scène (dans `UndergroundLevel > Gameplay`).
Pose leur point d'origine **sur le sol**, là où marchent les personnages (par exemple x = 48,5 ; y = 6).
Ils ont le script **Enemy Hideout**, mais leur liste **Enemies est vide** : c'est là que l'équipe mettra les ennemis.

| Prefab | Ce qui se passe |
|--------|-----------------|
| `SpiderHole` (trou camouflé) | Une trappe couverte de terre et de feuilles, presque invisible. Quand le joueur approche, elle tremble, s'ouvre, reste ouverte puis se referme, et recommence tant qu'il est à portée. Avec un ennemi dans la liste, il sort du sol quand la trappe s'ouvre, tire sans quitter son trou et replonge avant qu'elle se referme. |
| `TunnelEntrance` (entrée de tunnel) | Une galerie étayée creusée dans la paroi. Sans ennemi, rien ne bouge. Avec des ennemis dans la liste, ils en sortent l'un après l'autre quand le joueur approche, puis se battent normalement. |

Chaque cachette a un point vide `SortieEnnemi`, posé sur le sol : c'est de là que sortent les ennemis.

Réglages (composant **Enemy Hideout**) :
- **Enemies** : les ennemis cachés (prefabs de `Assets/Art/Characters/Enemies`), vide par défaut. Le trou n'utilise que le premier.
- **Trigger Distance / Height** : à quelle distance le joueur les réveille (le cadre rouge, cachette sélectionnée).
- **Warning Time** : le temps où la trappe tremble avant de s'ouvrir, pour prévenir le joueur.
- **Exposed Time / Hidden Time** : combien de temps la trappe reste ouverte (le soldat dehors), puis fermée.
- **Ambush Interval** : le délai entre deux ennemis qui sortent du tunnel.

Le script cherche le joueur par son tag `Player` au lancement : dans la map seule, sans joueur, rien ne bouge.

Dans le niveau : un tunnel à la fin de l'entrée de la mine (x = 24), un trou sur la dernière marche des cristaux
(x = 48,5), un trou sur le rebord de sortie du donjon (x = 75,5) et un tunnel juste avant l'arche de fin (x = 99,5).
Accessoires assortis dans la palette : **pieux de bambou** (`Punji_Up`, ligne des piques, calque `Hazards` : ils
blessent comme les piques), **sacs de sable** et **caisse de munitions** (décor posé, calque `Decor`).

## 1. Ouvrir la palette

1. Ouvre la scène `UndergroundMap`.
2. Menu **Window > 2D > Tile Palette**, puis choisis **Underground Palette** dans la liste en haut.
3. Sous la palette, **Active Tilemap** dit sur quel calque tu peins. Choisis-le selon la tuile :

| Ligne de la palette          | Tuiles                                                              | Active Tilemap | Effet                                         |
|------------------------------|---------------------------------------------------------------------|----------------|-----------------------------------------------|
| en bas                       | piques (haut, bas, gauche, droite)                                  | `Hazards`      | blessent le joueur                            |
| en bas, à droite             | lave (surface animée, puis fond)                                    | `Lava`         | décor : ajoute un `Lava_KillZone` (voir 3)    |
| 2e ligne                     | roche de mine, briques de donjon, roche à cristaux, roche de magma | `Terrain`      | sol, murs, plafond (solides)                  |
| 2e ligne, à droite           | planches de mine, rails, dalle de pierre                            | `Planks`       | plateforme traversable par en dessous         |
| 3e ligne                     | paroi de grotte, mur de briques                                     | `Fond`         | mur du fond, sans collision                   |
| 3e ligne, à droite           | poutres (verticale, horizontale, croisement), torche animée        | `Decor`        | décor                                         |
| 4e ligne                     | cristaux, stalagmite, tonneau, caisse, wagonnet, pioche, champignons, os | `Decor`   | décor **posé** : peins-le sur la case juste au-dessus du sol |
| en haut                      | lanterne, stalactite, chaîne                                        | `Decor`        | décor **suspendu** : peins-le sur la case juste sous le plafond |

Outils : **B** pinceau, **U** rectangle (pour remplir vite), **D** gomme (ou Maj + clic).

- Chaque terrain dessine seul ses bords et ses coins : peins des blocs pleins. Deux terrains différents ne se
  raccordent pas (chacun garde son contour) : tu peux poser un mur de briques sur de la roche.
- Les poutres se raccordent d'une case à l'autre : une colonne de `Beam_V`, une ligne de `Beam_H`, et un
  `Beam_Joint` là où elles se croisent.
- Les grands décors dépassent de leur case ; dans la palette, clique sur leur pied (ou leur attache) pour les prendre.

## 2. Règles de saut

Le joueur saute **3,2 cases** de haut et franchit un trou de **4 cases** au plus.

- Marche de +3 → trou de **2 cases** au plus.
- Marche de +2 → trou de **3 cases** au plus.
- Même hauteur → trou de **4 cases** au plus.
- Laisse au moins **5 cases** libres entre une plateforme et le plafond au-dessus (3,2 de saut + 1,8 de
  personnage), sinon le joueur s'y cogne la tête.

## 3. Lave et zones de mort

La lave peinte n'est qu'une image. Pour qu'elle tue, glisse le prefab
`Assets/Underground/Prefabs/Lava_KillZone` dans la scène (dans `UndergroundLevel > Gameplay`), place-le sur le
bassin et règle sa taille dans **Box Collider 2D > Size**. Ne le renomme pas : le jeu reconnaît les objets dont
le nom finit par « KillZone ».

## 4. Caméra

Sélectionne **Main Camera**, composant **Camera Controller 2D**. Pour ce niveau : **Min X 12**, **Max X 95**
(l'écran va de x = 0 à x = 107) et **Min Y = Max Y = 6** (caméra fixe en hauteur, du fond des fosses au plafond).
Si tu allonges le niveau, augmente **Max X** ; si tu le fais monter, augmente **Max Y**.

## 5. Ordre conseillé (voir le croquis)

1. `Terrain` : sol et plafond de chaque zone (gros rectangles avec **U**), puis creuse les trous à la gomme.
2. Vérifie chaque saut avec les règles ci-dessus.
3. `Planks` : rails, planches et dalles là où il faut une marche ou un pont.
4. `Hazards` et `Lava` : piques et lave, puis un `Lava_KillZone` par bassin.
5. `Fond` : remplis tout l'arrière-plan (des trous dans le mur du fond font des taches sombres à bords en escalier).
6. `Decor` : poutres, lanternes, torches, cristaux…
7. Caméra.

## Menus (Tools > Underground)

- **Build Level (croquis)** : reconstruit le niveau du croquis (efface d'abord les tuiles de `UndergroundMap`, après confirmation).

- **Regenerate Art** : redessine toutes les tuiles (sans toucher à ce que tu as peint).
- **Create Palette** : refait la palette.
- **Create Hideout Prefabs** : refait les prefabs `SpiderHole` et `TunnelEntrance` (sans ennemi).
- **Create Goal Arch Prefab** : refait l'arche de fin `Goal_Shrine`.
- **Create Empty Scene** : crée la scène vide si elle n'existe pas ; **ne remplace jamais** une scène existante.
