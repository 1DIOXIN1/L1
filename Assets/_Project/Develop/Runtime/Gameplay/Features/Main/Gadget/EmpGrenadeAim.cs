using _Project.Develop.Runtime.Utilities.InputManagement;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Gadget
{
    public sealed class EmpGrenadeAim
    {
        private enum Phase { Draw, Arm, Hold, AimIn, AimHold, Throw, AimThrow }
        private readonly EmpGrenade _emp;
        private Phase _phase;
        public bool Armed => _phase == Phase.Arm || _phase == Phase.Hold;
        private bool _released, _quick, _aim, _wasShooting;
        private Renderer[] _parts;

        public EmpGrenadeAim(EmpGrenade emp) => _emp = emp;

        public void Begin(IInputService input, Animator view)
        {
            _released = _quick = false;
            _aim = input.IsAimHeld;
            _wasShooting = input.IsShootHeld;
            _parts = view.GetComponentsInChildren<MeshRenderer>();
            Play(view, Phase.Draw);
        }

        private void Play(Animator view, Phase phase)
        {
            _phase = phase;
            view.Play("Base Layer." + phase, 0, 0f);
        }

        // Returns true once the weapon can be restored. Consumption happens at release.
        public bool Tick(IInputService input, Animator view, out bool released)
        {
            released = false;
            var state = view.GetCurrentAnimatorStateInfo(0);
            bool ended = state.normalizedTime >= 1f;
            if (_phase == Phase.Throw || _phase == Phase.AimThrow)
            {
                float releaseTime = (_phase == Phase.Throw ? 25f : 10f) / 60f;
                if (!_released && state.normalizedTime * state.length >= releaseTime)
                {
                    _emp.Throw();
                    foreach (var part in _parts) part.enabled = false;
                    released = _released = true;
                }
                return ended;
            }

            if (input.EmpPressed) return true;
            if (input.IsAimHeld) _aim = true;
            if (input.IsAimHeld && !_quick) _emp.ShowTrajectory();
            else _emp.HideTrajectory();
            if (!_aim && input.IsShootHeld && !_wasShooting) _quick = true;
            _wasShooting = input.IsShootHeld;

            if (_phase == Phase.Draw)
            {
                if (ended) Play(view, Phase.Arm);
                return false;
            }
            if (_phase == Phase.Arm && !ended) return false;
            if (_phase == Phase.Arm || _phase == Phase.Hold)
            {
                if (_quick) Play(view, Phase.Throw);
                else if (_aim) Play(view, Phase.AimIn);
                else if (_phase == Phase.Arm) Play(view, Phase.Hold);
                return false;
            }
            if (_phase == Phase.AimIn && !ended) return false;
            if (!input.IsAimHeld) Play(view, Phase.AimThrow);
            else if (_phase == Phase.AimIn) Play(view, Phase.AimHold);
            return false;
        }

        public void Cancel()
        {
            _parts = null;
            _emp.HideTrajectory();
        }
    }
}
