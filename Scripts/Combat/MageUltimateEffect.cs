using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Runtime-installed by UltimateAbilityController, so authored scenes need no migration.
[DisallowMultipleComponent]
public sealed class MageUltimateEffect : MonoBehaviour, IUltimateEffect
{
    private PlayerSpellCaster caster;
    private PlayerCombatHealth health;
    private MageSchool school;
    private float started, nextTick, burnUntil;
    private int meteorIndex;
    private Vector3 impact;
    private GameObject visuals;
    private LineRenderer marker;
    private Transform meteor, muzzle, contact;
    private FrostUltimateStream frostStream;
    private ApprovedMagicVisual burningVisual;
    private ArcaneConvergenceBeam arcaneBeam;
    private readonly Dictionary<EnemyHealth,float> beamDamage=new Dictionary<EnemyHealth,float>();
    private readonly Dictionary<TrainingPracticeTarget,float> practiceBeamDamage=new Dictionary<TrainingPracticeTarget,float>();
    public const float ArcaneTickInterval = .15f;
    public const float ResonanceFraction = .3f, ResonanceRadius = 2f;
    public const int MaximumResonanceTargets = 4;
    private readonly Vector3[] resonanceOrigins = new Vector3[2];
    private readonly float[] resonanceLoss = new float[2];
    private readonly EnemyHealth[] resonanceTargets = new EnemyHealth[MaximumResonanceTargets];
    private readonly float[] resonanceAmounts = new float[MaximumResonanceTargets], resonanceDistances = new float[MaximumResonanceTargets];
    private readonly int[] resonanceSources = new int[MaximumResonanceTargets];
    private readonly HashSet<EnemyHealth> resonanceSeen = new HashSet<EnemyHealth>();
    private float nextResonancePulse;
    private RaycastHit[] rays = new RaycastHit[32];
    private Collider[] shapes = new Collider[32];
    private readonly HashSet<EnemyHealth> damaged = new HashSet<EnemyHealth>();
    private readonly HashSet<TrainingPracticeTarget> practiceDamaged = new HashSet<TrainingPracticeTarget>();
    private TrainingPracticeTarget tracedPractice;
    public bool IsActive { get; private set; }
    public bool IsTargeting { get; private set; }
    public bool HasValidTarget { get; private set; }
    public bool IsBusy => IsActive || IsTargeting;
    // Meteor impacts persist independently after release; channels still occupy the caster.
    public bool BlocksPlayerActions => IsTargeting || IsActive && school != MageSchool.Fire;
    public MageSchool School => school;
    public float Elapsed => IsActive ? Mathf.Max(0, Time.time - started) : 0;
    public bool HasFrostProtection => IsActive && isActiveAndEnabled && school==MageSchool.Frost &&
        frostStream!=null && frostStream.isActiveAndEnabled && Elapsed<FrostUltimateStream.Duration;
    public bool TryAbsorbFrostHit()
    {
        if(!HasFrostProtection)return false;
        frostStream.AbsorbHit();return true;
    }
    public float MovementMultiplier => IsActive && school != MageSchool.Fire ? 0.35f : 1;
    private static readonly Vector3[] Offsets = { new Vector3(-1.8f,0,-1.8f), new Vector3(1.8f,0,-1.8f), new Vector3(1.8f,0,1.8f), new Vector3(-1.8f,0,1.8f), Vector3.zero };

