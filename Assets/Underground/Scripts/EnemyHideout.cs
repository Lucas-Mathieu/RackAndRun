using System.Collections;
using System.Collections.Generic;
using RackAndRun.Audio;
using RackAndRun.Combat;
using RackAndRun.Enemies;
using RackAndRun.Level;
using UnityEngine;

/// <summary>
/// Cachette d'ennemis dans le sol ou la paroi, qui surgissent quand le joueur approche.
///  - Trou camouflé (PopAndDuck) : la trappe tremble, l'ennemi sort, tire sans bouger de son trou, puis replonge.
///    Un TunnelAmbusher y gère lui-même sa sortie : la trappe suit ses signaux.
///  - Tunnel (Ambush) : les ennemis sortent l'un après l'autre de l'obscurité, puis se battent normalement.
/// Sans ennemi dans la liste, la trappe s'anime quand même et le tunnel ne fait rien.
/// </summary>
public class EnemyHideout : MonoBehaviour
{
    public enum HideMode { PopAndDuck, Ambush }

    [Tooltip("PopAndDuck : sort, tire et replonge (trou camouflé). Ambush : sortent puis restent dehors (tunnel).")]
    public HideMode mode = HideMode.PopAndDuck;
    [Tooltip("Ennemis cachés (prefabs de Assets/Art/Characters/Enemies). Un trou camouflé n'utilise que le premier.")]
    public GameObject[] enemies;
    [Tooltip("Où les ennemis apparaissent (les pieds). Vide = position de la cachette.")]
    public Transform spawnPoint;

    [Header("Déclenchement")]
    [Tooltip("Distance horizontale à laquelle le joueur réveille la cachette (cases).")]
    public float triggerDistance = 9f;
    [Tooltip("Écart de hauteur toléré entre le joueur et la cachette (cases).")]
    public float triggerHeight = 5f;
    [Tooltip("Temps pendant lequel la trappe tremble avant que l'ennemi sorte (s).")]
    public float warningTime = 0.5f;

    [Header("Trou camouflé")]
    [Tooltip("Temps passé dehors avant de replonger (s).")]
    public float exposedTime = 2.6f;
    [Tooltip("Temps passé caché avant de ressortir (s).")]
    public float hiddenTime = 1.6f;
    public SpriteRenderer lid;
    public Sprite closedSprite, openSprite;

    [Header("Tunnel")]
    [Tooltip("Délai entre deux ennemis qui sortent du tunnel (s).")]
    public float ambushInterval = 1.2f;

    [Header("Sons")]
    public string rattleSound = "trapdoor_rattle";
    public string openSound = "trapdoor_open";
    public string closeSound = "trapdoor_close";
    [Tooltip("Un ennemi sort du tunnel.")]
    public string tunnelSound = "tunnel_emerge";

    const int CharacterOrder = 7;     // même ordre que les personnages des démos
    const int HiddenOrder = 3;        // derrière le terrain (5) : le sol cache le bas du corps
    const int TunnelOrder = -4;       // juste devant l'ouverture du tunnel (-5), derrière le décor
    const float RiseDepth = 2f, RiseTime = 0.35f;

    Transform _player;
    readonly List<GameObject> _hidden = new List<GameObject>();
    Vector3 _lidBase;
    bool _lidOpen, _lidReady;

    Vector3 SpawnPos => spawnPoint != null ? spawnPoint.position : transform.position;

    void Start()
    {
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) _player = p.transform;
        if (lid != null) _lidBase = lid.transform.localPosition;
        SetLid(false);
        _lidReady = true;   // l'état de départ est posé sans bruit

        int layer = LayerMask.NameToLayer("Enemy");
        bool anyCleared = false;
        for (int i = 0; i < enemies.Length; i++)
        {
            var prefab = enemies[i];
            if (prefab == null) continue;
            // déjà tué avant le dernier checkpoint : il ne revient pas après une mort du joueur
            string id = LevelSession.MakeId("cachette " + name + " " + i, transform.position);
            if (LevelSession.IsCleared(id)) { anyCleared = true; if (mode == HideMode.PopAndDuck) break; continue; }
            var e = Instantiate(prefab, SpawnPos, Quaternion.identity);
            e.name = prefab.name + " (cachette)";
            if (e.TryGetComponent(out EnemyBase spawned)) spawned.SpawnId = id;
            if (layer >= 0) foreach (var t in e.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            SetOrder(e, CharacterOrder);
            e.SetActive(false);
            _hidden.Add(e);
            if (mode == HideMode.PopAndDuck) break;
        }

        if (_player == null) return;   // pas de joueur (scène de la map seule) : rien ne bouge
        if (anyCleared && _hidden.Count == 0) { SetLid(true); return; }   // occupant déjà tué : trou ouvert, vide
        if (mode == HideMode.PopAndDuck && _hidden.Count > 0 && _hidden[0].TryGetComponent(out TunnelAmbusher ambusher))
            HostAmbusher(_hidden[0], ambusher);
        else if (mode == HideMode.PopAndDuck) StartCoroutine(PopLoop(_hidden.Count > 0 ? _hidden[0] : null));
        else if (_hidden.Count > 0) StartCoroutine(AmbushRoutine());
    }

    bool PlayerNear()
    {
        if (_player == null) return false;
        Vector2 d = _player.position - SpawnPos;
        return Mathf.Abs(d.x) <= triggerDistance && Mathf.Abs(d.y) <= triggerHeight;
    }

