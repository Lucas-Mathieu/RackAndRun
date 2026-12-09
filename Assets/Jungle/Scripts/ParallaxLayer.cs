using UnityEngine;

/// <summary>
/// Fait suivre la caméra à une couche de décor avec un facteur de parallaxe.
/// factor = 1  -> la couche suit exactement la caméra (ciel, très loin)
/// factor = 0  -> la couche est fixe dans le monde (plan du jeu)
/// factor < 0  -> la couche défile plus vite que le monde (premier plan)
/// Si la couche est en SpriteRenderer "Tiled", elle se recale toute seule pour boucler à l'infini.
///
/// Le décalage est calculé par rapport à une position de caméra de référence (celle pour laquelle la
/// couche a été placée dans l'éditeur), pas par rapport à la position de la caméra au lancement :
/// ainsi le décor est toujours au même endroit, peu importe où la caméra démarre.
/// </summary>
[ExecuteAlways]
public class ParallaxLayer : MonoBehaviour
{
    [Range(-1f, 1f)] public float factorX = 0.5f;
    [Range(-1f, 1f)] public float factorY = 0.5f;
    [Tooltip("Largeur d'un motif (en unités) pour boucler. 0 = pas de bouclage.")]
    public float loopWidth = 0f;
    [Tooltip("Hauteur d'un motif (en unités) pour boucler verticalement (texture qui se raccorde en haut et en bas). 0 = pas de bouclage.")]
    public float loopHeight = 0f;

    [Tooltip("Position de caméra pour laquelle la couche a été placée. Sinon, on prend la position de la caméra au lancement.")]
    public bool useReferenceCamera = false;
    public Vector2 referenceCameraPosition;

    [Tooltip("Colle le haut de la couche au haut de l'écran (bande de feuillage/lianes) : jamais de trou au-dessus, quelle que soit la taille de la fenêtre.")]
    public bool anchorToViewTop = false;
    [Tooltip("De combien (en unités) le haut de la couche dépasse au-dessus du bord de l'écran.")]
    public float topOverlap = 0.45f;

    [Tooltip("Cale la couche sur la grille des pixels d'art : sans ça, une couche qui défile à une fraction de la vitesse " +
             "de la caméra tombe entre deux pixels et ses raccords (bords des tuiles) apparaissent en mouvement.")]
    public bool snapToPixels = true;
    [Tooltip("Pixels d'art par unité (celui des sprites et du PixelPerfectCamera).")]
    public float pixelsPerUnit = 16f;

    Camera viewCam;
    Transform cam;
    Vector3 startPos;
    Vector3 camStart;
    float boundsTopOffset;
    float boundsCenterOffset;
    bool initialised;

    void OnEnable()
    {
        initialised = false;
    }

    void Init()
    {
        viewCam = Camera.main;
        if (viewCam == null) return;
        cam = viewCam.transform;
        startPos = transform.position;
        camStart = useReferenceCamera
            ? new Vector3(referenceCameraPosition.x, referenceCameraPosition.y, cam.position.z)
            : cam.position;
        var r = GetComponent<Renderer>();
        boundsTopOffset = r != null ? r.bounds.max.y - transform.position.y : 0f;
        boundsCenterOffset = r != null ? r.bounds.center.y - transform.position.y : 0f;
        initialised = true;
    }

    void LateUpdate()
    {
        if (!Application.isPlaying) return; // en édition, on laisse la couche où elle est
        if (!initialised || cam == null) Init();
        if (cam == null) return;

        Vector3 delta = cam.position - camStart;
        float x = startPos.x + delta.x * factorX;
        float y = startPos.y + delta.y * factorY;

        if (anchorToViewTop)
        {
            float viewTop = viewCam.ViewportToWorldPoint(new Vector3(0f, 1f, 0f)).y;
            y = viewTop + topOverlap - boundsTopOffset;
        }
        else if (loopHeight > 0f)
        {
            // garde le centre de la couche près de la caméra, par sauts d'un motif entier (invisible)
            float offset = cam.position.y - (y + boundsCenterOffset);
            y += Mathf.Round(offset / loopHeight) * loopHeight;
        }

        if (loopWidth > 0f)
        {
            // distance entre la caméra et la couche, ramenée dans un motif
            float offset = cam.position.x - x;
            x += Mathf.Floor(offset / loopWidth + 0.5f) * loopWidth;
        }

        if (snapToPixels && pixelsPerUnit > 0f)
        {
            x = Mathf.Round(x * pixelsPerUnit) / pixelsPerUnit;
            y = Mathf.Round(y * pixelsPerUnit) / pixelsPerUnit;
        }

        transform.position = new Vector3(x, y, transform.position.z);
    }
}
