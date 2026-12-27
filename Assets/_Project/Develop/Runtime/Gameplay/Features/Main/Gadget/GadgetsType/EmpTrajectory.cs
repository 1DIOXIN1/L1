using System;
using System.Collections.Generic;
using _Project.Develop.Runtime.Configs.Meta.Gadget.GadgetsConfigs;
using UnityEngine;
using Object = UnityEngine.Object;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Gadget
{
    public sealed class EmpTrajectory : IDisposable
    {
        private const float MaxStep = 1f / 30f;

        public struct Motion
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public float Remaining;
            public bool Impact;
        }

        private readonly MissionSuppliesConfig _config;
        private readonly Transform _aim;
        private readonly Transform _owner;
        private readonly LineRenderer _line;
        private readonly Vector3[] _points;
        private readonly Transform _field;
        private readonly Transform _contact;
        private readonly Transform _target;
        private readonly List<Transform> _markers = new();
        private readonly RaycastHit[] _hits = new RaycastHit[16];

        public EmpTrajectory(MissionSuppliesConfig config, Transform aim, Transform owner)
        {
            _config = config;
            _aim = aim;
            _owner = owner;
            _line = Object.Instantiate(config.EmpTrajectory);
            _field = _line.transform.Find("Radius");
            _contact = _line.transform.Find("Impact");
            _target = _line.transform.Find("Affected");
            if (_field) _field.localScale = Vector3.one * (2f * config.EmpRadius);
            Hide();
            _points = new Vector3[Mathf.CeilToInt(config.EmpFlightTime / MaxStep) + 1];
        }

        public Motion Start()
        {
            Vector3 position = _aim.position;
            bool blocked = MoveUntilCollision(ref position, _aim.TransformDirection(_config.EmpLaunchOffset));

            return new Motion
            {
                Position = position,
                Impact = blocked,
                Velocity = _aim.forward * _config.EmpThrowSpeed + Vector3.up * _config.EmpLiftSpeed,
                Remaining = _config.EmpFlightTime
            };
        }

        public Motion Show()
        {
            Motion motion = Start();
            _points[0] = motion.Position;
            int count = 1;

            while (count < _points.Length)
            {
                bool finished = Advance(ref motion, MaxStep);
                _points[count++] = motion.Position;
                if (finished)
                    break;
            }

            _line.positionCount = count;
            _line.SetPositions(_points);
            _line.widthMultiplier = Mathf.Clamp(Vector3.Distance(_aim.position, motion.Position) * .015f, .036f, .28f);
            _line.enabled = count > 1;
            if (_field && _contact)
            {
                _field.gameObject.SetActive(motion.Impact);
                _contact.gameObject.SetActive(motion.Impact);
                if (motion.Impact)
                {
                    _field.position = motion.Position;
                    Billboard(_contact, motion.Position, .065f);
                }
            }
            return motion;
        }

        private void Billboard(Transform marker, Vector3 position, float size)
        {
            marker.SetPositionAndRotation(position, _aim.rotation);
            float depth = Vector3.Dot(position - _aim.position, _aim.forward);
            marker.localScale = Vector3.one * (size * Mathf.Max(.1f, depth));
        }

        public void Mark(int index, Bounds bounds)
        {
            if (!_target) return;
            if (index == _markers.Count)
                _markers.Add(Object.Instantiate(_target, _line.transform));
            Transform marker = _markers[index];
            Billboard(marker, bounds.center + Vector3.up * (bounds.extents.y + .21f), .049f);
            marker.gameObject.SetActive(true);
        }

        public void TrimMarkers(int count)
        {
            for (int i = count; i < _markers.Count; i++)
                if (_markers[i].gameObject.activeSelf) _markers[i].gameObject.SetActive(false);
        }

        public void Hide()
        {
            _line.enabled = false;
            if (_field) _field.gameObject.SetActive(false);
            if (_contact) _contact.gameObject.SetActive(false);
            TrimMarkers(0);
        }

        public void Dispose()
        {
            if (_line)
                Object.Destroy(_line.gameObject);
        }

        public bool Advance(ref Motion motion, float deltaTime)
        {
            if (motion.Impact) return true;
            float timeLeft = Mathf.Min(deltaTime, motion.Remaining);
            while (timeLeft > 0f)
            {
                float step = Mathf.Min(MaxStep, timeLeft);
                Vector3 gravity = Physics.gravity;
                Vector3 offset = (motion.Velocity + gravity * (0.5f * step)) * step;
                motion.Velocity += gravity * step;
                motion.Remaining -= step;
                timeLeft -= step;

                motion.Impact = MoveUntilCollision(ref motion.Position, offset);
                if (motion.Impact)
                    return true;
            }

            return motion.Remaining <= 0.0001f;
        }

        private bool MoveUntilCollision(ref Vector3 position, Vector3 offset)
        {
            float distance = offset.magnitude;
            if (distance <= Mathf.Epsilon)
                return false;

            Vector3 direction = offset / distance;
            int count = Physics.SphereCastNonAlloc(position, _config.EmpCollisionRadius, direction, _hits,
                distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            RaycastHit[] hits = _hits;
            if (count == _hits.Length)
            {
                hits = Physics.SphereCastAll(position, _config.EmpCollisionRadius, direction,
                    distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }

            float hitDistance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                if (!hits[i].collider.transform.IsChildOf(_owner))
                    hitDistance = Mathf.Min(hitDistance, hits[i].distance);
            }

            position += direction * Mathf.Min(hitDistance, distance);
            return hitDistance <= distance;
        }
    }
}
