using System;
using System.Collections;
using System.Collections.Generic;
using Lockwork.Sim;
using RackAndRun.Audio;
using RackAndRun.Combat;
using RackAndRun.Settings;
using RackAndRun.UI;
using RackAndRun.Weapon;
using UnityEngine;

namespace RackAndRun.Tutorial
{
    /// <summary>
    /// Seconde partie du tutoriel : l'arme.
    /// <list type="number">
    /// <item>Au départ, la zone de l'arme est cachée (le jeu prend tout l'écran) et l'arme tire à l'infini, sans
    /// incident : le joueur apprend à tirer sur les cibles du parcours.</item>
    /// <item>Dans la zone d'incident, le premier tir enraye l'arme (incident scénarisé) et le cadre de l'arme entre
    /// en glissant depuis la droite, en rognant la zone de jeu.</item>
    /// <item>Une suite de leçons courtes, propre à l'arme de la difficulté, montre chaque manipulation : texte bref
    /// et pièces concernées en surbrillance. Le joueur fait tout lui-même, rien n'est automatisé.</item>
    /// <item>Les leçons finies, la dernière porte s'ouvre une fois ses cibles détruites. Derrière, la porte de fin
    /// de niveau (<see cref="RackAndRun.Level.LevelExit"/>) mène au niveau suivant et termine le tutoriel.</item>
    /// </list>
    /// </summary>
    public class TutorialWeaponTraining : MonoBehaviour
    {
        [Header("Références (vides = cherchées dans la scène)")]
        [SerializeField] private WeaponZoneController _weaponZone;
        [SerializeField] private SplitScreenLayout _layout;
        [SerializeField] private TutorialPromptDisplay _display;

        [Header("Incident scénarisé")]
        [Tooltip("Zone où le prochain tir provoque l'incident.")]
        [SerializeField] private Collider2D _incidentZone;
        [Tooltip("Incident du Glock et du M16 : il ne doit pas se régler tout seul pendant l'entrée du cadre.")]
        [SerializeField] private MalfunctionType _magazineMalfunction = MalfunctionType.DoubleFeed;
        [Tooltip("Incident du M590 : pomper ne suffit pas à le régler.")]
        [SerializeField] private MalfunctionType _shotgunMalfunction = MalfunctionType.TubeDoubleFeed;
        [Tooltip("Délai après le coup avant l'incident (s) : le cycle de l'arme doit être fini, sinon il peut le défaire.")]
        [SerializeField, Min(0f)] private float _incidentDelay = 0.25f;
        [Tooltip("Durée de l'entrée du cadre de l'arme (s).")]
        [SerializeField, Min(0.05f)] private float _slideDuration = 0.7f;
        [SerializeField] private string _incidentSound = "ui_dialog_open";

        [Header("Leçons")]
        [Tooltip("Pause entre deux leçons réussies (s).")]
        [SerializeField, Min(0f)] private float _stepPause = 0.8f;
        [SerializeField] private string _stepSound = "ui_confirm";
        [SerializeField] private string _incidentText = "Incident de tir ! {Interact} sur les pièces en orange pour débloquer l'arme";
        [SerializeField] private string _switchZoneHint = "{SwitchZone} : passer dans le cadre de l'arme";
        [Tooltip("Ajouté à l'incident du Glock et du M16, dont la résolution demande de bloquer la culasse ouverte.")]
        [SerializeField] private string _lockSlideHint = "Culasse tirée + {LockSlide} : la bloquer ouverte";
        [SerializeField] private string _finalText = "Bien joué ! Détruis les dernières cibles pour finir";

        [Header("Fin")]
        [Tooltip("Porte ouverte quand les leçons sont finies (et ses cibles détruites).")]
        [SerializeField] private TutorialGate _finalGate;

        private struct Lesson
        {
            public string Text;
            public string[] Controls;
            public Action Begin;
            public Func<bool> Done;
        }

        private RackRunWeapon _weapon;
        private Collider2D _player;
        private Health _playerHealth;
        private bool _shotInZone;

