using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(25)]
[RequireComponent(typeof(CharacterController))]
[DisallowMultipleComponent]
public sealed partial class PlayerMageSkills : MonoBehaviour
{
    [Serializable]
    public sealed class Slot
    {
        public MageSkillDefinition skill;
        public InputActionReference action;
        public string keyLabel;
    }
    [SerializeField] private Slot[] slots = Array.Empty<Slot>();
    [SerializeField] private Camera aimCamera;
    [SerializeField] private Material indicatorMaterial;
    private float[] readyAt;
    private PlayerSkillProgression progression;
    private MageSkillDefinition[] effectiveSkills;
    private int[] effectiveRanks;
    private int[] effectiveRevisions;
    private CharacterController capsule;
    private PlayerCombatHealth health;
    private PlayerSpellCaster attacks;
    private PlayerMagicShield shield;
    private SummonedStoneWall wall;
    private GraspingRootsField roots;
    private RockImpactProjectile heldRock;
    private float rockRaiseStarted;
    private bool rockReleaseRequested;
    public const float RockRiseDuration=0.65f;
    public const float RockThrowWindup=0.32f;
    private bool rockThrowStarted;
    public float RockRiseProgress => Mathf.Clamp01((Time.time-rockRaiseStarted)/RockRiseDuration);
    private LineRenderer preview, pulse;
    private MaterialPropertyBlock previewProperties;
    private float pulseUntil, releaseAt, wallAngle;
    private int targetingSlot = -1, castingSlot = -1;
    private bool commitRequested;
    private Vector3 committedPoint;
    private Quaternion committedRotation;
    private Collider[] overlaps = new Collider[32];
    private RaycastHit[] rays = new RaycastHit[32];
    private static readonly float[] FootprintSigns = { -1, 1 };
    public int SlotCount => slots.Length;
    public bool IsTargeting => targetingSlot >= 0;
    public bool IsCasting => castingSlot >= 0;
    public bool IsBusy => IsTargeting || IsCasting;
    public bool IsHoldingRock => heldRock!=null && IsCasting;
    public RockImpactProjectile HeldRock => heldRock;
    public int SelectedSlot => IsTargeting ? targetingSlot : castingSlot;
    public bool TargetValid { get; private set; }
    public Vector3 TargetPoint { get; private set; }
    int targetHint,targetMessageSlot;
    bool targetMessageValid;
    string targetReasonKey;
    // Cached presentation cause, never a localized string used by gameplay comparisons.
    public string TargetMessage => targetHint==1?RiftText.Get("gameplay.no_safe_retreat_for_spectral_step"):
        targetHint==2?RiftText.Get("content.release")+KeyLabel(targetMessageSlot)+RiftText.Get("gameplay.to_throw")+PlayerSlotHotkeys.ContextLabel(gameObject)+RiftText.Get("content.cancels"):
        targetHint==3?targetMessageValid?RiftText.Get("content.release")+KeyLabel(targetMessageSlot)+RiftText.Get("gameplay.to_cast"):RiftText.Resolve(targetReasonKey):null;
    public SummonedStoneWall ActiveWall => wall != null && wall.IsAlive ? wall : null;
    public GraspingRootsField ActiveRoots => roots != null && roots.gameObject.activeSelf ? roots : null;
    public event Action<MageSkillType> CastStarted;
    public event Action CastCancelled;
    public event Action RockReleased;
    public event Action RockThrowStarted;

