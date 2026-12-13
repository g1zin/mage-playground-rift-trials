using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace VFXLab.Fusion.Editor
{
    public static class CuratedFusionSetup
    {
        const string Folder=FusionLabSetup.Folder+"/UnifiedArt";
        [MenuItem("Tools/Mage Playground/VFX Lab/Refine Curated Fusions")]
        static void Menu()=>Apply();
        public static object Apply()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(EditorApplication.isPlaying||scene.isDirty||scene.path!=FusionLabController.ScenePath)
                throw new InvalidOperationException("Use the saved lab outside Play Mode.");
            var catalog=AssetDatabase.LoadAssetAtPath<FusionCatalog>(FusionLabSetup.CatalogPath);
            if(catalog==null||catalog.curated||AssetDatabase.IsValidFolder(Folder))throw new InvalidOperationException("Preserve an existing curated pass.");
            if(!AssetDatabase.IsValidFolder(FusionLabSetup.Folder+"/Archive"))AssetDatabase.CreateFolder(FusionLabSetup.Folder,"Archive");
            if(!AssetDatabase.CopyAsset(FusionLabSetup.CatalogPath,FusionLabSetup.Folder+"/Archive/AllPairsCatalog.asset"))
                throw new Exception("Could not preserve the previous catalog.");
            AssetDatabase.CreateFolder(FusionLabSetup.Folder,"UnifiedArt");
            var art=ScriptableObject.CreateInstance<UnifiedFusionArt>();
            var source=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Combat/Skills/RockImpactArt/FacetedBoulder.asset");
            if(source==null)throw new Exception("Existing boulder mesh missing.");
            art.boulder=UnityEngine.Object.Instantiate(source);art.boulder.name="Fusion faceted boulder";
            var bounds=art.boulder.bounds;float scale=2/Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
            art.boulder.vertices=art.boulder.vertices.Select(v=>(v-bounds.center)*scale).ToArray();art.boulder.RecalculateBounds();
            AssetDatabase.CreateAsset(art.boulder,Folder+"/Boulder.asset");
            art.flame=Crystal(true);AssetDatabase.CreateAsset(art.flame,Folder+"/FlameTongue.asset");
            art.shard=Crystal(false);AssetDatabase.CreateAsset(art.shard,Folder+"/IceShard.asset");
            art.wizard=Wizard();AssetDatabase.CreateAsset(art.wizard,Folder+"/WizardProjection.asset");
            art.stone=Material("CharredStone",new Color(.16f,.095f,.065f),0);
            art.fire=Material("LivingFire",new Color(1,.22f,.025f),.8f);
            art.projection=Material("FireProjection",new Color(1,.48f,.1f),.55f);
            art.hotCore=Material("MoltenCore",new Color(1,.65f,.12f),2);
            art.ice=Material("GlacialCrystal",new Color(.2f,.65f,.95f),.6f);
            art.gravity=Material("Singularity",new Color(.24f,.03f,.4f),1.4f);
            art.bark=Material("ConductorRoots",new Color(.35f,.2f,.09f),.06f);
            art.electricity=Material("LightningVeins",new Color(.45f,.8f,1),2);
            art.solar=Material("SolarMembrane",new Color(1,.24f,.035f,.18f),.3f);
            art.solar.SetFloat("_Surface",1);art.solar.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            art.solar.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);art.solar.SetFloat("_ZWrite",0);
            art.solar.SetOverrideTag("RenderType","Transparent");art.solar.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");art.solar.renderQueue=3000;
            EditorUtility.SetDirty(art.solar);AssetDatabase.SaveAssetIfDirty(art.solar);
            AssetDatabase.CreateAsset(art,Folder+"/UnifiedFusionArt.asset");
            var recipes=new List<FusionCatalog.Recipe>();
            void Add(int a,int b,FusionForm form,string title,string description,float damage,float radius,float cd)
            {
                int first=Mathf.Min(a,b),second=Mathf.Max(a,b);
                recipes.Add(new FusionCatalog.Recipe{first=first,second=second,id=catalog.ingredients[first].id+"__"+catalog.ingredients[second].id,
                    title=title,description=description,form=form,
                    pattern=form==FusionForm.FireClone?FusionPattern.Echo:form==FusionForm.SolarShield?FusionPattern.Barrier:
                        form==FusionForm.GravityMeteor||form==FusionForm.CryoSingularity||form==FusionForm.EmberCyclone?FusionPattern.Singularity:FusionPattern.Projectile,
                    baseDamage=damage,baseRadius=radius,cooldown=cd});
            }
            Add(0,4,FusionForm.VolcanicBoulder,"Pedrona de Fogo","Uma rocha enorme, com fissuras e chamas, descreve um arco e explode em fragmentos incandescentes. Aplica queimadura no impacto.",18,2.6f,14);
            Add(0,7,FusionForm.FireClone,"Clone de Fogo","Uma projeção flamejante do mago permanece no campo, dispara três chamas contra alvos próximos e se desfaz em uma explosão.",15,2.5f,18);
            Add(1,4,FusionForm.GlacialBoulder,"Rocha Glacial","Uma única rocha revestida de cristais de gelo é arremessada; seus estilhaços desaceleram os alvos atingidos.",17,2.6f,14);
            Add(6,15,FusionForm.ConductiveRoots,"Raízes Condutoras","As raízes crescem como uma formação condutora: prendem os alvos próximos e emitem três descargas que saltam entre inimigos.",15,2.8f,18);
            Add(8,16,FusionForm.GravityMeteor,"Meteoro Gravitacional","Um único meteoro de núcleo gravitacional fica suspenso, atrai os alvos e despenca numa implosão. Receita de ultimate.",25,3.2f,35);
            Add(13,16,FusionForm.CryoSingularity,"Zero Absoluto","Um núcleo de gelo comprime a área, atrai os alvos, congela o grupo e estilhaça a energia acumulada.",20,2.9f,22);
            Add(0,3,FusionForm.SolarShield,"Escudo Solar","Uma única proteção flamejante bloqueia os disparos de teste e responde a cada bloqueio com uma chama contra o alvo.",15,2.4f,16);
            Add(0,11,FusionForm.EmberCyclone,"Ciclone de Brasas","Um único tornado de fogo puxa os alvos para sua espiral, causando dano e queimadura durante a passagem.",16,2.8f,18);
            catalog.recipes=recipes.ToArray();catalog.curated=true;catalog.art=art;
            if(!catalog.Validate(out var error))throw new Exception(error);
            EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssetIfDirty(catalog);
            var lab=UnityEngine.Object.FindAnyObjectByType<FusionLabController>();
            Undo.RecordObject(lab,"Curated unified fusions");lab.first=0;lab.second=4;lab.powerLevel=1;lab.Automatic=false;
            EditorUtility.SetDirty(lab);EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new Exception("Could not save curated lab.");
            return new{recipes=catalog.recipes.Length,archivedPairs=136,artComplete=art.IsComplete,wizardVertices=art.wizard.vertexCount};
        }
        static Material Material(string name,Color color,float emission)
        {
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};
            material.SetColor("_BaseColor",color);material.SetFloat("_Smoothness",.12f);
            if(emission>0){material.EnableKeyword("_EMISSION");material.SetColor("_EmissionColor",new Color(color.r,color.g,color.b)*emission);}
            AssetDatabase.CreateAsset(material,Folder+"/"+name+".mat");return material;
        }
        static Mesh Crystal(bool flame)
        {
            var vertices=new List<Vector3>();var uv=new List<Vector2>();int sides=flame?6:4;
            var rings=flame?new[]{new Vector2(0,.18f),new Vector2(.3f,.33f),new Vector2(.7f,.16f),new Vector2(1,0)}:
                new[]{new Vector2(-.4f,0),new Vector2(.2f,.4f),new Vector2(1,0)};
            Vector3 P(int r,int s){float a=s*Mathf.PI*2/sides;return new Vector3(Mathf.Cos(a)*rings[r].y+(flame?r*r*.018f:0),rings[r].x,Mathf.Sin(a)*rings[r].y);}
            void Triangle(Vector3 a,Vector3 b,Vector3 c){vertices.Add(a);vertices.Add(b);vertices.Add(c);uv.Add(new Vector2(0,a.y));uv.Add(new Vector2(1,b.y));uv.Add(new Vector2(.5f,c.y));}
            for(int r=0;r<rings.Length-1;r++)for(int s=0;s<sides;s++)
            {Triangle(P(r,s),P(r+1,s),P(r+1,s+1));Triangle(P(r,s),P(r+1,s+1),P(r,s+1));}
            var mesh=new Mesh{name=flame?"Curved low-poly flame":"Faceted frost shard"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);
            mesh.SetTriangles(Enumerable.Range(0,vertices.Count).ToArray(),0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        static Mesh Wizard()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/WizardPolyArt/Prefabs/PolyArtWizardStandardMat.prefab");
            var instance=UnityEngine.Object.Instantiate(prefab);instance.hideFlags=HideFlags.HideAndDontSave;
            var temporary=new List<Mesh>();
            try
            {
                var clip=AssetDatabase.LoadAllAssetsAtPath("Assets/WizardPolyArt/Animations/Idle01.fbx").OfType<AnimationClip>().FirstOrDefault(c=>!c.name.StartsWith("__preview__"));
                if(clip!=null)clip.SampleAnimation(instance,.3f);
                var combine=new List<CombineInstance>();
                foreach(var renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var baked=new Mesh();renderer.BakeMesh(baked);temporary.Add(baked);
                    for(int sub=0;sub<baked.subMeshCount;sub++)combine.Add(new CombineInstance{mesh=baked,subMeshIndex=sub,transform=instance.transform.worldToLocalMatrix*renderer.transform.localToWorldMatrix});
                }
                foreach(var filter in instance.GetComponentsInChildren<MeshFilter>())
                    for(int sub=0;sub<filter.sharedMesh.subMeshCount;sub++)combine.Add(new CombineInstance{mesh=filter.sharedMesh,subMeshIndex=sub,transform=instance.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix});
                var result=new Mesh{name="Wizard fire projection",indexFormat=IndexFormat.UInt32};result.CombineMeshes(combine.ToArray(),true,true);
                result.RecalculateBounds();var bounds=result.bounds;float scale=2/Mathf.Max(.01f,bounds.size.y);
                result.vertices=result.vertices.Select(v=>new Vector3(v.x-bounds.center.x,v.y-bounds.min.y,v.z-bounds.center.z)*scale).ToArray();result.RecalculateBounds();
                return result;
            }
            finally{foreach(var mesh in temporary)UnityEngine.Object.DestroyImmediate(mesh);UnityEngine.Object.DestroyImmediate(instance);}
        }
    }
}
