using UnityEngine;

namespace RackAndRun.Visuals
{
    /// <summary>
    /// Éclaboussure d'eau : une gerbe de gouttelettes qui jaillissent de la surface en éventail et retombent.
    /// Se détruit seule.
    /// </summary>
    /// <remarks>
    /// Pas d'asset dédié : les gouttelettes sont les étincelles pixel art de <see cref="BulletFx"/>
    /// (<see cref="PixelSprites"/>, générées en mémoire), aux couleurs de l'eau.
    /// <see cref="Evaluate"/> est partagé avec la preview des morts (éditeur) pour un rendu identique.
    /// </remarks>
    public class DeathSplash : MonoBehaviour
    {
        // Gravité des gouttelettes (unités/s²), multipliée par la taille de l'éclaboussure.
        private const float Gravity = 22f;

        private SpriteRenderer[] _droplets;
        private Sprite[] _frames;
        private float _size;
        private float _duration;
        private float _age;

        /// <summary>Crée une éclaboussure de <paramref name="count"/> gouttelettes sur la surface en <paramref name="surface"/>.</summary>
        public static void Spawn(Sprite[] frames, Vector3 surface, float size, float duration, int count, int sortingOrder)
        {
            if (frames == null || frames.Length == 0 || duration <= 0f || count <= 0)
            {
                return;
            }

            var go = new GameObject("DeathSplash");
            go.transform.position = surface;
            var splash = go.AddComponent<DeathSplash>();
            splash._frames = frames;
            splash._size = size;
            splash._duration = duration;
            splash._droplets = new SpriteRenderer[count];
            for (int i = 0; i < count; i++)
            {
                var droplet = new GameObject("Droplet").AddComponent<SpriteRenderer>();
                droplet.transform.SetParent(go.transform, false);
                droplet.sortingOrder = sortingOrder;
                splash._droplets[i] = droplet;
            }

            splash.Apply();
        }

        /// <summary>
        /// Position (par rapport au point d'impact sur la surface) et image de la gouttelette <paramref name="index"/>
        /// sur <paramref name="count"/>, <paramref name="time"/> secondes après l'impact. Faux si elle n'est plus visible
        /// (retombée dans l'eau ou fin de l'éclaboussure).
        /// </summary>
        public static bool Evaluate(int index, int count, float time, float size, float duration, int frameCount,
            out Vector2 offset, out int frame)
        {
            offset = Vector2.zero;
            frame = 0;
            if (time < 0f || time >= duration || count <= 0 || frameCount <= 0)
            {
                return false;
            }

            // Éventail de 35° à 145° ; les gouttes du centre montent plus haut. Variation fixe par goutte (pas d'aléatoire :
            // la preview et le jeu donnent la même gerbe).
            float k = (index + 0.5f) / count;
            float angle = Mathf.Lerp(35f, 145f, k) * Mathf.Deg2Rad;
            float jitter = Mathf.Repeat(Mathf.Sin(index * 12.9898f) * 43758.5453f, 1f);
            float speed = size * (3.2f + 1.8f * jitter) * (1f - 0.45f * Mathf.Abs(Mathf.Cos(angle)));
            var velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;

            offset = velocity * time + 0.5f * Gravity * size * time * time * Vector2.down;
            if (time > 0.05f && offset.y < 0f)
            {
                return false;
            }

            // Grosse goutte, puis petite, puis une dernière image sombre avant de disparaître.
            frame = Mathf.Min(frameCount - 1, Mathf.FloorToInt(time / duration * frameCount));
            return true;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age >= _duration)
            {
                Destroy(gameObject);
                return;
            }

            Apply();
        }

        private void Apply()
        {
            for (int i = 0; i < _droplets.Length; i++)
            {
                bool visible = Evaluate(i, _droplets.Length, _age, _size, _duration, _frames.Length,
                    out Vector2 offset, out int frame);
                SpriteRenderer droplet = _droplets[i];
                droplet.enabled = visible;
                if (visible)
                {
                    droplet.sprite = _frames[frame];
                    droplet.transform.localPosition = offset;
                }
            }
        }
    }
}
