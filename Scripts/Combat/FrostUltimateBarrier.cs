using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Compact faceted ice shell. Damage protection belongs to MageUltimateEffect,
// so visuals cannot leave a stale invulnerability timer or block friendly shots.
public sealed class FrostUltimateBarrier : MonoBehaviour
{
    Mesh mesh;
    MeshRenderer shell;
    MaterialPropertyBlock properties;
    float pulseUntil,nextSound;
    public void Initialize()
    {
        var capsule=GetComponentInParent<CharacterController>();
        if(capsule!=null)
        {
            transform.localPosition=capsule.center-Vector3.up*(capsule.height*.5f);
            transform.localScale=Vector3.one*(capsule.height*.5f);
        }
        var prefab=Resources.Load<ApprovedMagicVisual>("MageSkills/Visuals/MagicShield");
        var source=prefab.bodies[0].GetComponent<Renderer>().sharedMaterial;
        var material=MageSpellReadability.Variant(source,"frost ultimate barrier",new Color(.08f,.7f,1.5f,.22f));
        mesh=new Mesh{name="Faceted frost ultimate barrier"};
        var vertices=new List<Vector3>();var triangles=new List<int>();
        const int sides=8;
        for(int i=0;i<sides;i++)
        {
            float a=i*Mathf.PI*2/sides,b=(i+1)*Mathf.PI*2/sides;
            Vector3 Ring(float angle,float height,float radius)=>new Vector3(Mathf.Cos(angle)*radius,height,Mathf.Sin(angle)*radius);
            int first=vertices.Count;
            vertices.Add(Ring(a,.18f,.5f));vertices.Add(Ring(b,.18f,.5f));
            vertices.Add(Ring(a,.85f,.76f));vertices.Add(Ring(b,.85f,.76f));
            vertices.Add(Ring(a,1.65f,.57f));vertices.Add(Ring(b,1.65f,.57f));
            triangles.AddRange(new[]{first,first+2,first+1,first+1,first+2,first+3,
                first+2,first+4,first+3,first+3,first+4,first+5});
        }
        mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
        gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        shell=gameObject.AddComponent<MeshRenderer>();shell.sharedMaterial=material;
        shell.shadowCastingMode=ShadowCastingMode.Off;shell.receiveShadows=false;
        properties=new MaterialPropertyBlock();
        var ribbon=Resources.Load<Material>("MageVfx/Ribbon");
        var rim=MageSpellReadability.Variant(ribbon,"frost barrier rim",new Color(.1f,1.1f,2,.7f));
        foreach(float height in new[]{.18f,1.65f})
        {
            var node=new GameObject("Ice barrier rim",typeof(LineRenderer));node.transform.SetParent(transform,false);
            var line=node.GetComponent<LineRenderer>();line.sharedMaterial=rim;line.useWorldSpace=false;line.loop=true;
            line.positionCount=sides;line.widthMultiplier=.025f;
            line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;
            for(int i=0;i<sides;i++)
            {float angle=i*Mathf.PI*2/sides;float radius=height<1?.5f:.57f;line.SetPosition(i,new Vector3(Mathf.Cos(angle)*radius,height,Mathf.Sin(angle)*radius));}
        }
    }
    public void Pulse()
    {
        pulseUntil=Time.time+.18f;
        if(Time.time<nextSound)return;nextSound=Time.time+.12f;
        MageAudio.Play(MageSound.ShieldBlock,transform.position+Vector3.up);
    }
    void LateUpdate()
    {
        if(shell==null)return;
        float pulse=Mathf.Clamp01((pulseUntil-Time.time)/.18f);
        properties.SetColor("_BaseColor",Color.Lerp(new Color(.08f,.7f,1.5f,.22f),new Color(.35f,1.3f,2.2f,.55f),pulse));
        shell.SetPropertyBlock(properties);
    }
    void OnDestroy() { if(mesh!=null)Destroy(mesh); }
}
