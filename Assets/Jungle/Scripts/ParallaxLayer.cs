using UnityEngine;

/// <summary>
/// Fait suivre la caméra à une couche de décor avec un facteur de parallaxe.
/// factor = 1  -> la couche suit exactement la caméra (ciel, très loin)
/// factor = 0  -> la couche est fixe dans le monde (plan du jeu)
/// factor < 0  -> la couche défile plus vite que le monde (premier plan)
/// Si la couche est en SpriteRenderer "Tiled", elle se recale toute seule pour boucler à l'infini.
/// </summary>
[ExecuteAlways]
public class ParallaxLayer : MonoBehaviour
{
    [Range(-1f, 1f)] public float factorX = 0.5f;
    [Range(-1f, 1f)] public float factorY = 0.5f;
    [Tooltip("Largeur d'un motif (en unités) pour boucler. 0 = pas de bouclage.")]
    public float loopWidth = 0f;

    Transform cam;
    Vector3 startPos;
    Vector3 camStart;
    bool initialised;

    void OnEnable()
    {
        initialised = false;
    }

    void Init()
    {
        if (Camera.main == null) return;
        cam = Camera.main.transform;
        startPos = transform.position;
        camStart = cam.position;
        initialised = true;
    }

    void LateUpdate()
    {
        if (!Application.isPlaying) return; // en édition, on laisse la couche où elle est
        if (!initialised) Init();
        if (cam == null) return;

        Vector3 delta = cam.position - camStart;
        float x = startPos.x + delta.x * factorX;
        float y = startPos.y + delta.y * factorY;

        if (loopWidth > 0f)
        {
            // distance entre la caméra et la couche, ramenée dans un motif
            float offset = cam.position.x - x;
            x += Mathf.Floor(offset / loopWidth + 0.5f) * loopWidth;
        }

        transform.position = new Vector3(x, y, transform.position.z);
    }
}
