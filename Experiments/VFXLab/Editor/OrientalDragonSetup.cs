using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace VFXLab.Editor
{
    public static class OrientalDragonSetup
    {
        private const string Root = "Assets/Experiments/VFXLab";
        private const string Folder = Root + "/Models/OrientalFireDragon";
        [MenuItem("Tools/Mage Playground/VFX Lab/Apply Oriental Fire Dragon")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying || EditorApplication.isCompiling) throw new InvalidOperationException("Exit Play Mode first.");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Models/FireDragon/FireDragon_MapModel.prefab") == null)
                throw new InvalidOperationException("Preserve the winged dragon map model before replacing the spell.");
            string path = Root + "/Prefabs/FireSerpentVFX.prefab";
            var prefab = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var data = new SerializedObject(prefab.GetComponent<ExperimentalSpellVFX>());
                var bodies = data.FindProperty("bodies");
                var old = Enumerable.Range(0, bodies.arraySize).Select(i => (Transform)bodies.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                var plumes = old.Where(t=>t != null && t.GetComponent<ParticleSystem>() != null).ToArray();
                if (plumes.Length != 4) throw new Exception("Expected four flame emitters.");
                foreach (var t in old.Except(plumes)) if (t != null) UnityEngine.Object.DestroyImmediate(t.gameObject);
                var dragon = Create(prefab);
                bodies.arraySize = 5; bodies.GetArrayElementAtIndex(0).objectReferenceValue = dragon;
                for (int i = 0; i < 4; i++) bodies.GetArrayElementAtIndex(i+1).objectReferenceValue = plumes[i];
                data.ApplyModifiedPropertiesWithoutUndo(); PrefabUtility.SaveAsPrefabAsset(prefab, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }
        public static Transform Create(GameObject parent)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(Root + "/Models", "OrientalFireDragon");
            var skin = Mat("Scales", new Color(.65f,.14f,.035f));
            var gold = Mat("Belly", new Color(1f,.62f,.13f));
            var mane = Mat("Mane", new Color(.96f,.32f,.035f));
            var ivory = Mat("Antlers", new Color(.97f,.85f,.54f));
            var dark = Mat("Brows", new Color(.22f,.045f,.02f));
            var eye = Mat("Eyes", new Color(1f,.83f,.12f));
            Mesh volume = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Models/FireDragon/FacetedVolume.asset");
            Mesh cone = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Models/FireDragon/Taper_0.asset");
            if (volume == null || cone == null) throw new Exception("Preserved low-poly meshes missing.");
            var root = Node(parent.transform,"Oriental serpentine fire dragon");
            var pose = root.gameObject.AddComponent<OrientalDragonPose>();
            var body = Node(root,"Flexible faceted body"); pose.body = body.gameObject.AddComponent<MeshFilter>();
            body.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] {skin, gold};
            var head = Node(root,"Oriental dragon head"); pose.head = head;
            Part(head,"Long angular skull",volume,skin,new Vector3(0,.05f,0),new Vector3(.29f,.25f,.4f));
            Part(head,"Elongated muzzle",volume,skin,new Vector3(0,-.035f,.42f),new Vector3(.23f,.13f,.32f));
            Part(head,"Golden lower jaw",volume,gold,new Vector3(0,-.16f,.3f),new Vector3(.2f,.06f,.38f));
            Part(head,"Nose",volume,dark,new Vector3(0,.015f,.68f),new Vector3(.2f,.06f,.065f));
            for(int side=-1;side<=1;side+=2)
            {
                Part(head,"Golden eye "+side,volume,eye,new Vector3(side*.26f,.12f,.14f),new Vector3(.055f,.085f,.12f));
                Part(head,"Pupil "+side,volume,dark,new Vector3(side*.302f,.12f,.18f),new Vector3(.012f,.065f,.035f));
                Spike(head,"Sweeping eyebrow",cone,dark,new Vector3(side*.23f,.22f,.3f),new Vector3(side*.36f,.3f,-.15f),.085f);
                Vector3 horn = new Vector3(side*.19f,.23f,-.13f), elbow = new Vector3(side*.27f,.62f,-.3f);
                Spike(head,"Antler stem",cone,ivory,horn,elbow,.09f);
                Spike(head,"Antler crown",cone,ivory,Vector3.Lerp(horn,elbow,.55f),new Vector3(side*.43f,.83f,-.47f),.065f);
                Spike(head,"Antler tine",cone,ivory,Vector3.Lerp(horn,elbow,.65f),new Vector3(side*.14f,.77f,-.06f),.045f);
                for(int i=0;i<4;i++) Spike(head,"Flame mane",cone,mane,new Vector3(side*.19f,.2f-i*.1f,-.18f),new Vector3(side*(.43f+i*.035f),.31f-i*.12f,-.62f),.115f);
                Vector3[] whisker = { new Vector3(side*.2f,-.06f,.5f),new Vector3(side*.55f,-.02f,.45f),new Vector3(side*.76f,.12f,.14f),new Vector3(side*.77f,.28f,-.12f) };
                Whisker(head,"Swept whisker",whisker,ivory,.035f);
                Spike(head,"Fang",cone,ivory,new Vector3(side*.14f,-.085f,.46f),new Vector3(side*.14f,-.22f,.44f),.04f);
            }
            Whisker(head,"Flowing beard",new[]{new Vector3(0,-.19f,.33f),new Vector3(0,-.4f,.05f),new Vector3(0,-.35f,-.32f)},gold,.065f);
            pose.crests = new Transform[21];
            for(int i=0;i<pose.crests.Length;i++)
            {
                var crest = Node(root,"Dorsal flame crest "+i); pose.crests[i]=crest;
                Spike(crest,"Swept crest",cone,mane,Vector3.zero,new Vector3(0,.31f,-.24f),.1f);
            }
            pose.legs=Array.Empty<Transform>();
            return root;
        }
        private static Transform Node(Transform parent,string name){var g=new GameObject(name);g.transform.SetParent(parent,false);return g.transform;}
        private static Material Mat(string name,Color color)
        {
            string path=Folder+"/M_Oriental"+name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(mat!=null)return mat;
            mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.SetColor("_BaseColor",color);mat.SetFloat("_Smoothness",.05f);AssetDatabase.CreateAsset(mat,path);return mat;
        }
        private static Transform Part(Transform parent,string name,Mesh mesh,Material mat,Vector3 p,Vector3 scale)
        {
            var t=Node(parent,name);t.localPosition=p;t.localScale=scale;t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mat;return t;
        }
        private static void Spike(Transform parent,string name,Mesh mesh,Material mat,Vector3 a,Vector3 b,float radius)
        {var t=Part(parent,name,mesh,mat,a,new Vector3(radius,radius,Vector3.Distance(a,b)));t.localRotation=Quaternion.LookRotation(b-a);}
        private static void Whisker(Transform parent,string name,Vector3[] points,Material mat,float width)
        {
            var line=Node(parent,name).gameObject.AddComponent<LineRenderer>();line.useWorldSpace=false;line.sharedMaterial=mat;
            line.positionCount=points.Length;line.SetPositions(points);line.startWidth=width;line.endWidth=.006f;line.numCornerVertices=1;line.numCapVertices=1;
        }
    }
}
