using UnityEngine;

[DisallowMultipleComponent]
public sealed class HealthPotionPickup : MonoBehaviour
{
    private PlayerPotionInventory player;
    private Transform visual;
    private bool collected;
    public bool Collected => collected;
    public void Bind(PlayerPotionInventory owner, Transform model) { player = owner; visual = model; }
    private void Update()
    {
        if (PlayerPauseMenu.BlocksGameplay || Time.timeScale <= 0) return;
        if (visual != null)
        {
            visual.localPosition = Vector3.up * (.35f + Mathf.Sin(Time.time * 2 + transform.position.x) * .07f);
            visual.Rotate(Vector3.up, 40 * Time.deltaTime, Space.World);
        }
        if (player != null && (player.transform.position - transform.position).sqrMagnitude <= 2.25f)
            TryCollect();
    }
    public bool TryCollect()
    {
        if (collected || !isActiveAndEnabled || player == null || !player.TryCollect()) return false;
        if(MageVfxResources.IsGameplay(gameObject.scene))
            MageCombatVfx.Spawn(transform.position+Vector3.up*.4f,new Color(1,.25f,.3f),.3f,.3f,4);
        MageAudio.Play(MageSound.PotionPickup, transform.position, MageAudioLane.Feedback); collected = true; gameObject.SetActive(false); Destroy(gameObject); return true;
    }
}
