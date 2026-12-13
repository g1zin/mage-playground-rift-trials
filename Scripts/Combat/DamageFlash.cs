using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DamageFlash : MonoBehaviour
{
    private sealed class Surface
    {
        public Renderer renderer;
        public int index;
        public Color color;
        public MaterialPropertyBlock original;
    }

    private readonly List<Surface> surfaces = new List<Surface>();
    private MaterialPropertyBlock block;
    private float until;
    public bool IsFlashing { get; private set; }
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    public void Flash(Renderer[] targets = null)
    {
        if (block == null) block = new MaterialPropertyBlock();
        if (surfaces.Count == 0)
        {
            if (targets == null) targets = GetComponentsInChildren<Renderer>();
            foreach (Renderer target in targets)
            {
                if (target == null || target is not MeshRenderer && target is not SkinnedMeshRenderer) continue;
                if (target.GetComponent<TextMesh>() != null || target.GetComponentInParent<PlayerStaffVisual>() != null) continue;
                if (target.name == "Frozen body shell" || target.GetComponentInParent<FireChargeVisual>() != null || target.GetComponentInParent<IceChargeVisual>() != null) continue;
                Material[] materials = target.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null || !materials[i].HasProperty(BaseColor)) continue;
                    var original = new MaterialPropertyBlock();
                    target.GetPropertyBlock(original, i);
                    surfaces.Add(new Surface { renderer = target, index = i, original = original,
                        color = original.HasColor(BaseColor) ? original.GetColor(BaseColor) : materials[i].GetColor(BaseColor) });
                }
            }
        }
        until = Time.time + 0.28f;
        IsFlashing = true;
        Apply();
    }

    private void Apply()
    {
        foreach (Surface surface in surfaces)
        {
            if (surface.renderer == null) continue;
            surface.renderer.GetPropertyBlock(block, surface.index);
            block.SetColor(BaseColor, new Color(1f, 0.035f, 0.02f, surface.color.a));
            surface.renderer.SetPropertyBlock(block, surface.index);
        }
    }

    private void LateUpdate()
    {
        if (!IsFlashing) return;
        if (Time.time < until) Apply();
        else Restore();
    }

    private void Restore()
    {
        foreach (Surface surface in surfaces)
            if (surface.renderer != null) surface.renderer.SetPropertyBlock(surface.original, surface.index);
        IsFlashing = false;
        surfaces.Clear();
    }

    private void OnDisable() => Restore();
}
