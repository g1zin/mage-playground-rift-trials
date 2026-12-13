using UnityEngine;

public sealed class FusionShieldSurface : MonoBehaviour
{
    public GameplayFusionEffect effect;
    public bool CanBlock(Vector3 direction)=>effect!=null&&effect.CanBlock&&Vector3.Dot(direction,transform.forward)<-.05f;
    public bool TryBlock(Vector3 direction,Vector3 point,Transform shooter)=>CanBlock(direction)&&effect.Block(point,shooter);
}
