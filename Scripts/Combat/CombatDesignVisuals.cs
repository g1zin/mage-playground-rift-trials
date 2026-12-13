using UnityEngine;

// Shared unlit material: no dynamic lights or gameplay colliders.
public static class CombatDesignVisuals
{
    private static Material material;
    public static Material Material
    {
        get
        {
            if (material == null) material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            return material;
        }
    }
    public static void Tint(Renderer renderer, Color color)
    {
        renderer.sharedMaterial = Material;
        var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", color); renderer.SetPropertyBlock(block);
    }
    public static Transform Shape(Transform parent, PrimitiveType type, Color color, Vector3 scale)
    {
        var node = GameObject.CreatePrimitive(type);
        node.GetComponent<Collider>().enabled = false;
        Object.Destroy(node.GetComponent<Collider>());
        node.transform.SetParent(parent, false); node.transform.localScale = scale;
        Tint(node.GetComponent<Renderer>(), color);
        return node.transform;
    }
    public static LineRenderer Line(Transform parent, Color color, float width)
    {
        var node = new GameObject("Combat trace"); node.transform.SetParent(parent, false);
        var line = node.AddComponent<LineRenderer>(); line.useWorldSpace = true; line.positionCount = 2;
        line.widthMultiplier = width; line.sharedMaterial = Material; Tint(line, color);
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false; return line;
    }
}
