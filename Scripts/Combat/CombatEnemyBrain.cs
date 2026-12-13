using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(EnemyHealth))]
[DisallowMultipleComponent]
public sealed partial class CombatEnemyBrain : MonoBehaviour
{
    public enum EnemyKind { GroundCrawler, FlyingSentinel }
    [SerializeField] private EnemyKind kind;
    [SerializeField] private PlayerCombatHealth player;
    [SerializeField] private EnemyProjectile projectilePrefab;
    [SerializeField, Min(0.1f)] private float rangedAttackRange = 12f;
    [UnityEngine.Serialization.FormerlySerializedAs("tripleShotSpeedMultiplier")]
    [SerializeField, Min(1f)] private float empoweredShotSpeedMultiplier = 2f;
    [SerializeField] private EnemyMine minePrefab;
    [SerializeField, Min(0.1f)] private float mineThrowRange = 12f;
    [SerializeField, Min(0.1f)] private float mineCooldown = 4f;
    [SerializeField, Range(1, 3)] private int minesPerThrow = 1;
    [SerializeField, Min(0f)] private float mineSpread = 2.8f;
    [SerializeField] private Color idleEyeColor = new Color(0.15f, 0.9f, 1f);
    [SerializeField] private Transform visual;
    [SerializeField] private Renderer eye;
    [SerializeField, Min(0.1f)] private float detectionRange = 15f;
    [SerializeField, Min(0.1f)] private float attackRange = 1.8f;
    [SerializeField, Min(0.1f)] private float attackCooldown = 1.8f;
    [SerializeField, Min(0.1f)] private float attackWindup = 0.55f;
    [SerializeField, Min(0.1f)] private float moveSpeed = 2.3f;
    [SerializeField, Min(1f)] private float leashRange = 20f;
    private EnemyHealth health;
    private NavMeshAgent agent;
    private Vector3 home;
    private Vector3 visualHome;
    private Quaternion visualRotation;
    private float nextAttack;
    private float nextMine;
    private bool firingRangedShot;
    private bool throwingMine;
    private Vector3 mineTarget;
    private float attackAt = -1f;
    private float nextPathUpdate;
    private MaterialPropertyBlock properties;
    private bool retaliating;
    private bool investigatingExplosion;
    private Vector3 explosionPosition;
    private Vector3 lastKnownPlayerPosition;
    private EnemyControlStatus control;
    private SummonedStoneWall attackWall;
    private RaycastHit[] skillHits = new RaycastHit[32];
    public bool IsGroundEnemy => kind == EnemyKind.GroundCrawler;
    public bool IsWindingUp => attackAt >= 0f;
    public bool IsRetaliating => retaliating;
    public bool IsAlerted => retaliating || investigatingExplosion;
    public bool IsThrowingMine => IsWindingUp && throwingMine;
    public bool IsFiringRangedShot => IsWindingUp && firingRangedShot;

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        if(MageAudio.IsGameplay(gameObject.scene) && GetComponent<MageEnemyAudio>()==null)gameObject.AddComponent<MageEnemyAudio>();
        agent = GetComponent<NavMeshAgent>();
        control = GetComponent<EnemyControlStatus>();
        if (control == null) control = gameObject.AddComponent<EnemyControlStatus>();
        home = transform.position;
        if (visual != null) { visualHome = visual.localPosition; visualRotation = visual.localRotation; }
        properties = new MaterialPropertyBlock();
        nextAttack = Time.time + 1f;
    }

    public void SetPlayer(PlayerCombatHealth target) { player = target; }
    public void AlertToAttack(Transform source) { if (source != null && isActiveAndEnabled && !health.IsDead) OnAttacked(source); }

    private void OnEnable() => health.Attacked += OnAttacked;

    private void OnDisable()
    {
        distraction = null;
        CancelBossAction();
        health.Attacked -= OnAttacked;
        retaliating = false;
        investigatingExplosion = false;
        CancelAttack();
        StopAgent();
    }

    private void OnAttacked(Transform source)
    {
        var attacker = source.GetComponentInParent<PlayerCombatHealth>();
        if (attacker == null || attacker.IsDead || !attacker.isActiveAndEnabled) return;
        player = attacker;
        retaliating = true;
        lastKnownPlayerPosition = attacker.transform.position;
        nextPathUpdate = 0f;
        if (control == null || !control.IsFrozen) Face(lastKnownPlayerPosition, true);
        AnimateVisual();
    }

    public void AlertToExplosion(Vector3 origin)
    {
        if (!isActiveAndEnabled || health.IsDead || player == null || player.IsDead || !player.isActiveAndEnabled) return;
        investigatingExplosion = true;
        explosionPosition = origin;
        nextPathUpdate = 0f;
        if (!retaliating) Face(origin, true);
        AnimateVisual();
    }

    private void Face(Vector3 position, bool immediately = false)
    {
        Vector3 planar = Vector3.ProjectOnPlane(position - transform.position, Vector3.up);
        if (planar.sqrMagnitude < 0.001f) return;
        Quaternion rotation = Quaternion.LookRotation(planar);
        transform.rotation = immediately ? rotation : Quaternion.Slerp(transform.rotation, rotation, Time.deltaTime * 6f);
    }

    private Transform distraction;
    public bool IsDistracted => distraction != null;
    public void Distract(Transform decoy)
    {
        if (decoy == null || health.IsDead || !gameObject.activeInHierarchy) return;
        enabled = true;
        distraction = decoy; InterruptAttack(); nextPathUpdate = 0;
    }
    private void Update()
    {
        if (PlayerPauseMenu.BlocksGameplay || Time.deltaTime <= 0f) { StopAgent(); return; }
        if (health.IsDead) return;
        if (distraction != null && player != null && !player.IsDead)
        {
            AnimateVisual();
            if (control.IsFrozen || control.IsStaggered) { StopAgent(); return; }
            if (agent != null && agent.enabled) agent.speed = moveSpeed * control.MovementMultiplier;
            Face(distraction.position);
            if (Vector3.Distance(transform.position, distraction.position) > attackRange)
            {
                if (IsGroundEnemy) Navigate(distraction.position);
                else FlyTowards(new Vector3(distraction.position.x, home.y, distraction.position.z));
            }
            else StopAgent();
            // An illusory target holds attention without dealing phantom damage to the player.
            return;
        }
        if (UpdateBossAction()) return;
        AnimateVisual();
        if (player == null || player.IsDead || !player.isActiveAndEnabled)
        { retaliating = false; investigatingExplosion = false; CancelAttack(); StopAgent(); return; }
        if (control != null && (control.IsStaggered || control.IsFrozen)) { CancelAttack(); StopAgent(); return; }
        if (agent != null && agent.enabled) agent.speed = moveSpeed * (control != null ? control.MovementMultiplier : 1);
        Vector3 delta = player.transform.position - transform.position;
        float distance = delta.magnitude;
        bool inTerritory = Vector3.Distance(player.transform.position, home) <= leashRange;
        bool canNotice = retaliating || (distance <= detectionRange && (inTerritory || investigatingExplosion));
        bool seesPlayer = canNotice &&
            CombatPhysics.Visible(health.DamagePoint, player.transform.position, transform, player.transform);
        var blockingWall = canNotice && !seesPlayer ? FindBlockingWall(player.transform.position) : null;
        if (blockingWall != null) { RespondToWall(blockingWall); return; }
        if (attackWall != null) { attackWall = null; CancelAttack(); }
        if (seesPlayer && investigatingExplosion) { retaliating = true; investigatingExplosion = false; }
        if (!seesPlayer)
        {
            CancelAttack();
            Vector3 destination = retaliating ? lastKnownPlayerPosition : investigatingExplosion ? explosionPosition : home;
            if (IsAlerted) Face(destination);
            if (kind == EnemyKind.GroundCrawler) Navigate(destination);
            else { destination.y = home.y; FlyTowards(destination); }
            return;
        }
        if (bossAttacks && health.IsBoss) retaliating = true;
        lastKnownPlayerPosition = player.transform.position;
        Vector3 planar = Vector3.ProjectOnPlane(delta, Vector3.up);
        Face(player.transform.position);
        if (IsWindingUp)
        {
            StopAgent();
            if (Time.time >= attackAt)
            {
                if (throwingMine) ThrowMine();
                else if (firingRangedShot || kind == EnemyKind.FlyingSentinel) Shoot();
                else if (distance <= attackRange && Mathf.Abs(delta.y) <= 1.6f) player.TakeHit();
                if (throwingMine) nextMine = Time.time + mineCooldown;
                else nextAttack = Time.time + attackCooldown;
                CancelAttack();
            }
            return;
        }
        if (kind == EnemyKind.GroundCrawler)
        {
            if (distance > attackRange || Mathf.Abs(delta.y) > 1.6f) Navigate(player.transform.position);
            else StopAgent();
        }
        else
        {
            // Preserve a hovering altitude, approach distant targets, and retreat from nearby ones.
            Vector3 destination = transform.position;
            if (planar.magnitude > 9f) destination += planar.normalized * 2f;
            else if (planar.magnitude < 6f) destination -= planar.normalized * 2f;
            destination.y = home.y;
            FlyTowards(destination);
        }
        if (TryStartBossAction(distance)) return;
        if (kind == EnemyKind.GroundCrawler && distance <= attackRange && Time.time >= nextAttack && Mathf.Abs(delta.y) <= 1.6f)
        {
            throwingMine = false;
            attackAt = Time.time + attackWindup;
        }
        else if (kind == EnemyKind.GroundCrawler && minePrefab != null && distance > attackRange &&
            distance <= mineThrowRange && Time.time >= nextMine)
        {
            throwingMine = true;
            mineTarget = player.transform.position;
            attackAt = Time.time + attackWindup;
            StopAgent();
        }
        else if (projectilePrefab != null && distance <= (kind == EnemyKind.FlyingSentinel ? attackRange : rangedAttackRange) && Time.time >= nextAttack)
        {
            firingRangedShot = true;
            attackAt = Time.time + attackWindup;
            StopAgent();
        }
    }

    private void Navigate(Vector3 destination)
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
        if (control != null && control.MovementMultiplier <= 0) { StopAgent(); return; }
        agent.isStopped = false;
        if (Time.time < nextPathUpdate) return;
        nextPathUpdate = Time.time + 0.2f;
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        if (NavMesh.SamplePosition(destination, out NavMeshHit hit, 2f, filter))
            agent.SetDestination(hit.position);
        else agent.ResetPath();
    }

    private void StopAgent()
    {
        if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
    }

    private void FlyTowards(Vector3 destination)
    {
        Vector3 delta = destination - transform.position;
        float distance = Mathf.Min(delta.magnitude, moveSpeed * (control != null ? control.MovementMultiplier : 1) * Time.deltaTime);
        if (distance < 0.0001f) return;
        // Sweep the solid hull to avoid flying through walls and scenery.
        foreach (RaycastHit hit in Physics.SphereCastAll(health.DamagePoint, 0.55f, delta.normalized,
            distance + 0.08f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (CombatPhysics.IsSolid(hit.collider, transform)) return;
        transform.position += delta.normalized * distance;
    }

    private void Shoot(float speedMultiplier = 1f, Vector3? targetPoint = null, Transform targetTransform = null)
    {
        if (projectilePrefab == null) return;
        Vector3 origin = health.DamagePoint + transform.forward * (0.9f * Mathf.Max(1f, transform.lossyScale.z));
        Vector3 direction = (targetPoint ?? player.transform.position) - origin;
        if (direction.sqrMagnitude < 0.001f ||
            !CombatPhysics.Visible(health.DamagePoint, origin, transform, targetTransform != null ? targetTransform : player.transform)) return;
        foreach (Collider shape in Physics.OverlapSphere(origin, 0.18f, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
            if (CombatPhysics.IsSolid(shape, transform)) return;
        Quaternion aim = Quaternion.LookRotation(direction);
        EnemyProjectile shot = Instantiate(projectilePrefab, origin, aim);
        shot.Launch(transform, speedMultiplier);
    }

    private void ThrowMine()
    {
        if (minePrefab == null) return;
        Vector3 origin = transform.TransformPoint(new Vector3(0f, 1.2f, 0.8f));
        if (!CombatPhysics.Visible(health.DamagePoint, origin, transform, player.transform)) return;
        foreach (Collider shape in Physics.OverlapSphere(origin, 0.16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (CombatPhysics.IsSolid(shape, transform)) return;
        Vector3 forward = Vector3.ProjectOnPlane(mineTarget - transform.position, Vector3.up).normalized;
        Vector3 spread = Vector3.Cross(Vector3.up, forward) * mineSpread;
        int count = Mathf.Clamp(minesPerThrow, 1, 3);
        for (int i = 0; i < count; i++)
        {
            float offset = i - (count - 1) * 0.5f;
            EnemyMine mine = Instantiate(minePrefab, origin, Quaternion.identity);
            mine.Launch(transform, mineTarget + spread * offset);
        }
    }

    private void CancelAttack() { attackAt = -1f; throwingMine = false; firingRangedShot = false; }

    public void InterruptAttack()
    {
        CancelBossAction();
        CancelAttack();
        nextAttack = Mathf.Max(nextAttack, Time.time + 0.8f);
        nextMine = Mathf.Max(nextMine, Time.time + 0.8f);
        StopAgent();
    }

    public bool TryDisplace(Vector3 displacement)
    {
        if (health.IsDead || displacement.sqrMagnitude < 0.0001f) return false;
        float radius = 0.55f * Mathf.Max(1,transform.lossyScale.x);
        float distance = displacement.magnitude;
        int count;
        while ((count = Physics.SphereCastNonAlloc(health.DamagePoint,radius,displacement.normalized,skillHits,
            distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) == skillHits.Length)
            System.Array.Resize(ref skillHits,skillHits.Length*2);
        for(int i=0;i<count;i++) if(CombatPhysics.IsSolid(skillHits[i].collider,transform))
            distance=Mathf.Min(distance,Mathf.Max(0,skillHits[i].distance-0.08f));
        if(distance<0.02f) return false;
        Vector3 destination=transform.position+displacement.normalized*distance;
        if(kind==EnemyKind.GroundCrawler)
        {
            if(agent==null || !agent.enabled || !agent.isOnNavMesh) return false;
            var filter=new NavMeshQueryFilter { agentTypeID=agent.agentTypeID,areaMask=agent.areaMask };
            if(!NavMesh.SamplePosition(destination,out NavMeshHit hit,0.65f,filter) || Mathf.Abs(hit.position.y-transform.position.y)>0.5f)
                return false;
            agent.Move(hit.position-transform.position);
        }
        else transform.position=destination;
        nextPathUpdate=0;
        return true;
    }

    private SummonedStoneWall FindBlockingWall(Vector3 destination)
    {
        Vector3 delta=destination-health.DamagePoint;
        int count=SkillPhysics.Ray(new Ray(health.DamagePoint,delta.normalized),delta.magnitude,ref skillHits);
        float nearest=float.PositiveInfinity;
        SummonedStoneWall result=null;
        for(int i=0;i<count;i++)
        {
            var hit=skillHits[i];
            if(!CombatPhysics.IsSolid(hit.collider,transform) || hit.collider.GetComponentInParent<EnemyHealth>()!=null ||
                hit.collider.GetComponentInParent<PlayerCombatHealth>()!=null || hit.distance>=nearest) continue;
            nearest=hit.distance; result=hit.collider.GetComponentInParent<SummonedStoneWall>();
        }
        return result!=null && result.IsAlive ? result : null;
    }

    private void RespondToWall(SummonedStoneWall wall)
    {
        if(attackWall!=wall) { CancelAttack(); attackWall=wall; }
        Vector3 closest=wall.Bounds.ClosestPoint(health.DamagePoint);
        float distance=Vector3.Distance(closest,health.DamagePoint);
        Face(wall.DamagePoint);
        if(IsWindingUp)
        {
            StopAgent();
            if(Time.time<attackAt) return;
            if(firingRangedShot) Shoot(targetPoint:wall.DamagePoint,targetTransform:wall.transform);
            else if(distance<=attackRange) wall.ReceiveHit(SummonHitType.Normal);
            nextAttack=Time.time+attackCooldown;
            CancelAttack();
            return;
        }
        if(kind==EnemyKind.GroundCrawler && distance>attackRange)
        {
            Vector3 away=Vector3.ProjectOnPlane(transform.position-wall.DamagePoint,Vector3.up).normalized;
            Navigate(wall.Bounds.ClosestPoint(transform.position)+away*0.9f);
        }
        if(kind==EnemyKind.FlyingSentinel && distance>rangedAttackRange)
            FlyTowards(new Vector3(wall.DamagePoint.x,home.y,wall.DamagePoint.z));
        if(Time.time<nextAttack) return;
        if(kind==EnemyKind.GroundCrawler && distance<=attackRange) firingRangedShot=false;
        else if(projectilePrefab!=null && distance<=rangedAttackRange) firingRangedShot=true;
        else return;
        attackAt=Time.time+attackWindup;
        StopAgent();
    }

    private void AnimateVisual()
    {
        if (visual != null && (control == null || !control.IsFrozen))
        {
            float bob = kind == EnemyKind.FlyingSentinel ? Mathf.Sin(Time.time * 3f) * 0.12f :
                (agent != null && agent.velocity.sqrMagnitude > 0.1f ? Mathf.Abs(Mathf.Sin(Time.time * 9f)) * 0.06f : 0f);
            visual.localPosition = visualHome + Vector3.up * bob;
            if (kind == EnemyKind.GroundCrawler)
            {
                float progress = IsWindingUp ? Mathf.Clamp01(1f - (attackAt - Time.time) / attackWindup) : 0f;
                visual.localRotation = visualRotation * Quaternion.Euler(throwingMine ? -22f * Mathf.Sin(progress * Mathf.PI) : 0f, 0f, 0f);
            }
        }
        if (eye != null)
        {
            Color color = control != null && control.IsFrozen ? new Color(0.3f, 0.9f, 1f) : IsWindingUp ? new Color(1f, 0.15f, 0.03f) :
                control != null && control.IsRooted ? new Color(0.35f,1f,0.12f) : IsAlerted ? new Color(1f, 0.65f, 0.08f) : idleEyeColor;
            properties.SetColor("_BaseColor", color);
            properties.SetColor("_EmissionColor", color * (IsWindingUp ? 4f : 1f));
            eye.SetPropertyBlock(properties);
        }
    }
}