    public bool IsUnlocked(int slot) => progression == null || slots[slot].skill?.progression != null && progression.Rank(slots[slot].skill.progression.skillId) > 0;
    public bool IsEquipped(int slot) => slot >= 0 && slot < slots.Length && PlayerAbilityLoadout.Allows(gameObject, slots[slot].skill?.progression?.skillId);
    public int Rank(int slot) => progression == null ? 0 : progression.Rank(slots[slot].skill?.progression?.skillId);
    public MageSkillDefinition Definition(int slot)
    {
        if (slot < 0 || slot >= slots.Length) return null;
        var original = slots[slot].skill;
        if (original == null || progression == null || effectiveSkills == null) return original;
        int rank = Rank(slot);
        if (effectiveSkills[slot] != null && effectiveRanks[slot] == rank && effectiveRevisions[slot] == progression.Revision) return effectiveSkills[slot];
        if (effectiveSkills[slot] != null) Destroy(effectiveSkills[slot]);
        var skill = Instantiate(original);
        effectiveSkills[slot] = skill; effectiveRanks[slot] = rank;
        effectiveRevisions[slot] = progression.Revision;
        var stats = progression.Stats(original.progression?.skillId);
        if (stats != null)
        {
            skill.cooldown *= stats.cooldownMultiplier; skill.range *= stats.rangeMultiplier;
            skill.radius *= stats.radiusMultiplier; skill.duration *= stats.durationMultiplier; skill.strength *= stats.strengthMultiplier;
        }
        return skill;
    }
    public InputAction SkillAction(int slot) => PlayerSlotHotkeys.Resolve(gameObject, slots[slot].skill?.progression?.skillId, slots[slot].action?.action);
    public string KeyLabel(int slot) => PlayerPauseMenu.BindingLabel(SkillAction(slot), slots[slot].keyLabel);
    public float CooldownRemaining(int slot) => readyAt == null ? 0 : Mathf.Max(0,readyAt[slot]-Time.time);
    internal void RestoreRunCooldown(int slot, float remaining) => readyAt[slot] = Time.time + remaining;

    private void Awake()
    {
        InstallNewMagicSlots();
        progression = GetComponent<PlayerSkillProgression>();
        effectiveSkills = new MageSkillDefinition[slots.Length]; effectiveRanks = new int[slots.Length];
        effectiveRevisions = new int[slots.Length];
        capsule=GetComponent<CharacterController>(); health=GetComponent<PlayerCombatHealth>();
        attacks=GetComponent<PlayerSpellCaster>(); shield=GetComponent<PlayerMagicShield>();
        readyAt=new float[slots.Length];
        previewProperties=new MaterialPropertyBlock();
        if(aimCamera==null) { enabled=false; return; }
        preview=MakeLine("Skill placement preview",0.065f);
        pulse=MakeLine("Skill release trail",0.11f);
        foreach(var slot in slots)
        {
            if(slot.skill==null || slot.skill.summonPrefab==null) continue;
            var instance=Instantiate(slot.skill.summonPrefab);
            SceneManager.MoveGameObjectToScene(instance,gameObject.scene);
            instance.SetActive(false);
            if(slot.skill.type==MageSkillType.StoneWall) wall=instance.GetComponent<SummonedStoneWall>();
            if(slot.skill.type==MageSkillType.GraspingRoots) roots=instance.GetComponent<GraspingRootsField>();
        }
    }

    private LineRenderer MakeLine(string name,float width)
    {
        var node=new GameObject(name);
        SceneManager.MoveGameObjectToScene(node,gameObject.scene);
        var line=node.AddComponent<LineRenderer>();
        line.sharedMaterial=indicatorMaterial; line.useWorldSpace=true;
        line.widthMultiplier=width; line.numCornerVertices=2;
        line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows=false; line.enabled=false;
        return line;
    }

    private bool CanBegin()
    {
        return isActiveAndEnabled && GetComponent<ThirdPersonPlayerController>()?.IsRolling != true && capsule != null && capsule.enabled && (health==null || !health.IsDead)
            && GetComponent<MageUltimateEffect>()?.BlocksPlayerActions != true && !IsBusy && (attacks==null || !attacks.IsCasting) && (shield==null || !shield.IsCasting && !shield.IsRaised);
    }

    public bool TryBegin(int slot)
    {
        var skill=Definition(slot);
        if(skill==null || !IsUnlocked(slot) || !IsEquipped(slot) || PlayerPauseMenu.BlocksGameplay || !CanBegin() || CooldownRemaining(slot)>0) return false;
        if(!skill.NeedsGroundTarget) return StartCast(slot,transform.position,Quaternion.Euler(0,aimCamera.transform.eulerAngles.y,0));
        targetingSlot=slot; wallAngle=0; commitRequested=false;
        RefreshTarget();
        return true;
    }

