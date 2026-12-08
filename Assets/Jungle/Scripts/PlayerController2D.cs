using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Contrôleur de plateforme 2D simple pour tester la map.
/// Clavier : Q/D ou flèches pour bouger, Espace / Z / flèche haut pour sauter (AZERTY et QWERTY).
/// Manette : stick gauche + bouton du bas (A / Croix).
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(SpriteRenderer), typeof(Collider2D))]
public class PlayerController2D : MonoBehaviour
{
    [Header("Déplacement")]
    public float moveSpeed = 7f;
    public float acceleration = 70f;
    public float deceleration = 80f;
    [Range(0f, 1f)] public float airControl = 0.75f;

    [Header("Saut")]
    public float jumpVelocity = 15f;
    public float fallGravityMultiplier = 1.7f;
    public float lowJumpGravityMultiplier = 2.4f;
    public float coyoteTime = 0.1f;
    public float jumpBufferTime = 0.12f;
    public float maxFallSpeed = 22f;

    [Header("Détection du sol")]
    public Vector2 groundCheckSize = new Vector2(0.45f, 0.08f);

    [Header("Animation")]
    public Sprite[] idleFrames;
    public Sprite[] runFrames;
    public Sprite[] jumpFrames;
    public Sprite[] fallFrames;
    public float runFps = 12f;
    public float idleFps = 2f;

    [Header("Respawn")]
    public Transform spawnPoint;
    public float killY = -20f;

    public bool IsGrounded => grounded;
    public float Facing => sr != null && sr.flipX ? -1f : 1f;

    Rigidbody2D rb;
    SpriteRenderer sr;
    Collider2D col;
    float baseGravity, coyoteTimer, bufferTimer, animTime, moveInput;
    bool grounded, bouncing, dead;
    Vector3 startPos;
    readonly Collider2D[] hits = new Collider2D[8];

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        baseGravity = rb.gravityScale;
        startPos = transform.position;
    }

    void Update()
    {
        if (dead) return;
        moveInput = ReadMove();

        bufferTimer = JumpPressed() ? jumpBufferTime : bufferTimer - Time.deltaTime;
        coyoteTimer = grounded ? coyoteTime : coyoteTimer - Time.deltaTime;

        if (bufferTimer > 0f && coyoteTimer > 0f)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpVelocity);
            bufferTimer = 0f;
            coyoteTimer = 0f;
            grounded = false;
        }

        // gravité plus forte en descente, et saut court si on relâche (sauf pendant un rebond de champignon)
        if (bouncing && rb.linearVelocity.y <= 0f) bouncing = false;
        if (rb.linearVelocity.y < 0f) rb.gravityScale = baseGravity * fallGravityMultiplier;
        else if (rb.linearVelocity.y > 0f && !JumpHeld() && !bouncing) rb.gravityScale = baseGravity * lowJumpGravityMultiplier;
        else rb.gravityScale = baseGravity;

        if (transform.position.y < killY) Die();

        Animate();
    }

    void FixedUpdate()
    {
        grounded = CheckGround();

        float target = moveInput * moveSpeed;
        float rate = (Mathf.Abs(target) > 0.01f ? acceleration : deceleration) * (grounded ? 1f : airControl);
        float vx = Mathf.MoveTowards(rb.linearVelocity.x, target, rate * Time.fixedDeltaTime);
        rb.linearVelocity = new Vector2(vx, Mathf.Max(rb.linearVelocity.y, -maxFallSpeed));
    }

    bool CheckGround()
    {
        if (rb.linearVelocity.y > 0.1f) return false;
        Bounds b = col.bounds;
        Vector2 p = new Vector2(b.center.x, b.min.y - groundCheckSize.y * 0.5f);
        var filter = new ContactFilter2D { useTriggers = false };
        int n = Physics2D.OverlapBox(p, groundCheckSize, 0f, filter, hits);
        for (int i = 0; i < n; i++)
            if (hits[i] != null && hits[i] != col && !hits[i].isTrigger) return true;
        return false;
    }

    void Animate()
    {
        if (Mathf.Abs(moveInput) > 0.01f) sr.flipX = moveInput < 0f;

        Sprite[] set; float fps;
        if (!grounded) { set = rb.linearVelocity.y > 0f ? jumpFrames : fallFrames; fps = 1f; }
        else if (Mathf.Abs(rb.linearVelocity.x) > 0.5f) { set = runFrames; fps = runFps; }
        else { set = idleFrames; fps = idleFps; }

        animTime += Time.deltaTime * fps;
        if (set != null && set.Length > 0) sr.sprite = set[(int)animTime % set.Length];
    }

    /// <summary>Propulse le joueur vers le haut (champignon).</summary>
    public void Bounce(float velocity)
    {
        if (dead) return;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, velocity);
        bouncing = true;
        grounded = false;
        coyoteTimer = 0f;
        bufferTimer = 0f;
    }

    /// <summary>Mort : petit flash rouge, puis réapparition au dernier checkpoint.</summary>
    public void Die()
    {
        if (!dead) StartCoroutine(DieRoutine());
    }

    System.Collections.IEnumerator DieRoutine()
    {
        dead = true;
        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;
        sr.color = new Color(1f, 0.35f, 0.35f);
        yield return new WaitForSeconds(0.35f);
        sr.color = Color.white;
        Respawn();
        rb.simulated = true;
        dead = false;
    }

    public void Respawn()
    {
        transform.position = (spawnPoint != null ? spawnPoint.position : startPos) + Vector3.up * 0.05f;
        rb.linearVelocity = Vector2.zero;
        bouncing = false;
        var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow2D>() : null;
        if (follow != null) follow.Snap();
    }

    // ---------- Entrées ----------
    float ReadMove()
    {
        float x = 0f;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null)
        {
            // touches physiques : aKey = Q en AZERTY
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) x -= 1f;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) x += 1f;
        }
        var g = Gamepad.current;
        if (g != null)
        {
            float s = g.leftStick.x.ReadValue();
            if (Mathf.Abs(s) > 0.2f) x = s;
            if (g.dpad.left.isPressed) x = -1f;
            if (g.dpad.right.isPressed) x = 1f;
        }
#else
        x = Input.GetAxisRaw("Horizontal");
#endif
        return Mathf.Clamp(x, -1f, 1f);
    }

    bool JumpPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current; var g = Gamepad.current;
        return (k != null && (k.spaceKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame))
            || (g != null && g.buttonSouth.wasPressedThisFrame);
#else
        return Input.GetButtonDown("Jump");
#endif
    }

    bool JumpHeld()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current; var g = Gamepad.current;
        return (k != null && (k.spaceKey.isPressed || k.wKey.isPressed || k.upArrowKey.isPressed))
            || (g != null && g.buttonSouth.isPressed);
#else
        return Input.GetButton("Jump");
#endif
    }
}
