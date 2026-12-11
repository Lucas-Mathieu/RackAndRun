using System.Collections.Generic;
using RackAndRun.Cinematic;
using RackAndRun.Visuals;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RackAndRun.EditorTools
{
    /// <summary>
    /// Construit la scène de la cinématique d'ouverture (Assets/Scenes/Intro.unity), phase A : la soute de l'avion.
    /// Les soldats sont des copies du joueur de la scène source (même modèle en cubes et même style pixel art).
    /// Relancer le menu reconstruit la scène de zéro : les réglages faits à la main dans cette scène sont perdus,
    /// il vaut mieux changer les valeurs ci-dessous ou dans les composants des séquences après reconstruction.
    /// </summary>
    public static class IntroSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Intro.unity";
        // Scène chargée à la fin de la cinématique, ou quand le joueur la passe.
        private const string NextScene = "Tutoriel_Jungle";
        // Scène d'où l'on copie le modèle du soldat (l'objet tagué Player et son enfant Visual).
        private const string SourceScene = "Assets/Scenes/Demo_JungleMap.unity";
        private const string ArtFolder = "Assets/Art/Cinematic/";
        private const string FxFolder = "Assets/Art/Characters/Enemies/Sprites/";
        private const string UnlitMaterial = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
        private const float PixelsPerUnit = 16f;

        // Repères de la soute (Soute.png : 320 × 144 px, posée avec son coin bas gauche à l'origine).
        private const float FloorY = 20f / PixelsPerUnit;          // plancher, 124 px depuis le haut
        private static readonly Vector2 DoorPosition = new Vector2(271f / PixelsPerUnit, FloorY);
        private const float DoorX = 18.1f;                          // seuil de la porte, d'où l'on saute
        private const float FireX = 8.05f;                          // entre les deux banquettes
        // Ouverture de la porte (Soute_PorteOuverte.png : 38 px de large) et seuil, découpé dans Soute.png.
        private const float DoorCenterX = (271f + 19f) / PixelsPerUnit;
        private static readonly RectInt DoorSillPixels = new RectInt(268, 0, 44, 20);
        // Ordres de rendu : paroi -50, ciel de la porte -49, soldat qui saute -48, seuil -47.
        private const int JumpingOrder = -48;
        private const int SillOrder = -47;
        // Sacs de parachute accrochés au-dessus de chaque place (hauteur du centre du sac au-dessus du plancher).
        private const float PackHeight = 2.2f;

        // Haut des banquettes (rambarde rouge), où les explosions secondaires mettent le feu.
        private const float BenchTopY = 3.45f;

        // Explosions secondaires : délai après l'impact, position de l'explosion, foyer allumé, force.
        private static readonly (float Delay, Vector2 Blast, Vector2 Fire, float Strength)[] SecondaryBlasts =
        {
            (1.6f, new Vector2(11.75f, 4.6f), new Vector2(11.75f, BenchTopY), 0.6f),
            (2.7f, new Vector2(3.75f, 4.8f), new Vector2(3.75f, BenchTopY), 0.5f),
            (3.7f, new Vector2(15.4f, 4.4f), new Vector2(15.4f, BenchTopY), 0.75f),
            (5.0f, new Vector2(6.9f, 4.8f), new Vector2(6.9f, BenchTopY), 0.5f),
        };

        // Phase B : le ciel est posé loin de la soute, caché jusqu'à son tour.
        private static readonly Vector2 SkyCenter = new Vector2(200f, 0f);
        // Voile : le pivot est le point d'attache des élévateurs (4 px au-dessus du bas de l'image de 60 px).
        private static readonly Vector2 CanopyPivot = new Vector2(0.5f, 4f / 60f);
        private const float CanopyCenterHeight = 2.3f;    // du point d'attache au centre de la voile
        private const float ShoulderHeight = 1.3f;        // des pieds du soldat à ses épaules

        // Parachutistes de la phase B : nom, position de départ (par rapport au centre du ciel), voile ouverte,
        // dérive, regarde à gauche. Les rafales qui en abattent certains sont dans PhaseBHits.
        private static readonly (string Name, Vector2 Start, bool Open, float Drift, bool FaceLeft)[] Paratroopers =
        {
            ("Para_1", new Vector2(-5.5f, -14.5f), true, 0.1f, false),
            ("Para_2", new Vector2(4.5f, -9f), true, -0.1f, true),
            ("Para_3", new Vector2(5f, -16f), true, -0.2f, true),
            ("Para_4", new Vector2(-6.5f, -20f), true, 0.1f, false),
        };

        // Rafales : parachutiste visé (index ci-dessus), moment (s après le début de la phase B), nombre de balles.
        private static readonly (int Target, float Time, int Shots)[] PhaseBHits =
        {
            (1, 2.0f, 5),
            (2, 6.5f, 6),
        };

        // Soldats : abscisse, regarde à gauche, rôle.
        private enum Role { Crew, Jumper, Hero }

        private static readonly (string Name, float X, bool FaceLeft, Role Role)[] Soldiers =
        {
            ("Soldat_1", 1.6f, false, Role.Crew),
            ("Soldat_2", 3.4f, true, Role.Crew),
            ("Soldat_3", 5.2f, false, Role.Jumper),
            ("Joueur", 10.2f, false, Role.Hero),
            ("Soldat_4", 12.4f, true, Role.Jumper),
            ("Soldat_5", 14.6f, false, Role.Jumper),
        };

        [MenuItem("Tools/Rack & Run/Créer la scène Intro (cinématique)")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            ImportSprite(ArtFolder + "Soute.png", SpriteAlignment.BottomLeft);
            ImportSprite(ArtFolder + "Soute_PorteOuverte.png", SpriteAlignment.BottomLeft);
            ImportSprite(ArtFolder + "Portefeuille.png", SpriteAlignment.Center);
            ImportSprite(ArtFolder + "Ciel.png", SpriteAlignment.Center);
            ImportSprite(ArtFolder + "Nuages_Loin.png", SpriteAlignment.Center);
            ImportSprite(ArtFolder + "Nuages_Proches.png", SpriteAlignment.Center);
            ImportSprite(ArtFolder + "Jungle_Vue_Aerienne.png", SpriteAlignment.TopCenter);
            ImportSprite(ArtFolder + "Avion_Exterieur.png", SpriteAlignment.Center);
            ImportSprite(ArtFolder + "Parachute_Voile.png", SpriteAlignment.Custom, CanopyPivot);
            ImportSprite(ArtFolder + "Parachute_Voile_Dechiree.png", SpriteAlignment.Custom, CanopyPivot);

            Sprite hold = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "Soute.png");
            Sprite openDoor = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "Soute_PorteOuverte.png");
            Sprite wallet = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "Portefeuille.png");
            Sprite[] fire = LoadFrames(FxFolder + "FireZone_", 4);
            Sprite[] explosion = LoadFrames(FxFolder + "Explosion_", 7);
            var material = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterial);
            if (hold == null || openDoor == null || wallet == null)
            {
                EditorUtility.DisplayDialog("Scène Intro", "Images de la soute introuvables dans " + ArtFolder, "OK");
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject template = CopySoldierTemplate(scene);
            if (template == null)
            {
                EditorUtility.DisplayDialog("Scène Intro", "Joueur introuvable dans " + SourceScene + " (objet tagué Player avec un enfant Visual).", "OK");
                return;
            }

            // Caméra : même rendu pixel art que le jeu, mais plein écran (pas de zone de l'arme pendant la cinématique).
            var cameraGo = new GameObject("Camera", typeof(Camera), typeof(AudioListener));
            cameraGo.tag = "MainCamera";
            cameraGo.transform.position = new Vector3(7.5f, 4.5f, -10f);
            var camera = cameraGo.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 4.2f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(0x1A, 0x14, 0x10, 0xFF);
            var pixelPerfect = cameraGo.AddComponent<PixelPerfectCamera>();
            SetFields(pixelPerfect, so =>
            {
                so.FindProperty("m_AssetsPPU").intValue = 16;
                so.FindProperty("m_RefResolutionX").intValue = 240;
                so.FindProperty("m_RefResolutionY").intValue = 135;
            });
            var cinematicCamera = cameraGo.AddComponent<CinematicCamera>();
            SetFields(cinematicCamera, so =>
            {
                so.FindProperty("_clampX").boolValue = true;
                so.FindProperty("_xLimits").vector2Value = new Vector2(7.5f, 12.5f);
            });

            // Décor.
            SpriteRenderer holdRenderer = CreateSprite("Soute", hold, Vector2.zero, -50, material, null);
            GameObject openDoorGo = CreateSprite("PorteOuverte", openDoor, DoorPosition, -49, material, holdRenderer.transform).gameObject;
            openDoorGo.SetActive(false);
            // Seuil de la porte : passe devant les soldats qui sautent, qui disparaissent dessous.
            var sill = new GameObject("Seuil_Porte", typeof(SpriteRenderer));
            sill.transform.SetParent(holdRenderer.transform, false);
            // Les soldats sont des cubes qui écrivent la profondeur : le seuil doit être plus près de la caméra qu'eux.
            sill.transform.localPosition = new Vector3(0f, 0f, -1f);
            var sillRenderer = sill.GetComponent<SpriteRenderer>();
            sillRenderer.sortingOrder = SillOrder;
            if (material != null)
            {
                sillRenderer.sharedMaterial = material;
            }

            var slice = sill.AddComponent<SpriteSlice>();
            SetFields(slice, so =>
            {
                so.FindProperty("_source").objectReferenceValue = hold;
                so.FindProperty("_pixelRect").rectIntValue = DoorSillPixels;
            });

            // Feu, explosion et fumée de l'impact (sprites existants du jeu).
            var effects = new GameObject("Effets_Impact").transform;
            // Grossissement entier (x2) : le foyer principal et la première explosion restent nets.
            GameObject fireGo = CreateAnimatedSprite("Feu", fire, 0.12f, true, new Vector2(FireX, FloorY), 6, material, effects);
            fireGo.transform.localScale = new Vector3(2f, 2f, 1f);
            fireGo.SetActive(false);
            GameObject blastGo = CreateAnimatedSprite("Explosion", explosion, 0.08f, false, new Vector2(FireX, FloorY), 9, material, effects);
            blastGo.transform.localScale = new Vector3(2f, 2f, 1f);
            blastGo.SetActive(false);

            // Explosions secondaires : chacune met le feu à une banquette (derrière les sacs, à l'ordre 4).
            var secondaryBlasts = new List<(float Delay, GameObject Blast, GameObject Fire, float Strength)>();
            for (int i = 0; i < SecondaryBlasts.Length; i++)
            {
                (float delay, Vector2 blastAt, Vector2 fireAt, float strength) = SecondaryBlasts[i];
                GameObject wallFire = CreateAnimatedSprite("Feu_Banquette_" + (i + 1), fire, 0.12f, true, fireAt, 4, material, effects);
                wallFire.SetActive(false);
                GameObject secondary = CreateAnimatedSprite("Explosion_" + (i + 1), explosion, 0.08f, false, blastAt, 9, material, effects);
                secondary.SetActive(false);
                secondaryBlasts.Add((delay, secondary, wallFire, strength));
            }
            Sprite[] smokeSprites = { explosion[4], explosion[5], explosion[6] };
            SmokeEmitter fireSmoke = CreateSmoke("Fumee_Feu", smokeSprites, new Vector2(FireX, FloorY + 0.6f), new Vector2(-0.5f, 1.2f), 3.5f, material, effects);
            SmokeEmitter ceilingSmoke = CreateSmoke("Fumee_Plafond", smokeSprites, new Vector2(11f, 7.6f), new Vector2(-1.2f, -0.05f), 2.5f, material, effects);

            // Soldats.
            var actorsRoot = new GameObject("Soldats").transform;
            CinematicActor hero = null;
            var crew = new List<CinematicActor>();
            var jumpers = new List<CinematicActor>();
            foreach ((string name, float x, bool faceLeft, Role role) in Soldiers)
            {
                CinematicActor actor = CreateActor(template, name, x, faceLeft, role == Role.Hero ? ActorPose.SitLookDown : ActorPose.Sit, actorsRoot);
                switch (role)
                {
                    case Role.Hero: hero = actor; break;
                    case Role.Jumper: jumpers.Add(actor); break;
                    default: crew.Add(actor); break;
                }
            }

            // Les plus proches de la porte sautent en premier.
            jumpers.Sort((a, b) => b.transform.position.x.CompareTo(a.transform.position.x));
            PhaseB phaseB = BuildPhaseB(template, material, fire, explosion);
            Object.DestroyImmediate(template);

            // Sacs de parachute accrochés au-dessus de la place de ceux qui sautent, et du joueur.
            var packsRoot = new GameObject("Parachutes").transform;
            var jumperPacks = new List<ParachutePack>();
            foreach (CinematicActor jumper in jumpers)
            {
                jumperPacks.Add(CreatePack("Parachute_" + jumper.name, jumper.transform.position.x, packsRoot));
            }

            ParachutePack heroPack = hero != null ? CreatePack("Parachute_Joueur", hero.transform.position.x, packsRoot) : null;
            var doorExit = DoorExit.Default;
            doorExit.CenterX = DoorCenterX;
            doorExit.SillY = FloorY;
            doorExit.SortingOrder = JumpingOrder;

            // Cinématique : contrôleur, surcouche d'écran et séquences.
            var root = new GameObject("Cinematique");
            var overlay = root.AddComponent<CinematicOverlay>();
            var controller = root.AddComponent<CinematicController>();

            var calm = CreateSequence<CalmSequence>("1_Calme", root.transform);
            SetFields(calm, so =>
            {
                so.FindProperty("_closeUpCaption").stringValue = "Ma bien-aimée…";
                so.FindProperty("_camera").objectReferenceValue = cinematicCamera;
                so.FindProperty("_hero").objectReferenceValue = hero;
                so.FindProperty("_cameraStart").vector2Value = new Vector2(7.5f, 4.5f);
                so.FindProperty("_cameraEnd").vector2Value = new Vector2(10.5f, 4.5f);
                so.FindProperty("_closeUp").objectReferenceValue = wallet;
            });

            var impact = CreateSequence<ImpactSequence>("2_Impact", root.transform);
            SetFields(impact, so =>
            {
                so.FindProperty("_camera").objectReferenceValue = cinematicCamera;
                so.FindProperty("_hero").objectReferenceValue = hero;
                SetArray(so.FindProperty("_crew"), crew.ToArray());
                SetArray(so.FindProperty("_jumpers"), jumpers.ToArray());
                SetArray(so.FindProperty("_jumperPacks"), jumperPacks.ToArray());
                SetDoorExit(so.FindProperty("_doorExit"), doorExit);
                SerializedProperty blasts = so.FindProperty("_secondaryBlasts");
                blasts.arraySize = secondaryBlasts.Count;
                for (int i = 0; i < secondaryBlasts.Count; i++)
                {
                    SerializedProperty entry = blasts.GetArrayElementAtIndex(i);
                    entry.FindPropertyRelative("Delay").floatValue = secondaryBlasts[i].Delay;
                    entry.FindPropertyRelative("Blast").objectReferenceValue = secondaryBlasts[i].Blast;
                    entry.FindPropertyRelative("Duration").floatValue = explosion.Length * 0.08f;
                    SetArray(entry.FindPropertyRelative("Fires"), new Object[] { secondaryBlasts[i].Fire });
                    entry.FindPropertyRelative("Strength").floatValue = secondaryBlasts[i].Strength;
                }

                so.FindProperty("_openDoor").objectReferenceValue = openDoorGo;
                so.FindProperty("_doorCameraPosition").vector2Value = new Vector2(12.5f, 4.5f);
                so.FindProperty("_doorX").floatValue = DoorX;
                so.FindProperty("_blast").objectReferenceValue = blastGo;
                so.FindProperty("_blastDuration").floatValue = explosion.Length * 0.08f;
                SetArray(so.FindProperty("_fires"), new Object[] { fireGo });
                SetArray(so.FindProperty("_smoke"), new Object[] { fireSmoke, ceilingSmoke });
            });

            var jump = CreateSequence<JumpSequence>("3_Saut", root.transform);
            SetFields(jump, so =>
            {
                so.FindProperty("_camera").objectReferenceValue = cinematicCamera;
                so.FindProperty("_hero").objectReferenceValue = hero;
                so.FindProperty("_doorX").floatValue = DoorX;
                so.FindProperty("_parachutePack").objectReferenceValue = heroPack;
                SetDoorExit(so.FindProperty("_doorExit"), doorExit);
            });

            var fall = CreateSequence<FallSequence>("4_Chute", root.transform);
            SetFields(fall, so =>
            {
                so.FindProperty("_camera").objectReferenceValue = cinematicCamera;
                so.FindProperty("_sky").objectReferenceValue = phaseB.Sky;
                so.FindProperty("_cameraPosition").vector2Value = SkyCenter;
                so.FindProperty("_hero").objectReferenceValue = phaseB.Hero;
                so.FindProperty("_weapon").objectReferenceValue = phaseB.Weapon;
                so.FindProperty("_groundFire").objectReferenceValue = phaseB.GroundFire;
                so.FindProperty("_flak").objectReferenceValue = phaseB.Flak;
                so.FindProperty("_jungle").objectReferenceValue = phaseB.Jungle;
                SerializedProperty hits = so.FindProperty("_hits");
                hits.arraySize = PhaseBHits.Length;
                for (int i = 0; i < PhaseBHits.Length; i++)
                {
                    SerializedProperty entry = hits.GetArrayElementAtIndex(i);
                    entry.FindPropertyRelative("Target").objectReferenceValue = phaseB.Others[PhaseBHits[i].Target];
                    entry.FindPropertyRelative("Time").floatValue = PhaseBHits[i].Time;
                    entry.FindPropertyRelative("Shots").intValue = PhaseBHits[i].Shots;
                }
            });

            SetFields(controller, so =>
            {
                SetArray(so.FindProperty("_sequences"), new Object[] { calm, impact, jump, fall });
                so.FindProperty("_overlay").objectReferenceValue = overlay;
                so.FindProperty("_nextScene").stringValue = NextScene;
                so.FindProperty("_skipScene").stringValue = NextScene;
            });

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[Intro] Scène construite : " + ScenePath);
        }

        private struct PhaseB
        {
            public SkyScene Sky;
            public Paratrooper Hero;
            public Paratrooper[] Others;
            public SkyFaller Weapon;
            public GroundFire GroundFire;
            public FlakField Flak;
            public Transform Jungle;
        }

        // Phase B : ciel, nuages en parallaxe, jungle au loin, avion en feu, parachutistes, DCA et tirs du sol.
        // Tout est sous une racine inactive, posée loin de la soute ; la séquence de chute l'active.
        private static PhaseB BuildPhaseB(GameObject template, Material material, Sprite[] fire, Sprite[] explosion)
        {
            Sprite skySprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "Ciel.png");
            Sprite farClouds = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "Nuages_Loin.png");
            Sprite nearClouds = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "Nuages_Proches.png");
            Sprite jungle = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "Jungle_Vue_Aerienne.png");
            Sprite planeSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "Avion_Exterieur.png");
            Sprite canopy = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "Parachute_Voile.png");
            Sprite torn = AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + "Parachute_Voile_Dechiree.png");

            var rootGo = new GameObject("Phase_B_Ciel");
            rootGo.transform.position = SkyCenter;
            var sky = rootGo.AddComponent<SkyScene>();
            Transform root = rootGo.transform;

            // Fond, du plus loin au plus proche : ciel, jungle, nuages lointains, avion.
            CreateSprite("Ciel", skySprite, SkyCenter, -60, material, root);

            // La jungle est hors champ pendant la chute libre ; la séquence la fait monter sous voile.
            SpriteRenderer jungleRenderer = CreateSprite("Jungle", jungle, SkyCenter + new Vector2(0f, -8f), -55, material, root);

            CreateLayer("Nuages_Loin", farClouds, -50, 3, 4.5f, 0.35f, 0.25f, 0f, material, root);

            SpriteRenderer planeRenderer = CreateSprite("Avion", planeSprite, SkyCenter + new Vector2(-2f, 2.6f), -45, material, root);
            var planeFaller = planeRenderer.gameObject.AddComponent<SkyFaller>();
            SetFields(planeFaller, so =>
            {
                so.FindProperty("_fallSpeed").floatValue = 4.5f;
                so.FindProperty("_drift").floatValue = 2.2f;
                so.FindProperty("_parallax").floatValue = 0.8f;
            });
            // Le moteur touché, le trou du fuselage et l'emplanture de l'aile brûlent ; traînée de fumée noire.
            // Flammes : la boule de feu des explosions du jeu, en boucle et à demi-taille (2 px deviennent 1 px).
            Sprite[] fireball = { explosion[1], explosion[2], explosion[3], explosion[2] };
            foreach (Vector2 at in new[] { new Vector2(0.95f, 0.15f), new Vector2(0.75f, -0.55f), new Vector2(-0.4f, 0.4f) })
            {
                GameObject flame = CreateAnimatedSprite("Feu_Avion", fireball, 0.09f, true, (Vector2)planeRenderer.transform.position + at, -44, material, planeRenderer.transform);
                flame.transform.localScale = new Vector3(0.5f, 0.5f, 1f);
            }

            SmokeEmitter trail = CreateSmoke("Fumee_Avion", new[] { explosion[4], explosion[5], explosion[6] },
                (Vector2)planeRenderer.transform.position + new Vector2(0.6f, 0.3f), new Vector2(-3.5f, 0.5f), 7f, material, planeRenderer.transform);
            SetFields(trail, so =>
            {
                so.FindProperty("_emitOnStart").boolValue = true;
                so.FindProperty("_sortingOrder").intValue = -46;
                so.FindProperty("_color").colorValue = new Color(0.24f, 0.22f, 0.2f, 0.8f);
                so.FindProperty("_scale").vector2Value = new Vector2(0.5f, 1.8f);
                so.FindProperty("_lifetime").floatValue = 2.6f;
            });

            // DCA.
            var flakGo = new GameObject("DCA");
            flakGo.transform.SetParent(root, false);
            var flak = flakGo.AddComponent<FlakField>();
            SetFields(flak, so =>
            {
                so.FindProperty("_camera").objectReferenceValue = Object.FindFirstObjectByType<CinematicCamera>();
                SetArray(so.FindProperty("_frames"), explosion);
                so.FindProperty("_material").objectReferenceValue = material;
            });

            // Le joueur (voile fermée, sac sur le dos) et les autres parachutistes.
            Paratrooper hero = CreateParatrooper(template, "Joueur_Chute", SkyCenter + new Vector2(-1f, 1.6f), false, 0f, false,
                canopy, torn, material, root, true);
            var others = new Paratrooper[Paratroopers.Length];
            for (int i = 0; i < Paratroopers.Length; i++)
            {
                (string name, Vector2 start, bool open, float drift, bool faceLeft) = Paratroopers[i];
                others[i] = CreateParatrooper(template, name, SkyCenter + start, open, drift, faceLeft, canopy, torn, material, root, false);
            }

            // L'arme perdue : ses sprites sont créés en jeu (arme de la difficulté choisie).
            var weaponGo = new GameObject("Arme_Perdue");
            weaponGo.transform.SetParent(root, false);
            weaponGo.transform.position = new Vector3(SkyCenter.x, SkyCenter.y, -1f);
            var weapon = weaponGo.AddComponent<SkyFaller>();
            SetFields(weapon, so =>
            {
                so.FindProperty("_fallSpeed").floatValue = 5.3f;
                so.FindProperty("_drift").floatValue = 0.5f;
                so.FindProperty("_spin").floatValue = -300f;
            });

            // Tirs du sol.
            var fireGo = new GameObject("Tirs_Sol");
            fireGo.transform.SetParent(root, false);
            var groundFire = fireGo.AddComponent<GroundFire>();
            SetFields(groundFire, so =>
            {
                SetArray(so.FindProperty("_targets"), others);
                so.FindProperty("_material").objectReferenceValue = material;
            });

            // Nuages proches : ils défilent plus vite que les soldats, mais passent derrière eux pour ne jamais les cacher.
            CreateLayer("Nuages_Proches", nearClouds, 5, 2, 9f, 1.3f, 0.5f, 0f, material, root);

            rootGo.SetActive(false);
            return new PhaseB { Sky = sky, Hero = hero, Others = others, Weapon = weapon, GroundFire = groundFire, Flak = flak, Jungle = jungleRenderer.transform };
        }

        private static ScrollingLayer CreateLayer(string name, Sprite sprite, int order, int rows, float spacing, float parallax,
            float wind, float z, Material material, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, z);
            var layer = go.AddComponent<ScrollingLayer>();
            SetFields(layer, so =>
            {
                so.FindProperty("_sprite").objectReferenceValue = sprite;
                so.FindProperty("_material").objectReferenceValue = material;
                so.FindProperty("_sortingOrder").intValue = order;
                so.FindProperty("_rows").intValue = rows;
                so.FindProperty("_rowSpacing").floatValue = spacing;
                so.FindProperty("_parallax").floatValue = parallax;
                so.FindProperty("_wind").floatValue = wind;
            });
            return layer;
        }

        // Parachutiste : la racine est le centre de la voile ; la voile et le soldat pendent dessous.
        private static Paratrooper CreateParatrooper(GameObject template, string name, Vector2 canopyCenter, bool open, float drift,
            bool faceLeft, Sprite canopy, Sprite torn, Material material, Transform parent, bool withPack)
        {
            var rig = new GameObject(name);
            rig.transform.SetParent(parent, false);
            rig.transform.position = canopyCenter;
            SpriteRenderer canopyRenderer = CreateSprite("Voile", canopy, canopyCenter + new Vector2(0f, -CanopyCenterHeight), 6, material, rig.transform);
            CinematicActor actor = CreateActor(template, "Soldat", 0f, faceLeft, open ? ActorPose.Hang : ActorPose.Fall, rig.transform);
            actor.transform.localPosition = new Vector3(0f, -CanopyCenterHeight - ShoulderHeight, 0f);

            ParachutePack pack = null;
            if (withPack)
            {
                var packGo = new GameObject("Parachute_Sac");
                packGo.transform.SetParent(rig.transform, false);
                pack = packGo.AddComponent<ParachutePack>();
            }

            var trooper = rig.AddComponent<Paratrooper>();
            SetFields(trooper, so =>
            {
                so.FindProperty("_actor").objectReferenceValue = actor;
                so.FindProperty("_canopy").objectReferenceValue = canopyRenderer;
                so.FindProperty("_tornCanopy").objectReferenceValue = torn;
                so.FindProperty("_pack").objectReferenceValue = pack;
                so.FindProperty("_drift").floatValue = drift;
                so.FindProperty("_startOpen").boolValue = open;
            });
            return trooper;
        }

        // Copie le visuel du joueur de la scène source dans la scène de destination (inactif, sert de modèle).
        private static GameObject CopySoldierTemplate(Scene destination)
        {
            Scene source = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Additive);
            GameObject copy = null;
            foreach (GameObject root in source.GetRootGameObjects())
            {
                if (!root.CompareTag("Player"))
                {
                    continue;
                }

                Transform visual = root.transform.Find("Visual");
                if (visual == null)
                {
                    continue;
                }

                SceneManager.SetActiveScene(destination);
                copy = Object.Instantiate(visual.gameObject);
                copy.name = "Visual";
                // Instantiate garde la position monde de l'original : on reprend sa place dans le soldat.
                copy.transform.localPosition = visual.localPosition;
                copy.transform.localRotation = visual.localRotation;
                copy.transform.localScale = visual.localScale;
                SceneManager.MoveGameObjectToScene(copy, destination);
                break;
            }

            EditorSceneManager.CloseScene(source, true);
            if (copy == null)
            {
                return null;
            }

            // Contours générés par PixelArtStyle (recréés sur chaque soldat) et armes : retirés de la copie.
            var outlines = new List<GameObject>();
            foreach (Transform t in copy.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith("_Outline"))
                {
                    outlines.Add(t.gameObject);
                }
            }

            foreach (GameObject outline in outlines)
            {
                Object.DestroyImmediate(outline);
            }

            Transform weaponPivot = FindDeep(copy.transform, "WeaponPivot");
            if (weaponPivot != null)
            {
                foreach (Transform gun in weaponPivot)
                {
                    gun.gameObject.SetActive(false);
                }
            }

            copy.SetActive(false);
            return copy;
        }

        private static CinematicActor CreateActor(GameObject template, string name, float x, bool faceLeft, ActorPose pose, Transform parent)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(x, FloorY, 0f);
            GameObject visual = Object.Instantiate(template, root.transform);
            visual.name = "Visual";
            visual.transform.localPosition = template.transform.localPosition;
            visual.SetActive(true);
            root.AddComponent<PixelArtStyle>();
            var actor = root.AddComponent<CinematicActor>();
            SetFields(actor, so =>
            {
                so.FindProperty("_visual").objectReferenceValue = visual.transform;
                so.FindProperty("_startPose").enumValueIndex = (int)pose;
                so.FindProperty("_faceLeft").boolValue = faceLeft;
            });
            return actor;
        }

        private static ParachutePack CreatePack(string name, float x, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, FloorY + PackHeight, 0f);
            return go.AddComponent<ParachutePack>();
        }

        private static void SetDoorExit(SerializedProperty property, DoorExit exit)
        {
            property.FindPropertyRelative("CenterX").floatValue = exit.CenterX;
            property.FindPropertyRelative("SillY").floatValue = exit.SillY;
            property.FindPropertyRelative("SortingOrder").intValue = exit.SortingOrder;
            property.FindPropertyRelative("HopHeight").floatValue = exit.HopHeight;
            property.FindPropertyRelative("HopDuration").floatValue = exit.HopDuration;
            property.FindPropertyRelative("DepthScale").floatValue = exit.DepthScale;
            property.FindPropertyRelative("Gravity").floatValue = exit.Gravity;
            property.FindPropertyRelative("FallDistance").floatValue = exit.FallDistance;
            property.FindPropertyRelative("HideAtEnd").boolValue = exit.HideAtEnd;
        }

        private static T CreateSequence<T>(string name, Transform parent) where T : CinematicSequence
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<T>();
        }

        private static SpriteRenderer CreateSprite(string name, Sprite sprite, Vector2 position, int order, Material material, Transform parent)
        {
            var go = new GameObject(name);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            go.transform.position = position;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            if (material != null)
            {
                renderer.sharedMaterial = material;
            }

            return renderer;
        }

        private static GameObject CreateAnimatedSprite(string name, Sprite[] frames, float frameDuration, bool loop, Vector2 position, int order, Material material, Transform parent)
        {
            SpriteRenderer renderer = CreateSprite(name, frames[0], position, order, material, parent);
            var player = renderer.gameObject.AddComponent<SpriteSequencePlayer>();
            SetFields(player, so =>
            {
                SetArray(so.FindProperty("_frames"), frames);
                so.FindProperty("_frameDuration").floatValue = frameDuration;
                so.FindProperty("_loop").boolValue = loop;
                so.FindProperty("_randomStart").boolValue = loop;
            });
            return renderer.gameObject;
        }

        private static SmokeEmitter CreateSmoke(string name, Sprite[] sprites, Vector2 position, Vector2 velocity, float rate, Material material, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var smoke = go.AddComponent<SmokeEmitter>();
            SetFields(smoke, so =>
            {
                SetArray(so.FindProperty("_sprites"), sprites);
                so.FindProperty("_material").objectReferenceValue = material;
                so.FindProperty("_velocity").vector2Value = velocity;
                // Les images viennent de l'explosion : teintées en gris et allégées pour ne garder que la fumée.
                so.FindProperty("_color").colorValue = new Color(0.42f, 0.40f, 0.38f, 0.55f);
                so.FindProperty("_rate").floatValue = rate;
                so.FindProperty("_scale").vector2Value = new Vector2(0.35f, 1.1f);
                so.FindProperty("_lifetime").floatValue = 2.4f;
            });
            return smoke;
        }

        private static Sprite[] LoadFrames(string prefix, int count)
        {
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                frames[i] = AssetDatabase.LoadAssetAtPath<Sprite>(prefix + i + ".png");
            }

            return frames;
        }

        // Réglages d'import des images pixel art : 16 px par unité, pixels nets, sans compression.
        private static void ImportSprite(string path, SpriteAlignment alignment, Vector2? pivot = null)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                return;
            }

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            bool changed = importer.textureType != TextureImporterType.Sprite
                           || importer.spriteImportMode != SpriteImportMode.Single
                           || !Mathf.Approximately(importer.spritePixelsPerUnit, PixelsPerUnit)
                           || importer.filterMode != FilterMode.Point
                           || importer.mipmapEnabled
                           || importer.textureCompression != TextureImporterCompression.Uncompressed
                           || settings.spriteAlignment != (int)alignment
                           || (pivot.HasValue && settings.spritePivot != pivot.Value)
                           || settings.spriteMeshType != SpriteMeshType.FullRect;
            if (!changed)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)alignment;
            if (pivot.HasValue)
            {
                settings.spritePivot = pivot.Value;
            }

            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static void SetFields(Object target, System.Action<SerializedObject> edit)
        {
            var so = new SerializedObject(target);
            edit(so);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(SerializedProperty array, Object[] values)
        {
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }

            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