    public bool TryActivate(GameObject owner, UltimateAbilityData definition)
    {
        if (owner != gameObject || IsActive || definition == null || !isActiveAndEnabled) return false;
        caster = GetComponent<PlayerSpellCaster>(); health = GetComponent<PlayerCombatHealth>();
        if (caster == null || caster.AimCamera == null || health == null || health.IsDead) return false;
        if (definition.school == MageSchool.Frost && caster.IceProjectilePrefab == null) return false;
        school = definition.school;
        if (school == MageSchool.Fire)
        {
            if (!IsTargeting || !RefreshTarget()) return false;
            IsTargeting = false;
            if (visuals != null) { visuals.SetActive(false); Destroy(visuals); }
        }
        started = Time.time; nextTick = school == MageSchool.Arcane ? started + ArcaneTickInterval : started;
        nextResonancePulse = started;
        burnUntil = 0; meteorIndex = 0; IsActive = true;
        visuals = new GameObject(definition.displayName + " VFX"); visuals.transform.SetParent(transform, false);
        Color tint = school == MageSchool.Fire ? new Color(1,0.22f,0.03f) : school == MageSchool.Frost ? new Color(0.2f,0.8f,1) : new Color(0.75f,0.25f,1);
        muzzle = CombatDesignVisuals.Shape(visuals.transform, PrimitiveType.Sphere, tint, Vector3.one * 0.28f);
        contact = CombatDesignVisuals.Shape(visuals.transform, PrimitiveType.Sphere, tint, Vector3.one * 0.35f);
        if (school == MageSchool.Fire)
        {
            marker = CombatDesignVisuals.Line(visuals.transform, tint, 0.09f); marker.positionCount = 65;
            ApprovedMagicVisual.StyleLine("MeteorCataclysm", marker, 0);
            for (int i=0;i<65;i++) { float a=i*Mathf.PI*2/64; marker.SetPosition(i,impact + new Vector3(Mathf.Cos(a)*4.5f,0.09f,Mathf.Sin(a)*4.5f)); }
            meteor = CombatDesignVisuals.Shape(visuals.transform, PrimitiveType.Sphere, tint, Vector3.one);
            ApprovedMagicVisual.Attach("MeteorCataclysm", meteor);
            muzzle.gameObject.SetActive(false); contact.gameObject.SetActive(false);
        }
        else if(school == MageSchool.Frost)
        {
            muzzle.gameObject.SetActive(false); contact.gameObject.SetActive(false);
            frostStream=visuals.AddComponent<FrostUltimateStream>();
            frostStream.Initialize(caster);
            Ray view=caster.AimCamera.ViewportPointToRay(new Vector3(0.5f,0.5f));
            frostStream.Refresh(Trace(view.origin,view.direction,35,out _));
        }
        else
        {
            muzzle.gameObject.SetActive(false);contact.gameObject.SetActive(false);
            arcaneBeam=visuals.AddComponent<ArcaneConvergenceBeam>();
            arcaneBeam.Initialize();
            UpdateChannel();
        }
        return true;
    }

    // Damage stops at the first solid hit; arcane beam width also affects the sweep.
    private Vector3 Trace(Vector3 origin, Vector3 direction, float range, out EnemyHealth enemy,float radius=0)
    {
        enemy = null; tracedPractice=null; float nearest = range;
        int count;
        if(radius<=0) count=SkillPhysics.Ray(new Ray(origin,direction),range,ref rays);
        else
            while((count=Physics.SphereCastNonAlloc(origin,radius,direction,rays,range,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))==rays.Length)
                System.Array.Resize(ref rays,rays.Length*2);
        for(int i=0;i<count;i++)
        {
            var hit=rays[i];
            if(!CombatPhysics.IsSolid(hit.collider,transform) || hit.distance >= nearest) continue;
            nearest=hit.distance; enemy=hit.collider.GetComponentInParent<EnemyHealth>();
            tracedPractice=hit.collider.GetComponentInParent<TrainingPracticeTarget>();
        }
        // A muzzle inside cover must not shoot through it.
        int overlaps = SkillPhysics.Overlap(origin, Mathf.Max(0.06f,radius), ref shapes);
        for (int i=0;i<overlaps;i++) if (CombatPhysics.IsSolid(shapes[i], transform))
        { enemy=shapes[i].GetComponentInParent<EnemyHealth>(); tracedPractice=shapes[i].GetComponentInParent<TrainingPracticeTarget>(); nearest=0; break; }
        return origin+direction*nearest;
    }

    public bool BeginTargeting()
    {
        if (IsBusy || !isActiveAndEnabled) return false;
        caster = GetComponent<PlayerSpellCaster>(); health = GetComponent<PlayerCombatHealth>();
        if (caster == null || caster.AimCamera == null || health == null || health.IsDead) return false;
        school = MageSchool.Fire;
        IsTargeting = true;
        visuals = new GameObject("Meteor targeting VFX"); visuals.transform.SetParent(transform, false);
        marker = CombatDesignVisuals.Line(visuals.transform, Color.yellow, 0.09f);
        marker.positionCount = 65;
        RefreshTarget();
        return true;
    }

