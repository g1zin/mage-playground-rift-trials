using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Presentation only: combat timing and locomotion remain owned by CombatEnemyBrain.
[DisallowMultipleComponent]
public sealed class EnemyModelAnimator : MonoBehaviour
{
    public AnimationClip idle, walk, attack, jump, hit, death;
    public bool hovering;
    private EnemyHealth health;
    private CombatEnemyBrain brain;
    private EnemyControlStatus control;
    private NavMeshAgent agent;
    private PlayableGraph graph;
    private AnimationMixerPlayable mixer;
    private AnimationClipPlayable[] players;
    private AnimationClip[] clips;
    private int state = -1;
    private bool dying, lastAttack;
    private float remaining, hitUntil;
    private Vector3 lastPosition;
    private Quaternion restRotation;
    private void Awake()
    {
        health = GetComponentInParent<EnemyHealth>();
        brain = GetComponentInParent<CombatEnemyBrain>();
        control = GetComponentInParent<EnemyControlStatus>();
        agent = GetComponentInParent<NavMeshAgent>();
        lastPosition = health != null ? health.transform.position : transform.position;
        restRotation = transform.localRotation;
        var animator = GetComponentInChildren<Animator>();
        if (animator == null || idle == null) return;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        clips = new[] { idle, walk != null ? walk : idle, attack != null ? attack : idle,
            jump != null ? jump : idle, hit != null ? hit : idle, death != null ? death : idle };
        graph = PlayableGraph.Create("Enemy model animations");
        mixer = AnimationMixerPlayable.Create(graph, clips.Length);
        players = new AnimationClipPlayable[clips.Length];
        for (int i = 0; i < clips.Length; i++)
        {
            players[i] = AnimationClipPlayable.Create(graph, clips[i]);
            players[i].SetApplyFootIK(false);
            graph.Connect(players[i], 0, mixer, i);
        }
        AnimationPlayableOutput.Create(graph, "Model", animator).SetSourcePlayable(mixer);
        SetState(0); graph.Play();
    }
    private void SetState(int next)
    {
        if (state == next || !graph.IsValid()) return;
        state = next; players[state].SetTime(0);
    }
    public void PlayDeath()
    {
        if (dying) return;
        dying = true; remaining = death != null ? Mathf.Max(.4f, death.length) : .45f;
        transform.SetParent(null, true);
        foreach (var r in GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(null);
        if (graph.IsValid()) mixer.SetSpeed(1);
        SetState(5);
    }
    private void Update()
    {
        if (dying)
        {
            remaining -= Time.deltaTime;
            if (!graph.IsValid()) transform.localScale *= Mathf.Exp(-5 * Time.deltaTime);
            if (remaining <= 0) { gameObject.SetActive(false); Destroy(gameObject); return; }
        }
        else
        {
            if (health == null) { Destroy(gameObject); return; }
            bool frozen = control != null && control.IsFrozen;
            if (graph.IsValid()) mixer.SetSpeed(frozen ? 0 : 1);
            if (frozen || Time.deltaTime <= 0) return;
            bool attacking = brain != null && (brain.IsWindingUp || brain.IsBossBursting);
            if (attacking && !lastAttack && graph.IsValid()) players[2].SetTime(0);
            lastAttack = attacking;
            var flash = health.GetComponent<DamageFlash>();
            if (flash != null && flash.IsFlashing && Time.time >= hitUntil + .25f) hitUntil = Time.time + .18f;
            float speed = agent != null && agent.enabled && agent.isOnNavMesh ? agent.velocity.magnitude :
                Vector3.Distance(health.transform.position, lastPosition) / Mathf.Max(.001f, Time.deltaTime);
            lastPosition = health.transform.position;
            SetState(brain != null && brain.IsBossLeaping ? 3 : Time.time < hitUntil ? 4 : attacking ? 2 : speed > .15f ? 1 : 0);
            if (hovering) transform.localRotation = restRotation * Quaternion.Euler(Mathf.Sin(Time.time * 2.3f) * 4, 0, Mathf.Sin(Time.time * 1.7f) * 5);
        }
        if (!graph.IsValid()) return;
        for (int i = 0; i < players.Length; i++)
        {
            float weight = Mathf.MoveTowards(mixer.GetInputWeight(i), i == state ? 1 : 0, Time.deltaTime * 12);
            mixer.SetInputWeight(i, weight);
            double time = players[i].GetTime();
            if (clips[i].length > 0 && time > clips[i].length)
                players[i].SetTime(i <= 1 || i == 2 ? time % clips[i].length : clips[i].length);
        }
    }
    private void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }
}
