using UnityEngine;
using UnityEngine.Rendering;

// One reusable cosmetic effect per mage; no particles, colliders or lights.
[DefaultExecutionOrder(50)]
public sealed class FireChargeVisual : MonoBehaviour
{
    private static Material material;
    private static Mesh sphere, emberMesh;
    private PlayerSpellCaster caster;
    private FireProjectile projectile;
    private Transform core, halo;
    private Transform[] embers;
    private MaterialPropertyBlock properties;
    public Vector3 Position => caster != null ? caster.FireballOrigin : transform.position;
    public static float HeldDiameter(float charge) => Mathf.Lerp(0.32f, 0.8f, Mathf.Clamp01(charge));

    public void Initialize(PlayerSpellCaster source)
    {
        caster = source;
        Build();
    }

    public void InitializeProjectile(FireProjectile source)
    {
        projectile = source;
        Build();
    }

    private void Build()
    {
        properties = new MaterialPropertyBlock();
        embers = new Transform[6];
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.name = "Fireball charge glow (shared)";
            material.SetFloat("_Surface", 1);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = 3000;
        }
        if (sphere == null)
        {
            var primitive = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere = primitive.GetComponent<MeshFilter>().sharedMesh;
            primitive.SetActive(false);
            Destroy(primitive);
        }
        if (emberMesh == null)
        {
            var primitive = GameObject.CreatePrimitive(PrimitiveType.Cube);
            emberMesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            primitive.SetActive(false);
            Destroy(primitive);
        }
        core = Make("Hot fire core", new Color(1f, 0.65f, 0.08f, 0.95f));
        halo = Make("Orange flame halo", new Color(1f, 0.16f, 0.01f, 0.18f));
        for (int i = 0; i < embers.Length; i++) embers[i] = Make("Orbiting ember", new Color(1f, 0.45f, 0.025f, 0.8f), true);
        LateUpdate();
    }

    private Transform Make(string label, Color color, bool ember = false)
    {
        var node = new GameObject(label);
        node.transform.SetParent(transform, false);
        node.AddComponent<MeshFilter>().sharedMesh = ember ? emberMesh : sphere;
        var renderer = node.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        properties.SetColor("_BaseColor", color);
        renderer.SetPropertyBlock(properties);
        return node.transform;
    }

    private void LateUpdate()
    {
        if (core == null) return;
        if (caster != null) transform.position = Position;
        float charge = caster != null ? caster.ChargeFraction : projectile != null ? projectile.ChargeFraction : 0;
        // Flying orb inherits size and falloff from the projectile parent.
        float diameter = caster != null ? HeldDiameter(charge) : 1f;
        float flicker = 1f + Mathf.Sin(Time.time * 24) * 0.04f;
        core.localScale = Vector3.one * diameter * 0.8f * flicker;
        halo.localScale = Vector3.one * diameter * 1.25f / flicker;
        for (int i = 0; i < embers.Length; i++)
        {
            float angle = Time.time * (3f + charge * 4f) + i * Mathf.PI * 2 / embers.Length;
            embers[i].localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle * 1.6f) * 0.45f, Mathf.Sin(angle)) * diameter * 0.62f;
            embers[i].localScale = Vector3.one * (0.045f + charge * 0.03f);
        }
    }
}
