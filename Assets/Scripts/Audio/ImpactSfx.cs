using RackAndRun.Combat;
using RackAndRun.Enemies;
using UnityEngine;

namespace RackAndRun.Audio
{
    /// <summary>Choix du son d'impact d'une balle, partagé par les balles du joueur et celles des ennemis.</summary>
    public static class ImpactSfx
    {
        public const string Wall = "bullet_hit_wall";
        public const string Wood = "bullet_hit_wood";
        public const string Metal = "bullet_hit_metal";
        public const string Flesh = "bullet_hit_flesh";

        /// <summary>Impact sur un corps : le son propre à l'objet ou à l'ennemi touché (cible, insecte…), sinon de la chair.</summary>
        public static string Body(Health health)
        {
            if (health != null && health.TryGetComponent(out IBulletHitSound custom) && !string.IsNullOrEmpty(custom.BulletHitSound))
            {
                return custom.BulletHitSound;
            }

            EnemyBase enemy = health != null ? health.GetComponent<EnemyBase>() : null;
            return enemy != null && !string.IsNullOrEmpty(enemy.BulletHitSound) ? enemy.BulletHitSound : Flesh;
        }

        /// <summary>Impact sur le décor, d'après le nom de l'objet touché : métal, bois ou roche.</summary>
        public static string Surface(Collider2D other)
        {
            if (other == null)
            {
                return Wall;
            }

            string name = other.name.ToLowerInvariant();
            if (name.Contains("metal") || name.Contains("rail") || name.Contains("iron") || name.Contains("wagon")
                || name.Contains("cart"))
            {
                return Metal;
            }

            if (name.Contains("wood") || name.Contains("plank") || name.Contains("log") || name.Contains("bridge")
                || name.Contains("crate") || name.Contains("bois") || name.Contains("planche") || name.Contains("pont")
                || other.GetComponent<PlatformEffector2D>() != null)
            {
                return Wood;
            }

            return Wall;
        }
    }

    /// <summary>Objet touchable par les balles qui a son propre son d'impact (cible en bois du tutoriel…).</summary>
    public interface IBulletHitSound
    {
        string BulletHitSound { get; }
    }
}
