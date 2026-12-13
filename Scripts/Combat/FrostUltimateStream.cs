using UnityEngine;
using UnityEngine.SceneManagement;

// Three gathering positions, replenished after each single shot; bounded flight pool.
public sealed class FrostUltimateStream : MonoBehaviour
{
    public const float Duration = 10f;
    public const float ShotInterval = 0.2f;
    public const float ShotDamage = 0.8f;
    private FrostUltimateBarrier barrier;
    public void AbsorbHit() { if(barrier!=null)barrier.Pulse(); }
    private readonly Transform[] held = new Transform[3];
    private readonly float[] appearedAt = new float[3];
    private readonly IceProjectile[] pool = new IceProjectile[12];
    private GameObject flightRoot;
    private PlayerSpellCaster caster;
    private ApprovedMagicVisual approvedChannel;
    private float nextShot;
    private int slot;
    private EnemyHealth streakTarget;
    private int consecutiveHits;
    private float lastHit;
    public int ConsecutiveHits => consecutiveHits;
    public void RegisterMiss() { streakTarget=null; consecutiveHits=0; }
    public void RegisterHit(EnemyHealth enemy)
    {
        if(enemy==null || enemy.IsDead) { RegisterMiss(); return; }
        consecutiveHits = streakTarget==enemy && Time.time-lastHit<=0.85f ? consecutiveHits+1 : 1;
        streakTarget=enemy; lastHit=Time.time;
        if(enemy.IsBoss)return;
        var control=enemy.GetComponent<EnemyControlStatus>();
        control?.ApplyUltimateImpact(caster.transform,enemy.transform.position-caster.transform.position,0.4f,0.25f);
        if(consecutiveHits>=5)control?.ApplyFreeze(1f,caster.transform);
    }
    public int ShotsFired { get; private set; }

    public void Initialize(PlayerSpellCaster source)
    {
        caster=source;
        var shield=new GameObject("Frost ultimate ice barrier");shield.transform.SetParent(transform,false);
        barrier=shield.AddComponent<FrostUltimateBarrier>();barrier.Initialize();
        approvedChannel = ApprovedMagicVisual.Channel("FrostStorm", transform, source);
        var prefab=caster.IceProjectilePrefab;
        var mesh=prefab.GetComponent<MeshFilter>().sharedMesh;
        var material=ApprovedMagicVisual.SurfaceMaterial("IceSpike") ?? prefab.GetComponent<MeshRenderer>().sharedMaterial;
        for(int i=0;i<3;i++)
        {
            var node=new GameObject("Gathered ultimate ice spike "+(i+1));
            node.transform.SetParent(transform,false); held[i]=node.transform;
            node.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=node.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            appearedAt[i]=Time.time-0.18f;
        }
        flightRoot=new GameObject("Ultimate ice projectile pool");
        SceneManager.MoveGameObjectToScene(flightRoot,gameObject.scene);
        // Inactive parent prevents trails flashing at the origin during initialization.
        flightRoot.SetActive(false);
        for(int i=0;i<pool.Length;i++)
        {
            pool[i]=Instantiate(prefab,flightRoot.transform);
            pool[i].transform.localScale=Vector3.one*0.65f;
            pool[i].gameObject.SetActive(false);
        }
        flightRoot.SetActive(true);
        nextShot=Time.time+ShotInterval;
    }

    public void Refresh(Vector3 aim)
    {
        if (approvedChannel != null) approvedChannel.RefreshChannel(aim);
        for(int i=0;i<3;i++)
        {
            Vector3 origin=caster.IceSpikeOrigin(i);
            Vector3 direction=aim-origin;
            held[i].SetPositionAndRotation(origin,Quaternion.LookRotation(direction.sqrMagnitude>0.001f ? direction : caster.transform.forward));
            held[i].localScale=Vector3.one*(0.65f*Mathf.SmoothStep(0.08f,1,Mathf.Clamp01((Time.time-appearedAt[i])/0.15f)));
        }
        if(Time.time<nextShot) return;
        nextShot=Time.time+ShotInterval; // No catch-up burst after a slow frame.
        foreach(var projectile in pool)
        {
            if(projectile.gameObject.activeSelf) continue;
            Vector3 origin=held[slot].position;
            // Do not allow overhead spawn positions to bypass a wall beside the player.
            if(!CombatPhysics.Visible(caster.transform.position,origin,caster.transform,null))
            { PlayerCombatFeedback.Report(caster.transform,CombatFeedbackKind.Blocked); break; }
            projectile.transform.SetPositionAndRotation(origin,held[slot].rotation);
            projectile.gameObject.SetActive(true);
            projectile.LaunchReusable(caster.transform,ShotDamage,this);
            ShotsFired++;
            appearedAt[slot]=Time.time;
            held[slot].localScale=Vector3.one*0.052f;
            slot=(slot+1)%3;
            break;
        }
    }
    private void OnDisable()
    {
        if(flightRoot!=null) { flightRoot.SetActive(false); Destroy(flightRoot); }
        flightRoot=null;
    }
}
