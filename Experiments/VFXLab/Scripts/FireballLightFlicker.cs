using UnityEngine;

namespace VFXLab
{
    [RequireComponent(typeof(Light))]
    public sealed class FireballLightFlicker : MonoBehaviour
    {
        [Header("Light Settings")]
        [SerializeField] private float baseIntensity = 3.0f;
        [SerializeField] private float flickerRange = 0.8f;
        [SerializeField] private float flickerSpeed = 16.0f;
        [SerializeField] private Color lightColor = new Color(1f, 0.55f, 0.12f);

        private Light lightSource;
        private float noiseOffset;

        private void Awake()
        {
            lightSource = GetComponent<Light>();
            if (lightSource != null)
            {
                lightSource.color = lightColor;
                lightSource.intensity = baseIntensity;
            }
            noiseOffset = Random.Range(0f, 100f);
        }

        private void Update()
        {
            if (lightSource == null) return;

            float noise = Mathf.PerlinNoise(noiseOffset, Time.time * flickerSpeed);
            lightSource.intensity = baseIntensity + (noise - 0.5f) * 2f * flickerRange;
        }

        public void SetScale(float scaleFactor)
        {
            if (lightSource == null) lightSource = GetComponent<Light>();
            if (lightSource != null)
            {
                baseIntensity = 3.0f * Mathf.Max(0.2f, scaleFactor);
                lightSource.range = 7.0f * Mathf.Max(0.4f, scaleFactor);
            }
        }
    }
}
