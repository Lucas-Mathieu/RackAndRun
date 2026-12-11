using System;
using System.Collections.Generic;
using UnityEngine;

namespace RackAndRun.UI
{
    /// <summary>
    /// Sprites 9-slice et textures pixel art (FilterMode.Point) de la zone d'arme, mis en cache et détruits avec le HUD.
    /// </summary>
    internal sealed class WeaponZoneSprites : IDisposable
    {
        public const int FrameLeftArtPx = 7;
        public const int FrameEdgeArtPx = 5;
        public const int IncidentStripeArtPx = 8;

        readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();

        public Sprite Frame { get; private set; }
        public Sprite PlatePanel { get; private set; }
        public Sprite RecessedBox { get; private set; }
        public Sprite AmmoTrack { get; private set; }
        public Sprite AmmoTick { get; private set; }
        public Sprite IndicatorLed { get; private set; }
        public Sprite IncidentBanner { get; private set; }
        public Sprite ClearedBanner { get; private set; }

        public WeaponZoneSprites(WeaponZoneTheme theme)
        {
            BuildFrame(theme);
            BuildPlatePanel(theme);
            BuildRecessedBox(theme);
            BuildAmmoBar(theme);
            BuildIndicatorLed(theme);
            BuildIncidentBanner(theme);
            BuildClearedBanner(theme);
        }

