using UnityEngine;
using UnityEngine.Rendering.Universal;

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
    PixelPerfectCamera pixelPerfect;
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
        pixelPerfect = viewCam.GetComponent<PixelPerfectCamera>();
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

        // Tout part de la caméra telle qu'elle sera affichée. Le PixelPerfectCamera arrondit sa position au pixel au
        // rendu : si la couche suivait la position brute, elle sauterait d'un pixel pendant que la caméra affichée
        // reste immobile (demi-tours, lissage), et le décor tremblerait par rapport au niveau.
        Vector3 camPos = snapToPixels ? SnapToPixel(cam.position) : cam.position;

        Vector3 delta = camPos - camStart;
        float x = startPos.x + delta.x * factorX;
        float y = startPos.y + delta.y * factorY;

        if (anchorToViewTop)
        {
            // Calculé depuis la caméra et non via ViewportToWorldPoint : le PixelPerfectCamera remplace la matrice de
            // vue au rendu, elle date donc encore de l'image précédente à ce moment-là.
            float viewTop = camPos.y + viewCam.orthographicSize;
            y = viewTop + topOverlap - boundsTopOffset;
        }
        else if (loopHeight > 0f)
        {
            // garde le centre de la couche près de la caméra, par sauts d'un motif entier (invisible)
            float offset = camPos.y - (y + boundsCenterOffset);
            y += Mathf.Round(offset / loopHeight) * loopHeight;
        }

        if (loopWidth > 0f)
        {
            // distance entre la caméra et la couche, ramenée dans un motif
            float offset = camPos.x - x;
            x += Mathf.Floor(offset / loopWidth + 0.5f) * loopWidth;
        }

        if (snapToPixels)
        {
            // Décalage à l'écran arrondi au pixel, puis reporté sur la caméra affichée (déjà sur la grille) : la couche
            // ne bouge que quand la caméra affichée change de pixel.
            Vector3 onScreen = SnapToPixel(new Vector3(x - camPos.x, y - camPos.y, 0f));
            x = camPos.x + onScreen.x;
            y = camPos.y + onScreen.y;
        }

        transform.position = new Vector3(x, y, transform.position.z);
    }

    // Même arrondi que le PixelPerfectCamera de la caméra, sinon celui des pixels d'art de la couche.
    Vector3 SnapToPixel(Vector3 position)
    {
        if (pixelPerfect != null && pixelPerfect.isActiveAndEnabled)
        {
            return pixelPerfect.RoundToPixel(position);
        }

        if (pixelsPerUnit <= 0f)
        {
            return position;
        }

        return new Vector3(Mathf.Round(position.x * pixelsPerUnit) / pixelsPerUnit,
            Mathf.Round(position.y * pixelsPerUnit) / pixelsPerUnit, position.z);
    }
}
