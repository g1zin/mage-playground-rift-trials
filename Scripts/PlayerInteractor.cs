using UnityEngine;
using UnityEngine.InputSystem;

// Refresh after movement and after the existing fall restart's LateUpdate.
[DefaultExecutionOrder(10)]
[DisallowMultipleComponent]
public sealed class PlayerInteractor : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private InputActionReference interactAction;
    [SerializeField] private PlayerCarry carry;

    [Header("Detection")]
    [SerializeField, Min(0.01f)] private float interactionRange = 2f;
    [SerializeField] private Vector3 detectionOriginOffset = new Vector3(0f, 0.5f, 0f);
    [SerializeField] private LayerMask interactableLayers = ~0;
    [SerializeField] private LayerMask obstructionLayers = ~0;

    [Header("Placeholder Feedback")]
    [SerializeField] private string promptText = "Press F";

    private MonoBehaviour target;
    private GUIStyle promptStyle;
    public event System.Action InteractionRequested;

    public bool HasTarget => target != null && target.isActiveAndEnabled &&
        ((IInteractable)target).CanInteract;
    public string InteractionLabel => !HasTarget ? null : target is AccessKey ? RiftText.Get("gameplay.collect_red_key") :
        target is SkillScrollPickup scroll ? scroll.InteractionLabel :
        target is EpicStaffPickup staff ? staff.InteractionLabel :
        target is ExplorationSpawnPortal portal ? portal.InteractionLabel :
        target is MageNarrativeFragment record ? record.InteractionLabel :
        target is CarryStone ? RiftText.Get("gameplay.pick_up_stone") : target is KeyLockedDoor ? RiftText.Get("gameplay.unlock_door") :
        target is InteractableButton ? RiftText.Get("gameplay.activate_switch") : RiftText.Get("gameplay.interact");

    private void Awake()
    {
        if (interactAction == null || interactAction.action == null)
        {
            Debug.LogError("Assign an Interact input action to the Player Interactor.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        if (PlayerPauseMenu.BlocksGameplay) return;
        RefreshTarget();
        // The project-wide asset owns enable/disable lifetime. Press detection is
        // immediate even when the shared action has a Hold interaction configured.
        if (interactAction.action.WasPressedThisFrame())
        {
            InteractionRequested?.Invoke();
            if (HasTarget) ((IInteractable)target).Interact();
            else if (carry != null) carry.DropHeld();
            RefreshTarget();
        }
    }

    private void LateUpdate()
    {
        RefreshTarget();
    }

    private void OnDisable()
    {
        target = null;
    }

    private void RefreshTarget()
    {
        Vector3 origin = transform.position + detectionOriginOffset;
        target = null;
        float nearestDistance = float.PositiveInfinity;
        Collider[] nearby = Physics.OverlapSphere(origin, interactionRange,
            interactableLayers, QueryTriggerInteraction.Collide);

        foreach (Collider candidateCollider in nearby)
        {
            if (candidateCollider.transform.IsChildOf(transform))
                continue;

            foreach (MonoBehaviour candidate in candidateCollider.GetComponentsInParent<MonoBehaviour>())
            {
                if (!(candidate is IInteractable interactable))
                    continue;

                float distance = (candidateCollider.ClosestPoint(origin) - origin).sqrMagnitude;
                if (candidate.isActiveAndEnabled && interactable.CanInteract &&
                    distance < nearestDistance && IsVisible(origin, candidateCollider, candidate))
                {
                    // Several colliders on one object still select one component
                    // and produce only one Interact call for a press.
                    target = candidate;
                    nearestDistance = distance;
                }
                break;
            }
        }
    }

    private bool IsVisible(Vector3 origin, Collider candidateCollider, MonoBehaviour candidate)
    {
        Vector3 direction = candidateCollider.bounds.center - origin;
        if (direction.sqrMagnitude < 0.0001f)
            return true;

        foreach (RaycastHit hit in Physics.RaycastAll(origin, direction.normalized,
            direction.magnitude, obstructionLayers, QueryTriggerInteraction.Ignore))
        {
            if (!hit.collider.transform.IsChildOf(transform) &&
                !hit.collider.transform.IsChildOf(candidate.transform))
                return false;
        }
        return true;
    }


    private void OnValidate()
    {
        interactionRange = Mathf.Max(0.01f, interactionRange);
    }
}
