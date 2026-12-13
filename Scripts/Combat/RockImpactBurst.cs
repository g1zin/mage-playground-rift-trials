using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Detached debris survives the projectile, with no colliders or additional hits.
public sealed class RockImpactBurst : MonoBehaviour
{
    public const float Lifetime = .8f;
    LineRenderer ring;
    float age, radius;
    readonly Vector3[] points = new Vector3[40];
    public static void Spawn(Transform rock,float radius)
    {
        var root=new GameObject("Rock impact / stone fragments and shockwave");
        SceneManager.MoveGameObjectToScene(root,rock.gameObject.scene);
        root.transform.position=rock.position;
        var effect=root.AddComponent<RockImpactBurst>();effect.radius=radius;
        var material=Resources.Load<Material>("MageVfx/Ribbon");
        if(material!=null)
        {
            var node=new GameObject("Amber ground shockwave",typeof(LineRenderer));node.transform.SetParent(root.transform,false);
            effect.ring=node.GetComponent<LineRenderer>();effect.ring.useWorldSpace=false;effect.ring.loop=true;
            effect.ring.positionCount=effect.points.Length;effect.ring.widthMultiplier=.065f;
            effect.ring.sharedMaterial=MageSpellReadability.Variant(material,"rock impact shockwave",new Color(1.6f,.82f,.22f));
            effect.ring.shadowCastingMode=ShadowCastingMode.Off;effect.ring.receiveShadows=false;
            RaycastHit[] hits=new RaycastHit[16];
            int count=SkillPhysics.Ray(new Ray(rock.position+Vector3.up,Vector3.down),5,ref hits);
            float nearest=float.PositiveInfinity;Vector3 ground=rock.position;
            for(int i=0;i<count;i++)
                if(hits[i].normal.y>.5f && !SkillPhysics.IsActorOrProjectile(hits[i].collider) &&
                    !hits[i].transform.IsChildOf(rock) && hits[i].distance<nearest)
                {nearest=hits[i].distance;ground=hits[i].point+Vector3.up*.04f;}
            node.transform.position=ground;
        }
        var approved=rock.GetComponentInChildren<ApprovedMagicVisual>();
        var body=approved!=null && approved.bodies.Length>0?approved.bodies[0]:null;
        var filter=body!=null?body.GetComponent<MeshFilter>():null;
        var stone=body!=null?body.GetComponent<MeshRenderer>():null;
        if(filter!=null && stone!=null && filter.sharedMesh!=null && stone.sharedMaterial!=null)
        {
            var node=new GameObject("Burst of stone chips");node.transform.SetParent(root.transform,false);
            var particles=node.AddComponent<ParticleSystem>();particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=particles.main;main.playOnAwake=false;main.loop=false;main.duration=Lifetime;
            main.startLifetime=new ParticleSystem.MinMaxCurve(.35f,.7f);main.maxParticles=18;
            main.simulationSpace=ParticleSystemSimulationSpace.World;main.startSpeed=new ParticleSystem.MinMaxCurve(2,5);
            main.startSize=new ParticleSystem.MinMaxCurve(.07f,.17f);main.gravityModifier=1;
            main.startRotation3D=true;main.startRotationX=new ParticleSystem.MinMaxCurve(0,6.28f);
            var emission=particles.emission;emission.enabled=false;
            var shape=particles.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.22f;
            var renderer=particles.GetComponent<ParticleSystemRenderer>();renderer.renderMode=ParticleSystemRenderMode.Mesh;
            renderer.mesh=MageSpellReadability.DebrisMesh(filter.sharedMesh);renderer.sharedMaterial=stone.sharedMaterial;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            var scale=particles.sizeOverLifetime;scale.enabled=true;
            scale.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,0));
            particles.Play();particles.Emit(18);
        }
        effect.Refresh();
    }
    void Update()
    {
        age+=Time.deltaTime;
        if(age>=Lifetime){Destroy(gameObject);return;}
        Refresh();
    }
    void Refresh()
    {
        if(ring==null)return;
        float progress=Mathf.Clamp01(age/Lifetime);
        float size=Mathf.Lerp(.25f,radius,1-Mathf.Pow(1-progress,3));
        for(int i=0;i<points.Length;i++)
        {
            float angle=i*Mathf.PI*2/points.Length;points[i]=new Vector3(Mathf.Cos(angle)*size,0,Mathf.Sin(angle)*size);
        }
        ring.SetPositions(points);
        var tint=new Color(1,.8f,.4f,(1-progress)*.7f);ring.startColor=ring.endColor=tint;
    }
}
