using UnityEngine;
using UnityEngine.InputSystem;

// Bindings belong to positions on the bar, while cooldowns stay with their skills.
// Runtime opt-in from PlayerRunSession keeps study scenes on their authored inputs.
[DisallowMultipleComponent]
public sealed class PlayerSlotHotkeys : MonoBehaviour
{
    public InputAction Primary { get; private set; }
    public InputAction Secondary { get; private set; }
    public InputAction Context { get; private set; }
    public InputAction Shield { get; private set; }
    public InputAction Blink { get; private set; }
    readonly InputAction[] common = new InputAction[PlayerAbilityLoadout.CommonSlotCount];
    InputAction unequipped;
    PlayerAbilityLoadout loadout;
    public InputAction Common(int slot) => slot >= 0 && slot < common.Length ? common[slot] : unequipped;

    void Awake()
    {
        loadout = GetComponent<PlayerAbilityLoadout>();
        Primary = new InputAction("Primary attack", InputActionType.Button, "<Mouse>/leftButton");
        Secondary = new InputAction("Secondary basic attack", InputActionType.Button, "<Mouse>/rightButton");
        Context = new InputAction("Guard / cancel with two basics", InputActionType.Button, "<Mouse>/middleButton");
        Shield = new InputAction("Dedicated magic shield", InputActionType.Button, "<Keyboard>/r");
        Blink = new InputAction("Dedicated spectral step", InputActionType.Button, "<Keyboard>/e");
        for (int i = 0; i < common.Length; i++)
            common[i] = new InputAction("Ability slot " + (i + 1), InputActionType.Button, "<Keyboard>/" + (i + 1));
        unequipped = new InputAction("Unequipped ability", InputActionType.Button);
    }
    void OnEnable()
    {
        Primary?.Enable();
        Secondary?.Enable(); Context?.Enable();
        Shield?.Enable(); Blink?.Enable();
        foreach (var action in common) action?.Enable();
    }
    void OnDisable()
    {
        Primary?.Disable();
        Secondary?.Disable(); Context?.Disable();
        Shield?.Disable(); Blink?.Disable();
        foreach (var action in common) action?.Disable();
        unequipped?.Disable();
    }
    void OnDestroy()
    {
        Primary?.Dispose();
        Secondary?.Dispose(); Context?.Dispose();
        Shield?.Dispose(); Blink?.Dispose();
        foreach (var action in common) action?.Dispose();
        unequipped?.Dispose();
    }
    public InputAction ForSkill(string id)
    {
        if (!isActiveAndEnabled || loadout == null || string.IsNullOrEmpty(id)) return unequipped;
        if (PlayerAbilityLoadout.IsDefensive(id))
            return id == SkillProgressionDefinition.Shield ? Shield : Blink;
        if (loadout.Primary == id) return Primary;
        if (loadout.HasSecondary && loadout.Secondary == id) return Secondary;
        int slot = loadout.CommonSlot(id);
        return slot < 0 ? unequipped : common[slot];
    }
    public static InputAction Resolve(GameObject player, string id, InputAction legacy) =>
        player.TryGetComponent<PlayerSlotHotkeys>(out var slots) ? slots.ForSkill(id) : legacy;

    // Keep authored study controls and the legacy context button until a second basic is equipped.
    public static bool UsesAlternateContext(GameObject player) => player.TryGetComponent<PlayerSlotHotkeys>(out var slots) &&
        (slots.loadout?.HasSecondary == true || player.GetComponent<PlayerPauseMenu>()?.UsesRightMouseForAnotherSlot == true);
    static InputAction ContextFor(GameObject player) =>
        UsesAlternateContext(player) ? player.GetComponent<PlayerSlotHotkeys>().Context : null;
    public static bool CancelPressed(GameObject player) => ContextFor(player) is InputAction action ?
        action.WasPressedThisFrame() : Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
    public static bool GuardHeld(GameObject player) => ContextFor(player) is InputAction action ?
        action.IsPressed() : Mouse.current != null && Mouse.current.rightButton.isPressed;
    public static string ContextLabel(GameObject player) => ContextFor(player) is InputAction action ?
        PlayerPauseMenu.BindingLabel(action, "MMB") : "RMB";
}
