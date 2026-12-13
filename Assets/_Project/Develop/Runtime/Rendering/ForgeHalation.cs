using System;
using UnityEngine.Rendering;

namespace _Project.Develop.Runtime.Rendering
{
    [Serializable, VolumeComponentMenu("REMNANT/Forge Halation")]
    public sealed class ForgeHalation : VolumeComponent
    {
        public ClampedFloatParameter cinematicDepth = new ClampedFloatParameter(0f, 0f, 1f);
        public ClampedFloatParameter strength = new ClampedFloatParameter(0f, 0f, 1f);
    }
}