    // Explicit target API also supports scripted encounters and deterministic validation.
    public bool TryCastAt(int slot,Vector3 groundPoint,Quaternion rotation)
    {
        var skill=Definition(slot);
        if(skill==null || !IsUnlocked(slot) || !IsEquipped(slot) || PlayerPauseMenu.BlocksGameplay || !CanBegin() || CooldownRemaining(slot)>0) return false;
        if(skill.NeedsGroundTarget && !ValidateTarget(skill,groundPoint,rotation,out _)) return false;
        return StartCast(slot,groundPoint,rotation);
    }

    public bool TryCommitTarget()
    {
        if(!IsTargeting) return false;
        RefreshTarget();
        if(!TargetValid) { Cancel(); return false; }
        int slot=targetingSlot;
        Quaternion rotation=TargetRotation();
        targetingSlot=-1; preview.enabled=false;
        return StartCast(slot,TargetPoint,rotation);
    }

    private bool StartCast(int slot,Vector3 point,Quaternion rotation)
    {
        if(Definition(slot).type==MageSkillType.WindGust)
        {
            Vector3 candidate=transform.position+transform.forward*1.4f+transform.right*0.8f;
            float feet=transform.TransformPoint(capsule.center).y-capsule.height*0.5f;
            if(!FindGround(candidate,out Vector3 ground) || Mathf.Abs(ground.y-feet)>0.5f ||
                !CombatPhysics.Visible(transform.TransformPoint(capsule.center),ground+Vector3.up*0.15f,transform,null) ||
                !FindRockHover(out _))
            {
                PlayerCombatFeedback.Report(transform,CombatFeedbackKind.Blocked);
                return false;
            }
            heldRock=RockImpactProjectile.Raise(transform,ground,Definition(slot).projectilePrefab);
            rockRaiseStarted=Time.time;rockReleaseRequested=false;rockThrowStarted=false;
        }
        if (Definition(slot).type == MageSkillType.BlinkStep)
        {
            if (!FindSpectralRetreat(Definition(slot), out point))
            {
                targetHint=1;
                PlayerCombatFeedback.Report(transform,CombatFeedbackKind.Blocked);
                return false;
            }
        }
        castingSlot=slot; committedPoint=point; committedRotation=rotation;
        releaseAt=Time.time+(Definition(slot).type == MageSkillType.BlinkStep ? 0 : Definition(slot).windup);
        if(Definition(slot).type==MageSkillType.WindGust)releaseAt=Time.time+Mathf.Max(RockRiseDuration,Definition(slot).windup);
        CastStarted?.Invoke(slots[slot].skill.type);
        if (Definition(slot).type == MageSkillType.BlinkStep) return ReleaseCast();
        return true;
    }

    public void Cancel()
    {
        bool wasBusy=IsBusy;
        targetingSlot=castingSlot=-1; commitRequested=false;
        rockReleaseRequested=false;
        if(heldRock!=null) { heldRock.gameObject.SetActive(false);Destroy(heldRock.gameObject);heldRock=null; }
        if(preview!=null) preview.enabled=false;
        if(wasBusy) CastCancelled?.Invoke();
    }

    private void Update()
    {
        if(health!=null && health.IsDead) { Cancel(); return; }
        if(IsHoldingRock && PlayerPauseMenu.BlocksGameplay) { Cancel();return; }
        if(pulse!=null && Time.time>=pulseUntil) pulse.enabled=false;
        if(!Application.isFocused || Cursor.lockState!=CursorLockMode.Locked || Time.deltaTime<=0)
        { if(IsTargeting || IsHoldingRock) Cancel(); return; }
        if(IsHoldingRock)
        {
            if(PlayerSlotHotkeys.CancelPressed(gameObject)) { Cancel();return; }
            if(SkillAction(castingSlot)?.WasReleasedThisFrame()==true) RequestRockRelease();
        }
        else if(IsTargeting)
        {
            if(PlayerSlotHotkeys.CancelPressed(gameObject)) { Cancel(); return; }
            if(Keyboard.current!=null && Keyboard.current.xKey.wasPressedThisFrame) wallAngle+=45;
            var action=SkillAction(targetingSlot);
            if(action!=null && action.WasReleasedThisFrame()) commitRequested=true;
        }
        else if(!IsCasting)
            for(int i=0;i<slots.Length;i++)
                if(IsEquipped(i) && IsUnlocked(i) && SkillAction(i)?.WasPressedThisFrame()==true) { TryBegin(i); break; }
    }

