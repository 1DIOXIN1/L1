using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Interactables
{
    [DisallowMultipleComponent]
    public sealed class RadioInteractable : Interactable
    {
        [SerializeField] private AudioSource music;
        [SerializeField, Min(0.1f)] private float interactionDistance = 3f;

        private Player _player;

        public bool IsPlaying => music != null && music.isPlaying;

        public override void Construct(InteractionSetup setup)
        {
            _player = setup.Player;
            base.Construct(setup);
        }

        public override bool CanInteract()
        {
            return isActiveAndEnabled && _player != null && music != null
                   && music.isActiveAndEnabled && music.clip != null
                   && (_player.transform.position - HintAnchor.position).sqrMagnitude
                      <= interactionDistance * interactionDistance;
        }

        public override void Interact()
        {
            if (!CanInteract())
                return;

            if (music.isPlaying)
                music.Stop();
            else
                music.Play();
        }

        private void OnDisable()
        {
            if (music != null)
                music.Stop();
        }
    }
}
