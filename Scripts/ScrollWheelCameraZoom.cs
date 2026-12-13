using UnityEngine;
using UnityEngine.InputSystem;

// Runs after the existing orbit camera follows, and before spell aiming.
[DefaultExecutionOrder(5)]
[RequireComponent(typeof(ThirdPersonOrbitCamera))]
[DisallowMultipleComponent]
public sealed class ScrollWheelCameraZoom : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField, Tooltip("Matches the existing orbit pivot, without changing that camera component.")]
    private Vector3 pivotOffset = new Vector3(0f, 0.5f, 0f);
    [SerializeField, Min(0.1f)] private float minimumDistance = 1.5f;
    [SerializeField, Min(0.1f)] private float maximumDistance = 8f;
    [SerializeField, Min(0f)] private float metresPerNotch = 0.75f;
    [SerializeField, Min(0.001f)] private float smoothTime = 0.05f;

    [Header("Aiming View")]
    [SerializeField, Tooltip("Camera-yaw-relative offset from the existing pivot, in metres.")]
    private Vector3 shoulderOffset = new Vector3(0.7f, 0.3f, 0f);
    [SerializeField, Range(30f, 100f)] private float fieldOfView = 65f;
    [SerializeField, Min(0.01f)] private float collisionRadius = 0.35f;
    [SerializeField] private LayerMask obstructionLayers = ~0;

    private ThirdPersonOrbitCamera orbit;
    private Camera viewCamera;
    private float originalFieldOfView;
    private float originalDistance;
    private float targetDistance;
    private float currentDistance;
    private float zoomVelocity;
    private bool initialized;

    private void Start()
    {
        orbit = GetComponent<ThirdPersonOrbitCamera>();
        viewCamera = GetComponent<Camera>();
        originalFieldOfView = viewCamera.fieldOfView;
        if (player == null)
        {
            Debug.LogError("Assign the Player to Scroll Wheel Camera Zoom.", this);
            enabled = false;
            return;
        }
        originalDistance = Vector3.Distance(transform.position, player.position + pivotOffset);
        targetDistance = currentDistance = Mathf.Clamp(originalDistance, minimumDistance, maximumDistance);
        initialized = true;
    }

    private void Update()
    {
        if (!initialized || !Application.isFocused || Cursor.lockState != CursorLockMode.Locked ||
            Mouse.current == null || Time.deltaTime <= 0f) return;
        ApplyScroll(Mouse.current.scroll.ReadValue().y);
    }

    private void ApplyScroll(float scroll)
    {
        // This project uses normalized wheel deltas. Account for native Windows
        // units only if that setting is explicitly changed in another project.
        if (InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange &&
            (Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.WindowsPlayer))
            scroll /= 120f;
        targetDistance = Mathf.Clamp(targetDistance - scroll * metresPerNotch, minimumDistance, maximumDistance);
    }

    private void LateUpdate()
    {
        if (!initialized || !orbit.isActiveAndEnabled) return;
        currentDistance = Mathf.SmoothDamp(currentDistance, targetDistance, ref zoomVelocity,
            smoothTime, Mathf.Infinity, Time.deltaTime);
        RefreshAfterTeleport();
    }

    public void RefreshAfterTeleport()
    {
        if (!isActiveAndEnabled || !initialized || !orbit.isActiveAndEnabled) return;
        Vector3 pivot = player.position + pivotOffset;
        Quaternion yaw = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        Vector3 desired = pivot + yaw * shoulderOffset - transform.forward * currentDistance;
        Vector3 displacement = desired - pivot;
        float distance = displacement.magnitude;
        float clearDistance = distance;
        foreach (RaycastHit hit in Physics.SphereCastAll(pivot, collisionRadius,
            displacement.normalized, distance, obstructionLayers, QueryTriggerInteraction.Ignore))
            if (FireProjectile.IsSolidTarget(hit.collider, player))
                clearDistance = Mathf.Min(clearDistance, Mathf.Max(0f, hit.distance - 0.05f));
        transform.position = pivot + displacement.normalized * clearDistance;
        viewCamera.fieldOfView = fieldOfView;
    }

    private void OnDisable()
    {
        if (initialized) viewCamera.fieldOfView = originalFieldOfView;
        zoomVelocity = 0f;
    }

    private void OnValidate()
    {
        minimumDistance = Mathf.Max(0.1f, minimumDistance);
        maximumDistance = Mathf.Max(minimumDistance, maximumDistance);
        metresPerNotch = Mathf.Max(0f, metresPerNotch);
        smoothTime = Mathf.Max(0.001f, smoothTime);
        fieldOfView = Mathf.Clamp(fieldOfView, 30f, 100f);
        collisionRadius = Mathf.Max(0.01f, collisionRadius);
    }
}
