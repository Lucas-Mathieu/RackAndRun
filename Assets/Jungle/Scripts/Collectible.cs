using System.Collections;
using UnityEngine;

/// <summary>Cristal à ramasser : flotte doucement, disparaît avec un petit "pop".</summary>
[RequireComponent(typeof(Collider2D))]
public class Collectible : MonoBehaviour
{
    public static int Collected;
    public static int Total;

    public float bobAmplitude = 0.12f;
    public float bobSpeed = 2.5f;

    Vector3 basePos;
    bool taken;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Collected = 0; Total = 0; }

    void Awake() { basePos = transform.position; Total++; }

    void Update()
    {
        if (!taken) transform.position = basePos + Vector3.up * Mathf.Sin(Time.time * bobSpeed + basePos.x) * bobAmplitude;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (taken || other.GetComponent<PlayerController2D>() == null) return;
        taken = true;
        Collected++;
        StartCoroutine(Pop());
    }

    IEnumerator Pop()
    {
        var sr = GetComponent<SpriteRenderer>();
        Vector3 s = transform.localScale;
        float t = 0f;
        while (t < 0.25f)
        {
            t += Time.deltaTime;
            float k = t / 0.25f;
            transform.localScale = s * (1f + k);
            if (sr != null) sr.color = new Color(1f, 1f, 1f, 1f - k);
            yield return null;
        }
        gameObject.SetActive(false);
    }
}
