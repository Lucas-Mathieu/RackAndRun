using RackAndRun.Audio;
using RackAndRun.Combat;
using RackAndRun.Visuals;
using RackAndRun.Weapon;
using UnityEngine;

namespace RackAndRun.Tutorial
{
    /// <summary>
    /// Arme posée au sol à la fin du tutoriel. Elle montre l'arme de la difficulté choisie au menu (Glock 17, M16 ou
    /// M590), dessinée avec les sprites pixel art des armes tenues en jeu, et flotte doucement. Le joueur la ramasse
    /// en marchant dessus : l'instruction liée est réussie et le tutoriel se termine (<see cref="TutorialManager"/>).
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class WeaponPickup : MonoBehaviour
    {
        [Tooltip("Instruction « ramasse l'arme », réussie au ramassage. Facultatif.")]
        [SerializeField] private TutorialPromptTrigger _step;

        [Header("Visuel")]
        [Tooltip("Ordre de rendu des sprites de l'arme (le joueur est à 7).")]
        [SerializeField] private int _sortingOrder = 6;
        [Tooltip("Hauteur du flottement (m).")]
        [SerializeField, Min(0f)] private float _bobHeight = 0.12f;
        [Tooltip("Vitesse du flottement (cycles par seconde).")]
        [SerializeField, Min(0f)] private float _bobSpeed = 0.8f;
        [Tooltip("Agrandissement des sprites de l'arme, pour qu'elle se repère au sol.")]
        [SerializeField, Min(0.1f)] private float _scale = 1f;

        [Header("Sons")]
        [Tooltip("Arme ramassée (GameSfx, vide = aucun).")]
        [SerializeField] private string _pickupSound = "ui_confirm";

        private const float Px = 1f / WeaponPixelSprites.PixelsPerUnit;

        private Collider2D _zone;
        private Collider2D _player;
        private Health _playerHealth;
        private Transform _visual;
        private bool _taken;

        private void Awake()
        {
            _zone = GetComponent<Collider2D>();
            _zone.isTrigger = true;
            BuildVisual();
        }

        private void Start()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                _player = player.GetComponent<Collider2D>();
                _playerHealth = player.GetComponent<Health>();
            }
        }

        private void Update()
        {
            if (_taken)
            {
                return;
            }

            if (_visual != null)
            {
                float bob = (Mathf.Sin(Time.time * _bobSpeed * Mathf.PI * 2f) * 0.5f + 0.5f) * _bobHeight;
                // Collé à la grille des pixels, comme le reste du décor.
                _visual.localPosition = new Vector3(0f, Mathf.Round(bob / Px) * Px, 0f);
            }

            bool alive = _playerHealth == null || !_playerHealth.IsDead;
            if (alive && _player != null && _player.enabled && _zone.bounds.Intersects(_player.bounds))
            {
                Take();
            }
        }

        private void Take()
        {
            _taken = true;
            GameSfx.Play(_pickupSound, transform.position, 1f, 0f);
            if (_visual != null)
            {
                _visual.gameObject.SetActive(false);
            }

            if (_step != null)
            {
                _step.Complete();
            }

            if (TutorialManager.Current != null)
            {
                TutorialManager.Current.CompleteTutorial();
            }
            else
            {
                Debug.LogWarning("[WeaponPickup] Aucun TutorialManager dans la scène : l'arme n'est pas donnée.", this);
            }
        }

        /// <summary>L'arme de la difficulté choisie (sans choix, depuis l'éditeur : le M16 de départ de la scène).</summary>
        public static WeaponVisualKind ChosenKind()
        {
            string prefab = WeaponSelection.WeaponPrefab;
            if (prefab == "Glock17")
            {
                return WeaponVisualKind.Glock17;
            }

            return prefab == "M590" ? WeaponVisualKind.M590 : WeaponVisualKind.M16;
        }

        private void BuildVisual()
        {
            var root = new GameObject("Arme");
            _visual = root.transform;
            _visual.SetParent(transform, false);
            BuildWeaponArt(_visual, ChosenKind(), _scale, _sortingOrder);
        }

        /// <summary>
        /// Dessine l'arme avec les mêmes sprites et le même assemblage que l'arme tenue par le joueur
        /// (HeldWeaponVisual), au repos, sous parent. Sert aussi à l'arme qui tombe dans la cinématique.
        /// </summary>
        public static Transform BuildWeaponArt(Transform parent, WeaponVisualKind kind, float scale, int sortingOrder)
        {
            WeaponVisualProfile profile = WeaponVisualProfile.CreateRuntimeDefault(kind);
            WeaponPixelSprites.WeaponSet sprites = WeaponPixelSprites.Get(kind);
            var art = new GameObject("Sprites").transform;
            art.SetParent(parent, false);
            art.localScale = Vector3.one * scale;

            AddPart(art, "Corps", sprites.Body, Vector2.zero, sortingOrder);
            AddPart(art, "Culasse", sprites.Slide, profile.SlideRestPx, sortingOrder + 1);
            AddPart(art, "Levier", sprites.ChargingHandle, profile.ChargingHandleRestPx, sortingOrder + 1);
            AddPart(art, "Chargeur", sprites.Magazine, profile.MagazineSeatedPx, sortingOrder - 1);
            Destroy(profile);
            return art;
        }

        private static void AddPart(Transform parent, string name, Sprite sprite, Vector2 offsetPx, int order)
        {
            if (sprite == null)
            {
                return;
            }

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(offsetPx.x * Px, offsetPx.y * Px, 0f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
        }
    }
}
