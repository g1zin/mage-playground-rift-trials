using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace VFXLab.Editor
{
    public static class FireballLabSetup
    {
        private const string Root = "Assets/Experiments/VFXLab";
        private const string ScenePath = Root + "/VFXLab_Firebolt.unity";

        [MenuItem("Tools/Mage Playground/VFX Lab/Assemble Fireball Lab")]
        public static void Assemble()
        {
            if (EditorApplication.isPlaying || EditorApplication.isCompiling)
                throw new InvalidOperationException("Leave Play Mode and finish compiling first.");
            if (Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
                throw new InvalidOperationException("Save or discard pending scene edits before assembling the lab.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                throw new InvalidOperationException("Open VFXLab_Firebolt.unity first.");

            var core = ConfigureMaterial("Core", new Color(3f, 1.8f, 0.5f), true);
            var flame = ConfigureMaterial("Flame", new Color(1.7f, 0.48f, 0.06f), true);
            CartoonFireSetup.Style(flame);
            var spark = ConfigureMaterial("Spark", new Color(2.5f, 1.15f, 0.15f), true);
            var smoke = ConfigureMaterial("Smoke", new Color(0.18f, 0.14f, 0.11f, 0.35f), false);
            var ring = ConfigureMaterial("Ring", new Color(2f, 0.55f, 0.08f), true);
            var trailMaterial = ConfigureMaterial("Trail", new Color(1.7f, 0.38f, 0.03f), true);

            var impactObject = new GameObject("FireballImpactVFX");
            var impactScript = impactObject.AddComponent<FireballImpactVFX>();
            var flash = AddLight(impactObject, "Impact flash", 8f, 6f);
            var serializedImpact = new SerializedObject(impactScript);
            serializedImpact.FindProperty("flashLight").objectReferenceValue = flash;
            serializedImpact.ApplyModifiedPropertiesWithoutUndo();
            var flashParticles = Particles(impactObject, "Flash", core, 0.22f, 1f, 0f, 0f, false, 2);
            Burst(flashParticles, 2);
            var ringParticles = Particles(impactObject, "Expanding ring", ring, 0.48f, 1.6f, 0f, 0f, false, 1);
            Burst(ringParticles, 1);
            Grow(ringParticles, 0.2f, 2f);
            var impactSparks = Particles(impactObject, "Impact sparks", spark, 0.65f, 0.12f, 4f, 0f, false, 60);
            Burst(impactSparks, 35);
            var sparksMain = impactSparks.main;
            sparksMain.gravityModifier = 0.35f;
            var impactSmoke = Particles(impactObject, "Impact smoke", smoke, 1.2f, 0.7f, 0.65f, 0f, false, 20);
            Burst(impactSmoke, 12);
            Grow(impactSmoke, 0.4f, 2f);
            var impactPrefab = PrefabUtility.SaveAsPrefabAsset(impactObject, Root + "/Prefabs/FireballImpactVFX.prefab");
            UnityEngine.Object.DestroyImmediate(impactObject);

            var projectileObject = new GameObject("FireballVFX");
            var controller = projectileObject.AddComponent<FireballVFXController>();
            Particles(projectileObject, "Hot core", core, 0.14f, 0.42f, 0.05f, 75f, true, 30, false);
            var flames = Particles(projectileObject, "Flames", flame, 0.32f, 0.5f, 1.5f, 60f, true, 60);
            Cone(flames, 18f);
            CartoonFireSetup.ConfigureParticles(flames);
            var embers = Particles(projectileObject, "Flying sparks", spark, 0.4f, 0.09f, 2.5f, 32f, true, 50);
            Cone(embers, 28f);
            var flyingSmoke = Particles(projectileObject, "Smoke wake", smoke, 0.85f, 0.35f, 0.4f, 18f, true, 40);
            Cone(flyingSmoke, 12f);
            Grow(flyingSmoke, 0.2f, 1.8f);
            var projectileLight = AddLight(projectileObject, "Firelight", 3f, 7f);
            projectileLight.gameObject.AddComponent<FireballLightFlicker>();
            var trail = projectileObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = trailMaterial;
            trail.time = 0.22f;
            trail.minVertexDistance = 0.03f;
            trail.widthMultiplier = 0.38f;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.colorGradient = FadeGradient();
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            var serializedController = new SerializedObject(controller);
            serializedController.FindProperty("impactPrefab").objectReferenceValue = impactPrefab;
            serializedController.FindProperty("trail").objectReferenceValue = trail;
            serializedController.ApplyModifiedPropertiesWithoutUndo();
            var projectilePrefab = PrefabUtility.SaveAsPrefabAsset(projectileObject, Root + "/Prefabs/FireballVFX.prefab");
            UnityEngine.Object.DestroyImmediate(projectileObject);

            var previous = scene.GetRootGameObjects().SingleOrDefault(g => g.name == "Fireball Lab Demo");
            if (previous != null) UnityEngine.Object.DestroyImmediate(previous);
            var lab = new GameObject("Fireball Lab Demo");
            var demo = lab.AddComponent<FireballVFXDemo>();
            var launch = Child(lab, "Launch point", new Vector3(-4f, 1.4f, 0f));
            var target = Child(lab, "Target point", new Vector3(4f, 1.4f, 0f));
            Stage(lab, "Floor", PrimitiveType.Cube, new Vector3(0f, -0.15f, 0f), new Vector3(13f, 0.3f, 7f), StageMaterial("Floor", new Color(0.045f, 0.055f, 0.075f)));
            Stage(lab, "Impact target", PrimitiveType.Cube, new Vector3(4f, 1.5f, 0f), new Vector3(0.3f, 3f, 2f), StageMaterial("Target", new Color(0.15f, 0.19f, 0.25f)));
            var preview = (GameObject)PrefabUtility.InstantiatePrefab(projectilePrefab, scene);
            preview.name = "Fireball edit-mode preview";
            preview.transform.SetParent(lab.transform);
            preview.transform.position = new Vector3(-0.5f, 1.4f, 0f);
            preview.transform.rotation = Quaternion.LookRotation(Vector3.right);
            preview.GetComponent<FireballVFXController>().enabled = false;
            var serializedDemo = new SerializedObject(demo);
            serializedDemo.FindProperty("projectilePrefab").objectReferenceValue = projectilePrefab.GetComponent<FireballVFXController>();
            serializedDemo.FindProperty("launchPoint").objectReferenceValue = launch.transform;
            serializedDemo.FindProperty("targetPoint").objectReferenceValue = target.transform;
            serializedDemo.FindProperty("editModePreview").objectReferenceValue = preview;
            serializedDemo.ApplyModifiedPropertiesWithoutUndo();

            var original = scene.GetRootGameObjects().SingleOrDefault(g => g.name == "VFX_Firebolt_Core");
            if (original != null) original.SetActive(false);
            var camera = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>()).First();
            camera.transform.position = new Vector3(0f, 3.8f, -11f);
            camera.transform.LookAt(new Vector3(0f, 1.3f, 0f));
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.012f, 0.018f, 0.032f);
            camera.fieldOfView = 48f;
            camera.allowHDR = true;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Root + "/FireballLabVolume.asset");
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, Root + "/FireballLabVolume.asset");
            }
            if (!profile.TryGet<Bloom>(out var bloom))
            {
                bloom = profile.Add<Bloom>(true);
                AssetDatabase.AddObjectToAsset(bloom, profile);
            }
            bloom.intensity.Override(0.65f);
            bloom.threshold.Override(1f);
            var volume = lab.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            EditorUtility.SetDirty(profile);
            EditorUtility.SetDirty(bloom);
            foreach (var material in new[] { core, flame, spark, smoke, ring, trailMaterial })
                AssetDatabase.SaveAssetIfDirty(material);
            AssetDatabase.SaveAssetIfDirty(profile);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = lab;
            Debug.Log("Fireball lab assembled: 2 prefabs, 6 reused materials, automatic/manual demo. Production unchanged.");
        }

        private static Material ConfigureMaterial(string name, Color color, bool additive)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Fireball_" + name + ".mat");
            if (material == null) throw new InvalidOperationException("Missing assistant material: " + name);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_ZWrite", 0f);
            material.SetVector("_CameraFadeParams", Vector4.zero);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.renderQueue = 3000;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static ParticleSystem Particles(GameObject parent, string name, Material material,
            float lifetime, float size, float speed, float rate, bool loop, int capacity, bool world = true)
        {
            var node = Child(parent, name, Vector3.zero);
            var particles = node.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.duration = 1.5f;
            main.loop = loop;
            main.startLifetime = lifetime;
            main.startSize = size;
            main.startSpeed = speed;
            main.maxParticles = capacity;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = particles.emission;
            emission.rateOverTime = rate;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.1f;
            var color = particles.colorOverLifetime;
            color.enabled = true;
            color.color = FadeGradient();
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            particles.useAutoRandomSeed = false;
            particles.randomSeed = (uint)(capacity * 13 + name.Length);
            return particles;
        }

        private static void Burst(ParticleSystem particles, short count)
        {
            var emission = particles.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
        }

        private static void Cone(ParticleSystem particles, float angle)
        {
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.rotation = new Vector3(0f, 180f, 0f);
        }

        private static void Grow(ParticleSystem particles, float start, float end)
        {
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, start, 1f, end));
        }

        private static Gradient FadeGradient()
        {
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.8f, 0.2f), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        private static Light AddLight(GameObject parent, string name, float intensity, float range)
        {
            var lightSource = Child(parent, name, Vector3.zero).AddComponent<Light>();
            lightSource.type = LightType.Point;
            lightSource.color = new Color(1f, 0.4f, 0.08f);
            lightSource.intensity = intensity;
            lightSource.range = range;
            lightSource.shadows = LightShadows.None;
            return lightSource;
        }

        private static GameObject Child(GameObject parent, string name, Vector3 position)
        {
            var node = new GameObject(name);
            node.transform.SetParent(parent.transform, false);
            node.transform.localPosition = position;
            return node;
        }

        private static Material StageMaterial(string name, Color color)
        {
            string path = Root + "/Materials/M_Lab_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.2f);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        private static void Stage(GameObject parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            var node = GameObject.CreatePrimitive(type);
            node.name = name;
            node.transform.SetParent(parent.transform);
            node.transform.position = position;
            node.transform.localScale = scale;
            node.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
