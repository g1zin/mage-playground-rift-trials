using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Cosmetic variants are shared by live effects, never written back to laboratory assets.
public static class MageSpellReadability
{
    static readonly Dictionary<(Material,string),Material> variants=new Dictionary<(Material,string),Material>();
    static readonly Dictionary<Mesh,Mesh> debris=new Dictionary<Mesh,Mesh>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        foreach(var material in variants.Values)if(material!=null)Object.Destroy(material);
        variants.Clear();
        foreach(var mesh in debris.Values)if(mesh!=null)Object.Destroy(mesh);
        debris.Clear();
    }

    internal static Mesh DebrisMesh(Mesh source)
    {
        if(debris.TryGetValue(source,out var cached)&&cached!=null)return cached;
        var mesh=Object.Instantiate(source);mesh.name=source.name+" / cosmetic single-submesh debris";
        mesh.subMeshCount=1;mesh.SetTriangles(source.triangles,0);
        debris[source]=mesh;return mesh;
    }

    internal static Material Variant(Material source,string role,Color tint,Color emission=default,bool solid=false)
    {
        if(source==null)return null;
        if(variants.TryGetValue((source,role),out var cached)&&cached!=null)return cached;
        var material=new Material(source){name=source.name+" / gameplay "+role};
        if(solid)
        {
            material.shader=Shader.Find("Universal Render Pipeline/Lit");
            material.shaderKeywords=System.Array.Empty<string>();material.renderQueue=-1;
            material.SetOverrideTag("RenderType","Opaque");
            material.SetFloat("_Surface",0);material.SetFloat("_SrcBlend",1);material.SetFloat("_DstBlend",0);material.SetFloat("_ZWrite",1);
        }
        material.SetColor("_BaseColor",tint);
        if(material.HasProperty("_Color"))material.SetColor("_Color",tint);
        if(material.HasProperty("_EmissionColor"))
        {
            material.SetColor("_EmissionColor",emission);
            if(emission.maxColorComponent>0)material.EnableKeyword("_EMISSION");
        }
        if(solid)material.SetFloat("_Smoothness",.15f);
        variants[(source,role)]=material;return material;
    }

    public static void Apply(ApprovedMagicVisual visual,string spell)
    {
        if(spell=="ArcaneBolt")
        {
            foreach(var body in visual.bodies)
            {
                var halo=body.GetComponent<Renderer>();
                if(halo!=null)
                {
                    var source=halo.sharedMaterial;
                    halo.sharedMaterial=Variant(source,"arcane halo",new Color(.65f,.025f,1.65f,.78f));
                    // A narrow dark violet silhouette remains readable even at high exposure.
                    var ink=Variant(source,"arcane contour",new Color(.07f,.002f,.18f,.95f));ink.renderQueue=2999;
                    var contour=new GameObject("Arcane contrast rim",typeof(MeshFilter),typeof(MeshRenderer));
                    contour.transform.SetParent(body,false);contour.transform.localScale=Vector3.one*1.035f;
                    contour.GetComponent<MeshFilter>().sharedMesh=body.GetComponent<MeshFilter>().sharedMesh;
                    var edge=contour.GetComponent<MeshRenderer>();edge.sharedMaterial=ink;edge.shadowCastingMode=ShadowCastingMode.Off;edge.receiveShadows=false;
                }
                var core=body.Find("Bright core")?.GetComponent<Renderer>();
                if(core!=null)core.sharedMaterial=Variant(core.sharedMaterial,"arcane core",new Color(.32f,.06f,.65f),new Color(2.4f,.85f,4),true);
            }
            Trails(visual,new Color(1.9f,.08f,3.5f,.95f),.34f,.28f);
        }
        else if(spell=="IceSpike")
        {
            foreach(var body in visual.bodies)
            {
                var surface=body.GetComponent<MeshRenderer>();var mesh=body.GetComponent<MeshFilter>();
                if(surface==null||mesh==null)continue;
                var source=surface.sharedMaterial;
                surface.sharedMaterial=Variant(source,"ice body",new Color(.04f,.34f,.7f),new Color(.015f,.27f,1.1f));
                var tip=new GameObject("Luminous ice tip",typeof(MeshFilter),typeof(MeshRenderer));
                tip.transform.SetParent(body,false);tip.transform.localPosition=Vector3.forward*.98f;tip.transform.localScale=Vector3.one*.14f;
                tip.GetComponent<MeshFilter>().sharedMesh=mesh.sharedMesh;
                var renderer=tip.GetComponent<MeshRenderer>();renderer.sharedMaterial=Variant(source,"ice tip",new Color(.15f,.6f,.9f),new Color(.3f,1.5f,3));
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                var rear=Object.Instantiate(tip,body);rear.name="Luminous ice rear tip";rear.transform.localPosition=Vector3.back*.62f;
            }
            Trails(visual,new Color(.08f,1.15f,2.6f,.9f),.32f,.19f);
        }
        else if(spell=="GraspingRoots"||spell=="ThornSpear")
        {
            foreach(var body in visual.bodies)
            {
                var renderer=body.GetComponent<MeshRenderer>();if(renderer==null)continue;
                var materials=renderer.sharedMaterials;
                for(int i=0;i<materials.Length;i++)
                {
                    bool tip=i>0||spell=="ThornSpear"&&body!=visual.bodies[0];
                    materials[i]=tip?Variant(materials[i],"living tip",new Color(.2f,.48f,.025f),new Color(.12f,.8f,.005f)):
                        Variant(materials[i],"root bark",new Color(.58f,.36f,.16f),new Color(.025f,.012f,.003f));
                }
                renderer.sharedMaterials=materials;
            }
            if(visual.aura!=null)
            {
                var renderer=visual.aura.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial=Variant(renderer.sharedMaterial,"nature motes",new Color(1.1f,1.8f,.09f,.65f));
                var main=visual.aura.main;main.startSizeMultiplier*=.7f;
            }
        }
    }

    static void Trails(ApprovedMagicVisual visual,Color tint,float lifetime,float width)
    {
        foreach(var trail in visual.GetComponentsInChildren<TrailRenderer>(true))
        {
            trail.sharedMaterial=Variant(trail.sharedMaterial,"flight trail",tint);
            trail.time=lifetime;trail.widthMultiplier=width;trail.minVertexDistance=.025f;
            trail.numCapVertices=1;trail.numCornerVertices=1;
            var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(.55f,.35f,.7f),1)},
                new[]{new GradientAlphaKey(.95f,0),new GradientAlphaKey(.55f,.5f),new GradientAlphaKey(0,1)});
            trail.colorGradient=gradient;
        }
    }
}
