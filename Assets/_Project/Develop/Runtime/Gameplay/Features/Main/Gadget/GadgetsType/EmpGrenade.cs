using System;
using System.Collections.Generic;
using _Project.Develop.Runtime.Configs.Meta.Gadget.GadgetsConfigs;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.EnemyCharacters;
using UnityEngine;
using Object = UnityEngine.Object;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Gadget
{
    public sealed class EmpGrenade : IDisposable
    {
        private sealed class Flight
        {
            public GameObject Projectile;
            public EmpTrajectory.Motion Motion;
        }

        private readonly MissionSuppliesConfig _config;
        private readonly DamageableRegistry _damageables;
        private readonly EmpTrajectory _trajectory;
        private readonly Transform _camera;
        private Collider[] _overlaps = new Collider[48];
        private readonly HashSet<EnemyBase> _affected = new();
        private readonly List<Flight> _flights = new();

        public EmpGrenade(MissionSuppliesConfig config, Transform aim, Transform owner, DamageableRegistry damageables)
        {
            _config = config;
            _camera = aim;
            _damageables = damageables;
            _trajectory = new EmpTrajectory(config, aim, owner);
        }

        public void ShowTrajectory()
        {
            var prediction = _trajectory.Show();
            int marked = prediction.Impact ? ResolveTargets(prediction.Position, true) : 0;
            _trajectory.TrimMarkers(marked);
        }

        public void HideTrajectory() => _trajectory.Hide();

        public void Throw()
        {
            var motion = _trajectory.Start();
            var rotation = _camera.rotation;
            var projectile = Object.Instantiate(_config.EmpProjectile, motion.Position, rotation);

            SupplyFeedback.Chamber(projectile, _config, _camera);
            projectile.transform.localScale = Vector3.one / 1.6f;
            _flights.Add(new Flight { Projectile = projectile, Motion = motion });
        }

        public void Tick(float deltaTime)
        {
            for (int i = _flights.Count - 1; i >= 0; i--)
            {
                Flight flight = _flights[i];
                bool finished = _trajectory.Advance(ref flight.Motion, deltaTime);
                Transform visual = flight.Projectile.transform;
                visual.position = flight.Motion.Position;
                visual.Rotate(Vector3.right, 570f * deltaTime, Space.Self);
                visual.localScale = Vector3.MoveTowards(visual.localScale, Vector3.one, 7f * deltaTime);

                if (!finished)
                    continue;

                if (flight.Motion.Impact)
                {
                    ResolveTargets(flight.Motion.Position, false);
                    SupplyFeedback.Discharge(flight.Motion.Position, _config);
                    if (_config.EmpImpact)
                    {
                        var pulse = Object.Instantiate(_config.EmpImpact, flight.Motion.Position, Quaternion.identity);
                        Object.Destroy(pulse, 1.2f);
                    }
                }
                Object.Destroy(flight.Projectile);
                _flights.RemoveAt(i);
            }
        }

        public void Dispose()
        {
            _trajectory.Dispose();
            foreach (Flight flight in _flights)
                Object.Destroy(flight.Projectile);

            _flights.Clear();
        }

        // Both preview and detonation evaluate the current collider positions, including grazing contacts.
        private int ResolveTargets(Vector3 position, bool preview)
        {
            _affected.Clear();
            int count;
            while ((count = Physics.OverlapSphereNonAlloc(position, _config.EmpRadius, _overlaps,
                       ~0, QueryTriggerInteraction.Collide)) == _overlaps.Length)
                Array.Resize(ref _overlaps, _overlaps.Length * 2);

            for (int i = 0; i < count; i++)
            {
                Collider collider = _overlaps[i];
                _overlaps[i] = null;
                if (!_damageables.TryGet(collider, out IDamageble target) || target is not EnemyBase enemy ||
                    !enemy || !enemy.IsAlive || !_affected.Add(enemy)) continue;

                if (preview) _trajectory.Mark(_affected.Count - 1, collider.bounds);
                else enemy.ApplyEmp(_config.EmpStunDuration, _config.EmpShutdownScan);
            }
            return _affected.Count;
        }
    }
}
