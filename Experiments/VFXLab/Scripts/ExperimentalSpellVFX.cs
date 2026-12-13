using UnityEngine;

namespace VFXLab
{
    // New spell concepts are visual-only and share the existing laboratory lifecycle.
    public sealed class ExperimentalSpellVFX : MonoBehaviour
    {
        [SerializeField] private LabSpell spell;
        [SerializeField] private Transform[] bodies;
        [SerializeField] private LineRenderer[] lines;
        [SerializeField] private ParticleSystem burst, aura;
        [SerializeField] private AudioClip castSound, impactSound;
        private Vector3 origin, target, ground;
        private Vector3[] scales;
        private float charge;
        private int phase;
        private readonly Vector3[] dragonPath = new Vector3[49];
        public int Events { get; private set; }
        public bool Released { get; private set; }
        public int ChainTargets { get; private set; }
        public static float DurationFor(LabSpell value) => value == LabSpell.IcePrison ? 6.5f :
            value == LabSpell.GravityWell ? 7f : value == LabSpell.ThornSpear ? 5f : 5.5f;

        public void Begin(Vector3 from, Vector3 to, Vector3 floor, float power)
        {
            origin = from; target = to; ground = floor; charge = Mathf.Clamp01(power);
            scales = new Vector3[bodies.Length];
            for (int i = 0; i < bodies.Length; i++) { scales[i] = bodies[i].localScale; bodies[i].gameObject.SetActive(false); }
            foreach (var line in lines) line.enabled = false;
            Events = phase = ChainTargets = 0; Released = false;
            Sound(castSound);
            aura.transform.position = spell == LabSpell.FireSerpent || spell == LabSpell.ThornSpear ? origin : ground + Vector3.up * 1.2f;
            aura.Play();
            Animate(0f);
        }

        public void Animate(float t)
        {
            switch (spell)
            {
                case LabSpell.ArcaneVortex: Vortex(t); break;
                case LabSpell.ThornSpear: Spear(t); break;
                case LabSpell.IcePrison: Prison(t); break;
                case LabSpell.FireSerpent: Dragon(t); break;
                case LabSpell.ChainLightning: Lightning(t); break;
                case LabSpell.GravityWell: Gravity(t); break;
            }
        }

        private void Vortex(float t)
        {
            Vector3 center = ground + Vector3.up * 1.5f;
            float collapse = 1f - Ramp(2.8f, 3.8f, t);
            float appear = Ramp(0f, 0.6f, t);
            Body(0, center, 0.7f * appear * collapse, t < 3.8f);
            for (int i = 1; i < bodies.Length; i++)
            {
                float f = (i - 1) / (float)(bodies.Length - 1);
                float angle = f * Mathf.PI * 8f + t * (3f + f);
                float radius = (0.4f + f * 1.8f) * collapse;
                Vector3 p = center + new Vector3(Mathf.Cos(angle) * radius, (f - 0.5f) * 2.4f * collapse, Mathf.Sin(angle) * radius);
                Body(i, p, 0.65f + charge * 0.4f, t < 3.8f);
            }
            for (int l = 0; l < 6; l++)
            {
                var line = lines[l]; line.enabled = t < 3.8f;
                for (int i = 0; i < line.positionCount; i++)
                {
                    float f = i / (float)(line.positionCount - 1);
                    float angle = f * Mathf.PI * 5f + l * Mathf.PI / 3f + t * 3f;
                    float radius = (0.3f + f * 1.9f) * collapse * appear;
                    line.SetPosition(i, center + new Vector3(Mathf.Cos(angle) * radius, (f - 0.5f) * 2.5f * collapse, Mathf.Sin(angle) * radius));
                }
                line.widthMultiplier = 0.045f * appear * collapse;
            }
            Ring(6, center, (t - 4f) * 3f, t, t >= 4f && t < 4.8f, 0.25f);
            if (t >= 3.75f && phase == 0) { Pulse(center, 45); phase++; Released = true; }
            if (t >= 4f && phase == 1) { Pulse(center, 90); phase++; StopAura(); }
        }

