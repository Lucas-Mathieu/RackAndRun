using RackAndRun.Player;
using RackAndRun.Weapon;
using RackRun.Weapons;
using UnityEngine;

namespace RackAndRun.Visuals
{
    /// <summary>
    /// Met dans les mains du soldat le modèle de l'arme active de la zone d'arme (M16, Glock 17 ou M590),
    /// orienté vers le viseur, et place les bras pour la tenir. Purement visuel : lit l'arme et la visée
    /// sans rien modifier. Les modèles sont construits par SoldierModelBuilder sous « WeaponPivot ».
    /// </summary>
    /// <remarks>Passe après <see cref="SoldierAnimator"/> (les bras qui tiennent l'arme ne balancent plus)
    /// et avant <see cref="PixelArtStyle"/>.</remarks>
    [DefaultExecutionOrder(-40)]
    public class HeldWeaponVisual : MonoBehaviour
    {
        [Tooltip("Zone de l'arme dont on montre l'arme active. Vide : cherchée dans la scène au démarrage.")]
        [SerializeField] private WeaponZoneController _weaponZone;
        [Tooltip("Angle de l'arme au repos quand il n'y a pas de visée (souris hors de la vue du jeu), en degrés.")]
        [SerializeField] private float _restAngle = -10f;
        [Tooltip("Pose des bras qui tiennent l'arme : bras dirigé vers l'arme moins cet angle, coude plié de l'angle suivant.")]
        [SerializeField] private float _armDrop = 35f;
        [SerializeField] private float _elbowBend = 60f;

        private WeaponShooter _shooter;
        private Transform _visual;
        private Transform _pivot;
        private Transform _armR, _armL, _forearmR, _forearmL;
        private GameObject _m16, _g17, _m590;

        private void Awake()
        {
            _shooter = GetComponent<WeaponShooter>();
            if (_weaponZone == null)
            {
                _weaponZone = FindFirstObjectByType<WeaponZoneController>();
            }

            _pivot = FindDeep(transform, "WeaponPivot");
            _visual = _pivot != null ? FindVisualRoot(_pivot) : null;
            _armR = FindDeep(transform, "UpperArm_R");
            _armL = FindDeep(transform, "UpperArm_L");
            _forearmR = FindDeep(transform, "Forearm_R");
            _forearmL = FindDeep(transform, "Forearm_L");
            _m16 = FindDeep(transform, "Gun_M16")?.gameObject;
            _g17 = FindDeep(transform, "Gun_G17")?.gameObject;
            _m590 = FindDeep(transform, "Gun_M590")?.gameObject;
        }

        private void LateUpdate()
        {
            if (_pivot == null)
            {
                return;
            }

            ShowActiveWeapon();

            // Visée en coordonnées du modèle : le visuel est retourné par une échelle négative quand il regarde à gauche.
            float angle = _restAngle;
            if (_shooter != null)
            {
                Vector2 aim = _shooter.AimDirection;
                float facing = Mathf.Sign(_visual.lossyScale.x);
                angle = Mathf.Atan2(aim.y, aim.x * facing) * Mathf.Rad2Deg;
            }

            // Au-delà de la verticale, le soldat se retourne : on borne pour ne jamais viser dans son dos.
            angle = Mathf.Clamp(angle, -80f, 80f);
            Aim(_pivot, angle);

            // Bras au repos pointés vers le bas : +90° les amène à l'horizontale.
            Aim(_armR, angle + 90f - _armDrop);
            Aim(_armL, angle + 90f - _armDrop);
            Pose(_forearmR, _elbowBend);
            Pose(_forearmL, _elbowBend);
        }

        private void ShowActiveWeapon()
        {
            RackRunWeapon active = _weaponZone != null ? _weaponZone.ActiveWeapon : null;
            bool glock = active is G17InteractiveWeapon;
            bool shotgun = active is M590InteractiveWeapon;
            SetActive(_g17, glock);
            SetActive(_m590, shotgun);
            SetActive(_m16, !glock && !shotgun);
        }

        // Oriente l'os à l'angle voulu dans le repère du modèle, quelle que soit l'inclinaison du buste.
        private void Aim(Transform bone, float angle)
        {
            if (bone == null)
            {
                return;
            }

            Quaternion parentInModel = Quaternion.Inverse(_visual.rotation) * bone.parent.rotation;
            bone.localRotation = Quaternion.Inverse(parentInModel) * Quaternion.Euler(0f, 0f, angle);
        }

        private static void Pose(Transform bone, float angle)
        {
            if (bone != null)
            {
                bone.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        private static void SetActive(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
            {
                target.SetActive(active);
            }
        }

        // Le modèle est sous un enfant « Visual » dans les scènes démo, directement sous la racine dans le prefab.
        private Transform FindVisualRoot(Transform from)
        {
            Transform current = from;
            while (current.parent != null && current.parent != transform)
            {
                current = current.parent;
            }

            return current.parent == transform && current.name == "Visual" ? current : transform;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }

            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
