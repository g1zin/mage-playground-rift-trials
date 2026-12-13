using UnityEngine;

public readonly struct FireDamage
{
    public readonly float Amount, BurnPerSecond, BurnDuration;
    public readonly Transform Source;
    public FireDamage(float amount, float burnPerSecond = 0f, float burnDuration = 0f, Transform source = null)
    { Amount = amount; BurnPerSecond = burnPerSecond; BurnDuration = burnDuration; Source = source; }
}

public interface IFireDamageReceiver { void ReceiveFireDamage(FireDamage damage); }
