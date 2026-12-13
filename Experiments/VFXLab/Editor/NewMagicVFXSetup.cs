using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace VFXLab.Editor
{
    public static class NewMagicVFXSetup
    {
        private const string Root = "Assets/Experiments/VFXLab";

        [MenuItem("Tools/Mage Playground/VFX Lab/Assemble New Magic Concepts")]
        public static void Assemble()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || EditorApplication.isCompiling || scene.path != Root + "/VFXLab_Firebolt.unity" ||
                Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
                throw new InvalidOperationException("Open the saved laboratory in Edit Mode first.");
            var demo = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<FireballVFXDemo>()).Single();
            var prefabs = new List<SkillVFXEffect>();
            foreach (LabSpell spell in Enum.GetValues(typeof(LabSpell)))
            {
                var prefab = (int)spell >= 10 ? Build(spell) : AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/" + spell + "VFX.prefab");
                if (prefab == null) throw new Exception("Missing existing spell prefab: " + spell);
                prefabs.Add(prefab.GetComponent<SkillVFXEffect>());
            }
            var serialized = new SerializedObject(demo);
            var array = serialized.FindProperty("skillPrefabs");
            array.arraySize = prefabs.Count;
            for (int i = 0; i < prefabs.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Failed to save laboratory selector.");
            Debug.Log("Six new magic concepts added; seventeen spells available. Existing prefabs preserved.");
        }

        public static GameObject Build(LabSpell spell)
        {
            if ((int)spell < 10 || (int)spell > 15) throw new ArgumentOutOfRangeException(nameof(spell));
            var node = new GameObject(spell + "VFX");
            try
            {
                var lifecycle = node.AddComponent<SkillVFXEffect>();
                var effect = node.AddComponent<ExperimentalSpellVFX>();
                var source = node.AddComponent<AudioSource>(); source.playOnAwake = false;
                Color tint = Tint(spell);
                var glow = Glow(spell + "Glow", tint);
                var lineMaterial = Mat(spell + "Line", "Mage Playground/VFX Soft", tint);
                lineMaterial.SetFloat("_Shape", 2f);
                Save(lineMaterial);
                var rim = Mat(spell + "Energy", "VFXLab/Energy Rim", tint * new Color(1f, 1f, 1f, 0.55f));
                var bodies = new List<Transform>();
                Mesh ice = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Combat/IceSpikeMesh.asset");
                Mesh rock = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Combat/Skills/RockImpactArt/FacetedBoulder.asset");
                int lineCount = 2;
                switch (spell)
                {
                    case LabSpell.ArcaneVortex:
                        bodies.Add(Primitive(node, "Converging core", PrimitiveType.Sphere, rim, Vector3.one));
                        var motes = Mat("VortexMotes", "Universal Render Pipeline/Unlit", new Color(1.4f, 0.35f, 2.5f));
                        for (int i = 0; i < 18; i++) bodies.Add(Primitive(node, "Orbiting mote " + i, PrimitiveType.Sphere, motes, Vector3.one * (0.08f + i % 3 * 0.025f)));
                        lineCount = 7;
                        break;
                    case LabSpell.ThornSpear:
                        var branches = Child(node, "Intertwined thorn spear");
                        branches.transform.localScale = new Vector3(0.14f, 0.85f, 0.14f);
                        var growth = branches.AddComponent<RootBranchGrowth>();
                        var serializedGrowth = new SerializedObject(growth);
                        serializedGrowth.FindProperty("mainBranches").intValue = 8;
                        serializedGrowth.ApplyModifiedPropertiesWithoutUndo();
                        branches.GetComponent<MeshRenderer>().sharedMaterials = new[]
                        {
                            CopyMaterial("SpearBark", "M_RootsBark.mat"),
                            CopyMaterial("SpearLivingTips", "M_RootsLivingTips.mat")
                        };
                        bodies.Add(branches.transform);
                        var thornMaterial = Mat("SpearThorns", "Universal Render Pipeline/Lit", new Color(0.3f, 0.42f, 0.08f));
                        for (int i = 0; i < 9; i++) bodies.Add(MeshBody(node, "Growing thorn " + i, ice, thornMaterial, new Vector3(0.3f, 0.3f, i == 8 ? 0.55f : 0.28f)));
                        break;
                    case LabSpell.IcePrison:
                        bodies.Add(Figure(node, "Prison practice target"));
                        var crystal = Mat("PrisonCrystal", "Universal Render Pipeline/Lit", new Color(0.3f, 0.75f, 0.95f));
                        crystal.EnableKeyword("_EMISSION"); crystal.SetColor("_EmissionColor", new Color(0.06f, 0.35f, 0.55f));
                        crystal.SetFloat("_Smoothness", 0.9f); Save(crystal);
                        for (int i = 0; i < 12; i++)
                        {
                            var crystalRoot = Child(node, "Rising crystal " + i);
                            var crystalMesh = MeshBody(crystalRoot, "Crystal surface", ice, crystal, new Vector3(0.55f, 0.55f, 1.5f));
                            crystalMesh.localPosition = Vector3.forward * (-ice.bounds.min.z * 1.5f);
                            bodies.Add(crystalRoot.transform);
                        }
                        break;
                    case LabSpell.FireSerpent:
                        bodies.Add(OrientalDragonSetup.Create(node));
                        var fireMaterial = Glow("SerpentFlames", new Color(2f, 0.5f, 0.035f), "Tex_VFX_FlameParticle");
                        for (int i = 0; i < 4; i++)
                        {
                            var plume = Child(node, "Moving flame " + i);
                            CartoonFireSetup.ConfigureParticles(Particles(plume, fireMaterial, 0.25f, 0.42f, 0.4f, 22f));
                            bodies.Add(plume.transform);
                        }
                        break;
                    case LabSpell.ChainLightning:
                        for (int i = 0; i < 3; i++) bodies.Add(Figure(node, "Chain target " + i));
                        lineCount = 6;
                        break;
                    case LabSpell.GravityWell:
                        bodies.Add(Primitive(node, "Dark gravitational core", PrimitiveType.Sphere,
                            Mat("GravityCore", "Universal Render Pipeline/Unlit", new Color(0.001f, 0.001f, 0.003f)), Vector3.one * 1.1f));
                        var debris = Mat("GravityDebris", "Universal Render Pipeline/Lit", new Color(0.48f, 0.38f, 0.28f));
                        for (int i = 0; i < 24; i++) bodies.Add(MeshBody(node, "Captured fragment " + i, rock, debris, Vector3.one * (0.1f + i % 4 * 0.035f)));
                        lineCount = 5;
                        break;
                }
                var lines = new List<LineRenderer>();
                for (int i = 0; i < lineCount; i++)
                {
                    var line = Child(node, "Energy path " + i).AddComponent<LineRenderer>();
                    line.sharedMaterial = lineMaterial;
                    if (spell == LabSpell.ChainLightning && i % 2 == 1)
                        line.sharedMaterial = Mat("LightningWhiteCore", "Mage Playground/VFX Soft", new Color(2f, 2.5f, 3f));
                    if (spell == LabSpell.GravityWell && i % 2 == 1)
                        line.sharedMaterial = Mat("GravityAccretionGold", "Mage Playground/VFX Soft", new Color(2f, 0.85f, 0.12f));
                    line.useWorldSpace = true;
                    line.positionCount = spell == LabSpell.ChainLightning ? 25 : 65;
                    line.widthMultiplier = spell == LabSpell.GravityWell ? 0.08f : 0.05f;
                    line.shadowCastingMode = ShadowCastingMode.Off; line.receiveShadows = false;
                    lines.Add(line);
                }
                var burst = Particles(Child(node, "Release burst"), glow, 0.8f, 0.14f, 2.5f, 0f);
                var aura = Particles(Child(node, "Casting aura"), glow, 0.7f, 0.1f, 0.25f, 25f);
                var serialized = new SerializedObject(effect);
                serialized.FindProperty("spell").enumValueIndex = (int)spell;
                Assign(serialized.FindProperty("bodies"), bodies.Cast<UnityEngine.Object>().ToArray());
                Assign(serialized.FindProperty("lines"), lines.Cast<UnityEngine.Object>().ToArray());
                serialized.FindProperty("burst").objectReferenceValue = burst;
                serialized.FindProperty("aura").objectReferenceValue = aura;
                string cast = spell == LabSpell.IcePrison ? "IceCast" : spell == LabSpell.FireSerpent ? "FireCast" : spell == LabSpell.ThornSpear ? "RootsCast" : "ArcaneCast";
                string hit = spell == LabSpell.IcePrison ? "IceImpact" : spell == LabSpell.FireSerpent ? "FireImpact" : spell == LabSpell.ThornSpear ? "StoneImpact" : "ArcaneImpact";
                serialized.FindProperty("castSound").objectReferenceValue = Resources.Load<AudioClip>("MageAudio/" + cast);
                serialized.FindProperty("impactSound").objectReferenceValue = Resources.Load<AudioClip>("MageAudio/" + hit);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var lifetime = new SerializedObject(lifecycle);
                lifetime.FindProperty("spell").enumValueIndex = (int)spell;
                lifetime.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(node, Root + "/Prefabs/" + spell + "VFX.prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(node); }
        }

        private static Color Tint(LabSpell spell) => spell == LabSpell.IcePrison ? new Color(0.25f, 1.1f, 1.8f) :
            spell == LabSpell.FireSerpent ? new Color(2.2f, 0.45f, 0.025f) : spell == LabSpell.ThornSpear ? new Color(0.3f, 1.2f, 0.15f) :
            spell == LabSpell.ChainLightning ? new Color(0.25f, 0.85f, 2f) : new Color(1.35f, 0.3f, 2f);

        private static Material Mat(string name, string shaderName, Color color)
        {
            string path = Root + "/Materials/M_New" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find(shaderName);
                if (shader == null) throw new Exception("Missing shader: " + shaderName);
                material = new Material(shader); AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color); Save(material); return material;
        }
        private static Material CopyMaterial(string name, string sourceName)
        {
            string path = Root + "/Materials/M_New" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + sourceName));
                material.name = "M_New" + name;
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }
        private static Material Glow(string name, Color color, string texture = "Tex_VFX_GlowSoft")
        {
            string path = Root + "/Materials/M_New" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Fireball_Core.mat"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + texture + ".png"));
            if (name == "SerpentFlames") CartoonFireSetup.Style(material);
            Save(material); return material;
        }
        private static void Save(Material material) { EditorUtility.SetDirty(material); AssetDatabase.SaveAssetIfDirty(material); }
        private static GameObject Child(GameObject parent, string name)
        {
            var node = new GameObject(name); node.transform.SetParent(parent.transform, false); return node;
        }
        private static Transform Primitive(GameObject parent, string name, PrimitiveType type, Material material, Vector3 scale)
        {
            var node = GameObject.CreatePrimitive(type); node.name = name;
            node.transform.SetParent(parent.transform, false); node.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(node.GetComponent<Collider>());
            node.GetComponent<Renderer>().sharedMaterial = material; return node.transform;
        }
        private static Transform MeshBody(GameObject parent, string name, Mesh mesh, Material material, Vector3 scale)
        {
            if (mesh == null) throw new Exception("Missing mesh: " + name);
            var node = Child(parent, name); node.transform.localScale = scale;
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            node.AddComponent<MeshRenderer>().sharedMaterials = Enumerable.Repeat(material, mesh.subMeshCount).ToArray();
            return node.transform;
        }
        private static Transform Figure(GameObject parent, string name)
        {
            var figure = Child(parent, name);
            var material = Mat("PracticeTarget", "Universal Render Pipeline/Lit", new Color(0.28f, 0.35f, 0.46f));
            Primitive(figure, "Torso", PrimitiveType.Capsule, material, new Vector3(0.45f, 0.55f, 0.3f));
            var head = Primitive(figure, "Head", PrimitiveType.Sphere, material, Vector3.one * 0.32f); head.localPosition = Vector3.up * 0.75f;
            for (int i = 0; i < 2; i++)
            {
                var leg = Primitive(figure, "Leg " + i, PrimitiveType.Capsule, material, new Vector3(0.14f, 0.32f, 0.14f));
                leg.localPosition = new Vector3(i == 0 ? -0.14f : 0.14f, -0.62f, 0f);
            }
            return figure.transform;
        }
        private static ParticleSystem Particles(GameObject node, Material material, float lifetime, float size, float speed, float rate)
        {
            var particles = node.AddComponent<ParticleSystem>(); particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main; main.playOnAwake = false; main.startLifetime = lifetime; main.startSize = size;
            main.startSpeed = speed; main.maxParticles = 200; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = particles.emission; emission.rateOverTime = rate;
            var shape = particles.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.2f;
            var gradient = new Gradient(); gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0.8f, 0), new GradientAlphaKey(0f, 1) });
            var color = particles.colorOverLifetime; color.enabled = true; color.color = gradient;
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            return particles;
        }
        private static void Assign(SerializedProperty array, UnityEngine.Object[] values)
        {
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
