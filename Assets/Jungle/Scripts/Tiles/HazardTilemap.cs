using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// À mettre sur la tilemap des épines. Au lancement, crée des hitbox réduites (zone des pointes seulement)
/// en regroupant les épines voisines. Direction lue dans le nom de la tuile : Up / Down / Left / Right.
/// Peins les épines où tu veux avec la Tile Palette : les hitbox suivent toutes seules.
/// </summary>
[RequireComponent(typeof(Tilemap))]
public class HazardTilemap : MonoBehaviour
{
    [Tooltip("Épaisseur de la hitbox (en cases) depuis la base des épines.")]
    public float depth = 0.45f;
    [Tooltip("Marge retirée sur les côtés de chaque groupe d'épines.")]
    public float sideInset = 0.1f;

    void Awake()
    {
        var tm = GetComponent<Tilemap>();
        var dirs = new Dictionary<Vector3Int, char>();
        foreach (var p in tm.cellBounds.allPositionsWithin)
        {
            var t = tm.GetTile(p);
            if (t == null) continue;
            string n = t.name;
            dirs[p] = n.Contains("Down") ? 'd' : n.Contains("Left") ? 'l' : n.Contains("Right") ? 'r' : 'u';
        }

        var done = new HashSet<Vector3Int>();
        foreach (var kv in dirs)
        {
            if (done.Contains(kv.Key)) continue;
            char d = kv.Value;
            bool horizontal = d == 'u' || d == 'd';
            Vector3Int step = horizontal ? Vector3Int.right : Vector3Int.up;
            // remonter au début du groupe
            var start = kv.Key;
            while (dirs.TryGetValue(start - step, out var pd) && pd == d) start -= step;
            int len = 0;
            var p = start;
            while (dirs.TryGetValue(p, out var cd) && cd == d) { done.Add(p); len++; p += step; }

            Vector3 a = tm.CellToWorld(start); // coin bas-gauche de la première case
            float cs = tm.layoutGrid != null ? tm.layoutGrid.cellSize.x : 1f;
            Vector2 size, center;
            if (horizontal)
            {
                size = new Vector2(len * cs - sideInset * 2f, depth);
                center = new Vector2(a.x + len * cs * 0.5f, d == 'u' ? a.y + depth * 0.5f : a.y + cs - depth * 0.5f);
            }
            else
            {
                size = new Vector2(depth, len * cs - sideInset * 2f);
                center = new Vector2(d == 'r' ? a.x + depth * 0.5f : a.x + cs - depth * 0.5f, a.y + len * cs * 0.5f);
            }
            var go = new GameObject("ThornHitbox");
            go.transform.SetParent(transform, true);
            go.transform.position = center;
            var bc = go.AddComponent<BoxCollider2D>();
            bc.isTrigger = true;
            bc.size = size;
            go.AddComponent<KillZone>();
        }
    }
}
