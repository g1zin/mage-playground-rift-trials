using UnityEngine;

[DefaultExecutionOrder(20)]
[DisallowMultipleComponent]
public sealed class PlayerCarry : MonoBehaviour
{
    [SerializeField] private Vector3 stoneOffset = new Vector3(0f, 0.1f, 1.1f);
    [SerializeField] private Vector3 keyOffset = new Vector3(-0.65f, 0.4f, 0f);
    [SerializeField, Min(0.5f)] private float dropDistance = 1.5f;
    public bool HasRedKey { get; private set; }
    public bool HasStone => heldStone != null;
    private CarryStone heldStone;

    public void CollectKey(Transform key)
    {
        HasRedKey = true;
        Vector3 size = key.lossyScale;
        key.SetParent(transform, false);
        key.localPosition = keyOffset;
        key.localRotation = Quaternion.identity;
        key.localScale = size;
    }

    public void PickUp(CarryStone stone)
    {
        if (HasStone) return;
        heldStone = stone;
        stone.SetHeld(true);
        FollowStone();
    }

    public void DropHeld()
    {
        if (!HasStone) return;
        // Try forward, then either side. Never release a solid cube inside a wall.
        foreach (Vector3 direction in new[] { transform.forward, transform.right, -transform.right })
        {
            Vector3 position = transform.position + direction * dropDistance + Vector3.up * 0.15f;
            bool blocked = false;
            foreach (Collider hit in Physics.OverlapBox(position, heldStone.transform.lossyScale * 0.5f,
                Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform) && hit.gameObject != heldStone.gameObject)
                    blocked = true;
            if (blocked) continue;
            heldStone.transform.SetPositionAndRotation(position, Quaternion.identity);
            heldStone.SetHeld(false);
            heldStone = null;
            return;
        }
    }

    private void LateUpdate() => FollowStone();
    public void RefreshAfterTeleport() => FollowStone();
    private void FollowStone()
    {
        if (HasStone)
            heldStone.transform.SetPositionAndRotation(transform.TransformPoint(stoneOffset), transform.rotation);
    }

}