    private void LateUpdate()
    {
        if (PlayerPauseMenu.BlocksGameplay) return;
        if(IsTargeting)
        {
            RefreshTarget();
            if(commitRequested) { commitRequested=false; TryCommitTarget(); }
        }
        if(IsHoldingRock)
        {
            if(!FindRockHover(out Vector3 hover)) { Cancel();return; }
            heldRock.Hold(hover,(Time.time-rockRaiseStarted)/RockRiseDuration);
            targetHint=2;targetMessageSlot=castingSlot;
            if(rockReleaseRequested && Time.time>=releaseAt)
            {
                if(!rockThrowStarted)
                {
                    rockThrowStarted=true;
                    releaseAt=Time.time+RockThrowWindup;
                    RockThrowStarted?.Invoke();
                }
                else ReleaseCast();
            }
        }
        else if(IsCasting && Time.time>=releaseAt) ReleaseCast();
    }

    public bool RequestRockRelease()
    {
        if(!IsHoldingRock || PlayerPauseMenu.BlocksGameplay)return false;
        rockReleaseRequested=true;return true;
    }

    private bool FindRockHover(out Vector3 hover)
    {
        Vector3 source=transform.TransformPoint(capsule.center)+Vector3.up*0.35f;
        Quaternion yaw=Quaternion.Euler(0,aimCamera.transform.eulerAngles.y,0);
        Vector3 offset=yaw*new Vector3(1.1f,0.3f,1.35f);
        float distance=offset.magnitude;
        int count;
        while((count=Physics.SphereCastNonAlloc(source,RockImpactProjectile.CollisionRadius+0.05f,offset.normalized,rays,distance,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))==rays.Length)Array.Resize(ref rays,rays.Length*2);
        for(int i=0;i<count;i++)if(CombatPhysics.IsSolid(rays[i].collider,transform))distance=Mathf.Min(distance,Mathf.Max(0,rays[i].distance-0.08f));
        hover=source+offset.normalized*distance;
        if(distance<0.9f)return false;
        count=SkillPhysics.Overlap(hover,RockImpactProjectile.CollisionRadius+0.05f,ref overlaps);
        for(int i=0;i<count;i++)if(CombatPhysics.IsSolid(overlaps[i],transform))return false;
        return true;
    }

