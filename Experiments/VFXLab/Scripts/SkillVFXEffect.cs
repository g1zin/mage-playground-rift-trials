using UnityEngine;

namespace VFXLab
{
    public enum LabSpell { IceSpike, ArcaneBolt, MagicShield, RockImpact, StoneWall, GraspingRoots,
        SpectralStep, MeteorCataclysm, FrostStorm, ArcaneRupture,
        ArcaneVortex, ThornSpear, IcePrison, FireSerpent, ChainLightning, GravityWell }

    // Standalone visual choreography. No damage, AI, progression or production spell controllers.
    public sealed class SkillVFXEffect : MonoBehaviour
    {
        [SerializeField] private LabSpell spell;
        [SerializeField] private Transform[] bodies;
        [SerializeField] private LineRenderer[] strokes;
        [SerializeField] private ParticleSystem burst;
        [SerializeField] private ParticleSystem aura;
        [SerializeField] private AudioClip castSound;
        [SerializeField] private AudioClip impactSound;
        private Vector3 origin, target, ground;
        private Vector3[] baseScales;
        private float started, charge;
        private bool running;
        private int eventIndex;
        private MaterialPropertyBlock properties;
        private ExperimentalSpellVFX experimental;
        public LabSpell Spell => spell;
        public float Age => running ? Time.time - started : 0;
        public int ImpactCount { get; private set; }
        public bool IsAmplified => spell == LabSpell.ArcaneRupture && Age >= 5f;
        public float Duration => (int)spell >= 10 ? ExperimentalSpellVFX.DurationFor(spell) : spell == LabSpell.GraspingRoots ? 7.5f : spell == LabSpell.FrostStorm ? 11.5f :
            spell == LabSpell.MeteorCataclysm ? 9f : spell == LabSpell.ArcaneRupture ? 8.6f : 4.5f;

        public void Begin(Vector3 from, Vector3 to, Vector3 groundTarget, float power)
        {
            origin = from;
            target = to;
            ground = groundTarget;
            charge = Mathf.Clamp01(power);
            started = Time.time;
            eventIndex = 0;
            ImpactCount = 0;
            if ((int)spell >= 10)
            {
                experimental = GetComponent<ExperimentalSpellVFX>();
                experimental.Begin(from, to, groundTarget, power);
                running = true;
                return;
            }
            baseScales = new Vector3[bodies.Length];
            properties = new MaterialPropertyBlock();
            for (int i = 0; i < bodies.Length; i++)
            {
                baseScales[i] = bodies[i].localScale;
                bodies[i].gameObject.SetActive(false);
            }
            foreach (var stroke in strokes) stroke.enabled = false;
            running = true;
            if (aura != null)
            {
                aura.transform.position = IsGroundSpell ? ground : origin;
                if (spell != LabSpell.MeteorCataclysm) aura.Play();
            }
            Sound(castSound);
            Animate(0f);
        }

        private bool IsGroundSpell => spell == LabSpell.StoneWall || spell == LabSpell.GraspingRoots || spell == LabSpell.MeteorCataclysm;

        private void Update()
        {
            if (!running) return;
            Animate(Age);
            if (Age >= Duration) Destroy(gameObject);
        }

        private void Animate(float t)
        {
            if (experimental != null)
            {
                experimental.Animate(t);
                ImpactCount = experimental.Events;
                return;
            }
            switch (spell)
            {
                case LabSpell.IceSpike: Projectile(t, true); break;
                case LabSpell.ArcaneBolt: Projectile(t, false); break;
                case LabSpell.RockImpact: Rock(t); break;
                case LabSpell.MagicShield: Shield(t); break;
                case LabSpell.StoneWall: Wall(t); break;
                case LabSpell.GraspingRoots: Roots(t); break;
                case LabSpell.SpectralStep: Spectral(t); break;
                case LabSpell.MeteorCataclysm: Meteors(t); break;
                case LabSpell.FrostStorm: Frost(t); break;
                case LabSpell.ArcaneRupture: Beam(t); break;
            }
        }