    public bool RefreshTarget()
    {
        if (!IsTargeting || caster == null || caster.AimCamera == null) return false;
        HasValidTarget = FindImpact(out impact);
        CombatDesignVisuals.Tint(marker, HasValidTarget ? new Color(1, 0.55f, 0.05f) : Color.red);
        for (int i = 0; i < 65; i++)
        {
            float a = i * Mathf.PI * 2 / 64;
            marker.SetPosition(i, impact + new Vector3(Mathf.Cos(a) * 4.5f, 0.09f, Mathf.Sin(a) * 4.5f));
        }
        return HasValidTarget;
    }

    private bool FindImpact(out Vector3 point)
    {
        Vector3 origin = transform.position + Vector3.up;
        Ray view = caster.AimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
        // Aim at the first environment surface, ignoring characters and projectiles.
        float nearest = 100;
        Vector3 candidate = view.GetPoint(nearest);
        int count = SkillPhysics.Ray(view, nearest, ref rays);
        for (int i = 0; i < count; i++)
        {
            var hit = rays[i];
            if (!CombatPhysics.IsSolid(hit.collider, transform) || SkillPhysics.IsActorOrProjectile(hit.collider) || hit.distance >= nearest) continue;
            nearest = hit.distance; candidate = hit.point;
        }
        Vector3 delta = Vector3.ProjectOnPlane(candidate - transform.position, Vector3.up);
        candidate = transform.position + Vector3.ClampMagnitude(delta, 16);
        point = candidate;
        float floorDistance = float.PositiveInfinity;
        Vector3 floorNormal = Vector3.zero;
        count = SkillPhysics.Ray(new Ray(candidate + Vector3.up * 2, Vector3.down), 6, ref rays);
        for (int i = 0; i < count; i++)
        {
            var hit = rays[i];
            if (!CombatPhysics.IsSolid(hit.collider, transform) || SkillPhysics.IsActorOrProjectile(hit.collider) || hit.distance >= floorDistance) continue;
            floorDistance = hit.distance; point = hit.point; floorNormal = hit.normal;
        }
        return !float.IsPositiveInfinity(floorDistance) && delta.magnitude >= 2 &&
            Vector3.Distance(transform.position, point) <= 17 &&
            floorNormal.y >= 0.82f &&
            CombatPhysics.Visible(origin, point + Vector3.up * 0.15f, transform, null);
    }

    private bool CancelFromContext()
    {
        if(!BlocksPlayerActions || !PlayerSlotHotkeys.CancelPressed(gameObject))return false;
        Cancel();return true;
    }
    private void Update()
    {
        if(!IsBusy) return;
        if(health==null || health.IsDead || !health.isActiveAndEnabled || PlayerPauseMenu.BlocksGameplay || Time.timeScale<=0 || !Application.isFocused)
        { Cancel(); return; }
        if(CancelFromContext())return;
        if (IsTargeting) { RefreshTarget(); return; }
        if(school==MageSchool.Fire) UpdateMeteors();
        else UpdateChannel();
    }

    private void UpdateChannel()
    {
        if(school==MageSchool.Frost)
        {
            if(Time.time>=started+FrostUltimateStream.Duration) { Cancel(); return; }
            Ray frostView=caster.AimCamera.ViewportPointToRay(new Vector3(0.5f,0.5f));
            frostStream.Refresh(Trace(frostView.origin,frostView.direction,35,out _));
            return;
        }
        float age=Time.time-started;
        if(age>=ArcaneConvergenceBeam.Duration) { Cancel(); return; }
        Ray view=caster.AimCamera.ViewportPointToRay(new Vector3(0.5f,0.5f));
        Vector3 aim=Trace(view.origin,view.direction,35,out _);
        arcaneBeam.RefreshGeometry(caster,aim,age);
        bool tick=Time.time>=nextTick;
        if(tick) { beamDamage.Clear();practiceBeamDamage.Clear(); }
        for(int i=0;i<arcaneBeam.BeamCount;i++)
        {
            Vector3 origin=arcaneBeam.Origin(i);
            bool clear=CombatPhysics.Visible(arcaneBeam.Anchor,origin,transform,null);
            Vector3 direction=(aim-origin).normalized;
            Vector3 end=Trace(origin,direction,30,out EnemyHealth target,arcaneBeam.CollisionRadius);
            arcaneBeam.SetBeam(i,end,clear);
            if(!tick || !clear)continue;
            float amount=arcaneBeam.DamagePerBeam;
            if(tracedPractice!=null)
            {
                practiceBeamDamage.TryGetValue(tracedPractice,out float prior);
                practiceBeamDamage[tracedPractice]=prior+amount;
            }
            if(target!=null && !target.IsDead)
            {
                beamDamage.TryGetValue(target,out float prior);
                beamDamage[target]=prior+amount;
            }
        }
        if(!tick)return;
        // Sum the two emitters per target before damage, so shields consume one hit per tick.
        nextTick=Time.time+ArcaneTickInterval;
        foreach(var entry in practiceBeamDamage) if(entry.Key!=null)entry.Key.ReceiveArcaneDamage(entry.Value);
        ApplyArcaneTick();
    }

