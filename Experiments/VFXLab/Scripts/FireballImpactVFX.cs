using UnityEngine;

namespace VFXLab
{
    [DisallowMultipleComponent]
    public sealed class FireballImpactVFX : MonoBehaviour
    {
        [Header("Lifetime")]
        [SerializeField] private float lifetime = 1.8f;

        [Header("Flash Light")]
        [SerializeField] private Light flashLight;
        [SerializeField] private float maxLightIntensity = 8.0f;
        [SerializeField] private float lightDecayDuration = 0.35f;

        private float elapsed;

        private void Start()
        {
            if (flashLight != null)
            {
                flashLight.intensity = maxLightIntensity;
            }

            // Play audio if MageAudio is available
            if (!MageAudio.Play(MageSound.FireImpact, transform.position))
            {
                // The lab has no gameplay audio manager; reuse its existing clip locally.
                var clip = Resources.Load<AudioClip>("MageAudio/FireImpact");
                if (clip != null)
                {
                    var audioSource = gameObject.AddComponent<AudioSource>();
                    audioSource.spatialBlend = 0f;
                    audioSource.PlayOneShot(clip, 0.3f);
                }
            }
        }

        private void Update()
        {
            elapsed += Time.deltaTime;

            if (flashLight != null && elapsed < lightDecayDuration)
            {
                float t = elapsed / lightDecayDuration;
                flashLight.intensity = Mathf.Lerp(maxLightIntensity, 0f, t * t);
            }
            else if (flashLight != null && flashLight.intensity > 0f)
            {
                flashLight.intensity = 0f;
            }

            if (elapsed >= lifetime)
            {
                Destroy(gameObject);
            }
        }
    }
}