        private void Projectile(float t, bool ice)
        {
            int count = charge > 0.5f ? 3 : 1;
            float flight = Mathf.Clamp01((t - 0.65f) / 1.1f);
            for (int i = 0; i < bodies.Length; i++)
            {
                float angle = t * 5f + i * Mathf.PI * 2f / 3f;
                Vector3 offset = new Vector3(0f, Mathf.Cos(angle), Mathf.Sin(angle)) * (ice ? 0.45f : 0.7f);
                Vector3 p = t < 0.65f ? origin + offset : Vector3.Lerp(origin + offset, target, flight);
                if (!ice && t >= 0.65f) p += Vector3.up * Mathf.Sin(flight * Mathf.PI) * (i - 1) * 0.7f;
                Body(i, p, (ice ? 0.7f : 1f) * Mathf.Lerp(1f, 1.25f, charge), t < 1.75f && i < count);
                bodies[i].rotation = Quaternion.LookRotation((target - p).normalized + Vector3.right * 0.001f);
            }
            Ring(0, origin, 0.4f + charge * 0.2f, t * 2f, t < 0.65f, false);
            if (t >= 1.75f && eventIndex == 0) { Hit(target); eventIndex++; StopAura(); }
            Ring(1, target, 0.2f + (t - 1.75f) * 1.3f, -t * 2f, t >= 1.75f && t < 2.5f, false);
            if (aura != null && t < 1.75f) aura.transform.position = Vector3.Lerp(origin, target, flight);
        }

        private void Rock(float t)
        {
            float rise = Mathf.SmoothStep(0f, 1f, t / 0.7f);
            float flight = Mathf.Clamp01((t - 0.9f) / 0.85f);
            Vector3 p = t < 0.9f ? origin + Vector3.down * (1f - rise) : Vector3.Lerp(origin, target, flight);
            Body(0, p, Mathf.Lerp(0.8f, 1.25f, charge), t < 1.75f);
            bodies[0].rotation = Quaternion.Euler(t * 95f, t * 75f, t * 40f);
            Ring(0, origin - Vector3.up * 1.25f, 0.7f * rise, t, t < 0.9f, true);
            if (aura != null) aura.transform.position = p;
            if (t >= 1.75f && eventIndex == 0) { Hit(target, 55); eventIndex++; StopAura(); }
            Ring(1, new Vector3(target.x, 0.08f, target.z), 0.3f + (t - 1.75f) * 1.8f, 0f, t >= 1.75f && t < 2.6f, true);
            for (int i = 1; i < bodies.Length; i++)
            {
                float a = i * 2.4f;
                float age = t - 1.75f;
                Vector3 chip = target + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * age * 2.5f + Vector3.up * (age * 3f - age * age * 4f);
                Body(i, chip, Mathf.Max(0f, 1f - age), age >= 0 && age < 0.8f);
            }
        }

        private void Shield(float t)
        {
            Vector3 center = origin + Vector3.right * 1.3f;
            float envelope = Mathf.SmoothStep(0f, 1f, t / 0.35f) * (1f - Ramp(2.8f, 3.3f, t));
            Body(0, center, 2.2f * envelope, t < 3.3f);
            for (int i = 0; i < 2; i++) Ring(i, center, 1.05f * envelope, t * (i == 0 ? 1f : -1f), t < 3.3f, i == 1);
            int blocks = charge > 0.5f ? 3 : 1;
            if (eventIndex < blocks && t >= 0.9f + eventIndex * 0.65f)
            {
                Hit(center + new Vector3(0.8f, 0.3f * eventIndex, -0.5f), 18);
                eventIndex++;
            }
            if (t >= 2.8f && eventIndex < 10) { Hit(center, 45); eventIndex = 10; StopAura(); }
            if (aura != null) aura.transform.position = center;
        }

        private void Wall(float t)
        {
            float growth = Mathf.SmoothStep(0f, 1f, t / 0.7f);
            float sink = Ramp(3.2f, 4.1f, t);
            Body(0, ground - Vector3.up * (2.3f * (1f - growth + sink)), 1f + charge * 0.15f, t < 4.1f);
            Ring(0, ground, 2f * growth, 0f, t < 3.8f, true);
            if (eventIndex == 0) { Hit(ground, 35); eventIndex++; }
            if (t >= 3.2f && eventIndex == 1) { Hit(ground, 25); eventIndex++; StopAura(); }
        }

