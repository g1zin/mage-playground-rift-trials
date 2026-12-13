using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
[DisallowMultipleComponent]
public sealed class CarryStone : MonoBehaviour, IInteractable
{
    [SerializeField] private PlayerCarry player;
    [SerializeField] private bool activatesPlate;
    [SerializeField] private float recoverBelowY = -8f;
    public bool ActivatesPlate => activatesPlate;
    public bool IsHeld { get; private set; }
    public bool CanInteract => isActiveAndEnabled && player != null && !IsHeld && !player.HasStone;
    private Rigidbody body;
    private BoxCollider shape;
    private Vector3 spawn;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        shape = GetComponent<BoxCollider>();
        spawn = transform.position;
    }
    public void Interact() { if (CanInteract) player.PickUp(this); }
    public void SetHeld(bool held)
    {
        IsHeld = held;
        if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
        body.isKinematic = held;
        shape.enabled = !held;
        if (!held) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; body.WakeUp(); }
        Physics.SyncTransforms();
    }
    private void Update()
    {
        if (!IsHeld && transform.position.y < recoverBelowY)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = spawn;
            body.rotation = Quaternion.identity;
            Physics.SyncTransforms();
        }
    }
}
