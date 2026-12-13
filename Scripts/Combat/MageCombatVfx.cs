using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Presentation only. At most twelve reusable effects, each with at most eighteen particles.
public sealed class MageCombatVfx : MonoBehaviour
{
    public const int MaximumActive = 12;
    static readonly List<MageCombatVfx> pool = new List<MageCombatVfx>();
    ParticleSystem particles;
    LineRenderer ring;
    Transform owner;
    float age, duration, radius;
    Color tint;
    bool healing, suspended;
    public float Age => age;
    public static int ActiveCount { get { int count=0; foreach(var item in pool) if(item!=null && item.gameObject.activeSelf) count++; return count; } }
    public static int PoolCount { get { pool.RemoveAll(item=>item==null); return pool.Count; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => pool.Clear();
    public static void Spawn(Vector3 point, Color color, float size, float lifetime, int count, bool heal=false, Transform follow=null)
    {
        if(PlayerPauseMenu.BlocksGameplay || Time.timeScale<=0 || MageVfxResources.Dot==null) return;
        var scene=SceneManager.GetActiveScene(); MageCombatVfx effect=null;
        pool.RemoveAll(item=>item==null);
        foreach(var item in pool) if(!item.gameObject.activeSelf && item.gameObject.scene==scene) { effect=item; break; }
        if(effect==null)
        {
            if(pool.Count>=MaximumActive) return;
            var root=new GameObject("Mage impact VFX (pooled)"); SceneManager.MoveGameObjectToScene(root,scene);
            effect=root.AddComponent<MageCombatVfx>(); effect.Build(); pool.Add(effect);
        }
        effect.Begin(point,color,size,lifetime,count,heal,follow);
    }
    void Build()
    {
        var node=new GameObject("Elemental motes"); node.transform.SetParent(transform,false);
        particles=node.AddComponent<ParticleSystem>(); particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=particles.main; main.loop=false; main.playOnAwake=false; main.maxParticles=18;
        main.simulationSpace=ParticleSystemSimulationSpace.Local; main.useUnscaledTime=false;
        main.stopAction=ParticleSystemStopAction.None;
        var emission=particles.emission; emission.enabled=false;
        var shape=particles.shape; shape.enabled=true; shape.shapeType=ParticleSystemShapeType.Sphere; shape.radius=.05f;
        var collision=particles.collision; collision.enabled=false;
        var triggers=particles.trigger; triggers.enabled=false;
        var lights=particles.lights; lights.enabled=false;
        var fade=particles.colorOverLifetime; fade.enabled=true;
        var gradient=new Gradient(); gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
            new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.08f),new GradientAlphaKey(.5f,.55f),new GradientAlphaKey(0,1)});
        fade.color=gradient;
        var scale=particles.sizeOverLifetime; scale.enabled=true;
        scale.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.6f),new Keyframe(.12f,1),new Keyframe(1,0)));
        var renderer=particles.GetComponent<ParticleSystemRenderer>(); renderer.renderMode=ParticleSystemRenderMode.Billboard;
        MageVfxResources.Configure(renderer,MageVfxResources.Dot);
        var ringNode=new GameObject("Impact ripple"); ringNode.transform.SetParent(transform,false);
        ring=ringNode.AddComponent<LineRenderer>(); ring.useWorldSpace=false; ring.loop=true;
        ring.positionCount=40; ring.numCornerVertices=0; ring.numCapVertices=0;
        ring.textureMode=LineTextureMode.Stretch; MageVfxResources.Configure(ring,MageVfxResources.Ribbon);
    }
    void Begin(Vector3 point,Color color,float size,float lifetime,int count,bool heal,Transform follow)
    {
        particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        transform.position=point; owner=follow; tint=color; age=0; suspended=false; healing=heal;
        radius=Mathf.Clamp(size,.15f,4.5f); duration=Mathf.Clamp(lifetime,.12f,1f);
        gameObject.SetActive(true);
        bool frost=!heal && color.g>color.r*1.35f && color.b>.6f;
        MageVfxResources.Configure(particles.GetComponent<ParticleSystemRenderer>(),frost?MageVfxResources.Shard:MageVfxResources.Dot);
        var main=particles.main;
        main.startLifetime=new ParticleSystem.MinMaxCurve(duration*.45f,duration*.95f);
        main.startSpeed=new ParticleSystem.MinMaxCurve(radius*(heal?.35f:1.4f),radius*(heal?1.2f:3f));
        main.startSize=new ParticleSystem.MinMaxCurve(frost?.07f:.035f,Mathf.Max(frost?.12f:.06f,Mathf.Min(.2f,radius*.18f)));
        main.gravityModifier=heal?-.25f:.3f;
        main.startColor=new ParticleSystem.MinMaxGradient(color,Color.Lerp(color,Color.white,.4f));
        main.startRotation=new ParticleSystem.MinMaxCurve(0,Mathf.PI*2);
        particles.Play(); particles.Emit(Mathf.Clamp(count+3,4,18));
        Refresh();
    }
    void Update()
    {
        bool pause=PlayerPauseMenu.BlocksGameplay || Time.timeScale<=0;
        if(pause) { if(!suspended) { particles.Pause(); suspended=true; } return; }
        if(suspended) { particles.Play(); suspended=false; }
        age+=Time.deltaTime;
        if(owner!=null) transform.position=owner.position+Vector3.up*.8f;
        if(age>=duration) { particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear); owner=null; gameObject.SetActive(false); return; }
        Refresh();
    }
    void Refresh()
    {
        float t=Mathf.Clamp01(age/duration); float spread=radius*Mathf.Lerp(.18f,1,1-Mathf.Pow(1-t,2));
        ring.widthMultiplier=Mathf.Lerp(healing?.09f:.06f,.005f,t);
        var color=new Color(tint.r,tint.g,tint.b,(1-t)*(healing?.75f:.85f)); ring.startColor=ring.endColor=color;
        for(int i=0;i<ring.positionCount;i++)
        {
            float a=i*Mathf.PI*2/ring.positionCount;
            ring.SetPosition(i,healing?new Vector3(Mathf.Cos(a)*spread,t*.6f-.4f,Mathf.Sin(a)*spread):
                new Vector3(Mathf.Cos(a)*spread,Mathf.Sin(a)*spread,0));
        }
        if(!healing && Camera.main!=null) ring.transform.rotation=Camera.main.transform.rotation;
        else ring.transform.rotation=Quaternion.identity;
    }
    void OnDestroy() => pool.Remove(this);
}
