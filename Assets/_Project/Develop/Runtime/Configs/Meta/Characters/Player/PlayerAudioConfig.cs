using UnityEngine;

namespace _Project.Develop.Runtime.Configs.Meta.Characters.Player
{
    [CreateAssetMenu(menuName = "Configs/Core/Gameplay/Player/Audio", fileName = "PlayerAudioConfig")]
    public sealed class PlayerAudioConfig : ScriptableObject
    {
        [field: SerializeField] public AudioClip Footstep { get; private set; }
        [field: SerializeField] public AudioClip Slide { get; private set; }
        [field: SerializeField] public AudioClip Shot { get; private set; }
        [field: SerializeField] public AudioClip Zap { get; private set; }

        [field: SerializeField] public AudioClip[] Footsteps { get; private set; }
        [field: SerializeField] public AudioClip[] RifleShots { get; private set; }
        [field: SerializeField] public AudioClip PistolShot { get; private set; }
        [field: SerializeField] public AudioClip RifleReload { get; private set; }
        [field: SerializeField] public AudioClip PistolReload { get; private set; }
        [Header("Player weapon variations")]
        public AudioClip[] suppressedRifle;
        public AudioClip[] suppressedPistol;
        public AudioClip[] pistolShots;
        public AudioClip[] shotgunShots;
        public AudioClip[] discharges;
        public AudioClip[] shellInserts;
        public AudioClip shellGate;
        public AudioClip shellLock;
        public AudioClip draw;
        [Header("Combat in world space")]
        public AudioClip[] metalHits;
        public AudioClip sensorHit;
        public AudioClip destroyed;
        public AudioClip stoneHit;
        public AudioClip woodHit;
        public AudioClip arcHit;
        public AudioClip guardShot;
        [Range(0f,1f)] public float impactVolume = .49f;
        [Range(0f,1f)] public float guardVolume = .43f;

        [field: SerializeField] public AudioClip[] Jump { get; private set; }
        [field: SerializeField] public AudioClip[] Landing { get; private set; }

        [field: SerializeField, Range(0f, 1f)] public float RifleVolume { get; private set; } = .7f;
        [field: SerializeField, Range(0f, 1f)] public float PistolVolume { get; private set; } = .7f;
        [field: SerializeField, Range(0f, 1f)] public float ZapVolume { get; private set; } = .5f;
        [field: SerializeField, Range(0f, 1f)] public float ReloadVolume { get; private set; } = .65f;
        [field: SerializeField, Range(0f, 1f)] public float JumpVolume { get; private set; } = .85f;
        [field: SerializeField, Range(0f, 1f)] public float LandingVolume { get; private set; } = .8f;

        [field: SerializeField, Min(0.01f)] public float StepDistance { get; private set; } = 1.65f;
        [field: SerializeField, Range(0f, 1f)] public float StepVolume { get; private set; } = 0.35f;
        [field: SerializeField, Range(0f, 1f)] public float CrouchVolume { get; private set; } = 0.14f;
        [field: SerializeField, Range(0f, 1f)] public float SlideVolume { get; private set; } = 0.55f;
        [field: SerializeField, Range(0f, 1f)] public float ShotVolume { get; private set; } = 0.65f;
    }
}
