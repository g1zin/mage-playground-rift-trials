using UnityEngine;
using UnityEngine.InputSystem;

// Apply orbit input before the player reads camera yaw, then follow after the player moves.
[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(Camera))]
[DisallowMultipleComponent]
public sealed class ThirdPersonOrbitCamera : MonoBehaviour
{
    public enum CameraFollowStyle { Manual = 0, HorizontalWhenMoving = 1 }

    [Header("References")]
    [SerializeField] private Transform target;
    [SerializeField] private InputActionReference lookAction;

    [Header("Orbit")]
    [SerializeField, Tooltip("World-space offset from the player's capsule centre; 0.5 puts the pivot about 1.5 metres above ground.")]
    private Vector3 targetOffset = new Vector3(0f, 0.5f, 0f);
    [SerializeField, Min(0.1f)] private float distance = 4f;
    [SerializeField, Tooltip("Opt-in clearance for enclosed combat arenas; keeps tall cover out of the camera.")]
    private bool avoidEnvironmentObstacles;
    private RaycastHit[] clearanceHits;
    [SerializeField, Min(0f), Tooltip("Degrees per pixel of mouse movement.")]
    private float mouseSensitivity = 0.15f;
    [SerializeField, Min(0f), Tooltip("Degrees per second for the existing gamepad/joystick look bindings.")]
    private float stickSensitivity = 180f;
    [SerializeField, Range(-89f, 89f)] private float minimumPitch = -30f;
    [SerializeField, Range(-89f, 89f)] private float maximumPitch = 70f;
    [SerializeField] private bool invertY;

    [Header("Cursor")]
    [SerializeField] private bool lockCursorOnEnable = true;

    private float yaw;
    private float pitch;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    [Header("Movement recentering")]
    [SerializeField, Tooltip("Manual keeps the player's chosen view while following position. Horizontal When Moving can turn behind the player, but never changes pitch.")]
    private CameraFollowStyle followStyle = CameraFollowStyle.Manual;
    [SerializeField, Min(0f)] private float recenterDelay = .35f;
    [SerializeField, Min(.01f)] private float recenterSmoothTime = .4f;
    // Retain legacy scene data; movement no longer overrides the player's pitch.
    [SerializeField, HideInInspector] private float movementPitch = 15f;
    private ThirdPersonPlayerController movement;
    private float recenterElapsed, yawVelocity;
    public bool HasLookInput { get; private set; }

    private void Awake()
    {
        if (target == null || lookAction == null || lookAction.action == null)
        {
            Debug.LogError("Assign a player target and Look input action to the orbit camera.", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        yaw = transform.eulerAngles.y;
        pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, transform.eulerAngles.x), minimumPitch, maximumPitch);
        if (lockCursorOnEnable)
            SetCursorCaptured(true);
    }

    private void Start()
    {
        FollowTarget();
    }

    private void Update()
    {
        HasLookInput = false;
        if (PlayerPauseMenu.BlocksGameplay) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            SetCursorCaptured(false);
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                SetCursorCaptured(true);
            return;
        }

        Vector2 look = lookAction.action.ReadValue<Vector2>();
        HasLookInput = look.sqrMagnitude > .0001f;
        if (HasLookInput) { recenterElapsed = 0f; yawVelocity = 0f; }
        // Pointer delta is already a per-frame displacement; sticks represent a continuous rate.
        bool pointerInput = lookAction.action.activeControl?.device is Pointer;
        float sensitivity = pointerInput ? mouseSensitivity : stickSensitivity * Time.deltaTime;
        yaw = Mathf.Repeat(yaw + look.x * sensitivity, 360f);
        pitch = Mathf.Clamp(pitch + look.y * sensitivity * (invertY ? 1f : -1f),
            minimumPitch, maximumPitch);
        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    private void LateUpdate()
    {
        if (movement == null && target != null) movement = target.GetComponentInParent<ThirdPersonPlayerController>();
        Recenter(movement != null && movement.HasMovementInput, Time.deltaTime);
        FollowTarget();
    }

    private void Recenter(bool moving, float dt)
    {
        if (followStyle != CameraFollowStyle.HorizontalWhenMoving || dt <= 0f || !moving || HasLookInput || movement != null && movement.IsAiming ||
            PlayerPauseMenu.BlocksGameplay || Cursor.lockState != CursorLockMode.Locked)
        { recenterElapsed = 0f; yawVelocity = 0f; return; }
        recenterElapsed += dt;
        if (recenterElapsed < recenterDelay || target == null) return;
        var facing = movement != null ? movement.transform : target;
        yaw = Mathf.SmoothDampAngle(yaw, facing.eulerAngles.y, ref yawVelocity, recenterSmoothTime, Mathf.Infinity, dt);
    }

    private void FollowTarget()
    {
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = target.position + targetOffset;
        Vector3 backward=rotation*Vector3.back;
        float followDistance=distance;
        if(avoidEnvironmentObstacles)
        {
            if(clearanceHits==null)clearanceHits=new RaycastHit[16];
            int count;
            while((count=Physics.SphereCastNonAlloc(pivot,.22f,backward,clearanceHits,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))==clearanceHits.Length)
                System.Array.Resize(ref clearanceHits,clearanceHits.Length*2);
            for(int i=0;i<count;i++)
            {
                var hit=clearanceHits[i];
                if(!CombatPhysics.IsSolid(hit.collider,target)||hit.collider.GetComponentInParent<PlayerCombatHealth>()!=null||hit.collider.GetComponentInParent<EnemyHealth>()!=null)continue;
                followDistance=Mathf.Min(followDistance,Mathf.Max(.15f,hit.distance-.06f));
            }
        }
        transform.SetPositionAndRotation(pivot + backward * followDistance, rotation);
    }
    public void RefreshAfterTeleport() { if (isActiveAndEnabled) FollowTarget(); }

    private static void SetCursorCaptured(bool captured)
    {
        Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !captured;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
            SetCursorCaptured(false);
    }

    private void OnDisable()
    {
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
    }

    private void OnValidate()
    {
        distance = Mathf.Max(0.1f, distance);
        mouseSensitivity = Mathf.Max(0f, mouseSensitivity);
        stickSensitivity = Mathf.Max(0f, stickSensitivity);
        minimumPitch = Mathf.Clamp(minimumPitch, -89f, 89f);
        maximumPitch = Mathf.Clamp(maximumPitch, minimumPitch, 89f);
    }
}
