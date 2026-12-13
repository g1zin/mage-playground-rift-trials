using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public sealed class BlastPushable : MonoBehaviour
{
    public void Push(Vector3 origin, float radius)
    {
        Rigidbody body = GetComponent<Rigidbody>();
        CarryStone stone = GetComponent<CarryStone>();
        if (body.isKinematic || (stone != null && stone.IsHeld)) return;
        // VelocityChange keeps heavy puzzle stones movable with a modest, bounded impulse.
        body.AddExplosionForce(2f, origin, radius, 0.15f, ForceMode.VelocityChange);
    }
}
