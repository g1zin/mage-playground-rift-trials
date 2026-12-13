using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MagePlayground.Rendering
{
    public static class MageGraphicsSettings
    {
        public const string PixelArtPreference = "Mage.Graphics.PixelArt.v1";
        public const string PixelSizePreference = "Mage.Graphics.PixelSize.v1";
        public const string OutlinePreference = "Mage.Graphics.Outline.v1";
        public const string OutlineStrengthPreference = "Mage.Graphics.OutlineStrength.v1";
        public const string BrightnessPreference = "Mage.Graphics.Brightness.v1";
        public const string ShadowClarityPreference = "Mage.Graphics.ShadowClarity.v1";
        public const string ContrastPreference = "Mage.Graphics.Contrast.v1";
        public static float Brightness => ReadVisual(BrightnessPreference, 1f, .5f, 3f);
        public static float ShadowClarity => ReadVisual(ShadowClarityPreference, .5f, 0f, 1f);
        public static float Contrast => ReadVisual(ContrastPreference, 0f, -50f, 50f);
        public static float ShadowFillMultiplier => Mathf.Pow(2f, (ShadowClarity - .5f) * 3f);
        public static bool OutlinesEnabled => PlayerPrefs.GetInt(OutlinePreference, 1) != 0;
        public static float OutlineStrength => Mathf.Clamp(PlayerPrefs.GetFloat(OutlineStrengthPreference, .35f), .35f, 1f);
        public static bool PixelArtEnabled => PlayerPrefs.GetInt(PixelArtPreference, 1) != 0;
        public static int PixelBlockSize => Mathf.Clamp(PlayerPrefs.GetInt(PixelSizePreference, 2), 2, 8);
        public static event Action Changed;

        private static float ReadVisual(string key, float fallback, float min, float max)
        {
            float value = PlayerPrefs.GetFloat(key, fallback);
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, min, max);
        }
        private static void SetVisual(string key, float value, float fallback, float min, float max)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) value = fallback;
            value = Mathf.Clamp(value, min, max);
            if (Mathf.Approximately(ReadVisual(key, fallback, min, max), value)) return;
            PlayerPrefs.SetFloat(key, value); PlayerPrefs.Save(); Changed?.Invoke();
        }
        public static void SetBrightness(float value) => SetVisual(BrightnessPreference, value, 1f, .5f, 3f);
        public static void SetShadowClarity(float value) => SetVisual(ShadowClarityPreference, value, .5f, 0f, 1f);
        public static void SetContrast(float value) => SetVisual(ContrastPreference, value, 0f, -50f, 50f);
        public static void ResetLighting()
        {
            PlayerPrefs.DeleteKey(BrightnessPreference); PlayerPrefs.DeleteKey(ShadowClarityPreference);
            PlayerPrefs.DeleteKey(ContrastPreference); PlayerPrefs.Save(); Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            Changed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneLoaded += SceneLoaded;
            for (int i = 0; i < SceneManager.sceneCount; i++) Install(SceneManager.GetSceneAt(i));
        }

        private static void SceneLoaded(Scene scene, LoadSceneMode mode) => Install(scene);

        public static void Install(Scene scene)
        {
            if (!Application.isPlaying || !scene.isLoaded) return;
            // Current build's gameplay scenes only; menus and visual laboratories
            // retain their own presentation. No scene assets are rewritten.
            switch (scene.path)
            {
                case "Assets/Scenes/SampleScene.unity":
                case "Assets/Scenes/WizardTrainingGround.unity":
                case "Assets/Scenes/MagePlayground_01.unity":
                case "Assets/Scenes/MageEndlessArena.unity": break;
                default: return;
            }
            foreach (var root in scene.GetRootGameObjects())
                foreach (var camera in root.GetComponentsInChildren<Camera>(true))
                {
                    if (!camera.CompareTag("MainCamera") || camera.cameraType != CameraType.Game) continue;
                    var data = camera.GetComponent<UniversalAdditionalCameraData>();
                    if (data != null && data.renderType != CameraRenderType.Base) continue;
                    if (camera.GetComponent<MagePixelArtCamera>() == null) camera.gameObject.AddComponent<MagePixelArtCamera>();
                }
        }

        public static void SetPixelArtEnabled(bool value)
        {
            if (PixelArtEnabled == value) return;
            PlayerPrefs.SetInt(PixelArtPreference, value ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void DrawSettings(bool includeLighting = true,bool showHeading = true)
        {
            if(showHeading)GUILayout.Label(RiftText.Get("interface.visual_2"), new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold });
            if (includeLighting)
            {
                GUILayout.Label(RiftText.Get("interface.brightness") + Mathf.RoundToInt(Brightness * 100) + "%");
                float brightness = Mathf.Round(GUILayout.HorizontalSlider(Brightness, .5f, 3f) * 100) / 100;
                if (!Mathf.Approximately(brightness, Brightness)) SetBrightness(brightness);
                GUILayout.Label(RiftText.Get("interface.increase_or_decrease_the_overall_brightness_of_the_scenery"), new GUIStyle(GUI.skin.label) { wordWrap = true });
                GUILayout.Space(8);
                GUILayout.Label(RiftText.Get("interface.shadow_clarity") + Mathf.RoundToInt(ShadowClarity * 100) + "%");
                float clarity = Mathf.Round(GUILayout.HorizontalSlider(ShadowClarity, 0, 1) * 100) / 100;
                if (!Mathf.Approximately(clarity, ShadowClarity)) SetShadowClarity(clarity);
                GUILayout.Label(RiftText.Get("interface.reveal_details_in_shaded_areas_50_keeps_the_default_lighting"), new GUIStyle(GUI.skin.label) { wordWrap = true });
                GUILayout.Space(8);
                GUILayout.Label(RiftText.Get("interface.contrast") + (Contrast > 0 ? "+" : "") + Mathf.RoundToInt(Contrast));
                float contrast = Mathf.Round(GUILayout.HorizontalSlider(Contrast, -50, 50));
                if (!Mathf.Approximately(contrast, Contrast)) SetContrast(contrast);
                GUILayout.Label(RiftText.Get("interface.lower_to_soften_the_difference_between_bright_and_dark_areas"), new GUIStyle(GUI.skin.label) { wordWrap = true });
                if (GUILayout.Button(RiftText.Get("interface.reset_brightness_shadows_and_contrast"), GUILayout.Height(32))) ResetLighting();
                GUILayout.Space(14);
            }
            bool value = GUILayout.Toggle(PixelArtEnabled, RiftText.Get("interface.pixel_art_filter"), GUILayout.Height(32));
            if (value != PixelArtEnabled) SetPixelArtEnabled(value);
            GUILayout.Label(RiftText.Get("interface.pixelates_the_world_and_effects_while_preserving_spell_glow_the_interface_stays"),
                new GUIStyle(GUI.skin.label) { wordWrap = true });
            GUILayout.Space(8);
            GUILayout.Label(RiftText.Get("interface.pixel_size") + PixelBlockSize + RiftText.Get("interface.smaller_more_detail"));
            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && PixelArtEnabled;
            int size = Mathf.RoundToInt(GUILayout.HorizontalSlider(PixelBlockSize, 2, 8));
            if (size != PixelBlockSize) SetPixelBlockSize(size);
            GUILayout.Space(8);
            bool outlines = GUILayout.Toggle(OutlinesEnabled, RiftText.Get("interface.dark_outlines"), GUILayout.Height(32));
            if (outlines != OutlinesEnabled) SetOutlinesEnabled(outlines);
            GUILayout.Label(RiftText.Get("interface.outline_strength") + Mathf.RoundToInt(OutlineStrength * 100) + "%");
            GUI.enabled = previousEnabled && PixelArtEnabled && OutlinesEnabled;
            float strength = Mathf.Round(GUILayout.HorizontalSlider(OutlineStrength, .35f, 1f) * 100) / 100;
            if (!Mathf.Approximately(strength, OutlineStrength)) SetOutlineStrength(strength);
            GUI.enabled = previousEnabled;
            if (SceneManager.GetActiveScene().path == PlayerRunSession.ExplorationScene || SceneManager.GetActiveScene().path == PlayerRunSession.ArenaScene)
                EnemyFeedbackSettings.Draw();
            GUILayout.Label(RiftText.Get("interface.your_choice_is_saved_automatically"));
        }

        public static void SetPixelBlockSize(int value)
        {
            value = Mathf.Clamp(value, 2, 8);
            if (value == PixelBlockSize) return;
            PlayerPrefs.SetInt(PixelSizePreference, value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void SetOutlinesEnabled(bool value)
        {
            if (value == OutlinesEnabled) return;
            PlayerPrefs.SetInt(OutlinePreference, value ? 1 : 0);
            PlayerPrefs.Save(); Changed?.Invoke();
        }

        public static void SetOutlineStrength(float value)
        {
            value = Mathf.Clamp(value, .35f, 1f);
            if (Mathf.Approximately(value, OutlineStrength)) return;
            PlayerPrefs.SetFloat(OutlineStrengthPreference, value);
            PlayerPrefs.Save(); Changed?.Invoke();
        }
    }
}
