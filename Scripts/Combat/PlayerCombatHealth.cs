using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class PlayerCombatHealth : MonoBehaviour
{
    [SerializeField, Min(1)] private int maximumHits = 5;
    [SerializeField, Min(0f)] private float invulnerabilityDuration = 0.8f;
    private int remainingHits;
    private float invulnerableUntil;
    private bool dead;
    public int RemainingHits => remainingHits;
    public int MaximumHits => maximumHits;
    private float restartAt;
    public float RestartRemaining => dead ? Mathf.Max(0f, restartAt - Time.time) : 0f;
    public bool IsDead => dead;
    public event System.Action Damaged;

    private void Awake() { remainingHits = maximumHits; }

    public float InvulnerabilityRemaining => Mathf.Max(0f, invulnerableUntil - Time.time);
    public bool TryHeal(int points)
    {
        if (dead || !isActiveAndEnabled || points <= 0 || remainingHits >= maximumHits ||
            PlayerPauseMenu.BlocksGameplay || Time.timeScale <= 0f) return false;
        remainingHits += Mathf.Min(points, maximumHits - remainingHits);
        return true;
    }
    internal void RestoreRun(int hitPoints, float invulnerability)
    {
        remainingHits = hitPoints; dead = false; invulnerableUntil = Time.time + invulnerability;
    }

    public void TakeHit()
    {
        if (dead || !isActiveAndEnabled || Time.time < invulnerableUntil || GetComponent<ThirdPersonPlayerController>()?.HasDodgeProtection == true) return;
        if(GetComponent<MageUltimateEffect>()?.TryAbsorbFrostHit()==true)return;
        var shield = GetComponent<PlayerMagicShield>();
        if (shield != null && shield.TryAbsorbHit(shield.ShieldPosition))
        {
            invulnerableUntil = Time.time + invulnerabilityDuration;
            return;
        }
        remainingHits = Mathf.Max(0, remainingHits - 1);
        var flash = GetComponent<DamageFlash>();
        if (flash == null) flash = gameObject.AddComponent<DamageFlash>();
        flash.Flash();
        invulnerableUntil = Time.time + invulnerabilityDuration;
        if (remainingHits > 0) { Damaged?.Invoke(); return; }
        dead = true;
        GetComponent<ThirdPersonPlayerController>().enabled = false;
        GetComponent<PlayerSpellCaster>().enabled = false;
        var skills = GetComponent<PlayerMageSkills>();
        if (skills != null) skills.enabled = false;
        GetComponent<PlayerInteractor>().enabled = false;
        if (shield != null) shield.enabled = false;
        GetComponent<PlayerLocomotionAnimator>()?.PlayDeath();
        var arena = GetComponent<EndlessArenaController>();
        if (arena != null) { arena.Finish(false); return; }
        restartAt = Time.time + (GetComponent<PlayerLocomotionAnimator>()?.DeathDuration ?? 1.25f);
        StartCoroutine(Restart());
    }

    private IEnumerator Restart()
    {
        yield return new WaitForSeconds(GetComponent<PlayerLocomotionAnimator>()?.DeathDuration ?? 1.25f);
        var run = GetComponent<PlayerRunSession>();
        if (run != null) { run.RespawnAfterDeath(); yield break; }
        string path = gameObject.scene.path;
#if UNITY_EDITOR
        // The combat scene need not be added to the existing build settings to play it in the Editor.
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path,
            new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(path);
#endif
    }

}
