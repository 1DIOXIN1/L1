using _Project.Develop.Runtime.Gameplay.Features.Main.Characters;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.FireModes;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponFireType
{
    // One instance per fire mode. All pellets are traced before damage can change the scene.
    internal sealed class RaycastShoot
    {
        private struct Contact
        {
            public Collider Collider;
            public EnemyBase Bot;
            public Vector3 Point, Normal, Direction;
            public float Distance;
            public bool Sensor;
            public int Damage, Count;
        }

        private readonly RaycastHit[] _hits = new RaycastHit[48];
        private readonly Contact[] _contacts = new Contact[16];

        private readonly DamageableRegistry _targets;
        public RaycastShoot(DamageableRegistry targets) => _targets = targets;

        public ShotFeedback Fire(in WeaponFireContext shot, int count = 1, bool stun = false)
        {
            if (!shot.AimCamera && !shot.FirePoint) return ShotFeedback.None;
            var config = shot.Config;
            Ray aim = shot.AimCamera
                ? shot.AimCamera.ViewportPointToRay(new Vector3(.5f, .5f))
                : new Ray(shot.FirePoint.position, shot.FirePoint.forward);
            Vector3 eye = shot.AimCamera ? shot.AimCamera.transform.position : aim.origin;
            Vector3 muzzle = shot.VisualMuzzle ? shot.VisualMuzzle.position : eye;
            Vector3 offset = muzzle - eye;
            if (Vector3.Dot(offset, aim.direction) <= 0f || offset.sqrMagnitude > 2.25f)
                muzzle = eye;
            var attacker = shot.Attacker as Component;
            var owner = attacker ? attacker.transform : null;
            Vector3 forward = aim.direction;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            if (right.sqrMagnitude < .00001f) right = Vector3.right;
            else right.Normalize();
            Vector3 up = Vector3.Cross(forward, right);
            float slope = Mathf.Tan(Mathf.Clamp(shot.CurrentSpreadDegrees, 0f, 45f) * Mathf.Deg2Rad);
            float phase = Random.value * Mathf.PI * 2f;
            count = Mathf.Clamp(count, 1, _contacts.Length);

            // An offset view model must not shoot from beyond a wall or a nearby target.
            Vector3 toMuzzle = muzzle - eye;
            Contact obstruction = default;
            if (toMuzzle.sqrMagnitude > .0001f)
                obstruction = Trace(new Ray(eye, toMuzzle), toMuzzle.magnitude, owner);

            int groups = 0;
            for (int i = 0; i < count; i++)
            {
                Vector2 sample = stun ? Vector2.zero : Pattern(i, count, phase, config.SpreadSideRatio);
                Vector3 direction = (forward + (right * sample.x + up * sample.y) * slope).normalized;
                Contact hit = obstruction.Collider ? obstruction : Trace(new Ray(eye, direction), config.Range, owner);
                Vector3 segment = hit.Point - muzzle;

                // Converge on the reticle, clipping against any cover between the barrel and the aim ray.
                if (!obstruction.Collider && muzzle != eye && Vector3.Dot(segment, forward) > .001f)
                {
                    float distance = segment.magnitude;
                    Contact close = Trace(new Ray(muzzle, segment), Mathf.Max(0f, distance - .004f), owner);
                    if (close.Collider && close.Collider != hit.Collider)
                    {
                        hit = close;
                        hit.Distance = (hit.Point - eye).magnitude;
                    }
                }
                if (!obstruction.Collider && Vector3.Dot(hit.Point - muzzle, forward) > .015f)
                {
                    if (stun) shot.Tracers?.PlayShocker(muzzle, hit.Point, shot.AimCamera);
                    else if (count == 1 || i == 0 || i == count / 2 || i == count - 1)
                        shot.Tracers?.PlayShot(muzzle, hit.Point, config, shot.Suppressed, shot.AimCamera);
                }
                if (!hit.Collider) continue;
                if (stun)
                {
                    if (hit.Bot && hit.Bot.IsAlive)
                    {
                        hit.Bot.ApplyStun(config.StunDuration, fromShocker: true, view: shot.AimCamera);
                        shot.HitImpacts?.PlayShot(hit.Point, hit.Normal, hit.Collider, config.Type, false, 1, false);
                        return ShotFeedback.Stun;
                    }
                    shot.HitImpacts?.PlayShot(hit.Point, hit.Normal, hit.Collider, config.Type, false, 1, false);
                    return ShotFeedback.None;
                }

                float falloff = Mathf.InverseLerp(config.Range * config.falloffStart, config.Range, hit.Distance);
                float factor = Mathf.SmoothStep(1f, config.endDamage, falloff);
                hit.Damage = Mathf.RoundToInt(config.Damage * factor * (hit.Sensor ? config.opticDamage : 1f));
                hit.Count = 1;
                Rigidbody body = hit.Collider.attachedRigidbody;
                if (body && !body.isKinematic)
                    body.AddForceAtPosition(hit.Direction * (config.impactImpulse * factor / count), hit.Point, ForceMode.Impulse);

                // One reaction per robot, even when seven pellets arrive in the same frame.
                int group = 0;
                while (group < groups && _contacts[group].Collider != hit.Collider) group++;
                if (group == groups)
                {
                    _contacts[groups++] = hit;
                }
                else
                {
                    ref Contact prev = ref _contacts[group];
                    prev.Count++;
                    prev.Damage += hit.Damage;
                    if (hit.Sensor && !prev.Sensor)
                    {
                        prev.Sensor = true;
                        prev.Point = hit.Point;
                        prev.Normal = hit.Normal;
                    }
                    else if (!hit.Bot)
                        shot.HitImpacts?.PlayShot(hit.Point, hit.Normal, hit.Collider, config.Type, false, 1, false);
                }
            }

            ShotFeedback feedback = ShotFeedback.None;
            for (int i = 0; i < groups; ++i)
            {
                Contact contact = _contacts[i];
                _contacts[i] = default;
                if (!contact.Collider) continue;
                bool dealt = DamageUtility.TryApplyDamage(contact.Collider, contact.Damage, shot.Attacker);
                bool killed = dealt && contact.Bot && !contact.Bot.IsAlive;
                shot.HitImpacts?.PlayShot(contact.Point, contact.Normal, contact.Collider, config.Type,
                    contact.Sensor, contact.Count, killed);
                if (!dealt || !contact.Bot) continue;
                float energy = Mathf.Clamp(.28f + contact.Damage * .028f, .38f, 2.35f);
                contact.Bot.ReactToShot(contact.Point, contact.Direction, energy, contact.Sensor);
                ShotFeedback current = killed ? ShotFeedback.Destroyed :
                    contact.Sensor ? ShotFeedback.Sensor : ShotFeedback.Armor;
                if ((int)current > (int)feedback) feedback = current;
            }
            return feedback;
        }

        private static Vector2 Pattern(int i, int count, float phase, float side)
        {
            // Centred first shot. Actual climb comes from the camera, not an upward-biased ray.
            if (count == 1)
            {
                Vector2 jitter = Random.insideUnitCircle;
                jitter.x *= Mathf.Lerp(.72f, 1f, side);
                return jitter;
            }
            // Stratify the cone by area so a fresh shotgun pattern still has a reliable centre.
            if (i == 0) return .14f * Random.insideUnitCircle;
            float radius = Mathf.Sqrt((i + Random.Range(-.34f, .34f)) / count);
            float angle = phase + 2.39996323f * i + Random.Range(-.13f, .13f);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        private Contact Trace(Ray ray, float reach, Transform owner)
        {
            var registry = _targets;
            int n = Physics.RaycastNonAlloc(ray, _hits, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            // NonAlloc provides no ordering guarantee if the buffer filled.
            RaycastHit[] results = n < _hits.Length ? _hits :
                Physics.RaycastAll(ray, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (results != _hits) n = results.Length;
            var result = new Contact { Distance = reach, Direction = ray.direction };
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = results[i];
                if (h.distance > result.Distance) continue;
                Collider c = h.collider;
                if (!c || owner && c.transform.IsChildOf(owner)) continue;
                var bot = registry != null && registry.TryGet(c, out var target) ? target as EnemyBase : null;
                if (bot && bot.HasShotVolumes) continue;
                result.Collider = c;
                result.Bot = bot;
                result.Distance = h.distance;
                result.Normal = h.normal;
            }

            // Test animated parts outside the broad navigation collider as well.
            var bots = registry?.Robots;
            if (bots != null)
            {
                for (int i = 0; i < bots.Count; i++)
                {
                    var bot = bots[i];
                    if (!bot || bot.transform == owner) continue;
                    if (!bot.TraceBody(ray, ref result.Distance, out Vector3 normal, out bool sensor)) continue;
                    result.Normal = normal;
                    result.Sensor = sensor;
                    result.Collider = bot.ShotCollider;
                    result.Bot = bot;
                }
            }
            result.Point = ray.GetPoint(result.Distance);
            return result;
        }
    }
}
