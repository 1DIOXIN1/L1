using System.Collections.Generic;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Noise
{
    public sealed class GlassSurfaces
    {
        private readonly List<BrokenGlass> _surfaces = new();
        private readonly Player _player;

        public GlassSurfaces(Player player, NoiseService noise, DamageableRegistry targets)
        {
            _player = player;

            foreach (GameObject root in player.gameObject.scene.GetRootGameObjects())
                _surfaces.AddRange(root.GetComponentsInChildren<BrokenGlass>(true));

            foreach (BrokenGlass surface in _surfaces)
                surface.Initialize(player.CharacterController.skinWidth, noise, targets);
        }

        public void Tick()
        {
            if (_surfaces.Count == 0 || _player.IsControlLocked || _player.CurrentHealth <= 0)
                return;

            Bounds body = _player.CharacterController.bounds;
            Vector3 foot = new Vector3(body.center.x, body.min.y, body.center.z);

            foreach (BrokenGlass surface in _surfaces)
            {
                if (surface != null && surface.isActiveAndEnabled)
                    surface.CheckStep(foot);
            }
        }
    }
}
