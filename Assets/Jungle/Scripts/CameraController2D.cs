using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Caméra 2D de la map. Indépendante de tout contrôleur de joueur :
///  - avec une cible (target) : la suit en douceur, avec un peu d'avance dans le sens du mouvement ;
///  - sans cible : caméra libre au clavier (flèches ou ZQSD/WASD, Maj pour aller vite) pour visiter la map.
/// Le centre de la caméra reste toujours entre minX/maxX et minY/maxY (rectangle jaune dans la Scene view).
/// Pour brancher le joueur depuis un autre script : GetComponent&lt;CameraController2D&gt;().SetTarget(player.transform, true);
/// </summary>
[DefaultExecutionOrder(-50)] // avant les couches de parallaxe
[RequireComponent(typeof(Camera))]
public class CameraController2D : MonoBehaviour
{
    [Header("Suivi")]
    [Tooltip("Ce que la caméra suit. Vide = caméra libre au clavier.")]
    public Transform target;
    [Tooltip("Décalage par rapport à la cible (ex. y = 2 pour voir plus haut que les pieds).")]
    public Vector2 offset = new Vector2(0f, 2f);
    [Tooltip("Avance de la caméra dans le sens où va la cible.")]
    public float lookAhead = 1.5f;
    [Tooltip("Temps de lissage du suivi (0 = collé à la cible).")]
    public float smoothTime = 0.15f;

    [Header("Caméra libre (sans cible)")]
    public bool freeLookWhenNoTarget = true;
    public float freeLookSpeed = 10f;

    [Header("Limites du centre de la caméra")]
    public float minX = -4f;
    public float maxX = 160f;
    public float minY = -0.5f;
    public float maxY = 11.25f;

    Vector3 velocity;
    Vector3 lastTargetPos;
    Rigidbody2D targetBody;
    float facing = 1f;

    void Start()
    {
        BindTarget();
        if (target != null) Snap();
    }

    /// <summary>Change la cible. snap = true pour y aller instantanément (ex. après une réapparition).</summary>
    public void SetTarget(Transform newTarget, bool snap = false)
    {
        target = newTarget;
        BindTarget();
        if (snap && target != null) Snap();
    }

    /// <summary>Place la caméra directement sur sa position cible, sans lissage.</summary>
    public void Snap()
    {
        if (target == null) return;
        transform.position = Goal();
        velocity = Vector3.zero;
    }

    void BindTarget()
    {
        targetBody = target != null ? target.GetComponent<Rigidbody2D>() : null;
        if (target != null) lastTargetPos = target.position;
    }

    Vector3 Goal()
    {
        float ahead = facing * lookAhead;
        var g = new Vector3(target.position.x + offset.x + ahead, target.position.y + offset.y, transform.position.z);
        return Clamp(g);
    }

    Vector3 Clamp(Vector3 p)
    {
        p.x = Mathf.Clamp(p.x, minX, maxX);
        p.y = Mathf.Clamp(p.y, minY, maxY);
        return p;
    }

    void LateUpdate()
    {
        if (target != null)
        {
            // sens du mouvement : vitesse du Rigidbody2D si présent, sinon déplacement depuis la dernière frame
            float vx = targetBody != null ? targetBody.linearVelocity.x
                     : (target.position.x - lastTargetPos.x) / Mathf.Max(Time.deltaTime, 0.0001f);
            if (Mathf.Abs(vx) > 0.1f) facing = Mathf.Sign(vx);
            lastTargetPos = target.position;

            transform.position = smoothTime > 0f
                ? Vector3.SmoothDamp(transform.position, Goal(), ref velocity, smoothTime)
                : Goal();
        }
        else if (freeLookWhenNoTarget)
        {
            Vector2 move = ReadFreeLook(out bool fast);
            if (move != Vector2.zero)
                transform.position = Clamp(transform.position + (Vector3)(move * freeLookSpeed * (fast ? 2.5f : 1f) * Time.deltaTime));
        }
    }

    static Vector2 ReadFreeLook(out bool fast)
    {
        Vector2 m = Vector2.zero; fast = false;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return m;
        // touches physiques : wKey/aKey = Z/Q sur un clavier AZERTY
        if (k.leftArrowKey.isPressed || k.aKey.isPressed) m.x -= 1f;
        if (k.rightArrowKey.isPressed || k.dKey.isPressed) m.x += 1f;
        if (k.downArrowKey.isPressed || k.sKey.isPressed) m.y -= 1f;
        if (k.upArrowKey.isPressed || k.wKey.isPressed) m.y += 1f;
        fast = k.leftShiftKey.isPressed;
#else
        m = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        fast = Input.GetKey(KeyCode.LeftShift);
#endif
        return m.sqrMagnitude > 1f ? m.normalized : m;
    }

    void OnDrawGizmosSelected()
    {
        // zone que la caméra peut montrer (limites du centre + demi-écran)
        var cam = GetComponent<Camera>();
        float h = cam != null && cam.orthographic ? cam.orthographicSize : 0f;
        float w = cam != null ? h * cam.aspect : 0f;
        Gizmos.color = Color.yellow;
        var center = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, 0f);
        var size = new Vector3(maxX - minX + w * 2f, maxY - minY + h * 2f, 0f);
        Gizmos.DrawWireCube(center, size);
    }
}
