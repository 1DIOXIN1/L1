using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace _Project.Develop.Runtime.Gameplay.Features.Main.Interactables
{
    // One interaction covers both handles. A cleared doorway stays open for this visit.
    [RequireComponent(typeof(NavMeshObstacle))]
    public sealed class SwingDoorInteractable : Interactable
    {
        [SerializeField] private Transform[] hinges;
        [SerializeField] private float firstAngle;
        [SerializeField, Min(.1f)] private float duration = .56f;
        [SerializeField, Min(.5f)] private float reach = 2.45f;
        private Transform _player;
        private bool _opened;

        public override void Construct(InteractionSetup setup)
        {
            _player = setup.Player.transform;
            base.Construct(setup);
        }

        public override bool CanInteract() =>
            !_opened && _player && (_player.position - HintAnchor.position).sqrMagnitude <= reach * reach;

        public override void Interact()
        {
            if (!CanInteract()) return;
            _opened = true;
            if (TryGetComponent(out AudioSource latch)) latch.Play();
            StartCoroutine(Open());
        }

        private IEnumerator Open()
        {
            float t = 0;
            while (t < 1)
            {
                t = Mathf.Min(1, t + Time.deltaTime / duration);
                // Accelerate out of the latch and slow into the mechanical stop.
                Pose(Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            GetComponent<NavMeshObstacle>().enabled = false;
        }

        private void Pose(float fraction)
        {
            for (int i = 0; i < hinges.Length; ++i)
                hinges[i].localRotation = Quaternion.Euler(0, (i == 0 ? firstAngle : -firstAngle) * fraction, 0);
        }

        private void OnDisable()
        {
            if (!_opened) return;
            StopAllCoroutines();
            Pose(1);
            GetComponent<NavMeshObstacle>().enabled = false;
        }
    }
}