    public bool ReleaseCast()
    {
        if(!IsCasting || Time.time<releaseAt || PlayerPauseMenu.BlocksGameplay) return false;
        int slot=castingSlot;
        var skill=Definition(slot);
        if(health!=null && health.IsDead || skill.NeedsGroundTarget &&
            !ValidateTarget(skill,committedPoint,committedRotation,out _)) { Cancel(); return false; }
        bool released=true;
        switch(skill.type)
        {
            case MageSkillType.StoneWall:
                if(wall==null) { released=false; break; }
                wall.Summon(transform,committedPoint,committedRotation,skill.duration, progression?.Stats(skill.progression?.skillId)?.protectionHits ?? 2);
                CombatBurst.Spawn(committedPoint+Vector3.up,new Color(0.8f,0.69f,0.42f),0.9f,0.3f,5);
                break;
            case MageSkillType.GraspingRoots:
                if(roots==null) { released=false; break; }
                roots.Summon(transform,committedPoint,skill.radius,skill.duration,skill.strength);
                break;
            case MageSkillType.WindGust:
                if(heldRock==null || !FindRockHover(out Vector3 launch)) { Cancel();return false; }
                heldRock.Hold(launch,1);
                Ray view=aimCamera.ViewportPointToRay(new Vector3(0.5f,0.5f));
                Vector3 aim=view.GetPoint(skill.range+5);
                float nearest=float.PositiveInfinity;
                int hits=SkillPhysics.Ray(view,skill.range+5,ref rays);
                for(int i=0;i<hits;i++)if(CombatPhysics.IsSolid(rays[i].collider,transform) && rays[i].distance<nearest)
                { nearest=rays[i].distance;aim=rays[i].point; }
                Vector3 direction=aim-heldRock.transform.position;
                if(direction.sqrMagnitude<0.01f || Vector3.Dot(direction.normalized,view.direction)<=0) { Cancel();return false; }
                heldRock.Throw(direction,skill.range,skill.strength,progression?.Stats(skill.progression?.skillId)?.damageMultiplier ?? 1,skill.duration,skill.radius);
                heldRock=null;rockReleaseRequested=false;
                RockReleased?.Invoke();
                break;
            case MageSkillType.BlinkStep:
                Vector3 old=transform.position;
                if (!ValidateTarget(skill, committedPoint, committedRotation, out _)) { released=false; break; }
                SpectralDecoy.Spawn(transform, skill.duration);
                Vector3 destination=BlinkPosition(committedPoint);
                capsule.enabled=false; transform.position=destination; capsule.enabled=true;
                GetComponent<ThirdPersonPlayerController>()?.ResetVerticalMotion();
                GetComponent<PlayerCarry>()?.RefreshAfterTeleport();
                aimCamera.GetComponent<ThirdPersonOrbitCamera>()?.RefreshAfterTeleport();
                aimCamera.GetComponent<ScrollWheelCameraZoom>()?.RefreshAfterTeleport();
                Physics.SyncTransforms();
                pulse.positionCount=2; pulse.SetPosition(0,old); pulse.SetPosition(1,destination);
                ShowPulse(skill.color,0.22f);
                CombatBurst.Spawn(old,skill.color,0.5f,0.2f,4);
                CombatBurst.Spawn(destination,skill.color,0.5f,0.2f,4);
                ApprovedMagicVisual.Blink(transform, old, destination);
                break;
            default:
                released = ReleaseNewMagic(slot, skill, committedPoint);
                break;
        }
        castingSlot=-1;
        if(released) {
            readyAt[slot]=Time.time+skill.cooldown;
            if (!MageNewMagicContent.IsNew(skill.type)) MageAudio.Play(skill.type==MageSkillType.BlinkStep ? MageSound.Blink : skill.type==MageSkillType.GraspingRoots ? MageSound.RootsCast : MageSound.StoneCast,transform.position,MageAudioLane.Feedback);
        }
        else CastCancelled?.Invoke();
        return released;
    }

    private Quaternion TargetRotation() => Quaternion.Euler(0,aimCamera.transform.eulerAngles.y+wallAngle,0);

    private void RefreshTarget()
    {
        var skill=Definition(targetingSlot);
        if(skill==null) return;
        Ray view=aimCamera.ViewportPointToRay(new Vector3(0.5f,0.5f));
        Vector3 candidate=transform.position+Vector3.ProjectOnPlane(view.direction,Vector3.up).normalized*skill.range;
        float nearest=float.PositiveInfinity;
        int count=SkillPhysics.Ray(view,skill.range+Vector3.Distance(aimCamera.transform.position,transform.position)+2,ref rays);
        for(int i=0;i<count;i++)
            if(CombatPhysics.IsSolid(rays[i].collider,transform) && rays[i].distance<nearest)
            { nearest=rays[i].distance; candidate=rays[i].point; }
        bool floor=FindGround(candidate,out Vector3 point);
        TargetPoint=floor ? point : candidate;
        string reason=RiftText.Get("gameplay.aim_at_supported_ground");
        TargetValid=floor && ValidateTarget(skill,point,TargetRotation(),out reason);
        targetHint=3;targetMessageSlot=targetingSlot;targetMessageValid=TargetValid;targetReasonKey=RiftText.SourceKey(reason);
        DrawPreview(skill,TargetPoint,TargetRotation(),TargetValid);
    }