        private void Awake()
        {
            if (_weaponZone == null) _weaponZone = FindFirstObjectByType<WeaponZoneController>();
            if (_layout == null) _layout = FindFirstObjectByType<SplitScreenLayout>();
            if (_display == null) _display = FindFirstObjectByType<TutorialPromptDisplay>();

            // Cadre de l'arme caché dès la première image.
            if (_layout != null) _layout.WeaponZoneReveal = 0f;
        }

        private void Start()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                _player = player.GetComponent<Collider2D>();
                _playerHealth = player.GetComponent<Health>();
            }

            if (_weaponZone != null) _weaponZone.ShotFired += OnShot;
            StartCoroutine(Run());
        }

        private void OnDestroy()
        {
            if (_weaponZone != null) _weaponZone.ShotFired -= OnShot;
        }

        private void OnShot()
        {
            if (IsPlayerIn(_incidentZone)) _shotInZone = true;
        }

        private IEnumerator Run()
        {
            // L'arme est sortie au Start de la zone de l'arme.
            while (_weaponZone == null || _weaponZone.ActiveWeapon == null) yield return null;
            _weapon = _weaponZone.ActiveWeapon;
            PrepareForPractice();

            _shotInZone = false;
            while (!_shotInZone) yield return null;

            // Incident : l'arme s'enraye juste après le coup, une fois son cycle fini (sinon le mouvement de la
            // culasse peut le défaire avant même que le cadre soit entré), puis le cadre entre.
            _weapon.PracticeAmmo = false;
            IMechanism action = _weapon.Action;
            float waited = 0f;
            while (waited < 1f && (action.TimeSinceShot < _incidentDelay || action.S > 0.001))
            {
                waited += Time.deltaTime;
                yield return null;
            }

            _weaponZone.TriggerMalfunction(_weapon is M590InteractiveWeapon ? _shotgunMalfunction : _magazineMalfunction);
            GameSfx.Play(_incidentSound, null, 1f, 0f);
            StartCoroutine(SlideIn());

            yield return WaitFor(() => _weapon.ActiveMalfunction == MalfunctionType.None, IncidentPrompt());
            yield return StepDone();

            foreach (Lesson lesson in LessonsFor(_weapon))
            {
                lesson.Begin?.Invoke();
                _weapon.SetGuideHighlights(lesson.Controls);
                yield return WaitFor(lesson.Done, lesson.Text);
                _weapon.SetGuideHighlights();
                yield return StepDone();
            }

            if (_finalGate != null) _finalGate.Unlock();
            Show(_finalText);
            while (_finalGate != null && !_finalGate.IsOpen) yield return null;
            if (_display != null) _display.Hide(_finalText);
        }

        // Tir à volonté : pas d'incident dynamique, munitions infinies, sélecteur sur tir.
        private void PrepareForPractice()
        {
            _weapon.SetDynamicMode(DynamicMalfunctionPreset.Off);
            _weapon.PracticeAmmo = true;
            IMechanism action = _weapon.Action;
            if (action != null && action.Safe)
            {
                for (int i = 0; i < action.Modes.Count; i++)
                {
                    if (action.Modes[i].Fires)
                    {
                        action.Mode = i;
                        break;
                    }
                }
            }
        }

        private IEnumerator SlideIn()
        {
            if (_layout == null) yield break;
            float t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / _slideDuration);
                _layout.WeaponZoneReveal = Mathf.SmoothStep(0f, 1f, t);
                yield return null;
            }
        }

        // Attend la réussite d'une leçon. Un incident causé entre-temps passe avant : son texte le remplace.
        private IEnumerator WaitFor(Func<bool> done, string text)
        {
            while (!done())
            {
                Show(_weapon.ActiveMalfunction != MalfunctionType.None ? IncidentPrompt() : text);
                yield return null;
            }
        }

        private IEnumerator StepDone()
        {
            GameSfx.Play(_stepSound, null, 0.7f, 0f);
            if (_display != null) _display.Hide();
            yield return new WaitForSeconds(_stepPause);
        }

        private string IncidentPrompt()
        {
            // À la manette, le curseur ne passe dans le cadre qu'avec la gâchette gauche (réglage par défaut).
            bool needsSwitch = InputPromptResolver.UsingGamepad && GameSettings.ZoneSwitchOnlyWithLt;
            string text = _incidentText;
            if (_weapon != null && _weapon.HasDetachableMagazine) text += $"  ·  {_lockSlideHint}";
            return needsSwitch ? $"{text}  ·  {_switchZoneHint}" : text;
        }

        private void Show(string text)
        {
            if (_display != null) _display.Show(text);
        }

        private bool IsAlive() => _playerHealth == null || !_playerHealth.IsDead;

        private bool IsPlayerIn(Collider2D zone)
        {
            return zone != null && _player != null && IsAlive() && zone.OverlapPoint(_player.bounds.center);
        }

        // Leçons de l'arme en main. Textes courts : la surbrillance montre où agir.
        private static List<Lesson> LessonsFor(RackRunWeapon weapon)
        {
            IMechanism a = weapon.Action;
            var lessons = new List<Lesson>();
            if (weapon is M590InteractiveWeapon)
            {
                int shotsAtStart = 0;
                lessons.Add(new Lesson
                {
                    Text = "Pompe : après chaque tir, tire la pompe à fond vers toi puis repousse-la. Tire deux fois",
                    Controls = new[] { "forend" },
                    Begin = () => { shotsAtStart = a.ShotsFired; a.SetMagazine(1, null, MagKind.Good); },
                    Done = () => a.ShotsFired >= shotsAtStart + 2,
                });
                lessons.Add(new Lesson
                {
                    Text = "Recharge : glisse des cartouches dans le tube par la fenêtre de chargement (3)",
                    Controls = new[] { "load_port" },
                    Done = () => a.MagRounds >= 3,
                });
                lessons.Add(new Lesson
                {
                    Text = "Pompe pour monter une cartouche dans la chambre",
                    Controls = new[] { "forend" },
                    Done = () => a.Chamber == Chamber.Live && a.S < 0.001,
                });
                AddSafetyLessons(lessons, a, "safety", "Mets la sûreté (sur le dessus du boîtier)", "Retire la sûreté pour pouvoir tirer");
                return lessons;
            }

            bool pistol = weapon is G17InteractiveWeapon;
            lessons.Add(new Lesson
            {
                Text = "Vide l'arme : {Attack} sur les cibles jusqu'à ce qu'elle ne tire plus",
                Controls = null,
                Begin = () => { if (a.MagSeated) a.SetMagazine(Mathf.Min(3, a.MagRounds), null, MagKind.Good); },
                Done = () => a.MagRounds == 0 && a.Chamber != Chamber.Live,
            });
            lessons.Add(new Lesson
            {
                Text = "Arme vide, culasse ouverte. Éjecte le chargeur vide : bouton du chargeur, ou fais-le glisser hors de l'arme",
                Controls = new[] { "mag_release", "mag_body" },
                Done = () => weapon.IsMagazineOut,
            });
            lessons.Add(new Lesson
            {
                Text = pistol ? "Prends le chargeur plein et glisse-le dans la poignée" : "Prends le chargeur plein et enfonce-le dans le puits",
                Controls = new[] { "spare_mag", "mag_body" },
                Done = () => !weapon.IsMagazineOut && a.MagRounds > 0,
            });
            lessons.Add(new Lesson
            {
                Text = pistol
                    ? "Relâche la glissière (arrêtoir, ou tire-la et lâche-la) pour chambrer une cartouche"
                    : "Appuie sur l'arrêtoir de culasse (ou manœuvre le levier) pour chambrer une cartouche",
                Controls = pistol ? new[] { "slide_stop", "slide" } : new[] { "bolt_catch", "handle" },
                Done = () => a.Chamber == Chamber.Live && a.S < 0.001,
            });
            if (weapon is M16InteractiveWeapon)
            {
                AddSafetyLessons(lessons, a, "selector", "Mets le sélecteur sur SÛRETÉ", "Remets le sélecteur sur TIR");
            }

            return lessons;
        }

        private static void AddSafetyLessons(List<Lesson> lessons, IMechanism a, string control, string onText, string offText)
        {
            lessons.Add(new Lesson { Text = onText, Controls = new[] { control }, Done = () => a.Safe });
            lessons.Add(new Lesson { Text = offText, Controls = new[] { control }, Done = () => !a.Safe });
        }
    }
}
