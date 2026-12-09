using System.Collections;
using RackAndRun.Combat;
using RackAndRun.Level;
using RackAndRun.Visuals;
using UnityEngine;

namespace RackAndRun.Player
{
    /// <summary>
    /// Mort du joueur : point central <see cref="Die"/>, appelé quand <see cref="Health"/> tombe à zéro
    /// (avec la cause du dernier coup) ou directement par un script.
    /// À la mort : contrôles et animations de déplacement coupés, corps figé, animation de mort jouée par l'Animator
    /// (un trigger par <see cref="DeathType"/>), puis la scène est rechargée une seule fois.
    /// </summary>
    /// <remarks>
    /// La fin de l'animation est signalée par un Animation Event (<see cref="OnDeathAnimationFinished"/>) posé à la fin
    /// de chaque clip. Par sécurité, si l'événement n'arrive pas, le rechargement part quand même après la durée du clip.
    /// L'Animator reste désactivé tant que le joueur vit : <c>SoldierAnimator</c> et <c>HeldWeaponVisual</c> posent
    /// alors les articulations, et l'Animator ne leur dispute jamais la pose.
    /// </remarks>
    [RequireComponent(typeof(Health))]
    public class PlayerHealth : MonoBehaviour
    {
        /// <summary>Préfixe des clips de mort dans le contrôleur : « Death_Spikes », « Death_Grenade »…</summary>
        public const string ClipPrefix = "Death_";

        /// <summary>Avance en z des gouttelettes par rapport au plan normal du soldat (devant ses faces avant).</summary>
        public const float SplashFrontOffset = 0.4f;

        [Tooltip("Animator du soldat, avec le contrôleur des morts. Désactivé tant que le joueur vit.")]
        [SerializeField] private Animator _animator;
        [Tooltip("Attente après la fin de l'animation de mort avant de recharger le niveau (s).")]
        [SerializeField, Min(0f)] private float _restartDelay = 0.3f;
        [Tooltip("Marge de sécurité ajoutée à la durée du clip si l'Animation Event de fin n'arrive pas (s).")]
        [SerializeField, Min(0f)] private float _animationEventTimeout = 0.5f;
        [Tooltip("Racine visuelle du soldat (enfant « Visual »), retournée pour tourner le dos à la source du coup. " +
                 "Vide = recherche par nom.")]
        [SerializeField] private Transform _visual;
        [Header("Noyade")]
        [Tooltip("Ordre d'affichage du soldat noyé : sous celui de l'eau (4), pour que ce qui s'enfonce disparaisse.")]
        [SerializeField] private int _drowningSortingOrder = 3;
        [Tooltip("Recul en z du soldat noyé, derrière le plan de l'eau (plus que la demi-épaisseur du modèle, 0,36).")]
        [SerializeField, Min(0f)] private float _drowningDepth = 0.5f;
        [Tooltip("Taille de l'éclaboussure (multipliée par le paramètre de l'Animation Event).")]
        [SerializeField, Min(0f)] private float _splashSize = 1f;
        [SerializeField, Min(0.05f)] private float _splashDuration = 0.6f;
        [SerializeField, Min(1)] private int _splashDroplets = 14;
        [Tooltip("Couleurs des gouttelettes (étincelles pixel art de BulletFx, aux couleurs de l'eau) : centre, clair, moyen, sombre.")]
        [SerializeField] private Color _splashCore = new Color32(0xE8, 0xFB, 0xFF, 0xFF);
        [SerializeField] private Color _splashLight = new Color32(0x9E, 0xE3, 0xEE, 0xFF);
        [SerializeField] private Color _splashMid = new Color32(0x3F, 0xA3, 0xBD, 0xFF);
        [SerializeField] private Color _splashDark = new Color32(0x1D, 0x5E, 0x78, 0xFF);
        [Tooltip("Hauteur de la surface de l'eau au-dessus des pieds au moment de la mort.")]
        [SerializeField] private float _splashHeight = 0.4f;
        [SerializeField] private int _splashSortingOrder = 8;

        [Tooltip("Composants coupés à la mort (contrôles, tir, animations de vie). Vide = recherche automatique.")]
        [SerializeField] private Behaviour[] _disableOnDeath;

        private Health _health;
        private Rigidbody2D _body;
        private bool _isDead;
        private bool _reloadRequested;