    private void ApplyArcaneTick()
    {
        int sources=0;
        foreach(var entry in beamDamage)
        {
            var target=entry.Key;
            if(target==null || target.IsDead)continue;
            bool shielded=target.GetComponent<EnemyShield>()?.IsActive==true;
            Vector3 point=target.DamagePoint;
            float before=target.Health;
            target.ReceiveArcaneDamage(entry.Value,transform);
            float applied=Mathf.Max(0,before-target.Health);
            if(applied>0 && sources<resonanceOrigins.Length)
            { resonanceOrigins[sources]=point; resonanceLoss[sources++]=applied; }
            if(!shielded && !target.IsDead)
                target.GetComponent<EnemyControlStatus>()?.ApplyUltimateImpact(transform,target.transform.position-transform.position);
            PlayerCombatFeedback.Report(transform,shielded ? CombatFeedbackKind.Blocked : CombatFeedbackKind.Hit);
        }
        ApplyResonance(sources);
    }

    private void ApplyResonance(int sources)
    {
        int selected=0;
        for(int source=0;source<sources;source++)
        {
            resonanceSeen.Clear();
            int count=SkillPhysics.Overlap(resonanceOrigins[source],ResonanceRadius,ref shapes);
            for(int i=0;i<count;i++)
            {
                var enemy=shapes[i].GetComponentInParent<EnemyHealth>();
                // EnemyHealth is the existing hostile damage contract. Never target
                // the owner, another scene or any primary emitter recipient.
                if(enemy==null || enemy.IsDead || !enemy.isActiveAndEnabled || enemy.transform.IsChildOf(transform) ||
                    enemy.gameObject.scene!=gameObject.scene || beamDamage.ContainsKey(enemy) || !resonanceSeen.Add(enemy))continue;
                float distance=(enemy.DamagePoint-resonanceOrigins[source]).sqrMagnitude;
                if(distance>ResonanceRadius*ResonanceRadius ||
                    !CombatPhysics.Visible(resonanceOrigins[source],enemy.DamagePoint,transform,enemy.transform))continue;
                int slot=0;
                while(slot<selected && resonanceTargets[slot]!=enemy)slot++;
                float amount=resonanceLoss[source]*ResonanceFraction;
                if(slot<selected)
                {
                    // Overlapping emitters never stack a second propagation hit.
                    if(amount>resonanceAmounts[slot]) { resonanceAmounts[slot]=amount; resonanceSources[slot]=source; }
                    resonanceDistances[slot]=Mathf.Min(resonanceDistances[slot],distance);
                    continue;
                }
                if(selected<MaximumResonanceTargets)slot=selected++;
                else
                {
                    slot=0;
                    for(int j=1;j<selected;j++)if(resonanceDistances[j]>resonanceDistances[slot])slot=j;
                    if(distance>=resonanceDistances[slot])continue;
                }
                resonanceTargets[slot]=enemy; resonanceAmounts[slot]=amount;
                resonanceDistances[slot]=distance; resonanceSources[slot]=source;
            }
        }
        int pulseSources=0;
        for(int i=0;i<selected;i++)
        {
            var enemy=resonanceTargets[i]; resonanceTargets[i]=null;
            if(enemy==null || enemy.IsDead || !enemy.isActiveAndEnabled)continue;
            float before=enemy.Health;
            // No control status, recursive propagation or separate damage formula.
            enemy.ReceiveArcaneDamage(resonanceAmounts[i],transform);
            if(enemy.Health<before)pulseSources|=1<<resonanceSources[i];
        }
        if(pulseSources==0 || Time.time<nextResonancePulse)return;
        nextResonancePulse=Time.time+.3f;
        for(int i=0;i<sources;i++)if((pulseSources&(1<<i))!=0)
            MageCombatVfx.Spawn(resonanceOrigins[i],new Color(.3f,.08f,.48f),ResonanceRadius,.18f,1);
    }

