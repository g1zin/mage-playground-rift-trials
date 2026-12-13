using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Separate geometry/materials keep hit flash, burn, shield and death authoritative.
[DefaultExecutionOrder(350)]
[DisallowMultipleComponent]
public sealed class EnemyOutline : MonoBehaviour
{
    sealed class Part { public Renderer source, proxy; public SkinnedMeshRenderer skin, proxySkin; }
    readonly List<Part> parts = new List<Part>();
    static Material material;
    static EnemyOutlineMeshes library;
    EnemyHealth health; Camera viewingCamera;
    public int PartCount => parts.Count;
    public bool Visible { get; private set; }
    public static bool DiagnosticEnabled = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    { if (material != null) Destroy(material); material = null; library = null; DiagnosticEnabled = true; }
    void Start()
    {
        health = GetComponent<EnemyHealth>();
        if (health == null) { enabled = false; return; }
        if (library == null) library = Resources.Load<EnemyOutlineMeshes>("MageCombatReadability/OutlineMeshes");
        if (material == null)
        {
            var shader = Resources.Load<Shader>("Rendering/EnemyOutline");
            if (shader == null || !shader.isSupported) { enabled = false; return; }
            material = new Material(shader) { name = "Shared hostile contour" };
        }
        // Capture originals once, before adding any outline parts.
        foreach (var source in GetComponentsInChildren<Renderer>(true))
        {
            if (source is not MeshRenderer && source is not SkinnedMeshRenderer || source.GetComponent<TextMesh>() != null ||
                source.name == "Enemy shield" || source.name == "Frozen body shell") continue;
            var skin = source as SkinnedMeshRenderer;
            var filter = source.GetComponent<MeshFilter>();
            Mesh original = skin != null ? skin.sharedMesh : filter != null ? filter.sharedMesh : null;
            if (original == null) continue;
            bool opaque = false;
            foreach (var m in source.sharedMaterials) if (m != null && m.renderQueue < 2501) { opaque = true; break; }
            if (!opaque) continue;
            var node = new GameObject("Hostile contour"); node.transform.SetParent(source.transform,false);
            node.layer = source.gameObject.layer; node.AddComponent<EnemyOutlinePart>();
            Mesh mesh = library != null ? library.Find(original) : original;
            Renderer proxy;
            if (skin != null)
            {
                var copy = node.AddComponent<SkinnedMeshRenderer>(); copy.sharedMesh = mesh; copy.bones = skin.bones; copy.rootBone = skin.rootBone;
                copy.localBounds = skin.localBounds; copy.quality = skin.quality; copy.updateWhenOffscreen = false; proxy = copy;
            }
            else { node.AddComponent<MeshFilter>().sharedMesh = mesh; proxy = node.AddComponent<MeshRenderer>(); }
            var materials = new Material[mesh.subMeshCount]; for (int i=0;i<materials.Length;i++) materials[i] = material;
            proxy.sharedMaterials = materials; proxy.shadowCastingMode = ShadowCastingMode.Off; proxy.receiveShadows = false;
            proxy.lightProbeUsage = LightProbeUsage.Off; proxy.reflectionProbeUsage = ReflectionProbeUsage.Off;
            proxy.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            parts.Add(new Part {source=source,proxy=proxy,skin=skin,proxySkin=proxy as SkinnedMeshRenderer});
        }
    }
    void LateUpdate()
    {
        if (viewingCamera == null) viewingCamera = Camera.main;
        Visible = DiagnosticEnabled && health != null && !health.IsDead && viewingCamera != null &&
            (viewingCamera.transform.position-transform.position).sqrMagnitude <= 50*50;
        foreach (var part in parts)
        {
            if (part.proxy == null) continue;
            part.proxy.enabled = Visible && part.source != null && part.source.enabled && part.source.gameObject.activeInHierarchy;
            if (part.skin != null && part.proxySkin != null)
                for (int i=0;i<part.skin.sharedMesh.blendShapeCount;i++) part.proxySkin.SetBlendShapeWeight(i,part.skin.GetBlendShapeWeight(i));
        }
    }
    void OnDisable() { Visible=false; foreach(var part in parts)if(part.proxy!=null)part.proxy.enabled=false; }
}

// Lets existing presentation effects exclude cosmetic contour geometry.
public sealed class EnemyOutlinePart : MonoBehaviour { }
