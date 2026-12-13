using UnityEngine;

[DisallowMultipleComponent]
public sealed class AccessKey : MonoBehaviour, IInteractable
{
    [SerializeField] private PlayerCarry player;
    public bool CanInteract => isActiveAndEnabled && player != null && !player.HasRedKey;
    public void Interact()
    {
        if (!CanInteract) return;
        foreach (Collider shape in GetComponentsInChildren<Collider>()) shape.enabled = false;
        player.CollectKey(transform);
    }
}