    private bool FindGround(Vector3 candidate,out Vector3 point)
    {
        point=candidate;
        float nearest=float.PositiveInfinity;
        int count=SkillPhysics.Ray(new Ray(candidate+Vector3.up*1.2f,Vector3.down),4,ref rays);
        for(int i=0;i<count;i++)
        {
            var hit=rays[i];
            if(SkillPhysics.IsActorOrProjectile(hit.collider) || hit.collider.GetComponentInParent<SummonedStoneWall>()!=null ||
                hit.collider.GetComponentInParent<CarryStone>()!=null || hit.collider.GetComponentInParent<ExplosiveBarrel>()!=null) continue;
            if(hit.normal.y<0.82f || hit.distance>=nearest) continue;
            nearest=hit.distance; point=hit.point;
        }
        return !float.IsPositiveInfinity(nearest);
    }

    public bool ValidateTarget(MageSkillDefinition skill,Vector3 point,Quaternion rotation,out string reason)
    {
        reason="";
        if(skill.type==MageSkillType.BlinkStep && GetComponent<EndlessArenaController>() is EndlessArenaController arena && !arena.AllowsBlinkDestination(point))
        { reason=RiftText.Get("gameplay.choose_a_destination_inside_the_arena"); return false; }
        Vector3 feet=transform.TransformPoint(capsule.center)-Vector3.up*(capsule.height*0.5f);
        if(Vector3.Distance(feet,point)>skill.range+0.1f) { reason=RiftText.Get("gameplay.out_of_range"); return false; }
        if(!FindGround(point,out Vector3 ground) || Mathf.Abs(ground.y-point.y)>0.12f)
        { reason=RiftText.Get("gameplay.ground_is_too_steep_or_unsupported"); return false; }
        Vector3 origin=attacks!=null && attacks.SpellOrigin!=null ? attacks.SpellOrigin.position : transform.position;
        if(!CombatPhysics.Visible(origin,point+Vector3.up*0.12f,transform,null))
        { reason=RiftText.Get("gameplay.target_is_behind_cover"); return false; }
        if(skill.type==MageSkillType.StoneWall)
        {
            Vector3 center=point+Vector3.up*(SummonedStoneWall.Size.y*0.5f+0.03f);
            int count;
            while((count=Physics.OverlapBoxNonAlloc(center,SummonedStoneWall.Size*0.5f,overlaps,rotation,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))==overlaps.Length)
                Array.Resize(ref overlaps,overlaps.Length*2);
            for(int i=0;i<count;i++)
                if(overlaps[i].GetComponentInParent<FireProjectile>()==null && overlaps[i].GetComponentInParent<IceProjectile>()==null &&
                    overlaps[i].GetComponentInParent<EnemyProjectile>()==null)
                { reason=RiftText.Get("gameplay.wall_overlaps_an_actor_or_obstacle"); return false; }
            foreach(float x in FootprintSigns) foreach(float z in FootprintSigns)
            {
                Vector3 corner=point+rotation*new Vector3(x*SummonedStoneWall.Size.x*0.47f,0,z*SummonedStoneWall.Size.z*0.47f);
                if(!FindGround(corner,out Vector3 support) || Mathf.Abs(support.y-point.y)>0.15f)
                { reason=RiftText.Get("gameplay.wall_needs_a_flat_supported_footprint"); return false; }
            }
        }
        if(skill.type==MageSkillType.BlinkStep)
        {
            foreach(float x in FootprintSigns) foreach(float z in FootprintSigns)
                if(!FindGround(point+new Vector3(x*capsule.radius*0.8f,0,z*capsule.radius*0.8f),out var support) || Mathf.Abs(support.y-point.y)>0.15f)
                { reason=RiftText.Get("gameplay.spectral_step_needs_stable_ground"); return false; }
            Vector3 destination=BlinkPosition(point);
            CapsulePoints(destination,out Vector3 bottom,out Vector3 top);
            int count;
            while((count=Physics.OverlapCapsuleNonAlloc(bottom,top,capsule.radius+0.015f,overlaps,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))==overlaps.Length)
                Array.Resize(ref overlaps,overlaps.Length*2);
            for(int i=0;i<count;i++) if(CombatPhysics.IsSolid(overlaps[i],transform))
            { reason=RiftText.Get("gameplay.spectral_step_destination_occupied"); return false; }
            CapsulePoints(transform.position,out Vector3 fromBottom,out Vector3 fromTop);
            Vector3 travel=destination-transform.position;
            if(travel.magnitude<0.5f) { reason=RiftText.Get("gameplay.choose_a_farther_destination"); return false; }
            int hits;
            while((hits=Physics.CapsuleCastNonAlloc(fromBottom,fromTop,capsule.radius,travel.normalized,rays,
                travel.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))==rays.Length)
                Array.Resize(ref rays,rays.Length*2);
            for(int i=0;i<hits;i++) if(CombatPhysics.IsSolid(rays[i].collider,transform))
            { reason=RiftText.Get("gameplay.spectral_step_path_blocked"); return false; }
        }
        return true;
    }

