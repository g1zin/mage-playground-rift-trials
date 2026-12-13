using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace VFXLab.Editor
{
    public static class CartoonFireSetup
    {
        private const string Root = "Assets/Experiments/VFXLab";

        [MenuItem("Tools/Mage Playground/VFX Lab/Apply Cartoon Flames")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying || EditorApplication.isCompiling)
                throw new InvalidOperationException("Exit Play Mode and finish compiling first.");
            foreach (string name in new[] { "M_Fireball_Flame", "M_MeteorFlame", "M_MeteorBurnField", "M_NewSerpentFlames" })
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + name + ".mat");
                if (material == null) throw new Exception("Missing flame material: " + name);
                Style(material);
                AssetDatabase.SaveAssetIfDirty(material);
            }
            foreach (string name in new[] { "FireballVFX", "MeteorCataclysmVFX", "FireSerpentVFX" })
            {
                string path = Root + "/Prefabs/" + name + ".prefab";
                var prefab = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach (var particles in prefab.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        var renderer = particles.GetComponent<ParticleSystemRenderer>();
                        if (renderer.sharedMaterial != null && renderer.sharedMaterial.shader.name == "VFXLab/Cartoon Flame")
                            ConfigureParticles(particles);
                    }
                    PrefabUtility.SaveAsPrefabAsset(prefab, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(prefab); }
            }
            Debug.Log("Cartoon flames applied to fireball, meteor tails/burning ground and fire serpent.");
        }

        public static void Style(Material material)
        {
            var shader = Shader.Find("VFXLab/Cartoon Flame");
            if (shader == null) throw new Exception("Cartoon Flame shader has not been imported.");
            material.shader = shader;
            material.shaderKeywords = Array.Empty<string>();
            material.SetColor("_BaseColor", Color.white);
            material.SetColor("_OuterColor", new Color(1f, 0.12f, 0.015f));
            material.SetColor("_MiddleColor", new Color(1f, 0.46f, 0.025f));
            material.SetColor("_InnerColor", new Color(1f, 0.92f, 0.24f));
            material.SetFloat("_Intensity", 1.45f);
            material.SetFloat("_Speed", 4f);
            material.SetFloat("_Bend", 0.23f);
            material.renderQueue = 3000;
            EditorUtility.SetDirty(material);
        }

        public static void ConfigureParticles(ParticleSystem particles)
        {
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            string material = AssetDatabase.GetAssetPath(renderer.sharedMaterial);
            bool ground = material.EndsWith("M_MeteorBurnField.mat", StringComparison.Ordinal);
            bool meteor = material.EndsWith("M_MeteorFlame.mat", StringComparison.Ordinal);
            bool fireball = material.EndsWith("M_Fireball_Flame.mat", StringComparison.Ordinal);
            var main = particles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(ground ? 0.8f : 0.25f, ground ? 1.2f : meteor ? 0.55f : 0.42f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.32f, ground ? 0.72f : 0.55f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(ground ? 0.9f : 0.55f, ground ? 1.5f : 1f);
            main.startSizeZ = 1f;
            main.startRotation3D = false;
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.13f, 0.13f);
            main.startSpeed = ground ? 0f : new ParticleSystem.MinMaxCurve(fireball ? 1.3f : 0.15f, fireball ? 2.4f : 0.35f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.94f, 1f, 1f), new Color(1f, 0.95f, 1f));
            main.maxParticles = 128;
            var emission = particles.emission;
            emission.rateOverTime = ground ? 26f : fireball ? 34f : meteor ? 40f : 20f;
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.35f), new Keyframe(0.22f, 1f), new Keyframe(1f, 0.18f)));
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0.35f, 0), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0f, 1) });
            var color = particles.colorOverLifetime;
            color.enabled = true; color.color = fade;
            renderer.renderMode = fireball ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.lengthScale = 1.1f; renderer.velocityScale = 0.1f;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            if (!fireball)
            {
                var velocity = particles.velocityOverLifetime;
                velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
                velocity.x = 0f; velocity.y = meteor ? 3.5f : ground ? 0.55f : 0.8f; velocity.z = 0f;
            }
            if (ground)
            {
                var shape = particles.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 1.7f;
                shape.rotation = new Vector3(90f, 0f, 0f);
                shape.position = new Vector3(0f, 0.55f, 0f);
            }
        }
    }
}
