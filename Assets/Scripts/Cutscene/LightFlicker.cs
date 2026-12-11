using UnityEngine;

namespace RackAndRun.Cutscene
{
    /// <summary>
    /// Lumière de flamme (torche, lanterne) ou lueur du trésor qui vacille doucement, et images de la flamme du sprite
    /// qui défilent. L'intensité varie autour de celle réglée sur la lumière.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public sealed class LightFlicker : MonoBehaviour
    {
        [Tooltip("Variation de l'intensité (0,2 = ±20 %).")]
        [SerializeField, Range(0f, 1f)] private float _amount = 0.18f;
        [SerializeField, Min(0f)] private float _speed = 6f;

        [Header("Flamme animée (facultatif)")]
        [SerializeField] private Renderer _flameRenderer;
        [SerializeField] private Texture[] _flameFrames = new Texture[0];
        [SerializeField, Min(1f)] private float _framesPerSecond = 8f;

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        private Light _light;
        private float _baseIntensity;
        private float _seed;
        private MaterialPropertyBlock _block;

        private void Awake()
        {
            _light = GetComponent<Light>();
            _baseIntensity = _light.intensity;
            _seed = Random.value * 100f;
        }

        private void Update()
        {
            float n = Mathf.PerlinNoise(_seed, Time.time * _speed);
            _light.intensity = _baseIntensity * (1f - _amount + 2f * _amount * n);

            if (_flameRenderer != null && _flameFrames.Length > 0)
            {
                _block ??= new MaterialPropertyBlock();
                int frame = (int)((Time.time + _seed) * _framesPerSecond) % _flameFrames.Length;
                _flameRenderer.GetPropertyBlock(_block);
                _block.SetTexture(BaseMapId, _flameFrames[frame]);
                _flameRenderer.SetPropertyBlock(_block);
            }
        }
    }
}