    static bool Gone(GameObject e)
    {
        if (e == null) return true;
        var ai = e.GetComponent<EnemyBase>();
        return ai != null && ai.IsDead;
    }

    // Trou camouflé

    // tremble, s'ouvre (l'ennemi sort s'il y en a un), se referme, attend
    IEnumerator PopLoop(GameObject e)
    {
        bool withEnemy = e != null;
        while (!withEnemy || !Gone(e))
        {
            yield return new WaitUntil(PlayerNear);
            yield return Rattle(warningTime);
            SetLid(true);
            if (withEnemy) yield return Rise(e, true);
            for (float t = exposedTime; t > 0f && (!withEnemy || !Gone(e)); t -= Time.deltaTime) yield return null;
            if (withEnemy && Gone(e)) break;
            if (withEnemy) yield return Rise(e, false);
            SetLid(false);
            yield return new WaitForSeconds(hiddenTime);
        }
        SetLid(true);   // l'ennemi est mort : le trou reste ouvert, vide
    }

    // l'embusqué sort et replonge tout seul : la trappe suit ses signaux et lui passe ses réglages de déclenchement
    void HostAmbusher(GameObject e, TunnelAmbusher ambusher)
    {
        e.transform.position = SpawnPos;
        ambusher.BindToHideout(triggerDistance, triggerHeight, warningTime, hiddenTime);
        ambusher.WarningStarted += () => StartCoroutine(Rattle(ambusher.WarningTime));
        ambusher.EmergeStarted += () => SetLid(true);
        ambusher.Hid += () => SetLid(false);
        // mort : le trou reste ouvert, vide
        if (e.TryGetComponent(out Health health)) health.Died += () => SetLid(true);
        e.SetActive(true);
    }

    IEnumerator Rattle(float duration)
    {
        if (lid == null) { yield return new WaitForSeconds(duration); yield break; }
        GameSfx.Play(rattleSound, transform.position);
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            lid.transform.localPosition = _lidBase + new Vector3(Mathf.Round(Mathf.Sin(t * 60f)) / 16f, 0f, 0f);
            yield return null;
        }
        lid.transform.localPosition = _lidBase;
    }

    // IA et physique coupées pendant le mouvement
    IEnumerator Rise(GameObject e, bool up)
    {
        var rb = e.GetComponent<Rigidbody2D>();
        var ai = e.GetComponent<EnemyBase>();
        Vector3 top = SpawnPos, bottom = SpawnPos + Vector3.down * RiseDepth;
        Vector3 from = up ? bottom : e.transform.position, to = up ? top : bottom;

        if (up) { e.transform.position = bottom; e.SetActive(true); }
        if (ai != null) ai.enabled = false;
        if (rb != null) { rb.linearVelocity = Vector2.zero; rb.simulated = false; }
        SetOrder(e, HiddenOrder);

        for (float t = 0f; t < RiseTime; t += Time.deltaTime)
        {
            if (e == null) yield break;
            e.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / RiseTime));
            yield return null;
        }
        if (e == null) yield break;
        e.transform.position = to;

        if (rb != null)
        {
            rb.simulated = true;
            // dehors, il reste planté dans son trou : il tire mais ne court pas
            rb.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;
        }
        if (ai != null) ai.enabled = true;
        if (up) SetOrder(e, CharacterOrder);
        else e.SetActive(false);
    }

    // Tunnel

    IEnumerator AmbushRoutine()
    {
        yield return new WaitUntil(PlayerNear);
        yield return new WaitForSeconds(warningTime);
        foreach (var e in _hidden)
        {
            if (e == null) continue;
            yield return Emerge(e);
            yield return new WaitForSeconds(ambushInterval);
        }
    }

    // il grandit (il vient du fond du tunnel) puis rejoint le combat
    IEnumerator Emerge(GameObject e)
    {
        var rb = e.GetComponent<Rigidbody2D>();
        var ai = e.GetComponent<EnemyBase>();
        Vector3 scale = e.transform.localScale;
        e.transform.position = SpawnPos;
        e.transform.localScale = scale * 0.6f;
        e.SetActive(true);
        GameSfx.Play(tunnelSound, SpawnPos);
        if (ai != null) ai.enabled = false;
        if (rb != null) rb.simulated = false;
        SetOrder(e, TunnelOrder);

        for (float t = 0f; t < 0.45f; t += Time.deltaTime)
        {
            if (e == null) yield break;
            e.transform.localScale = Vector3.Lerp(scale * 0.6f, scale, t / 0.45f);
            yield return null;
        }
        if (e == null) yield break;
        e.transform.localScale = scale;
        SetOrder(e, CharacterOrder);
        if (rb != null) rb.simulated = true;
        if (ai != null) ai.enabled = true;
    }

    void SetLid(bool open)
    {
        if (lid == null) return;
        if (_lidReady && open != _lidOpen) GameSfx.Play(open ? openSound : closeSound, transform.position);
        _lidOpen = open;
        var s = open ? openSprite : closedSprite;
        if (s != null) lid.sprite = s;
    }

    static void SetOrder(GameObject e, int order)
    {
        foreach (var r in e.GetComponentsInChildren<Renderer>(true)) r.sortingOrder = order;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.8f);
        Gizmos.DrawWireCube(SpawnPos + Vector3.up * 1f, new Vector3(triggerDistance * 2f, triggerHeight * 2f, 0f));
        Gizmos.DrawWireSphere(SpawnPos, 0.3f);
    }
}
