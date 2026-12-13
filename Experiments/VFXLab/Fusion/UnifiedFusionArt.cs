using UnityEngine;

namespace VFXLab.Fusion
{
    public sealed class UnifiedFusionArt : ScriptableObject
    {
        public Mesh boulder, shard, flame, wizard;
        public Material stone, fire, hotCore, ice, gravity, bark, electricity, solar, projection;
        public bool IsComplete => boulder != null && shard != null && flame != null && wizard != null &&
            stone != null && fire != null && hotCore != null && ice != null && gravity != null &&
            bark != null && electricity != null && solar != null;
    }
}
