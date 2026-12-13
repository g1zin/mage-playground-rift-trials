using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class FireballTarget : MonoBehaviour, IProjectileHitReceiver
{
    [SerializeField, Min(1)] private int hitsRequired = 1;
    [SerializeField] private TextMesh hitLabel;

    private int remainingHits;
    private bool broken;
    private Camera viewingCamera;

    public int RemainingHits => remainingHits;

    private void Awake()
    {
        remainingHits = Mathf.Max(1, hitsRequired);
        viewingCamera = Camera.main;
        UpdateLabel(remainingHits);
    }

    public void ReceiveProjectileHit()
    {
        if (broken || !isActiveAndEnabled) return;
        remainingHits = Mathf.Max(0, remainingHits - 1);
        UpdateLabel(remainingHits);
        if (remainingHits != 0) return;

        broken = true;
        // Remove collision immediately, even though Destroy completes at frame end.
        foreach (Collider collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
        Destroy(gameObject);
    }

    private void LateUpdate()
    {
        if (hitLabel == null) return;
        if (viewingCamera == null) viewingCamera = Camera.main;
        if (viewingCamera != null) hitLabel.transform.rotation = viewingCamera.transform.rotation;
    }

    private void UpdateLabel(int count)
    {
        if (hitLabel != null) hitLabel.text = count + (count == 1 ? " hit left" : " hits left");
    }

    private void OnValidate()
    {
        hitsRequired = Mathf.Max(1, hitsRequired);
        if (!Application.isPlaying) UpdateLabel(hitsRequired);
    }
}
