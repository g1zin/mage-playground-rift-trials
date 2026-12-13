using UnityEngine;
using UnityEngine.AI;

public sealed partial class CombatEnemyBrain
{
    // Opt-in on the playground boss instance; existing prefabs keep their behaviour.
    [SerializeField] private bool bossAttacks;
    [SerializeField, Min(.05f)] private float bossShotInterval = .25f;
    [SerializeField, Min(1)] private float bossBurstCooldown = 4f;
    [SerializeField, Min(1)] private float bossLeapCooldown = 7f;
    [SerializeField, Min(1)] private float bossLeapRange = 18f;
    [SerializeField, Min(.1f)] private float bossLeapRadius = 3.5f;
    [SerializeField, Min(.1f)] private float bossLeapHeight = 4f;
    [SerializeField, Min(.1f)] private float bossLeapDuration = .85f;
    private enum BossAction { None, Burst, LeapWindup, Airborne }
    private BossAction bossAction;
    private float bossActionAt, nextBossBurst, nextBossLeap, leapElapsed;
    private int bossShots;
    private Vector3 leapStart, leapTarget, leapSafe;
    private bool savedUpdatePosition, savedUpdateRotation;
    private LineRenderer leapMarker;
    private Material leapMarkerMaterial;
    public bool IsBossLeaping => bossAction == BossAction.Airborne;
    public bool IsBossBursting => bossAction == BossAction.Burst;

    private bool TryStartBossAction(float distance)
    {
        if (!bossAttacks || !health.IsBoss) return false;
        if (distance >= 5f && distance <= bossLeapRange && Time.time >= nextBossLeap &&
            (control == null || !control.IsRooted) && TryLeapTarget())
        {
            CancelAttack(); StopAgent();
            bossAction = BossAction.LeapWindup; bossActionAt = Time.time + .9f;
            nextBossLeap = Time.time + bossLeapCooldown;
            ShowLeapMarker();
            return true;
        }
        if (projectilePrefab != null && distance <= rangedAttackRange && Time.time >= nextBossBurst)
        {
            CancelAttack(); StopAgent();
            bossAction = BossAction.Burst; bossShots = 0; bossActionAt = Time.time + .65f;
            nextBossBurst = Time.time + bossBurstCooldown;
            CombatBurst.Spawn(health.DamagePoint, new Color(.7f,.25f,1f), .7f, .6f, 3);
            return true;
        }
        return false;
    }

