using RackAndRun.Combat;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace RackAndRun.EditorTools
{
    /// <summary>
    /// Menus « Tools/Preview mort/&lt;type&gt; » : ouvre une scène de preview non enregistrée (soldat, décor de la jungle)
    /// et y joue en boucle le clip de mort, en mode édition. Sert à valider chaque animation sans lancer le jeu.
    /// </summary>
    /// <remarks>
    /// La scène n'est jamais enregistrée : aucun fichier .unity n'est créé ni modifié. Les clips sont régénérés à
    /// l'ouverture, donc une modification des poses dans <see cref="PlayerDeathAnimationBuilder"/> se voit aussitôt.
    /// </remarks>
    public static class DeathAnimationPreview
    {
        private const string TileFolder = "Assets/Jungle/Art/TileAssets/";

        // Pause après le clip, avant de reboucler.
        private const float LoopPause = 0.7f;

        /// <summary>
        /// Mouvement montré avant le clip pour situer la mort (chute sur les pics, saut dans le plafond) :
        /// la racine va de <see cref="FromY"/> à <see cref="ToY"/>, en accélérant (chute) ou en ralentissant (saut).
        /// </summary>
        private struct Intro
        {
            public float Duration;
            public float FromY;
            public float ToY;
            public bool Decelerate;
        }

        private const string GrenadePrefabPath = "Assets/Art/Characters/Enemies/Grenade.prefab";
        private const string ExplosionPrefabPath = "Assets/Art/Characters/Enemies/Explosion.prefab";

        // Grenade de la preview : lancée depuis la droite, elle explose devant les pieds du soldat.
        private static readonly Vector3 GrenadeFrom = new Vector3(3.5f, 2.2f, 0f);
        private static readonly Vector3 GrenadeTo = new Vector3(0.7f, 0.15f, 0f);
        private const float GrenadeArcHeight = 1.2f;

        private const string CafardPrefabPath = "Assets/Art/Characters/Enemies/Cafard.prefab";

        // Cafard de la preview : bondit depuis la droite, puis reste agrippé à la poitrine du soldat.
        private static readonly Vector3 CafardFrom = new Vector3(3.2f, 0f, -0.2f);
        private const float CafardLeapHeight = 0.6f;
        // Position sur le buste, dans le repère du corps (x : devant la poitrine, y : le long du buste).
        private static readonly Vector2 CafardOnChest = new Vector2(0.27f, 0.05f);
        // Agitation du cafard pendant la lutte (amplitude en mètres, fréquence en Hz).
        private const float CafardShake = 0.04f;
        // Part de l'inclinaison du buste reprise par le cafard (0 : toujours à plat).
        private const float CafardTilt = 0.12f;
        private const float CafardShakeRate = 9f;

        private const string EnemyBulletPrefabPath = "Assets/Art/Characters/Enemies/EnemyBullet.prefab";

        // Balles de la preview : tirées depuis la droite, elles touchent le buste aux temps d'impact du clip.
        private const float BulletStartX = 4.5f;
        private const float BulletHitX = 0.2f;
        private const float BulletY = 1.25f;
        private const float BulletFlightTime = 0.3f;
        private const float SparkDuration = 0.15f;

        // Ordres d'affichage des démos : eau (JungleLevelBuilder) et personnages (DemoSceneBuilder).
        private const int WaterSortingOrder = 4;
        private const int CharacterSortingOrder = 7;

        private static GameObject _player;
        private static Renderer[] _playerRenderers;
        private static (float Time, float Size)[] _splashEvents;
        private static SpriteRenderer[][] _splashes;
        private static Sprite[] _splashFrames;
        private static float _splashSize, _splashDuration, _splashHeight;
        // Recul en z de la racine du soldat (noyade : derrière le plan de l'eau, comme PlayerHealth.SinkBehindWater).
        private static float _rootZ;
        private static SpriteRenderer[] _bullets;
        private static SpriteRenderer[] _sparks;
        private static Sprite[] _sparkFrames;
        private static GameObject _grenade;
        private static GameObject _cafard;
        private static Transform _torso;
        private static GameObject _explosion;
        private static Vector3 _explosionScale;
        private static float _explosionDuration;
        private static float _explosionStartScale;
        private static AnimationClip _clip;
        private static DeathType _type;
        private static double _startTime;

        [MenuItem("Tools/Preview mort/Spikes (chute dans les pics)")]
        private static void PreviewSpikes() => Open(DeathType.Spikes);

        [MenuItem("Tools/Preview mort/SpikesHead (tête dans les pics du plafond)")]
        private static void PreviewSpikesHead() => Open(DeathType.SpikesHead);

        [MenuItem("Tools/Preview mort/Grenade (explosion)")]
        private static void PreviewGrenade() => Open(DeathType.Grenade);

        [MenuItem("Tools/Preview mort/Bullet (balles)")]
        private static void PreviewBullet() => Open(DeathType.Bullet);

        [MenuItem("Tools/Preview mort/Drowning (noyade)")]
        private static void PreviewDrowning() => Open(DeathType.Drowning);

        [MenuItem("Tools/Preview mort/Cafard (bond d'un cafard)")]
        private static void PreviewCafard() => Open(DeathType.Cafard);

        [MenuItem("Tools/Preview mort/Arrêter la preview")]
        private static void StopFromMenu() => Stop();

        private static void Open(DeathType type)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Preview mort", "Quitte le Play mode avant d'ouvrir la preview.", "OK");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (!Build(type))
            {
                return;
            }

            Selection.activeGameObject = _player;
            SceneView view = SceneView.lastActiveSceneView;
            if (view != null)
            {
                view.in2DMode = true;
                view.Frame(new Bounds(_player.transform.position + Vector3.up * 0.6f, new Vector3(4.5f, 3f, 1f)), false);
            }

            Debug.Log($"[RackAndRun] Preview de la mort « {type} » en boucle. Arrêt : Tools > Preview mort > Arrêter la preview.");
        }

        /// <summary>
        /// Monte la scène de preview et démarre la boucle. Public pour les captures automatiques.
        /// Renvoie faux si le clip de ce type n'existe pas encore.
        /// </summary>
        public static bool Build(DeathType type)
        {
            Stop();
            _rootZ = 0f;
            PlayerDeathAnimationBuilder.BuildAll();
            _clip = PlayerDeathAnimationBuilder.LoadClip(type);
            if (_clip == null)
            {
                EditorUtility.DisplayDialog("Preview mort", $"Pas encore de clip pour la mort « {type} ».", "OK");
                return false;
            }

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildDecor(type);
            _player = BuildPlayer();
            BuildCamera(type);
            if (type == DeathType.Grenade)
            {
                BuildGrenade();
            }

            if (type == DeathType.Bullet)
            {
                BuildBullets();
            }

            if (type == DeathType.Drowning)
            {
                BuildSplashes();
            }

            if (type == DeathType.Cafard)
            {
                BuildCafard();
            }

            _type = type;
            _startTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorSceneManager.activeSceneChangedInEditMode += OnSceneChanged;
            return true;
        }

        /// <summary>Pose la preview à un instant donné de la boucle (chute comprise). Public pour les captures.</summary>
        public static void SampleAt(float loopTime)
        {
            if (_player == null || _clip == null)
            {
                return;
            }

            Intro intro = IntroFor(_type);
            float clipTime = Mathf.Clamp(loopTime - intro.Duration, 0f, _clip.length);

            // Avant l'impact : mouvement d'approche en pose de repos (chute accélérée ou fin de saut qui ralentit).
            float height = intro.ToY;
            if (loopTime < intro.Duration)
            {
                float k = loopTime / intro.Duration;
                float eased = intro.Decelerate ? 1f - (1f - k) * (1f - k) : k * k;
                height = Mathf.Lerp(intro.FromY, intro.ToY, eased);
            }

            _player.transform.position = new Vector3(0f, height, _rootZ);
            _clip.SampleAnimation(_player, clipTime);

            if (_grenade != null)
            {
                SampleGrenade(loopTime, intro.Duration);
            }

            if (_bullets != null)
            {
                SampleBullets(loopTime - intro.Duration);
            }

            if (_type == DeathType.Drowning)
            {
                SampleDrowning(loopTime - intro.Duration);
            }

            if (_cafard != null)
            {
                SampleCafard(loopTime, intro.Duration, clipTime);
            }
        }

        /// <summary>Durée d'un tour de boucle (chute, clip, pause).</summary>
        public static float LoopLength => IntroFor(_type).Duration + (_clip != null ? _clip.length : 0f) + LoopPause;

        public static void Stop()
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorSceneManager.activeSceneChangedInEditMode -= OnSceneChanged;
            _player = null;
            _clip = null;
            _grenade = null;
            _cafard = null;
            _torso = null;
            _explosion = null;
            _bullets = null;
            _sparks = null;
            _splashes = null;
            _playerRenderers = null;
        }

        private static Intro IntroFor(DeathType type)
        {
            switch (type)
            {
                case DeathType.Spikes:
                    // Chute de haut jusqu'au sol, dans les pics.
                    return new Intro { Duration = 0.35f, FromY = 2.2f, ToY = 0f };
                case DeathType.SpikesHead:
                    // Saut depuis le sol : la tête entre dans les pics du plafond pendant la montée.
                    return new Intro { Duration = 0.3f, FromY = -1f, ToY = CeilingContactY, Decelerate = true };
                case DeathType.Drowning:
                    // Chute dans l'eau : la zone mortelle arrête le corps un peu sous la surface (y = 0).
                    return new Intro { Duration = 0.3f, FromY = 1.6f, ToY = -DrowningContactDepth };
                case DeathType.Bullet:
                    // Le soldat attend pendant que la première balle vole jusqu'à lui.
                    return new Intro { Duration = BulletFlightTime, FromY = 0f, ToY = 0f };
                case DeathType.Cafard:
                    // Le soldat attend au sol pendant le bond du cafard.
                    return new Intro { Duration = 0.4f, FromY = 0f, ToY = 0f };
                case DeathType.Grenade:
                    // Le soldat attend au sol pendant que la grenade arrive.
                    return new Intro { Duration = 0.55f, FromY = 0f, ToY = 0f };
                default:
                    return new Intro { Duration = 0f, FromY = 0f, ToY = 0f };
            }
        }

        // Profondeur des pieds sous la surface quand la zone d'eau tue (haut de la zone sous celui de la tuile).
        private const float DrowningContactDepth = 0.4f;

        // Pics du plafond dans la case y = 2 (de 2 à 3) : le haut de la tête (1,8 au-dessus des pieds) y entre un peu.
        private const float CeilingContactY = 0.45f;

        private static void Tick()
        {
            if (_player == null)
            {
                Stop();
                return;
            }

            float time = (float)((EditorApplication.timeSinceStartup - _startTime) % LoopLength);
            SampleAt(time);
            InternalEditorUtility.RepaintAllViews();
        }

        private static void OnPlayModeChanged(PlayModeStateChange state) => Stop();

        private static void OnSceneChanged(Scene from, Scene to) => Stop();

        // Grenade et explosion : les prefabs des ennemis, tels quels (aucun script ne tourne en mode édition).
        private static void BuildGrenade()
        {
            var grenadePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GrenadePrefabPath);
            var explosionPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ExplosionPrefabPath);
            if (grenadePrefab != null)
            {
                _grenade = (GameObject)PrefabUtility.InstantiatePrefab(grenadePrefab);
            }

            if (explosionPrefab != null)
            {
                _explosion = (GameObject)PrefabUtility.InstantiatePrefab(explosionPrefab);
                _explosion.transform.position = GrenadeTo;
                _explosionScale = _explosion.transform.localScale;

                // Durée et taille de départ de l'effet, lues sur son TimedEffect pour le rejouer à l'identique.
                _explosionDuration = 0.25f;
                _explosionStartScale = 0.3f;
                if (_explosion.TryGetComponent(out TimedEffect effect))
                {
                    var so = new SerializedObject(effect);
                    _explosionDuration = so.FindProperty("_duration").floatValue;
                    _explosionStartScale = so.FindProperty("_startScale").floatValue;
                }
            }
        }

        // Grenade en cloche jusqu'au point d'impact, puis l'explosion grossit (comme TimedEffect) et disparaît.
        private static void SampleGrenade(float loopTime, float impactTime)
        {
            bool flying = loopTime < impactTime;
            _grenade.SetActive(flying);
            if (flying)
            {
                float k = loopTime / impactTime;
                Vector3 position = Vector3.Lerp(GrenadeFrom, GrenadeTo, k);
                position.y += GrenadeArcHeight * 4f * k * (1f - k);
                _grenade.transform.position = position;
                _grenade.transform.rotation = Quaternion.Euler(0f, 0f, 540f * k);
            }

            if (_explosion != null)
            {
                float age = loopTime - impactTime;
                bool visible = age >= 0f && age < _explosionDuration;
                _explosion.SetActive(visible);
                if (visible)
                {
                    _explosion.transform.localScale =
                        _explosionScale * Mathf.Lerp(_explosionStartScale, 1f, age / _explosionDuration);
                }
            }
        }

        // Le prefab de l'ennemi tel quel (aucun script ne tourne en mode édition), tourné vers le soldat.
        private static void BuildCafard()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CafardPrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[RackAndRun] {CafardPrefabPath} introuvable : preview sans cafard.");
                return;
            }

            _cafard = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            _torso = _player.transform.Find("Visual/Hips/Torso");
        }

        // Bond en cloche jusqu'à la poitrine, puis le cafard suit le buste (chute comprise) et s'agite pendant la lutte.
        private static void SampleCafard(float loopTime, float impactTime, float clipTime)
        {
            Vector3 chest = ChestPoint(out float angle);
            Vector3 position;
            if (loopTime < impactTime)
            {
                float k = loopTime / impactTime;
                position = Vector3.Lerp(CafardFrom, chest, k);
                position.y += CafardLeapHeight * 4f * k * (1f - k);
                angle = 0f;
            }
            else
            {
                position = chest;
                // S'agite tant que le soldat se débat, puis se calme.
                float struggle = Mathf.Clamp01(1f - (clipTime - 1.2f) / 0.4f);
                position += new Vector3(Mathf.Sin(clipTime * CafardShakeRate * 2f * Mathf.PI),
                    Mathf.Abs(Mathf.Cos(clipTime * CafardShakeRate * Mathf.PI)), 0f) * (CafardShake * struggle);
            }

            _cafard.transform.position = position;
            // Tourné vers la gauche (vers le soldat) et à plat : il reste sur ses pattes, juste penché vers la tête.
            _cafard.transform.rotation = Quaternion.Euler(0f, 0f, angle * CafardTilt) * Quaternion.Euler(0f, 180f, 0f);
        }

        // Point d'accroche sur la poitrine et inclinaison du buste (0 debout, 90 sur le dos).
        private static Vector3 ChestPoint(out float angle)
        {
            angle = 0f;
            if (_torso == null)
            {
                return new Vector3(CafardOnChest.x, 1.1f, -0.2f);
            }

            angle = Vector2.SignedAngle(Vector2.up, _torso.up);
            Vector3 offset = Quaternion.Euler(0f, 0f, angle) * new Vector3(CafardOnChest.x, CafardOnChest.y, 0f);
            Vector3 point = _torso.position + offset;
            point.z = -0.2f;
            return point;
        }

        /// <summary>
        /// Balles et étincelles avec les sprites pixel art de BulletFx (traçante et gerbe d'impact), générés en mémoire
        /// avec la palette réglée sur le prefab de balle ennemie : rien n'est créé sur le disque.
        /// </summary>
        private static void BuildBullets()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyBulletPrefabPath);
            Visuals.PixelSprites.Set sprites = null;
            int sortingOrder = 7;
            if (prefab != null && prefab.TryGetComponent(out Visuals.BulletFx fx))
            {
                var so = new SerializedObject(fx);
                sprites = Visuals.PixelSprites.Get(so.FindProperty("_core").colorValue, so.FindProperty("_flame").colorValue,
                    so.FindProperty("_ember").colorValue, so.FindProperty("_dark").colorValue,
                    so.FindProperty("_tracerLengthPixels").intValue);
                sortingOrder = so.FindProperty("_sortingOrder").intValue;
            }

            if (sprites == null)
            {
                Debug.LogWarning($"[RackAndRun] BulletFx introuvable sur {EnemyBulletPrefabPath} : preview sans balles.");
                return;
            }

            _sparkFrames = sprites.Spark;
            int count = PlayerDeathAnimationBuilder.BulletHitTimes.Length;
            _bullets = new SpriteRenderer[count];
            _sparks = new SpriteRenderer[count];
            for (int i = 0; i < count; i++)
            {
                _bullets[i] = CreateSprite($"Bullet_{i}", sprites.Tracer, sortingOrder);
                // La traçante pointe vers +x : la balle vient de la droite.
                _bullets[i].transform.rotation = Quaternion.Euler(0f, 0f, 180f);
                _sparks[i] = CreateSprite($"Impact_{i}", null, sortingOrder + 1);
                _sparks[i].transform.position = new Vector3(BulletHitX, BulletY + 0.1f * (i - 1), -0.1f);
            }
        }

        private static SpriteRenderer CreateSprite(string name, Sprite sprite, int sortingOrder)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = sortingOrder;
            renderer.gameObject.SetActive(false);
            return renderer;
        }

        // Chaque balle part BulletFlightTime avant son impact, puis sa gerbe d'étincelles joue ses images.
        private static void SampleBullets(float clipTime)
        {
            float[] hits = PlayerDeathAnimationBuilder.BulletHitTimes;
            for (int i = 0; i < hits.Length; i++)
            {
                float flight = (clipTime - (hits[i] - BulletFlightTime)) / BulletFlightTime;
                bool flying = flight >= 0f && flight < 1f;
                _bullets[i].gameObject.SetActive(flying);
                if (flying)
                {
                    float y = BulletY + 0.1f * (i - 1);
                    _bullets[i].transform.position = new Vector3(Mathf.Lerp(BulletStartX, BulletHitX, flight), y, -0.1f);
                }

                float sparkAge = (clipTime - hits[i]) / SparkDuration;
                bool sparking = sparkAge >= 0f && sparkAge < 1f && _sparkFrames != null && _sparkFrames.Length > 0;
                _sparks[i].gameObject.SetActive(sparking);
                if (sparking)
                {
                    _sparks[i].sprite = _sparkFrames[Mathf.Min(_sparkFrames.Length - 1, (int)(sparkAge * _sparkFrames.Length))];
                }
            }
        }

        // Le joueur des démos : racine (porte l'Animator en jeu, donc la racine des chemins des clips) et modèle sous « Visual ».
        private static GameObject BuildPlayer()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerDeathAnimationBuilder.SoldierPrefabPath);
            GameObject model = Object.Instantiate(prefab);

            var player = new GameObject("PreviewPlayer");
            // Même montage que DemoSceneBuilder.CreatePlayer : « Visual » au centre du collider, modèle immobile dans le monde.
            var visual = new GameObject("Visual").transform;
            visual.SetParent(player.transform, false);
            visual.localPosition = PlayerDeathAnimationBuilder.VisualOffset();
            while (model.transform.childCount > 0)
            {
                model.transform.GetChild(0).SetParent(visual, true);
            }

            Object.DestroyImmediate(model);

            // Contours pixel art, comme sur le joueur en jeu.
            player.AddComponent<Visuals.PixelArtStyle>();

            // Même ordre d'affichage que les personnages des démos (devant l'eau tant qu'il vit).
            _playerRenderers = player.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer part in _playerRenderers)
            {
                part.sortingOrder = CharacterSortingOrder;
            }

            // Une seule arme en main (en jeu, HeldWeaponVisual choisit celle de la zone d'arme).
            foreach (Transform t in visual.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Gun_G17" || t.name == "Gun_M590")
                {
                    t.gameObject.SetActive(false);
                }
            }

            return player;
        }

        // Décor fait des tuiles de la jungle : sol plein, et la rangée de pics propre au type de mort.
        private static void BuildDecor(DeathType type)
        {
            if (type == DeathType.Drowning)
            {
                BuildWaterDecor();
                return;
            }

            var grid = new GameObject("Grid").AddComponent<Grid>();
            var tilemap = new GameObject("Tiles").AddComponent<Tilemap>();
            tilemap.transform.SetParent(grid.transform, false);
            tilemap.gameObject.AddComponent<TilemapRenderer>();

            var terrain = AssetDatabase.LoadAssetAtPath<TileBase>(TileFolder + "JungleTerrain.asset");
            var thornsUp = AssetDatabase.LoadAssetAtPath<TileBase>(TileFolder + "Thorns_Up.asset");
            var thornsDown = AssetDatabase.LoadAssetAtPath<TileBase>(TileFolder + "Thorns_Down.asset");

            // Sol : le joueur se tient à y = 0, ou plus bas (y = -1) quand il saute dans le plafond.
            int groundTop = type == DeathType.SpikesHead ? -2 : -1;
            for (int x = -5; x <= 5; x++)
            {
                for (int y = groundTop - 2; y <= groundTop; y++)
                {
                    tilemap.SetTile(new Vector3Int(x, y, 0), terrain);
                }

                // Pics au sol, dans la case où se trouvent les pieds (comme dans les niveaux).
                if (type == DeathType.Spikes && Mathf.Abs(x) <= 3)
                {
                    tilemap.SetTile(new Vector3Int(x, 0, 0), thornsUp);
                }

                // Plafond plein et ses pics tournés vers le bas, sous lui (comme le « plafond épineux » de la jungle).
                if (type == DeathType.SpikesHead)
                {
                    for (int y = 3; y <= 5; y++)
                    {
                        tilemap.SetTile(new Vector3Int(x, y, 0), terrain);
                    }

                    if (Mathf.Abs(x) <= 3)
                    {
                        tilemap.SetTile(new Vector3Int(x, 2, 0), thornsDown);
                    }
                }
            }
        }

        // Bassin d'eau entre deux berges, comme dans la jungle : surface (Water_Top) dans la case y = -1, fond en dessous.
        private static void BuildWaterDecor()
        {
            var grid = new GameObject("Grid").AddComponent<Grid>();
            Tilemap ground = CreateTilemap(grid, "Terrain", 0);
            Tilemap water = CreateTilemap(grid, "Water", WaterSortingOrder);

            var terrain = AssetDatabase.LoadAssetAtPath<TileBase>(TileFolder + "JungleTerrain.asset");
            var waterTop = AssetDatabase.LoadAssetAtPath<TileBase>(TileFolder + "Water_Top.asset");
            var waterDeep = AssetDatabase.LoadAssetAtPath<TileBase>(TileFolder + "Water_Deep.asset");

            for (int x = -6; x <= 6; x++)
            {
                bool bank = Mathf.Abs(x) >= 4;
                for (int y = -7; y <= -1; y++)
                {
                    if (bank || y <= -6)
                    {
                        ground.SetTile(new Vector3Int(x, y, 0), terrain);
                    }
                    else
                    {
                        water.SetTile(new Vector3Int(x, y, 0), y == -1 ? waterTop : waterDeep);
                    }
                }
            }
        }

        private static Tilemap CreateTilemap(Grid grid, string name, int sortingOrder)
        {
            var tilemap = new GameObject(name).AddComponent<Tilemap>();
            tilemap.transform.SetParent(grid.transform, false);
            tilemap.gameObject.AddComponent<TilemapRenderer>().sortingOrder = sortingOrder;
            return tilemap;
        }

        /// <summary>
        /// Éclaboussures aux Animation Events du clip, avec les réglages par défaut de PlayerHealth (lus sur un
        /// composant posé sur le soldat de preview ; son Awake ne tourne pas en mode édition).
        /// </summary>
        private static void BuildSplashes()
        {
            var health = _player.AddComponent<RackAndRun.Player.PlayerHealth>();
            var so = new SerializedObject(health);
            _splashSize = so.FindProperty("_splashSize").floatValue;
            _splashDuration = so.FindProperty("_splashDuration").floatValue;
            _splashHeight = so.FindProperty("_splashHeight").floatValue;
            int droplets = so.FindProperty("_splashDroplets").intValue;
            int sortingOrder = so.FindProperty("_splashSortingOrder").intValue;
            _splashFrames = Visuals.PixelSprites.Get(so.FindProperty("_splashCore").colorValue,
                so.FindProperty("_splashLight").colorValue, so.FindProperty("_splashMid").colorValue,
                so.FindProperty("_splashDark").colorValue, 2).Spark;

            // Le soldat de la preview est noyé d'un bout à l'autre : il passe derrière l'eau tout de suite.
            foreach (Renderer part in _playerRenderers)
            {
                part.sortingOrder = so.FindProperty("_drowningSortingOrder").intValue;
            }

            _rootZ = so.FindProperty("_drowningDepth").floatValue;

            var events = new List<(float, float)>();
            foreach (AnimationEvent evt in AnimationUtility.GetAnimationEvents(_clip))
            {
                if (evt.functionName == PlayerDeathAnimationBuilder.SplashEventName)
                {
                    events.Add((evt.time, evt.floatParameter));
                }
            }

            _splashEvents = events.ToArray();
            _splashes = new SpriteRenderer[_splashEvents.Length][];
            for (int i = 0; i < _splashes.Length; i++)
            {
                _splashes[i] = new SpriteRenderer[droplets];
                for (int d = 0; d < droplets; d++)
                {
                    _splashes[i][d] = CreateSprite($"Splash_{i}_{d}", null, sortingOrder);
                }
            }
        }

        // Gerbes de gouttelettes aux temps des Animation Events, sur la surface au-dessus des pieds figés (comme en jeu).
        private static void SampleDrowning(float clipTime)
        {
            if (_splashes == null || _splashFrames == null || _splashFrames.Length == 0)
            {
                return;
            }

            Vector3 surface = _player.transform.position
                + new Vector3(0f, _splashHeight, -_rootZ - RackAndRun.Player.PlayerHealth.SplashFrontOffset);
            for (int i = 0; i < _splashes.Length; i++)
            {
                float time = clipTime - _splashEvents[i].Time;
                float size = _splashSize * _splashEvents[i].Size;
                SpriteRenderer[] droplets = _splashes[i];
                for (int d = 0; d < droplets.Length; d++)
                {
                    bool visible = Visuals.DeathSplash.Evaluate(d, droplets.Length, time, size, _splashDuration,
                        _splashFrames.Length, out Vector2 offset, out int frame);
                    droplets[d].gameObject.SetActive(visible);
                    if (visible)
                    {
                        droplets[d].sprite = _splashFrames[frame];
                        droplets[d].transform.position = surface + (Vector3)offset;
                    }
                }
            }
        }

        private static void BuildCamera(DeathType type)
        {
            var camera = new GameObject("PreviewCamera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 2.3f;
            // Noyade : cadrée plus bas pour voir le corps couler sous la surface.
            camera.transform.position = new Vector3(0f, type == DeathType.Drowning ? -0.2f : 1.0f, -10f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(0x2E, 0x4A, 0x3A, 0xFF);
        }
    }
}
