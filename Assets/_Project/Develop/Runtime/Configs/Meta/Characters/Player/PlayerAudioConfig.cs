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

        [field: SerializeField, Min(0.01f)] public float StepDistance { get; private set; } = 1.65f;
        [field: SerializeField, Range(0f, 1f)] public float StepVolume { get; private set; } = 0.35f;
        [field: SerializeField, Range(0f, 1f)] public float CrouchVolume { get; private set; } = 0.14f;
        [field: SerializeField, Range(0f, 1f)] public float SlideVolume { get; private set; } = 0.55f;
        [field: SerializeField, Range(0f, 1f)] public float ShotVolume { get; private set; } = 0.65f;
    }
}
