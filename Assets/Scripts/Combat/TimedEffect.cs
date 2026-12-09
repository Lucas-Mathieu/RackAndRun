using UnityEngine;

namespace RackAndRun.Combat
{
    /// <summary>PLACEHOLDER : effet visuel bref (explosion) qui grossit puis se détruit.</summary>
    public class TimedEffect : MonoBehaviour
    {
        [SerializeField, Min(0.02f)] private float _duration = 0.25f;
        [Tooltip("Taille au début de l'effet, en proportion de la taille finale.")]
        [SerializeField, Range(0f, 1f)] private float _startScale = 0.3f;

        private Vector3 _baseScale;
        private float _age;

        private void Awake()
        {
            _baseScale = transform.localScale;
            transform.localScale = _baseScale * _startScale;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age >= _duration)
            {
                Destroy(gameObject);
                return;
            }

            transform.localScale = _baseScale * Mathf.Lerp(_startScale, 1f, _age / _duration);
        }
    }
}
