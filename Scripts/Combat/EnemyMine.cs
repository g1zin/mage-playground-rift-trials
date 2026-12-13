using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class EnemyMine : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float flightDuration = 0.8f;
    [SerializeField, Min(0f)] private float arcHeight = 2f;
    [SerializeField, Min(0.1f)] private float tickInterval = 1f;
    [SerializeField, Min(0.1f)] private float explosionRadius = 3f;
    [SerializeField] private Transform visual;
    [SerializeField] private Renderer indicator;
    [SerializeField] private LineRenderer warningRing;
    [SerializeField] private TextMesh countdown;
    private Transform owner;
    private Vector3 start, target, visualScale;
    private float launchedAt, landedAt;
    private bool launched, armed, detonated;
    private MaterialPropertyBlock properties;
    private Collider[] blastOverlaps = new Collider[32];
    private readonly HashSet<PlayerCombatHealth> blastPlayers = new HashSet<PlayerCombatHealth>();
    private readonly HashSet<SummonedStoneWall> blastWalls = new HashSet<SummonedStoneWall>();
    public bool IsArmed => armed;
    public bool HasExploded => detonated;
    public Vector3 TargetPosition => target;
    public int CompletedTicks => armed ? Mathf.Clamp(Mathf.FloorToInt((Time.time - landedAt) / tickInterval), 0, 2) : 0;

    private void Awake()
    {
        properties = new MaterialPropertyBlock();
        if (visual != null) visualScale = visual.localScale;
        if (warningRing != null) warningRing.enabled = false;
        if (countdown != null) countdown.gameObject.SetActive(false);
    }

    public void Launch(Transform thrower, Vector3 playerPosition)
    {
        if (launched || armed || detonated) return;
        owner = thrower;
        start = transform.position;
        target = playerPosition;
        // Aim at terrain beneath the captured player position, ignoring actors.
        float nearest = float.PositiveInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(playerPosition + Vector3.up * 2f, Vector3.down, 30f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (IsTerrain(hit.collider) && hit.distance < nearest)
            { nearest = hit.distance; target = hit.point + Vector3.up * 0.16f; }
        launchedAt = Time.time;
        launched = true;
    }

    private bool IsTerrain(Collider shape) => CombatPhysics.IsSolid(shape, owner) &&
        shape.GetComponentInParent<PlayerCombatHealth>() == null && shape.GetComponentInParent<EnemyHealth>() == null;

    private bool IsContactTarget(Collider shape)
    {
        if (owner != null && shape.transform.IsChildOf(owner)) return false;
        var player = shape.GetComponentInParent<PlayerCombatHealth>();
        if (player != null) return player.isActiveAndEnabled && !player.IsDead;
        var enemy = shape.GetComponentInParent<EnemyHealth>();
        var wall = shape.GetComponentInParent<SummonedStoneWall>();
        return enemy != null && enemy.isActiveAndEnabled && !enemy.IsDead || wall != null && wall.IsAlive;
    }

    private void Update()
    {
        if (PlayerPauseMenu.BlocksGameplay || Time.deltaTime <= 0f) return;
        if (detonated) return;
        if (launched || armed)
            foreach (Collider shape in Physics.OverlapSphere(transform.position, armed ? 0.3f : 0.16f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (IsContactTarget(shape)) { Detonate(); return; }
        if (launched && !armed)
        {
            float progress = Mathf.Clamp01((Time.time - launchedAt) / flightDuration);
            Vector3 next = Vector3.Lerp(start, target, progress) + Vector3.up * (4f * arcHeight * progress * (1f - progress));
            Vector3 step = next - transform.position;
            float distance = step.magnitude;
            float nearest = distance;
            bool collision = false;
            bool playerContact = false;
            if (distance > 0.0001f)
                foreach (RaycastHit hit in Physics.SphereCastAll(transform.position, 0.16f, step.normalized,
                    distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if ((IsTerrain(hit.collider) || IsContactTarget(hit.collider)) && hit.distance <= nearest)
                    { nearest = hit.distance; collision = true; playerContact = IsContactTarget(hit.collider); }
            transform.position = collision ? transform.position + step.normalized * nearest : next;
            if (playerContact) { Detonate(); return; }
            if (visual != null) visual.localRotation = Quaternion.Euler(progress * 540f, 0f, progress * 360f);
            if (collision || progress >= 1f) Arm();
        }
        if (!armed) return;
        float elapsed = Time.time - landedAt;
        if (elapsed >= tickInterval * 2f) { Detonate(); return; }
        AnimateWarning(elapsed);
    }

    private void Arm()
    {
        armed = true;
        landedAt = Time.time;
        if (visual != null) visual.localRotation = Quaternion.identity;
        if (warningRing != null)
        {
            warningRing.enabled = true;
            for (int i = 0; i < warningRing.positionCount; i++)
            {
                float angle = i * Mathf.PI * 2f / warningRing.positionCount;
                // Keep the danger boundary above dense grass without adding grass colliders.
                warningRing.SetPosition(i, new Vector3(Mathf.Cos(angle) * explosionRadius, 0.7f, Mathf.Sin(angle) * explosionRadius));
            }
        }
        if (countdown != null) countdown.gameObject.SetActive(true);
        AnimateWarning(0f);
    }

    private int audibleTick = -1;
    private void AnimateWarning(float elapsed)
    {
        if (CompletedTicks != audibleTick) { audibleTick = CompletedTicks; MageAudio.Play(MageSound.MineTick, transform.position); }
        float phase = Mathf.Repeat(elapsed / tickInterval, 1f);
        float pulse = Mathf.Pow(1f - phase, 3f);
        Color color = CompletedTicks == 0 ? new Color(1f, 0.4f, 0.02f) : new Color(1f, 0.04f, 0.01f);
        if (visual != null) visual.localScale = visualScale * (1f + pulse * 0.25f);
        if (indicator != null)
        {
            properties.SetColor("_BaseColor", color);
            properties.SetColor("_EmissionColor", color * (1f + pulse * 5f));
            indicator.SetPropertyBlock(properties);
        }
        if (warningRing != null)
        {
            properties.SetColor("_BaseColor", color);
            properties.SetColor("_EmissionColor", color * (1f + pulse));
            warningRing.SetPropertyBlock(properties);
            warningRing.startColor = warningRing.endColor = color;
            warningRing.widthMultiplier = 0.035f + pulse * 0.055f;
        }
        if (countdown != null)
        {
            countdown.text = (2 - CompletedTicks).ToString();
            countdown.color = color;
            Camera camera = Camera.main;
            if (camera != null) countdown.transform.rotation = camera.transform.rotation;
        }
    }

    private void Detonate()
    {
        if (detonated) return;
        detonated = true;
        blastPlayers.Clear(); blastWalls.Clear();
        int count = SkillPhysics.Overlap(transform.position, explosionRadius, ref blastOverlaps);
        for (int i = 0; i < count; i++)
        {
            Collider shape = blastOverlaps[i];
            var wall = shape.GetComponentInParent<SummonedStoneWall>();
            if (wall != null && wall.IsAlive && Vector3.Distance(transform.position,wall.Bounds.ClosestPoint(transform.position)) <= explosionRadius &&
                CombatPhysics.Visible(transform.position,wall.DamagePoint,transform,wall.transform)) blastWalls.Add(wall);
            var player = shape.GetComponentInParent<PlayerCombatHealth>();
            if (player == null || blastPlayers.Contains(player) ||
                Vector3.Distance(transform.position, player.transform.position) > explosionRadius ||
                !CombatPhysics.Visible(transform.position, player.transform.position, transform, player.transform)) continue;
            blastPlayers.Add(player);
        }
        // Resolve all visibility before breaking cover: the wall absorbs this blast.
        foreach (var player in blastPlayers) player.TakeHit();
        foreach (var wall in blastWalls) wall.ReceiveHit(SummonHitType.Mine);
        MageAudio.Play(MageSound.FireImpact, transform.position);
        CombatBurst.Spawn(transform.position, new Color(1f, 0.25f, 0.02f), explosionRadius, 0.35f, 10);
        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.02f);
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
}
