using System;
using System.Collections;
using RackAndRun.Level;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RackAndRun.Cutscene
{
    /// <summary>
    /// Metteur en scène de la cinématique de fin, jouée entre l'arche de la mine et les crédits. Six plans :
    /// 1. contrechamp sur l'arche, le héros avance très lentement et se retourne vers la mine ;
    /// 2. de dos dans le tunnel, une lumière dorée au fond à gauche ;
    /// 3. la porte du trésor : il entre par la gauche, se tourne, découvre la salle et lâche son arme ;
    /// 4. gros plan sur son visage éclairé par l'or (euphorie, tristesse, soulagement, une larme) ;
    /// 5. il court et plonge dans la montagne de pièces ;
    /// 6. allongé dans l'or, heureux : l'image se fige, grain et vignette, fondu au noir, crédits.
    /// Les caméras et les marques du héros sont des repères de la scène (dossier « Repères »), réglables à la main.
    /// Maintenir Échap, Entrée, Espace (ou Start, A, B à la manette) passe directement aux crédits.
    /// </summary>
    public sealed class EndingCutscene : MonoBehaviour
    {
        [Serializable]
        private class Shot
        {
            public string Name;
            [Tooltip("Durée du mouvement de caméra entre ses deux repères (s).")]
            [Min(0.5f)] public float Duration = 8f;
            public Transform CameraStart;
            public Transform CameraEnd;
            [Range(10f, 90f)] public float FieldOfView = 45f;
            [Tooltip("Ouverture (f/) : petite valeur = arrière-plan très flou.")]
            [Range(1f, 32f)] public float Aperture = 5.6f;
            [Range(10f, 300f)] public float FocalLength = 50f;
            [Tooltip("La caméra suit un peu le héros (0 = cadre fixe).")]
            [Range(0f, 1f)] public float FollowHero;
            [Tooltip("Marques du héros pour ce plan (départ, arrêt, arrivée…).")]
            public Transform[] Marks = new Transform[0];
        }

        [Header("Acteurs")]
        [SerializeField] private Camera _camera;
        [SerializeField] private Volume _volume;
        [SerializeField] private EndingHero _hero;
        [SerializeField] private EndingFace _face;
        [SerializeField] private EndingAudio _audio;
        [SerializeField] private CoinShower _coins;
        [Tooltip("Lumière dorée posée près du visage selon le plan (gros plan, image finale).")]
        [SerializeField] private Light _keyLight;
        private bool _keyFollows;
        private Vector3 _keyOffset;

        [Header("Plans")]
        [SerializeField] private Shot[] _shots = new Shot[6];

        [Header("Fin")]
        [Tooltip("Scène chargée à la fin (Build Settings).")]
        [SerializeField] private string _creditsScene = "Credits";
        [SerializeField, Min(0f)] private float _freezeHold = 1.6f;
        [SerializeField, Min(0.1f)] private float _fadeToBlack = 2f;
        [SerializeField, Min(0f)] private float _creditsFadeIn = 1.5f;

        [Header("Passer la cinématique")]
        [SerializeField, Min(0.2f)] private float _skipHold = 1.2f;
        [Tooltip("Bandes noires du format cinéma (part de la hauteur, en haut et en bas).")]
        [SerializeField, Range(0f, 0.2f)] private float _letterbox = 0.1f;

        private int _shotIndex = -1;
        private float _shotTime;
        private float _shake;
        private float _skipTimer;
        private float _hintVisible;
        private bool _ending;
        private Coroutine _main;
        private DepthOfField _dof;
        private Vignette _vignette;
        private FilmGrain _grain;
        private ColorAdjustments _color;
        private Image _skipBar;
        private CanvasGroup _hint;
        private float _nextDrip;

        private Shot Current => _shotIndex >= 0 && _shotIndex < _shots.Length ? _shots[_shotIndex] : null;

        private void Awake()
        {
            if (_volume != null)
            {
                VolumeProfile profile = _volume.profile;
                profile.TryGet(out _dof);
                profile.TryGet(out _vignette);
                profile.TryGet(out _grain);
                profile.TryGet(out _color);
            }

            BuildOverlay();
        }

        private void Start()
        {
            Cursor.visible = false;
            if (_hero != null)
            {
                _hero.Footstep += OnFootstep;
                _hero.WeaponLanded += OnWeaponLanded;
            }

            if (_keyLight != null)
            {
                _keyLight.enabled = false;
            }

            _main = StartCoroutine(Play());
        }

        private void OnDestroy()
        {
            if (_hero != null)
            {
                _hero.Footstep -= OnFootstep;
                _hero.WeaponLanded -= OnWeaponLanded;
            }
        }

        // ------------------------------------------------------------------
        // Déroulé
        // ------------------------------------------------------------------

        private IEnumerator Play()
        {
            yield return ScreenFade.FadeTo(0f, 0.8f);
            yield return Plan1();
            yield return Plan2();
            yield return Plan3();
            yield return Plan4();
            yield return Plan5();
            yield return Plan6();
            yield return FreezeAndEnd();
        }

        // Plan 1 : contrechamp, l'arche et la mine derrière lui ; il avance vers la caméra, s'arrête, se retourne.
        private IEnumerator Plan1()
        {
            Shot shot = BeginShot(0);
            Place(shot.Marks[0].position, shot.Marks[2].position - shot.Marks[0].position);
            _hero.Slump = 0.7f;
            _hero.Snap();
            SetFace(surprise: 0f, joy: 0f, sorrow: 0.3f, closed: 0f, tremble: 0f, snap: true);
            // Il a la lanterne dans le dos : une lumière de trois quarts le suit et garde son visage lisible.
            KeyFollow(new Vector3(0.9f, 0.8f, 0.9f), 1.2f);
            _audio.SetLoop("amb_cave", 0.55f, 0f);
            _audio.SetLoop("amb_lava", 0.3f, 0f);

            yield return Walk(shot.Marks[1].position, 0.45f);
            yield return Wait(0.7f);
            _hero.LookYaw = 125f;
            yield return Wait(2.2f);
            _hero.LookYaw = 0f;
            _hero.LookPitch = -6f;
            yield return Wait(0.9f);
            _hero.LookPitch = 0f;
            _hero.Slump = 0.5f;
            yield return Walk(shot.Marks[2].position, 0.5f, cutAtEnd: true);
        }

        // Plan 2 : de dos, de trois quarts ; il marque un arrêt, regarde derrière lui, remarque la lumière et repart.
        private IEnumerator Plan2()
        {
            Shot shot = BeginShot(1);
            KeyLight(Vector3.zero, 0f);
            Place(shot.Marks[0].position, shot.Marks[2].position - shot.Marks[0].position);
            _hero.Slump = 0.5f;
            _hero.Snap();
            SetFace(surprise: 0f, joy: 0f, sorrow: 0.3f, closed: 0f, tremble: 0f, snap: true);
            _audio.SetLoop("amb_lava", 0f, 3f);
            _audio.SetLoop("ending_treasure_hum", 0.15f, 2f);

            yield return Walk(shot.Marks[1].position, 0.5f);
            yield return Wait(0.5f);
            _hero.LookYaw = 75f;
            yield return Wait(1.5f);
            _hero.LookYaw = -30f;
            _hero.Slump = 0.2f;
            SetFace(surprise: 0.4f, joy: 0f, sorrow: 0.1f, closed: 0f, tremble: 0f);
            _audio.SetLoop("ending_treasure_hum", 0.35f, 3f);
            yield return Wait(1.3f);
            _hero.LookYaw = 0f;
            yield return Walk(shot.Marks[2].position, 0.6f, cutAtEnd: true);
        }

        // Plan 3 : la porte ouverte sur le trésor ; il entre par la gauche, se tourne vers la lumière, ébahi, et lâche
        // son arme.
        private IEnumerator Plan3()
        {
            Shot shot = BeginShot(2);
            // Contre-jour de la porte : une lumière de trois quarts garde du détail et du volume dans la silhouette.
            KeyFollow(new Vector3(0.9f, 0.7f, 1.0f), 0.9f);
            Place(shot.Marks[0].position, shot.Marks[1].position - shot.Marks[0].position);
            _hero.Slump = 0.2f;
            _hero.Snap();
            _audio.SetLoop("amb_cave", 0.3f, 2f);
            _audio.SetLoop("ending_treasure_hum", 0.5f, 2f);
            _audio.SetLoop("ending_gold_shimmer", 0.3f, 2f, "amb_crystals");

            yield return Walk(shot.Marks[1].position, 0.6f);
            yield return Wait(0.25f);
            _hero.LookYaw = -50f;
            yield return Wait(0.35f);
            _audio.Play("ending_treasure_reveal", 0.8f);
            yield return Turn(shot.Marks[2].position - _hero.transform.position, 1.1f);
            _hero.LookYaw = 0f;
            _hero.Slump = 0f;
            _hero.Amaze = 1f;
            SetFace(surprise: 0.9f, joy: 0f, sorrow: 0f, closed: 0f, tremble: 0f);
            _hero.LookPitch = 6f;
            _audio.SetLoop("ending_gold_shimmer", 0.5f, 1.5f, "amb_crystals");
            yield return Wait(1.6f);
            _hero.DropWeapon(_hero.transform.position.y);
            yield return Wait(2f);
        }

        // Plan 4 : gros plan sur le visage, éclairé par l'or : euphorie, puis tristesse et soulagement, une larme.
        private IEnumerator Plan4()
        {
            Shot shot = BeginShot(3);
            Place(shot.Marks[0].position, shot.Marks[1].position - shot.Marks[0].position);
            _hero.Amaze = 1f;
            _hero.LookPitch = 4f;
            _hero.Snap();
            SetFace(surprise: 0.9f, joy: 0f, sorrow: 0f, closed: 0f, tremble: 0f, snap: true);
            // Lumière douce venue du trésor, un peu du côté de la caméra pour modeler le visage.
            Vector3 heroRight = Vector3.Cross(Vector3.up, _hero.Forward);
            KeyLight(_hero.HeadPosition + _hero.Forward * 0.8f - heroRight * 0.35f + Vector3.up * 0.3f, 0.6f, range: 2f);
            _audio.SetLoop("amb_cave", 0.12f, 1f);

            yield return Wait(0.9f);
            _audio.Play("ending_breath", 0.7f);
            SetFace(surprise: 0.25f, joy: 0.85f, sorrow: 0f, closed: 0f, tremble: 0.2f);
            yield return Wait(1.3f);
            SetFace(surprise: 0f, joy: 0.55f, sorrow: 0.75f, closed: 0f, tremble: 0.7f);
            _hero.Sob = 0.5f;
            _hero.LookPitch = 0f;
            for (float t = 0f; t < 2.6f; t += Time.deltaTime)
            {
                _face.Tear = t / 2.6f;
                yield return null;
            }

            _face.Tear = -1f;
            _hero.Sob = 0f;
        }

        // Plan 5 : dans la salle du trésor, il prend son élan, court et plonge dans la montagne d'or.
        private IEnumerator Plan5()
        {
            Shot shot = BeginShot(4);
            Place(shot.Marks[0].position, shot.Marks[1].position - shot.Marks[0].position);
            _hero.Amaze = 0f;
            _hero.Snap();
            SetFace(surprise: 0f, joy: 1f, sorrow: 0f, closed: 0f, tremble: 0f, snap: true);
            KeyLight(Vector3.zero, 0f);
            _audio.SetLoop("ending_gold_shimmer", 0.5f, 0.5f, "amb_crystals");
            _audio.SetLoop("amb_cave", 0f, 1f);

            _hero.Crouch = 1f;
            yield return Wait(0.55f);
            _hero.Crouch = 0f;
            yield return Run(shot.Marks[1].position, 4.6f);
            yield return DiveInto(shot.Marks[2].position, 0.8f);
            yield return Wait(1.6f);
        }

        // Plan 6 : allongé dans l'or, bras écartés, heureux ; quelques pièces retombent encore.
        private IEnumerator Plan6()
        {
            Shot shot = BeginShot(5);
            Vector3 spot = shot.Marks[0].position;
            Vector3 headward = shot.Marks[1].position - spot;
            headward.y = 0f;
            headward.Normalize();
            _hero.ResetPose();
            _hero.Lie = 1f;
            _hero.Snap();
            // Allongé sur le dos, la tête vers le haut de la pente : le bassin se pose juste au-dessus de l'or.
            float surface = GoldPile.SurfaceAt(spot, spot.y);
            float uphill = GoldPile.SurfaceAt(spot + headward * 0.8f, surface) - surface;
            float slope = Mathf.Atan2(uphill, 0.8f) * Mathf.Rad2Deg;
            Quaternion rotation = EndingHero.Facing(-headward) * Quaternion.Euler(0f, 0f, -slope);
            Vector3 hips = new Vector3(spot.x, surface + 0.14f, spot.z);
            _hero.transform.SetPositionAndRotation(hips - rotation * new Vector3(0f, EndingHero.HipsHeight, 0f), rotation);
            SetFace(surprise: 0f, joy: 1f, sorrow: 0f, closed: 0.85f, tremble: 0f, snap: true);
            KeyFollow(new Vector3(1.0f, 1.2f, 0.6f), 1.4f);
            _coins.Rain(_hero.HipsPosition, 1.8f, 3f, 16f, 3f);
            _audio.Play("ending_coins_trickle", 0.7f);
            _audio.SetLoop("ending_gold_shimmer", 0.35f, 1f, "amb_crystals");
            yield return Wait(shot.Duration);
        }

        // Image figée : le temps s'arrête, grain et vignette montent, puis fondu au noir et crédits.
        private IEnumerator FreezeAndEnd()
        {
            _ending = true;
            Time.timeScale = 0f;
            _audio.FadeOutAll(_freezeHold + _fadeToBlack);
            float grain0 = _grain != null ? _grain.intensity.value : 0f;
            float vignette0 = _vignette != null ? _vignette.intensity.value : 0f;
            float saturation0 = _color != null ? _color.saturation.value : 0f;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 1.2f)
            {
                float e = t * t * (3f - 2f * t);
                if (_grain != null)
                {
                    _grain.intensity.value = Mathf.Lerp(grain0, 0.6f, e);
                }

                if (_vignette != null)
                {
                    _vignette.intensity.value = Mathf.Lerp(vignette0, 0.5f, e);
                }

                if (_color != null)
                {
                    _color.saturation.value = Mathf.Lerp(saturation0, saturation0 - 18f, e);
                }

                yield return null;
            }

            yield return new WaitForSecondsRealtime(Mathf.Max(0f, _freezeHold - 1.2f));
            yield return ScreenFade.FadeTo(1f, _fadeToBlack);
            LoadCredits();
        }

        // ------------------------------------------------------------------
        // Mise en scène
        // ------------------------------------------------------------------

        private Shot BeginShot(int index)
        {
            _shotIndex = index;
            _shotTime = 0f;
            _shake = 0f;
            Shot shot = Current;
            _camera.fieldOfView = shot.FieldOfView;
            if (_dof != null)
            {
                _dof.aperture.value = shot.Aperture;
                _dof.focalLength.value = shot.FocalLength;
            }

            UpdateCamera();
            return shot;
        }

        private void Place(Vector3 position, Vector3 facing)
        {
            _hero.transform.position = position;
            _hero.transform.rotation = EndingHero.Facing(facing);
            _hero.ResetPose();
        }

        private void SetFace(float surprise, float joy, float sorrow, float closed, float tremble, bool snap = false)
        {
            _face.Surprise = surprise;
            _face.Joy = joy;
            _face.Sorrow = sorrow;
            _face.EyesClosed = closed;
            _face.Tremble = tremble;
            if (snap)
            {
                _face.Snap();
            }
        }

        // URP en Forward ne garde que 4 lumières par objet, et le héros est souvent à portée de 6 ou 7 lampes : sans
        // priorité, la lumière du héros comptait ou non selon les images (visage tantôt orangé, tantôt jaune brûlé).
        // Elle est donc toujours « importante », avec une portée courte pour ne pas prendre la place d'une lampe sur
        // le décor alentour.
        private void KeyLight(Vector3 position, float intensity, float range = 2.6f, bool important = true)
        {
            _keyFollows = false;
            if (_keyLight == null)
            {
                return;
            }

            _keyLight.enabled = intensity > 0f;
            _keyLight.transform.position = position;
            _keyLight.intensity = intensity;
            _keyLight.range = range;
            _keyLight.renderMode = important ? LightRenderMode.ForcePixel : LightRenderMode.Auto;
        }

        // Lumière principale de trois quarts qui suit le héros. Le décalage est donné par rapport à la caméra :
        // x vers la droite de l'image, y vers le haut, z vers la caméra. De face, elle l'aplatissait ; de profil,
        // elle laissait la moitié de la tête dans le noir.
        private void KeyFollow(Vector3 offset, float intensity)
        {
            KeyLight(Vector3.zero, intensity);
            _keyFollows = intensity > 0f;
            _keyOffset = offset;
            PlaceKeyLight();
        }

        private void PlaceKeyLight()
        {
            if (!_keyFollows || _keyLight == null || _camera == null)
            {
                return;
            }

            Transform cam = _camera.transform;
            Vector3 target = (_hero.HeadPosition + _hero.HipsPosition) * 0.5f;
            Vector3 toCamera = cam.position - target;
            toCamera.y = 0f;
            Vector3 right = cam.right;
            right.y = 0f;
            _keyLight.transform.position = target + right.normalized * _keyOffset.x + Vector3.up * _keyOffset.y
                + toCamera.normalized * _keyOffset.z;
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                yield return null;
            }
        }

        // Marche lente et hésitante jusqu'à la marque : démarre et s'arrête en douceur. Avec cutAtEnd, le plan
        // coupe à la fin de sa durée même s'il n'est pas arrivé.
        private IEnumerator Walk(Vector3 target, float speed, bool cutAtEnd = false)
        {
            Transform hero = _hero.transform;
            target.y = hero.position.y;
            float current = 0f;
            while (true)
            {
                Vector3 to = target - hero.position;
                float distance = to.magnitude;
                if (distance < 0.02f || (cutAtEnd && _shotTime >= Current.Duration))
                {
                    break;
                }

                float wanted = Mathf.Min(speed, distance * 1.6f + 0.05f);
                current = Mathf.MoveTowards(current, wanted, speed * 1.5f * Time.deltaTime);
                hero.position += to / distance * Mathf.Min(distance, current * Time.deltaTime);
                hero.rotation = Quaternion.Slerp(hero.rotation, EndingHero.Facing(to), 1f - Mathf.Exp(-4f * Time.deltaTime));
                _hero.Speed = current;
                yield return null;
            }

            _hero.Speed = 0f;
        }

        // Course jusqu'à la marque d'appel, en accélérant.
        private IEnumerator Run(Vector3 target, float speed)
        {
            Transform hero = _hero.transform;
            target.y = hero.position.y;
            float current = 1f;
            while (true)
            {
                Vector3 to = target - hero.position;
                float distance = to.magnitude;
                current = Mathf.MoveTowards(current, speed, speed * 1.4f * Time.deltaTime);
                float step = current * Time.deltaTime;
                if (distance <= step)
                {
                    hero.position = target;
                    break;
                }

                hero.position += to / distance * step;
                hero.rotation = EndingHero.Facing(to);
                _hero.Speed = current;
                yield return null;
            }
        }

        // Plongeon en cloche jusqu'à la marque d'arrivée, corps à l'horizontale, puis gerbe de pièces.
        private IEnumerator DiveInto(Vector3 landing, float duration)
        {
            Transform hero = _hero.transform;
            Vector3 start = hero.position;
            float surface = GoldPile.SurfaceAt(landing, landing.y);
            // À l'horizontale, le bassin pivote à 0,69 m au-dessus des pieds : on le pose juste dans l'or.
            Vector3 end = new Vector3(landing.x, surface - EndingHero.HipsHeight + 0.18f, landing.z);
            float apex = Mathf.Max(start.y, end.y) + 1.1f;
            _audio.Play("player_jump", 0.8f);
            _hero.Speed = 0f;
            _hero.Dive = 1f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
            {
                float y = QuadraticArc(start.y, apex, end.y, t);
                Vector3 flat = Vector3.Lerp(start, end, t);
                hero.position = new Vector3(flat.x, y, flat.z);
                yield return null;
            }

            hero.position = end;
            _shake = 0.35f;
            Vector3 impact = _hero.HipsPosition;
            _coins.Burst(impact, Vector3.up + _hero.Forward * 0.4f, 70, 5.2f, 50f);
            _audio.Play("ending_coins_splash", 1f, 1f, "player_land");
        }

        private static float QuadraticArc(float a, float apex, float b, float t)
        {
            // Parabole passant par a (t = 0), b (t = 1) et culminant près de apex.
            float mid = 2f * apex - 0.5f * (a + b);
            float u = 1f - t;
            return u * u * a + 2f * u * t * mid + t * t * b;
        }

        // Le héros pivote sur place vers cette direction.
        private IEnumerator Turn(Vector3 direction, float duration)
        {
            Transform hero = _hero.transform;
            Quaternion from = hero.rotation;
            Quaternion to = EndingHero.Facing(direction);
            for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
            {
                float e = t * t * (3f - 2f * t);
                hero.rotation = Quaternion.Slerp(from, to, e);
                _hero.Speed = 0.35f * Mathf.Sin(t * Mathf.PI);
                yield return null;
            }

            hero.rotation = to;
            _hero.Speed = 0f;
        }

        private void OnFootstep()
        {
            if (_ending || _audio == null)
            {
                return;
            }

            bool running = _hero.Speed > 2f;
            _audio.Play("player_step", running ? 0.9f : 0.5f, running ? 1f : 0.92f);
        }

        private void OnWeaponLanded(float impactSpeed)
        {
            _audio.Play("ending_weapon_drop", Mathf.Clamp01(impactSpeed / 3f), 1f, "grenade_bounce");
        }

        // ------------------------------------------------------------------
        // Caméra, mise au point et petits bruits du tunnel
        // ------------------------------------------------------------------

        private void LateUpdate()
        {
            if (_shotIndex < 0)
            {
                return;
            }

            _shotTime += Time.deltaTime;
            UpdateCamera();
            PlaceKeyLight();

            // Gouttes d'eau dans les galeries des trois premiers plans.
            if (_shotIndex <= 2 && Time.time >= _nextDrip)
            {
                if (_nextDrip > 0f)
                {
                    _audio.Play("drip", 0.3f);
                }

                _nextDrip = Time.time + UnityEngine.Random.Range(2.5f, 5f);
            }
        }

        private void UpdateCamera()
        {
            Shot shot = Current;
            if (shot == null || shot.CameraStart == null)
            {
                return;
            }

            Transform end = shot.CameraEnd != null ? shot.CameraEnd : shot.CameraStart;
            float t = Mathf.Clamp01(_shotTime / shot.Duration);
            float e = t * t * (3f - 2f * t);
            Vector3 position = Vector3.Lerp(shot.CameraStart.position, end.position, e);
            Quaternion rotation = Quaternion.Slerp(shot.CameraStart.rotation, end.rotation, e);
            if (shot.FollowHero > 0f)
            {
                Vector3 look = _hero.HipsPosition - position;
                rotation = Quaternion.Slerp(rotation, Quaternion.LookRotation(look), shot.FollowHero);
            }

            if (_shake > 0f)
            {
                _shake = Mathf.Max(0f, _shake - Time.deltaTime);
                float a = _shake * 0.12f;
                position += new Vector3(Mathf.Sin(Time.time * 61f), Mathf.Sin(Time.time * 47f + 1f), 0f) * a;
            }

            _camera.transform.SetPositionAndRotation(position, rotation);

            // Mise au point sur le héros (la tête, ou le corps quand il plonge).
            if (_dof != null && _hero != null)
            {
                Vector3 focus = _shotIndex == 4 ? _hero.HipsPosition : _hero.HeadPosition;
                _dof.focusDistance.value = Mathf.Max(0.1f, Vector3.Dot(focus - position, _camera.transform.forward));
            }
        }

        // ------------------------------------------------------------------
        // Passer la cinématique, bandes noires
        // ------------------------------------------------------------------

        private void Update()
        {
            if (_ending)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (SkipHeld())
            {
                _skipTimer += dt;
                _hintVisible = 2f;
            }
            else
            {
                _skipTimer = Mathf.Max(0f, _skipTimer - dt * 2f);
                _hintVisible -= dt;
            }

            if (_hint != null)
            {
                _hint.alpha = Mathf.MoveTowards(_hint.alpha, _hintVisible > 0f ? 1f : 0f, dt * 4f);
                _skipBar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_skipTimer / _skipHold), 1f);
            }

            if (_skipTimer >= _skipHold)
            {
                StartCoroutine(Skip());
            }
        }

        private IEnumerator Skip()
        {
            _ending = true;
            if (_main != null)
            {
                StopCoroutine(_main);
            }

            if (_hint != null)
            {
                _hint.alpha = 0f;
            }

            _audio.FadeOutAll(0.6f);
            yield return ScreenFade.FadeTo(1f, 0.6f);
            LoadCredits();
        }

        private void LoadCredits()
        {
            Time.timeScale = 1f;
            if (!SceneLoader.CanLoad(_creditsScene))
            {
                Debug.LogWarning($"[Cinématique] Scène « {_creditsScene} » absente des Build Settings.");
                ScreenFade.Set(0f);
                return;
            }

            // Pas de SceneLoader.Load : la cinématique s'éteint dans le silence, sans le son de transition.
            ScreenFade.FadeInAfterNextLoad(_creditsFadeIn);
            SceneLoader.ResetTime();
            SceneManager.LoadScene(_creditsScene);
        }

        private static bool SkipHeld()
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (k != null && (k.escapeKey.isPressed || k.enterKey.isPressed || k.spaceKey.isPressed || k.numpadEnterKey.isPressed))
                   || (g != null && (g.startButton.isPressed || g.buttonSouth.isPressed || g.buttonEast.isPressed));
        }

        private void BuildOverlay()
        {
            var root = new GameObject("Interface cinématique");
            root.transform.SetParent(transform, false);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            if (_letterbox > 0f)
            {
                Bar(root.transform, "Bande haute", new Vector2(0f, 1f - _letterbox), Vector2.one, Color.black);
                Bar(root.transform, "Bande basse", Vector2.zero, new Vector2(1f, _letterbox), Color.black);
            }

            var hint = new GameObject("Passer");
            hint.transform.SetParent(root.transform, false);
            _hint = hint.AddComponent<CanvasGroup>();
            _hint.alpha = 0f;
            var hintRect = hint.AddComponent<RectTransform>();
            hintRect.anchorMin = hintRect.anchorMax = new Vector2(1f, 0f);
            hintRect.pivot = new Vector2(1f, 0f);
            hintRect.anchoredPosition = new Vector2(-48f, 30f);
            hintRect.sizeDelta = new Vector2(420f, 52f);

            var label = new GameObject("Texte").AddComponent<Text>();
            label.transform.SetParent(hint.transform, false);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = "MAINTENIR POUR PASSER";
            label.fontSize = 22;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.UpperRight;
            label.color = new Color(0.95f, 0.9f, 0.8f, 0.9f);
            label.raycastTarget = false;
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            Image track = Bar(hint.transform, "Jauge", new Vector2(0.45f, 0f), new Vector2(1f, 0.1f), new Color(1f, 1f, 1f, 0.2f));
            _skipBar = Bar(track.transform, "Remplissage", Vector2.zero, new Vector2(0f, 1f), new Color(0.95f, 0.75f, 0.3f, 1f));
        }

        private static Image Bar(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            var image = new GameObject(name).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return image;
        }
    }
}
