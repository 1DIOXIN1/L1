using System.Collections;
using _Project.Develop.Runtime.Gameplay.Features.Main.Characters.PlayerCharacter;
using UnityEngine;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Interactables
{
    public sealed class VentHatchInteractable : Interactable
    {
        [SerializeField] private Transform hinge;
        [SerializeField] private BoxCollider blocker;
        [SerializeField] private AudioSource latch;
        [SerializeField, Range(80f, 180f)] private float dropAngle = 178f;
        [SerializeField, Min(0.1f)] private float reach = 2.05f;

        private Player _player;
        private bool _released;

        public override void Construct(InteractionSetup setup)
        {
            _player = setup.Player;
            base.Construct(setup);
        }

        public override bool CanInteract()
        {
            if (_released || _player == null)
                return false;

            Vector3 offset = HintAnchor.position - _player.CharacterController.bounds.center;
            return offset.sqrMagnitude <= reach * reach;
        }

        public override void Interact()
        {
            if (!CanInteract())
                return;

            _released = true;
            latch.Play();
            StartCoroutine(Drop());
        }

        private IEnumerator Drop()
        {
            const float fall = 0.4f;
            float start = Time.time;
            while (Time.time - start < fall)
            {
                float t = (Time.time - start) / fall;
                // Keep the passage blocked until the free edge has cleared the opening.
                float angle = dropAngle * t * (0.28f + 0.72f * t);
                hinge.localRotation = Quaternion.Euler(angle, 0f, 0f);
                if (angle > 80f)
                    blocker.enabled = false;
                yield return null;
            }

            blocker.enabled = false;
            start = Time.time;
            while (Time.time - start < 0.19f)
            {
                float t = (Time.time - start) / 0.19f;
                float rebound = 6f * Mathf.Sin(Mathf.PI * t) * (1f - t);
                hinge.localRotation = Quaternion.Euler(dropAngle - rebound, 0f, 0f);
                yield return null;
            }

            hinge.localRotation = Quaternion.Euler(dropAngle, 0f, 0f);
        }

        private void OnDisable()
        {
            if (!_released)
                return;

            StopAllCoroutines();
            blocker.enabled = false;
            hinge.localRotation = Quaternion.Euler(dropAngle, 0f, 0f);
        }
    }
}