        private void Roots(float t)
        {
            float growth = Ramp(0f, 0.8f, t) * (1f - Ramp(5.8f, 7.2f, t));
            Body(0, ground, 1f + charge * 0.12f, t < 7.2f);
            Body(1, ground + Vector3.up * 0.9f, 1f, t < 7.2f);
            bodies[0].GetComponent<RootBranchGrowth>()?.AnimateGrowth(t, charge);
            Ring(0, ground, 2.5f * (1f + charge * 0.12f) * growth, t * 0.08f, t < 7.2f, true);
            Ring(1, ground + Vector3.up * 0.02f, 1.85f * growth, -t * 0.12f, t < 7.2f, true);
            if (t >= 0.5f && eventIndex == 0) { Hit(ground + Vector3.up * 0.3f, 30); eventIndex++; }
            if (t > 5.7f) StopAura();
        }

        private void Spectral(float t)
        {
            Vector3 destination = new Vector3(ground.x, origin.y, ground.z);
            Body(0, origin, 1f, t < 3f);
            Body(1, t < 0.65f ? origin : destination, 1f, t < 3.8f);
            float visibility = 1f - Ramp(2f, 3f, t);
            foreach (var renderer in bodies[0].GetComponentsInChildren<Renderer>())
            {
                properties.SetColor("_BaseColor", new Color(0.5f, 0.2f, 1f, visibility * 0.5f));
                renderer.SetPropertyBlock(properties);
            }
            if (t >= 0.65f && eventIndex == 0) { Hit(origin, 25); Hit(destination, 30); eventIndex++; StopAura(); }
            if (strokes.Length > 0)
            {
                var line = strokes[0];
                line.enabled = t >= 0.65f && t < 1.3f;
                for (int i = 0; i < line.positionCount; i++)
                {
                    float f = i / (float)(line.positionCount - 1);
                    line.SetPosition(i, Vector3.Lerp(origin, destination, f) + Vector3.up * Mathf.Sin(f * Mathf.PI) * 0.25f);
                }
                line.widthMultiplier = Mathf.Max(0.01f, (1.3f - t) * 0.4f);
            }
            Ring(1, new Vector3(origin.x, 0.08f, origin.z), 0.7f, t, t < 1.3f, true);
            Ring(2, ground, 0.8f, -t, t >= 0.65f && t < 2f, true);
        }

        private void Meteors(float t)
        {
            for (int i = 0; i < 5; i++)
            {
                float when = i < 4 ? 0.7f + i * 0.5f : 3.5f;
                float fall = Mathf.Clamp01((t - when + 0.5f) / 0.5f);
                Vector3 offset = i == 4 ? Vector3.zero : new Vector3((i % 2 == 0 ? -1 : 1) * 1.1f, 0, (i < 2 ? -1 : 1) * 1.1f);
                Body(i, ground + offset + Vector3.up * Mathf.Lerp(7f, 0.2f, fall), i == 4 ? 1.8f : 0.5f, t >= when - 0.5f && t < when);
                bodies[i].Rotate(0f, Time.deltaTime * 90f, 0f);
            }
            if (eventIndex < 5 && t >= (eventIndex < 4 ? 0.7f + eventIndex * 0.5f : 3.5f))
            {
                Vector3 offset = eventIndex == 4 ? Vector3.zero : new Vector3((eventIndex % 2 == 0 ? -1 : 1) * 1.1f, 0, (eventIndex < 2 ? -1 : 1) * 1.1f);
                Hit(ground + offset, eventIndex == 4 ? 75 : 25);
                eventIndex++;
            }
            Ring(0, ground, 2.2f, 0f, t < 8.5f, true);
            Ring(1, ground + Vector3.up * 0.02f, t < 3.5f ? 0.35f : 0.35f + (t - 3.5f) * 3f, -t, t >= 3.5f && t < 4.3f, true);
            if (t >= 3.5f && t < 8.2f && aura != null && !aura.isPlaying) aura.Play();
            if (t >= 8.2f) StopAura();
        }

