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
    public static class SkillVFXLabSetup
    {
        private const string Root = "Assets/Experiments/VFXLab";

        [MenuItem("Tools/Mage Playground/VFX Lab/Rebuild Roots Only")]
        public static void RebuildRoots()
        {
            if (EditorApplication.isPlaying || EditorApplication.isCompiling)
                throw new InvalidOperationException("Exit Play Mode and finish compiling first.");
            Build(LabSpell.GraspingRoots);
        }

        [MenuItem("Tools/Mage Playground/VFX Lab/Assemble All Spells")]
        public static void Assemble()
        {
            if (EditorApplication.isPlaying || EditorApplication.isCompiling)
                throw new InvalidOperationException("Exit Play Mode and finish compiling first.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Root + "/VFXLab_Firebolt.unity" ||
                Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
                throw new InvalidOperationException("Open the saved VFX lab scene first; pending edits are never overwritten.");
            var demo = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<FireballVFXDemo>()).Single();
            var prefabs = new List<GameObject>();
            foreach (LabSpell spell in Enum.GetValues(typeof(LabSpell))) prefabs.Add(Build(spell));
            var serialized = new SerializedObject(demo);
            var array = serialized.FindProperty("skillPrefabs");
            array.arraySize = prefabs.Count;
            for (int i = 0; i < prefabs.Count; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[i].GetComponent<SkillVFXEffect>();
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var floor = demo.transform.Find("Floor");
            if (floor != null) floor.localScale = new Vector3(17f, 0.3f, 12f);
            var camera = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>()).Single();
            camera.transform.position = new Vector3(0f, 5.6f, -13.5f);
            camera.transform.LookAt(new Vector3(0f, 1.8f, 0f));
            camera.fieldOfView = 51f;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Failed to save lab scene.");
            Debug.Log("VFX lab: fireball + " + prefabs.Count + " spell prefabs ready. Production assets unchanged.");
        }

        private static GameObject Build(LabSpell spell)
        {
            if ((int)spell >= 10) return NewMagicVFXSetup.Build(spell);
            var node = new GameObject(spell + "VFX");
            try
            {
                var effect = node.AddComponent<SkillVFXEffect>();
                var audioSource = node.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f;
                Color tint = Tint(spell);
                var glow = Glow(spell + "Glow", tint, "Tex_VFX_GlowSoft");
                var dust = Glow(spell + "Particles", tint * new Color(1f, 1f, 1f, 0.6f),
                    spell == LabSpell.RockImpact || spell == LabSpell.StoneWall ? "Tex_VFX_Smoke" : "Tex_VFX_GlowSoft");
                var rim = MaterialAsset(spell + "Rim", "VFXLab/Energy Rim", tint * new Color(1f, 1f, 1f, 0.45f));
                var surface = MaterialAsset(spell + "Surface", "Universal Render Pipeline/Lit", SurfaceTint(spell));
                surface.SetFloat("_Smoothness", spell == LabSpell.IceSpike || spell == LabSpell.FrostStorm ? 0.85f : 0.2f);
                if (spell == LabSpell.IceSpike || spell == LabSpell.FrostStorm)
                {
                    surface.EnableKeyword("_EMISSION");
                    surface.SetColor("_EmissionColor", new Color(0.05f, 0.45f, 0.7f));
                }
                EditorUtility.SetDirty(surface);
                AssetDatabase.SaveAssetIfDirty(surface);
                var bodies = new List<Transform>();
                var lines = new List<LineRenderer>();
                Mesh ice = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Combat/IceSpikeMesh.asset");
                Mesh rock = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Combat/Skills/RockImpactArt/FacetedBoulder.asset");
                switch (spell)
                {
                    case LabSpell.IceSpike:
                    case LabSpell.FrostStorm:
                        for (int i = 0; i < (spell == LabSpell.IceSpike ? 3 : 10); i++)
                        {
                            var body = MeshBody(node, "Ice shard " + i, ice, surface, Vector3.one);
                            AddTrail(body, glow, 0.15f);
                            bodies.Add(body);
                        }
                        break;
                    case LabSpell.ArcaneBolt:
                        for (int i = 0; i < 3; i++)
                        {
                            var body = Primitive(node, "Arcane orb " + i, PrimitiveType.Sphere, rim, Vector3.one * 0.55f);
                            Primitive(body.gameObject, "Bright core", PrimitiveType.Sphere, glow, Vector3.one * 0.45f);
                            AddTrail(body, glow, 0.25f);
                            bodies.Add(body);
                        }
                        break;
                    case LabSpell.MagicShield:
                        bodies.Add(Primitive(node, "Shield membrane", PrimitiveType.Sphere, rim, Vector3.one));
                        break;
                    case LabSpell.RockImpact:
                        bodies.Add(MeshBody(node, "Raised boulder", rock, surface, Vector3.one));
                        for (int i = 0; i < 8; i++) bodies.Add(MeshBody(node, "Stone chip " + i, rock, surface, Vector3.one * 0.18f));
                        break;
                    case LabSpell.StoneWall:
                        bodies.Add(MeshBody(node, "Emerging stone wall", AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Combat/Skills/StoneWallMesh.asset"), surface, Vector3.one));
                        break;
                    case LabSpell.GraspingRoots:
                        var rootBody = Child(node, "Growing and entwining branches");
                        rootBody.AddComponent<RootBranchGrowth>();
                        var bark = MaterialAsset("RootsBark", "Universal Render Pipeline/Lit", new Color(0.85f, 0.72f, 0.5f));
                        bark.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Environments/Trees/PlaygroundPrepared/Textures/Bark_NormalTree.png"));
                        bark.SetFloat("_Smoothness", 0.12f);
                        EditorUtility.SetDirty(bark);
                        AssetDatabase.SaveAssetIfDirty(bark);
                        var tips = MaterialAsset("RootsLivingTips", "Universal Render Pipeline/Lit", new Color(0.22f, 0.44f, 0.09f));
                        tips.EnableKeyword("_EMISSION");
                        tips.SetColor("_EmissionColor", new Color(0.025f, 0.075f, 0.008f));
                        EditorUtility.SetDirty(tips);
                        AssetDatabase.SaveAssetIfDirty(tips);
                        rootBody.GetComponent<MeshRenderer>().sharedMaterials = new[] { bark, tips };
                        bodies.Add(rootBody.transform);
                        bodies.Add(Figure(node, "Practice silhouette", MaterialAsset("PracticeFigure", "Universal Render Pipeline/Lit", new Color(0.25f, 0.3f, 0.38f))));
                        break;
                    case LabSpell.SpectralStep:
                        bodies.Add(Figure(node, "Spectral afterimage", rim));
                        bodies.Add(Figure(node, "Teleporting silhouette", MaterialAsset("SpectralFigure", "Universal Render Pipeline/Lit", new Color(0.4f, 0.5f, 0.65f))));
                        break;
                    case LabSpell.MeteorCataclysm:
                        var flame = Glow("MeteorFlame", new Color(2.5f, 0.5f, 0.04f), "Tex_VFX_FlameParticle");
                        for (int i = 0; i < 5; i++)
                        {
                            var body = MeshBody(node, "Meteor " + i, rock, surface, Vector3.one);
                            var tail = Particles(body.gameObject, "Flaming tail", flame, 0.4f, 0.7f, 2f, 50f);
                            var velocity = tail.velocityOverLifetime;
                            velocity.enabled = true;
                            velocity.space = ParticleSystemSimulationSpace.World;
                            velocity.y = 3f;
                            CartoonFireSetup.ConfigureParticles(tail);
                            bodies.Add(body);
                        }
                        break;
                    case LabSpell.ArcaneRupture:
                        for (int i = 0; i < 2; i++) bodies.Add(Primitive(node, "Converging orb " + i, PrimitiveType.Sphere, rim, Vector3.one));
                        break;
                }
                int strokeCount = spell == LabSpell.ArcaneRupture ? 6 : spell == LabSpell.SpectralStep ? 3 : 2;
                var lineMaterial = MaterialAsset(spell + "Line", "Mage Playground/VFX Soft", tint);
                for (int i = 0; i < strokeCount; i++)
                {
                    var line = Child(node, "Rune or beam " + i).AddComponent<LineRenderer>();
                    line.sharedMaterial = lineMaterial;
                    if (spell == LabSpell.ArcaneRupture && (i == 1 || i == 3))
                        line.sharedMaterial = MaterialAsset("BeamWhiteCore", "Mage Playground/VFX Soft", new Color(2f, 1.7f, 2f));
                    line.positionCount = spell == LabSpell.ArcaneRupture && i < 4 ? 25 : 65;
                    line.useWorldSpace = true;
                    line.widthMultiplier = 0.045f;
                    line.numCornerVertices = 2;
                    line.shadowCastingMode = ShadowCastingMode.Off;
                    line.receiveShadows = false;
                    lines.Add(line);
                }
                var impact = Particles(node, "Impact fragments", dust, 0.85f, 0.16f, 2.8f, 0f);
                var aura = Particles(node, "Casting aura", glow, 0.6f, 0.14f, 0.3f, 18f);
                var auraShape = aura.shape;
                auraShape.radius = spell == LabSpell.MeteorCataclysm ? 1.8f : 0.4f;
                if (spell == LabSpell.MeteorCataclysm)
                {
                    aura.GetComponent<ParticleSystemRenderer>().sharedMaterial = Glow("MeteorBurnField", new Color(1.5f, 0.25f, 0.02f), "Tex_VFX_FlameParticle");
                    var main = aura.main;
                    main.startSize = 0.8f;
                    CartoonFireSetup.ConfigureParticles(aura);
                }
                var serialized = new SerializedObject(effect);
                serialized.FindProperty("spell").enumValueIndex = (int)spell;
                Assign(serialized.FindProperty("bodies"), bodies.Cast<UnityEngine.Object>().ToArray());
                Assign(serialized.FindProperty("strokes"), lines.Cast<UnityEngine.Object>().ToArray());
                serialized.FindProperty("burst").objectReferenceValue = impact;
                serialized.FindProperty("aura").objectReferenceValue = aura;
                string cast = CastSound(spell);
                serialized.FindProperty("castSound").objectReferenceValue = Resources.Load<AudioClip>("MageAudio/" + cast);
                serialized.FindProperty("impactSound").objectReferenceValue = Resources.Load<AudioClip>("MageAudio/" + ImpactSound(spell));
                serialized.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(node, Root + "/Prefabs/" + spell + "VFX.prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(node); }
        }

        private static Color Tint(LabSpell spell)
        {
            switch (spell)
            {
                case LabSpell.IceSpike: case LabSpell.FrostStorm: return new Color(0.2f, 1.2f, 1.8f);
                case LabSpell.ArcaneBolt: case LabSpell.ArcaneRupture: case LabSpell.SpectralStep: return new Color(1.25f, 0.3f, 2f);
                case LabSpell.GraspingRoots: return new Color(0.25f, 1.1f, 0.4f);
                case LabSpell.RockImpact: case LabSpell.StoneWall: return new Color(0.8f, 0.5f, 0.22f);
                case LabSpell.MeteorCataclysm: return new Color(2.5f, 0.5f, 0.04f);
                default: return new Color(0.25f, 0.8f, 1.8f);
            }
        }

        private static Color SurfaceTint(LabSpell spell) => spell == LabSpell.IceSpike || spell == LabSpell.FrostStorm ? new Color(0.25f, 0.7f, 0.9f) :
            spell == LabSpell.GraspingRoots ? new Color(0.15f, 0.3f, 0.08f) : new Color(0.28f, 0.22f, 0.16f);

        private static string CastSound(LabSpell spell)
        {
            switch (spell)
            {
                case LabSpell.IceSpike: return "IceCast";
                case LabSpell.ArcaneBolt: return "ArcaneCast";
                case LabSpell.MagicShield: return "ShieldCast";
                case LabSpell.RockImpact: case LabSpell.StoneWall: return "StoneCast";
                case LabSpell.GraspingRoots: return "RootsCast";
                case LabSpell.SpectralStep: return "Blink";
                case LabSpell.MeteorCataclysm: return "UltimateFire";
                case LabSpell.FrostStorm: return "UltimateFrost";
                default: return "UltimateArcane";
            }
        }

        private static string ImpactSound(LabSpell spell) => spell == LabSpell.IceSpike || spell == LabSpell.FrostStorm ? "IceImpact" :
            spell == LabSpell.RockImpact || spell == LabSpell.StoneWall ? "StoneImpact" : spell == LabSpell.MagicShield ? "ShieldBlock" :
            spell == LabSpell.MeteorCataclysm ? "FireImpact" : "ArcaneImpact";

        private static Material MaterialAsset(string name, string shaderName, Color color)
        {
            string path = Root + "/Materials/M_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find(shaderName);
                if (shader == null) throw new Exception("Missing shader: " + shaderName);
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        private static Material Glow(string name, Color color, string texture)
        {
            string path = Root + "/Materials/M_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Fireball_Core.mat"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + texture + ".png"));
            if (name == "MeteorFlame" || name == "MeteorBurnField") CartoonFireSetup.Style(material);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        private static Transform MeshBody(GameObject parent, string name, Mesh mesh, Material material, Vector3 scale)
        {
            if (mesh == null) throw new Exception("Missing mesh: " + name);
            var node = Child(parent, name);
            node.transform.localScale = scale;
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = Enumerable.Repeat(material, mesh.subMeshCount).ToArray();
            return node.transform;
        }

        private static Transform Primitive(GameObject parent, string name, PrimitiveType type, Material material, Vector3 scale)
        {
            var node = GameObject.CreatePrimitive(type);
            node.name = name;
            node.transform.SetParent(parent.transform, false);
            node.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(node.GetComponent<Collider>());
            node.GetComponent<Renderer>().sharedMaterial = material;
            return node.transform;
        }

        private static Transform Figure(GameObject parent, string name, Material material)
        {
            var node = Child(parent, name);
            Primitive(node, "Torso", PrimitiveType.Capsule, material, new Vector3(0.45f, 0.55f, 0.3f));
            var head = Primitive(node, "Head", PrimitiveType.Sphere, material, Vector3.one * 0.32f);
            head.localPosition = Vector3.up * 0.75f;
            for (int i = 0; i < 2; i++)
            {
                var leg = Primitive(node, "Leg " + i, PrimitiveType.Capsule, material, new Vector3(0.14f, 0.32f, 0.14f));
                leg.localPosition = new Vector3(i == 0 ? -0.14f : 0.14f, -0.62f, 0f);
                var arm = Primitive(node, "Arm " + i, PrimitiveType.Capsule, material, new Vector3(0.12f, 0.35f, 0.12f));
                arm.localPosition = new Vector3(i == 0 ? -0.34f : 0.34f, 0.05f, 0f);
            }
            return node.transform;
        }

        private static void AddTrail(Transform parent, Material material, float width)
        {
            var trail = parent.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = material;
            trail.time = 0.25f;
            trail.minVertexDistance = 0.03f;
            trail.widthMultiplier = width;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static ParticleSystem Particles(GameObject parent, string name, Material material, float lifetime, float size, float speed, float rate)
        {
            var particles = Child(parent, name).AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.startLifetime = lifetime;
            main.startSize = size;
            main.startSpeed = speed;
            main.maxParticles = 180;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = particles.emission;
            emission.rateOverTime = rate;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.15f;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
            var color = particles.colorOverLifetime;
            color.enabled = true;
            color.color = gradient;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return particles;
        }

        private static GameObject Child(GameObject parent, string name)
        {
            var node = new GameObject(name);
            node.transform.SetParent(parent.transform, false);
            return node;
        }

        private static void Assign(SerializedProperty array, UnityEngine.Object[] objects)
        {
            array.arraySize = objects.Length;
            for (int i = 0; i < objects.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = objects[i];
        }
    }
}