        /// <summary>Vrai dès que <see cref="Die"/> a été appelé : les autres systèmes peuvent l'ignorer ensuite.</summary>
        public bool IsDead => _isDead;

        /// <summary>Cause de la mort en cours (valide si <see cref="IsDead"/>).</summary>
        public DeathType DeathType { get; private set; }

        private void Awake()
        {
            _health = GetComponent<Health>();
            _body = GetComponent<Rigidbody2D>();
            if (_animator == null)
            {
                _animator = GetComponent<Animator>();
            }

            // L'Animator n'est allumé qu'à la mort (voir remarques de la classe).
            if (_animator != null)
            {
                _animator.enabled = false;
            }

            if (_visual == null)
            {
                _visual = transform.Find("Visual");
            }

            if (_disableOnDeath == null || _disableOnDeath.Length == 0)
            {
                _disableOnDeath = FindBehavioursToDisable();
            }

            _health.Died += OnHealthDied;
        }

        private void OnDestroy()
        {
            if (_health != null)
            {
                _health.Died -= OnHealthDied;
            }
        }

        private void OnHealthDied()
        {
            Die(_health.LastDamageType, _health.LastDamagePlaysAnimation, _health.LastDamagePosition);
        }

        /// <summary>Tue le joueur et joue l'animation de cette cause. Sans effet s'il est déjà mort.</summary>
        public void Die(DeathType type)
        {
            Die(type, true);
        }

        /// <summary>
        /// Tue le joueur. <paramref name="playAnimation"/> à faux : pas d'animation (chute hors de l'écran),
        /// le niveau recommence après le seul délai de redémarrage.
        /// </summary>
        public void Die(DeathType type, bool playAnimation)
        {
            Die(type, playAnimation, null);
        }

        /// <summary>
        /// Tue le joueur. <paramref name="sourcePosition"/> : d'où vient le coup ; les clips projettent le corps vers
        /// l'arrière, le soldat est donc tourné face à la source pour être projeté loin d'elle.
        /// </summary>
        public void Die(DeathType type, bool playAnimation, Vector2? sourcePosition)
        {
            // Garde contre la double mort : plusieurs dangers peuvent toucher le joueur dans la même frame.
            if (_isDead)
            {
                return;
            }

            _isDead = true;
            DeathType = type;

            // Mort décidée par un script : la vie tombe aussi à zéro (barre de vie, IA qui vise le joueur).
            // Le Died qui en découle revient ici et s'arrête sur la garde ci-dessus.
            if (!_health.IsDead)
            {
                _health.TakeDamage(_health.Current, type, playAnimation, sourcePosition);
            }

            FreezeBody();
            if (sourcePosition.HasValue)
            {
                FaceTowards(sourcePosition.Value);
            }

            foreach (Behaviour behaviour in _disableOnDeath)
            {
                if (behaviour != null)
                {
                    behaviour.enabled = false;
                }
            }

            if (type == DeathType.Drowning)
            {
                // Le corps passe derrière l'eau : la partie immergée disparaît sous la surface.
                SinkBehindWater(transform, GetComponentsInChildren<Renderer>(true), _drowningSortingOrder, _drowningDepth);
            }

            AnimationClip clip = playAnimation ? FindDeathClip(type) : null;
            if (clip == null)
            {
                if (playAnimation)
                {
                    Debug.LogWarning($"[RackAndRun] Pas de clip « {ClipPrefix}{type} » dans l'Animator du joueur : rechargement direct.", this);
                }

                RequestReload();
                return;
            }

            _animator.enabled = true;
            _animator.SetTrigger(type.ToString());

            // Filet de sécurité : si l'Animation Event de fin manque, on recharge après la durée du clip.
            StartCoroutine(ReloadIfEventMissing(clip.length + _animationEventTimeout));
        }

        /// <summary>
        /// Appelé par l'Animation Event placé à la fin de chaque clip de mort. Ne pas renommer :
        /// les événements des clips appellent la méthode par son nom.
        /// </summary>
        public void OnDeathAnimationFinished()
        {
            if (_isDead)
            {
                RequestReload();
            }
        }

