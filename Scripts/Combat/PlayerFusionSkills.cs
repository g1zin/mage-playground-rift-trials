using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class PlayerFusionSkills : MonoBehaviour
{
    public MageFusionCatalog Catalog { get; private set; }
    public string Equipped { get; private set; }
    public InputAction Action { get; private set; }
    public GameplayFusionEffect ActiveEffect { get; private set; }
    public bool HasActiveEffect=>ActiveEffect!=null&&ActiveEffect.isActiveAndEnabled;
    public bool SlotUnlocked=>progression!=null&&progression.Level>=MageFusionCatalog.UnlockLevel;
    string feedbackKey;
    public string Feedback { get => feedbackKey==null?null:RiftText.Resolve(feedbackKey); private set => feedbackKey=RiftText.SourceKey(value); }
    public float FeedbackUntil { get; private set; }
    readonly Dictionary<string,float> readyAt=new Dictionary<string,float>();
    PlayerSkillProgression progression;
    public MageFusionCatalog.Recipe Definition=>Catalog?.Find(Equipped);
    public float CooldownRemaining(string id)=>id!=null&&readyAt.TryGetValue(id,out float time)?Mathf.Max(0,time-Time.time):0;
    public bool Learned(string id)=>Catalog?.Find(id) is MageFusionCatalog.Recipe r&&progression.TalentRank(r.TalentId)>0;
    void Awake()
    {
        progression=GetComponent<PlayerSkillProgression>();Catalog=progression?.TalentTree?.fusions;
        if(GetComponent<PlayerRunSession>()==null||Catalog==null||!Catalog.Validate(out _)){enabled=false;return;}
        Action=new InputAction("Fusion slot",InputActionType.Button,"<Keyboard>/g");
        foreach(var r in Catalog.recipes)readyAt[r.id]=0;
    }
    void OnEnable()=>Action?.Enable();
    void OnDisable(){Action?.Disable();if(ActiveEffect!=null)Destroy(ActiveEffect.gameObject);}
    void OnDestroy()=>Action?.Dispose();
    public bool TryEquipFromMenu(string id)
    {
        if(!SlotUnlocked||GetComponent<PlayerAbilityLoadout>()?.CanEditFromMenu(out _)!=true)return false;
        if(id!=null&&(!Learned(id)||!MageFusionCatalog.Ingredients(Catalog.Find(id),progression,out _)))return false;
        Equipped=id;return true;
    }
    public int Power(MageFusionCatalog.Recipe r)=>Mathf.Clamp(Mathf.Max(progression.Rank(r.first),progression.Rank(r.second)),1,3);
    public float Damage(MageFusionCatalog.Recipe r)=>r.damage*Mathf.Max(progression.Stats(r.first)?.damageMultiplier??1,progression.Stats(r.second)?.damageMultiplier??1);
    public float Cooldown(MageFusionCatalog.Recipe r)=>r.cooldown*Mathf.Min(progression.Stats(r.first)?.cooldownMultiplier??1,progression.Stats(r.second)?.cooldownMultiplier??1);
    void Tell(string reason){Feedback=reason;FeedbackUntil=Time.unscaledTime+3;}
    public bool CanCast(out string reason)
    {
        reason=RiftText.Get("gameplay.select_a_fusion_in_esc_talents_combinations");
        if(!SlotUnlocked){reason=RiftText.Get("gameplay.the_combination_slot_unlocks_at_level_15");return false;}
        if(!isActiveAndEnabled||Definition==null||!Learned(Equipped))return false;
        if(!MageFusionCatalog.Ingredients(Definition,progression,out reason))return false;
        if(PlayerPauseMenu.BlocksGameplay||Time.timeScale<=0||GetComponent<PlayerCombatHealth>()?.IsDead!=false)
        {reason=RiftText.Get("gameplay.casting_unavailable");return false;}
        var shield=GetComponent<PlayerMagicShield>();
        if(HasActiveEffect||GetComponent<ThirdPersonPlayerController>()?.IsRolling==true||GetComponent<PlayerSpellCaster>()?.IsCasting==true||
            GetComponent<PlayerMageSkills>()?.IsBusy==true||GetComponent<MageUltimateEffect>()?.BlocksPlayerActions==true||shield!=null&&(shield.IsCasting||shield.IsRaised))
        {reason=RiftText.Get("gameplay.finish_your_current_action");return false;}
        if(CooldownRemaining(Equipped)>0){reason=RiftText.Get("gameplay.fusion_on_cooldown");return false;}
        reason=null;return true;
    }
    public static bool Ground(Vector3 candidate,Transform owner,out Vector3 point)
    {
        point=candidate;float nearest=float.PositiveInfinity;bool found=false;
        foreach(var hit in Physics.RaycastAll(candidate+Vector3.up*3,Vector3.down,7,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            if(CombatPhysics.IsSolid(hit.collider,owner)&&!SkillPhysics.IsActorOrProjectile(hit.collider)&&hit.normal.y>.55f&&hit.distance<nearest)
            {point=hit.point;nearest=hit.distance;found=true;}
        return found;
    }
    public bool TryCastAt(Vector3 point)
    {
        if(!CanCast(out string reason)){Tell(reason);return false;}
        var source=GetComponent<PlayerSpellCaster>();Vector3 from=source.SpellOrigin!=null?source.SpellOrigin.position:transform.position+Vector3.up*1.4f;
        if(Vector3.Distance(transform.position,point)>Definition.range||!Ground(point,transform,out point)||
            !CombatPhysics.Visible(transform.position+Vector3.up*1.2f,point+Vector3.up*.25f,transform,null))
        {Tell(RiftText.Get("gameplay.choose_visible_ground_within_range"));return false;}
        Vector3 clone=VFXLab.Fusion.UnifiedFusionVisual.ClonePoint(from,point);
        if(Definition.form==VFXLab.Fusion.FusionForm.FireClone&&(!Ground(clone,transform,out clone)||
            !CombatPhysics.Visible(from,clone+Vector3.up,transform,null)||!CloneSpace(clone)))
        {Tell(RiftText.Get("gameplay.no_safe_space_for_the_projection"));return false;}
        ActiveEffect=GameplayFusionEffect.Cast(this,Definition,from,point,clone);
        if(ActiveEffect==null)return false;
        readyAt[Equipped]=Time.time+Cooldown(Definition);
        GetComponent<PlayerAbilityLoadout>()?.NotifyFusionCast();
        Tell(Definition.LocalizedTitle());return true;
    }
    bool CloneSpace(Vector3 point)
    {
        foreach(var collider in Physics.OverlapCapsule(point+Vector3.up*.4f,point+Vector3.up*1.7f,.35f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            if(CombatPhysics.IsSolid(collider,transform))return false;
        return true;
    }
    void Update()
    {
        if(Action==null||!Application.isFocused||Cursor.lockState!=CursorLockMode.Locked||!Action.WasPressedThisFrame())return;
        if(!CanCast(out var reason)){Tell(reason);return;}
        var camera=GetComponent<PlayerSpellCaster>()?.AimCamera;if(camera==null)return;
        var ray=camera.ViewportPointToRay(new Vector3(.5f,.5f));RaycastHit? nearest=null;
        foreach(var hit in Physics.RaycastAll(ray,Definition.range+Vector3.Distance(ray.origin,transform.position),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            if(CombatPhysics.IsSolid(hit.collider,transform)&&(!nearest.HasValue||hit.distance<nearest.Value.distance))nearest=hit;
        if(nearest.HasValue)TryCastAt(nearest.Value.point);else Tell(RiftText.Get("gameplay.aim_at_the_ground_or_a_target_within_range"));
    }
    internal MageRunSnapshot.FusionCooldown[] CaptureCooldowns()
    {
        var values=new List<MageRunSnapshot.FusionCooldown>();foreach(var r in Catalog.recipes)
            values.Add(new MageRunSnapshot.FusionCooldown{id=r.id,remaining=CooldownRemaining(r.id)});return values.ToArray();
    }
    internal void RestoreRun(MageRunSnapshot snapshot)
    {
        Equipped=snapshot.fusion;
        foreach(var item in snapshot.fusionCooldowns)readyAt[item.id]=Time.time+item.remaining;
    }
    internal bool ValidateSnapshot(MageRunSnapshot snapshot)
    {
        if(snapshot.fusionCooldowns==null)return false;
        bool LearnedInSnapshot(string id)
        {
            var recipe=Catalog.Find(id);if(recipe==null)return false;
            foreach(var t in snapshot.talents)if(t.id==recipe.TalentId&&t.purchases==1)return true;return false;
        }
        if(snapshot.fusion!=null&&!LearnedInSnapshot(snapshot.fusion))return false;
        var ids=new HashSet<string>();
        foreach(var item in snapshot.fusionCooldowns)
            if(item==null||Catalog.Find(item.id)==null||!ids.Add(item.id)||!float.IsFinite(item.remaining)||item.remaining<0||
                item.remaining>0&&!LearnedInSnapshot(item.id))return false;
        return snapshot.fusionCooldowns.Length==0?snapshot.fusion==null:snapshot.fusionCooldowns.Length==Catalog.recipes.Length;
    }
}
