using UnityEngine;
using UnityEngine.Rendering;

// Fissures and a short debris wake follow the authoritative rock; no hit proxies.
public sealed class MageRockReadability : MonoBehaviour
{
    RockImpactProjectile rock;
    ParticleSystem dust,fragments;
    bool emitting;
    public void Initialize(RockImpactProjectile source,ApprovedMagicVisual visual)
    {
        rock=source;
        if(visual==null||visual.bodies.Length==0)return;
        var body=visual.bodies[0];var filter=body.GetComponent<MeshFilter>();
        var stone=body.GetComponent<MeshRenderer>();
        if(filter==null||stone==null||filter.sharedMesh==null)return;
        var ribbon=Resources.Load<Material>("MageVfx/Ribbon");
        var fissure=MageSpellReadability.Variant(ribbon,"stone fissure",new Color(1.9f,.65f,.09f,.9f));
        var mesh=filter.sharedMesh;
        if(mesh.isReadable)
        {
            var vertices=mesh.vertices;var triangles=mesh.triangles;
            for(int i=0;i<4&&triangles.Length>=3;i++)
            {
                int t=(i*(triangles.Length/12))*3;t=Mathf.Min(t,triangles.Length-3);
                var a=vertices[triangles[t]];var b=vertices[triangles[t+1]];var c=vertices[triangles[t+2]];
                var normal=Vector3.Cross(b-a,c-a).normalized*.012f;
                var node=new GameObject("Amber mineral fissure",typeof(LineRenderer));node.transform.SetParent(body,false);
                var line=node.GetComponent<LineRenderer>();line.useWorldSpace=false;line.sharedMaterial=fissure;
                line.positionCount=3;line.widthMultiplier=.018f;line.numCornerVertices=1;
                line.SetPositions(new[]{Vector3.Lerp(a,b,.25f)+normal,Vector3.Lerp(a,c,.5f)+normal,Vector3.Lerp(b,c,.8f)+normal});
                line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;
            }
        }
        dust=Particles("Short stone dust wake",false,filter.sharedMesh,Resources.Load<Material>("MageVfx/Dot"));
        fragments=Particles("Flying stone fragments",true,filter.sharedMesh,stone.sharedMaterial);
    }
    ParticleSystem Particles(string name,bool shards,Mesh mesh,Material material)
    {
        var node=new GameObject(name);node.transform.SetParent(transform,false);
        var particles=node.AddComponent<ParticleSystem>();particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=particles.main;main.playOnAwake=false;main.loop=true;main.simulationSpace=ParticleSystemSimulationSpace.World;
        main.maxParticles=shards?12:32;main.startLifetime=new ParticleSystem.MinMaxCurve(.2f,shards?.4f:.32f);
        main.startSize=new ParticleSystem.MinMaxCurve(shards?.05f:.16f,shards?.1f:.3f);
        main.startSpeed=.25f;main.gravityModifier=shards?.65f:.12f;
        main.startColor=shards?Color.white:new Color(.38f,.28f,.15f,.45f);
        var emission=particles.emission;emission.enabled=false;emission.rateOverTime=shards?10:0;emission.rateOverDistance=shards?0:2;
        var shape=particles.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.25f;
        var renderer=particles.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;
        if(shards){renderer.renderMode=ParticleSystemRenderMode.Mesh;renderer.mesh=MageSpellReadability.DebrisMesh(mesh);}
        renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        var fade=particles.colorOverLifetime;fade.enabled=true;
        var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
            new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});fade.color=gradient;
        return particles;
    }
    void LateUpdate()
    {
        if(rock==null||dust==null||fragments==null)return;
        bool flight=rock.IsInFlight;
        if(flight==emitting)return;emitting=flight;
        foreach(var system in new[]{dust,fragments})
        {
            var emission=system.emission;emission.enabled=flight;
            if(flight)system.Play();else system.Stop(false,ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
