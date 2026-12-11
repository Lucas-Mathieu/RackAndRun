using UnityEngine;

namespace RackAndRun.Cutscene
{
    /// <summary>
    /// Sprite plat du décor (lanterne, cristal, tonneau…) qui pivote autour de l'axe vertical pour toujours faire
    /// face à la caméra, comme les accessoires des jeux en « HD-2D ».
    /// </summary>
    public sealed class FaceCamera : MonoBehaviour
    {
        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }

            // Le quad se voit de son côté −Z : son avant pointe de la caméra vers lui.
            Vector3 away = transform.position - cam.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude > 1e-6f)
            {
                transform.rotation = Quaternion.LookRotation(away);
            }
        }
    }
}
