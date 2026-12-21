using System;
using System.Collections.Generic;
using _Project.Develop.Runtime.Gameplay.Features.Main.Weapon.WeaponsType;
using UnityEngine;

namespace _Project.Develop.Runtime.Configs.Meta.Weapon
{
    [Flags]
    public enum WeaponAttachments { None = 0, Magazine = 1, Suppressor = 2, Sight = 4, Grip = 8, Stock = 16 }

    public enum SupplyType { Medkit, EmpGrenade, EnergyDrink }

    [Serializable]
    public sealed class WorkbenchAttachment
    {
        public WeaponAttachments slot;
        public string title;
        [Min(1)] public int price;
        [Min(0)] public int extraRounds;
        [Range(.1f, 1f)] public float spreadScale = 1f;
        [Range(.1f, 1f)] public float aimSpreadScale = 1f;
        [Range(.1f, 1f)] public float spreadKickScale = 1f;

        [Header("Handling multipliers")]
        [Range(.25f, 1.5f)] public float verticalRecoil = 1f;
        [Range(.25f, 1.5f)] public float lateralRecoil = 1f;
        [Range(.5f, 1.5f)] public float recoveryTime = 1f;

        public string Effect
        {
            get
            {
                if (slot == WeaponAttachments.Suppressor) return "Тише выстрел · меньше разброс";
                if (slot == WeaponAttachments.Grip) return $"Увод вбок −{1f - lateralRecoil:0%}";
                if (slot == WeaponAttachments.Stock) return $"Отдача −{1f - verticalRecoil:0%}";
                if (extraRounds > 0) return $"Ёмкость +{extraRounds}";
                if (aimSpreadScale < .999f) return $"Разброс в прицеле −{1f - aimSpreadScale:0%}";
                if (spreadKickScale < .999f) return $"Рост разброса −{1f - spreadKickScale:0%}";
                return $"Разброс −{1f - spreadScale:0%}";
            }
        }
    }

    [Serializable]
    public sealed class WorkbenchWeapon
    {
        public WeaponConfig weapon;
        public string title;
        public string category;
        public Sprite icon;
        [Min(1)] public int weaponPrice;
        public WorkbenchAttachment[] attachments = Array.Empty<WorkbenchAttachment>();
        [Min(1)] public int ammoPack;
        [Min(1)] public int ammoPrice;

        public WeaponType Type => weapon.Type;

        public WorkbenchAttachment FindAttachment(WeaponAttachments slot) =>
            Array.Find(attachments, entry => entry != null && entry.slot == slot);

        public int MagazineSize(WeaponAttachments installed)
        {
            int size = weapon.MagazineSize;
            foreach (var item in attachments)
                if (item != null && (installed & item.slot) != 0)
                    size += item.extraRounds;
            return size;
        }

        public Vector3 RecoilScale(WeaponAttachments installed)
        {
            Vector3 result = Vector3.one;
            foreach (var item in attachments)
            {
                if (item == null || (installed & item.slot) == 0) continue;
                result.x *= item.verticalRecoil > 0f ? item.verticalRecoil : 1f;
                result.y *= item.lateralRecoil > 0f ? item.lateralRecoil : 1f;
                result.z *= item.recoveryTime > 0f ? item.recoveryTime : 1f;
            }
            return result;
        }

        public float SpreadScale(WeaponAttachments installed)
        {
            float scale = 1f;
            foreach (var item in attachments)
                if (item != null && (installed & item.slot) != 0)
                    scale *= item.spreadScale;
            return scale;
        }

        public float AimSpreadScale(WeaponAttachments installed)
        {
            float scale = 1f;
            foreach (var item in attachments)
                if (item != null && (installed & item.slot) != 0)
                    scale *= item.aimSpreadScale;
            return scale;
        }

        public float SpreadKickScale(WeaponAttachments installed)
        {
            float scale = 1f;
            foreach (var item in attachments)
                if (item != null && (installed & item.slot) != 0)
                    scale *= item.spreadKickScale;
            return scale;
        }
    }

    [Serializable]
    public sealed class WorkbenchSupply
    {
        public SupplyType type;
        public string title;
        public Sprite icon;
        [Min(1)] public int price;
    }

    [CreateAssetMenu(menuName = "Configs/Meta/Workbench", fileName = "WorkbenchConfig")]
    public sealed class WorkbenchConfig : ScriptableObject
    {
        [SerializeField] private WorkbenchWeapon[] weapons;
        [SerializeField] private WorkbenchSupply[] supplies;
        [field: SerializeField, Min(0)] public int MissionReward { get; private set; }

        public IReadOnlyList<WorkbenchWeapon> Weapons => weapons;
        public IReadOnlyList<WorkbenchSupply> Supplies => supplies;
        public WorkbenchWeapon Find(WeaponType type) => Array.Find(weapons, entry => entry.Type == type);
    }
}
