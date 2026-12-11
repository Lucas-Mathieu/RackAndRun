using UnityEngine;

namespace RackAndRun.Visuals
{
    /// <summary>
    /// Remplace l'affichage en cubes 3D du soldat par des sprites pixel art 2D (16 px/u) montés sur les mêmes os
    /// (Hips, Torso, Head, bras, jambes). Les animations de mort, le clignotement d'invulnérabilité et l'IK des bras
    /// continuent ainsi de fonctionner sans aucun modèle 3D.
    /// Passe avant SoldierAnimator (-50), HeldWeaponVisual (-40) et DamageInvincibility (0).
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public sealed class SoldierPixelVisual : MonoBehaviour
    {
        [Tooltip("Racine visuelle du soldat (enfant Visual). Vide = recherche par nom.")]
        [SerializeField] private Transform _visual;
        [Tooltip("Ordre de tri de base du personnage (devant l'eau à 4, derrière le premier plan).")]
        [SerializeField] private int _baseSortingOrder = 6;
        [Tooltip("Cale la position visuelle sur la grille de 16 px/u pour éviter le scintillement.")]
        [SerializeField] private bool _snapToPixelGrid = true;

        [Header("Sprites personnalisés optionnels (vide = pixel art généré)")]
        [SerializeField] private Sprite _headSprite;
        [SerializeField] private Sprite _torsoSprite;
        [SerializeField] private Sprite _hipsSprite;
        [SerializeField] private Sprite _thighFrontSprite;
        [SerializeField] private Sprite _thighBackSprite;
        [SerializeField] private Sprite _shinFrontSprite;
        [SerializeField] private Sprite _shinBackSprite;
        [SerializeField] private Sprite _bootFrontSprite;
        [SerializeField] private Sprite _bootBackSprite;
        [SerializeField] private Sprite _upperArmFrontSprite;
        [SerializeField] private Sprite _upperArmBackSprite;
        [SerializeField] private Sprite _forearmFrontSprite;
        [SerializeField] private Sprite _forearmBackSprite;

        private Material _spriteMaterial;
        private Vector3 _lastSnapped;
        private Vector3 _lastOffset;

        private void Awake()
        {
            if (_visual == null)
            {
                _visual = transform.Find("Visual");
            }

            if (_visual == null)
            {
                return;
            }

            // Le soldat est affiché en sprites 2D : PixelArtStyle ne sert qu'aux maillages 3D.
            if (TryGetComponent(out PixelArtStyle style))
            {
                style.enabled = false;
            }

            DisableLegacy3DMeshes(_visual);
            BuildSprites();
            _lastSnapped = _visual.localPosition;
        }

        private void LateUpdate()
        {
            if (!_snapToPixelGrid || _visual == null)
            {
                return;
            }

            // Cale le visuel sur la grille de 16 px/u sans cumuler le décalage d'une frame à l'autre.
            const float ppu = WeaponPixelSprites.PixelsPerUnit;
            Vector3 current = _visual.localPosition;
            Vector3 basePos = current == _lastSnapped ? current - _lastOffset : current;
            Vector3 world = transform.TransformPoint(basePos);
            world.x = Mathf.Round(world.x * ppu) / ppu;
            world.y = Mathf.Round(world.y * ppu) / ppu;
            Vector3 snapped = transform.InverseTransformPoint(world);
            snapped.z = basePos.z;

            _lastSnapped = snapped;
            _lastOffset = snapped - basePos;
            _visual.localPosition = snapped;
        }

        private void OnDestroy()
        {
            if (_spriteMaterial != null)
            {
                Destroy(_spriteMaterial);
            }
        }

        private void BuildSprites()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader != null) _spriteMaterial = new Material(shader) { name = "SoldierPixel2D" };

            SoldierPixelSprites.SoldierSet set = SoldierPixelSprites.Get();

            Attach("Thigh_L", Pick(_thighBackSprite, set.ThighBack), _baseSortingOrder);
            Attach("Shin_L", Pick(_shinBackSprite, set.ShinBack), _baseSortingOrder);
            Attach("Foot_L", Pick(_bootBackSprite, set.BootBack), _baseSortingOrder);

            Attach("UpperArm_L", Pick(_upperArmBackSprite, set.UpperArmBack), _baseSortingOrder);
            Attach("Forearm_L", Pick(_forearmBackSprite, set.ForearmBack), _baseSortingOrder);

            Attach("Hips", Pick(_hipsSprite, set.Hips), _baseSortingOrder + 1);
            Attach("Torso", Pick(_torsoSprite, set.Torso), _baseSortingOrder + 1);
            Attach("Head", Pick(_headSprite, set.Head), _baseSortingOrder + 1);

            Attach("Thigh_R", Pick(_thighFrontSprite, set.ThighFront), _baseSortingOrder + 1);
            Attach("Shin_R", Pick(_shinFrontSprite, set.ShinFront), _baseSortingOrder + 1);
            Attach("Foot_R", Pick(_bootFrontSprite, set.BootFront), _baseSortingOrder + 1);

            // Bras côté caméra devant l'arme (qui occupe +2 / +3).
            Attach("UpperArm_R", Pick(_upperArmFrontSprite, set.UpperArmFront), _baseSortingOrder + 4);
            Attach("Forearm_R", Pick(_forearmFrontSprite, set.ForearmFront), _baseSortingOrder + 4);
        }

        private void Attach(string boneName, Sprite sprite, int sortingOrder)
        {
            Transform bone = FindDeep(_visual, boneName);
            if (bone == null || sprite == null) return;

            Transform existing = bone.Find("PixelSprite");
            GameObject go = existing != null ? existing.gameObject : new GameObject("PixelSprite");
            go.transform.SetParent(bone, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            if (sr == null) sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            if (_spriteMaterial != null) sr.sharedMaterial = _spriteMaterial;
        }

        private static Sprite Pick(Sprite custom, Sprite fallback) => custom != null ? custom : fallback;

        private static void DisableLegacy3DMeshes(Transform root)
        {
            foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                mr.enabled = false;
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
