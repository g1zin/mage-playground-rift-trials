using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class RockImpactProjectile : MonoBehaviour
{
    private Transform owner;
    private Vector3 direction;
    private float remaining, strength, damage;
    private float stunDuration = 3f;
    private float impactRadius = 3f;
    private readonly System.Collections.Generic.HashSet<EnemyHealth> affected = new System.Collections.Generic.HashSet<EnemyHealth>();
    private bool inFlight;
    private Vector3 ground;
    private Transform visual;
    public const float CollisionRadius=0.65f;
    public bool IsInFlight => inFlight;
    public static RockImpactProjectile Raise(Transform owner,Vector3 ground,GameObject prefab=null)
    {
        var root=prefab!=null ? Instantiate(prefab) : new GameObject("Impacto Rochoso / levitating boulder");
        SceneManager.MoveGameObjectToScene(root,owner.gameObject.scene);
        var rock=root.GetComponent<RockImpactProjectile>() ?? root.AddComponent<RockImpactProjectile>();
        rock.owner=owner;rock.ground=ground;rock.inFlight=false;
        if(root.transform.childCount==0)RockImpactGeometry.CreateVisual(root.transform);
        rock.visual=root.transform.GetChild(0);
        var approved=ApprovedMagicVisual.Attach("RockImpact",root.transform);
        if(approved!=null)rock.visual=approved.transform;
        root.AddComponent<MageRockReadability>().Initialize(rock,approved);
        root.transform.position=ground-Vector3.up*0.55f;
        CombatBurst.Spawn(ground,new Color(0.45f,0.42f,0.34f),0.85f,0.35f,5,false);
        return rock;
    }
    public void Hold(Vector3 hover,float progress)
    {
        float emerge=Mathf.SmoothStep(0,1,Mathf.Clamp01(progress));
        transform.position=Vector3.Lerp(ground-Vector3.up*0.55f,hover,emerge);
        if(progress>=1)transform.position+=Vector3.up*(Mathf.Sin(Time.time*2.5f)*0.045f);
        if(visual!=null)visual.Rotate(new Vector3(4,12,3)*Time.deltaTime,Space.Self);
    }
    public void Throw(Vector3 direction,float range,float strength,float damage,float stunDuration = 3f,float impactRadius = 3f)
    {
        this.direction=direction.normalized;remaining=range;this.strength=strength;this.damage=damage;
        this.stunDuration=Mathf.Max(0f,stunDuration);this.impactRadius=Mathf.Max(0f,impactRadius);inFlight=true;
    }
    private RaycastHit[] hits = new RaycastHit[16];
    private Collider[] overlaps = new Collider[16];
    public static void Launch(Transform owner, Vector3 origin, Vector3 direction, float range, float strength, float damage)
    {
        var rock=Raise(owner,origin);
        rock.transform.position=origin;rock.Throw(direction,range,strength,damage);
    }
    private void Update()
    {
        if (owner == null || owner.GetComponent<PlayerCombatHealth>()?.IsDead == true) { Destroy(gameObject); return; }
        if(!inFlight)return;
        if(visual!=null)visual.Rotate(new Vector3(110,60,45)*Time.deltaTime,Space.Self);
        float step = Mathf.Min(remaining, 22 * Time.deltaTime);
        if (step <= 0) { if(remaining<=0)Destroy(gameObject); return; }
        int count;
        while ((count = Physics.SphereCastNonAlloc(transform.position, CollisionRadius, direction, hits, step, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == hits.Length)
            System.Array.Resize(ref hits, hits.Length * 2);
        Collider target = null; float nearest = step;
        for (int i = 0; i < count; i++)
            if (CombatPhysics.IsSolid(hits[i].collider, owner) && hits[i].distance <= nearest)
            { nearest = hits[i].distance; target = hits[i].collider; }
        // Detect a wall or enemy already overlapping the launch position as well.
        while ((count = Physics.OverlapSphereNonAlloc(transform.position, CollisionRadius, overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == overlaps.Length)
            System.Array.Resize(ref overlaps, overlaps.Length * 2);
        for (int i = 0; i < count; i++)
            if (CombatPhysics.IsSolid(overlaps[i], owner)) { target = overlaps[i]; nearest = 0; break; }
        transform.position += direction * nearest; remaining -= nearest;
        if (target != null)
        {
            ApprovedMagicVisual.Impact("RockImpact", transform, transform.position);
            var enemy = target.GetComponentInParent<EnemyHealth>();
            target.GetComponentInParent<TrainingPracticeTarget>()?.ReceiveArcaneDamage(damage);
            if (enemy != null)
            {
                bool shielded = enemy.GetComponent<EnemyShield>()?.IsActive == true;
                enemy.ReceiveArcaneDamage(damage, owner);
                PlayerCombatFeedback.Report(owner, shielded ? CombatFeedbackKind.Blocked : CombatFeedbackKind.Hit);
                affected.Add(enemy);
                if (!shielded) Stun(enemy,true);
            }
            int nearby = SkillPhysics.Overlap(transform.position,impactRadius,ref overlaps);
            for(int i=0;i<nearby;i++)
            {
                var other=overlaps[i].GetComponentInParent<EnemyHealth>();
                if(other==null || !affected.Add(other) || other.GetComponent<EnemyShield>()?.IsActive==true)continue;
                if(CombatPhysics.Visible(transform.position,other.DamagePoint,owner,other.transform))Stun(other,false);
            }
            MageAudio.Play(MageSound.StoneImpact, transform.position);
            CombatBurst.Spawn(transform.position, new Color(.72f,.49f,.23f),impactRadius,.65f,14,false);
            RockImpactBurst.Spawn(transform,impactRadius);
            inFlight=false;
        }
        if (target != null || remaining <= 0) Destroy(gameObject);
    }
    private void Stun(EnemyHealth enemy,bool displace)
    {
        if(enemy.IsDead || !enemy.isActiveAndEnabled || enemy.gameObject.scene!=owner.gameObject.scene)return;
        if(displace)enemy.GetComponent<CombatEnemyBrain>()?.TryDisplace(direction * strength * (enemy.IsBoss ? .2f : 1));
        enemy.GetComponent<EnemyControlStatus>()?.ApplyStagger(stunDuration,owner,false);
    }
}
