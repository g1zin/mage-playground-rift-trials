using UnityEngine;

public sealed class NewMagicScrollSet : MonoBehaviour
{
    private void Start()
    {
        // Keep the training unlocks without spawning collectible scroll models.
        if (gameObject.scene.path != "Assets/Scenes/WizardTrainingGround.unity") return;
        var progression = GetComponent<PlayerSkillProgression>();
        foreach (var definition in progression.Catalog) progression.Unlock(definition);
    }
}
