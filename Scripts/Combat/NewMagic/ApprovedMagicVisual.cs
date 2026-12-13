using UnityEngine;
using UnityEngine.SceneManagement;
using VFXLab;

// Promoted laboratory art, driven by authoritative gameplay actors and impacts.
// The laboratory's timed SkillVFXEffect/FireballVFXController are never installed.
[DefaultExecutionOrder(90)]
public sealed class ApprovedMagicVisual : MonoBehaviour
{
    [HideInInspector] public int spell;
    [HideInInspector] public Transform[] bodies = System.Array.Empty<Transform>();
    [HideInInspector] public LineRenderer[] lines = System.Array.Empty<LineRenderer>();
    [HideInInspector] public ParticleSystem burst, aura;
    [HideInInspector] public ExperimentalSpellVFX experimental;
    private float started, expires, radius = 1;
    private bool impact, manual, burning;
    private Vector3 from, to;
    private PlayerSpellCaster channelCaster;
    private Vector3 channelAim;
    private Vector3[] baseScales;
    public Transform DragonHead => GetComponentInChildren<OrientalDragonPose>(true)?.head;

    public static ApprovedMagicVisual Create(string name, Transform owner)
    {
        var prefab = Resources.Load<ApprovedMagicVisual>("MageSkills/Visuals/" + name);
        if (prefab == null) return null;
        var result = Instantiate(prefab);
        SceneManager.MoveGameObjectToScene(result.gameObject, owner.gameObject.scene);
        result.started = Time.time;
        result.baseScales = new Vector3[result.bodies.Length];
        for (int i = 0; i < result.bodies.Length; i++) { result.baseScales[i] = result.bodies[i].localScale; result.bodies[i].gameObject.SetActive(false); }
        foreach (var line in result.lines) line.enabled = false;
        MageSpellReadability.Apply(result,name);
        return result;
    }
    public static ApprovedMagicVisual Attach(string name, Transform actor, float size = 1)
    {
        var existing = actor.GetComponentInChildren<ApprovedMagicVisual>(true);
        if (existing != null)
        {
            existing.started = Time.time;
            foreach (var p in existing.GetComponentsInChildren<ParticleSystem>(true)) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (var trail in existing.GetComponentsInChildren<TrailRenderer>(true)) trail.Clear();
            existing.PlayParticles(); return existing;
        }
        var visual = Create(name, actor);
        if (visual == null) return null;
        // Remove only the old presentation, retaining every gameplay component/collider.
        foreach (var renderer in actor.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
        visual.transform.SetParent(actor, false); visual.transform.localScale = Vector3.one * size;
        if (visual.bodies.Length > 0)
        {
            visual.bodies[0].gameObject.SetActive(true);
            visual.bodies[0].localPosition = Vector3.zero;
            visual.bodies[0].localRotation = Quaternion.identity;
        }
        visual.PlayParticles();
        return visual;
    }
    public static void Impact(string name, Transform owner, Vector3 point, float size = 1)
    {
        var visual = Create(name, owner); if (visual == null) return;
        visual.impact = true; visual.expires = Time.time + 1.5f;
        visual.transform.position = point; visual.transform.localScale = Vector3.one * size;
        if (visual.burst != null) { visual.burst.transform.position = point; visual.burst.Play(); visual.burst.Emit(35); }
        if (name == "FireballImpact") visual.PlayParticles();
    }
    public static void Blink(Transform owner, Vector3 origin, Vector3 destination)
    {
        var visual = Create("SpectralStep", owner); if (visual == null) return;
        visual.impact = true; visual.expires = Time.time + .8f; visual.from = origin; visual.to = destination;
        visual.transform.position = origin; if (visual.burst != null) { visual.burst.Play(); visual.burst.Emit(25); }
    }
    public void BindShield(PlayerMagicShield source)
    {
        manual = true;
        gameObject.AddComponent<MageShieldBarrierVisual>().Initialize(this, source);
    }
    public static Material SurfaceMaterial(string name)
    {
        var prefab = Resources.Load<ApprovedMagicVisual>("MageSkills/Visuals/" + name);
        return prefab != null && prefab.bodies.Length > 0 ? prefab.bodies[0].GetComponentInChildren<Renderer>()?.sharedMaterial : null;
    }
    public static void StyleBeam(LineRenderer line, int index)
        => StyleLine("ArcaneRupture", line, index);
    public static void StyleLine(string name, LineRenderer line, int index)
    {
        var prefab = Resources.Load<ApprovedMagicVisual>("MageSkills/Visuals/" + name);
        if (prefab != null && prefab.lines.Length > 0) line.sharedMaterial = prefab.lines[index % prefab.lines.Length].sharedMaterial;
    }
    public static ApprovedMagicVisual Channel(string name, Transform parent, PlayerSpellCaster caster)
    {
        var visual = Create(name, parent); if (visual == null) return null;
        visual.transform.SetParent(parent, false); visual.channelCaster = caster;
        visual.PlayParticles(); return visual;
    }
    public void RefreshChannel(Vector3 point) => channelAim = point;
    public static ApprovedMagicVisual BurningField(Transform owner, Vector3 point, float size, float duration)
    {
        var visual = Create("MeteorCataclysm", owner); if (visual == null) return null;
        visual.burning = true; visual.radius = size; visual.expires = Time.time + duration;
        visual.transform.position = point;
        if (visual.aura != null) { var shape = visual.aura.shape; shape.radius = size * .9f; visual.aura.Play(); }
        return visual;
    }
    public void BeginNew(Vector3 origin, Vector3 target, Vector3 ground, float power)
    { manual = true; experimental.Begin(origin, target, ground, power); }
    public void DrawNew(float age) => experimental.Animate(age);
    public void ChainGeometry(Vector3 origin, Vector3[] targets, float age)
    {
        if (burst != null) burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        for (int i = 0; i < lines.Length; i++)
        {
            int hop = i / 2; var line = lines[i];
            line.enabled = hop < targets.Length && age >= .45f + hop * .4f && age < 3.7f;
            if (!line.enabled) continue;
            Vector3 a = hop == 0 ? origin : targets[hop - 1], b = targets[hop];
            for (int j = 0; j < line.positionCount; j++)
            {
                float f = j / (float)(line.positionCount - 1);
                line.SetPosition(j, Vector3.Lerp(a, b, f) + Vector3.up * Mathf.Sin(j * 13f + age * 40) * .12f * Mathf.Sin(f * Mathf.PI));
            }
        }
    }
    private void PlayParticles() { foreach (var p in GetComponentsInChildren<ParticleSystem>(true)) if (p.gameObject.activeInHierarchy) p.Play(); }
    private void LateUpdate()
    {
        if (manual) return;
        float age = Time.time - started;
        if (channelCaster != null)
        {
            Vector3 origin = channelCaster.SpellOrigin != null ? channelCaster.SpellOrigin.position : channelCaster.transform.position + Vector3.up;
            if (aura != null) aura.transform.position = origin;
            int offset = Mathf.Max(0, lines.Length - 2);
            if (lines.Length >= 2)
            {
                Circle(lines[offset], origin, .7f, false);
                Circle(lines[offset + 1], channelAim, .55f, false);
            }
            return;
        }
        if (burning)
        {
            if (aura != null) aura.transform.position = transform.position;
            if (lines.Length > 0) Circle(lines[0], transform.position + Vector3.up * .03f, radius, true);
            if (Time.time >= expires) Destroy(gameObject);
            return;
        }
        if (impact)
        {
            if (spell == (int)LabSpell.SpectralStep && lines.Length > 0)
            {
                lines[0].enabled = true; lines[0].positionCount = 2; lines[0].SetPosition(0, from); lines[0].SetPosition(1, to);
                lines[0].widthMultiplier = Mathf.Max(.01f, (.8f - age) * .4f);
            }
            else if (lines.Length > 0) Circle(lines[lines.Length - 1], transform.position, .2f + age * 2, false);
            foreach (var light in GetComponentsInChildren<Light>()) light.intensity = Mathf.Max(0, 8 * (1 - age / .35f));
            if (Time.time >= expires) Destroy(gameObject);
            return;
        }
        if (aura != null) aura.transform.position = transform.position;
        if (spell == (int)LabSpell.GraspingRoots && bodies.Length > 0)
        {
            bodies[0].GetComponent<RootBranchGrowth>()?.AnimateGrowth(Mathf.Min(age, 3.4f), 0);
            if (lines.Length > 0) Circle(lines[0], transform.position, transform.lossyScale.x * 2.5f, true);
        }
        else if (spell == (int)LabSpell.StoneWall)
        {
            if (bodies.Length > 0) bodies[0].localPosition = Vector3.down * (2.3f * (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / .7f))));
            if (lines.Length > 0) Circle(lines[0], transform.position + Vector3.up * .03f, 1.8f, true);
        }
        else if (spell == (int)LabSpell.MeteorCataclysm && lines.Length > 0) Circle(lines[0], transform.position, 1, false);
    }
    private static void Circle(LineRenderer line, Vector3 center, float size, bool horizontal, Vector3 normal = default)
    {
        line.enabled = true;
        Quaternion frame = horizontal ? Quaternion.Euler(90, 0, 0) : normal.sqrMagnitude > .01f ? Quaternion.LookRotation(normal) : Camera.main != null ? Camera.main.transform.rotation : Quaternion.identity;
        for (int i = 0; i < line.positionCount; i++)
        { float a = i * Mathf.PI * 2 / (line.positionCount - 1); line.SetPosition(i, center + frame * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * size); }
    }
}
