using UnityEngine;

// One cosmetic quad and two ribbons per portal, no lights, physics or spawn ownership.
public sealed class MagePortalVfx : MonoBehaviour
{
    MeshRenderer veil;
    LineRenderer rim, orbit;
    Transform presentation;
    MaterialPropertyBlock properties;
    float age, openness, pulse, spawnUntil, spin;
    bool open, passage;
    public const float SpawnLeadTime = .25f;
    public float VisualTime => age;
    public float Openness => openness;
    public bool IsSpawnActive => age < spawnUntil;
    public void Initialize()
    {
        properties=new MaterialPropertyBlock();
        presentation=new GameObject("Rift presentation").transform;
        presentation.SetParent(transform,false); presentation.localPosition=Vector3.up*2;
        var plane=new GameObject("Rift veil"); plane.transform.SetParent(presentation,false);
        plane.transform.localScale=new Vector3(2.7f,3.6f,1);
        var mesh=new Mesh { name="Portal cosmetic quad" };
        mesh.vertices=new[]{new Vector3(-.5f,-.5f,0),new Vector3(.5f,-.5f,0),new Vector3(-.5f,.5f,0),new Vector3(.5f,.5f,0)};
        mesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one}; mesh.triangles=new[]{0,2,1,2,3,1}; mesh.RecalculateBounds();
        plane.AddComponent<MeshFilter>().sharedMesh=mesh;
        veil=plane.AddComponent<MeshRenderer>(); MageVfxResources.Configure(veil,MageVfxResources.Portal);
        rim=MakeRibbon("Rift rim",64,.06f); orbit=MakeRibbon("Orbiting rift arc",20,.025f);
        SetVisible(false);
    }
    LineRenderer MakeRibbon(string name,int count,float width)
    {
        var node=new GameObject(name); node.transform.SetParent(presentation,false);
        var line=node.AddComponent<LineRenderer>(); line.useWorldSpace=false; line.positionCount=count; line.widthMultiplier=width;
        line.loop=count==64; MageVfxResources.Configure(line,MageVfxResources.Ribbon); return line;
    }
    public void SetState(bool isOpen,bool isPassage) { open=isOpen; passage=isPassage; }
    public void PrepareSpawn() { spawnUntil=Mathf.Max(spawnUntil,age+SpawnLeadTime+.12f); }
    public void Pulse() { pulse=1; spawnUntil=Mathf.Max(spawnUntil,age+.55f); }
    void SetVisible(bool visible) { veil.enabled=rim.enabled=orbit.enabled=visible; }
    void Update()
    {
        if(veil==null || PlayerPauseMenu.BlocksGameplay || Time.timeScale<=0) return;
        age+=Time.deltaTime;
        bool opening=passage?open:IsSpawnActive;
        openness=Mathf.MoveTowards(openness,opening?1:0,Time.deltaTime*(opening?5:3.5f));
        pulse=Mathf.MoveTowards(pulse,0,Time.deltaTime*2);
        // A sealed passage retains its old seal; enemy portals have no dormant border.
        SetVisible(passage || openness>0);
        if(!passage && openness<=0) return;
        spin=Mathf.Repeat(spin+Time.deltaTime*(opening?420:650),360);
        presentation.localScale=passage?Vector3.one:Vector3.one*Mathf.SmoothStep(0,1,openness);
        presentation.localRotation=passage?Quaternion.identity:Quaternion.AngleAxis(spin,Vector3.forward);
        Color color=passage?new Color(.45f,.55f,1):new Color(1,.42f,.12f);
        properties.SetColor("_BaseColor",color); properties.SetFloat("_VisualTime",age);
        properties.SetFloat("_Openness",openness); properties.SetFloat("_Pulse",pulse); veil.SetPropertyBlock(properties);
        var rimColor=new Color(color.r,color.g,color.b,Mathf.Lerp(passage ? .12f : 0,.8f,openness)+pulse*.15f);
        rim.startColor=rim.endColor=rimColor;
        for(int i=0;i<rim.positionCount;i++)
        { float a=i*Mathf.PI*2/rim.positionCount; rim.SetPosition(i,new Vector3(Mathf.Cos(a)*1.35f,Mathf.Sin(a)*1.8f,0)); }
        orbit.startColor=new Color(color.r,color.g,color.b,0); orbit.endColor=new Color(color.r,color.g,color.b,openness*.7f);
        for(int i=0;i<orbit.positionCount;i++)
        { float a=age*1.3f+i*.065f; orbit.SetPosition(i,new Vector3(Mathf.Cos(a)*1.45f,Mathf.Sin(a)*1.9f,Mathf.Sin(a*2)*.08f)); }
    }
    void OnDestroy() { if(veil!=null) Destroy(veil.GetComponent<MeshFilter>().sharedMesh); }
}
