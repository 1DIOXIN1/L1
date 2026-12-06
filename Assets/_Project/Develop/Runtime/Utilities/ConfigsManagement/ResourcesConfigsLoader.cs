using System;
using System.Collections;
using System.Collections.Generic;
using _Project.Develop.Runtime.Configs.Core.Gameplay;
using _Project.Develop.Runtime.Configs.Meta.Characters.Player;
using _Project.Develop.Runtime.Configs.Meta.Enemy;
using _Project.Develop.Runtime.Configs.Meta.Gadget.GadgetsConfigs;
using _Project.Develop.Runtime.Configs.Meta.Impact;
using _Project.Develop.Runtime.Configs.Meta.Missions;
using _Project.Develop.Runtime.Configs.Meta.Noise;
using _Project.Develop.Runtime.Configs.Meta.Progress;
using _Project.Develop.Runtime.Configs.Meta.Wallet;
using _Project.Develop.Runtime.Configs.Meta.Weapon;
using _Project.Develop.Runtime.Utilities.AssetsManagement;
using UnityEngine;

namespace _Project.Develop.Runtime.Utilities.ConfigsManagement
{
    public class ResourcesConfigsLoader : IConfigsLoader
    {
        private readonly ResourcesAssetsLoader _resources;

        private readonly Dictionary<Type, string> _configsResourcesPath = new()
        {
            {typeof(StartWalletConfig), "Configs/StartWalletConfig"},
            {typeof(StartGameplayConfig), "Configs/StartGameplayConfig"},
            {typeof(ProgressConfig), "Configs/ProgressConfig"},
            {typeof(MissionsCatalogConfig), "Configs/MissionsCatalogConfig"},
            {typeof(CurrencyIconsConfig), "Configs/CurrencyIconsConfig"},
            {typeof(WorkbenchConfig), "Configs/WorkbenchConfig"},
            {typeof(WeaponsCatalogConfig), "Configs/WeaponsCatalogConfig"},
            {typeof(MissionSuppliesConfig), "Configs/MissionSuppliesConfig"},
            {typeof(GrenadeConfig), "Configs/GrenadeConfig"},
            {typeof(PlayerConfig), "Configs/PlayerConfig"},
            {typeof(PlayerAudioConfig), "Configs/PlayerAudioConfig"},
            {typeof(PlayerWeaponInventoryConfig), "Configs/PlayerWeaponInventoryConfig"},
            {typeof(EnemyConfig), "Configs/EnemyConfig"},
            {typeof(NoiseConfig), "Configs/NoiseConfig"},
            {typeof(InteractionConfig), "Configs/InteractionConfig"},
            {typeof(StealthKillConfig), "Configs/StealthKillConfig"},
            {typeof(HitImpactConfig), "Configs/HitImpactConfig"},
            {typeof(BulletTracerConfig), "Configs/BulletTracerConfig"}
        };

        public ResourcesConfigsLoader(ResourcesAssetsLoader resources)
        {
            _resources = resources;
        }

        public IEnumerator LoadAsync(Action<Dictionary<Type, object>> onConfigsLoaded)
        {
            Dictionary<Type, object> loadedConfigs = new();
 
            foreach (KeyValuePair<Type, string> configsResourcesPath in _configsResourcesPath)
            {
                ScriptableObject config = _resources.Load<ScriptableObject>(configsResourcesPath.Value);
                loadedConfigs.Add(configsResourcesPath.Key, config);
                yield return  null;
            }
            
            onConfigsLoaded?.Invoke(loadedConfigs);
        }
    }
}
