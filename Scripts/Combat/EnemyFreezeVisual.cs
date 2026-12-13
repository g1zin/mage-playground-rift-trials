using UnityEngine;
using UnityEngine.Rendering;

// A reusable translucent frost shell; preserves the enemy's materials and hit flash.
[DefaultExecutionOrder(60)]
public sealed class EnemyFreezeVisual : MonoBehaviour
{
    private static Material material;
    private EnemyControlStatus status;
    private GameObject shell;

    public void Show(EnemyControlStatus source)
    {
        status = source;
        if (shell == null)
        {
            var renderers = GetComponentsInChildren<Renderer>();
            var bounds = new Bounds(transform.position + Vector3.up * 0.6f, Vector3.one);
            bool found = false;
            foreach (var renderer in renderers)
            {
                if (renderer.GetComponent<TextMesh>() != null || renderer.name == "Enemy shield" || !renderer.enabled) continue;
                if (!found) { bounds = renderer.bounds; found = true; } else bounds.Encapsulate(renderer.bounds);
            }
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                material.name = "Shared frost shell";
                material.SetColor("_BaseColor", new Color(0.35f, 0.85f, 1f, 0.22f));
                material.SetFloat("_Surface", 1);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = 3000;
            }
            shell = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shell.name = "Frozen body shell";
            var collider = shell.GetComponent<Collider>(); collider.enabled = false; Destroy(collider);
            shell.transform.position = bounds.center;
            shell.transform.localScale = bounds.size + Vector3.one * 0.12f;
            shell.transform.SetParent(transform, true);
            var mesh = shell.GetComponent<MeshRenderer>(); mesh.sharedMaterial = material;
            mesh.shadowCastingMode = ShadowCastingMode.Off; mesh.receiveShadows = false;
            var outline = shell.AddComponent<LineRenderer>();
            outline.sharedMaterial = material; outline.useWorldSpace = false; outline.widthMultiplier = 0.035f;
            outline.startColor = outline.endColor = new Color(0.4f, 0.9f, 1f, 1);
            outline.shadowCastingMode = ShadowCastingMode.Off; outline.receiveShadows = false;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", new Color(0.4f, 0.9f, 1f, 0.9f));
            outline.SetPropertyBlock(properties);
            int[] edges = {0,1,3,2,0,4,5,1,5,7,3,7,6,2,6,4};
            var points = new Vector3[edges.Length];
            for (int i = 0; i < edges.Length; i++) points[i] = new Vector3((edges[i]&1)==0 ? -0.5f : 0.5f,(edges[i]&2)==0 ? -0.5f : 0.5f,(edges[i]&4)==0 ? -0.5f : 0.5f);
            outline.positionCount = points.Length; outline.SetPositions(points);
        }
        shell.SetActive(true);
    }

    private void LateUpdate() { if (shell != null) shell.SetActive(status != null && status.IsFrozen); }
    private void OnDisable() { if (shell != null) shell.SetActive(false); }
}
