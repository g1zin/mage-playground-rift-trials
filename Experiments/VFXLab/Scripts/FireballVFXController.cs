using UnityEngine;

namespace VFXLab
{
    // Visual projectile for the isolated lab. It never applies gameplay damage.
    public sealed class FireballVFXController : MonoBehaviour
    {
        [SerializeField] private GameObject impactPrefab;
        [SerializeField] private float speed = 7f;
        [SerializeField] private float maximumLifetime = 4f;
        [SerializeField] private float collisionRadius = 0.18f;
        [SerializeField] private TrailRenderer trail;
        private Vector3 direction;
        private float age;
        private float effectScale = 1f;
        private bool flying;
        public bool HasImpacted { get; private set; }
        public event System.Action<GameObject> ImpactSpawned;

        public void Launch(Vector3 flightDirection, float charge = 0f)
        {
            direction = flightDirection.sqrMagnitude > 0.001f ? flightDirection.normalized : transform.forward;
            transform.rotation = Quaternion.LookRotation(direction);
            effectScale = Mathf.Lerp(1f, 1.8f, Mathf.Clamp01(charge));
            transform.localScale = Vector3.one * effectScale;
            age = 0f;
            flying = true;
            HasImpacted = false;
            foreach (var particles in GetComponentsInChildren<ParticleSystem>())
                particles.Play();
            if (trail != null)
            {
                trail.widthMultiplier = 0.38f * effectScale;
                trail.Clear();
            }
            GetComponentInChildren<FireballLightFlicker>()?.SetScale(effectScale);
        }

        private void Update()
        {
            if (!flying) return;
            float distance = speed * Time.deltaTime;
            if (Physics.SphereCast(transform.position, collisionRadius * effectScale, direction,
                out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                transform.position = hit.point + hit.normal * collisionRadius * effectScale;
                Impact(hit.point, hit.normal);
                return;
            }
            transform.position += direction * distance;
            age += Time.deltaTime;
            if (age >= maximumLifetime) Finish();
        }

        private void Impact(Vector3 position, Vector3 normal)
        {
            HasImpacted = true;
            if (impactPrefab != null)
            {
                var impact = Instantiate(impactPrefab, position + normal * 0.04f, Quaternion.LookRotation(normal));
                impact.transform.localScale = Vector3.one * effectScale;
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(impact, gameObject.scene);
                ImpactSpawned?.Invoke(impact);
            }
            Finish();
        }

        private void Finish()
        {
            flying = false;
            foreach (var particles in GetComponentsInChildren<ParticleSystem>())
                particles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            foreach (var lightSource in GetComponentsInChildren<Light>())
                lightSource.enabled = false;
            Destroy(gameObject, 1.5f);
        }
    }
}
