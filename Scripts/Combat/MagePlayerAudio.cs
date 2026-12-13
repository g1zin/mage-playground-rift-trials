using UnityEngine;

[DefaultExecutionOrder(250)]
[DisallowMultipleComponent]
public sealed class MagePlayerAudio : MonoBehaviour
{
    PlayerSpellCaster caster;
    PlayerMagicShield shield;
    PlayerCombatHealth health;
    PlayerSkillProgression progression;
    ThirdPersonPlayerController movement;
    UltimateAbilityController ultimate;
    EndlessArenaController arena;
    CharacterController capsule;
    bool initialized,previousUltimate,previousDead;
    int previousLevel;
    EndlessArenaController.ArenaPhase previousPhase;
    Vector3 previousPosition;
    float stepDistance;
    bool wasGrounded;
    float airborneAt;
    void Start()
    {
        caster=GetComponent<PlayerSpellCaster>(); shield=GetComponent<PlayerMagicShield>(); health=GetComponent<PlayerCombatHealth>();
        progression=GetComponent<PlayerSkillProgression>(); movement=GetComponent<ThirdPersonPlayerController>();
        ultimate=GetComponent<UltimateAbilityController>(); arena=GetComponent<EndlessArenaController>(); capsule=GetComponent<CharacterController>();
        previousLevel=progression.Level; previousPosition=transform.position; previousPhase=arena!=null?arena.Phase:default;wasGrounded=capsule.isGrounded;
        MageAudio.Ensure(); initialized=true; Bind();
    }
    void OnEnable() { if(initialized) Bind(); }
    void Bind()
    {
        caster.CastStarted+=Charge; caster.IceCastStarted+=IceCharge; caster.FireReleased+=FireRelease; caster.IceReleased+=IceRelease;
        shield.CastStarted+=Shield; health.Damaged+=Hurt; progression.Changed+=Learn;
        movement.JumpStarted+=Jump; movement.RollStarted+=Roll;
    }
    void OnDisable()
    {
        if(!initialized) return;
        caster.CastStarted-=Charge; caster.IceCastStarted-=IceCharge; caster.FireReleased-=FireRelease; caster.IceReleased-=IceRelease;
        shield.CastStarted-=Shield; health.Damaged-=Hurt; progression.Changed-=Learn;
        movement.JumpStarted-=Jump; movement.RollStarted-=Roll;
    }
    void Local(MageSound sound) => MageAudio.Play(sound,transform.position,MageAudioLane.Feedback);
    void Charge() => Local(caster.IsArcaneCasting?MageSound.ChargeArcane:MageSound.ChargeFire);
    void IceCharge() => Local(MageSound.ChargeIce);
    void FireRelease() => Local(caster.IsArcaneCasting?MageSound.ArcaneCast:MageSound.FireCast);
    void IceRelease() => Local(MageSound.IceCast);
    void Shield() => Local(MageSound.ShieldCast);
    void Hurt() => Local(MageSound.PlayerHurt);
    void Learn(SkillProgressionDefinition definition,int rank) => MageAudio.Play(MageSound.SkillLearn,transform.position,PlayerPauseMenu.BlocksGameplay?MageAudioLane.Interface:MageAudioLane.Feedback);
    void Jump(bool _) => Local(MageSound.Jump);
    void Roll(bool _) => Local(MageSound.Roll);
    void LateUpdate()
    {
        if(!initialized) return;
        if(arena!=null && previousPhase!=arena.Phase)
        {
            if(arena.Phase==EndlessArenaController.ArenaPhase.Finished)
                MageAudio.Play(arena.VoluntaryExit?MageSound.Victory:MageSound.Defeat,transform.position,MageAudioLane.Interface);
            else if(arena.Phase==EndlessArenaController.ArenaPhase.Fighting) Local(MageSound.WaveStart);
            previousPhase=arena.Phase;
        }
        else if(arena==null && health.IsDead && !previousDead) MageAudio.Play(MageSound.Defeat,transform.position,MageAudioLane.Interface);
        previousDead=health.IsDead;
        if(PlayerPauseMenu.BlocksGameplay || Time.timeScale<=0) { previousPosition=transform.position; return; }
        if(progression.Level>previousLevel) Local(MageSound.LevelUp); previousLevel=progression.Level;
        bool active=ultimate.IsActive;
        if(active && !previousUltimate) Local(ultimate.Definition.school==MageSchool.Fire?MageSound.UltimateFire:ultimate.Definition.school==MageSchool.Frost?MageSound.UltimateFrost:MageSound.UltimateArcane);
        MageAudio.Channel(active && ultimate.Definition.school!=MageSchool.Fire?(MageSound?)(ultimate.Definition.school==MageSchool.Frost?MageSound.FrostChannel:MageSound.ArcaneChannel):null,transform.position);
        previousUltimate=active;
        if(!capsule.isGrounded && wasGrounded)airborneAt=Time.time;
        if(capsule.isGrounded&&!wasGrounded&&Time.time-airborneAt>.18f&&!health.IsDead)Local(MageSound.Land);
        wasGrounded=capsule.isGrounded;
        var delta=transform.position-previousPosition; delta.y=0; previousPosition=transform.position;
        if(!health.IsDead && movement.enabled && movement.HasMovementInput && capsule.isGrounded && !movement.IsRolling && delta.magnitude<1)
        {
            stepDistance+=delta.magnitude;
            if(stepDistance>1.35f) { stepDistance=0; MageAudio.Play(SurfaceStep(),transform.position); }
        }
        else stepDistance=0;
    }
    MageSound SurfaceStep()
    {
        var hits=Physics.RaycastAll(transform.position+Vector3.up*.2f,Vector3.down,1,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
        foreach(var hit in hits)
        {
            if(hit.collider.transform.IsChildOf(transform))continue;
            string surface=hit.collider.name.ToLowerInvariant();
            if(surface.Contains("wood")||surface.Contains("bridge")||surface.Contains("plank"))return MageSound.StepWood;
            if(surface.Contains("stone")||surface.Contains("rock")||surface.Contains("ruin")||surface.Contains("arena")||surface.Contains("path"))return MageSound.StepStone;
            return MageSound.Step;
        }
        return MageSound.Step;
    }
}
