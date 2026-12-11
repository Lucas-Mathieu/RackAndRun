using UnityEngine;

namespace RackAndRun.Cutscene
{
    /// <summary>
    /// Expressions du visage du héros pendant la cinématique (sourcils, yeux, bouche, larme), sur les cubes ajoutés à
    /// sa tête. Le metteur en scène règle les émotions entre 0 et 1 ; le visage y glisse en douceur.
    /// </summary>
    public sealed class EndingFace : MonoBehaviour
    {
        [Tooltip("Vitesse à laquelle le visage rejoint l'expression demandée.")]
        [SerializeField, Min(0.5f)] private float _blendSpeed = 5f;

        [Header("Expression visée")]
        [Range(0f, 1f)] public float Surprise;
        [Range(0f, 1f)] public float Joy;
        [Range(0f, 1f)] public float Sorrow;
        [Range(0f, 1f)] public float EyesClosed;
        [Range(0f, 1f)] public float Tremble;

        [Tooltip("Larme : < 0 cachée, de 0 à 1 elle coule le long de la joue.")]
        [Range(-1f, 1f)] public float Tear = -1f;

        private Part _browR, _browL, _eyeR, _eyeL, _shineR, _shineL, _mouth, _mouthR, _mouthL, _tear;
        private float _surprise, _joy, _sorrow, _closed, _tremble;

        private class Part
        {
            public Transform Transform;
            public Vector3 Position;
            public Vector3 Scale;
            public Quaternion Rotation;
        }

        private void Awake()
        {
            _browR = Find("Brow_R");
            _browL = Find("Brow_L");
            _eyeR = Find("Eye_R");
            _eyeL = Find("Eye_L");
            _shineR = Find("Shine_R");
            _shineL = Find("Shine_L");
            _mouth = Find("Mouth");
            _mouthR = Find("Mouth_R");
            _mouthL = Find("Mouth_L");
            _tear = Find("Tear_R");
        }

        /// <summary>Passe immédiatement à l'expression visée (début d'un plan).</summary>
        public void Snap()
        {
            _surprise = Surprise;
            _joy = Joy;
            _sorrow = Sorrow;
            _closed = EyesClosed;
            _tremble = Tremble;
        }

        private void LateUpdate()
        {
            float k = 1f - Mathf.Exp(-_blendSpeed * Time.deltaTime);
            _surprise = Mathf.Lerp(_surprise, Surprise, k);
            _joy = Mathf.Lerp(_joy, Joy, k);
            _sorrow = Mathf.Lerp(_sorrow, Sorrow, k);
            _closed = Mathf.Lerp(_closed, EyesClosed, k);
            _tremble = Mathf.Lerp(_tremble, Tremble, k);

            float s = _surprise;
            float j = _joy;
            float o = _sorrow;
            float t = Time.time;
            float shake = _tremble * (Mathf.Sin(t * 37f) + Mathf.Sin(t * 23f)) * 0.5f;

            // Sourcils : levés par la surprise, intérieur relevé par l'émotion (tristesse, soulagement).
            float lift = 0.010f * s + 0.003f * j + 0.004f * o + 0.0015f * shake;
            float tilt = 22f * o - 6f * j * (1f - o);
            Pose(_browR, new Vector3(0f, lift, 0f), Quaternion.Euler(-tilt, 0f, 0f), Vector3.one);
            Pose(_browL, new Vector3(0f, lift, 0f), Quaternion.Euler(tilt, 0f, 0f), Vector3.one);

            // Yeux : écarquillés, plissés par le sourire, ou fermés de bonheur.
            float open = Mathf.Lerp(1f, 1.3f, s) * Mathf.Lerp(1f, 0.55f, j * (1f - s)) * Mathf.Lerp(1f, 0.18f, _closed);
            Eye(_eyeR, _shineR, open);
            Eye(_eyeL, _shineL, open);

            // Bouche : s'élargit et s'ouvre avec la joie ou la surprise ; coins relevés par le sourire, qui tremble.
            float openMouth = Mathf.Max(s * 0.8f, j * 0.7f);
            if (_mouth != null)
            {
                float height = 1f + 1.6f * openMouth;
                float drop = -(height - 1f) * _mouth.Scale.y * 0.5f + shake * 0.001f;
                Pose(_mouth, new Vector3(0f, drop, 0f), Quaternion.identity, new Vector3(1f, height, 1f + 0.25f * j - 0.1f * o));
            }

            float corner = 0.020f * j - 0.012f * o * (1f - j) + shake * 0.002f;
            float spread = 1f + 0.2f * j;
            PoseCorner(_mouthR, corner, spread);
            PoseCorner(_mouthL, corner, spread);

            // Larme : elle apparaît sous l'œil, glisse le long de la joue puis disparaît.
            if (_tear != null)
            {
                if (Tear < 0f || Tear >= 1f)
                {
                    _tear.Transform.localScale = Vector3.zero;
                }
                else
                {
                    float fall = Tear * Tear * (3f - 2f * Tear);
                    float size = Mathf.Min(1f, Tear * 8f) * Mathf.Min(1f, (1f - Tear) * 6f);
                    _tear.Transform.localPosition = _tear.Position + new Vector3(0f, -0.12f * fall, 0f);
                    _tear.Transform.localScale = _tear.Scale * size;
                }
            }
        }

        private void Eye(Part eye, Part shine, float open)
        {
            if (eye == null)
            {
                return;
            }

            float rise = (1f - open) * eye.Scale.y * 0.3f;
            eye.Transform.localScale = new Vector3(eye.Scale.x, eye.Scale.y * open, eye.Scale.z);
            eye.Transform.localPosition = eye.Position + new Vector3(0f, rise, 0f);
            if (shine != null)
            {
                shine.Transform.localScale = open > 0.45f ? shine.Scale : Vector3.zero;
                shine.Transform.localPosition = shine.Position + new Vector3(0f, rise + (open - 1f) * eye.Scale.y * 0.3f, 0f);
            }
        }

        private static void PoseCorner(Part part, float rise, float spread)
        {
            if (part == null)
            {
                return;
            }

            part.Transform.localPosition = new Vector3(part.Position.x, part.Position.y + rise, part.Position.z * spread);
        }

        private static void Pose(Part part, Vector3 offset, Quaternion rotation, Vector3 scale)
        {
            if (part == null)
            {
                return;
            }

            part.Transform.localPosition = part.Position + offset;
            part.Transform.localRotation = part.Rotation * rotation;
            part.Transform.localScale = Vector3.Scale(part.Scale, scale);
        }

        private Part Find(string partName)
        {
            Transform t = FindDeep(transform, partName);
            return t == null ? null : new Part
            {
                Transform = t,
                Position = t.localPosition,
                Scale = t.localScale,
                Rotation = t.localRotation,
            };
        }

        private static Transform FindDeep(Transform root, string partName)
        {
            foreach (Transform child in root)
            {
                if (child.name == partName)
                {
                    return child;
                }

                Transform found = FindDeep(child, partName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
