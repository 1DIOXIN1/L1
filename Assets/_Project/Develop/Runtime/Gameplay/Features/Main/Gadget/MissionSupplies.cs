using System;
using _Project.Develop.Runtime.Configs.Meta.Gadget.GadgetsConfigs;
using _Project.Develop.Runtime.Configs.Meta.Weapon;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon;
using _Project.Develop.Runtime.Utilities.InputManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Gadget
{
    public sealed class MissionSupplies : IDisposable
    {
        private readonly MissionSuppliesConfig _config;
        private readonly MissionSupplyInventory _inventory;
        private readonly EmpGrenadeAim _aim;
        private readonly IInputService _input;
        private readonly Player _player;
        private readonly EmpGrenade _emp;
        private readonly Transform _camera;
        private readonly PlayerFirstPersonWeapons _hands;
        private Animator _view;
        private SupplyType _item;
        private bool _applied;
        private AudioSource _field;

        public MissionSupplies(MissionSuppliesConfig config, MissionSupplyInventory inventory,
            IInputService input, Player player, EmpGrenade emp, Transform camera)
        {
            _config = config;
            _inventory = inventory;
            _input = input;
            _player = player;
            _emp = emp;
            _camera = camera;
            _hands = player.GetComponent<PlayerFirstPersonWeapons>();
            _aim = new EmpGrenadeAim(emp);
        }

        public int Count(SupplyType type) => _inventory.Count(type);

        public bool Tick(float deltaTime)
        {
            _emp.Tick(deltaTime);
            if (!_player || _player.CurrentHealth <= 0 || _player.IsControlLocked ||
                _input.CurrentContext != InputContext.Gameplay || !_camera || !Application.isFocused)
            {
                Finish();
                return false;
            }

            if (deltaTime <= 0f) return false;
            if (!_view)
            {
                if (_input.MedkitPressed && _player.CurrentHealth < _player.MaxHealth)
                    Begin(SupplyType.Medkit, _config.MedkitView);
                else if (_input.EnergyDrinkPressed && !_player.HasStimulant)
                    Begin(SupplyType.EnergyDrink, _config.StimView);
                else if (_input.EmpPressed)
                    Begin(SupplyType.EmpGrenade, _config.EmpView);
            }
            else if (_item == SupplyType.EmpGrenade)
            {
                bool finished = _aim.Tick(_input, _view, out bool released);
                if (!_field && _aim.Armed)
                {
                    SupplyFeedback.Sound(_view.gameObject, _config.EmpLever, .42f);
                    _field = SupplyFeedback.Sound(_view.gameObject, _config.EmpField, .072f, loop: true);
                }
                if (released)
                {
                    if (_field) _field.Stop();
                    var whoosh = new GameObject("EMP release");
                    SupplyFeedback.Sound(whoosh, _config.EmpThrow, .28f);
                    Object.Destroy(whoosh, .5f);
                }
                if (finished) Finish();
                if (released) _inventory.Consume(SupplyType.EmpGrenade);
            }
            else
            {
                var state = _view.GetCurrentAnimatorStateInfo(0);
                bool med = _item == SupplyType.Medkit;
                // Blender frames are one-based. Apply on the last stroke of the piston.
                if (!_applied && state.normalizedTime * state.length >= (med ? 137f : 58f) / 60f)
                {
                    _applied = true;
                    if (med ? _player.TryHeal(_config.MedkitHealing) :
                        _player.TryPreventStaminaDrain(_config.EnergyDuration))
                    {
                        _inventory.Consume(_item);
                        SupplyFeedback.Recovery(!med, _config);
                    }
                }
                if (state.normalizedTime >= 1f) Finish();
            }
            return _inventory.SaveIfChanged();
        }

        private void Begin(SupplyType item, GameObject prefab)
        {
            if (!prefab || Count(item) <= 0 || _player.Combat.Weapons.CurrentWeapon?.IsReloading == true ||
                (_hands && !_hands.CanPresentSupply)) return;
            var instance = Object.Instantiate(prefab, _camera, false);
            _view = instance.GetComponentInChildren<Animator>();
            if (!_view || !_view.runtimeAnimatorController)
            {
                Object.Destroy(instance);
                _view = null;
                return;
            }
            _item = item;
            _applied = false;
            _player.UsingSupply = true;
            if (_hands) _hands.SetSupplyPresented(true);
            if (item == SupplyType.EmpGrenade)
            {
                _aim.Begin(_input, _view);
                SupplyFeedback.Chamber(instance, _config, _camera);
                _field = null;
            }
            else
            {
                _view.Play("Base Layer.Use", 0, 0f);
                SupplyFeedback.Sound(instance, item == SupplyType.Medkit ? _config.MedUse : _config.StimUse, .54f);
            }
        }

        private void Finish()
        {
            if (!_view && (!_player || !_player.UsingSupply)) return;
            _aim.Cancel();
            if (_view)
            {
                var instance = _view.transform.parent.gameObject;
                instance.SetActive(false);
                Object.Destroy(instance);
            }
            _view = null;
            if (_player) _player.UsingSupply = false;
            if (_hands) _hands.SetSupplyPresented(false);
        }

        public void Dispose()
        {
            Finish();
            _emp.Dispose();
        }
    }
}