        public void Dispose()
        {
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i]) UnityEngine.Object.Destroy(_owned[i]);
            }
            _owned.Clear();
            Frame = null;
            PlatePanel = null;
            RecessedBox = null;
            AmmoTrack = null;
            AmmoTick = null;
            IndicatorLed = null;
            IncidentBanner = null;
            ClearedBanner = null;
        }

        /// <summary>
        /// Génère la texture pixel art du tapis d'entretien militaire (fond 3D derrière l'arme).
        /// L'appelant est propriétaire de la texture retournée et doit la détruire.
        /// </summary>
        public static Texture2D BuildWorkbenchMatTexture(WeaponZoneTheme theme, int width = 160, int height = 224)
        {
            var pixels = new Color32[width * height];
            Color center = theme.MatCenter;
            Color mid = theme.MatMid;
            Color edge = theme.MatEdge;
            Color gridMinor = theme.MatGridMinor;
            Color gridMajor = theme.MatGridMajor;
            Color mark = theme.MatMarkings;

            int cell = Mathf.Max(6, theme.MatGridCellPx);
            int majorCell = cell * 4;
            int cx = width / 2;
            int cy = height / 2;

            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float nx = (x - cx) / (width * 0.5f);
                float ny = (y - cy) / (height * 0.5f);
                float dist = Mathf.Sqrt(nx * nx * 0.95f + ny * ny * 0.72f);

                // Tramage ordonné 2x2 pour passer d'un ton olive à l'autre en pixel art sans dégradé lisse.
                float bayer = (((x & 1) + ((y & 1) << 1)) - 1.5f) * 0.045f;
                float t = Mathf.Clamp01(dist + bayer);
                Color col = t < 0.52f
                    ? Color.Lerp(center, mid, t / 0.52f)
                    : Color.Lerp(mid, edge, (t - 0.52f) / 0.48f);

                // Grain léger de caoutchouc / toile sur 1 pixel sur 4.
                int hash = ((x * 73856093) ^ (y * 19349663)) & 15;
                if (hash == 0) col *= 0.95f;
                else if (hash == 1) col *= 1.035f;

                int gx = Mathf.Abs(x - cx);
                int gy = Mathf.Abs(y - cy);
                bool onMajorX = gx % majorCell == 0;
                bool onMajorY = gy % majorCell == 0;
                bool onMinorX = gx % cell == 0;
                bool onMinorY = gy % cell == 0;

                if (onMajorX || onMajorY)
                {
                    col = BlendAlpha(col, gridMajor);
                }
                else if (onMinorX || onMinorY)
                {
                    col = BlendAlpha(col, gridMinor);
                }

                // Petites croix de repère aux intersections principales du tapis.
                bool nearMajorCross = (onMajorX && (gy % majorCell <= 2 || gy % majorCell >= majorCell - 2))
                                   || (onMajorY && (gx % majorCell <= 2 || gx % majorCell >= majorCell - 2));
                if (nearMajorCross && (gx > 0 || gy > 0))
                {
                    col = BlendAlpha(col, mark);
                }

                // Graduations de règle discrètes le long des bords gauche et droit.
                if ((x >= 4 && x <= 7) || (x >= width - 8 && x <= width - 5))
                {
                    bool longTick = gy % majorCell == 0;
                    bool shortTick = gy % cell == 0 && (x <= 5 || x >= width - 6);
                    if (longTick || shortTick) col = BlendAlpha(col, mark);
                }

                pixels[y * width + x] = (Color32)col;
            }

            return CreatePointTexture("WeaponZone_WorkbenchMat", width, height, pixels, TextureWrapMode.Clamp);
        }

        void BuildFrame(WeaponZoneTheme theme)
        {
            const int w = FrameLeftArtPx + 4 + FrameEdgeArtPx;
            const int h = FrameEdgeArtPx + 4 + FrameEdgeArtPx;
            var pixels = new Color32[w * h];

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 outline = theme.FrameOutline;
            Color32 dark = theme.FrameMetalDark;
            Color32 mid = theme.FrameMetalMid;
            Color32 light = theme.FrameMetalLight;
            Color32 seam = theme.FrameSeam;
            Color32 rivet = theme.FrameRivet;

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool insideOpening = x >= FrameLeftArtPx && x <= w - FrameEdgeArtPx - 1
                                     && y >= FrameEdgeArtPx && y <= h - FrameEdgeArtPx - 1;
                if (insideOpening)
                {
                    pixels[y * w + x] = clear;
                    continue;
                }

                bool outerRim = x == 0 || x == w - 1 || y == 0 || y == h - 1;
                bool innerRim = (x == FrameLeftArtPx - 1 && y >= FrameEdgeArtPx - 1 && y <= h - FrameEdgeArtPx)
                             || (x == w - FrameEdgeArtPx && y >= FrameEdgeArtPx - 1 && y <= h - FrameEdgeArtPx)
                             || (y == FrameEdgeArtPx - 1 && x >= FrameLeftArtPx - 1 && x <= w - FrameEdgeArtPx)
                             || (y == h - FrameEdgeArtPx && x >= FrameLeftArtPx - 1 && x <= w - FrameEdgeArtPx);

                if (outerRim || innerRim)
                {
                    pixels[y * w + x] = outline;
                    continue;
                }

                Color32 col = mid;
                if (y == 1) col = light;
                else if (y == 3 && x >= FrameLeftArtPx - 1) col = dark;
                else if (y == h - 2) col = dark;
                else if (y == h - 4 && x >= FrameLeftArtPx - 1) col = light;
                else if (x == w - 2) col = dark;
                else if (x == w - 4 && y >= FrameEdgeArtPx - 1 && y <= h - FrameEdgeArtPx) col = light;

                // Montant gauche plus épais avec rainure verticale pour séparer nettement jeu et zone arme.
                if (x < FrameLeftArtPx - 1 && y >= 1 && y <= h - 2)
                {
                    if (x == 1) col = light;
                    else if (x == 5 && y >= FrameEdgeArtPx - 1 && y <= h - FrameEdgeArtPx) col = dark;
                    else if (x == 4 && y >= FrameEdgeArtPx - 1 && y <= h - FrameEdgeArtPx) col = light;
                    else if (x == 3 && y >= FrameEdgeArtPx - 1 && y <= h - FrameEdgeArtPx) col = seam;
                    else if (y == 1) col = light;
                    else if (y == h - 2) col = dark;
                    else col = mid;
                }

                pixels[y * w + x] = col;
            }

            SetRivet(pixels, w, 2, 2, rivet, outline);
            SetRivet(pixels, w, w - 3, 2, rivet, outline);
            SetRivet(pixels, w, 2, h - 3, rivet, outline);
            SetRivet(pixels, w, w - 3, h - 3, rivet, outline);

            Texture2D tex = CreateOwnedTexture("WeaponZone_Frame", w, h, pixels, TextureWrapMode.Clamp);
            Frame = CreateOwnedSprite(tex, new Vector4(FrameLeftArtPx, FrameEdgeArtPx, FrameEdgeArtPx, FrameEdgeArtPx));
        }

        void BuildPlatePanel(WeaponZoneTheme theme)
        {
            const int size = 16;
            var pixels = new Color32[size * size];

            Color32 outline = theme.FrameOutline;
            Color32 bg = theme.PanelBg;
            Color32 highlight = theme.PanelHighlight;
            Color32 side = theme.PanelSideBevel;
            Color32 shadow = theme.PanelShadow;
            Color32 rivet = theme.PanelRivet;

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Color32 col;
                if (x == 0 || x == size - 1 || y == 0 || y == size - 1) col = outline;
                else if (y == 1) col = highlight;
                else if (y == size - 2) col = shadow;
                else if (x == 1 || x == size - 2) col = side;
                else col = bg;

                pixels[y * size + x] = col;
            }

            SetRivet(pixels, size, 2, 2, rivet, outline);
            SetRivet(pixels, size, size - 4, 2, rivet, outline);
            SetRivet(pixels, size, 2, size - 4, rivet, outline);
            SetRivet(pixels, size, size - 4, size - 4, rivet, outline);

            Texture2D tex = CreateOwnedTexture("WeaponZone_Plate", size, size, pixels, TextureWrapMode.Clamp);
            PlatePanel = CreateOwnedSprite(tex, new Vector4(5f, 5f, 5f, 5f));
        }

        void BuildRecessedBox(WeaponZoneTheme theme)
        {
            const int size = 12;
            var pixels = new Color32[size * size];

            Color32 outline = theme.FrameOutline;
            Color32 bg = theme.RecessBg;
            Color32 topShadow = theme.RecessTopShadow;
            Color32 bottomLight = theme.RecessBottomLight;

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Color32 col;
                if (x == 0 || x == size - 1 || y == 0 || y == size - 1) col = outline;
                else if (y == 1 || x == 1) col = topShadow;
                else if (y == size - 2 || x == size - 2) col = bottomLight;
                else col = bg;

                pixels[y * size + x] = col;
            }

            Texture2D tex = CreateOwnedTexture("WeaponZone_Recess", size, size, pixels, TextureWrapMode.Clamp);
            RecessedBox = CreateOwnedSprite(tex, new Vector4(3f, 3f, 3f, 3f));
        }

        void BuildAmmoBar(WeaponZoneTheme theme)
        {
            const int trackSize = 10;
            var trackPixels = new Color32[trackSize * trackSize];
            Color32 outline = theme.FrameOutline;
            Color32 track = theme.AmmoBarTrack;
            Color32 bevel = theme.RecessBottomLight;

            for (int y = 0; y < trackSize; y++)
            for (int x = 0; x < trackSize; x++)
            {
                if (x == 0 || x == trackSize - 1 || y == 0 || y == trackSize - 1) trackPixels[y * trackSize + x] = outline;
                else if (y == trackSize - 2) trackPixels[y * trackSize + x] = bevel;
                else trackPixels[y * trackSize + x] = track;
            }

            Texture2D trackTex = CreateOwnedTexture("WeaponZone_AmmoTrack", trackSize, trackSize, trackPixels, TextureWrapMode.Clamp);
            AmmoTrack = CreateOwnedSprite(trackTex, new Vector4(2f, 2f, 2f, 2f));

            // Segment de cartouche blanc/gris teinté par Image.color, répété en Tiled pour une jauge crantée.
            const int tw = 4;
            const int th = 6;
            var tickPixels = new Color32[tw * th];
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 tip = new Color32(255, 255, 255, 255);
            Color32 body = new Color32(226, 226, 226, 255);
            Color32 baseShade = new Color32(168, 168, 168, 255);

            for (int y = 0; y < th; y++)
            for (int x = 0; x < tw; x++)
            {
                if (x == tw - 1) tickPixels[y * tw + x] = clear;
                else if (y == 0) tickPixels[y * tw + x] = tip;
                else if (y == th - 1) tickPixels[y * tw + x] = baseShade;
                else tickPixels[y * tw + x] = body;
            }

            Texture2D tickTex = CreateOwnedTexture("WeaponZone_AmmoTick", tw, th, tickPixels, TextureWrapMode.Repeat);
            AmmoTick = CreateOwnedSprite(tickTex, Vector4.zero);
        }

        void BuildIndicatorLed(WeaponZoneTheme theme)
        {
            const int size = 6;
            var pixels = new Color32[size * size];
            Color32 outline = theme.FrameOutline;
            Color32 bright = new Color32(255, 255, 255, 255);
            Color32 body = new Color32(220, 220, 220, 255);
            Color32 shade = new Color32(150, 150, 150, 255);

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                if (x == 0 || x == size - 1 || y == 0 || y == size - 1) pixels[y * size + x] = outline;
                else if (x == 1 && y == 1) pixels[y * size + x] = bright;
                else if (x == size - 2 || y == size - 2) pixels[y * size + x] = shade;
                else pixels[y * size + x] = body;
            }

            Texture2D tex = CreateOwnedTexture("WeaponZone_Led", size, size, pixels, TextureWrapMode.Clamp);
            IndicatorLed = CreateOwnedSprite(tex, Vector4.zero);
        }

        void BuildIncidentBanner(WeaponZoneTheme theme)
        {
            const int w = 24;
            const int h = 16;
            var pixels = new Color32[w * h];
            Color32 outline = theme.FrameOutline;
            Color32 border = theme.IncidentBorder;
            Color32 bg = theme.IncidentBg;

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color32 col;
                if (x == 0 || x == w - 1 || y == 0 || y == h - 1)
                {
                    col = outline;
                }
                else if (x == 1 || x == w - 2 || y == 1 || y == h - 2)
                {
                    col = border;
                }
                else if (x == IncidentStripeArtPx || x == w - 1 - IncidentStripeArtPx)
                {
                    col = outline;
                }
                else if (x < IncidentStripeArtPx || x > w - 1 - IncidentStripeArtPx)
                {
                    // Hachures obliques d'alerte sur les deux bords du bandeau.
                    bool stripe = ((x + y) & 3) < 2;
                    col = stripe ? border : outline;
                }
                else
                {
                    col = bg;
                }

                pixels[y * w + x] = col;
            }

            Texture2D tex = CreateOwnedTexture("WeaponZone_IncidentBanner", w, h, pixels, TextureWrapMode.Clamp);
            IncidentBanner = CreateOwnedSprite(tex, new Vector4(IncidentStripeArtPx + 1, 3f, IncidentStripeArtPx + 1, 3f));
        }

        void BuildClearedBanner(WeaponZoneTheme theme)
        {
            const int size = 16;
            var pixels = new Color32[size * size];
            Color32 outline = theme.FrameOutline;
            Color32 border = theme.ClearedBorder;
            Color32 bg = theme.ClearedBg;
            Color32 rivet = theme.ClearedText;

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Color32 col;
                if (x == 0 || x == size - 1 || y == 0 || y == size - 1) col = outline;
                else if (x == 1 || x == size - 2 || y == 1 || y == size - 2) col = border;
                else col = bg;

                pixels[y * size + x] = col;
            }

            pixels[3 * size + 3] = rivet;
            pixels[3 * size + (size - 4)] = rivet;
            pixels[(size - 4) * size + 3] = rivet;
            pixels[(size - 4) * size + (size - 4)] = rivet;

            Texture2D tex = CreateOwnedTexture("WeaponZone_ClearedBanner", size, size, pixels, TextureWrapMode.Clamp);
            ClearedBanner = CreateOwnedSprite(tex, new Vector4(5f, 5f, 5f, 5f));
        }

        Texture2D CreateOwnedTexture(string name, int w, int h, Color32[] topDown, TextureWrapMode wrapMode)
        {
            Texture2D tex = CreatePointTexture(name, w, h, topDown, wrapMode);
            _owned.Add(tex);
            return tex;
        }

        Sprite CreateOwnedSprite(Texture2D tex, Vector4 border)
        {
            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            _owned.Add(sprite);
            return sprite;
        }

        static void SetRivet(Color32[] pixels, int w, int x, int y, Color32 rivet, Color32 shadow)
        {
            pixels[y * w + x] = rivet;
            pixels[(y + 1) * w + (x + 1)] = shadow;
        }

        static Color BlendAlpha(Color dst, Color src)
        {
            float a = src.a;
            return new Color(
                dst.r * (1f - a) + src.r * a,
                dst.g * (1f - a) + src.g * a,
                dst.b * (1f - a) + src.b * a,
                1f);
        }

        // Pixels reçus du haut vers le bas, retournés pour le repère bas-haut de Texture2D.
        static Texture2D CreatePointTexture(string name, int w, int h, Color32[] topDown, TextureWrapMode wrapMode)
        {
            var flipped = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                Array.Copy(topDown, y * w, flipped, (h - 1 - y) * w, w);
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = wrapMode
            };
            tex.SetPixels32(flipped);
            tex.Apply(false, true);
            return tex;
        }
    }
}
