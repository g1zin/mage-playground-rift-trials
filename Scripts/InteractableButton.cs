using UnityEngine;

[DisallowMultipleComponent]
public sealed class InteractableButton : MonoBehaviour, IInteractable
{
    [SerializeField] private SimpleDoor door;

    public bool CanInteract => isActiveAndEnabled && door != null &&
        door.isActiveAndEnabled && !door.IsMoving;

    private void Awake()
    {
        if (door == null)
        {
            Debug.LogError("Assign a door to the Interactable Button.", this);
            enabled = false;
        }
    }

    public void Interact()
    {
        if (CanInteract)
            door.Toggle();
    }
}
