using System.Collections.Generic;
using UnityEngine;

namespace VFXLab.Fusion
{
    // One fused ability with its own choreography. Lab probes only; no production contracts.
    public sealed class FusionLabCast : MonoBehaviour
    {
        public FusionCatalog.Recipe Recipe { get; private set; }
        public float Age { get; private set; }
        public float Damage { get; private set; }
        public float Radius { get; private set; }
        public int DamageEvents { get; private set; }
        public int Blocks { get; private set; }
        public int ChainHops { get; private set; }
        public int ProjectileCount { get; private set; }
        public float CasterHealth { get; private set; } = 100;
        public const float Duration = 7;
        public bool Finished => Age >= Duration;
        public bool SimulateAutomatically = true;
        public bool VisualsEnabled = true;
        public UnifiedFusionVisual Visual { get; private set; }
        public bool Collapsed { get; private set; }
        IList<FusionLabTarget> targets;
        Vector3 origin, center;
        int level, events;
        bool appliedControl;
        float nextTick = .8f;
        Collider barrier;
        sealed class Bolt
        {
            public Vector3 from,to,previous;
            public float start;
            public bool impacted;
        }
        readonly List<Bolt> bolts=new List<Bolt>();
        public void Initialize(FusionCatalog data,FusionCatalog.Recipe recipe,int power,
            Vector3 from,Vector3 point,IList<FusionLabTarget> probes,Material unusedLegacyMaterial)
        {
            if(gameObject.scene.path!=FusionLabController.ScenePath || !data.curated || recipe.form==FusionForm.Legacy)
                throw new System.InvalidOperationException("Use a curated recipe in the VFX lab.");
            Recipe=recipe;level=Mathf.Clamp(power,1,15);origin=from;center=point;targets=probes;
            Damage=recipe.baseDamage*(1+.18f*(level-1));Radius=recipe.baseRadius*(1+.018f*(level-1));
            if(VisualsEnabled)
            {
                var node=new GameObject("Uma magia / "+recipe.title);node.transform.SetParent(transform,false);
                Visual=node.AddComponent<UnifiedFusionVisual>();Visual.Initialize(data.art,recipe.form,from,point,level);
            }
            if(recipe.form==FusionForm.SolarShield)
            {
                var node=new GameObject("Collider do Escudo Solar");node.transform.SetParent(transform,false);
                node.transform.position=origin+Vector3.ProjectOnPlane(center-origin,Vector3.up).normalized*1.4f;
                node.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(center-origin,Vector3.up));
                var box=node.AddComponent<BoxCollider>();box.size=new Vector3(2.3f,2.3f,.9f);barrier=box;Physics.SyncTransforms();
            }
        }
        public void Step(float dt)
        {
            if(Recipe==null||Finished||!float.IsFinite(dt)||dt<=0)return;
            dt=Mathf.Min(dt,.1f);Age+=dt;
            foreach(var target in targets)if(target!=null)target.Step(dt);
            switch(Recipe.form)
            {
                case FusionForm.VolcanicBoulder:
                    if(!Collapsed&&Age>=2){Collapsed=true;Area(center,Radius,Damage,FusionElement.Fire);}
                    break;
                case FusionForm.GlacialBoulder:
                    if(!Collapsed&&Age>=2){Collapsed=true;Area(center,Radius,Damage,FusionElement.Ice);}
                    break;
                case FusionForm.FireClone:
                    if(events<3&&Age>=1.1f+events){FireBolt(UnifiedFusionVisual.ClonePoint(origin,center)+Vector3.up*1.2f);events++;}
                    if(!Collapsed&&Age>=4.8f){Collapsed=true;Area(UnifiedFusionVisual.ClonePoint(origin,center),Radius,Damage*.55f,FusionElement.Fire);}
                    break;
                case FusionForm.ConductiveRoots:
                    if(!appliedControl&&Age>=.7f){appliedControl=true;Area(center,Radius,Damage*.15f,FusionElement.Nature,true);}
                    if(events<3&&Age>=1.2f+events){Conduct();events++;}
                    break;
                case FusionForm.GravityMeteor:
                    if(Age>.3f&&Age<3.5f)Pull(dt,Radius*1.6f);
                    if(!Collapsed&&Age>=3.5f){Collapsed=true;Area(center,Radius,Damage*1.3f,FusionElement.Fire|FusionElement.Arcane);}
                    break;
                case FusionForm.CryoSingularity:
                    if(Age<2.3f)Pull(dt,Radius*1.6f);
                    if(!appliedControl&&Age>=2.35f)
                    {
                        appliedControl=true;
                        foreach(var target in targets)if(InRange(target,center,Radius))
                        {Hit(target,Damage*.25f,FusionElement.Ice);target.FreezeFor(2.1f);}
                    }
                    if(!Collapsed&&Age>=4.2f){Collapsed=true;Area(center,Radius,Damage,FusionElement.Ice);}
                    break;
                case FusionForm.SolarShield:
                    if(events<3&&Age>=1+events)
                    {
                        var ray=new Ray(center+Vector3.up*1.2f,(origin-center-Vector3.up*1.2f).normalized);
                        bool blocked=barrier.Raycast(ray,out var hit,Vector3.Distance(ray.origin,origin));
                        if(Visual!=null)Visual.Chain(new[]{ray.origin,blocked?hit.point:origin},Age);
                        if(blocked){Blocks++;FireBolt(barrier.transform.position);}else CasterHealth-=12;
                        events++;
                    }
                    if(Age>=4.5f&&barrier!=null)barrier.enabled=false;
                    break;
                case FusionForm.EmberCyclone:
                    if(Age>.4f&&Age<4.7f)Pull(dt,Radius*1.35f);
                    if(Age>=nextTick&&Age<4.7f){nextTick+=.6f;Area(center,Radius,Damage*.16f,FusionElement.Fire);}
                    break;
            }
            UpdateBolts();
            float impact=Recipe.form==FusionForm.GravityMeteor?3.5f:Recipe.form==FusionForm.CryoSingularity?4.2f:
                Recipe.form==FusionForm.FireClone?4.8f:2;
            if(Visual!=null)Visual.Draw(Age,impact);
        }
        bool InRange(FusionLabTarget target,Vector3 point,float radius)=>target!=null&&target.Alive&&
            Vector3.ProjectOnPlane(target.transform.position-point,Vector3.up).sqrMagnitude<=radius*radius;
        void Hit(FusionLabTarget target,float amount,FusionElement elements,bool root=false)
        {if(target==null||!target.Alive)return;target.Receive(amount,elements,root,false);DamageEvents++;}
        void Area(Vector3 point,float radius,float amount,FusionElement elements,bool root=false)
        {foreach(var target in targets)if(InRange(target,point,radius))Hit(target,amount,elements,root);}
        void Pull(float dt,float radius)
        {foreach(var target in targets)if(InRange(target,center,radius))target.Pull(center,1.6f*dt);}
        FusionLabTarget Nearest(Vector3 point,HashSet<FusionLabTarget> excluded=null,float range=20)
        {
            FusionLabTarget best=null;float nearest=range;
            foreach(var target in targets)
            {
                if(target==null||!target.Alive||excluded!=null&&excluded.Contains(target))continue;
                float d=Vector3.Distance(point,target.transform.position);
                if(d<nearest){nearest=d;best=target;}
            }
            return best;
        }
        void Conduct()
        {
            var visited=new HashSet<FusionLabTarget>();var points=new List<Vector3>{center+Vector3.up*2.1f};
            Vector3 previous=center;int count=level>=8?4:3;
            for(int i=0;i<count;i++)
            {
                var target=Nearest(previous,visited,i==0?Radius+1:5);if(target==null)break;
                Hit(target,Damage*.26f*(i==0?1:.75f),FusionElement.Lightning,true);visited.Add(target);
                points.Add(target.transform.position+Vector3.up*.2f);previous=target.transform.position;if(i>0)ChainHops++;
            }
            if(Visual!=null)Visual.Chain(points,Age);
        }
        void FireBolt(Vector3 from)
        {
            var target=Nearest(center);if(target==null)return;
            bolts.Add(new Bolt{from=from,to=target.transform.position+Vector3.up*.15f,previous=from,start=Age});ProjectileCount++;
        }
        void UpdateBolts()
        {
            for(int i=0;i<bolts.Count;i++)
            {
                var bolt=bolts[i];float progress=Mathf.Clamp01((Age-bolt.start)/.65f);Vector3 p=Vector3.Lerp(bolt.from,bolt.to,progress);
                if(!bolt.impacted)
                {
                    FusionLabTarget struck=null;float nearest=float.PositiveInfinity;
                    foreach(var target in targets)
                    {
                        if(target==null||!target.Alive)continue;
                        Vector3 delta=p-bolt.previous;float along=delta.sqrMagnitude<.00001f?0:Mathf.Clamp01(Vector3.Dot(target.transform.position-bolt.previous,delta)/delta.sqrMagnitude);
                        Vector3 closest=bolt.previous+delta*along;
                        if(Vector3.Distance(closest,target.transform.position)>.5f||along>=nearest)continue;
                        nearest=along;struck=target;
                    }
                    if(struck!=null){Hit(struck,Damage*.38f,FusionElement.Fire);bolt.impacted=true;}
                    else if(progress>=1)bolt.impacted=true;
                    bolt.previous=p;
                }
                if(Visual!=null)Visual.Bolt(i,bolt.from,bolt.to,progress,!bolt.impacted&&progress<1);
            }
        }
        void Update(){if(SimulateAutomatically)Step(Time.deltaTime);}
    }
}
