using UnityEngine;

[DisallowMultipleComponent]
public sealed class EnemyShield : MonoBehaviour
{
    [SerializeField] private Material shieldMaterial;
    [SerializeField, Min(1)] private int maximumHits = 2;
    private int hits = 2;
    private Transform sphere;
    private Renderer visual;
    private MaterialPropertyBlock properties;
    private float pulseUntil;
    private static Material material;
    private Vector3 fittedCenter = Vector3.up * 0.6f;
    private Vector3 fittedSize = Vector3.one * 2.25f;
    private Renderer[] fittedBodies;
    public bool IsActive => hits > 0;
    public int RemainingHits => hits;
    public int MaximumHits => maximumHits;

    private void Awake()
    {
        hits = Mathf.Max(1, maximumHits);
        GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shell.name = "Enemy shield";
        shell.transform.SetParent(transform, false);
        shell.transform.localPosition = Vector3.up * 0.6f;
        Collider shape = shell.GetComponent<Collider>();
        shape.enabled = false;
        Destroy(shape);
        sphere = shell.transform;
        visual = shell.GetComponent<Renderer>();
        if (shieldMaterial == null && material == null) material = new Material(Shader.Find("Combat/Shield"));
        visual.sharedMaterial = shieldMaterial != null ? shieldMaterial : material;
        visual.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        properties = new MaterialPropertyBlock();
        var model = GetComponentInChildren<EnemyModelAnimator>();
        if (model != null) fittedBodies = model.GetComponentsInChildren<Renderer>();
        FitImportedModel();
    }

    private void FitImportedModel()
    {
        if (fittedBodies == null) return;
        bool found = false;
        Bounds bounds = default;
        foreach (var body in fittedBodies)
        {
            if (body == null) continue;
            if (body is not MeshRenderer && body is not SkinnedMeshRenderer) continue;
            var local = body.localBounds;
            // Skinned bounds are relative to the root bone, which may be animated.
            Transform space = body is SkinnedMeshRenderer skinned && skinned.rootBone != null
                ? skinned.rootBone : body.transform;
            for (int i = 0; i < 8; i++)
            {
                var corner = local.center + Vector3.Scale(local.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var point = transform.InverseTransformPoint(space.TransformPoint(corner));
                if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                else bounds.Encapsulate(point);
            }
        }
        if (!found) return;
        fittedCenter = bounds.center;
        // An ellipsoid encloses the model without relying on the actor's old scale.
        fittedSize = bounds.size * 1.15f + Vector3.one * (0.2f / Mathf.Max(0.01f, transform.lossyScale.x));
        sphere.localPosition = fittedCenter;
        sphere.localScale = fittedSize;
    }

    public bool Absorb(bool explosion = false)
    {
        if (!IsActive) return false;
        hits = explosion ? 0 : hits - 1;
        pulseUntil = Time.time + 0.2f;
        if (!IsActive)
        {
            visual.enabled = false;
            CombatBurst.Spawn(transform.TransformPoint(fittedCenter), Color.cyan, 1.3f * transform.lossyScale.x, 0.3f, 5);
        }
        return true;
    }

    private void LateUpdate()
    {
        if (!IsActive) return;
        FitImportedModel();
        sphere.localScale = fittedSize * (1 + Mathf.Sin(Time.time * 3f) * 0.018f);
        properties.SetFloat("_Pulse", Time.time < pulseUntil ? 1f : 0f);
        visual.SetPropertyBlock(properties);
    }
}