    private bool FindSpectralRetreat(MageSkillDefinition skill, out Vector3 point)
    {
        point = transform.position;
        Vector3 backward = -Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        // Furthest safe capsule sweep first, then progressively shorter supported positions.
        for (float distance = skill.range; distance >= 0.5f; distance -= 0.2f)
        {
            if (FindGround(transform.position + backward * distance, out var ground) &&
                Mathf.Abs(ground.y - (transform.TransformPoint(capsule.center).y - capsule.height * 0.5f)) < 0.6f &&
                ValidateTarget(skill, ground, transform.rotation, out _)) { point = ground; return true; }
        }
        return false;
    }

    private Vector3 BlinkPosition(Vector3 ground) => ground+Vector3.up*(capsule.height*0.5f-capsule.center.y+0.06f);
    private void CapsulePoints(Vector3 position,out Vector3 bottom,out Vector3 top)
    {
        Vector3 center=position+capsule.center;
        float half=Mathf.Max(0,capsule.height*0.5f-capsule.radius);
        bottom=center-Vector3.up*half; top=center+Vector3.up*half;
    }

    private void DrawPreview(MageSkillDefinition skill,Vector3 point,Quaternion rotation,bool valid)
    {
        preview.enabled=true;
        previewProperties.SetColor("_BaseColor",valid ? skill.color : new Color(1,0.18f,0.1f));
        preview.SetPropertyBlock(previewProperties);
        if(skill.type==MageSkillType.StoneWall)
        {
            preview.positionCount=10;
            for(int i=0;i<10;i++)
            {
                int corner=i%5%4;
                Vector3 local=new Vector3(corner<2 ? -1.7f : 1.7f,i<5 ? 0.08f : 2.3f,corner==0 || corner==3 ? -0.275f : 0.275f);
                preview.SetPosition(i,point+rotation*local);
            }
        }
        else
        {
            preview.positionCount=41;
            float radius=skill.type==MageSkillType.BlinkStep ? capsule.radius+0.12f : skill.radius;
            for(int i=0;i<41;i++)
            {
                float angle=i*Mathf.PI*2/40;
                preview.SetPosition(i,point+new Vector3(Mathf.Cos(angle)*radius,0.85f,Mathf.Sin(angle)*radius));
            }
        }
    }

    private void ShowPulse(Color color,float duration)
    {
        var properties=new MaterialPropertyBlock(); properties.SetColor("_BaseColor",color);
        pulse.SetPropertyBlock(properties); pulse.enabled=true; pulseUntil=Time.time+duration;
    }

    private void OnApplicationFocus(bool focused) { if(!focused) Cancel(); }
    private void OnDisable()
    {
        Cancel();
        if(wall!=null) wall.Despawn();
        if(roots!=null) roots.gameObject.SetActive(false);
        if(pulse!=null) pulse.enabled=false;
    }
    private void OnDestroy()
    {
        DisposeNewMagicInputs();
        if(heldRock!=null)Destroy(heldRock.gameObject);
        if (effectiveSkills != null) foreach (var skill in effectiveSkills) if (skill != null) Destroy(skill);
        if(preview!=null) Destroy(preview.gameObject);
        if(pulse!=null) Destroy(pulse.gameObject);
        if(wall!=null) Destroy(wall.gameObject);
        if(roots!=null) Destroy(roots.gameObject);
    }
}
