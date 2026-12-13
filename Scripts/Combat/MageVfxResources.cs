using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Materials are real Resources assets so their shaders survive player-build stripping.
internal static class MageVfxResources
{
    static Material dot, shard, ribbon, portal;
    public static bool IsGameplay(Scene scene) => scene.path == PlayerRunSession.ExplorationScene || scene.path == PlayerRunSession.ArenaScene;
    public static Material Dot => dot != null ? dot : dot = Resources.Load<Material>("MageVfx/Dot");
    public static Material Shard => shard != null ? shard : shard = Resources.Load<Material>("MageVfx/Shard");
    public static Material Ribbon => ribbon != null ? ribbon : ribbon = Resources.Load<Material>("MageVfx/Ribbon");
    public static Material Portal => portal != null ? portal : portal = Resources.Load<Material>("MageVfx/Portal");
    public static void Configure(Renderer renderer, Material material)
    {
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }
}
