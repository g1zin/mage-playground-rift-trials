using UnityEngine;

public sealed class CombatBillboard : MonoBehaviour
{
    private Camera viewingCamera;
    private void LateUpdate()
    {
        if (viewingCamera == null) viewingCamera = Camera.main;
        if (viewingCamera != null) transform.rotation = viewingCamera.transform.rotation;
    }
}