        private void Spear(float t)
        {
            Vector3 direction = (target - origin).normalized;
            float flight = Ramp(1.4f, 2.7f, t);
            Vector3 p = Vector3.Lerp(origin, target - direction * (2.1f * (1f + charge * 0.2f)), flight);
            Body(0, p, 1f + charge * 0.2f, t < 2.7f);
            bodies[0].rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(90f, 0f, 0f);
            bodies[0].GetComponent<RootBranchGrowth>().AnimateGrowth(Mathf.Min(t * 2.6f, 3.4f), charge);
            for (int i = 1; i < bodies.Length; i++)
            {
                float f = (i - 1) / (float)(bodies.Length - 1);
                Vector3 thorn = p + direction * (0.6f + f * 1.5f) + Vector3.up * Mathf.Sin(i * 2.4f) * 0.14f;
                Body(i, thorn, Ramp(0.4f + f * 0.3f, 1.3f, t), t < 2.7f);
                bodies[i].rotation = Quaternion.LookRotation(direction + new Vector3(0f, Mathf.Sin(i * 2.4f) * 0.4f, Mathf.Cos(i * 2.4f) * 0.4f));
            }
            Ring(0, origin, 0.6f * Ramp(0f, 0.6f, t), -t, t < 1.4f, 0f);
            Ring(1, target, (t - 2.7f) * 2f, t, t >= 2.7f && t < 3.4f, 0f);
            aura.transform.position = p;
            if (t >= 1.4f) Released = true;
            if (t >= 2.7f && phase == 0) { Pulse(target, 70); phase++; StopAura(); }
        }

        private void Prison(float t)
        {
            Body(0, ground + Vector3.up * 0.9f, 1f, t < 5.8f);
            float shatter = Mathf.Max(0f, t - 4.3f);
            for (int i = 1; i < bodies.Length; i++)
            {
                float angle = (i - 1) * Mathf.PI * 2f / (bodies.Length - 1);
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float growth = Ramp((i % 4) * 0.12f, 1.5f + (i % 4) * 0.12f, t);
                Vector3 p = ground + radial * (1.05f + charge * 0.12f) - Vector3.up * (1f - growth) * 2f;
                if (shatter > 0f) p += radial * shatter * 2f + Vector3.up * (shatter - shatter * shatter);
                Body(i, p, growth * (1f + charge * 0.1f) * Mathf.Max(0f, 1f - shatter / 1.2f), t < 5.5f);
                bodies[i].rotation = Quaternion.LookRotation((Vector3.up - radial * 0.45f).normalized) * Quaternion.Euler(shatter * 100f, 0f, 0f);
            }
            Ring(0, ground, 1.6f * Ramp(0f, 0.6f, t), t * 0.3f, t < 4.8f, 1f);
            Ring(1, ground + Vector3.up * 1.8f, 0.65f * Ramp(0.8f, 1.8f, t), -t, t >= 0.8f && t < 4.3f, 1f);
            if (t >= 1.8f && phase == 0) { Pulse(ground + Vector3.up, 30); phase++; Released = true; }
            if (t >= 4.3f && phase == 1) { Pulse(ground + Vector3.up, 85); phase++; StopAura(); }
        }

        private Vector3 SerpentPoint(float f, float t)
        {
            return Vector3.LerpUnclamped(origin, target, f) +
                new Vector3(0f, Mathf.Sin(f * 9f - t * 3f) * 0.55f, Mathf.Sin(f * 12f - t * 4f) * 0.75f) * Mathf.Sin(f * Mathf.PI);
        }

        private void Dragon(float t)
        {
            float flight = Mathf.Clamp01((t - 0.5f) / 2.4f);
            float fade = Ramp(0f, 0.5f, t) * (1f - Ramp(2.9f, 3.6f, t));
            float tail = Mathf.Max(0f, flight - .65f);
            for (int i = 0; i < dragonPath.Length; i++)
                dragonPath[i] = SerpentPoint(Mathf.Lerp(tail, flight, i / 48f), t);
            Body(0, Vector3.zero, 1f, t < 3.6f);
            var dragon = bodies[0].GetComponent<OrientalDragonPose>();
            dragon.Draw(dragonPath, .23f + charge * .045f, fade, t);
            aura.transform.position = dragonPath[48];
            for (int i = 1; i < bodies.Length; i++)
                Body(i, dragon.FlamePosition(i - 1), fade, t < 2.9f);
            Ring(0, origin, 0.45f * fade, t, t < 0.7f, 0f);
            Ring(1, target, (t - 2.9f) * 2.8f, -t, t >= 2.9f && t < 3.6f, 0f);
            if (t >= 0.5f) Released = true;
            if (t >= 2.9f && phase == 0) { Pulse(target, 95); phase++; StopAura(); }
        }

        private Vector3 ChainPoint(int i) => ground + new Vector3((i - 1) * 1.8f, 1f + i * 0.12f, i % 2 == 0 ? -0.7f : 0.8f);