        private void Frost(float t)
        {
            for (int i = 0; i < bodies.Length; i++)
            {
                float age = t - i * 0.2f;
                float phase = age >= 0f ? age % 1.6f : 0f;
                float fly = Mathf.Clamp01((phase - 0.35f) / 1.15f);
                float angle = i * Mathf.PI * 2f / bodies.Length + t * 2f;
                Vector3 start = origin + new Vector3(0f, Mathf.Cos(angle), Mathf.Sin(angle)) * 0.6f;
                Vector3 end = target + new Vector3(0f, Mathf.Sin(i * 2.4f), Mathf.Cos(i * 2.4f)) * 0.3f;
                Body(i, Vector3.Lerp(start, end, fly), 0.55f + charge * 0.15f, age >= 0f && t < 10f && phase < 1.5f);
                bodies[i].rotation = Quaternion.LookRotation(end - start);
            }
            if (t < 10f && t >= 1.5f + eventIndex * 0.2f) { Hit(target, 5, eventIndex % 5 == 0); eventIndex++; }
            Ring(0, origin, 0.85f, t * 1.8f, t < 10f, false);
            Ring(1, target, 0.7f + Mathf.Sin(t * 7f) * 0.1f, -t, t > 1f && t < 10f, false);
            if (t >= 10f) StopAura();
        }

        private void Beam(float t)
        {
            float radius = t < 5f ? Mathf.Lerp(0.85f, 0f, Mathf.SmoothStep(0f, 1f, t / 5f)) : 0f;
            float endFade = 1f - Ramp(8f, 8.5f, t);
            for (int b = 0; b < 2; b++)
            {
                Vector3 p = origin + new Vector3(0f, Mathf.Cos(t * 4f), Mathf.Sin(t * 4f)) * radius * (b == 0 ? 1 : -1);
                bool visible = (b == 0 || t < 5f) && t < 8.5f;
                Body(b, p, (t < 5f ? 0.35f : 0.7f) * endFade, visible);
                for (int layer = 0; layer < 2; layer++)
                {
                    var line = strokes[b * 2 + layer];
                    line.enabled = visible;
                    line.widthMultiplier = (layer == 0 ? (t < 5f ? 0.13f : 0.65f) : (t < 5f ? 0.035f : 0.14f)) * endFade;
                    for (int i = 0; i < line.positionCount; i++)
                    {
                        float f = i / (float)(line.positionCount - 1);
                        Vector3 wobble = Vector3.up * Mathf.Sin(f * 20f + t * 18f + b) * 0.035f * Mathf.Sin(f * Mathf.PI);
                        line.SetPosition(i, Vector3.Lerp(p, target, f) + wobble);
                    }
                }
            }
            Ring(4, origin, 0.85f + charge * 0.2f, -t, t < 8.5f, false);
            Ring(5, target, (t < 5f ? 0.35f : 0.8f) * endFade, t, t < 8.5f, false);
            if (eventIndex == 0 && t >= 5f) { Hit(origin, 45); eventIndex++; }
            if (t < 8f && t >= 0.3f + ImpactCount * 0.25f) Hit(target, 4, false);
            if (t >= 8f) StopAura();
        }

        private static float Ramp(float start, float end, float time)
            => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));

        private void Body(int index, Vector3 position, float scale, bool visible)
        {
            var body = bodies[index];
            bool wasVisible = body.gameObject.activeSelf;
            body.gameObject.SetActive(visible);
            if (visible && !wasVisible)
                foreach (var particles in body.GetComponentsInChildren<ParticleSystem>()) particles.Play();
            body.position = position;
            body.localScale = baseScales[index] * Mathf.Max(0.001f, scale);
        }

        private void Ring(int index, Vector3 center, float radius, float rotation, bool visible, bool horizontal)
        {
            if (index >= strokes.Length) return;
            var line = strokes[index];
            line.enabled = visible;
            for (int i = 0; i < line.positionCount; i++)
            {
                float a = i * Mathf.PI * 2f / (line.positionCount - 1) + rotation;
                float r = radius * (i % 8 == 0 ? 0.94f : 1f);
                line.SetPosition(i, center + (horizontal ? new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) :
                    new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0)) * Mathf.Max(0, r));
            }
        }

        private void Hit(Vector3 point, int count = 30, bool audio = true)
        {
            ImpactCount++;
            if (burst != null) { burst.transform.position = point; burst.Play(); burst.Emit(count); }
            if (audio) Sound(impactSound);
        }

        private void StopAura()
        {
            if (aura != null && aura.isEmitting) aura.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        private void Sound(AudioClip clip)
        {
            if (clip == null) return;
            var audioSource = GetComponent<AudioSource>();
            if (audioSource != null) audioSource.PlayOneShot(clip, 0.25f);
        }
    }
}
