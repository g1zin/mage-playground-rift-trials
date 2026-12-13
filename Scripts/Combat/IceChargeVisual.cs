using UnityEngine;
using UnityEngine.Rendering;

// Three reusable crystal meshes; held spikes have no gameplay colliders or trails.
public sealed class IceChargeVisual : MonoBehaviour
{
    private Transform[] spikes;
    public void Initialize(IceProjectile prefab)
    {
        spikes = new Transform[3];
        var source = prefab.GetComponent<MeshFilter>();
        var material = prefab.GetComponent<MeshRenderer>().sharedMaterial;
        for (int i = 0; i < 3; i++)
        {
            var node = new GameObject("Gathered ice spike " + (i + 1));
            node.transform.SetParent(transform, false);
            spikes[i] = node.transform;
            node.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            var renderer = node.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            node.SetActive(false);
        }
    }

    public void Refresh(PlayerSpellCaster caster, int count, float elapsed, float interval)
    {
        for (int i = 0; i < 3; i++)
        {
            spikes[i].gameObject.SetActive(i < count);
            if (i >= count) continue;
            Vector3 position = caster.IceSpikeOrigin(i);
            Vector3 direction = caster.AimPoint - position;
            spikes[i].SetPositionAndRotation(position, Quaternion.LookRotation(direction.sqrMagnitude > 0.001f ? direction : caster.transform.forward));
            float emerge = Mathf.SmoothStep(0.08f, 1f, Mathf.Clamp01((elapsed - i * interval) / 0.18f));
            spikes[i].localScale = Vector3.one * emerge;
        }
    }
}
