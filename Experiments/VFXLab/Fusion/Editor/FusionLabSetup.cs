using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VFXLab.Fusion.Editor
{
    public static class FusionLabSetup
    {
        public const string Folder = "Assets/Experiments/VFXLab/Fusion";
        public const string CatalogPath = Folder + "/FusionCatalog.asset";
        [MenuItem("Tools/Mage Playground/VFX Lab/Install Fusion Lab")]
        public static void Install()
        {
            if (EditorApplication.isPlaying || EditorApplication.isCompiling ||
                Enumerable.Range(0,SceneManager.sceneCount).Any(i=>SceneManager.GetSceneAt(i).isDirty))
                throw new InvalidOperationException("Use saved scenes outside Play Mode.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FusionLabController.ScenePath) throw new InvalidOperationException("Open the existing VFX lab first.");
            if (UnityEngine.Object.FindAnyObjectByType<FusionLabController>() != null || AssetDatabase.LoadAssetAtPath<FusionCatalog>(CatalogPath) != null)
                throw new InvalidOperationException("Fusion lab already exists. Preserve authored settings.");
            var demo = UnityEngine.Object.FindAnyObjectByType<FireballVFXDemo>();
            if (demo == null) throw new InvalidOperationException("Existing spell demo is missing.");
            var data = ScriptableObject.CreateInstance<FusionCatalog>();
            try
            {
                var source = new SerializedObject(demo);
                var spells = source.FindProperty("skillPrefabs");
                string[] names = {"Bola de Fogo","Estilhaço de Gelo","Projétil Arcano","Escudo Mágico","Impacto Rochoso",
                    "Muralha de Pedra","Raízes","Passo Espectral","Cataclismo Meteórico","Tempestade de Gelo",
                    "Raio da Ruptura","Vórtice Arcano","Lança de Espinhos","Prisão de Gelo","Dragão de Fogo","Corrente Elétrica","Campo Gravitacional"};
                string[] ids = {"fireball","ice-spike","arcane-bolt","magic-shield","rock-impact","stone-wall","grasping-roots","spectral-step",
                    "meteor-cataclysm","frost-storm","arcane-rupture","arcane-vortex","thorn-spear","ice-prison","fire-dragon","chain-lightning","gravity-well"};
                string[] adjectives = {"Ígneo","Glacial","Arcano","Protetor","Rochoso","Pétreo","Silvestre","Espectral","Meteórico","Invernal","da Ruptura","do Vórtice","Espinhoso","Criogênico","Dracônico","Elétrico","Gravitacional"};
                var elements = new[]{FusionElement.Fire,FusionElement.Ice,FusionElement.Arcane,FusionElement.Arcane,FusionElement.Stone,
                    FusionElement.Stone,FusionElement.Nature,FusionElement.Arcane,FusionElement.Fire,FusionElement.Ice,FusionElement.Arcane,
                    FusionElement.Arcane,FusionElement.Nature,FusionElement.Ice,FusionElement.Fire,FusionElement.Lightning,FusionElement.Arcane};
                data.ingredients = new FusionCatalog.Ingredient[17];
                for (int i=0;i<17;i++)
                {
                    var item = new FusionCatalog.Ingredient {id=ids[i],title=names[i],adjective=adjectives[i],element=elements[i],color=Tint(elements[i])};
                    if (i == 0) item.fireball = source.FindProperty("projectilePrefab").objectReferenceValue as FireballVFXController;
                    else item.visual = spells.GetArrayElementAtIndex(i-1).objectReferenceValue as SkillVFXEffect;
                    data.ingredients[i] = item;
                }
                var recipes = new System.Collections.Generic.List<FusionCatalog.Recipe>();
                for (int a=0;a<17;a++) for(int b=a+1;b<17;b++)
                {
                    var r = new FusionCatalog.Recipe {id=ids[a]+"__"+ids[b],first=a,second=b};
                    bool gravity=r.Has(FusionCatalog.Gravity)||r.Has(FusionCatalog.Vortex);
                    r.pattern=gravity?FusionPattern.Singularity:r.Has(FusionCatalog.Blink)?FusionPattern.Echo:
                        r.Has(FusionCatalog.Wall)||r.Has(FusionCatalog.Shield)?FusionPattern.Barrier:
                        r.Has(FusionCatalog.Meteor)||r.Has(FusionCatalog.Frost)||r.Has(FusionCatalog.Beam)?FusionPattern.Cataclysm:FusionPattern.Projectile;
                    bool ultimate=r.Has(FusionCatalog.Meteor)||r.Has(FusionCatalog.Frost)||r.Has(FusionCatalog.Beam);
                    r.baseDamage=ultimate?23:12; r.baseRadius=gravity?2.8f:ultimate?3.2f:2.4f; r.cooldown=ultimate?35:gravity?18:12;
                    r.title=Title(data,r);r.description=Describe(data,r);recipes.Add(r);
                }
                data.recipes=recipes.ToArray();
                if(!data.Validate(out var error))throw new Exception(error);
                AssetDatabase.CreateAsset(data,CatalogPath);
                var probe = new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Fusion lab probes"};
                probe.SetFloat("_Smoothness",.15f);AssetDatabase.CreateAsset(probe,Folder+"/Probe.mat");
                var glow = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")){name="Fusion seal"};
                glow.SetColor("_BaseColor",new Color(.5f,.8f,1));AssetDatabase.CreateAsset(glow,Folder+"/Seal.mat");
                var root = new GameObject("Fusion laboratory - isolated prototypes");SceneManager.MoveGameObjectToScene(root,scene);
                var lab=root.AddComponent<FusionLabController>();lab.catalog=data;lab.originalDemo=demo;
                lab.launchPoint=(Transform)source.FindProperty("launchPoint").objectReferenceValue;lab.probeMaterial=probe;lab.effectMaterial=glow;
                EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene))throw new Exception("Lab save failed.");
                AssetDatabase.SaveAssetIfDirty(data);
                Directory.CreateDirectory("Reports/FusionLab");
                var markdown=new StringBuilder("# Catálogo experimental — 136 fusões\n\nPares distintos e não ordenados. Sem autofusão, triplas ou recursão. Valores são propostas do lab.\n\n| Fusão | Ingredientes | Família | Dano base | CD proposto |\n|---|---|---|---:|---:|\n");
                foreach(var r in data.recipes)markdown.AppendLine($"| {r.title} | {data.ingredients[r.first].title} + {data.ingredients[r.second].title} | {r.pattern} | {r.baseDamage} | {r.cooldown}s |");
                File.WriteAllText("Reports/FusionLab/Catalog.md",markdown.ToString());
                Debug.Log("Fusion lab installed: 17 ingredients, 136 recipes. Production scenes untouched.");
            }
            catch {if(!AssetDatabase.Contains(data))UnityEngine.Object.DestroyImmediate(data);throw;}
        }
        static Color Tint(FusionElement element)=>element==FusionElement.Fire?new Color(1,.25f,.04f):
            element==FusionElement.Ice?new Color(.2f,.8f,1):element==FusionElement.Stone?new Color(.7f,.5f,.2f):
            element==FusionElement.Nature?new Color(.3f,1,.2f):element==FusionElement.Lightning?new Color(.7f,.85f,1):new Color(.7f,.3f,1);
        static string Title(FusionCatalog data,FusionCatalog.Recipe r)
        {
            if(r.Has(8)&&r.Has(16))return "Meteoro Gravitacional";
            if(r.Has(13)&&r.Has(16))return "Zero Absoluto";
            if(r.Has(6)&&r.Has(15))return "Raízes Condutoras";
            if(r.Has(0)&&r.Has(11))return "Ciclone de Brasas";
            if(r.Has(0)&&r.Has(12))return "Espinho Incandescente";
            if(r.Has(1)&&r.Has(4))return "Núcleo Glacial";
            if(r.Has(14)&&r.Has(16))return "Dragão da Singularidade";
            if(r.Has(0)&&r.Has(5))return "Muralha Vulcânica";
            if(r.Has(1)&&r.Has(7))return "Recuo Glacial";
            // Both ingredients stay explicit: no hidden equivalence between recipes.
            string noun=r.pattern==FusionPattern.Singularity?"Singularidade":r.pattern==FusionPattern.Echo?"Eco":
                r.pattern==FusionPattern.Barrier?"Bastião":r.pattern==FusionPattern.Cataclysm?"Cataclismo":"Convergência";
            return noun+" / "+data.ingredients[r.first].title+" + "+data.ingredients[r.second].title;
        }
        static string Describe(FusionCatalog data,FusionCatalog.Recipe r)
        {
            string text=r.pattern==FusionPattern.Singularity?"Agrupa alvos e libera os efeitos no colapso, sem empurrões opostos.":
                r.pattern==FusionPattern.Echo?"A magia deixa um eco que repete parte do impacto após a manifestação espectral.":
                r.pattern==FusionPattern.Barrier?"Proteção física intercepta três disparos de teste e libera a energia combinada.":
                r.pattern==FusionPattern.Cataclysm?"Campo de impactos combina as duas assinaturas elementais.":"Impacto combinado aplica os dois elementos no mesmo ponto.";
            var e=data.Elements(r);
            if((e&FusionElement.Fire)!=0)text+=" Aplica queimadura.";
            if((e&FusionElement.Ice)!=0)text+=r.Has(13)?" Congela alvos comuns.":" Aplica lentidão.";
            if(r.Has(6)||r.Has(12))text+=" Enraíza alvos comuns.";
            if(r.Has(15))text+=" Conduz descargas a alvos próximos.";
            if(r.Has(8)||r.Has(9)||r.Has(10))text+=" Receita de ultimate: exigirá seu desbloqueio na integração futura.";
            return text;
        }
    }
}
