using UnityEngine;

[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(BoxCollider))]
[DisallowMultipleComponent]
public sealed class MovingJumpPlatform : MonoBehaviour
{
    [Header("Motion")]
    [SerializeField, Min(0f), Tooltip("Distance from the centre to each end of travel, in metres.")]
    private float travelAmplitude = 6f;
    [SerializeField, Min(0.1f), Tooltip("Seconds for one complete out-and-back cycle.")]
    private float cycleDuration = 30f;
    [SerializeField] private Vector3 localTravelAxis = Vector3.right;

    [Header("Rider")]
    [SerializeField] private CharacterController playerController;

    private Vector3 centreLocalPosition;
    private BoxCollider platformCollider;
    private float elapsed;

    private void Awake()
    {
        centreLocalPosition = transform.localPosition;
        platformCollider = GetComponent<BoxCollider>();
    }

    private void Update()
    {
        if (Time.deltaTime <= 0f)
            return;

        bool carryingPlayer = IsPlayerStandingOnPlatform();
        Vector3 previousPosition = transform.position;
        elapsed += Time.deltaTime;
        float offset = Mathf.Sin(elapsed * 2f * Mathf.PI / cycleDuration) * travelAmplitude;
        transform.localPosition = centreLocalPosition + localTravelAxis.normalized * offset;

        // The controller moves in Update, so make the collider's new pose available now.
        Physics.SyncTransforms();
        if (carryingPlayer)
        {
            // A small downward move keeps grounded contact available for the player's jump check.
            playerController.Move(transform.position - previousPosition + Vector3.down * 0.02f);
        }
    }

    private bool IsPlayerStandingOnPlatform()
    {
        if (playerController == null || !playerController.enabled || !playerController.isGrounded)
            return false;

        Bounds bounds = playerController.bounds;
        Vector3 feet = new Vector3(bounds.center.x, bounds.min.y + 0.15f, bounds.center.z);
        return Physics.Raycast(feet, Vector3.down, out RaycastHit hit, 0.35f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider == platformCollider;
    }

    public void ResetMotion()
    {
        elapsed = 0f;
        transform.localPosition = centreLocalPosition;
        Physics.SyncTransforms();
    }

    private void OnValidate()
    {
        travelAmplitude = Mathf.Max(0f, travelAmplitude);
        cycleDuration = Mathf.Max(0.1f, cycleDuration);
        if (localTravelAxis.sqrMagnitude < 0.0001f)
            localTravelAxis = Vector3.right;
    }
}
