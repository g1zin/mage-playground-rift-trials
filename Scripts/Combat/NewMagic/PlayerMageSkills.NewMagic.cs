using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class PlayerMageSkills
{
    private readonly List<InputActionReference> newMagicInputs = new List<InputActionReference>();
    private InputActionAsset newMagicActionAsset;
    private void InstallNewMagicSlots()
    {
        if (!MageNewMagicContent.Supports(gameObject)) return;
        var result = new List<Slot>(slots);
        string[] keys = { "5", "6", "7", "8", "9", "0" };
        var additions = MageNewMagicContent.Skills;
        newMagicActionAsset = ScriptableObject.CreateInstance<InputActionAsset>();
        newMagicActionAsset.name = "Player new magic / runtime actions";
        var map = new InputActionMap("NewMagic"); newMagicActionAsset.AddActionMap(map);
        for (int i = 0; i < additions.Length; i++)
        {
            var definition = additions[i];
            if (result.Any(s => s.skill != null && s.skill.type == definition.type)) continue;
            var action = map.AddAction("NewMagic_" + definition.type, InputActionType.Button, "<Keyboard>/" + keys[i]);
            var reference = InputActionReference.Create(action);
            newMagicInputs.Add(reference);
            result.Add(new Slot { skill = definition, action = reference, keyLabel = keys[i] });
        }
        slots = result.ToArray();
        map.Enable();
        if (GetComponent<NewMagicScrollSet>() == null) gameObject.AddComponent<NewMagicScrollSet>();
    }
    private bool ReleaseNewMagic(int slot, MageSkillDefinition definition, Vector3 point)
    {
        if (!MageNewMagicContent.IsNew(definition.type)) return false;
        Vector3 from = attacks != null && attacks.SpellOrigin != null ? attacks.SpellOrigin.position : transform.position + Vector3.up * 1.4f;
        if (!definition.NeedsGroundTarget)
        {
            Ray view = aimCamera.ViewportPointToRay(new Vector3(.5f, .5f));
            point = view.GetPoint(definition.range);
            float nearest = float.PositiveInfinity;
            int count = SkillPhysics.Ray(view, definition.range + Vector3.Distance(view.origin, from), ref rays);
            for (int i = 0; i < count; i++) if (CombatPhysics.IsSolid(rays[i].collider, transform) && rays[i].distance < nearest)
            { nearest = rays[i].distance; point = rays[i].point; }
            Vector3 direction = point - from;
            point = from + direction.normalized * Mathf.Min(direction.magnitude, definition.range);
        }
        return NewMageSpell.Cast(transform, definition, from, point, progression?.Stats(definition.progression.skillId), Rank(slot));
    }
    private void DisposeNewMagicInputs()
    {
        if (newMagicActionAsset != null) newMagicActionAsset.Disable();
        foreach (var reference in newMagicInputs) Destroy(reference);
        newMagicInputs.Clear();
        if (newMagicActionAsset != null) Destroy(newMagicActionAsset);
    }
}
