# RackAndRun

Run & Gun 2D à scrolling horizontal (références : Metal Slug, Contra), dans une jungle inspirée de la guerre du Vietnam. Sa particularité : le joueur manipule réellement son arme à la souris (rechargement, résolution d'incidents de tir) pendant qu'il se déplace et combat, sans pause.

Répondre à l'utilisateur en français.

## Stack technique

- Unity `6000.3.25f1` (Unity 6), à installer via Unity Hub. La version exacte fait foi dans `ProjectSettings/ProjectVersion.txt`.
- Rendu : URP 17 avec le renderer 2D (`Assets/Settings/Renderer2D.asset`), caméra orthographique.
- Le « 2D » désigne la perspective (vue latérale) : personnages et décors peuvent être des modèles 3D. Dans le renderer 2D, un mesh 3D s'affiche avec le shader `Universal Render Pipeline/Unlit`.
- Entrées : **Input System uniquement** (`activeInputHandler: 1`). L'ancienne API `UnityEngine.Input` lève une exception à l'exécution, ne jamais l'utiliser.
- Actions d'entrée : `Assets/Settings/InputSystem_Actions.inputactions` (maps `Player` et `UI`).
- Packages 2D disponibles : Tilemap (+ extras), Sprite Shape, 2D Animation, importeurs Aseprite et PSD, Timeline, Test Framework.
- Cinemachine n'est **pas** installé.
- Cible : PC, clavier + souris, 1920×1080.

## Piliers de design (à ne jamais casser)

Ces règles viennent du document de design. Toute implémentation qui en contredit une est fausse, même si elle « marche ».

1. **Le déplacement n'est jamais bloqué ni ralenti par l'arme.** Le joueur peut courir, sauter et viser pendant un rechargement, une manipulation ou un incident. Conséquence : le contrôleur du personnage et la logique de l'arme sont deux systèmes indépendants, l'arme ne pilote jamais le mouvement.
2. **Aucune manipulation ne met le jeu en pause.** Tout se passe en temps réel, jamais de `Time.timeScale = 0` ni de ralenti pour l'arme.
3. **Rien n'est automatisé sur l'arme.** Pas de rechargement automatique, pas de résolution automatique d'incident : c'est le joueur qui agit sur les composants.
4. **L'écran est toujours divisé en deux zones**, voir ci-dessous. La zone de l'arme est fixe et ne suit pas le scrolling.
5. **La souris change de rôle selon la zone survolée, sans touche de bascule.** Un clic dans la zone de l'arme ne doit jamais déclencher un tir.
6. **Maniabilité arcade** : réponse immédiate aux commandes, contrôle aérien pendant le saut.

## Référence gameplay

### Écran

| Zone | Part | Contenu |
|---|---|---|
| Principale | 80 % | Niveau, personnage, ennemis, projectiles, décor interactif, barre de vie et infos de jeu |
| Secondaire | 20 % | Vue latérale de l'arme, ses composants cliquables, indications sur son état |

### Personnage

- Vue latérale, déplacement gauche/droite libre, saut avec contrôle aérien.
- Visée à la souris, indépendante de la direction de déplacement.
- Barre de vie : plusieurs impacts pour mourir, dégâts variables selon l'attaque.
- Soins placés par le level design (pas de régénération).
- Mort : retour au dernier checkpoint ou au début de la section.

### Caméra

- Scrolling horizontal **dans les deux sens** : le joueur peut revenir en arrière (contrairement à Metal Slug).
- Zone morte centrée sur le personnage : la caméra ne bouge que lorsqu'il en atteint le bord, à gauche comme à droite.
- Taille et position de la zone morte doivent rester réglables dans l'Inspector.

### Contrôles

| Entrée | Zone de jeu | Zone de l'arme |
|---|---|---|
| Q / D | Gauche / droite | idem |
| Z / S | Haut / bas, selon contexte | idem |
| Espace | Saut | idem |
| Mouvement souris | Visée | Survol / sélection d'un composant |
| Clic gauche | Tir | Interaction avec le composant |

Clavier AZERTY : l'Input System identifie les touches par **position physique** (disposition US). Les bindings existants `<Keyboard>/w`, `a`, `s`, `d` correspondent donc déjà à ZQSD sur un clavier français. Ne pas les remplacer par `<Keyboard>/z` et `<Keyboard>/q`.

### Arme

États : `Prête`, `Tir`, `Rechargement`, `Incident`, `Manipulation`. L'état courant et les actions du joueur déterminent si le tir est possible.

Deux sources d'incidents de fonctionnement :

- **Scénarisés** : déclenchés par le level design pour créer une pression maîtrisée.
- **Dynamiques** : dépendent de l'état et de l'utilisation de l'arme, pour l'imprévisibilité.

### Arsenal

Trois armes seulement, c'est voulu. Chacune a sa propre représentation, ses animations, ses composants interactifs et ses caractéristiques.

| Arme | Type | Rôle |
|---|---|---|
| Glock 17 | Pistolet semi-automatique | Manipulation différente des armes longues |
| M16 | Fusil d'assaut | Expérience Run & Gun la plus traditionnelle |
| M590 | Fusil à pompe | Tir et manipulation distincts |

L'arme n'est pas choisie librement : elle est imposée par le niveau de difficulté. Ne pas ajouter de changement d'arme en jeu.

### Ennemis

L'IA réagit à l'état de l'arme du joueur : pendant un rechargement ou une manipulation, certains ennemis deviennent moins agressifs, d'autres en profitent pour avancer. L'état de l'arme doit donc être lisible par l'IA.

Types prévus : infanterie (distance), assaillants (pression au corps à corps), unités lourdes (résistantes, attaques dangereuses), soutien (contrôle de zone, gêne des déplacements).

## Règles de travail dans Unity

- **Fichiers `.meta`** : chaque asset et chaque dossier sous `Assets/` a le sien. Déplacer ou renommer un asset implique de déplacer son `.meta` avec lui (`git mv` sur les deux), sinon les références par GUID cassent. Ne jamais modifier un GUID. Pour un nouveau script, laisser Unity générer le `.meta`.
- **Ne jamais toucher** `Library/`, `Temp/`, `Logs/`, `UserSettings/` (générés, ignorés par git).
- **Scènes et prefabs** (`.unity`, `.prefab`) : ne pas éditer le YAML à la main sauf demande explicite. Écrire les scripts, puis indiquer à l'utilisateur quoi ajouter ou brancher dans l'éditeur.
- **Packages** : demander avant d'ajouter ou de retirer une entrée de `Packages/manifest.json`.
- **ProjectSettings** : demander avant de modifier (layers, tags, physique, qualité).
- **Valeurs de réglage** (vitesses, zone morte, cadence, probabilités d'incident) : toujours exposées via `[SerializeField]` ou un `ScriptableObject`, jamais codées en dur. Elles seront ajustées en jeu.
- **Données d'armes** : pilotées par des `ScriptableObject`, pour que les trois armes partagent le même code.

## Conventions de code

- C# écrit à la main, pas de Visual Scripting.
- Scripts dans `Assets/Scripts/<Domaine>/` (`Player`, `Weapon`, `Camera`, `Enemies`, `UI`…), scripts d'éditeur dans `Assets/Editor/`.
- Namespace racine `RackAndRun`, suivi du domaine (`RackAndRun.Weapon`).
- Identifiants en anglais, `PascalCase` pour types et méthodes, `_camelCase` pour les champs privés.
- Commentaires et messages de commit en français.
- Champs sérialisés privés (`[SerializeField] private`), pas de champs publics.

## Workflow Git

- **Nom des commits** : format `type: description`, description en français, courte, à l'infinitif ou au nom (`feat: ajout du saut avec contrôle aérien`). Un domaine peut être précisé entre parenthèses : `fix(arme): le clic dans la zone arme ne tire plus`. Types :
  - `feat` : nouvelle fonctionnalité ou nouveau contenu (script de jeu, modèle, scène, niveau)
  - `fix` : correction de bug
  - `refactor` : réorganisation du code sans changement de comportement
  - `docs` : documentation (`AGENTS.md`, README, commentaires)
  - `test` : ajout ou modification de tests
  - `chore` : maintenance (packages, réglages du projet, `.gitignore`, outils)
- **Squash avant push** : sur une branche destinée à une pull request, regrouper les commits en un seul avant de pousser. La PR ne doit contenir qu'un commit propre.

## Vérification

Il n'y a pas de compilation ni de tests possibles sans l'éditeur Unity.

- **Éditeur ouvert** (cas habituel) : le mode batch échoue car le projet est verrouillé. Demander à l'utilisateur de vérifier la Console et de tester en Play mode, et dire clairement que le code n'a pas été compilé.
- **Éditeur fermé** : lancer les tests en mode batch avec l'exécutable Unity de la version du projet. Son emplacement dépend de la machine (Unity Hub l'indique dans l'onglet Installs), ne pas le coder en dur dans le repo.

```
<Unity> -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Logs/test-results.xml -logFile Logs/batch.log
```

Ne pas ajouter `-quit` avec `-runTests`. Remplacer `EditMode` par `PlayMode` pour les tests de jeu.