    private void UpdateMeteors()
    {
        float age=Time.time-started;
        if(meteorIndex<5)
        {
            // Four distinct impacts at 0.7/1.2/1.7/2.2s, then the giant at 3.5s.
            float impactAt=meteorIndex<4 ? 0.7f+meteorIndex*0.5f : 3.5f;
            float fall=Mathf.Clamp01((age-(impactAt-0.5f))/0.5f);
            Vector3 destination=impact+Offsets[meteorIndex];
            meteor.position=destination+Vector3.up*Mathf.Lerp(14,0.5f,fall);
            meteor.localScale=Vector3.one*(meteorIndex==4 ? 2.8f : 0.8f);
            if(age<impactAt) return;
            bool final=meteorIndex==4;
            // Each impact checks vertical cover as well as line of sight from the blast.
            Vector3 actual=destination;
            float nearest=14.1f;
            int count=SkillPhysics.Ray(new Ray(destination+Vector3.up*14,Vector3.down),14.1f,ref rays);
            for(int i=0;i<count;i++)
                if(CombatPhysics.IsSolid(rays[i].collider,transform) && !SkillPhysics.IsActorOrProjectile(rays[i].collider) && rays[i].distance<nearest)
                { nearest=rays[i].distance; actual=rays[i].point; }
            AreaDamage(actual+Vector3.up*0.15f, final ? 4.5f : 2, final ? 5 : 0.8f, final ? 1.5f : 0);
            ApprovedMagicVisual.Impact("FireballImpact", transform, actual, final ? 2 : .7f);
            CombatBurst.Spawn(actual,new Color(1,0.2f,0.02f),final ? 4.5f : 1.4f,0.45f,final ? 9 : 4,false);
            meteorIndex++;
            if(final) { meteor.gameObject.SetActive(false); impact=actual; burnUntil=Time.time+5; nextTick=Time.time+0.5f; burningVisual=ApprovedMagicVisual.BurningField(transform, actual, 4.5f, 5); }
            return;
        }
        if(Time.time>=burnUntil) { Cancel(); return; }
        if(Time.time>=nextTick)
        {
            nextTick=Time.time+0.5f;
            AreaDamage(impact+Vector3.up*0.15f,4.5f,0.3f,0);
            CombatBurst.Spawn(impact+Vector3.up*0.1f,new Color(1,0.15f,0.01f),2,0.4f,3,false);
        }
    }

    private void AreaDamage(Vector3 center,float radius,float damage,float stun)
    {
        damaged.Clear();
        practiceDamaged.Clear();
        int count=SkillPhysics.Overlap(center,radius,ref shapes);
        for(int i=0;i<count;i++)
        {
            var practice=shapes[i].GetComponentInParent<TrainingPracticeTarget>();
            if(practice!=null && practiceDamaged.Add(practice) && CombatPhysics.Visible(center,shapes[i].bounds.center,transform,practice.transform))
                practice.ReceiveFireDamage(new FireDamage(damage,source:transform));
            var enemy=shapes[i].GetComponentInParent<EnemyHealth>();
            if(enemy==null || enemy.IsDead || !damaged.Add(enemy) ||
                !CombatPhysics.Visible(center,enemy.DamagePoint,transform,enemy.transform)) continue;
            bool shielded=enemy.GetComponent<EnemyShield>()?.IsActive==true;
            enemy.ReceiveFireDamage(new FireDamage(damage,source:transform));
            PlayerCombatFeedback.Report(transform,shielded ? CombatFeedbackKind.Blocked : CombatFeedbackKind.Hit);
            if(!shielded && !enemy.IsDead) enemy.GetComponent<EnemyControlStatus>()?.ApplyUltimateImpact(transform,enemy.transform.position-center,stun>0 ? 1.5f : 0.65f,Mathf.Max(0.3f,stun));
        }
    }

    public void Cancel()
    {
        IsActive=false; IsTargeting=false; HasValidTarget=false;
        if (burningVisual != null) Destroy(burningVisual.gameObject);
        burningVisual = null;
        if(visuals!=null) { visuals.SetActive(false); Destroy(visuals); }
        visuals=null;
        frostStream=null;
        arcaneBeam=null;
        beamDamage.Clear();practiceBeamDamage.Clear();
    }
    private void OnDisable() => Cancel();
    private void OnDestroy() => Cancel();
    private void OnApplicationFocus(bool focused) { if(!focused) Cancel(); }
}
