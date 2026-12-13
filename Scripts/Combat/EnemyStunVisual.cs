using UnityEngine;

// Two rotating broken rings above the head, reused for successive stuns.
public sealed class EnemyStunVisual : MonoBehaviour
{
    private EnemyControlStatus status;
    private Transform root;
    private readonly LineRenderer[] rings = new LineRenderer[2];
    public void Show(EnemyControlStatus source)
    {
        status = source;
        if (root == null)
        {
            root = new GameObject("Stun / orbiting rings").transform;
            root.SetParent(transform, false);
            float top = transform.position.y + 1.6f;
            foreach (var collider in GetComponentsInChildren<Collider>())
                if (!collider.isTrigger) top = Mathf.Max(top, collider.bounds.max.y);
            root.position = new Vector3(transform.position.x, top + 0.3f, transform.position.z);
            for (int i = 0; i < rings.Length; i++)
            {
                var line = rings[i] = CombatDesignVisuals.Line(root, new Color(1f, 0.84f, 0.2f), 0.035f);
                line.useWorldSpace = false;
                line.positionCount = 33;
                for (int j = 0; j < 33; j++)
                {
                    float angle = j / 32f * Mathf.PI * 1.75f;
                    line.SetPosition(j, new Vector3(Mathf.Cos(angle) * 0.38f, 0, Mathf.Sin(angle) * 0.38f));
                }
                line.transform.localPosition = Vector3.up * (i * 0.16f);
            }
        }
        root.gameObject.SetActive(true);
    }
    private void LateUpdate()
    {
        if (root == null) return;
        bool visible = status != null && status.IsStaggered && !status.IsFrozen &&
            GetComponent<EnemyHealth>()?.IsDead == false;
        root.gameObject.SetActive(visible);
        if (!visible) return;
        for (int i = 0; i < rings.Length; i++)
            rings[i].transform.localRotation = Quaternion.Euler(i == 0 ? 12 : -12, Time.time * (i == 0 ? 220 : -220), 0);
    }
    private void OnDisable() { if (root != null) root.gameObject.SetActive(false); }
}
