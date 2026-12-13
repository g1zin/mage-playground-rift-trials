using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using VFXLab.Fusion;

// Authoritative gameplay; the shared visual never applies damage or moves the player.
[DefaultExecutionOrder(65)]
public sealed class GameplayFusionEffect : MonoBehaviour
{
    public PlayerFusionSkills Owner { get; private set; }
    public MageFusionCatalog.Recipe Recipe { get; private set; }
    public UnifiedFusionVisual Visual { get; private set; }
    public float Age { get; private set; }
    public int DamageEvents { get; private set; }
    public int Blocks { get; private set; }
    public int ProjectileCount=>bolts.Count;
    public bool CanBlock=>enabled&&Recipe.form==FusionForm.SolarShield&&Age<4.5f&&Blocks<3&&Owner!=null&&Owner.GetComponent<PlayerCombatHealth>()?.IsDead==false;
    float damage,radius,nextTick=.8f,impactAt=2;
    int events,power;
    bool impacted,controlled;
    Vector3 origin,center,clone,previousRock;
    Collider[] overlaps=new Collider[32];RaycastHit[] rays=new RaycastHit[32];
    readonly HashSet<Component> unique=new HashSet<Component>();
    Collider barrier;
    sealed class Bolt {public Vector3 from,to,previous;public float start;public bool impacted;}
    readonly List<Bolt> bolts=new List<Bolt>();
    public static GameplayFusionEffect Cast(PlayerFusionSkills owner,MageFusionCatalog.Recipe recipe,Vector3 from,Vector3 point,Vector3 projection)
    {
        var node=new GameObject(recipe.title+" / gameplay");SceneManager.MoveGameObjectToScene(node,owner.gameObject.scene);
        var effect=node.AddComponent<GameplayFusionEffect>();effect.Owner=owner;effect.Recipe=recipe;
        effect.origin=from;effect.center=point;effect.clone=projection;effect.damage=owner.Damage(recipe);effect.radius=recipe.radius;
        effect.power=owner.Power(recipe);effect.previousRock=from;
        var vfx=new GameObject("Apresentação unificada");vfx.transform.SetParent(node.transform,false);
        effect.Visual=vfx.AddComponent<UnifiedFusionVisual>();effect.Visual.Initialize(owner.Catalog.art,recipe.form,from,point,1+(effect.power-1)*4);
        effect.Visual.SetClonePoint(projection);
        if(recipe.form==FusionForm.SolarShield)
        {
            var surface=new GameObject("Escudo Solar / bloqueio");surface.transform.SetParent(node.transform,false);
            var box=surface.AddComponent<BoxCollider>();box.size=new Vector3(2.3f,2.3f,.9f);effect.barrier=box;
            surface.AddComponent<FusionShieldSurface>().effect=effect;
            foreach(var collider in owner.GetComponentsInChildren<Collider>())Physics.IgnoreCollision(box,collider);
        }
        MageAudio.Play(recipe.form==FusionForm.GlacialBoulder?MageSound.IceCast:recipe.form==FusionForm.CryoSingularity?MageSound.PrisonCast:
            recipe.form==FusionForm.ConductiveRoots?MageSound.LightningCast:recipe.form==FusionForm.GravityMeteor?MageSound.GravityCast:
            recipe.form==FusionForm.SolarShield?MageSound.ShieldCast:recipe.form==FusionForm.FireClone?MageSound.Blink:
            recipe.form==FusionForm.EmberCyclone?MageSound.VortexCast:MageSound.FireCast,from);
        if(recipe.form==FusionForm.VolcanicBoulder||recipe.form==FusionForm.GlacialBoulder)MageAudio.Play(MageSound.StoneCast,from,strength:.55f);
        if(recipe.form==FusionForm.FireClone||recipe.form==FusionForm.EmberCyclone||recipe.form==FusionForm.SolarShield)MageAudio.Play(MageSound.FireCast,from,strength:.55f);
        effect.Draw();return effect;
    }
    static Component Actor(Collider shape)
    {var enemy=shape.GetComponentInParent<EnemyHealth>();return enemy!=null?enemy:shape.GetComponentInParent<TrainingPracticeTarget>();}
    static bool Alive(Component actor)=>actor!=null&&actor.gameObject.activeInHierarchy&&(actor is not EnemyHealth enemy||!enemy.IsDead);
    static Vector3 Point(Component actor)=>actor is EnemyHealth e?e.DamagePoint:actor.transform.position+Vector3.up*.6f;
    bool Solid(Collider shape)=>CombatPhysics.IsSolid(shape,Owner.transform)&&!shape.transform.IsChildOf(transform);
    bool Visible(Vector3 from,Component actor)=>VisiblePoint(from,Point(actor),actor.transform);
    bool VisiblePoint(Vector3 from,Vector3 to,Transform destination)
    {
        var travel=to-from;int count=SkillPhysics.Ray(new Ray(from,travel.normalized),travel.magnitude,ref rays);
        for(int i=0;i<count;i++)if(Solid(rays[i].collider)&&!(destination!=null&&rays[i].transform.IsChildOf(destination))&&
            rays[i].collider.GetComponentInParent<EnemyHealth>()==null)return false;
        return true;
    }
    void Hit(Component actor,float amount,bool fire=false,bool slow=false,bool root=false,bool freeze=false)
    {
        if(!Alive(actor))return;DamageEvents++;
        var enemy=actor as EnemyHealth;bool shielded=enemy!=null&&enemy.GetComponent<EnemyShield>()?.IsActive==true;
        if(fire)
        {
            var hit=new FireDamage(amount,amount*.12f,2,Owner.transform);
            if(enemy!=null)enemy.ReceiveFireDamage(hit);else ((TrainingPracticeTarget)actor).ReceiveFireDamage(hit);
        }
        else if(enemy!=null){if(slow||freeze)enemy.ReceiveIceDamage(amount,Owner.transform);else enemy.ReceiveArcaneDamage(amount,Owner.transform);}
        else if(slow||freeze)((TrainingPracticeTarget)actor).ReceiveIceDamage(amount);else ((TrainingPracticeTarget)actor).ReceiveArcaneDamage(amount);
        if(enemy!=null&&!shielded&&!enemy.IsDead)
        {
            var status=enemy.GetComponent<EnemyControlStatus>();
            if(slow)status?.ApplySlow(.5f,2,Owner.transform);
            if(!enemy.IsBoss){if(root)status?.ApplyRoot(1.6f,Owner.transform);if(freeze)status?.ApplyFreeze(2.1f,Owner.transform);}
        }
        PlayerCombatFeedback.Report(Owner.transform,shielded?CombatFeedbackKind.Blocked:CombatFeedbackKind.Hit);
    }
    void Area(Vector3 point,float amount,bool fire=false,bool slow=false,bool root=false,bool freeze=false)
    {
        unique.Clear();int count=SkillPhysics.Overlap(point+Vector3.up*.5f,radius,ref overlaps);
        for(int i=0;i<count;i++){var actor=Actor(overlaps[i]);if(Alive(actor)&&unique.Add(actor)&&Visible(point+Vector3.up*.22f,actor))Hit(actor,amount,fire,slow,root,freeze);}
    }
    void Pull(float dt)
    {
        unique.Clear();int count=SkillPhysics.Overlap(center+Vector3.up*.5f,radius*1.6f,ref overlaps);
        for(int i=0;i<count;i++)
        {
            var enemy=overlaps[i].GetComponentInParent<EnemyHealth>();
            if(!Alive(enemy)||!unique.Add(enemy)||enemy.IsBoss||enemy.GetComponent<EnemyShield>()?.IsActive==true||
                enemy.GetComponent<EnemyControlStatus>() is EnemyControlStatus status&&(status.IsFrozen||status.IsRooted)||!Visible(center+Vector3.up*.3f,enemy))continue;
            var delta=Vector3.ProjectOnPlane(center-enemy.transform.position,Vector3.up);
            if(delta.magnitude>.65f)enemy.GetComponent<CombatEnemyBrain>()?.TryDisplace(delta.normalized*Mathf.Min(1.6f*dt,delta.magnitude-.65f));
            enemy.AlertToAttack(Owner.transform);
        }
    }
    Component Nearest(Vector3 from,HashSet<Component> excluded=null,float range=20)
    {
        Component best=null;float nearest=range;int count=SkillPhysics.Overlap(from,range,ref overlaps);
        for(int i=0;i<count;i++)
        {
            var actor=Actor(overlaps[i]);if(!Alive(actor)||excluded!=null&&excluded.Contains(actor)||!Visible(from,actor))continue;
            float distance=Vector3.Distance(from,Point(actor));if(distance<nearest){nearest=distance;best=actor;}
        }
        return best;
    }
    void Conduct()
    {
        var visited=new HashSet<Component>();var points=new List<Vector3>{center+Vector3.up*2.1f};Vector3 from=points[0];
        for(int i=0;i<(power>=2?4:3);i++)
        {
            var target=Nearest(from,visited,i==0?radius+1:5);if(target==null)break;
            Hit(target,damage*.26f*(i==0?1:.75f),root:true);visited.Add(target);from=Point(target);points.Add(from);
        }
        Visual.Chain(points,Age);
    }
    void FireBolt(Vector3 from,Transform shooter=null)
    {
        Component target=shooter!=null?shooter.GetComponentInParent<EnemyHealth>():null;
        if(!Alive(target)||Vector3.Distance(from,Point(target))>Recipe.range||!Visible(from,target))target=Nearest(from,null,Recipe.range);
        if(target!=null&&bolts.Count<3)bolts.Add(new Bolt{from=from,to=Point(target),previous=from,start=Age});
    }
    public bool Block(Vector3 point,Transform shooter)
    {
        if(!CanBlock)return false;Blocks++;FireBolt(point+barrier.transform.forward*.15f,shooter);
        MageAudio.Play(MageSound.ArcaneImpact,point);if(Blocks>=3)barrier.enabled=false;return true;
    }
    bool Sweep(Vector3 from,Vector3 to,float size,out RaycastHit closest)
    {
        closest=default;float nearest=float.PositiveInfinity;bool found=false;var delta=to-from;
        if(delta.magnitude<.00001f)return false;
        foreach(var hit in Physics.SphereCastAll(from,size,delta.normalized,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            if(Solid(hit.collider)&&hit.distance<nearest){nearest=hit.distance;closest=hit;found=true;}
        return found;
    }
    void UpdateBolts()
    {
        for(int i=0;i<bolts.Count;i++)
        {
            var bolt=bolts[i];float progress=Mathf.Clamp01((Age-bolt.start)/.65f);Vector3 p=Vector3.Lerp(bolt.from,bolt.to,progress);
            if(!bolt.impacted)
            {
                if(Sweep(bolt.previous,p,.18f,out var hit))
                {
                    var actor=Actor(hit.collider);if(actor!=null)Hit(actor,damage*.38f,fire:true);
                    else foreach(var receiver in hit.collider.GetComponentsInParent<MonoBehaviour>())
                        if(receiver is IFireDamageReceiver fire&&receiver.isActiveAndEnabled){fire.ReceiveFireDamage(new FireDamage(damage*.38f,source:Owner.transform));break;}
                    bolt.impacted=true;
                }
                else if(progress>=1)bolt.impacted=true;
                MagePlaygroundEncounterBindings.AlertProjectilePass(bolt.previous,p,.18f,Owner.transform);bolt.previous=p;
            }
            Visual.Bolt(i,bolt.from,bolt.to,progress,!bolt.impacted&&progress<1);
        }
    }
    public void Step(float dt)
    {
        if(Owner==null||!Owner.isActiveAndEnabled||Owner.GetComponent<PlayerCombatHealth>()?.IsDead!=false){Destroy(gameObject);return;}
        if(PlayerPauseMenu.BlocksGameplay||Time.timeScale<=0||!float.IsFinite(dt)||dt<=0)return;
        Age+=dt;
        switch(Recipe.form)
        {
            case FusionForm.VolcanicBoulder:case FusionForm.GlacialBoulder:
                var p=UnifiedFusionVisual.Flight(origin,center+Vector3.up*.95f,Mathf.InverseLerp(.6f,2,Age));
                if(!impacted)
                {
                    bool hit=Sweep(previousRock,p,.55f,out var contact);
                    if(hit||Age>=2){impacted=true;impactAt=Age;if(hit)center=contact.point;Visual.SetImpactPoint(center);Area(center,damage,Recipe.form==FusionForm.VolcanicBoulder,Recipe.form==FusionForm.GlacialBoulder);}
                    MagePlaygroundEncounterBindings.AlertProjectilePass(previousRock,p,.55f,Owner.transform);previousRock=p;
                }
                break;
            case FusionForm.FireClone:
                if(events<3&&Age>=1.1f+events){FireBolt(clone+Vector3.up*1.2f);events++;}
                if(!impacted&&Age>=4.8f){impacted=true;Area(clone,damage*.55f,fire:true);}break;
            case FusionForm.ConductiveRoots:
                if(!controlled&&Age>=.7f){controlled=true;Area(center,damage*.15f,root:true);}
                if(events<3&&Age>=1.2f+events){Conduct();events++;}break;
            case FusionForm.GravityMeteor:
                if(Age>.3f&&Age<3.5f)Pull(dt);
                if(!impacted&&Age>=3.5f){impacted=true;Area(center,damage*1.3f,fire:true);}break;
            case FusionForm.CryoSingularity:
                if(Age<2.3f)Pull(dt);
                if(!controlled&&Age>=2.35f){controlled=true;Area(center,damage*.25f,freeze:true);}
                if(!impacted&&Age>=4.2f){impacted=true;Area(center,damage,slow:true);}break;
            case FusionForm.SolarShield:if(Age>=4.5f&&barrier!=null)barrier.enabled=false;break;
            case FusionForm.EmberCyclone:
                if(Age>.4f&&Age<4.7f)Pull(dt);
                if(Age>=nextTick&&Age<4.7f){nextTick+=.6f;Area(center,damage*.16f,fire:true);}break;
        }
        UpdateBolts();Draw();if(Age>=7)Destroy(gameObject);
    }
    void Draw()
    {
        if(Recipe.form==FusionForm.SolarShield)
        {
            var capsule=Owner.GetComponent<CharacterController>();
            origin=capsule!=null?Owner.transform.TransformPoint(capsule.center)+Vector3.up*.15f:Owner.transform.position+Vector3.up*1.1f;
            Visual.SetOriginAndTarget(origin,origin+Owner.transform.forward*5);
        }
        float at=Recipe.form==FusionForm.GravityMeteor?3.5f:Recipe.form==FusionForm.CryoSingularity?4.2f:Recipe.form==FusionForm.FireClone?4.8f:impactAt;
        Visual.Draw(Age,at);
        if(barrier!=null){barrier.transform.SetPositionAndRotation(Visual.Body.position,Visual.Body.rotation);Physics.SyncTransforms();}
    }
    void Update()=>Step(Time.deltaTime);
}
