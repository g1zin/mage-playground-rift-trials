using UnityEngine;

// Lightweight, collider-free flash, expanding shell, and ballistic sparks.
public sealed class CombatBurst : MonoBehaviour
{
    private static Material sharedMaterial;
    private static int activeCount;
    private Transform shell;
    private Transform[] sparks;
    private Vector3[] velocities;
    private Light flash;
    private float age;
    private float duration;
    private float radius;
    private Color tint;
    private MaterialPropertyBlock properties;

    public static void Spawn(Vector3 position, Color color, float radius, float duration, int sparkCount, bool illuminate = true)
    {
        if (MageVfxResources.IsGameplay(UnityEngine.SceneManagement.SceneManager.GetActiveScene()))
        { MageCombatVfx.Spawn(position,color,radius,duration,sparkCount); return; }
        if (activeCount >= 12) return;
        GameObject root = new GameObject("Combat burst");
        root.transform.position = position;
        CombatBurst effect = root.AddComponent<CombatBurst>();
        activeCount++;
        effect.tint = color;
        effect.radius = radius;
        effect.duration = duration;
        effect.properties = new MaterialPropertyBlock();
        if (sharedMaterial == null)
        {
            sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            sharedMaterial.name = "Combat burst (runtime)";
            sharedMaterial.SetFloat("_Surface", 1f);
            sharedMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            sharedMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            sharedMaterial.SetFloat("_ZWrite", 0);
            sharedMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            sharedMaterial.renderQueue = 3000;
        }
        effect.shell = effect.MakeVisual(PrimitiveType.Sphere, "Expanding flash", Vector3.one * 0.1f);
        effect.sparks = new Transform[sparkCount];
        effect.velocities = new Vector3[sparkCount];
        for (int i = 0; i < sparkCount; i++)
        {
            effect.sparks[i] = effect.MakeVisual(PrimitiveType.Cube, "Spark", Vector3.one * 0.12f);
            effect.velocities[i] = (Random.onUnitSphere + Vector3.up * 0.7f) * radius * 2f;
        }
        effect.flash = root.AddComponent<Light>();
        effect.flash.color = color;
        effect.flash.range = radius * 2f;
        effect.flash.intensity = illuminate ? 5f : 0f;
        effect.flash.enabled = illuminate;
    }

    private void OnDestroy() { activeCount = Mathf.Max(0, activeCount - 1); }

    private Transform MakeVisual(PrimitiveType type, string label, Vector3 scale)
    {
        GameObject visual = GameObject.CreatePrimitive(type);
        visual.name = label;
        visual.transform.SetParent(transform, false);
        visual.transform.localScale = scale;
        Collider collider = visual.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        visual.GetComponent<Renderer>().sharedMaterial = sharedMaterial;
        return visual.transform;
    }

    private void Update()
    {
        age += Time.deltaTime;
        float progress = Mathf.Clamp01(age / duration);
        shell.localScale = Vector3.one * Mathf.Lerp(0.1f, radius * 2f, progress);
        properties.SetColor("_BaseColor", new Color(tint.r, tint.g, tint.b, (1f - progress) * 0.35f));
        shell.GetComponent<Renderer>().SetPropertyBlock(properties);
        flash.intensity = 5f * (1f - progress);
        for (int i = 0; i < sparks.Length; i++)
        {
            sparks[i].localPosition = velocities[i] * age + Vector3.down * (5f * age * age);
            sparks[i].Rotate(new Vector3(170f, 240f, 110f) * Time.deltaTime);
            sparks[i].localScale = Vector3.one * Mathf.Lerp(0.12f, 0f, progress);
        }
        if (age >= duration) Destroy(gameObject);
    }
}
