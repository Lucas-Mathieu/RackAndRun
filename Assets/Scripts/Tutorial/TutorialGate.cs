using RackAndRun.Audio;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace RackAndRun.Tutorial
{
    /// <summary>
    /// Mur de tuiles qui barre le parcours du tutoriel tant que ses cibles ne sont pas toutes détruites.
    /// Il peut aussi attendre un feu vert par code (<see cref="Unlock"/>), par exemple la fin d'une leçon.
    /// À l'ouverture, les tuiles du mur sont effacées : leur collision disparaît avec elles.
    /// </summary>
    public class TutorialGate : MonoBehaviour
    {
        [Tooltip("Tilemap du mur (le terrain).")]
        [SerializeField] private Tilemap _tilemap;
        [Tooltip("Cases du mur à effacer, en coordonnées de la grille.")]
        [SerializeField] private RectInt _cells;
        [Tooltip("Cibles à détruire pour ouvrir.")]
        [SerializeField] private TutorialTarget[] _targets = new TutorialTarget[0];
        [Tooltip("N'ouvre qu'après un appel à Unlock (fin d'une leçon), en plus des cibles.")]
        [SerializeField] private bool _waitForUnlock;
        [Tooltip("Instruction réussie à l'ouverture (but « External »). Facultatif.")]
        [SerializeField] private TutorialPromptTrigger _step;
        [SerializeField] private string _openSound = "ui_start_game";

        public bool IsOpen { get; private set; }

        public bool AllTargetsDestroyed
        {
            get
            {
                foreach (TutorialTarget target in _targets)
                {
                    if (target != null && !target.IsDestroyed)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>Cibles encore debout.</summary>
        public int TargetsLeft
        {
            get
            {
                int left = 0;
                foreach (TutorialTarget target in _targets)
                {
                    if (target != null && !target.IsDestroyed)
                    {
                        left++;
                    }
                }

                return left;
            }
        }

        private bool _unlocked;

        /// <summary>Feu vert du code : la porte s'ouvre dès que ses cibles sont détruites.</summary>
        public void Unlock()
        {
            _unlocked = true;
        }

        private void Update()
        {
            if (!IsOpen && (_unlocked || !_waitForUnlock) && AllTargetsDestroyed)
            {
                Open();
            }
        }

        private void Open()
        {
            IsOpen = true;
            if (_tilemap != null)
            {
                for (int x = _cells.xMin; x < _cells.xMax; x++)
                {
                    for (int y = _cells.yMin; y < _cells.yMax; y++)
                    {
                        _tilemap.SetTile(new Vector3Int(x, y, 0), null);
                    }
                }
            }

            GameSfx.Play(_openSound, transform.position, 0.6f, 0f);
            if (_step != null)
            {
                _step.Complete();
            }
        }
    }
}
