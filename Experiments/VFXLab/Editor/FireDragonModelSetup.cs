using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace VFXLab.Editor
{
    public static class FireDragonModelSetup
    {
        private const string Root = "Assets/Experiments/VFXLab";
        private const string Folder = Root + "/Models/FireDragon";

        [MenuItem("Tools/Mage Playground/VFX Lab/Replace Serpent With Fire Dragon")]
        public static void ReplaceSerpent()
        {
            if (EditorApplication.isPlaying || EditorApplication.isCompiling)
                throw new InvalidOperationException("Finish compiling and exit Play Mode first.");
            // Keep the existing prefab GUID, selector reference, fire materials and audio.
            string path = Root + "/Prefabs/FireSerpentVFX.prefab";
            var prefab = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var effect = new SerializedObject(prefab.GetComponent<ExperimentalSpellVFX>());
                var array = effect.FindProperty("bodies");
                var old = Enumerable.Range(0, array.arraySize).Select(i => (Transform)array.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                var plumes = old.Where(t => t != null && t.GetComponent<ParticleSystem>() != null).ToArray();
                if (plumes.Length != 4) throw new Exception("Expected four existing flame emitters; prefab left unchanged.");
                foreach (var body in old.Except(plumes)) if (body != null) UnityEngine.Object.DestroyImmediate(body.gameObject);
                Transform dragon = Create(prefab);
                array.arraySize = 5; array.GetArrayElementAtIndex(0).objectReferenceValue = dragon;
                for (int i = 0; i < 4; i++) array.GetArrayElementAtIndex(i + 1).objectReferenceValue = plumes[i];
                effect.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(prefab, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }

        public static Transform Create(GameObject parent)
        {
            if (!AssetDatabase.IsValidFolder(Root + "/Models")) AssetDatabase.CreateFolder(Root, "Models");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(Root + "/Models", "FireDragon");
            var skin = Material("DragonScale", new Color(0.58f, 0.12f, 0.045f));
            var dark = Material("DragonRidge", new Color(0.23f, 0.055f, 0.035f));
            var belly = Material("DragonGold", new Color(0.92f, 0.56f, 0.17f));
            var membrane = Material("DragonWing", new Color(0.85f, 0.29f, 0.07f));
            var ivory = Material("DragonHorn", new Color(0.94f, 0.83f, 0.57f));
            var black = Material("DragonPupil", new Color(0.025f, 0.018f, 0.012f));
            var eye = Material("DragonEye", new Color(1f, 0.7f, 0.07f));
            var root = Node(parent.transform, "Low poly fire dragon");
            var pose = root.gameObject.AddComponent<FireDragonPose>();
            Mesh rounded = Faceted();
            Part(root, "Barrel chest", rounded, skin, new Vector3(0, 0, 0), new Vector3(.52f, .56f, .88f));
            Part(root, "Golden breast", rounded, belly, new Vector3(0, -.26f, .28f), new Vector3(.37f, .34f, .65f));
            Part(root, "Rising neck", rounded, skin, new Vector3(0, .33f, .7f), new Vector3(.31f, .47f, .42f));
            Part(root, "Angular skull", rounded, skin, new Vector3(0, .65f, 1.04f), new Vector3(.4f, .31f, .43f));
            Part(root, "Broad muzzle", rounded, skin, new Vector3(0, .52f, 1.45f), new Vector3(.32f, .18f, .34f));
            pose.jaw = Node(root, "Jaw hinge"); pose.jaw.localPosition = new Vector3(0, .34f, 1.12f);
            Part(pose.jaw, "Lower jaw", rounded, belly, new Vector3(0, 0, .25f), new Vector3(.28f, .085f, .38f));
            for (int side = -1; side <= 1; side += 2)
            {
                Part(root, "Amber eye " + side, rounded, eye, new Vector3(side * .345f, .7f, 1.19f), new Vector3(.055f, .09f, .11f));
                Part(root, "Slit pupil " + side, rounded, black, new Vector3(side * .391f, .7f, 1.21f), new Vector3(.014f, .07f, .035f));
                Segment(root, "Heavy brow " + side, new Vector3(side * .32f, .8f, 1.02f), new Vector3(side * .36f, .8f, 1.34f), .075f, .05f, dark);
                Segment(root, "Swept horn " + side, new Vector3(side * .27f, .85f, .85f), new Vector3(side * .42f, 1.32f, .57f), .12f, 0, ivory);
                Segment(root, "Cheek fin " + side, new Vector3(side * .3f, .53f, .86f), new Vector3(side * .66f, .62f, .49f), .15f, 0, skin);
                Part(root, "Nostril " + side, rounded, black, new Vector3(side * .18f, .63f, 1.66f), new Vector3(.045f, .025f, .055f));
                for (int leg = 0; leg < 2; leg++)
                {
                    float z = leg == 0 ? .48f : -.56f;
                    Vector3 hip = new Vector3(side * .38f, -.22f, z);
                    Vector3 knee = new Vector3(side * .63f, -.55f, z - .22f);
                    Vector3 foot = new Vector3(side * .57f, -.74f, z + .08f);
                    Segment(root, "Upper leg " + side + leg, hip, knee, .18f, .12f, skin);
                    Segment(root, "Shin " + side + leg, knee, foot, .12f, .09f, skin);
                    Part(root, "Paw " + side + leg, rounded, skin, foot, new Vector3(.16f, .11f, .24f));
                    for (int claw = -1; claw <= 1; claw++) Segment(root, "Claw", foot + new Vector3(claw * .095f, -.02f, .13f), foot + new Vector3(claw * .095f, -.055f, .36f), .045f, 0, ivory);
                }
                var wing = Node(root, side == -1 ? "Left wing hinge" : "Right wing hinge");
                wing.localPosition = new Vector3(side * .38f, .3f, .1f);
                if (side == -1) pose.leftWing = wing; else pose.rightWing = wing;
                Vector3[] tips = { new Vector3(side * .7f, .36f, .27f), new Vector3(side * 1.95f, .28f, .5f),
                    new Vector3(side * 1.62f, .1f, -.33f), new Vector3(side * 1.25f, -.02f, -.95f), new Vector3(side * .56f, -.12f, -.78f) };
                Wing(wing, side, tips, membrane);
                Segment(wing, "Wing arm", Vector3.zero, tips[0], .13f, .09f, skin);
                for (int i = 1; i < tips.Length; i++) Segment(wing, "Wing finger " + i, tips[0], tips[i], .065f, .018f, dark);
                Segment(wing, "Wing thumb", tips[0], tips[0] + new Vector3(0, .23f, .17f), .065f, 0, ivory);
            }
            pose.tail = Node(root, "Tail hinge"); pose.tail.localPosition = new Vector3(0, -.03f, -.7f);
            Vector3[] tail = { Vector3.zero, new Vector3(0, -.1f, -.55f), new Vector3(.14f, -.02f, -1.12f), new Vector3(.34f, .2f, -1.65f) };
            for (int i = 0; i < 3; i++) Segment(pose.tail, "Tapered tail " + i, tail[i], tail[i + 1], .23f - i * .065f, i == 2 ? .015f : .165f - i * .065f, skin);
            Segment(pose.tail, "Tail spear", tail[3], tail[3] + new Vector3(.1f, .15f, -.3f), .16f, 0, belly);
            for (int i = 0; i < 6; i++)
            {
                float z = .6f - i * .24f;
                Segment(root, "Dorsal crest " + i, new Vector3(0, .52f, z), new Vector3(0, .87f - i * .035f, z - .17f), .13f, 0, belly);
            }
            pose.flameAnchors = new Transform[4];
            Vector3[] anchors = { new Vector3(0, .9f, .45f), new Vector3(0, .7f, -.35f), new Vector3(-.65f, .5f, -.2f), new Vector3(.65f, .5f, -.2f) };
            for (int i = 0; i < 4; i++) { pose.flameAnchors[i] = Node(root, "Flame anchor " + i); pose.flameAnchors[i].localPosition = anchors[i]; }
            return root;
        }

        private static Transform Node(Transform parent, string name) { var g = new GameObject(name); g.transform.SetParent(parent, false); return g.transform; }
        private static Material Material(string name, Color color)
        {
            string path = Folder + "/M_" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); mat.name = name;
            mat.SetColor("_BaseColor", color); mat.SetFloat("_Smoothness", .05f);
            AssetDatabase.CreateAsset(mat, path); return mat;
        }
        private static Transform Part(Transform parent, string name, Mesh mesh, Material material, Vector3 position, Vector3 scale)
        {
            var t = Node(parent, name); t.localPosition = position; t.localScale = scale;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material; return t;
        }
        private static Mesh SaveMesh(string name, List<Vector3> vertices)
        {
            string path = Folder + "/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            mesh = new Mesh { name = name }; mesh.SetVertices(vertices); mesh.SetTriangles(Enumerable.Range(0, vertices.Count).ToArray(), 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); AssetDatabase.CreateAsset(mesh, path); return mesh;
        }
        private static Mesh Faceted()
        {
            var v = new List<Vector3>();
            for (int r = 0; r < 4; r++) for (int s = 0; s < 8; s++)
            {
                Vector3 a = Sphere(r, s), b = Sphere(r + 1, s), c = Sphere(r + 1, s + 1), d = Sphere(r, s + 1);
                if (r != 3) v.AddRange(new[] { a, c, b });
                if (r != 0) v.AddRange(new[] { a, d, c });
            }
            return SaveMesh("FacetedVolume", v);
        }
        private static Vector3 Sphere(int r, int s) { float a = r * Mathf.PI / 4f, b = s * Mathf.PI / 4f; return new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b)); }
        private static void Segment(Transform parent, string name, Vector3 start, Vector3 end, float radius, float tip, Material mat)
        {
            // Unit six-sided cone; scale the end radius through a small set of reusable meshes.
            float ratio = tip / radius;
            var v = new List<Vector3>();
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f, b = (i + 1) * Mathf.PI / 3f;
                var p = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); var q = new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0);
                var u = new Vector3(p.x * ratio, p.y * ratio, 1); var w = new Vector3(q.x * ratio, q.y * ratio, 1);
                v.AddRange(new[] { p, q, u, q, w, u, Vector3.zero, q, p });
                if (tip > 0) v.AddRange(new[] { Vector3.forward, u, w });
            }
            var mesh = SaveMesh("Taper_" + Mathf.RoundToInt(ratio * 1000), v);
            var part = Part(parent, name, mesh, mat, start, new Vector3(radius, radius, Vector3.Distance(start, end)));
            part.localRotation = Quaternion.LookRotation(end - start);
        }
        private static void Wing(Transform parent, int side, Vector3[] p, Material mat)
        {
            var v = new List<Vector3>();
            for (int i = 1; i < p.Length - 1; i++)
            {
                Vector3 notch = Vector3.Lerp(p[i], p[i + 1], .5f) * .78f;
                v.AddRange(new[] { p[0], p[i], notch, p[0], notch, p[i + 1] });
            }
            v.AddRange(new[] { Vector3.zero, p[0], p[p.Length - 1] });
            int count = v.Count; for (int i = 0; i < count; i += 3) v.AddRange(new[] { v[i + 2], v[i + 1], v[i] });
            Part(parent, "Scalloped wing membrane", SaveMesh("Wing_" + side, v), mat, Vector3.zero, Vector3.one);
        }
    }
}
