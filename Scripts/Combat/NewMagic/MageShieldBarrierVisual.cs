using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Reuses the approved shield art; the shell is cosmetic and never intercepts friendly shots.
[DefaultExecutionOrder(95)]
public sealed class MageShieldBarrierVisual : MonoBehaviour
{
    static readonly Color Tint = new Color(.20f,.63f,1.35f,.32f);
    PlayerMagicShield shield;
    ApprovedMagicVisual visual;
    Renderer membrane;
    MaterialPropertyBlock properties;
    Mesh mesh;
    bool visible;
    public void Initialize(ApprovedMagicVisual art, PlayerMagicShield source)
    {
        visual = art; shield = source;
        if (visual.bodies.Length > 0)
        {
            var body = visual.bodies[0]; membrane = body.GetComponent<Renderer>();
            if (membrane != null)
            {
                membrane.sharedMaterial = MageSpellReadability.Variant(membrane.sharedMaterial,"magic barrier",Tint);
                membrane.shadowCastingMode = ShadowCastingMode.Off; membrane.receiveShadows = false;
            }
            if (body.TryGetComponent<MeshFilter>(out var filter))
            { mesh = FacetedShell(); filter.sharedMesh = mesh; }
        }
        foreach (var line in visual.lines)
        {
            line.positionCount = 33; line.useWorldSpace = true; line.enabled = false;
            line.widthMultiplier = .012f; line.shadowCastingMode = ShadowCastingMode.Off;
        }
        foreach (var particles in GetComponentsInChildren<ParticleSystem>(true))
            particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        if (visual.aura != null)
        {
            var main = visual.aura.main; main.loop = true; main.startSizeMultiplier = .035f;
            var emission = visual.aura.emission; emission.rateOverTime = 12;
            var shape = visual.aura.shape; shape.shapeType = ParticleSystemShapeType.SphereShell; shape.radius = .76f;
        }
        properties = new MaterialPropertyBlock();
    }
    void LateUpdate()
    {
        if (shield == null || visual == null) return;
        bool active = shield.IsActive;
        if (visible != active)
        {
            visible = active;
            if (visual.aura != null)
            {
                if (active) visual.aura.Play();
                else visual.aura.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
        foreach (var body in visual.bodies) body.gameObject.SetActive(active);
        foreach (var line in visual.lines) line.enabled = active;
        if (!active) return;
        transform.SetPositionAndRotation(shield.ShieldPosition,Quaternion.identity);
        float pulse = shield.ImpactPulse;
        Vector3 size = shield.BarrierSize * (shield.Appearance * (1 + .008f * Mathf.Sin(Time.time*2.2f)) + pulse*.025f);
        if (visual.bodies.Length > 0)
        {
            var body = visual.bodies[0]; body.localPosition = Vector3.zero;
            body.localRotation = Quaternion.identity; body.localScale = size;
        }
        if (membrane != null)
        {
            properties.SetColor("_BaseColor",Color.Lerp(Tint,new Color(.5f,1.1f,1.9f,.65f),pulse));
            membrane.SetPropertyBlock(properties);
        }
        for (int i=0;i<visual.lines.Length;i++)
        {
            var line=visual.lines[i];line.widthMultiplier=.012f+pulse*.012f;
            for (int j=0;j<line.positionCount;j++)
            {
                float angle=j*Mathf.PI*2/(line.positionCount-1);
                Vector3 point;
                if (i==0)
                    point=new Vector3(Mathf.Cos(angle)*size.x*.46f,-size.y*.22f,Mathf.Sin(angle)*size.z*.46f);
                else
                    point=Quaternion.Euler(0,Time.time*12+i*60,18)*new Vector3(Mathf.Cos(angle)*size.x*.505f,Mathf.Sin(angle)*size.y*.505f,0);
                line.SetPosition(j,transform.position+point);
            }
        }
    }
    static Mesh FacetedShell()
    {
        const int sides=12, bands=8;
        var vertices=new List<Vector3>();var triangles=new List<int>();
        Vector3 Point(int band,int side)
        {
            float latitude=-Mathf.PI*.5f+band*Mathf.PI/bands,longitude=side*Mathf.PI*2/sides;
            return new Vector3(Mathf.Cos(latitude)*Mathf.Cos(longitude),Mathf.Sin(latitude),Mathf.Cos(latitude)*Mathf.Sin(longitude))*.5f;
        }
        for(int y=0;y<bands;y++)for(int x=0;x<sides;x++)
        {
            int first=vertices.Count;
            vertices.Add(Point(y,x));vertices.Add(Point(y+1,x));vertices.Add(Point(y,x+1));vertices.Add(Point(y+1,x+1));
            triangles.AddRange(new[]{first,first+1,first+2,first+2,first+1,first+3});
        }
        var result=new Mesh{name="Faceted magic barrier"};result.SetVertices(vertices);result.SetTriangles(triangles,0);
        result.RecalculateNormals();result.RecalculateBounds();return result;
    }
    void OnDestroy(){if(mesh!=null)Destroy(mesh);}
}
