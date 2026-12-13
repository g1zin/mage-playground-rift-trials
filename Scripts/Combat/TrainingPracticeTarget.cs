using UnityEngine;

// Stationary, indestructible target: no enemy health, AI, aggro or attacks.
public sealed class TrainingPracticeTarget : MonoBehaviour, IFireDamageReceiver
{
    [SerializeField] private TextMesh label;
    private float resetAt;
    string elementKey;
    public float LastDamage { get; private set; }
    private void Awake()
    {
        if (label != null && MageVfxResources.IsGameplay(gameObject.scene)) label.text = "";
    }
    public void ReceiveFireDamage(FireDamage damage) => Record(RiftText.Get("gameplay.fire"), damage.Amount);
    public void ReceiveIceDamage(float damage) => Record(RiftText.Get("gameplay.ice"), damage);
    public void ReceiveArcaneDamage(float damage) => Record(RiftText.Get("gameplay.arcane"), damage);
    private void Record(string element, float damage)
    {
        LastDamage = damage;
        elementKey=RiftText.SourceKey(element);
        if (label != null) label.text = element + "  " + damage.ToString("0.##",RiftText.Culture) + RiftText.Get("gameplay.damage");
        resetAt = Time.time + 4;
    }
    void OnEnable(){RiftText.Changed+=RefreshLanguage;}
    void OnDisable(){RiftText.Changed-=RefreshLanguage;}
    void RefreshLanguage()
    {
        if(label!=null&&Time.time<resetAt)label.text=RiftText.Resolve(elementKey)+"  "+LastDamage.ToString("0.##",RiftText.Culture)+RiftText.Get("gameplay.damage");
    }
    private void Update()
    {
        if (label != null && Time.time >= resetAt)
            label.text = MageVfxResources.IsGameplay(gameObject.scene) ? "" : RiftText.Get("gameplay.practice_target");
    }
}
