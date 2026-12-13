using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class SpectralDecoy : MonoBehaviour
{
    private Transform owner;
    private float expires;
    private readonly System.Collections.Generic.List<Mesh> baked = new System.Collections.Generic.List<Mesh>();
    public static SpectralDecoy Spawn(Transform owner, float duration)
    {
        var root = new GameObject("Clone arcano");
        SceneManager.MoveGameObjectToScene(root, owner.gameObject.scene);
        root.transform.SetPositionAndRotation(owner.position, owner.rotation);
        var decoy = root.AddComponent<SpectralDecoy>(); decoy.owner = owner; decoy.expires = Time.time + duration;
        // Bake only visible renderers; never copy controllers, scripts, cameras or input.
        foreach (var source in owner.GetComponentsInChildren<Renderer>())
        {
            if (!source.enabled || !source.gameObject.activeInHierarchy) continue;
            Mesh mesh = null;
            if (source is SkinnedMeshRenderer skin)
            { mesh = new Mesh(); skin.BakeMesh(mesh); decoy.baked.Add(mesh); }
            else if (source is MeshRenderer) mesh = source.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh == null) continue;
            var part = new GameObject("Arcane silhouette"); part.transform.SetParent(root.transform, false);
            part.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            part.transform.localScale = source.transform.lossyScale;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            var materials = new Material[mesh.subMeshCount];
            for (int i = 0; i < materials.Length; i++) materials[i] = CombatDesignVisuals.Material;
            renderer.sharedMaterials = materials;
            var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", new Color(0.5f, 0.25f, 1)); renderer.SetPropertyBlock(block);
        }
        foreach (var shape in Physics.OverlapSphere(owner.position, 12, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            var brain = shape.GetComponentInParent<CombatEnemyBrain>();
            if (brain != null && CombatPhysics.Visible(brain.transform.position + Vector3.up, root.transform.position + Vector3.up, brain.transform, owner))
                brain.Distract(root.transform);
        }
        return decoy;
    }
    private void Update()
    {
        if (owner == null || owner.GetComponent<PlayerCombatHealth>()?.IsDead == true || Time.time >= expires) Destroy(gameObject);
    }
    private void OnDestroy()
    {
        foreach (var mesh in baked) Destroy(mesh);
        if (gameObject.scene.isLoaded) CombatBurst.Spawn(transform.position + Vector3.up, new Color(0.6f, 0.3f, 1), 0.8f, 0.3f, 4, false);
    }
}