        /// <summary>
        /// Appelé par les Animation Events du clip de noyade (entrée dans l'eau, disparition des mains).
        /// Le paramètre float de l'événement règle la taille. Ne pas renommer : le clip appelle la méthode par son nom.
        /// </summary>
        public void OnDeathSplash(float size)
        {
            // Devant le soldat (reculé derrière l'eau) : les gouttes ne doivent pas être masquées par son corps.
            Vector3 surface = transform.position + new Vector3(0f, _splashHeight, -_drowningDepth - SplashFrontOffset);
            Sprite[] frames = PixelSprites.Get(_splashCore, _splashLight, _splashMid, _splashDark, 2).Spark;
            DeathSplash.Spawn(frames, surface, _splashSize * size, _splashDuration, _splashDroplets, _splashSortingOrder);
        }

        /// <summary>
        /// Fait passer le soldat derrière l'eau. L'ordre d'affichage ne suffit pas : ses cubes écrivent la profondeur
        /// et sont plus près de la caméra que l'eau (sprite à z = 0), qui échoue alors au test de profondeur. On le recule
        /// donc juste derrière le plan de l'eau. Le décor de fond (ordre plus bas) reste derrière lui car il est dessiné
        /// avant et n'écrit pas la profondeur ; l'eau, le terrain et le premier plan (ordres plus hauts) passent devant.
        /// C'est la racine qui recule : les contours pixel art (PixelArtStyle) suivent le corps.
        /// Public pour la preview des morts.
        /// </summary>
        public static void SinkBehindWater(Transform root, Renderer[] parts, int sortingOrder, float depth)
        {
            foreach (Renderer part in parts)
            {
                if (part != null)
                {
                    part.sortingOrder = sortingOrder;
                }
            }

            root.position += new Vector3(0f, 0f, depth);
        }

        // Corps figé à l'endroit de la mort : plus de vitesse, plus de gravité, plus de poussée par les ennemis.
        private void FreezeBody()
        {
            if (_body == null)
            {
                return;
            }

            _body.linearVelocity = Vector2.zero;
            _body.angularVelocity = 0f;
            _body.bodyType = RigidbodyType2D.Kinematic;
        }

        // Même convention que le contrôleur : le signe de l'échelle x du visuel donne le sens du regard.
        // Le contrôleur est coupé à la mort, il ne le remet donc pas dans l'autre sens.
        private void FaceTowards(Vector2 position)
        {
            if (_visual == null || Mathf.Approximately(position.x, transform.position.x))
            {
                return;
            }

            Vector3 scale = _visual.localScale;
            scale.x = Mathf.Abs(scale.x) * (position.x > transform.position.x ? 1f : -1f);
            _visual.localScale = scale;
        }

        private AnimationClip FindDeathClip(DeathType type)
        {
            if (_animator == null || _animator.runtimeAnimatorController == null)
            {
                return null;
            }

            string clipName = ClipPrefix + type;
            foreach (AnimationClip clip in _animator.runtimeAnimatorController.animationClips)
            {
                if (clip != null && clip.name == clipName)
                {
                    return clip;
                }
            }

            return null;
        }

        private IEnumerator ReloadIfEventMissing(float timeout)
        {
            yield return new WaitForSeconds(timeout);
            if (!_reloadRequested)
            {
                Debug.LogWarning("[RackAndRun] Animation Event de fin de mort non reçu : rechargement par sécurité.", this);
                RequestReload();
            }
        }

        // Un seul rechargement, même si l'événement et le filet de sécurité arrivent tous les deux.
        private void RequestReload()
        {
            if (_reloadRequested)
            {
                return;
            }

            _reloadRequested = true;
            StartCoroutine(ReloadAfterDelay());
        }

        private IEnumerator ReloadAfterDelay()
        {
            if (_restartDelay > 0f)
            {
                yield return new WaitForSeconds(_restartDelay);
            }

            ReloadScene();
        }

        /// <summary>Recharge la scène en cours depuis son état d'origine (temps remis à 1 par SceneLoader).</summary>
        public static void ReloadScene()
        {
            SceneLoader.Reload();
        }

        // Tout ce qui lit les entrées ou pose les articulations à chaque frame doit s'arrêter à la mort.
        private Behaviour[] FindBehavioursToDisable()
        {
            var list = new System.Collections.Generic.List<Behaviour>();
            foreach (MonoBehaviour behaviour in GetComponents<MonoBehaviour>())
            {
                switch (behaviour)
                {
                    case PlayerController _:
                    case WeaponShooter _:
                    case PlaceholderShooter _:
                    case SplitScreenShooter _:
                    case SoldierAnimator _:
                    case HeldWeaponVisual _:
                        list.Add(behaviour);
                        break;
                }
            }

            return list.ToArray();
        }
    }
}
