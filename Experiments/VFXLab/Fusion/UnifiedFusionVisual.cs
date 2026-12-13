using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VFXLab.Fusion
{
    // A single authored silhouette per recipe. Ingredient prefabs are never spawned here.
    public sealed class UnifiedFusionVisual : MonoBehaviour
    {
        public FusionForm Form { get; private set; }
        public Transform Body { get; private set; }
        UnifiedFusionArt art;
        Vector3 origin, center;
        Vector3 clonePoint;
        float size;
        Transform impact, fragments;
        readonly List<Transform> flames = new List<Transform>();
        readonly List<Transform> crystals = new List<Transform>();
        readonly List<Transform> chips = new List<Transform>();
        readonly List<Transform> bolts = new List<Transform>();
        readonly List<LineRenderer> rings = new List<LineRenderer>();
        readonly List<LineRenderer> chains = new List<LineRenderer>();
        float chainUntil;
        RootBranchGrowth conductingGrowth;

        public void Initialize(UnifiedFusionArt data, FusionForm form, Vector3 from, Vector3 target, int level)
        {
            art = data; Form = form; origin = from; center = target; size = 1 + .012f * (level - 1);
            clonePoint=ClonePoint(origin,center);
            Body = new GameObject("Forma única / " + form).transform; Body.SetParent(transform,false);
            switch (form)
            {
                case FusionForm.VolcanicBoulder:
                case FusionForm.GlacialBoulder:
                case FusionForm.GravityMeteor:
                    Piece(Body,art.boulder,form == FusionForm.GlacialBoulder ? art.ice : art.stone,Vector3.zero,Vector3.one);
                    if (form == FusionForm.GlacialBoulder) Crown(Body,10,art.ice,.85f);
                    else Fire(Body,form == FusionForm.GravityMeteor ? 12 : 10,.8f,.6f);
                    Fissures(Body,form == FusionForm.GravityMeteor ? art.gravity : art.hotCore);
                    if (form == FusionForm.GravityMeteor) { rings.Add(Line(art.gravity,49,.055f)); rings.Add(Line(art.gravity,49,.035f)); }
                    break;
                case FusionForm.FireClone:
                    Piece(Body,art.wizard,art.projection!=null?art.projection:art.fire,Vector3.zero,Vector3.one);
                    Fire(Body,14,.4f,1.3f);
                    Body.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(center - ClonePoint(origin,center),Vector3.up));
                    break;
                case FusionForm.ConductiveRoots:
                    var branches=new GameObject("Galhos condutores em crescimento");branches.transform.SetParent(Body,false);
                    branches.AddComponent<MeshFilter>();
                    var bark=branches.AddComponent<MeshRenderer>();bark.sharedMaterials=new[]{art.bark,art.electricity};
                    bark.shadowCastingMode=ShadowCastingMode.Off;
                    conductingGrowth=branches.AddComponent<RootBranchGrowth>();conductingGrowth.AnimateGrowth(0,0);
                    Piece(Body,art.shard,art.electricity,Vector3.up*2.1f,new Vector3(.3f,.55f,.3f));
                    break;
                case FusionForm.CryoSingularity:
                    Piece(Body,art.boulder,art.gravity,Vector3.zero,Vector3.one*.55f);
                    Crown(Body,12,art.ice,1.25f);rings.Add(Line(art.ice,49,.045f));
                    break;
                case FusionForm.SolarShield:
                    Piece(Body,art.boulder,art.solar,Vector3.zero,new Vector3(1.15f,1.15f,.45f));
                    Fire(Body,12,.9f,0);rings.Add(Line(art.hotCore,49,.08f));
                    Body.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(center-origin,Vector3.up));
                    break;
                case FusionForm.EmberCyclone:
                    for(int i=0;i<24;i++)flames.Add(Piece(Body,art.flame,i%3==0?art.hotCore:art.fire,Vector3.zero,new Vector3(.25f,.8f,.25f)));
                    for(int i=0;i<3;i++)rings.Add(Line(i==0?art.hotCore:art.fire,65,.07f));
                    break;
            }
            impact=new GameObject("Impacto integrado").transform;impact.SetParent(transform,false);impact.position=center;
            fragments=new GameObject("Fragmentos da própria magia").transform;fragments.SetParent(transform,false);
            for(int i=0;i<14;i++)
            {
                var chip=Piece(fragments,form==FusionForm.GlacialBoulder||form==FusionForm.CryoSingularity?art.shard:art.boulder,
                    form==FusionForm.GlacialBoulder||form==FusionForm.CryoSingularity?art.ice:art.stone,Vector3.zero,Vector3.one*.14f);
                chips.Add(chip);
            }
            for(int i=0;i<10;i++)
            {
                float a=i*Mathf.PI*2/10;
                crystals.Add(Piece(impact,art.shard,form==FusionForm.GlacialBoulder||form==FusionForm.CryoSingularity?art.ice:art.hotCore,
                    new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*1.4f,new Vector3(.18f,.7f,.18f)));
            }
            if(form==FusionForm.FireClone||form==FusionForm.SolarShield)
                for(int i=0;i<3;i++)
                {
                    var bolt=new GameObject("Chama lançada pela fusão").transform;bolt.SetParent(transform,false);
                    Piece(bolt,art.boulder,art.hotCore,Vector3.zero,Vector3.one*.18f);
                    for(int j=0;j<4;j++)Piece(bolt,art.flame,art.fire,new Vector3((j%2)*.12f,0,-j*.12f),new Vector3(.16f,.5f,.16f)).localRotation=Quaternion.Euler(-90,0,0);
                    bolt.gameObject.SetActive(false);bolts.Add(bolt);
                }
            for(int i=0;i<4;i++){var line=Line(form==FusionForm.ConductiveRoots?art.electricity:art.hotCore,9,.06f);line.enabled=false;chains.Add(line);}
            if(form==FusionForm.FireClone)impact.position=clonePoint;
            impact.gameObject.SetActive(false);fragments.gameObject.SetActive(false);
        }
        Transform Piece(Transform parent,Mesh mesh,Material material,Vector3 position,Vector3 scale)
        {
            var node=new GameObject(mesh.name);node.transform.SetParent(parent,false);node.transform.localPosition=position;node.transform.localScale=scale;
            node.AddComponent<MeshFilter>().sharedMesh=mesh;var r=node.AddComponent<MeshRenderer>();r.sharedMaterial=material;
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;return node.transform;
        }
        LineRenderer Line(Material material,int count,float width)
        {
            var node=new GameObject("Traço da fusão");node.transform.SetParent(transform,false);
            var line=node.AddComponent<LineRenderer>();line.sharedMaterial=material;line.positionCount=count;line.widthMultiplier=width;
            line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;return line;
        }
        void Fire(Transform parent,int count,float radius,float height)
        {
            for(int i=0;i<count;i++)
            {
                float a=i*Mathf.PI*2/count;
                flames.Add(Piece(parent,art.flame,i%4==0?art.hotCore:art.fire,
                    new Vector3(Mathf.Cos(a)*radius,height+(i%3)*.12f,Mathf.Sin(a)*radius),new Vector3(.22f,.65f,.22f)));
            }
        }
        void Crown(Transform parent,int count,Material material,float radius)
        {
            for(int i=0;i<count;i++)
            {
                float a=i*Mathf.PI*2/count;
                var shard=Piece(parent,art.shard,material,new Vector3(Mathf.Cos(a),.15f,Mathf.Sin(a))*radius,new Vector3(.18f,.65f,.18f));
                shard.localRotation=Quaternion.Euler(Mathf.Cos(a)*40,a*Mathf.Rad2Deg,Mathf.Sin(a)*40);
            }
        }
        void Fissures(Transform parent,Material material)
        {
            for(int i=0;i<6;i++)
            {
                var line=Line(material,7,.035f);line.transform.SetParent(parent,false);line.useWorldSpace=false;
                for(int p=0;p<7;p++)
                {
                    float a=i*Mathf.PI/3+(p%2)*.12f;float y=-.65f+p*.21f;float r=Mathf.Sqrt(Mathf.Max(.2f,1-y*y));
                    line.SetPosition(p,new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r)*1.02f);
                }
            }
        }
        public static Vector3 ClonePoint(Vector3 origin,Vector3 center)
        {var p=Vector3.Lerp(origin,center,.46f);p.y=center.y;return p;}
        public void SetClonePoint(Vector3 point){clonePoint=point;if(Form==FusionForm.FireClone)impact.position=point;}
        public void SetOriginAndTarget(Vector3 from,Vector3 target){origin=from;center=target;}
        public void SetImpactPoint(Vector3 point){center=point;impact.position=point;}
        public static Vector3 Flight(Vector3 from,Vector3 to,float t)
        {return Vector3.Lerp(from,to,t)+Vector3.up*Mathf.Sin(t*Mathf.PI)*1.15f;}
        public void Bolt(int index,Vector3 from,Vector3 to,float progress,bool active)
        {
            if(index>=bolts.Count)return;var bolt=bolts[index];bolt.gameObject.SetActive(active);
            bolt.position=Vector3.Lerp(from,to,progress);if((to-from).sqrMagnitude>.001f)bolt.rotation=Quaternion.LookRotation(to-from);
        }
        public void Chain(IList<Vector3> points,float age)
        {
            chainUntil=age+.3f;
            for(int i=0;i<chains.Count;i++)
            {
                chains[i].enabled=i+1<points.Count;if(!chains[i].enabled)continue;
                for(int p=0;p<9;p++)chains[i].SetPosition(p,Vector3.Lerp(points[i],points[i+1],p/8f)+Vector3.up*((p%2)*.13f));
            }
        }
        public void Draw(float age,float impactAt)
        {
            float appear=Mathf.SmoothStep(0,1,age/.5f),fade=1-Mathf.SmoothStep(0,1,(age-4.7f)/.8f);
            // A zero Y scale leaves roots/cyclone faces covering the screen with a
            // singular normal matrix. The resulting non-finite lighting spreads
            // through Bloom. Hide the finished body before that scale is reached.
            bool fadedBody=Form==FusionForm.FireClone||Form==FusionForm.SolarShield||Form==FusionForm.ConductiveRoots||Form==FusionForm.EmberCyclone;
            if(fadedBody)Body.gameObject.SetActive(appear>.001f&&fade>.001f);
            bool rock=Form==FusionForm.VolcanicBoulder||Form==FusionForm.GlacialBoulder;
            if(rock)
            {
                Body.position=Flight(origin,center+Vector3.up*.95f,Mathf.InverseLerp(.6f,impactAt,age));
                Body.rotation=Quaternion.Euler(age*70,age*110,age*35);Body.localScale=Vector3.one*size*(Form==FusionForm.VolcanicBoulder?1.05f:.95f)*appear;
                Body.gameObject.SetActive(age<impactAt&&appear>.001f);
            }
            else if(Form==FusionForm.FireClone)
            {
                Body.position=clonePoint+Vector3.up*(Mathf.Sin(age*3)*.025f);
                Body.localScale=Vector3.one*size*appear*fade;
            }
            else if(Form==FusionForm.GravityMeteor)
            {
                Body.position=center+Vector3.up*(age<2.4f?Mathf.Lerp(4.8f,3.2f,Mathf.Clamp01(age)):Mathf.Lerp(3.2f,.85f,Mathf.InverseLerp(2.4f,impactAt,age)));
                Body.rotation=Quaternion.Euler(age*25,age*60,age*12);Body.localScale=Vector3.one*1.25f*size*appear;
                Body.gameObject.SetActive(age<impactAt&&appear>.001f);
            }
            else if(Form==FusionForm.CryoSingularity)
            {
                Body.position=center+Vector3.up*1.4f;Body.rotation=Quaternion.Euler(0,age*100,0);
                Body.localScale=Vector3.one*appear*(age<2.4f?1:.8f);Body.gameObject.SetActive(age<impactAt&&appear>.001f);
            }
            else if(Form==FusionForm.SolarShield)
            {
                Body.position=origin+Vector3.ProjectOnPlane(center-origin,Vector3.up).normalized*1.4f;
                Body.localScale=Vector3.one*appear*fade;
            }
            else {Body.position=center;Body.localScale=new Vector3(1,appear*fade,1);}
            if(conductingGrowth!=null&&Body.gameObject.activeSelf)conductingGrowth.AnimateGrowth(Mathf.Min(age*1.3f,5.2f),(size-1)/.168f);
            for(int i=0;Body.gameObject.activeSelf&&i<flames.Count;i++)
            {
                float pulse=.8f+Mathf.Sin(age*9+i*2.1f)*.2f;
                if(Form==FusionForm.EmberCyclone)
                {
                    float f=i/(float)flames.Count,a=age*5+f*Mathf.PI*7;
                    flames[i].localPosition=new Vector3(Mathf.Cos(a)*(.4f+f),f*2.9f,Mathf.Sin(a)*(.4f+f));
                    flames[i].localScale=new Vector3(.3f,.9f*pulse,.3f);flames[i].localRotation=Quaternion.Euler(10,a*Mathf.Rad2Deg,-25);
                }
                else flames[i].localScale=new Vector3(.22f,.7f*pulse,.22f);
            }
            for(int r=0;r<rings.Count;r++)
            {
                var line=rings[r];line.enabled=Form==FusionForm.GravityMeteor?age<impactAt:age<4.7f;
                for(int p=0;p<line.positionCount;p++)
                {
                    float f=p/(float)(line.positionCount-1),a=f*Mathf.PI*(Form==FusionForm.EmberCyclone?7:2)+age*3+r*2;
                    Vector3 offset=Form==FusionForm.EmberCyclone?new Vector3(Mathf.Cos(a)*(.35f+f),f*2.8f,Mathf.Sin(a)*(.35f+f)):
                        Form==FusionForm.SolarShield?Body.rotation*new Vector3(Mathf.Cos(a)*1.2f,Mathf.Sin(a)*1.2f,0):
                        new Vector3(Mathf.Cos(a)*1.65f,Mathf.Sin(a)*.45f,Mathf.Sin(a)*1.65f);
                    line.SetPosition(p,Body.position+offset);
                }
            }
            float since=age-impactAt;bool burst=since>=0&&since<1.3f;
            bool fragmentsAllowed=Form!=FusionForm.FireClone&&Form!=FusionForm.SolarShield&&Form!=FusionForm.ConductiveRoots&&Form!=FusionForm.EmberCyclone;
            fragments.gameObject.SetActive(burst&&fragmentsAllowed);impact.gameObject.SetActive(burst&&(fragmentsAllowed||Form==FusionForm.FireClone));
            impact.localScale=Vector3.one*Mathf.Sin(Mathf.Clamp01(since/1.3f)*Mathf.PI);
            for(int i=0;i<chips.Count;i++)
            {
                float a=i*2.399f;chips[i].position=center+new Vector3(Mathf.Cos(a)*since*2,.8f+since*3-since*since*4,Mathf.Sin(a)*since*2);
                chips[i].rotation=Quaternion.Euler(i*17+since*120,i*23,since*90);
            }
            if(age>chainUntil)foreach(var chain in chains)chain.enabled=false;
        }
    }
}
