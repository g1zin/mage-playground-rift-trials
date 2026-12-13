using UnityEngine;

[DisallowMultipleComponent]
public sealed class ExplosiveBarrel : MonoBehaviour, IProjectileHitReceiver, IFireDamageReceiver
{
    [SerializeField, Min(0.1f)] private float explosionRadius = 5f;
    [SerializeField, Min(1f)] private float fuseSeconds = 1f;
    private bool exploded, armed;
    private float explodeAt;
    private Renderer[] renderers;
    private MaterialPropertyBlock properties;
    public bool HasExploded => exploded;
    public bool IsArmed => armed;
    public float ExplosionRadius => explosionRadius;
    public Vector3 Origin => transform.position + Vector3.up * 0.8f;
    private void Awake()
    { renderers = GetComponentsInChildren<Renderer>(); properties = new MaterialPropertyBlock(); }
    public void ReceiveFireDamage(FireDamage damage) { ReceiveProjectileHit(); }
    public void ReceiveProjectileHit()
    {
        if (exploded || armed || !isActiveAndEnabled) return;
        armed = true;
        explodeAt = Time.time + Mathf.Max(1f, fuseSeconds);
    }
    private void Update()
    {
        if (!armed || exploded) return;
        properties.SetColor("_EmissionColor", new Color(1f, 0.18f, 0f) * (1.5f + Mathf.Sin(Time.time * 20f)));
        foreach (Renderer visual in renderers) if (visual != null) visual.SetPropertyBlock(properties);
        if (Time.time >= explodeAt) ExplosionDispatcher.Trigger(this);
    }
    internal bool Reserve()
    {
        if (exploded || !isActiveAndEnabled) return false;
        exploded = true;
        return true;
    }
    internal void Detonate()
    {
        foreach (Collider shape in GetComponentsInChildren<Collider>()) shape.enabled = false;
        CombatBurst.Spawn(Origin, new Color(1f, 0.4f, 0.05f), explosionRadius, 0.65f, 10);
        Destroy(gameObject);
    }
    private void OnDrawGizmosSelected()
    { Gizmos.color = new Color(1f, 0.45f, 0.05f, 0.7f); Gizmos.DrawWireSphere(Origin, explosionRadius); }
}
