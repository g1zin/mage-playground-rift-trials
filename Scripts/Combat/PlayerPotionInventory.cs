using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerCombatHealth))]
public sealed class PlayerPotionInventory : MonoBehaviour
{
    [SerializeField] private GameObject healthPotionModel;
    [SerializeField, Range(0, 1)] private float enemyDropChance = .35f;
    private PlayerCombatHealth health;
    private InputAction useAction;
    public int HealthPotions { get; private set; }
    public const int Healing = 2;
    public const int MaximumGroundDrops = 64;
    private readonly List<HealthPotionPickup> groundDrops = new List<HealthPotionPickup>();
    public InputAction UseAction => useAction;
    public GameObject HealthPotionModel => healthPotionModel;
    public bool CanUse => isActiveAndEnabled && HealthPotions > 0 && health != null &&
        !health.IsDead && health.RemainingHits < health.MaximumHits && !PlayerPauseMenu.BlocksGameplay && Time.timeScale > 0f;

    private void Awake()
    {
        health = GetComponent<PlayerCombatHealth>();
        useAction = new InputAction("Health potion", InputActionType.Button, "<Keyboard>/h");
    }
    private void OnEnable() => useAction?.Enable();
    private void OnDisable() => useAction?.Disable();
    private void OnDestroy() => useAction?.Dispose();
    private void Update() { if (useAction.WasPressedThisFrame()) TryUseHealthPotion(); }
    public bool TryUseHealthPotion()
    {
        if (!CanUse || !health.TryHeal(Healing)) return false;
        HealthPotions--;
        MageAudio.Play(MageSound.PotionDrink, transform.position, MageAudioLane.Feedback);
        if(MageVfxResources.IsGameplay(gameObject.scene))
            MageCombatVfx.Spawn(transform.position+Vector3.up*.8f,new Color(.25f,1,.48f),.65f,.7f,8,true,transform);
        return true;
    }
    public bool TryCollect()
    {
        if (!isActiveAndEnabled || health == null || health.IsDead || PlayerPauseMenu.BlocksGameplay ||
            Time.timeScale <= 0f || HealthPotions == int.MaxValue) return false;
        HealthPotions++; return true;
    }
    internal void RestoreRun(int count) => HealthPotions = Math.Max(0, count);

    public HealthPotionPickup DropFrom(EnemyHealth enemy)
    {
        if (enemy == null || !enemy.IsDead || enemy.gameObject.scene != gameObject.scene || health.IsDead ||
            healthPotionModel == null || !isActiveAndEnabled || (!enemy.IsBoss && UnityEngine.Random.value >= enemyDropChance)) return null;
        // Endless runs must not retain an unlimited number of abandoned six-renderer bottles.
        groundDrops.RemoveAll(drop => drop == null || drop.Collected);
        if (groundDrops.Count >= MaximumGroundDrops)
        {
            var oldest = groundDrops[0]; groundDrops.RemoveAt(0);
            oldest.gameObject.SetActive(false); Destroy(oldest.gameObject);
        }
        Vector3 point = enemy.transform.position;
        // Ground the bottle even when its source was a flying enemy; ignore actor colliders.
        float highest = float.NegativeInfinity;
        foreach (var hit in Physics.RaycastAll(point + Vector3.up * 2, Vector3.down, 100, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<EnemyHealth>() != null || hit.collider.GetComponentInParent<PlayerCombatHealth>() != null) continue;
            if (hit.point.y > highest) highest = hit.point.y;
        }
        if (!float.IsNegativeInfinity(highest)) point.y = highest;
        return RestoreGroundDrop(point);
    }
    internal HealthPotionPickup RestoreGroundDrop(Vector3 point)
    {
        if (healthPotionModel == null) return null;
        var root = new GameObject("Health potion drop");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, gameObject.scene);
        root.transform.position = point;
        var visual = Instantiate(healthPotionModel, root.transform);
        visual.transform.localPosition = Vector3.up * .35f;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one * 2;
        foreach (var shape in visual.GetComponentsInChildren<Collider>()) shape.enabled = false;
        var pickup = root.AddComponent<HealthPotionPickup>();
        pickup.Bind(this, visual.transform);
        groundDrops.Add(pickup);
        return pickup;
    }
}
