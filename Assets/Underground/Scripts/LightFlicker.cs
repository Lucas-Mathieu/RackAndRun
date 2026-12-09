using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Fait vaciller une lumière 2D (torche, lanterne, lave) : intensité et rayon suivent un bruit doux.
/// Chaque lumière a sa propre graine, elles ne vacillent donc jamais ensemble.
/// </summary>
[RequireComponent(typeof(Light2D))]
public class LightFlicker : MonoBehaviour
{
    [Tooltip("Variation de l'intensité (0,2 = ±20 %).")]
    public float intensityAmount = 0.15f;
    [Tooltip("Variation du rayon (0,05 = ±5 %).")]
    public float radiusAmount = 0.05f;
    [Tooltip("Vitesse du vacillement.")]
    public float speed = 6f;

    Light2D _light;
    float _baseIntensity, _baseRadius, _seed;

    void Awake()
    {
        _light = GetComponent<Light2D>();
        _baseIntensity = _light.intensity;
        _baseRadius = _light.pointLightOuterRadius;
        _seed = Random.value * 100f;
    }

    void Update()
    {
        float n = Mathf.PerlinNoise(_seed, Time.time * speed) * 2f - 1f;
        _light.intensity = _baseIntensity * (1f + intensityAmount * n);
        _light.pointLightOuterRadius = _baseRadius * (1f + radiusAmount * n);
    }
}
