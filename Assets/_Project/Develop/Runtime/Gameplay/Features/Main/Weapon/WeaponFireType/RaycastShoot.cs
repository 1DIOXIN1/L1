using _Project.Develop.Runtime.Gameplay.Features.Main.Characters;
using _Project.Develop.Runtime.Gameplay.Features.Main.Impact;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponFireType
{
    public static class RaycastShoot
    {
        public static bool Shoot(
            Vector3 origin,
            Vector3 direction,
            float distance,
            int damage,
            IDamageble attacker,
            HitImpactService hitImpacts,
            out Vector3 endPoint)
        {
            Vector3 normalized = direction.normalized;
            RaycastHit[] hits = Physics.RaycastAll(
                origin, normalized, distance, ~0, QueryTriggerInteraction.Ignore);
            Component attackerComponent = attacker as Component;
            int nearest = -1;
            float nearestDistance = float.PositiveInfinity;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider collider = hits[i].collider;
                if (attackerComponent != null
                    && collider.transform.IsChildOf(attackerComponent.transform))
                    continue;

                if (hits[i].distance < nearestDistance)
                {
                    nearest = i;
                    nearestDistance = hits[i].distance;
                }
            }

            if (nearest >= 0)
            {
                RaycastHit hit = hits[nearest];
                endPoint = hit.point;
                hitImpacts?.Play(hit);
                DamageUtility.TryApplyDamage(hit.collider, damage, attacker);
                return true;
            }

            endPoint = origin + normalized * distance;
            return false;
        }
    }
}
