using UnityEngine;

// Observes AI transitions; it never changes attacks, awareness, health or animation timing.
[DisallowMultipleComponent]
public sealed class MageEnemyAudio : MonoBehaviour
{
    CombatEnemyBrain brain;
    EnemyHealth health;
    bool winding,leaping,bursting;
    float nextAlert,nextStep;
    Vector3 previous;
    void Start(){brain=GetComponent<CombatEnemyBrain>();health=GetComponent<EnemyHealth>();previous=transform.position;}
    void LateUpdate()
    {
        if(brain==null||health==null||health.IsDead||!brain.isActiveAndEnabled||PlayerPauseMenu.BlocksGameplay||Time.deltaTime<=0)return;
        bool threat=brain.IsAlerted||brain.IsWindingUp||brain.IsBossBursting||brain.IsBossLeaping;
        bool alert=threat&&Time.time>=nextAlert;
        if(alert)
        {
            MageAudio.Play(health.IsBoss?MageSound.BossRoar:brain.IsGroundEnemy?MageSound.EnemyAlert:MageSound.FlyingAlert,health.DamagePoint);
            nextAlert=Time.time+10;
        }
        if(brain.IsWindingUp&&!winding&&!alert)MageAudio.Play(health.IsBoss?MageSound.BossRoar:MageSound.EnemyAttack,health.DamagePoint, strength:health.IsBoss?.85f:.65f);
        if(health.IsBoss && (brain.IsBossBursting&&!bursting||brain.IsBossLeaping&&!leaping) && !alert)
            MageAudio.Play(MageSound.BossRoar,health.DamagePoint);
        if(leaping&&!brain.IsBossLeaping)MageAudio.Play(MageSound.BossLand,transform.position);
        winding=brain.IsWindingUp;leaping=brain.IsBossLeaping;bursting=brain.IsBossBursting;
        float moved=Vector3.ProjectOnPlane(transform.position-previous,Vector3.up).magnitude;previous=transform.position;
        if(brain.IsGroundEnemy&&moved>.01f&&moved<1&&Time.time>=nextStep)
        {MageAudio.Play(MageSound.StepStone,transform.position,strength:.35f);nextStep=Time.time+.65f;}
    }
}
