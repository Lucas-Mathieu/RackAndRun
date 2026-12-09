using System.IO;
using RackAndRun.Combat;
using RackAndRun.Enemies;
using RackAndRun.Visuals;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RackAndRun.EditorTools
{
    /// <summary>
    /// Génère les prefabs des ennemis (infanterie, cafard, unité lourde, unité de soutien volante, embusqué de tunnel), de leurs projectiles
    /// et des zones qu'ils laissent au sol, en cubes comme le soldat.
    /// Les réglages de gameplay posés ici ne sont que des valeurs de départ : ils s'ajustent ensuite dans l'Inspector.
    /// </summary>
    public static partial class EnemyPrefabBuilder
    {
        private const string OutputFolder = "Assets/Art/Characters/Enemies";
        private const string MaterialFolder = OutputFolder + "/Materials";

        // Même ordre d'affichage que les personnages des scènes démo : devant le terrain, derrière le premier plan.
        private const int SortingOrder = 7;

        // À changer quand les réglages de départ changent : les prefabs existants sont alors régénérés d'office.
        private const string VersionLabel = "EnemyBuilderV7";

        // Matériau des effets en sprites : non éclairé, pour que les flammes restent vives sous une lumière 2D faible.
        public const string UnlitSpriteMaterialPath =
            "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        // Vrai : les prefabs déjà présents sont gardés tels quels (réglages de l'Inspector compris).
        private static bool _onlyMissing;

        [MenuItem("RackAndRun/Generate Enemy Prefabs")]
        public static void Generate()
        {
            bool alreadyGenerated = File.Exists(OutputFolder + "/Infantry.prefab");
            if (alreadyGenerated && !Application.isBatchMode && !EditorUtility.DisplayDialog(
                    "Régénérer les ennemis",
                    "Les prefabs existent déjà. Les régénérer écrase les réglages faits dans l'Inspector.",
                    "Régénérer",
                    "Annuler"))
            {
                return;
            }

            GenerateAll(false);
            Debug.Log($"Ennemis générés dans {OutputFolder}");
        }

        /// <summary>
        /// Crée les prefabs absents sans toucher aux autres. Si les réglages de départ ont changé depuis la dernière
        /// génération (<see cref="VersionLabel"/>), tout est régénéré : sinon les anciens prefabs gardent les anciens réglages.
        /// </summary>
        public static void GenerateMissing()
        {
            var marker = AssetDatabase.LoadAssetAtPath<GameObject>(OutputFolder + "/Infantry.prefab");
            bool upToDate = marker != null && System.Array.IndexOf(AssetDatabase.GetLabels(marker), VersionLabel) >= 0;
            GenerateAll(upToDate);
            if (!upToDate)
            {
                Debug.Log($"[RackAndRun] Ennemis régénérés avec les réglages {VersionLabel}.");
            }
        }

        private static void GenerateAll(bool onlyMissing)
        {
            _onlyMissing = onlyMissing;
            Directory.CreateDirectory(MaterialFolder);
            AssetDatabase.Refresh();

            Projectile bullet = BuildBullet();
            GameObject explosion = BuildExplosion();
            GameObject marker = BuildLandingMarker();
            LobbedProjectile grenade = BuildGrenade(explosion, marker);
            LobbedProjectile fireBomb = BuildZoneBomb("FireBomb", "FireBombShell", "8A2A16", BuildFireZone(), marker);
            LobbedProjectile glueBomb = BuildZoneBomb("GlueBomb", "GlueBombShell", "9A8A2A", BuildGlueZone(), marker);

            BuildInfantry(bullet);
            BuildCafard();
            BuildHeavy(bullet, grenade);
            BuildSupport(fireBomb, glueBomb);
            BuildTunnelAmbusher(bullet);

            var versionHolder = AssetDatabase.LoadAssetAtPath<GameObject>(OutputFolder + "/Infantry.prefab");
            if (versionHolder != null)
            {
                AssetDatabase.SetLabels(versionHolder, new[] { VersionLabel });
            }

            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------
        // Projectiles, effets et zones
        // ------------------------------------------------------------------

        private static Projectile BuildBullet()
        {
            if (TryLoadExisting("EnemyBullet", out Projectile existing))
            {
                return existing;
            }

            var root = new GameObject("EnemyBullet");
            root.AddComponent<Rigidbody2D>().gravityScale = 0f;
            CircleCollider2D trigger = root.AddComponent<CircleCollider2D>();
            trigger.radius = 0.08f;
            trigger.isTrigger = true;
            root.AddComponent<Projectile>();
            AddBox(root.transform, "Tracer", "Bullet", "F2C94C", Vector3.zero, new Vector3(0.3f, 0.08f, 0.08f));

            // Rendu pixel art (traceur, flash, étincelles) ; tirs ennemis plus rouges que ceux du joueur.
            var fx = new SerializedObject(root.AddComponent<BulletFx>());
            fx.FindProperty("_core").colorValue = new Color32(0xF2, 0x8A, 0x3A, 0xFF);
            fx.FindProperty("_flame").colorValue = new Color32(0xD0, 0x48, 0x3B, 0xFF);
            fx.FindProperty("_ember").colorValue = new Color32(0x9E, 0x33, 0x29, 0xFF);
            fx.FindProperty("_dark").colorValue = new Color32(0x4F, 0x4A, 0x44, 0xFF);
            fx.FindProperty("_spriteMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(UnlitSpriteMaterialPath);
            fx.ApplyModifiedPropertiesWithoutUndo();

            return Save(root).GetComponent<Projectile>();
        }

        private static GameObject BuildExplosion()
        {
            if (TryLoadExisting("Explosion", out GameObject existing))
            {
                return existing;
            }

            // Carré de la taille du rayon d'explosion de la grenade (2 m).
            var root = new GameObject("Explosion");
            root.AddComponent<TimedEffect>();
            AddBox(root.transform, "Blast", "Explosion", "F2994A", Vector3.zero, new Vector3(4f, 4f, 0.1f));
            AddBox(root.transform, "Core", "ExplosionCore", "FFF2B0", new Vector3(0f, 0f, -0.1f), new Vector3(2f, 2f, 0.1f));
            return Save(root);
        }

        private static GameObject BuildLandingMarker()
        {
            if (TryLoadExisting("LandingMarker", out GameObject existing))
            {
                return existing;
            }

            var root = new GameObject("LandingMarker");
            AddBox(root.transform, "Line", "LandingMarker", "E63946", new Vector3(0f, 0.05f, 0f), new Vector3(1.6f, 0.1f, 0.1f));
            AddBox(root.transform, "Post", "LandingMarker", "E63946", new Vector3(0f, 0.35f, 0f), new Vector3(0.1f, 0.5f, 0.1f));
            return Save(root);
        }

        private static LobbedProjectile BuildGrenade(GameObject explosion, GameObject marker)
        {
            if (TryLoadExisting("Grenade", out LobbedProjectile existing))
            {
                return existing;
            }

            GameObject root = NewLobbed("Grenade", 0.15f);
            // Grenade à manche.
            AddBox(root.transform, "Head", "GrenadeHead", "3A4A2A", new Vector3(0f, 0.08f, 0f), new Vector3(0.2f, 0.22f, 0.2f));
            AddBox(root.transform, "Handle", "GrenadeHandle", "8C6A3A", new Vector3(0f, -0.14f, 0f), new Vector3(0.08f, 0.26f, 0.08f));

            var lobbed = new SerializedObject(root.GetComponent<LobbedProjectile>());
            lobbed.FindProperty("_explosionRadius").floatValue = 2f;
            lobbed.FindProperty("_impactEffectPrefab").objectReferenceValue = explosion;
            lobbed.FindProperty("_landingMarkerPrefab").objectReferenceValue = marker;
            lobbed.ApplyModifiedPropertiesWithoutUndo();

            return Save(root).GetComponent<LobbedProjectile>();
        }

        // Charge larguée par l'unité de soutien : pas d'explosion, elle laisse une zone au sol.
        private static LobbedProjectile BuildZoneBomb(string name, string materialName, string hex, GameObject zone, GameObject marker)
        {
            if (TryLoadExisting(name, out LobbedProjectile existing))
            {
                return existing;
            }

            GameObject root = NewLobbed(name, 0.2f);
            AddBox(root.transform, "Pot", materialName, hex, Vector3.zero, new Vector3(0.35f, 0.4f, 0.35f));
            AddBox(root.transform, "Lid", "BombLid", "2B2B2B", new Vector3(0f, 0.24f, 0f), new Vector3(0.22f, 0.08f, 0.22f));

            var lobbed = new SerializedObject(root.GetComponent<LobbedProjectile>());
            lobbed.FindProperty("_explosionRadius").floatValue = 0f;
            lobbed.FindProperty("_groundSpawnPrefab").objectReferenceValue = zone;
            lobbed.FindProperty("_landingMarkerPrefab").objectReferenceValue = marker;
            lobbed.ApplyModifiedPropertiesWithoutUndo();

            return Save(root).GetComponent<LobbedProjectile>();
        }

        private static GameObject NewLobbed(string name, float radius)
        {
            var root = new GameObject(name);
            root.AddComponent<Rigidbody2D>().gravityScale = 2f;
            CircleCollider2D trigger = root.AddComponent<CircleCollider2D>();
            trigger.radius = radius;
            trigger.isTrigger = true;
            root.AddComponent<LobbedProjectile>();
            return root;
        }

        // Nappe de feu : interdit le passage par les dégâts.
        private static GameObject BuildFireZone()
        {
            if (TryLoadExisting("FireZone", out GameObject existing))
            {
                return existing;
            }

            GameObject root = NewZone("FireZone", new Vector2(3f, 1f));
            AddBox(root.transform, "Embers", "FireEmbers", "B23A1E", new Vector3(0f, 0.08f, 0f), new Vector3(3f, 0.16f, 0.3f));
            AddBox(root.transform, "FlameLeft", "FireFlame", "F2994A", new Vector3(-0.9f, 0.45f, 0f), new Vector3(0.4f, 0.6f, 0.2f));
            AddBox(root.transform, "FlameMid", "FireFlame", "F2994A", new Vector3(0.1f, 0.6f, 0f), new Vector3(0.5f, 0.9f, 0.2f));
            AddBox(root.transform, "FlameRight", "FireFlame", "F2994A", new Vector3(1f, 0.4f, 0f), new Vector3(0.4f, 0.5f, 0.2f));

            var zone = new SerializedObject(root.GetComponent<HazardZone>());
            zone.FindProperty("_lifetime").floatValue = 5f;
            zone.FindProperty("_damage").floatValue = 1f;
            zone.FindProperty("_interval").floatValue = 0.6f;
            zone.FindProperty("_speedMultiplier").floatValue = 1f;
            zone.ApplyModifiedPropertiesWithoutUndo();

            return Save(root);
        }

        // Flaque de glu (sève, boue) : ne blesse pas, mais ralentit fortement le joueur.
        private static GameObject BuildGlueZone()
        {
            if (TryLoadExisting("GlueZone", out GameObject existing))
            {
                return existing;
            }

            GameObject root = NewZone("GlueZone", new Vector2(4f, 0.8f));
            AddBox(root.transform, "Puddle", "GluePuddle", "C9B037", new Vector3(0f, 0.06f, 0f), new Vector3(4f, 0.12f, 0.3f));
            AddBox(root.transform, "BlobLeft", "GlueBlob", "A8922A", new Vector3(-1.2f, 0.18f, 0f), new Vector3(0.5f, 0.2f, 0.2f));
            AddBox(root.transform, "BlobRight", "GlueBlob", "A8922A", new Vector3(0.9f, 0.2f, 0f), new Vector3(0.6f, 0.24f, 0.2f));

            var zone = new SerializedObject(root.GetComponent<HazardZone>());
            zone.FindProperty("_lifetime").floatValue = 7f;
            zone.FindProperty("_damage").floatValue = 0f;
            zone.FindProperty("_speedMultiplier").floatValue = 0.4f;
            zone.ApplyModifiedPropertiesWithoutUndo();

            return Save(root);
        }

        // Zone au sol : pivot au niveau du sol, trigger au-dessus.
        private static GameObject NewZone(string name, Vector2 size)
        {
            var root = new GameObject(name);
            BoxCollider2D box = root.AddComponent<BoxCollider2D>();
            box.size = size;
            box.offset = new Vector2(0f, size.y * 0.5f);
            box.isTrigger = true;
            root.AddComponent<HazardZone>();
            return root;
        }

        // ------------------------------------------------------------------
        // Ennemis
        // ------------------------------------------------------------------

        // Infanterie : tient sa distance, tire en courte rafale, recule si le joueur colle, avance quand il manipule son arme.
        private static void BuildInfantry(Projectile bullet)
        {
            if (TryLoadExisting("Infantry", out GameObject _))
            {
                return;
            }

            GameObject root = NewEnemy("Infantry", new Vector2(0.4f, 1.8f), out Transform model);
            BuildInfantryModel(model);

            var enemy = new SerializedObject(root.GetComponent<Enemy>());
            enemy.FindProperty("_eyeHeight").floatValue = 1.5f;
            enemy.FindProperty("_attackRange").floatValue = 7f;
            enemy.FindProperty("_preferredMinRange").floatValue = 3f;
            enemy.FindProperty("_moveSpeed").floatValue = 2f;
            enemy.FindProperty("_attackCooldown").floatValue = 2f;
            enemy.FindProperty("_firstAttackDelay").floatValue = 0.3f;
            enemy.FindProperty("_windupTime").floatValue = 0.45f;
            enemy.FindProperty("_burstCount").intValue = 2;
            enemy.FindProperty("_burstInterval").floatValue = 0.18f;
            enemy.FindProperty("_aimSpread").floatValue = 5f;
            enemy.FindProperty("_leadFactor").floatValue = 0.25f;
            enemy.FindProperty("_projectilePrefab").objectReferenceValue = bullet;
            enemy.FindProperty("_muzzleOffset").vector2Value = new Vector2(0.9f, 1.1f);
            // Joueur occupé par son arme : l'infanterie relâche la pression (avance moins, tire moins souvent et moins juste).
            enemy.FindProperty("_busyReaction").enumValueIndex = (int)BusyReaction.Ease;
            enemy.FindProperty("_easeSpeedMultiplier").floatValue = 0.5f;
            enemy.FindProperty("_easeCooldownMultiplier").floatValue = 1.8f;
            enemy.FindProperty("_easeSpreadMultiplier").floatValue = 2.5f;
            enemy.FindProperty("_model").objectReferenceValue = model;
            enemy.ApplyModifiedPropertiesWithoutUndo();
            SetMaxHealth(root, 3f);

            Save(root);
        }

        // Cafard : assaillant. Se jette sur le joueur d'un bond annoncé, et fonce quand il manipule son arme.
        private static void BuildCafard()
        {
            if (TryLoadExisting("Cafard", out GameObject _))
            {
                return;
            }

            GameObject root = NewEnemy("Cafard", new Vector2(0.7f, 0.75f), out Transform model);
            BuildCafardModel(model);

            var enemy = new SerializedObject(root.GetComponent<Enemy>());
            enemy.FindProperty("_eyeHeight").floatValue = 0.5f;
            enemy.FindProperty("_attackRange").floatValue = 1.6f;
            enemy.FindProperty("_moveSpeed").floatValue = 2.8f;
            enemy.FindProperty("_patrolRadius").floatValue = 3f;
            enemy.FindProperty("_attackCooldown").floatValue = 1.6f;
            enemy.FindProperty("_firstAttackDelay").floatValue = 0.2f;
            enemy.FindProperty("_windupTime").floatValue = 0.5f;
            enemy.FindProperty("_lungeSpeed").floatValue = 7f;
            enemy.FindProperty("_lungeDuration").floatValue = 0.25f;
            enemy.FindProperty("_flinchTime").floatValue = 0.15f;
            enemy.FindProperty("_busyReaction").enumValueIndex = (int)BusyReaction.Press;
            enemy.FindProperty("_rushSpeedMultiplier").floatValue = 1.4f;
            enemy.FindProperty("_pressCooldownMultiplier").floatValue = 0.85f;
            enemy.FindProperty("_meleeDeathType").enumValueIndex = (int)DeathType.Cafard;
            enemy.FindProperty("_model").objectReferenceValue = model;
            enemy.ApplyModifiedPropertiesWithoutUndo();
            SetMaxHealth(root, 2f);

            Save(root);
        }

        // Unité lourde : mitrailleur. Lent, très résistant, imperturbable sous les tirs ; longue rafale annoncée
        // et grenade en cloche pour déloger le joueur à couvert.
        private static void BuildHeavy(Projectile bullet, LobbedProjectile grenade)
        {
            if (TryLoadExisting("Heavy", out GameObject _))
            {
                return;
            }

            GameObject root = NewEnemy("Heavy", new Vector2(0.9f, 2.2f), out Transform model);
            BuildHeavyModel(model);

            var enemy = new SerializedObject(root.GetComponent<Enemy>());
            enemy.FindProperty("_eyeHeight").floatValue = 1.9f;
            enemy.FindProperty("_attackRange").floatValue = 9f;
            enemy.FindProperty("_moveSpeed").floatValue = 1.2f;
            enemy.FindProperty("_patrolRadius").floatValue = 1f;
            enemy.FindProperty("_attackCooldown").floatValue = 3.2f;
            enemy.FindProperty("_firstAttackDelay").floatValue = 0.5f;
            enemy.FindProperty("_windupTime").floatValue = 0.8f;
            enemy.FindProperty("_burstCount").intValue = 5;
            enemy.FindProperty("_burstInterval").floatValue = 0.14f;
            enemy.FindProperty("_aimSpread").floatValue = 1.5f;
            enemy.FindProperty("_leadFactor").floatValue = 0.2f;
            enemy.FindProperty("_projectilePrefab").objectReferenceValue = bullet;
            enemy.FindProperty("_muzzleOffset").vector2Value = new Vector2(1.4f, 1.2f);
            enemy.FindProperty("_lobPrefab").objectReferenceValue = grenade;
            enemy.FindProperty("_lobDamage").floatValue = 3f;
            enemy.FindProperty("_lobCooldown").floatValue = 9f;
            enemy.FindProperty("_flinchTime").floatValue = 0f;
            // Joueur occupé par son arme : le lourd gagne du terrain, sans tirer plus souvent ni lancer de grenade.
            // La menace est de le retrouver plus près une fois l'arme prête, pas de subir plus de dégâts pendant le geste.
            enemy.FindProperty("_busyReaction").enumValueIndex = (int)BusyReaction.Press;
            enemy.FindProperty("_rushSpeedMultiplier").floatValue = 1.3f;
            enemy.FindProperty("_pressRangeFactor").floatValue = 0.6f;
            enemy.FindProperty("_pressCooldownMultiplier").floatValue = 1f;
            enemy.FindProperty("_lobWhilePlayerBusy").boolValue = false;
            enemy.FindProperty("_telegraphScale").floatValue = 0.12f;
            enemy.FindProperty("_model").objectReferenceValue = model;
            enemy.ApplyModifiedPropertiesWithoutUndo();
            SetMaxHealth(root, 14f);

            Save(root);
        }

        // Unité de soutien volante : frelon géant porteur de charges. Peu de vie, reste hors de portée,
        // largue alternativement du feu et de la glu devant le joueur.
        private static void BuildSupport(LobbedProjectile fireBomb, LobbedProjectile glueBomb)
        {
            if (TryLoadExisting("Support", out GameObject _))
            {
                return;
            }

            var root = new GameObject("Support");
            Rigidbody2D body = root.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            BoxCollider2D box = root.AddComponent<BoxCollider2D>();
            box.size = new Vector2(1.1f, 0.7f);
            box.isTrigger = true;
            root.AddComponent<Health>();
            root.AddComponent<FlyingSupport>();

            Transform model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            BuildSupportModel(model);
            root.AddComponent<PixelArtStyle>();
            root.AddComponent<EnemyAnimator>();

            var support = new SerializedObject(root.GetComponent<FlyingSupport>());
            support.FindProperty("_eyeHeight").floatValue = 0f;
            // Elle vole près du bord haut de l'écran : on tolère qu'elle agisse en le dépassant un peu.
            support.FindProperty("_screenMargin").floatValue = 2f;
            support.FindProperty("_hoverHeight").floatValue = 4f;
            support.FindProperty("_model").objectReferenceValue = model;
            SerializedProperty payloads = support.FindProperty("_payloads");
            payloads.arraySize = 2;
            payloads.GetArrayElementAtIndex(0).objectReferenceValue = glueBomb;
            payloads.GetArrayElementAtIndex(1).objectReferenceValue = fireBomb;
            support.FindProperty("_dropCooldown").floatValue = 7f;
            support.FindProperty("_firstDropDelay").floatValue = 2.5f;
            // Joueur occupé par son arme : même cadence, mais seulement de la glu (gêne sans blesser).
            support.FindProperty("_busyCooldownMultiplier").floatValue = 1f;
            support.FindProperty("_busyPayloadIndex").intValue = 0;
            support.ApplyModifiedPropertiesWithoutUndo();
            SetMaxHealth(root, 3f);

            Save(root);
        }

        // Embusqué de tunnel : surgit d'un trou dans le sol quand le joueur approche, tire trois coups espacés,
        // reste un instant dehors puis replonge. Graphismes provisoires : ouverture de tunnel et soldat en cubes.
        private static void BuildTunnelAmbusher(Projectile bullet)
        {
            if (TryLoadExisting("TunnelAmbusher", out GameObject _))
            {
                return;
            }

            var root = new GameObject("TunnelAmbusher");
            Rigidbody2D body = root.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            BoxCollider2D box = root.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.6f, 1.5f);
            box.offset = new Vector2(0f, 0.75f);
            box.isTrigger = true;
            root.AddComponent<Health>();
            root.AddComponent<TunnelAmbusher>();

            // Ouverture du tunnel : fixe, au ras du sol, visible même quand l'ennemi est caché.
            var mouth = new GameObject("TunnelMouth").transform;
            mouth.SetParent(root.transform, false);
            AddBox(mouth, "Hole", "TunnelHole", "141414", new Vector3(0f, 0.04f, 0.05f), new Vector3(1.3f, 0.08f, 0.2f));
            AddBox(mouth, "RimLeft", "TunnelRim", "5A4630", new Vector3(-0.8f, 0.12f, 0f), new Vector3(0.35f, 0.24f, 0.25f));
            AddBox(mouth, "RimRight", "TunnelRim", "5A4630", new Vector3(0.8f, 0.12f, 0f), new Vector3(0.35f, 0.24f, 0.25f));

            // Soldat provisoire, pieds au pivot : il « pousse » hors du trou.
            Transform model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            AddBox(model, "Body", "TunnelBody", "4A5A32", new Vector3(0f, 0.55f, 0f), new Vector3(0.5f, 0.9f, 0.3f));
            AddBox(model, "Head", "TunnelHead", "C99A6B", new Vector3(0f, 1.2f, 0f), new Vector3(0.36f, 0.36f, 0.3f));
            AddBox(model, "Hat", "TunnelHat", "B5A26A", new Vector3(0f, 1.42f, 0f), new Vector3(0.6f, 0.1f, 0.4f));
            AddBox(model, "Rifle", "TunnelRifle", "2B2B2B", new Vector3(0.35f, 1.05f, -0.1f), new Vector3(0.6f, 0.1f, 0.1f));

            var enemy = new SerializedObject(root.GetComponent<TunnelAmbusher>());
            enemy.FindProperty("_eyeHeight").floatValue = 1.2f;
            enemy.FindProperty("_triggerDistance").floatValue = 7f;
            enemy.FindProperty("_shotCount").intValue = 3;
            enemy.FindProperty("_aimTime").floatValue = 0.5f;
            enemy.FindProperty("_shotInterval").floatValue = 0.75f;
            enemy.FindProperty("_lingerTime").floatValue = 1.2f;
            enemy.FindProperty("_projectilePrefab").objectReferenceValue = bullet;
            enemy.FindProperty("_muzzleOffset").vector2Value = new Vector2(0.65f, 1.05f);
            enemy.FindProperty("_model").objectReferenceValue = model;
            enemy.ApplyModifiedPropertiesWithoutUndo();
            SetMaxHealth(root, 2f);

            Save(root);
        }

        // Racine physique (corps, collision, vie, IA) + enfant « Model » qui porte les cubes, pivot aux pieds.
        private static GameObject NewEnemy(string name, Vector2 colliderSize, out Transform model)
        {
            var root = new GameObject(name);
            root.AddComponent<Rigidbody2D>().freezeRotation = true;
            BoxCollider2D box = root.AddComponent<BoxCollider2D>();
            box.size = colliderSize;
            box.offset = new Vector2(0f, colliderSize.y * 0.5f);
            root.AddComponent<Health>();
            root.AddComponent<Enemy>();
            root.AddComponent<PixelArtStyle>();
            root.AddComponent<EnemyAnimator>();

            model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            return root;
        }

        private static void SetMaxHealth(GameObject root, float value)
        {
            var health = new SerializedObject(root.GetComponent<Health>());
            health.FindProperty("_maxHealth").floatValue = value;
            health.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>En mode « manquants seulement », renvoie le prefab déjà présent pour qu'il ne soit pas réécrit.</summary>
        private static bool TryLoadExisting<T>(string name, out T existing) where T : Object
        {
            existing = _onlyMissing ? AssetDatabase.LoadAssetAtPath<T>($"{OutputFolder}/{name}.prefab") : null;
            return existing != null;
        }

        private static GameObject Save(GameObject root)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{OutputFolder}/{root.name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void AddBox(Transform parent, string name, string materialName, string hex, Vector3 center, Vector3 size)
        {
            var box = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            box.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

            var renderer = box.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = GetMaterial(materialName, hex);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = SortingOrder;

            box.transform.SetParent(parent, false);
            box.transform.localPosition = center;
            box.transform.localScale = size;
        }

        private static Material GetMaterial(string name, string hex)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }

            ColorUtility.TryParseHtmlString("#" + hex, out Color color);
            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
