using System.Collections;
using RackAndRun.Audio;
using RackAndRun.Tutorial;
using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Phase B : la chute. Au sortir du noir, le joueur tombe en chute libre sous l'avion en feu qui s'éloigne ; son
    /// arme lui échappe. La DCA éclate autour de lui et les tirs du sol montent vers les parachutistes déjà sous voile ;
    /// certains sont abattus. Le joueur ouvre son parachute, la chute ralentit d'un coup, son arme passe sous lui et
    /// tombe vers la jungle, qui monte peu à peu du bas de l'écran. Fondu au noir (la suite est la phase C).
    /// La caméra reste fixe : c'est le ciel qui défile (<see cref="SkyScene"/>).
    /// </summary>
    public class FallSequence : CinematicSequence
    {
        /// <summary>Un parachutiste abattu par une rafale, à un moment donné.</summary>
        [System.Serializable]
        public struct ScheduledHit
        {
            public Paratrooper Target;
            [Tooltip("Moment de la rafale (s après le début de la phase B).")]
            [Min(0f)] public float Time;
            [Min(1)] public int Shots;
        }

        [SerializeField] private CinematicCamera _camera;
        [Tooltip("Racine du ciel (SkyScene), cachée pendant la phase A et activée ici.")]
        [SerializeField] private SkyScene _sky;
        [Tooltip("Position de la caméra pendant la chute (le centre du ciel).")]
        [SerializeField] private Vector2 _cameraPosition = new Vector2(200f, 0f);

        [Header("Acteurs")]
        [SerializeField] private Paratrooper _hero;
        [Tooltip("Arme perdue : objet qui tombe (SkyFaller) ; ses sprites sont ceux de l'arme de la difficulté choisie.")]
        [SerializeField] private SkyFaller _weapon;
        [SerializeField] private int _weaponSortingOrder = 8;
        [SerializeField, Min(0.1f)] private float _weaponScale = 1f;
        [SerializeField] private GroundFire _groundFire;
        [SerializeField] private FlakField _flak;
        [SerializeField] private ScheduledHit[] _hits = new ScheduledHit[0];
        [Tooltip("Jungle vue d'en haut : elle monte du bas de l'écran pendant la descente sous voile.")]
        [SerializeField] private Transform _jungle;
        [Tooltip("Hauteur (locale) du haut de la jungle à l'ouverture du parachute, puis à la fin de la phase B.")]
        [SerializeField] private Vector2 _jungleHeights = new Vector2(-8f, 2.6f);

        [Header("Déroulé (s)")]
        [SerializeField, Min(0f)] private float _fadeIn = 0.6f;
        [Tooltip("Moment où l'arme échappe au joueur.")]
        [SerializeField, Min(0f)] private float _weaponLossTime = 0.7f;
        [Tooltip("Moment où le joueur ouvre son parachute.")]
        [SerializeField, Min(0f)] private float _openTime = 3.8f;
        [Tooltip("Vitesse de chute sous voile, et temps pour y passer depuis la chute libre.")]
        [SerializeField, Min(0f)] private float _canopySpeed = 1.8f;
        [SerializeField, Min(0f)] private float _openBrake = 0.6f;
        [Tooltip("Durée totale de la phase B, fondu de fin compris.")]
        [SerializeField, Min(1f)] private float _duration = 11f;
        [SerializeField, Min(0f)] private float _fadeOut = 1.2f;

        [Header("Effets")]
        [Tooltip("Tremblement continu de la caméra pendant la chute libre (vent).")]
        [SerializeField, Min(0f)] private float _freeFallRumble = 0.03f;
        [SerializeField, Min(0f)] private float _openShake = 0.25f;

        [Header("Sons (GameSfx, vide = aucun)")]
        [SerializeField] private string _openSound = "player_crouch";
        [SerializeField] private string _weaponLossSound = "grenade_bounce";

        public override IEnumerator Play(CinematicController controller)
        {
            CinematicOverlay overlay = controller.Overlay;
            if (overlay != null)
            {
                overlay.SetAlarm(false);
                overlay.SetFade(1f, Color.black);
            }

            if (_weapon != null)
            {
                _weapon.gameObject.SetActive(false);
            }

            if (_sky != null)
            {
                _sky.gameObject.SetActive(true);
            }

            if (_camera != null)
            {
                _camera.SetClampX(false);
                _camera.SetPosition(_cameraPosition);
                _camera.SetRumble(_freeFallRumble);
            }

            if (_groundFire != null)
            {
                _groundFire.SetFiring(true);
            }

            if (_flak != null)
            {
                _flak.SetActive(true);
            }

            foreach (ScheduledHit hit in _hits)
            {
                if (hit.Target != null && _groundFire != null)
                {
                    StartCoroutine(HitLater(hit));
                }
            }

            if (overlay != null)
            {
                StartCoroutine(overlay.Fade(0f, _fadeIn));
            }

            float t = 0f;
            bool weaponLost = false;
            bool opened = false;
            bool fading = false;
            while (t < _duration)
            {
                t += Time.deltaTime;
                if (!weaponLost && t >= _weaponLossTime)
                {
                    weaponLost = true;
                    LoseWeapon();
                }

                if (!opened && t >= _openTime)
                {
                    opened = true;
                    OpenCanopy();
                }

                if (opened && _jungle != null)
                {
                    float k = Mathf.Clamp01((t - _openTime) / Mathf.Max(0.01f, _duration - _openTime));
                    Vector3 p = _jungle.localPosition;
                    p.y = Mathf.Lerp(_jungleHeights.x, _jungleHeights.y, 1f - (1f - k) * (1f - k));
                    _jungle.localPosition = p;
                }

                if (!fading && t >= _duration - _fadeOut)
                {
                    fading = true;
                    if (overlay != null)
                    {
                        StartCoroutine(overlay.Fade(1f, _fadeOut, Color.black));
                    }
                }

                yield return null;
            }

            if (_groundFire != null)
            {
                _groundFire.SetFiring(false);
            }

            if (_flak != null)
            {
                _flak.SetActive(false);
            }

            if (_camera != null)
            {
                _camera.SetRumble(0f);
            }

            if (overlay != null)
            {
                overlay.SetFade(1f, Color.black);
            }
        }

        private IEnumerator HitLater(ScheduledHit hit)
        {
            yield return Wait(hit.Time);
            yield return _groundFire.Burst(hit.Target, Mathf.Max(1, hit.Shots), 0.08f);
        }

        // L'arme échappe au joueur : elle apparaît contre lui et part en tournoyant.
        private void LoseWeapon()
        {
            if (_weapon == null)
            {
                return;
            }

            if (_weapon.transform.childCount == 0)
            {
                WeaponPickup.BuildWeaponArt(_weapon.transform, WeaponPickup.ChosenKind(), _weaponScale, _weaponSortingOrder);
            }

            if (_hero != null)
            {
                Vector3 p = _hero.Target;
                p.z = _weapon.transform.position.z;
                _weapon.transform.position = p;
            }

            _weapon.gameObject.SetActive(true);
            if (!string.IsNullOrEmpty(_weaponLossSound))
            {
                GameSfx.Play(_weaponLossSound);
            }
        }

        private void OpenCanopy()
        {
            if (_hero != null)
            {
                StartCoroutine(_hero.Open());
            }

            if (_sky != null)
            {
                _sky.SetViewerSpeed(_canopySpeed, _openBrake);
            }

            if (_camera != null)
            {
                _camera.SetRumble(0f);
                _camera.Shake(_openShake, 0.5f);
            }

            if (!string.IsNullOrEmpty(_openSound))
            {
                GameSfx.Play(_openSound);
            }
        }
    }
}
