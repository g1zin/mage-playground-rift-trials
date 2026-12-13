using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
[DisallowMultipleComponent]
public sealed class StonePressurePlate : MonoBehaviour
{
    [SerializeField] private SimpleDoor door;
    public bool IsPressed { get; private set; }
    private BoxCollider shape;
    private void Awake() => shape = GetComponent<BoxCollider>();

    private void FixedUpdate() => CheckWeight();
    private void OnCollisionEnter(Collision collision) => CheckWeight();
    private void CheckWeight()
    {
        Bounds bounds = shape.bounds;
        bool pressed = false;
        Vector3 centre = new Vector3(bounds.center.x, bounds.max.y + 0.05f, bounds.center.z);
        foreach (Collider hit in Physics.OverlapBox(centre,
            new Vector3(bounds.extents.x, 0.1f, bounds.extents.z), Quaternion.identity,
            ~0, QueryTriggerInteraction.Ignore))
        {
            CarryStone stone = hit.GetComponent<CarryStone>();
            if (stone != null && stone.ActivatesPlate && !stone.IsHeld &&
                hit.bounds.min.y <= bounds.max.y + 0.08f && hit.bounds.min.y >= bounds.max.y - 0.08f)
                pressed = true;
        }
        IsPressed = pressed;
        if (door != null && door.isActiveAndEnabled)
        {
            if (pressed) door.Open(); else door.Close();
        }
    }
}
