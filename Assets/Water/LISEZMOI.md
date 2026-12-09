# Modifier le niveau eau à la main

Scène : `Assets/Scenes/WaterMap.unity`. Tout se modifie dans l'éditeur Unity, sans toucher au code.

> **Attention :** le menu `Tools > Water > Rebuild Level (efface les modifications)` reconstruit le niveau
> d'origine et **efface tout ce que tu as fait à la main**. Une fois que tu personnalises, ne l'utilise plus.

## 1. Peindre le terrain (sol, murs, plateformes fixes)

1. Ouvre `Window > 2D > Tile Palette`.
2. Dans la liste des palettes en haut, choisis **Water Palette**.
3. Choisis le **calque où peindre** dans « Active Tilemap » (sous la palette). La palette est rangée par lignes :

| Ligne de la palette | Tuiles                                                        | Active Tilemap | Effet                                    |
|---------------------|---------------------------------------------------------------|----------------|------------------------------------------|
| en bas              | oursins (haut, bas, gauche, droite)                           | `Hazards`      | blessent le joueur                       |
| en bas, à droite    | eau (surface, puis fond)                                      | `Water`        | décor seulement : ajoute une zone de mort |
| 2e ligne            | roche, sable, pierre de temple, récif de corail               | `Terrain`      | sol / mur solide                         |
| 2e ligne, à droite  | bois flotté, corniche de pierre                               | `Planks`       | plateforme traversable par en dessous    |
| 3e ligne            | varech (animé), coraux, anémone, coquillages                  | `Decor`        | décor, devant la roche, derrière le joueur |
| en haut             | gros rochers de corail, grands varechs                        | `Decor_Fond`   | décor, derrière la roche                 |

4. Outils de la palette : **pinceau** (B) pour peindre, **rectangle** (U) pour remplir une zone,
   **gomme** (D) ou Maj + clic pour effacer.

Peins toujours sur la grille (1 case = 1 unité). Chaque terrain choisit seul ses bords, ses coins et ce qui
pousse dessus : peins des blocs pleins. Deux terrains différents ne se raccordent pas entre eux (chacun garde
son contour), ce qui permet par exemple un mur de temple posé sur le sable.

Un décor se peint **sur la case juste au-dessus du sol** : il est dessiné posé sur le bas de la case.
Les grands décors dépassent de leur case ; dans la palette, clique sur leur pied pour les prendre.

## 2. Poser des objets (geysers, plateformes, méduses…)

Glisse un prefab depuis la fenêtre **Project** jusque dans la vue **Scene**, puis range-le dans l'objet
`WaterLevel > Gameplay` (ou `WaterLevel > Props` pour le décor).

**`Assets/Water/Prefabs/Gameplay`**

| Prefab               | Ce que c'est                                  | Réglages (Inspector)                                               |
|----------------------|-----------------------------------------------|--------------------------------------------------------------------|
| `Geyser`             | jet d'eau qui porte le joueur                 | **Height** (hauteur du jet) ; **Off Duration** > 0 = intermittent ; **Phase** = décalage |
| `FloatingPlatform`   | dalle à bulles qui monte et descend           | **Amplitude**, **Period** (durée d'un aller-retour), **Phase** (0 à 1) |
| `Mushroom_Jellyfish` | méduse qui fait rebondir                      | **Bounce Height** dans le composant Bouncer                       |
| `CrumbleLog`         | dalle de corail (doit s'effondrer)            | -                                                                  |
| `Checkpoint`         | coquillage point de sauvegarde                | `Checkpoint_Start` = point de départ (un seul)                    |
| `Goal_Shrine`        | temple de fin                                 | -                                                                  |
| `Water_KillZone`     | zone de mort invisible (à poser sur l'eau)    | taille dans le **Box Collider 2D**                                 |

**`Assets/Water/Prefabs/Decor`** : varech animé, grands varechs, coraux, anémone, coquillages, rochers, cascade
(étire la cascade avec **Scale Y**).

Ne renomme pas les objets gameplay : le code du jeu les reconnaît à leur nom
(`Mushroom…`, `CrumbleLog`, `Checkpoint`, `Goal_Shrine`, `…KillZone`).

### Repères dans la vue Scene

- Un geyser affiche un rectangle bleu : sa colonne de poussée. Le trait en haut marque la hauteur où les
  pieds du joueur arrivent.
- Une plateforme à bulles **sélectionnée** montre ses deux positions extrêmes.

## 3. Règles pour que les sauts restent faisables

Le joueur saute **3,2 cases** de haut et franchit environ **5 cases** en longueur.

- Marche de 3 cases → trou de **2 cases** au plus.
- Marche de 2 cases → trou de **3 cases** au plus.
- Même hauteur → trou de **4 cases** au plus.
- Méduse : rebond d'environ 9 cases.
- Ne mets pas de bloc juste au-dessus d'un endroit d'où l'on doit sauter : le joueur s'y cogne la tête.

## 4. Si tu agrandis le niveau

La caméra est bornée au puits : sélectionne **Main Camera**, composant **Camera Controller 2D**, et change
**Min/Max X** et **Min/Max Y** pour qu'elle te suive dans les nouvelles zones.

## Modifier tous les exemplaires d'un objet

Ouvre le prefab (double-clic dans `Assets/Water/Prefabs`) et modifie-le : tous les exemplaires du niveau
suivent. Pour ne modifier qu'un seul exemplaire, change-le directement dans la scène.
