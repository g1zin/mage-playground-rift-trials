using UnityEngine;

public enum SummonHitType { Normal, Mine, Explosion }

[RequireComponent(typeof(BoxCollider))]
public sealed class SummonedStoneWall : MonoBehaviour
{
    public static readonly Vector3 Size = new Vector3(3.4f, 2.3f, 0.55f);
    [SerializeField] private GameObject cracks;
    private BoxCollider shape;
    private float expiresAt;
    public Transform Owner { get; private set; }
    public int RemainingHits { get; private set; }
    public bool IsAlive => isActiveAndEnabled && RemainingHits > 0;
    public Vector3 DamagePoint => transform.TransformPoint(Vector3.up * 1.15f);
    public Bounds Bounds => Shape.bounds;
    private BoxCollider Shape => shape != null ? shape : shape = GetComponent<BoxCollider>();

    public void Summon(Transform owner, Vector3 point, Quaternion rotation, float duration, int protectionHits = 2)
    {
        Owner = owner;
        transform.SetPositionAndRotation(point, rotation);
        RemainingHits = protectionHits;
        expiresAt = Time.time + duration;
        Shape.enabled = true;
        if (cracks != null) cracks.SetActive(false);
        gameObject.SetActive(true);
        ApprovedMagicVisual.Attach("StoneWall", transform);
        Physics.SyncTransforms();
    }

    public void ReceiveHit(SummonHitType type)
    {
        if (!IsAlive) return;
        RemainingHits = Mathf.Max(0, RemainingHits - (type == SummonHitType.Normal ? 1 : 2));
        if (RemainingHits > 0)
        {
            if (cracks != null) cracks.SetActive(true);
            CombatBurst.Spawn(DamagePoint, new Color(0.7f,0.63f,0.46f), 0.3f,0.15f,3);
        }
        else
        {
            CombatBurst.Spawn(DamagePoint, new Color(0.65f,0.58f,0.4f), 1.2f,0.3f,6);
            Despawn();
        }
    }

    public void Despawn()
    {
        RemainingHits = 0;
        Shape.enabled = false;
        gameObject.SetActive(false);
    }

    private void Update() { if (Time.time >= expiresAt) Despawn(); }
}
