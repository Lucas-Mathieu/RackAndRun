using System.Collections;
using UnityEngine;

/// <summary>Rondin qui tremble puis tombe quand le joueur se tient dessus, et réapparaît ensuite.</summary>
[RequireComponent(typeof(Collider2D), typeof(SpriteRenderer))]
public class CrumblePlatform : MonoBehaviour
{
    public float shakeTime = 0.5f;
    public float respawnTime = 2.5f;
    public Sprite normalSprite;
    public Sprite crackedSprite;

    SpriteRenderer sr;
    Collider2D col;
    Vector3 basePos;
    bool crumbling;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        basePos = transform.position;
    }

    void OnCollisionEnter2D(Collision2D c) { TryStart(c); }
    void OnCollisionStay2D(Collision2D c) { TryStart(c); }

    void TryStart(Collision2D c)
    {
        if (crumbling || c.collider.GetComponent<PlayerController2D>() == null) return;
        // seulement si le joueur est posé dessus
        if (c.collider.bounds.min.y >= col.bounds.max.y - 0.1f) StartCoroutine(Crumble());
    }

    IEnumerator Crumble()
    {
        crumbling = true;
        if (crackedSprite != null) sr.sprite = crackedSprite;
        float t = 0f;
        while (t < shakeTime)
        {
            t += Time.deltaTime;
            transform.position = basePos + new Vector3(Random.Range(-0.05f, 0.05f), Random.Range(-0.03f, 0.03f), 0f);
            yield return null;
        }
        col.enabled = false;
        t = 0f;
        while (t < 0.35f)
        {
            t += Time.deltaTime;
            transform.position = basePos + Vector3.down * (t * t * 12f);
            sr.color = new Color(1f, 1f, 1f, 1f - t / 0.35f);
            yield return null;
        }
        sr.enabled = false;
        transform.position = basePos;
        yield return new WaitForSeconds(respawnTime);
        sr.enabled = true;
        sr.color = Color.white;
        if (normalSprite != null) sr.sprite = normalSprite;
        col.enabled = true;
        crumbling = false;
    }
}
