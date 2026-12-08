using UnityEngine;

/// <summary>Caméra qui suit le joueur en douceur, avec un peu d'avance dans la direction regardée, bornée aux limites du niveau.</summary>
[DefaultExecutionOrder(-50)] // avant les couches de parallaxe
public class CameraFollow2D : MonoBehaviour
{
    public Transform target;
    public Vector2 offset = new Vector2(0f, 2f);
    public float lookAhead = 1.5f;
    public float smoothTime = 0.15f;

    [Header("Limites de la caméra (centre)")]
    public float minX = -14f;
    public float maxX = 82f;
    public float minY = 0f;
    public float maxY = 50f;

    Vector3 velocity;
    PlayerController2D player;

    void Start()
    {
        if (target != null) player = target.GetComponent<PlayerController2D>();
    }

    Vector3 Goal()
    {
        float ahead = player != null ? player.Facing * lookAhead : 0f;
        var g = new Vector3(target.position.x + offset.x + ahead, target.position.y + offset.y, transform.position.z);
        g.x = Mathf.Clamp(g.x, minX, maxX);
        g.y = Mathf.Clamp(g.y, minY, maxY);
        return g;
    }

    void LateUpdate()
    {
        if (target == null) return;
        transform.position = Vector3.SmoothDamp(transform.position, Goal(), ref velocity, smoothTime);
    }

    /// <summary>Place la caméra directement sur la cible (après une réapparition).</summary>
    public void Snap()
    {
        if (target == null) return;
        transform.position = Goal();
        velocity = Vector3.zero;
    }
}
