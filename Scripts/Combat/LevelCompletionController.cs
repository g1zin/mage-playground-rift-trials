using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Specific to the final encounter: four registered actors, one activation, one result.
[DefaultExecutionOrder(200)]
[DisallowMultipleComponent]
public sealed class LevelCompletionController : MonoBehaviour
{
    [SerializeField] private PlayerCombatHealth player;
    [SerializeField] private GameObject arenaActors;
    [SerializeField] private EnemyHealth[] arenaEnemies = Array.Empty<EnemyHealth>();
    [SerializeField] private Collider entryTrigger;
    [SerializeField] private bool completeAutomatically = true;
    public bool ArenaDefeated { get; private set; }
    private bool[] defeated;
    private Action<EnemyHealth>[] deathListeners;
    private bool missingReported, transitioning, previousAudioPause;
    private PlayerPauseMenu pause;
    private GameObject completionOverlay;
    public bool HasStarted { get; private set; }
    public bool IsCompleted { get; private set; }
    public IReadOnlyList<EnemyHealth> ArenaEnemies => arenaEnemies;
    public GameObject CompletionOverlay => completionOverlay;
    public event Action Activated;
    public event Action Completed;

    private void Awake()
    {
        var unique = new HashSet<EnemyHealth>();
        int bosses = 0;
        bool valid = player != null && arenaActors != null && entryTrigger != null && entryTrigger.isTrigger && arenaEnemies.Length == 4;
        foreach (var enemy in arenaEnemies)
        {
            if (enemy == null || !unique.Add(enemy) || arenaActors == null || !enemy.transform.IsChildOf(arenaActors.transform)) valid = false;
            else if (enemy.IsBoss) bosses++;
        }
        if (!valid || bosses != 1)
        {
            Debug.LogError("Assign the player, entry trigger, actor group, and exactly four distinct arena enemies including one boss.", this);
            if (arenaActors != null) arenaActors.SetActive(false);
            enabled = false;
            return;
        }
        arenaActors.SetActive(false);
        defeated = new bool[arenaEnemies.Length];
        deathListeners = new Action<EnemyHealth>[arenaEnemies.Length];
        for (int i = 0; i < arenaEnemies.Length; i++)
        {
            int index = i;
            deathListeners[i] = dead => { if (dead == arenaEnemies[index]) defeated[index] = true; };
            arenaEnemies[i].Died += deathListeners[i];
        }
    }

    private void OnTriggerEnter(Collider other) => TryActivate(other.GetComponentInParent<PlayerCombatHealth>());
    private void OnTriggerStay(Collider other) => TryActivate(other.GetComponentInParent<PlayerCombatHealth>());

    public bool TryActivate(PlayerCombatHealth entrant)
    {
        if (!isActiveAndEnabled || defeated == null || HasStarted || transitioning || entrant != player || player.IsDead ||
            !player.isActiveAndEnabled || PlayerPauseMenu.BlocksGameplay) return false;
        HasStarted = true;
        entryTrigger.enabled = false;
        arenaActors.SetActive(true);
        Activated?.Invoke();
        return true;
    }

    private void LateUpdate()
    {
        // Evaluate after damage updates so death in the same frame takes precedence.
        if (!HasStarted || IsCompleted || transitioning || player == null || player.IsDead || !player.isActiveAndEnabled) return;
        for (int i = 0; i < arenaEnemies.Length; i++)
        {
            if (defeated[i]) continue;
            if (arenaEnemies[i] != null && arenaEnemies[i].IsDead) { defeated[i] = true; continue; }
            // Removing or disabling a living enemy is not a kill. Never infer victory from null.
            if (arenaEnemies[i] == null && !missingReported)
            {
                missingReported = true;
                Debug.LogWarning("A registered arena enemy was removed without a death notification; victory is withheld.", this);
            }
            return;
        }
        ArenaDefeated = true;
        if (completeAutomatically) Complete();
    }

    private void Complete()
    {
        IsCompleted = true;
        pause = player.GetComponent<PlayerPauseMenu>();
        pause.SetCompletionBlocked(true);
        previousAudioPause = AudioListener.pause;
        player.GetComponent<PlayerMageSkills>()?.Cancel();
        Disable(player.GetComponent<ThirdPersonPlayerController>());
        Disable(player.GetComponent<PlayerSpellCaster>());
        Disable(player.GetComponent<PlayerMageSkills>());
        Disable(player.GetComponent<PlayerMagicShield>());
        Disable(player.GetComponent<PlayerInteractor>());
        // Some projectiles still perform overlap checks at timeScale zero.
        // The result screen must not permit a late hit to start the death reload.
        Disable(player);
        var camera = Camera.main;
        if (camera != null)
        {
            Disable(camera.GetComponent<ThirdPersonOrbitCamera>());
            Disable(camera.GetComponent<ScrollWheelCameraZoom>());
        }
        Time.timeScale = 0;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        BuildOverlay();
        Completed?.Invoke();
    }

    private static void Disable(Behaviour component) { if (component != null) component.enabled = false; }

    private void BuildOverlay()
    {
        // Extend the existing runtime HUD Canvas; no separate HUD or menu system.
        var canvas = player.GetComponent<PlayerGameplayHUD>().HudCanvas;
        if (canvas.GetComponent<GraphicRaycaster>() == null) canvas.gameObject.AddComponent<GraphicRaycaster>();
        if (EventSystem.current == null)
        {
            var input = new GameObject("Completion UI input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            input.transform.SetParent(transform, false);
            input.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }
        completionOverlay = new GameObject("Level completion overlay", typeof(RectTransform), typeof(Image));
        var rect = completionOverlay.GetComponent<RectTransform>();
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        completionOverlay.GetComponent<Image>().color = new Color(0.025f, 0.045f, 0.065f, 0.94f);
        TextAt("Title", rect, "Provação concluída", new Vector2(0, 90), new Vector2(720, 80), 42);
        ButtonAt(rect, "Rejogar", new Vector2(0, -10), Replay);
        ButtonAt(rect, "Sair", new Vector2(0, -80), Exit);
    }

    private static Text TextAt(string name, Transform parent, string text, Vector2 position, Vector2 size, int fontSize)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var label = obj.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.text = text;
        label.fontSize = fontSize;
        label.color = new Color(1, 0.8f, 0.4f);
        label.alignment = TextAnchor.MiddleCenter;
        label.raycastTarget = false;
        return label;
    }

    private static void ButtonAt(Transform parent, string label, Vector2 position, UnityEngine.Events.UnityAction action)
    {
        var obj = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(300, 54);
        obj.GetComponent<Image>().color = new Color(0.18f, 0.24f, 0.28f, 1);
        obj.GetComponent<Button>().onClick.AddListener(action);
        TextAt("Label", rect, label, Vector2.zero, rect.sizeDelta, 25);
    }

    private void RestoreGlobals()
    {
        if (pause != null) pause.SetCompletionBlocked(false);
        Time.timeScale = 1;
        AudioListener.pause = IsCompleted ? previousAudioPause : false;
    }

    public void Replay()
    {
        if (!IsCompleted || transitioning) return;
        transitioning = true;
        string path = gameObject.scene.path;
        RestoreGlobals();
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(path);
#endif
    }

    public void Exit()
    {
        if (!IsCompleted || transitioning) return;
        transitioning = true;
        RestoreGlobals();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnDestroy()
    {
        if (deathListeners != null)
            for (int i = 0; i < arenaEnemies.Length; i++)
                if (arenaEnemies[i] != null) arenaEnemies[i].Died -= deathListeners[i];
        if (IsCompleted) RestoreGlobals();
    }
}