        private void Lightning(float t)
        {
            int count = charge > 0.5f ? 3 : 2;
            for (int i = 0; i < bodies.Length; i++) Body(i, ChainPoint(i), 1f, i < count && t < 4.7f);
            for (int hop = 0; hop < 3; hop++)
            {
                float activate = 0.45f + hop * 0.4f;
                bool visible = hop < count && t >= activate && t < 3.7f;
                Vector3 from = hop == 0 ? origin : ChainPoint(hop - 1);
                Vector3 to = ChainPoint(hop);
                for (int layer = 0; layer < 2; layer++)
                {
                    var line = lines[hop * 2 + layer]; line.enabled = visible;
                    line.widthMultiplier = layer == 0 ? 0.09f : 0.025f;
                    for (int j = 0; j < line.positionCount; j++)
                    {
                        float f = j / (float)(line.positionCount - 1);
                        float seed = j * 13.1f + hop * 17f + Mathf.Floor(t * 18f) * 3.7f;
                        Vector3 jitter = new Vector3(0f, Mathf.Sin(seed), Mathf.Sin(seed * 1.71f)) * 0.17f * Mathf.Sin(f * Mathf.PI);
                        line.SetPosition(j, Vector3.Lerp(from, to, f) + jitter);
                    }
                }
            }
            if (phase < count && t >= 0.5f + phase * 0.4f)
            {
                Pulse(ChainPoint(phase), 22); phase++; ChainTargets = phase; Released = true;
            }
            if (t > 3.7f) StopAura();
        }

        private void Gravity(float t)
        {
            Vector3 center = ground + Vector3.up * 1.65f;
            float envelope = Ramp(0f, 0.6f, t) * (1f - Ramp(5.4f, 6.2f, t));
            float attraction = 1f - Ramp(3.2f, 4.7f, t);
            Body(0, center, envelope * (1f + charge * 0.3f), t < 6.2f);
            for (int i = 1; i < bodies.Length; i++)
            {
                float seed = i * 2.399963f;
                float radius = (1.45f + Mathf.Repeat(i * 0.37f, 1f) * 1.1f) * attraction;
                float a = seed + t * (2.2f + i * 0.045f) + (1f - attraction) * 8f;
                Vector3 p = center + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(seed * 2f + t) * radius * 0.35f, Mathf.Sin(a) * radius);
                Body(i, p, envelope * (0.35f + attraction * 0.65f), t < 4.7f);
                bodies[i].rotation = Quaternion.Euler(t * 70f + i, t * 50f, seed * Mathf.Rad2Deg);
            }
            for (int i = 0; i < 4; i++)
                Ring(i, center, (0.7f + i * 0.17f) * envelope, t * (i % 2 == 0 ? 1f : -1f), t < 6.2f, 0.55f, 0.35f);
            Ring(4, center, (t - 4.7f) * 3.8f, 0f, t >= 4.7f && t < 5.5f, 0.3f);
            if (t >= 4.65f && phase == 0) { Pulse(center, 35); phase++; Released = true; }
            if (t >= 5f && phase == 1) { Pulse(center, 75); phase++; StopAura(); }
            aura.transform.position = center;
        }

        private void Body(int index, Vector3 point, float scale, bool visible)
        {
            var body = bodies[index];
            bool wasVisible = body.gameObject.activeSelf;
            body.gameObject.SetActive(visible);
            if (visible && !wasVisible)
                foreach (var particles in body.GetComponentsInChildren<ParticleSystem>()) particles.Play();
            body.position = point;
            body.localScale = scales[index] * Mathf.Max(0.0001f, scale);
        }

        private void Ring(int index, Vector3 center, float radius, float rotation, bool visible, float horizontal, float tilt = 0f)
        {
            var line = lines[index]; line.enabled = visible;
            for (int i = 0; i < line.positionCount; i++)
            {
                float a = i * Mathf.PI * 2f / (line.positionCount - 1) + rotation;
                Vector3 p = Vector3.Lerp(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0), new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), horizontal);
                line.SetPosition(i, center + Quaternion.Euler(0, 0, tilt * Mathf.Rad2Deg) * p * Mathf.Max(0f, radius));
            }
        }

        private void Pulse(Vector3 point, int count)
        {
            Events++; burst.transform.position = point; burst.Play(); burst.Emit(count); Sound(impactSound);
        }
        private void StopAura() => aura.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        private void Sound(AudioClip clip) { if (clip != null) GetComponent<AudioSource>().PlayOneShot(clip, 0.22f); }
        private static float Ramp(float start, float end, float value) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));
    }
}
