using UnityEngine;

namespace VFXLab.Fusion
{
    // Isolated lab instrument: never attaches to enemies or the player.
    public sealed class FusionLabTarget : MonoBehaviour
    {
        public bool boss, shielded;
        public bool WalkToCaster;
        public Vector3 CasterPoint;
        public float MaximumHealth { get; private set; } = 300;
        public float Health { get; private set; }
        public float DamageTaken => MaximumHealth - Health;
        public float FrozenFor { get; private set; }
        public float RootedFor { get; private set; }
        public float BurningFor { get; private set; }
        public int Hits { get; private set; }
        public int PullSteps { get; private set; }
        public bool Alive => Health > 0;
        Vector3 home;
        float burnRate, slowFor;
        Renderer body;
        MaterialPropertyBlock colors;
        Color baseColor;

        public void Initialize(float health, Color color)
        {
            home = transform.position; MaximumHealth = health; baseColor = color;
            body = GetComponent<Renderer>(); colors = new MaterialPropertyBlock(); ResetProbe();
        }
        public void ResetProbe()
        {
            transform.position = home; Health = MaximumHealth;
            FrozenFor = RootedFor = BurningFor = slowFor = burnRate = 0; Hits = PullSteps = 0; Paint();
        }
        public void Receive(float damage, FusionElement element, bool root, bool prison)
        {
            if (!Alive) return;
            Hits++;
            // Shields absorb the hit and its statuses. Bosses resist control.
            if (shielded) return;
            Health = Mathf.Max(0, Health - Mathf.Max(0, damage));
            if ((element & FusionElement.Fire) != 0) { BurningFor = 2; burnRate = damage * .12f; }
            if ((element & FusionElement.Ice) != 0)
            {
                slowFor = 2;
                if (prison && !boss) FrozenFor = Mathf.Max(FrozenFor, 1.3f);
            }
            if (root && !boss) RootedFor = Mathf.Max(RootedFor, 1.5f);
            Paint();
        }
        public void Pull(Vector3 center, float distance)
        {
            if (!Alive || boss || shielded || FrozenFor > 0 || RootedFor > 0) return;
            Vector3 delta = Vector3.ProjectOnPlane(center - transform.position, Vector3.up);
            if (delta.magnitude <= .65f) return;
            transform.position += delta.normalized * Mathf.Min(distance, delta.magnitude - .65f); PullSteps++;
        }
        public void FreezeFor(float duration)
        {
            if(Alive&&!boss&&!shielded)FrozenFor=Mathf.Max(FrozenFor,duration);
        }
        public void Step(float dt)
        {
            if (BurningFor > 0 && Alive && !shielded)
                Health = Mathf.Max(0, Health - burnRate * Mathf.Min(dt, BurningFor));
            BurningFor = Mathf.Max(0, BurningFor - dt); FrozenFor = Mathf.Max(0, FrozenFor - dt);
            RootedFor = Mathf.Max(0, RootedFor - dt); slowFor = Mathf.Max(0, slowFor - dt); Paint();
            if (WalkToCaster && Alive && FrozenFor <= 0 && RootedFor <= 0)
            {
                Vector3 direction = Vector3.ProjectOnPlane(CasterPoint - transform.position,Vector3.up);
                float distance = Mathf.Min(direction.magnitude - .8f, dt * (slowFor > 0 ? .18f : .4f));
                if (distance > 0 && !Physics.SphereCast(transform.position,.23f,direction.normalized,out _,distance,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    transform.position += direction.normalized * distance;
            }
        }
        void Paint()
        {
            if (body == null) return;
            var color = !Alive ? Color.gray : shielded ? new Color(.3f,.6f,1) : FrozenFor > 0 ? Color.cyan :
                BurningFor > 0 ? new Color(1,.3f,.05f) : RootedFor > 0 ? Color.green : baseColor;
            colors.SetColor("_BaseColor", color); colors.SetColor("_Color", color); body.SetPropertyBlock(colors);
        }
        public string Status => !Alive ? "DERROTADO" : shielded ? "ESCUDO" : FrozenFor > 0 ? "CONGELADO" :
            RootedFor > 0 ? "ENRAIZADO" : BurningFor > 0 ? "QUEIMANDO" : slowFor > 0 ? "LENTO" : boss ? "CHEFE" : "ALVO";
    }
}
