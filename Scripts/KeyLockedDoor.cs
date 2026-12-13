using UnityEngine;

[RequireComponent(typeof(SimpleDoor))]
[DisallowMultipleComponent]
public sealed class KeyLockedDoor : MonoBehaviour, IInteractable
{
    [SerializeField] private PlayerCarry player;
    private SimpleDoor door;
    private void Awake() => door = GetComponent<SimpleDoor>();
    public bool CanInteract => isActiveAndEnabled && player != null && player.HasRedKey &&
        door != null && door.isActiveAndEnabled && !door.IsMoving && !door.IsOpen;
    public void Interact() { if (CanInteract) door.Open(); }
}
