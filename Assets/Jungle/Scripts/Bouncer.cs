using UnityEngine;

/// <summary>Champignon rebondissant : propulse le joueur vers le haut quand il le touche.</summary>
[RequireComponent(typeof(Collider2D))]
public class Bouncer : MonoBehaviour
{
    public float bounceVelocity = 22f;
    public Sprite idleSprite;
    public Sprite squashedSprite;
    public float squashTime = 0.15f;

    SpriteRenderer sr;
    float timer;

    void Awake() { sr = GetComponent<SpriteRenderer>(); }

    void Update()
    {
        if (timer <= 0f) return;
        timer -= Time.deltaTime;
        if (timer <= 0f && sr != null && idleSprite != null) sr.sprite = idleSprite;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        var player = other.GetComponent<PlayerController2D>();
        if (player == null) return;
        player.Bounce(bounceVelocity);
        if (sr != null && squashedSprite != null) sr.sprite = squashedSprite;
        timer = squashTime;
    }
}
