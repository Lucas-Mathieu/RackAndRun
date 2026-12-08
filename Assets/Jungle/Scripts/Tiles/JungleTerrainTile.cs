using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Tuile "auto-raccord" : choisit toute seule son sprite selon ses voisins (bords, coins, herbe en haut, racines en dessous).
/// Peins-la avec la Tile Palette : les bords se mettent à jour automatiquement.
/// horizontalOnly = ne regarde que gauche/droite (planches).
/// </summary>
[CreateAssetMenu(menuName = "Jungle/Terrain Tile")]
public class JungleTerrainTile : TileBase
{
    public int[] keys;
    public Sprite[] sprites;          // sprites[indexDeCle * variants + variante]
    public int variants = 1;
    public Tile.ColliderType colliderType = Tile.ColliderType.Grid;
    public bool horizontalOnly;

    // bits : 1 N, 2 E, 4 S, 8 O, 16 NE, 32 SE, 64 SO, 128 NO
    public static int Reduce(int m)
    {
        bool n = (m & 1) != 0, e = (m & 2) != 0, s = (m & 4) != 0, w = (m & 8) != 0;
        if (!(n && e)) m &= ~16;
        if (!(s && e)) m &= ~32;
        if (!(s && w)) m &= ~64;
        if (!(n && w)) m &= ~128;
        return m;
    }

    bool Same(ITilemap tm, Vector3Int p) => tm.GetTile(p) == this;

    public int MaskAt(ITilemap tm, Vector3Int p)
    {
        int m = 0;
        if (!horizontalOnly)
        {
            if (Same(tm, p + Vector3Int.up)) m |= 1;
            if (Same(tm, p + Vector3Int.down)) m |= 4;
        }
        if (Same(tm, p + Vector3Int.right)) m |= 2;
        if (Same(tm, p + Vector3Int.left)) m |= 8;
        if (horizontalOnly) return m;
        if (Same(tm, p + new Vector3Int(1, 1, 0))) m |= 16;
        if (Same(tm, p + new Vector3Int(1, -1, 0))) m |= 32;
        if (Same(tm, p + new Vector3Int(-1, -1, 0))) m |= 64;
        if (Same(tm, p + new Vector3Int(-1, 1, 0))) m |= 128;
        return Reduce(m);
    }

    public override void RefreshTile(Vector3Int position, ITilemap tilemap)
    {
        for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                var p = position + new Vector3Int(x, y, 0);
                if (Same(tilemap, p)) tilemap.RefreshTile(p);
            }
    }

    public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
    {
        if (keys == null || sprites == null || sprites.Length == 0) return;
        int idx = System.Array.IndexOf(keys, MaskAt(tilemap, position));
        if (idx < 0) idx = 0;
        int v = variants > 1 ? Mathf.Min(variants - 1, (int)(Hash(position.x, position.y) * variants)) : 0;
        tileData.sprite = sprites[idx * variants + v];
        tileData.color = Color.white;
        tileData.transform = Matrix4x4.identity;
        tileData.flags = TileFlags.LockTransform;
        tileData.colliderType = colliderType;
    }

    static float Hash(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return (h & 0xFFFF) / 65536f;
        }
    }
}
