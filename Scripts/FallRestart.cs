using UnityEngine;

[DisallowMultipleComponent]
public sealed class FallRestart : MonoBehaviour
{
    [SerializeField] private ThirdPersonPlayerController player;
    [SerializeField] private ThirdPersonOrbitCamera orbitCamera;
    [SerializeField] private MovingJumpPlatform movingPlatform;
    [SerializeField, Tooltip("Restart at the original level spawn when the player centre falls below this world Y.")]
    private float restartBelowY = -8f;

    private CharacterController characterController;
    private Vector3 playerStartPosition;
    private Quaternion playerStartRotation;
    private Vector3 cameraStartPosition;
    private Quaternion cameraStartRotation;

    private void Awake()
    {
        if (player == null || orbitCamera == null || movingPlatform == null)
        {
            Debug.LogError("Assign the player, orbit camera, and moving platform to Fall Restart.", this);
            enabled = false;
            return;
        }

        characterController = player.GetComponent<CharacterController>();
        playerStartPosition = player.transform.position;
        playerStartRotation = player.transform.rotation;
        cameraStartPosition = orbitCamera.transform.position;
        cameraStartRotation = orbitCamera.transform.rotation;
    }

    private void LateUpdate()
    {
        if (player.transform.position.y < restartBelowY)
            RestartAtSpawn();
    }

    private void RestartAtSpawn()
    {
        bool playerWasEnabled = player.enabled;
        bool controllerWasEnabled = characterController.enabled;
        bool cameraWasEnabled = orbitCamera.enabled;

        // The existing controller's OnDisable resets its vertical and rotation velocities.
        player.enabled = false;
        characterController.enabled = false;
        orbitCamera.enabled = false;
        movingPlatform.ResetMotion();

        player.transform.SetPositionAndRotation(playerStartPosition, playerStartRotation);
        orbitCamera.transform.SetPositionAndRotation(cameraStartPosition, cameraStartRotation);

        characterController.enabled = controllerWasEnabled;
        player.enabled = playerWasEnabled;
        // OnEnable reads the restored camera angles and restores gameplay cursor capture.
        orbitCamera.enabled = cameraWasEnabled;
        Physics.SyncTransforms();
    }
}
