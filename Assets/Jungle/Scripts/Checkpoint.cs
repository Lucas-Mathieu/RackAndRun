using UnityEngine;

/// <summary>
/// Totem checkpoint : s'allume au passage du joueur et devient son point de réapparition.
/// isGoal = fin du niveau (affiche "Niveau terminé").
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class Checkpoint : MonoBehaviour
{
    public Sprite unlitSprite;
    public Sprite[] litFrames;
    public float fps = 8f;
    public bool isGoal;
    public bool startActive;

    public static bool LevelComplete;

    SpriteRenderer sr;
    bool active;
    float t;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { LevelComplete = false; }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr != null && unlitSprite != null) sr.sprite = unlitSprite;
    }

    void Start()
    {
        if (!startActive) return;
        var p = FindFirstObjectByType<PlayerController2D>();
        if (p != null) Activate(p);
    }

    void Update()
    {
        if (!active || sr == null || litFrames == null || litFrames.Length == 0) return;
        t += Time.deltaTime * fps;
        sr.sprite = litFrames[(int)t % litFrames.Length];
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        var p = other.GetComponent<PlayerController2D>();
        if (p == null) return;
        if (isGoal) LevelComplete = true;
        if (!active) Activate(p);
    }

    void Activate(PlayerController2D p)
    {
        active = true;
        p.spawnPoint = transform;
    }
}
