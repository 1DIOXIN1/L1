using UnityEngine;
using UnityEngine.Rendering;
namespace _Project.Develop.Runtime.Rendering
{
    [CreateAssetMenu(menuName="REMNANT/Visual Style Preset")]
    public sealed class RemnantVisualStylePreset : ScriptableObject
    {
        public string displayName;
        public Shader surfaceShader;
        public VolumeProfile colorProfile;
        public RemnantGraphicStyleFeature.StyleSettings settings = new();
    }
}
