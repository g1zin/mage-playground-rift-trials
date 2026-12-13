using UnityEngine;

[DefaultExecutionOrder(-50)]
[DisallowMultipleComponent]
public sealed class SimpleDoor : MonoBehaviour
{
    [SerializeField, Tooltip("Door travel relative to its closed local position.")]
    private Vector3 openOffset = new Vector3(0f, 3.5f, 0f);
    [SerializeField, Min(2f), Tooltip("Seconds for each opening or closing movement. Minimum two seconds.")]
    private float movementDuration = 2f;

    private Vector3 closedPosition;
    private Vector3 movementStart;
    private Vector3 movementEnd;
    private float elapsed;
    private bool opening;
    private bool requestedOpen;

    public bool IsOpen { get; private set; }
    public bool IsMoving { get; private set; }

    private void Awake()
    {
        closedPosition = transform.localPosition;
    }

    public void Toggle()
    {
        if (IsMoving || !isActiveAndEnabled)
            return;

        SetOpen(!IsOpen);
    }

    public void Open() => SetOpen(true);
    public void Close() => SetOpen(false);

    private void SetOpen(bool value)
    {
        if (!isActiveAndEnabled) return;
        requestedOpen = value;
        if (IsMoving || IsOpen == value) return;
        opening = value;
        movementStart = transform.localPosition;
        movementEnd = opening ? closedPosition + openOffset : closedPosition;
        elapsed = 0f;
        IsMoving = true;
    }

    private void Update()
    {
        if (!IsMoving)
            return;

        elapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(elapsed / Mathf.Max(2f, movementDuration));
        transform.localPosition = Vector3.Lerp(movementStart, movementEnd,
            Mathf.SmoothStep(0f, 1f, progress));
        // Keep the solid collider aligned with the visible moving door.
        Physics.SyncTransforms();

        if (progress >= 1f)
        {
            IsOpen = opening;
            IsMoving = false;
            if (requestedOpen != IsOpen) SetOpen(requestedOpen);
        }
    }

    private void OnValidate()
    {
        movementDuration = Mathf.Max(2f, movementDuration);
    }
}
