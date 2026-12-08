using UnityEngine;

/// <summary>Zone (trigger) qui renvoie le joueur au point de spawn : eau, vide, pièges…</summary>
[RequireComponent(typeof(Collider2D))]
public class KillZone : MonoBehaviour
{
    void Reset() { GetComponent<Collider2D>().isTrigger = true; }

    void OnTriggerEnter2D(Collider2D other)
    {
        var player = other.GetComponent<PlayerController2D>();
        if (player != null) player.Die();
    }
}
