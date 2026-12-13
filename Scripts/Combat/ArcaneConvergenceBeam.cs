using UnityEngine;

// Two orbiting emitters converge into one amplified emitter; all visuals are reused.
public sealed class ArcaneConvergenceBeam : MonoBehaviour
{
    public const float ConvergenceDuration=5f, AmplifiedDuration=3f;
    public const float Duration=ConvergenceDuration+AmplifiedDuration;
    private readonly Transform[] orbs=new Transform[2], cores=new Transform[2], impacts=new Transform[2];
    private readonly LineRenderer[] beams=new LineRenderer[2], beamCores=new LineRenderer[2], halos=new LineRenderer[2];
    private ArcaneChargeSigil sigil;
    private ApprovedMagicVisual approvedChannel;
    public bool IsMerged { get; private set; }
    public int BeamCount => IsMerged ? 1 : 2;
    public Vector3 Anchor { get; private set; }
    public Vector3 Origin(int index) => orbs[index].position;
    public float CollisionRadius => IsMerged ? 0.38f : 0.07f;
    public float DamagePerBeam => IsMerged ? 1.32f : 0.33f;

    public void Initialize()
    {
        for(int i=0;i<2;i++)
        {
            orbs[i]=CombatDesignVisuals.Shape(transform,PrimitiveType.Sphere,new Color(0.48f,0.08f,0.95f),Vector3.one*0.4f);
            orbs[i].name="Arcane orb "+(i+1);
            cores[i]=CombatDesignVisuals.Shape(transform,PrimitiveType.Sphere,new Color(0.9f,0.7f,1),Vector3.one*0.19f);
            impacts[i]=CombatDesignVisuals.Shape(transform,PrimitiveType.Sphere,new Color(0.83f,0.5f,1),Vector3.one*0.22f);
            beams[i]=CombatDesignVisuals.Line(transform,new Color(0.55f,0.12f,1),0.14f);
            beamCores[i]=CombatDesignVisuals.Line(transform,new Color(0.95f,0.78f,1),0.035f);
            halos[i]=CombatDesignVisuals.Line(transform,new Color(0.75f,0.4f,1),0.025f);
            halos[i].positionCount=33;
            ApprovedMagicVisual.StyleBeam(beams[i], i * 2);
            ApprovedMagicVisual.StyleBeam(beamCores[i], i * 2 + 1);
            ApprovedMagicVisual.StyleBeam(halos[i], 4 + i);
            var approved = ApprovedMagicVisual.SurfaceMaterial("ArcaneRupture");
            if (approved != null) orbs[i].GetComponent<Renderer>().sharedMaterial = approved;
        }
    }
    public void RefreshGeometry(PlayerSpellCaster caster,Vector3 aim,float age)
    {
        if (approvedChannel == null) approvedChannel = ApprovedMagicVisual.Channel("ArcaneRupture", transform, caster);
        if (approvedChannel != null) approvedChannel.RefreshChannel(aim);
        bool merge=age>=ConvergenceDuration;
        var capsule=caster.GetComponent<CharacterController>();
        Anchor=capsule!=null ? caster.transform.TransformPoint(capsule.center)+Vector3.up*0.7f : caster.transform.position+Vector3.up;
        Vector3 forward=Quaternion.Euler(0,caster.AimCamera.transform.eulerAngles.y,0)*Vector3.forward;
        Vector3 center=Anchor+forward*1.1f;
        Vector3 direction=(aim-center).normalized;
        if(direction.sqrMagnitude<0.001f) direction=forward;
        Vector3 right=Vector3.Cross(Vector3.up,direction).normalized;
        if(right.sqrMagnitude<0.001f)right=caster.transform.right;
        Vector3 up=Vector3.Cross(direction,right).normalized;
        if (sigil == null)
        {
            var node = new GameObject("Ultimate arcane ritual circle");
            node.transform.SetParent(transform, false);
            sigil = node.AddComponent<ArcaneChargeSigil>();
            sigil.Initialize(caster, true); sigil.Begin();
        }
        sigil.RefreshUltimate(center - direction * .18f,
            Quaternion.LookRotation(direction, up) * Quaternion.Euler(0, 0, -age * 12),
            Mathf.Clamp01(age / ConvergenceDuration), merge ? 2f : 1.55f);
        float radius=0.85f*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01(age/ConvergenceDuration)));
        float angle=age*Mathf.PI*2*0.65f;
        Vector3 offset=(right*Mathf.Cos(angle)+up*Mathf.Sin(angle))*radius;
        if(merge && !IsMerged) CombatBurst.Spawn(center,new Color(0.8f,0.45f,1),1,0.3f,5,false);
        IsMerged=merge;
        for(int i=0;i<2;i++)
        {
            bool active=i==0 || !merge;
            orbs[i].gameObject.SetActive(active);cores[i].gameObject.SetActive(active);halos[i].gameObject.SetActive(active);
            if(!active) { beams[i].enabled=beamCores[i].enabled=false;impacts[i].gameObject.SetActive(false);continue; }
            Vector3 origin=center+(merge ? Vector3.zero : offset*(i==0 ? 1 : -1));
            orbs[i].position=cores[i].position=origin;
            float pulse=1+0.07f*Mathf.Sin(age*16);
            float size=merge ? 0.78f : 0.4f;
            orbs[i].localScale=Vector3.one*size*pulse;cores[i].localScale=Vector3.one*size*0.5f*pulse;
            beams[i].widthMultiplier=merge ? 0.75f : 0.14f;
            beamCores[i].widthMultiplier=merge ? 0.22f : 0.035f;
            float haloRadius=size*0.7f;
            for(int j=0;j<33;j++)
            {
                float a=j*Mathf.PI*2/32-angle;
                halos[i].SetPosition(j,origin+(right*Mathf.Cos(a)+up*Mathf.Sin(a))*haloRadius);
            }
        }
    }
    public void SetBeam(int index,Vector3 endpoint,bool clearOrigin)
    {
        beams[index].enabled=beamCores[index].enabled=clearOrigin;
        impacts[index].gameObject.SetActive(clearOrigin);
        if(!clearOrigin)return;
        beams[index].SetPosition(0,Origin(index));beams[index].SetPosition(1,endpoint);
        beamCores[index].SetPosition(0,Origin(index));beamCores[index].SetPosition(1,endpoint);
        impacts[index].position=endpoint;
        impacts[index].localScale=Vector3.one*(IsMerged ? 0.65f : 0.22f);
    }
}
