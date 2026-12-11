using UnityEngine;

namespace RackAndRun.Cinematic
{
    /// <summary>
    /// Affiche un morceau d'une image existante (en pixels), à sa place exacte et avec son propre ordre de rendu.
    /// Sert au seuil de la porte de la soute : ce morceau du plancher passe devant les soldats qui sautent, pour
    /// qu'ils disparaissent sous le seuil au lieu de tomber par-dessus le plancher. Aucune nouvelle image : le morceau
    /// est découpé à l'exécution dans l'image source.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpriteSlice : MonoBehaviour
    {
        [Tooltip("Image source (posée avec son coin bas gauche sur la position du parent de cet objet).")]
        [SerializeField] private Sprite _source;
        [Tooltip("Morceau à afficher, en pixels depuis le coin bas gauche de l'image.")]
        [SerializeField] private RectInt _pixelRect = new RectInt(0, 0, 16, 16);

        private Sprite _slice;

        private void Awake()
        {
            if (_source == null)
            {
                return;
            }

            Rect area = _source.textureRect;
            var rect = new Rect(area.x + _pixelRect.x, area.y + _pixelRect.y, _pixelRect.width, _pixelRect.height);
            _slice = Sprite.Create(_source.texture, rect, Vector2.zero, _source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            _slice.name = _source.name + "_Morceau";
            GetComponent<SpriteRenderer>().sprite = _slice;
            transform.localPosition = new Vector3(_pixelRect.x / _source.pixelsPerUnit, _pixelRect.y / _source.pixelsPerUnit, transform.localPosition.z);
        }

        private void OnDestroy()
        {
            if (_slice != null)
            {
                Destroy(_slice);
            }
        }
    }
}
