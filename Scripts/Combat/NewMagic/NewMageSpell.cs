using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using VFXLab;

// New spells use existing health, shield, control, awareness and collision contracts.
public sealed class NewMageSpell : MonoBehaviour
{
    private Transform owner;
    private MageSkillDefinition skill;
    private ApprovedMagicVisual visual;
    private float started, damage, nextTick;
    private int phase, rank;
    private Vector3 origin, target, previousHead;
    private bool impacted;
    private RaycastHit[] dragonSweep;
    public int ExplosionEvents { get; private set; }
    public Vector3 ImpactPoint { get; private set; }
    public bool HitSurface { get; private set; }
    private Collider[] overlaps = new Collider[32];
    private readonly HashSet<Component> unique = new HashSet<Component>();
    private readonly List<Component> chain = new List<Component>();
    private Vector3[] chainPoints;
    public int DamageEvents { get; private set; }
    public static bool Cast(Transform caster, MageSkillDefinition definition, Vector3 from, Vector3 point, SkillProgressionDefinition.Rank stats, int rank)
    {
        if (caster == null || definition == null || !MageNewMagicContent.IsNew(definition.type)) return false;
        var node = new GameObject(definition.displayName + " / gameplay"); SceneManager.MoveGameObjectToScene(node, caster.gameObject.scene);
        var spell = node.AddComponent<NewMageSpell>(); spell.owner = caster; spell.skill = Instantiate(definition);
        spell.origin = from; spell.target = point; spell.rank = rank; spell.damage = definition.strength * (stats?.damageMultiplier ?? 1);
        spell.started = Time.time;
        if (definition.type == MageSkillType.ChainLightning && !spell.FindChain()) { Destroy(node); return false; }
        var kind = (LabSpell)((int)LabSpell.ArcaneVortex + (int)definition.type - (int)MageSkillType.ArcaneVortex);
        spell.visual = ApprovedMagicVisual.Create(kind.ToString(), caster);
        if (spell.visual == null) { Destroy(node); return false; }
        spell.visual.transform.SetParent(node.transform, true);
        spell.visual.BeginNew(from, point, point, rank >= 2 ? 1 : 0);
        MageAudio.Play(definition.type==MageSkillType.FireDragon?MageSound.DragonCast:definition.type==MageSkillType.IcePrison?MageSound.PrisonCast:
            definition.type==MageSkillType.ThornSpear?MageSound.ThornCast:definition.type==MageSkillType.ChainLightning?MageSound.LightningCast:
            definition.type==MageSkillType.GravityWell?MageSound.GravityCast:MageSound.VortexCast,from);
        spell.previousHead = from;
        return true;
    }
    private static Component Actor(Collider collider)
    { var enemy = collider.GetComponentInParent<EnemyHealth>(); return enemy != null ? enemy : collider.GetComponentInParent<TrainingPracticeTarget>(); }
    private static bool Alive(Component actor) => actor != null && actor.gameObject.activeInHierarchy && (actor is not EnemyHealth e || !e.IsDead);
    private static Vector3 Point(Component actor) => actor is EnemyHealth e ? e.DamagePoint : actor.transform.position + Vector3.up * .6f;
    private bool FindChain()
    {
        Vector3 from = origin;
        int count = SkillPhysics.Overlap(target, skill.radius + 1, ref overlaps);
        for (int hop = 0; hop < (rank >= 2 ? 3 : 2); hop++)
        {
            if (hop > 0) count = SkillPhysics.Overlap(from, 6, ref overlaps);
            Component best = null; float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var actor = Actor(overlaps[i]);
                if (!Alive(actor) || chain.Contains(actor) || !CombatPhysics.Visible(from, Point(actor), owner, actor.transform)) continue;
                float candidate = Vector3.Distance(hop == 0 ? target : from, Point(actor));
                if (candidate > (hop == 0 ? skill.radius + 1 : 6)) continue;
                if (candidate < distance) { best = actor; distance = candidate; }
            }
            if (best == null) break;
            chain.Add(best); from = Point(best);
        }
        chainPoints = new Vector3[chain.Count];
        for (int i = 0; i < chain.Count; i++) chainPoints[i] = Point(chain[i]);
        return chain.Count > 0;
    }
    private void Update()
    {
        if (owner == null || !owner.gameObject.activeInHierarchy || owner.GetComponent<PlayerCombatHealth>()?.IsDead == true) { Destroy(gameObject); return; }
        if (PlayerPauseMenu.BlocksGameplay || Time.deltaTime <= 0) return;
        float age = Time.time - started;
        visual.DrawNew(age);
        switch (skill.type)
        {
            case MageSkillType.ArcaneVortex:
                if (age < 3.75f) Pull(skill.radius, .9f);
                if (age >= 3.75f && phase++ == 0) Area(target, skill.radius, damage, false);
                break;
            case MageSkillType.GravityWell:
                if (age < 4.7f) Pull(skill.radius, 1.4f);
                if (age >= 4.7f && phase++ == 0) Area(target, skill.radius, damage, false);
                break;
            case MageSkillType.IcePrison:
                if (age >= 1.8f && phase == 0) { Area(target, skill.radius, damage * .4f, true); phase++; }
                if (age >= 4.3f && phase == 1) { Area(target, skill.radius, damage * .6f, false); phase++; }
                break;
            case MageSkillType.ChainLightning:
                for (int i = 0; i < chain.Count; i++) if (Alive(chain[i])) chainPoints[i] = Point(chain[i]);
                visual.ChainGeometry(origin, chainPoints, age);
                if (phase < chain.Count && age >= .5f + phase * .4f)
                {
                    Vector3 a = phase == 0 ? origin : chainPoints[phase - 1];
                    if (Alive(chain[phase]) && Vector3.Distance(a, chainPoints[phase]) <= (phase == 0 ? skill.range + skill.radius + 1 : 6) && CombatPhysics.Visible(a, chainPoints[phase], owner, chain[phase].transform)) Hit(chain[phase], damage, false);
                    else phase = chain.Count;
                    phase++;
                }
                break;
            case MageSkillType.ThornSpear:
                float launch = skill.type == MageSkillType.FireDragon ? .5f : 1.4f;
                float arrival = skill.type == MageSkillType.FireDragon ? 2.9f : 2.7f;
                if (!impacted && age >= launch)
                {
                    Vector3 head = skill.type == MageSkillType.FireDragon && visual.DragonHead != null ? visual.DragonHead.position : Vector3.Lerp(origin, target, Mathf.InverseLerp(launch, arrival, age));
                    Collider hit = null; float nearest = float.PositiveInfinity; Vector3 travel = head - previousHead;
                    foreach (var candidate in Physics.OverlapSphere(head, .22f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        if (CombatPhysics.IsSolid(candidate, owner)) { hit = candidate; nearest = 0; break; }
                    if (travel.magnitude > .001f) foreach (var candidate in Physics.SphereCastAll(previousHead, .22f, travel.normalized, travel.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        if (CombatPhysics.IsSolid(candidate.collider, owner) && candidate.distance < nearest) { hit = candidate.collider; nearest = candidate.distance; }
                    MagePlaygroundEncounterBindings.AlertProjectilePass(previousHead, head, .22f, owner);
                    previousHead = head;
                    if (hit != null)
                    {
                        impacted = true; var actor = Actor(hit); if (Alive(actor)) Hit(actor, damage, false);
                        else foreach (var receiver in hit.GetComponentsInParent<MonoBehaviour>())
                        {
                            if (!receiver.isActiveAndEnabled) continue;
                            if (skill.type == MageSkillType.FireDragon && receiver is IFireDamageReceiver fire)
                            { fire.ReceiveFireDamage(new FireDamage(damage, damage * .12f, 2, owner)); break; }
                            if (receiver is IProjectileHitReceiver projectile) { projectile.ReceiveProjectileHit(); break; }
                        }
                        ApprovedMagicVisual.Impact(skill.type == MageSkillType.FireDragon ? "FireballImpact" : "ThornSpear", owner, head);
                        MageAudio.Play(skill.type==MageSkillType.FireDragon?MageSound.FireImpact:MageSound.RootsCast,head);
                        Destroy(gameObject); return;
                    }
                    if (age >= arrival) { impacted = true; Area(target, .65f, damage, false); }
                }
                break;
            case MageSkillType.FireDragon:
                UpdateDragon(age);
                break;
        }
        float lifetime = ExperimentalSpellVFX.DurationFor((LabSpell)((int)LabSpell.ArcaneVortex + (int)skill.type - (int)MageSkillType.ArcaneVortex));
        if (age >= lifetime) Destroy(gameObject);
    }
    private void UpdateDragon(float age)
    {
        if (impacted || age < .5f) return;
        Vector3 head = visual.DragonHead != null ? visual.DragonHead.position : Vector3.Lerp(origin,target,Mathf.InverseLerp(.5f,2.9f,age));
        Vector3 travel = head - previousHead;
        Collider contact = null; Vector3 point = head, normal = Vector3.up;
        // An initial overlap must precede a sweep; an overlap at the destination
        // must never hide an earlier wall in the swept segment.
        int count = SkillPhysics.Overlap(previousHead,.22f,ref overlaps);
        float nearest = float.PositiveInfinity;
        for (int i=0;i<count;i++)
        {
            var shape = overlaps[i]; if (!CombatPhysics.IsSolid(shape,owner)) continue;
            Vector3 candidate = shape.ClosestPoint(previousHead); float distance = (candidate-previousHead).sqrMagnitude;
            if (distance >= nearest) continue;
            nearest = distance; contact = shape;
            CombatPhysics.ImpactContact(shape,previousHead,travel.sqrMagnitude>.000001f?travel:target-origin,out point,out normal);
        }
        if (contact == null && travel.sqrMagnitude > .000001f)
        {
            if (dragonSweep == null) dragonSweep = new RaycastHit[16];
            while ((count = Physics.SphereCastNonAlloc(previousHead,.22f,travel.normalized,dragonSweep,travel.magnitude,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) == dragonSweep.Length)
                Array.Resize(ref dragonSweep,dragonSweep.Length*2);
            nearest = float.PositiveInfinity;
            for (int i=0;i<count;i++)
            {
                var hit = dragonSweep[i];
                if (!CombatPhysics.IsSolid(hit.collider,owner) || hit.distance >= nearest) continue;
                nearest = hit.distance; contact = hit.collider; point = hit.point; normal = hit.normal;
            }
        }
        MagePlaygroundEncounterBindings.AlertProjectilePass(previousHead,head,.22f,owner); previousHead = head;
        if (contact != null) { ResolveDragonImpact(contact,point,normal); return; }
        if (age >= 2.9f) ResolveDragonImpact(null,target,travel.sqrMagnitude > .000001f ? -travel.normalized : Vector3.up);
    }

    private void ResolveDragonImpact(Collider direct,Vector3 point,Vector3 normal)
    {
        if (impacted) return;
        impacted = true; ExplosionEvents++; ImpactPoint = point; HitSurface = direct != null;
        if (normal.sqrMagnitude < .0001f) normal = Vector3.up;
        Vector3 visibilityOrigin = point + normal.normalized * .035f;
        unique.Clear();
        var recipients = new List<Component>(8);
        // Direct environmental receivers retain their old fire contract. Enemy
        // receivers are part of the same deduplicated area, never an extra hit.
        var directActor = direct == null ? null : Actor(direct);
        if (Alive(directActor)) { unique.Add(directActor); recipients.Add(directActor); }
        int count = SkillPhysics.Overlap(point,skill.radius,ref overlaps);
        for (int i=0;i<count;i++)
        {
            var actor = Actor(overlaps[i]);
            if (!Alive(actor) || !unique.Add(actor) || !CombatPhysics.Visible(visibilityOrigin,Point(actor),owner,actor.transform)) continue;
            recipients.Add(actor);
        }
        // Discover recipients while the contacted wall/barrel still exists.
        if (direct != null && directActor == null)
            foreach (var receiver in direct.GetComponentsInParent<MonoBehaviour>())
            {
                if (!receiver.isActiveAndEnabled) continue;
                if (receiver is IFireDamageReceiver fire) { fire.ReceiveFireDamage(new FireDamage(damage,damage*.12f,2,owner)); break; }
                if (receiver is IProjectileHitReceiver projectile) { projectile.ReceiveProjectileHit(); break; }
            }
        foreach (var actor in recipients) Hit(actor,damage,false);
        ApprovedMagicVisual.Impact("FireballImpact",owner,point,skill.radius/2.5f);
        MageCombatVfx.Spawn(point,skill.color,skill.radius,.55f,10);
        MageAudio.Play(MageSound.FireImpact,point);
        Destroy(gameObject);
    }
    private void Hit(Component actor, float amount, bool freeze)
    {
        if (!Alive(actor)) return;
        DamageEvents++;
        var enemy = actor as EnemyHealth;
        bool shielded = enemy != null && enemy.GetComponent<EnemyShield>()?.IsActive == true;
        if (skill.type == MageSkillType.FireDragon)
        {
            var fire = new FireDamage(amount, amount * .12f, 2, owner);
            if (enemy != null) enemy.ReceiveFireDamage(fire); else ((TrainingPracticeTarget)actor).ReceiveFireDamage(fire);
        }
        else if (enemy != null) { if (skill.type == MageSkillType.IcePrison) enemy.ReceiveIceDamage(amount, owner); else enemy.ReceiveArcaneDamage(amount, owner); }
        else if (skill.type == MageSkillType.IcePrison) ((TrainingPracticeTarget)actor).ReceiveIceDamage(amount);
        else ((TrainingPracticeTarget)actor).ReceiveArcaneDamage(amount);
        if (!shielded && enemy != null && !enemy.IsBoss && !enemy.IsDead)
        {
            if (freeze) enemy.GetComponent<EnemyControlStatus>()?.ApplyFreeze(Mathf.Min(skill.duration, 2.5f), owner);
            else enemy.GetComponent<EnemyControlStatus>()?.ApplyStagger(.25f, owner);
        }
        PlayerCombatFeedback.Report(owner, shielded ? CombatFeedbackKind.Blocked : CombatFeedbackKind.Hit);
        if (skill.type == MageSkillType.ChainLightning)
        {ApprovedMagicVisual.Impact("ChainLightning", owner, Point(actor), .7f);MageAudio.Play(MageSound.LightningImpact,Point(actor));}
    }
    private void Area(Vector3 point, float radius, float amount, bool freeze)
    {
        MageAudio.Play(skill.type==MageSkillType.IcePrison?MageSound.IceImpact:skill.type==MageSkillType.FireDragon?MageSound.FireImpact:
            skill.type==MageSkillType.ThornSpear?MageSound.RootsCast:MageSound.ArcaneImpact,point);
        unique.Clear(); int count = SkillPhysics.Overlap(point + Vector3.up * .5f, radius, ref overlaps);
        for (int i = 0; i < count; i++)
        {
            var actor = Actor(overlaps[i]); if (!Alive(actor) || !unique.Add(actor) || !CombatPhysics.Visible(point + Vector3.up * .2f, Point(actor), owner, actor.transform)) continue;
            Hit(actor, amount, freeze);
        }
    }
    private void Pull(float radius, float speed)
    {
        if (Time.time < nextTick) return; nextTick = Time.time + .05f;
        unique.Clear(); int count = SkillPhysics.Overlap(target, radius, ref overlaps);
        for (int i = 0; i < count; i++)
        {
            var enemy = overlaps[i].GetComponentInParent<EnemyHealth>();
            if (enemy == null || !Alive(enemy) || !unique.Add(enemy) || enemy.IsBoss || enemy.GetComponent<EnemyShield>()?.IsActive == true || !CombatPhysics.Visible(target + Vector3.up * .2f, enemy.DamagePoint, owner, enemy.transform)) continue;
            Vector3 direction = Vector3.ProjectOnPlane(target - enemy.transform.position, Vector3.up);
            if (direction.magnitude > .4f) enemy.GetComponent<CombatEnemyBrain>()?.TryDisplace(direction.normalized * Mathf.Min(speed * .05f, direction.magnitude - .4f));
            enemy.AlertToAttack(owner);
        }
    }
    private void OnDestroy() { if (skill != null) Destroy(skill); }
}