    private bool TryLeapTarget()
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        if (!NavMesh.SamplePosition(player.transform.position, out var hit, 2.5f, filter) ||
            NavMesh.Raycast(transform.position, hit.position, out _, filter)) return false;
        // Use the boss-sized NavMesh, and reject any solid obstruction along the arc.
        leapStart = transform.position; leapTarget = hit.position; leapSafe = leapStart;
        Vector3 from = leapStart;
        for (int i=1;i<=16;i++)
        {
            Vector3 to = LeapPoint(i/16f);
            if (!LeapSegmentClear(from,to)) return false;
            from=to;
        }
        return true;
    }

    private Vector3 LeapPoint(float t) => Vector3.Lerp(leapStart, leapTarget, t) +
        Vector3.up * (4f * bossLeapHeight * t * (1f-t));

    private bool LeapSegmentClear(Vector3 from, Vector3 to)
    {
        Vector3 delta=to-from;
        if(delta.sqrMagnitude<.000001f)return true;
        // Sweep the torso above the walkable floor. Player and enemies are damage targets, not cover.
        float radius = agent != null ? agent.radius : .8f;
        Vector3 offset = Vector3.up * (radius + .2f);
        foreach(var hit in Physics.SphereCastAll(from+offset,radius,delta.normalized,delta.magnitude,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            if(CombatPhysics.IsSolid(hit.collider,transform) &&
                hit.collider.GetComponentInParent<PlayerCombatHealth>()==null &&
                hit.collider.GetComponentInParent<EnemyHealth>()==null) return false;
        return true;
    }

    private bool UpdateBossAction()
    {
        if (bossAction == BossAction.None) return false;
        if (player == null || player.IsDead || !player.isActiveAndEnabled ||
            control != null && (control.IsFrozen || control.IsStaggered))
        { CancelBossAction(); return true; }
        if (PlayerPauseMenu.BlocksGameplay || Time.deltaTime <= 0) return true;
        AnimateVisual();
        if (bossAction == BossAction.Airborne)
        {
            leapElapsed += Time.deltaTime;
            float t=Mathf.Clamp01(leapElapsed/bossLeapDuration);
            Vector3 point=LeapPoint(t);
            if(!LeapSegmentClear(transform.position,point)) { CancelBossAction(); return true; }
            transform.position=point;
            var filter=new NavMeshQueryFilter { agentTypeID=agent.agentTypeID,areaMask=agent.areaMask };
            if(NavMesh.SamplePosition(Vector3.Lerp(leapStart,leapTarget,t),out var floor,.5f,filter)) leapSafe=floor.position;
            if(t>=1f)
            {
                RestoreLeapAgent(leapTarget);
                bossAction=BossAction.None; ClearLeapMarker();
                CombatBurst.Spawn(leapTarget+Vector3.up*.2f,new Color(1f,.25f,.04f),bossLeapRadius,.5f,12);
                Vector3 delta=player.transform.position-leapTarget;
                if(Vector3.ProjectOnPlane(delta,Vector3.up).sqrMagnitude<=bossLeapRadius*bossLeapRadius &&
                    Mathf.Abs(delta.y)<=2.5f && CombatPhysics.Visible(leapTarget+Vector3.up*.6f,
                        player.transform.position,transform,player.transform)) player.TakeHit();
                nextAttack=Time.time+.8f;nextBossBurst=Mathf.Max(nextBossBurst,Time.time+.8f);
            }
            return true;
        }
        StopAgent(); Face(player.transform.position);
        if(Time.time<bossActionAt)return true;
        if(bossAction==BossAction.Burst)
        {
            if(!CombatPhysics.Visible(health.DamagePoint,player.transform.position,transform,player.transform))
            { CancelBossAction(); return true; }
            Shoot(empoweredShotSpeedMultiplier);
            bossShots++;
            bossActionAt=Time.time+bossShotInterval;
            if(bossShots>=3){bossAction=BossAction.None;nextAttack=Time.time+.7f;}
        }
        else
        {
            if(control!=null && control.IsRooted){CancelBossAction();return true;}
            if(agent==null || !agent.enabled || !agent.isOnNavMesh){CancelBossAction();return true;}
            savedUpdatePosition=agent.updatePosition;savedUpdateRotation=agent.updateRotation;
            agent.updatePosition=false;agent.updateRotation=false;
            leapStart=transform.position;leapSafe=leapStart;leapElapsed=0;
            bossAction=BossAction.Airborne;
        }
        return true;
    }

    private void RestoreLeapAgent(Vector3 position)
    {
        if(agent==null)return;
        if(agent.enabled && agent.isOnNavMesh) agent.Warp(position);
        transform.position=position;
        agent.updatePosition=savedUpdatePosition;agent.updateRotation=savedUpdateRotation;
        nextPathUpdate=0;
    }

    private void CancelBossAction()
    {
        if(bossAction==BossAction.Airborne)RestoreLeapAgent(leapSafe);
        bossAction=BossAction.None;ClearLeapMarker();
    }

    private void ShowLeapMarker()
    {
        var root=new GameObject("Boss leap - impact warning");
        leapMarker=root.AddComponent<LineRenderer>();
        leapMarkerMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        leapMarkerMaterial.SetColor("_BaseColor",new Color(1f,.25f,.02f));
        leapMarker.sharedMaterial=leapMarkerMaterial;leapMarker.useWorldSpace=true;
        leapMarker.loop=true;leapMarker.widthMultiplier=.12f;leapMarker.positionCount=48;
        for(int i=0;i<48;i++){float a=i*Mathf.PI*2/48;leapMarker.SetPosition(i,leapTarget+
            new Vector3(Mathf.Cos(a)*bossLeapRadius,.06f,Mathf.Sin(a)*bossLeapRadius));}
    }
    private void ClearLeapMarker()
    {
        if(leapMarker!=null)Destroy(leapMarker.gameObject);
        if(leapMarkerMaterial!=null)Destroy(leapMarkerMaterial);
        leapMarker=null;leapMarkerMaterial=null;
    }
}
