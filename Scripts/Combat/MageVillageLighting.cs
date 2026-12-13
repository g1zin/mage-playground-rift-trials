using System;
using UnityEngine;

// Authored, scene-local presentation bindings. Shared source materials are never changed.
public sealed class MageVillageLighting : MonoBehaviour
{
    [Serializable] public sealed class Binding
    {
        public MeshRenderer renderer;
        public Material[] day, night;
    }
    public Binding[] bindings = Array.Empty<Binding>();
    public Vector3[] mushroomPoints = Array.Empty<Vector3>();
    public Vector3[] warmPoints = Array.Empty<Vector3>();
    public const int LightLimit = 4;
    readonly Light[] lights = new Light[LightLimit];
    public bool NightActive { get; private set; }
    public int EnabledLightCount { get; private set; }

    public void SetNight(bool value)
    {
        NightActive = value;
        foreach (var binding in bindings)
            if (binding.renderer != null) binding.renderer.sharedMaterials = value ? binding.night : binding.day;
        if (value && lights[0] == null)
            for (int i = 0; i < lights.Length; i++)
            {
                var node = new GameObject(i < 2 ? "Pooled mushroom glow" : "Pooled village lantern");
                node.transform.SetParent(transform, false);
                var light = node.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.range = i < 2 ? 2.8f : 6;
                light.intensity = i < 2 ? .65f : 2.4f;
                light.color = i < 2 ? new Color(.65f, .88f, .55f) : new Color(1, .65f, .28f);
                light.enabled = false;
                lights[i] = light;
            }
        EnabledLightCount = 0;
        foreach (var light in lights) if (light != null) light.enabled = false;
    }

    public void Refresh(Transform player)
    {
        EnabledLightCount = 0;
        if (!NightActive || player == null) return;
        RefreshPair(mushroomPoints, player.position, 0, 13);
        RefreshPair(warmPoints, player.position, 2, 24);
    }

    void RefreshPair(Vector3[] points, Vector3 player, int offset, float radius)
    {
        int first = -1, second = -1;
        float a = radius * radius, b = a;
        for (int i = 0; i < points.Length; i++)
        {
            float d = (points[i] - player).sqrMagnitude;
            if (d < a) { second = first; b = a; first = i; a = d; }
            else if (d < b) { second = i; b = d; }
        }
        Apply(offset, first); Apply(offset + 1, second);
        void Apply(int index, int point)
        {
            lights[index].enabled = point >= 0;
            if (point < 0) return;
            lights[index].transform.position = points[point];
            EnabledLightCount++;
        }
    }

    void OnDisable() { SetNight(false); }
}
