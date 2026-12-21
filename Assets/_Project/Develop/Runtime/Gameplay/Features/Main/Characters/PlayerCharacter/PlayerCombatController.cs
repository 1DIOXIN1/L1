using _Project.Develop.Runtime.Gameplay.Features.Main.Gadget;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter
{
    public sealed class PlayerCombatController
    {
        private readonly WeaponInventory _weaponInventory;
        private readonly GadgetInventory _gadgetInventory;

        public PlayerCombatController(WeaponInventory weaponInventory, GadgetInventory gadgetInventory)
        {
            _weaponInventory = weaponInventory;
            _gadgetInventory = gadgetInventory;
        }

        public WeaponInventory Weapons => _weaponInventory;

        public void OnShootPressed()
        {
            IWeapon weapon = _weaponInventory.CurrentWeapon;
            if (weapon == null)
                return;

            if (weapon.Ammo <= 0)
            {
                weapon.Reload();
                return;
            }

            if (weapon.IsAutomatic == false)
                weapon.Shoot();
        }

        public void Reload()
        {
            _weaponInventory.CurrentWeapon?.Reload();
        }

        public void UseGadget()
        {
            _gadgetInventory.UseCurrentGadget();
        }

        public void Tick(float deltaTime, bool isShootHeld)
        {
            IWeapon weapon = _weaponInventory.CurrentWeapon;
            if (weapon == null)
                return;

            weapon.Tick(deltaTime);

            // The USP still plays a separate semiauto shot for each successful attempt.
            // Weapon.Shoot enforces its existing interval and reload gate.
            if (isShootHeld && (weapon.IsAutomatic || weapon.Type == WeaponType.Usp))
                weapon.Shoot();
        }
    }
}
