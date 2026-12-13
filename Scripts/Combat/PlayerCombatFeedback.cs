using UnityEngine;

public enum CombatFeedbackKind { Hit, ChargedHit, Shield, Frozen, Blocked }

[DisallowMultipleComponent]
public sealed class PlayerCombatFeedback : MonoBehaviour
{
    public CombatFeedbackKind Kind { get; private set; }
    public float VisibleUntil { get; private set; }
    public bool IsVisible => Time.time < VisibleUntil;
    public static void Report(Transform source, CombatFeedbackKind kind)
    {
        if (source == null) return;
        var feedback = source.GetComponentInParent<PlayerCombatFeedback>();
        if (feedback == null) return;
        // Keep a stronger confirmation visible through the remaining volley hits.
        if (feedback.IsVisible && feedback.Kind == CombatFeedbackKind.Frozen && kind == CombatFeedbackKind.Hit) return;
        feedback.Kind = kind;
        feedback.VisibleUntil = Time.time + (kind == CombatFeedbackKind.Blocked ? 0.65f : 0.35f);
    }
}
