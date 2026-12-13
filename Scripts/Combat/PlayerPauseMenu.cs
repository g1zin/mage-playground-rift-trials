using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Runs before camera and gameplay input. Runtime attachment also covers existing scenes.
[DefaultExecutionOrder(-200)]
[DisallowMultipleComponent]
public sealed class PlayerPauseMenu : MonoBehaviour
{
    private sealed class Entry
    {
        public string sourceName;
        public string name => skillId!=null&&skillId.StartsWith("common-",System.StringComparison.Ordinal)?RiftText.Get("interface.ability_slot")+skillId.Substring(7):RiftText.Resolve(sourceName);
        public InputAction action;
        public int binding;
        public string skillId;
        public string defaultPath;
        public string preference;
    }
    private readonly List<Entry> entries = new List<Entry>();
    private readonly List<InputAction> enabledActions = new List<InputAction>();
    private bool paused;
    private bool completionBlocked;
    private float previousTimeScale;
    private bool previousAudioPause;
    private int listening = -1, captureFrame, resumeFrame = -1;
    private System.Func<string> messageText = () => RiftText.Get("content.choose_change_then_press_a_key_or_mouse_button_esc_cancels");
    private string message => messageText?.Invoke();
    private static bool blocksGameplay;
    public static bool BlocksGameplay { get => blocksGameplay || MageArrivalScreen.BlocksGameplay; private set => blocksGameplay=value; }
    public bool IsPaused => paused;
    public bool UsesRightMouseForAnotherSlot => entries.Exists(e => e.skillId != "secondary-basic" && e.skillId != "dual-basic-context" &&
        e.action.bindings[e.binding].effectivePath == "<Mouse>/rightButton");
    private int gameplayTab;
    private int guidePage;
    
    private static readonly string[] PauseTabsKeys = {"interface.talents","interface.abilities","interface.controls","interface.audio_2","interface.visual","interface.help","settings.title"};
    private static string[] PauseTabs => RiftText.List(PauseTabsKeys);
    private bool buildSafeAtPause;
    private string buildBlockedReason;
    private Vector2 buildScroll;
    private Vector2 legacyScroll;
    private readonly TalentTreeUI talentTreeUI = new TalentTreeUI();
    private readonly MageLoadoutUI loadoutUI = new MageLoadoutUI();
    public bool CanManageBuild => paused && !completionBlocked && listening < 0 && gameplayTab < 2 &&
        buildSafeAtPause && GetComponent<PlayerRunSession>() != null && GetComponent<PlayerCombatHealth>()?.IsDead != true;
    public void OpenBuildMenu() { gameplayTab = 0; SetPaused(true); }

    public static int DesktopBinding(InputAction action)
    {
        if (action == null) return -1;
        for (int i = 0; i < action.bindings.Count; i++)
        {
            var b = action.bindings[i];
            if (!b.isComposite && !b.isPartOfComposite &&
                (b.path.StartsWith("<Keyboard>/") || b.path.StartsWith("<Mouse>/"))) return i;
        }
        return -1;
    }

    public static string BindingLabel(InputAction action, string fallback = "")
    {
        int index = DesktopBinding(action);
        if (index < 0) return fallback;
        string path = action.bindings[index].effectivePath;
        if (path == "<Mouse>/leftButton") return "LMB";
        if (path == "<Mouse>/rightButton") return "RMB";
        if (path == "<Mouse>/middleButton") return "MMB";
        return action.GetBindingDisplayString(index);
    }

    private void Start()
    {
        var hotkeys = GetComponent<PlayerSlotHotkeys>();
        if (hotkeys != null)
        {
            bool newContextBinding = !PlayerPrefs.HasKey("SkillHotkey.v3.Slots.dual-basic-context");
            Add(RiftText.Get("interface.basic_attack"), hotkeys.Primary, "primary", true);
            Add(RiftText.Get("interface.second_basic_level_10"), hotkeys.Secondary, "secondary-basic", true);
            Add(RiftText.Get("interface.cancel_casting_with_two_basics"), hotkeys.Context, "dual-basic-context", true);
            for (int slot = 0; slot < PlayerAbilityLoadout.CommonSlotCount; slot++)
                Add(RiftText.Get("interface.ability_slot") + (slot + 1), hotkeys.Common(slot), "common-" + (slot + 1), true);
            Add(RiftText.Get("interface.ultimate_press_again_to_cancel"), GetComponent<UltimateAbilityController>()?.Action, "ultimate", true);
            Add(RiftText.Get("interface.health_potion_2_hp"), GetComponent<PlayerPotionInventory>()?.UseAction, "health-potion", true);
            Add(RiftText.Get("interface.fusion_combination_slot_level_15"), GetComponent<PlayerFusionSkills>()?.Action, "fusion-slot", true);
            if (newContextBinding)
            {
                // Adding a new context action must not steal an existing custom mouse binding.
                var context = entries.Find(e => e.action == hotkeys.Context);
                if (context != null && entries.Exists(e => e != context && e.action.bindings[e.binding].effectivePath == context.action.bindings[context.binding].effectivePath))
                    foreach (string path in new[] { "<Keyboard>/c", "<Keyboard>/b", "<Keyboard>/j", "<Keyboard>/f6", "<Keyboard>/f7", "<Keyboard>/f8", "<Keyboard>/f9", "<Keyboard>/f10", "<Keyboard>/f11", "<Keyboard>/f12" })
                    {
                        if (entries.Exists(e => e != context && e.action.bindings[e.binding].effectivePath == path)) continue;
                        context.action.ApplyBindingOverride(context.binding, path); Save(context); break;
                    }
            }
            AddDefensiveBinding(RiftText.Get("interface.magic_shield_cast"), hotkeys.Shield, "defense-shield");
            AddDefensiveBinding(RiftText.Get("skill.blink-step.name"), hotkeys.Blink, "defense-blink");
            PlayerPrefs.Save();
            return;
        }
        var caster = GetComponent<PlayerSpellCaster>();
        Add(RiftText.Get("content.firebolt_charged_fireball"), caster?.BasicAction, SkillProgressionDefinition.Fire);
        Add(RiftText.Get("content.ice_spikes"), caster?.IceAction, SkillProgressionDefinition.Ice);
        Add(RiftText.Get("content.arcane_bolt"), caster?.ArcaneAction, SkillProgressionDefinition.Arcane);
        var ultimate = GetComponent<UltimateAbilityController>();
        if (ultimate != null) Add(RiftText.Get("interface.ultimate_press_again_to_cancel"), ultimate.Action, "ultimate");
        Add(RiftText.Get("content.magic_shield"), GetComponent<PlayerMagicShield>()?.ShieldAction, SkillProgressionDefinition.Shield);
        Add(RiftText.Get("interface.health_potion_2_hp"), GetComponent<PlayerPotionInventory>()?.UseAction, "health-potion");
        Add(RiftText.Get("interface.fusion_combination_slot_level_15"),GetComponent<PlayerFusionSkills>()?.Action,"fusion-slot");
        var skills = GetComponent<PlayerMageSkills>();
        if (skills != null) for (int i = 0; i < skills.SlotCount; i++)
            Add(skills.Definition(i)?.LocalizedName() ?? RiftText.Get("interface.ability"), skills.SkillAction(i), skills.Definition(i)?.progression?.skillId);
    }

    void AddDefensiveBinding(string name, InputAction action, string id)
    {
        bool isNew = !PlayerPrefs.HasKey("SkillHotkey.v3.Slots." + id);
        Add(name, action, id, true);
        if (!isNew) return;
        var entry = entries.Find(e => e.action == action);
        if (entry == null || !entries.Exists(e => e != entry && e.action.bindings[e.binding].effectivePath == action.bindings[entry.binding].effectivePath)) return;
        foreach (string path in new[]{"<Keyboard>/r", "<Keyboard>/e", "<Keyboard>/q", "<Keyboard>/c", "<Keyboard>/z", "<Keyboard>/b", "<Keyboard>/f6", "<Keyboard>/f7", "<Keyboard>/f8"})
        {
            if (entries.Exists(e => e != entry && e.action.bindings[e.binding].effectivePath == path)) continue;
            action.ApplyBindingOverride(entry.binding, path); Save(entry); break;
        }
    }
    private void Add(string name, InputAction action, string skillId, bool positional = false)
    {
        int binding = DesktopBinding(action);
        if (binding < 0) return;
        string defaultPath = action.bindings[binding].path;
        var equipment = GetComponent<MageLoadoutController>();
        var school = equipment?.Specialization;
        if (positional)
        {
            string preference = "SkillHotkey.v3.Slots." + skillId;
            // Old per-spell bindings cannot describe a slot. Only migrate dedicated
            // actions when they do not collide with the new default positions.
            if (!PlayerPrefs.HasKey(preference))
            {
                string path = defaultPath;
                if (school != null && (skillId == "ultimate" || skillId == "health-potion" || skillId == "fusion-slot"))
                {
                    string identity = skillId == "ultimate" ? action.id.ToString() : skillId;
                    string previous = PlayerPrefs.GetString("SkillHotkey.v2." + school.school + "." + identity, defaultPath);
                    string[] reserved = { "<Mouse>/leftButton", "<Keyboard>/1", "<Keyboard>/2", "<Keyboard>/3", "<Keyboard>/v", "<Keyboard>/h", "<Keyboard>/g" };
                    bool conflict = System.Array.Exists(reserved, p => p == previous && p != defaultPath) ||
                        entries.Exists(e => e.action.bindings[e.binding].effectivePath == previous);
                    if (!conflict) path = previous;
                }
                PlayerPrefs.SetString(preference, path);
            }
            entries.Add(new Entry { sourceName = RiftText.SourceKey(name), action = action, binding = binding, skillId = skillId,
                defaultPath = defaultPath, preference = preference });
            action.ApplyBindingOverride(binding, PlayerPrefs.GetString(preference, defaultPath));
            return;
        }
        bool gameplay = GetComponent<PlayerRunSession>() != null && school != null;
        if (school != null)
        {
            var caster = GetComponent<PlayerSpellCaster>();
            var primary = school.school == MageSchool.Fire ? caster?.BasicAction :
                school.school == MageSchool.Frost ? caster?.IceAction : caster?.ArcaneAction;
            int primaryBinding = DesktopBinding(primary);
            if (action == primary) defaultPath = "<Mouse>/leftButton";
            else if (action == caster?.BasicAction && primaryBinding >= 0)
                defaultPath = primary.bindings[primaryBinding].path;
        }
        // School-specific preferences prevent another school's LMB swap from overriding
        // a fresh school's defaults. Existing v1 preferences remain for study scenes.
        string actionIdentity = MageNewMagicContent.IsNewId(skillId)||skillId=="fusion-slot" ? skillId : action.id.ToString();
        var entry = new Entry { sourceName = RiftText.SourceKey(name), action = action, binding = binding, skillId = skillId,
            defaultPath = defaultPath, preference = gameplay ?
                "SkillHotkey.v2." + school.school + "." + (skillId == "health-potion" ? skillId : actionIdentity) : "SkillHotkey.v1." + actionIdentity };
        entries.Add(entry);
        action.ApplyBindingOverride(binding, PlayerPrefs.GetString(entry.preference, defaultPath));
    }

    private void Update()
    {
        if (MageArrivalScreen.BlocksGameplay) return;
        if (completionBlocked) return;
        var health = GetComponent<PlayerCombatHealth>();
        if (health != null && health.IsDead)
        {
            if (paused) SetPaused(false);
            return;
        }
        if (!paused && BlocksGameplay && Time.frameCount > resumeFrame) BlocksGameplay = false;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (listening >= 0) { listening = -1; messageText = () => RiftText.Get("content.change_cancelled"); }
            else SetPaused(!paused);
            return;
        }
        if (!paused || listening < 0 || Time.frameCount <= captureFrame || !Application.isFocused) return;
        if (Keyboard.current != null) foreach (var key in Keyboard.current.allKeys)
            if (key.wasPressedThisFrame) { Bind("<Keyboard>/" + key.name); return; }
        var mouse = Mouse.current;
        if (mouse == null) return;
        if (mouse.leftButton.wasPressedThisFrame) Bind("<Mouse>/leftButton");
        else if (mouse.middleButton.wasPressedThisFrame) Bind("<Mouse>/middleButton");
        else if (mouse.forwardButton.wasPressedThisFrame) Bind("<Mouse>/forwardButton");
        else if (mouse.backButton.wasPressedThisFrame) Bind("<Mouse>/backButton");
        else if (mouse.rightButton.wasPressedThisFrame)
        {
            var hotkeys = GetComponent<PlayerSlotHotkeys>();
            if (hotkeys != null && (PlayerSlotHotkeys.UsesAlternateContext(gameObject) || entries[listening].action == hotkeys.Secondary))
                Bind("<Mouse>/rightButton");
            else messageText = () => RiftText.Get("interface.rmb_cancels_casting_while_a_second_basic_is_not_equipped");
        }
    }

    private void Bind(string path)
    {
        var selected = entries[listening];
        string oldPath = selected.action.bindings[selected.binding].effectivePath;
        // Swapping keeps every spell accessible when choosing an occupied hotkey.
        foreach (var entry in entries)
            if (entry != selected && entry.action.bindings[entry.binding].effectivePath == path)
            { entry.action.ApplyBindingOverride(entry.binding, oldPath); Save(entry); }
        selected.action.ApplyBindingOverride(selected.binding, path);
        Save(selected);
        PlayerPrefs.Save();
        messageText = () => selected.name + RiftText.Get("content.bound_to") + BindingLabel(selected.action) + ".";
        listening = -1;
    }

    private static void Save(Entry entry) => PlayerPrefs.SetString(entry.preference, entry.action.bindings[entry.binding].effectivePath);

    public void ResetBindings()
    {
        listening = -1;
        foreach (var entry in entries)
        {
            entry.action.ApplyBindingOverride(entry.binding, entry.defaultPath);
            if (GetComponent<PlayerSlotHotkeys>() != null) Save(entry);
            else PlayerPrefs.DeleteKey(entry.preference);
        }
        PlayerPrefs.Save();
        messageText = () => RiftText.Get("content.default_hotkeys_restored");
    }

    public void SetPaused(bool value)
    {
        if (value && MageArrivalScreen.BlocksGameplay) return;
        if (completionBlocked) return;
        var health = GetComponent<PlayerCombatHealth>();
        if (value && health != null && health.IsDead) return;
        if (paused == value) return;
        if (value)
        {
            var build = GetComponent<PlayerAbilityLoadout>();
            buildBlockedReason = null;
            buildSafeAtPause = build != null && build.CanEdit(out buildBlockedReason);
        }
        paused = value;
        MageAudio.UI(value?MageSound.MenuOpen:MageSound.MenuClose);
        listening = -1;
        if (value)
        {
            BlocksGameplay = true;
            previousTimeScale = Time.timeScale;
            previousAudioPause = AudioListener.pause;
            enabledActions.Clear();
            foreach (var entry in entries)
            {
                var map = entry.action.actionMap;
                if (map == null) { if (entry.action.enabled && !enabledActions.Contains(entry.action)) enabledActions.Add(entry.action); continue; }
                foreach (var action in map.actions)
                    if (action.enabled && !enabledActions.Contains(action)) enabledActions.Add(action);
            }
            foreach (var action in enabledActions) action.Disable();
            GetComponent<PlayerMageSkills>()?.Cancel();
            GetComponent<PlayerSpellCaster>()?.CancelArcane();
            Time.timeScale = 0;
            AudioListener.pause = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            MageAudio.SaveSettings();
            Time.timeScale = previousTimeScale;
            AudioListener.pause = previousAudioPause;
            foreach (var action in enabledActions) action.Enable();
            enabledActions.Clear();
            resumeFrame = Time.frameCount;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    // The level-completion overlay owns input while displayed; Esc cannot reopen pause.
    public void SetCompletionBlocked(bool value)
    {
        if (value && paused) SetPaused(false);
        completionBlocked = value;
        BlocksGameplay = value;
    }

    private void OnGUI()
    {
        if (GetComponent<PlayerRunSession>() != null) DrawGameplayPause();
        else DrawLegacyPause();
    }

    private void DrawGameplayPause()
    {
        if (!paused || completionBlocked) return;
        if (gameplayTab == 4) { DrawVisualPause(); return; }
        GUI.depth = -100;
        var previousSkin=GUI.skin;var matrix=GUI.matrix;var color=GUI.color;bool enabled=GUI.enabled;
        GUI.skin=MagePauseStyle.Skin;SetPauseMatrix();
        try
        {
            MagePauseStyle.Line(new Rect(-1120,-780,3360,2340),new Color(.008f,.015f,.03f,.48f));
            MagePauseStyle.Panel(new Rect(40,30,1040,720));
            var progression=GetComponent<PlayerSkillProgression>();
            var school=GetComponent<MageLoadoutController>().Specialization;
            var portrait=MageUIArt.Portrait(school.school);
            if(portrait!=null)GUI.DrawTexture(new Rect(68,50,54,76),portrait.texture,ScaleMode.ScaleToFit);
            MagePauseStyle.Title(new Rect(144,50,700,38),RiftText.Get("interface.grimoire"));
            MagePauseStyle.Note(new Rect(146,96,800,24),MageUITheme.School(school.school)+RiftText.Get("interface.level")+progression.Level+"  ·  "+progression.AvailableTalentPoints+RiftText.Get(progression.AvailableTalentPoints==1?"interface.talent_point_singular":"interface.talent_points"));
            if(GUI.Button(new Rect(1018,54,36,36),"×")){SetPaused(false);GUIUtility.ExitGUI();}
            MagePauseStyle.Line(new Rect(64,132,992,1),new Color(.94f,.74f,.4f,.3f));
            GUI.enabled=listening<0;
            for(int i=0;i<PauseTabs.Length;i++)
                if(MagePauseStyle.Tab(new Rect(64,152+i*60,174,50),PauseTabs[i],i,gameplayTab==i) && gameplayTab!=i)
                {gameplayTab=i;buildScroll=Vector2.zero;GUIUtility.ExitGUI();}
            GUI.enabled=true;
            MagePauseStyle.Note(new Rect(76,590,162,26),RiftText.Get("interface.game_paused"));
            MagePauseStyle.Line(new Rect(250,152,1,470),new Color(.94f,.74f,.4f,.18f));
            MagePauseStyle.Title(new Rect(272,150,760,40),PauseTabs[gameplayTab]);
            if(gameplayTab==1)
            {
                var loadout=GetComponent<PlayerAbilityLoadout>();
                bool editable=loadout.CanEditFromMenu(out string reason);
                if(loadoutUI.Draw(new Rect(268,200,780,422),progression,loadout,editable,buildBlockedReason??reason))
                {gameplayTab=0;buildScroll=Vector2.zero;GUIUtility.ExitGUI();}
            }
            else
            {
                GUILayout.BeginArea(new Rect(268,200,780,422));
                buildScroll=GUILayout.BeginScrollView(buildScroll);
                if(gameplayTab==0)
                {
                    var loadout=GetComponent<PlayerAbilityLoadout>();
                    bool editable=loadout.CanEditFromMenu(out string reason);
                    if(!editable)GUILayout.Label(RiftText.Content(buildBlockedReason??reason),new GUIStyle(GUI.skin.label){wordWrap=true});
                    DrawTalents(progression,editable);
                }
                else if(gameplayTab==2)DrawHotkeys();
                else if(gameplayTab==3)MageAudio.DrawSettings(false);
                else if(gameplayTab==5)MageGameGuide.DrawPaused(ref guidePage);
                else if(gameplayTab==6)RiftText.DrawSelector();
                GUILayout.EndScrollView();GUILayout.EndArea();
            }
            MagePauseStyle.Line(new Rect(268,638,780,1),new Color(.94f,.74f,.4f,.22f));
            GUI.enabled=listening<0;
            var arena=GetComponent<EndlessArenaController>();
            if(arena!=null)
            {
                if(arena.CanManageBuild && GUI.Button(new Rect(268,670,246,42),RiftText.Get("interface.next_wave"))){arena.RequestNextWave();SetPaused(false);}
                if(GUI.Button(new Rect(526,670,246,42),RiftText.Get("interface.end_run")))arena.Finish(true);
            }
            else
            {
                if(GUI.Button(new Rect(268,670,246,42),RiftText.Get("interface.restart_run")))GetComponent<PlayerRunSession>().RestartRun();
                if(GUI.Button(new Rect(526,670,246,42),RiftText.Get("gameplay.main_menu")))GetComponent<PlayerRunSession>().ReturnToMenu();
            }
            GUI.enabled=true;
            if(GUI.Button(new Rect(784,670,264,42),RiftText.Get("interface.continue_esc")))SetPaused(false);
        }
        finally{GUI.matrix=matrix;GUI.skin=previousSkin;GUI.color=color;GUI.enabled=enabled;}
    }
    private static void SetPauseMatrix()
    {
        float scale=Mathf.Max(.1f,Mathf.Min(Screen.width/1120f,Screen.height/780f));
        GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1120*scale)/2,(Screen.height-780*scale)/2),Quaternion.identity,Vector3.one*scale);
    }
    private void DrawVisualPause()
    {
        GUI.depth = -100;
        var skin = GUI.skin; var matrix = GUI.matrix; var color = GUI.color;
        GUI.skin = MagePauseStyle.Skin;SetPauseMatrix();
        try
        {
            // Keep the world unobscured beside the panel for honest brightness preview.
            MagePauseStyle.Panel(new Rect(660,30,420,720));
            MagePauseStyle.Title(new Rect(684,52,372,36),RiftText.Get("interface.visual"));
            MagePauseStyle.Note(new Rect(684,98,372,42),RiftText.Get("interface.adjust_the_image_and_check_the_scenery_alongside_it"));
            MagePauseStyle.Line(new Rect(684,148,372,1),new Color(.94f,.74f,.4f,.3f));
            GUILayout.BeginArea(new Rect(680,164,380,454));
            buildScroll=GUILayout.BeginScrollView(buildScroll);
            MagePlayground.Rendering.MageGraphicsSettings.DrawSettings(showHeading:false);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            if(GUI.Button(new Rect(684,640,372,36),RiftText.Get("interface.back_to_grimoire"))){gameplayTab=0;buildScroll=Vector2.zero;GUIUtility.ExitGUI();}
            if(GUI.Button(new Rect(684,688,372,36),RiftText.Get("interface.continue_esc")))SetPaused(false);
        }
        finally { GUI.skin = skin; GUI.matrix = matrix; GUI.color = color; }
    }
    private void DrawTalents(PlayerSkillProgression progression, bool editable)
    {
        talentTreeUI.Draw(progression);
        var ultimate = GetComponent<UltimateAbilityController>();
        GUILayout.Label(RiftText.Get("interface.ultimate") + (ultimate?.Definition?.LocalizedName() ?? RiftText.Get("interface.selected_school")) +
            (ultimate?.IsUnlocked == true ? RiftText.Get("interface.rank_1") : RiftText.Get("interface.requires_epic_staff")));
        GUILayout.Label(RiftText.Get("interface.new_spells_fill_empty_slots_manage_your_selection_in_the_abilities_tab"), new GUIStyle(GUI.skin.label) { wordWrap = true });
    }
    private void DrawHotkeys()
    {
        GUILayout.Label(RiftText.Get("content.choose_change_then_press_a_key_or_mouse_button_esc_cancels"));
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            GUILayout.BeginHorizontal();
            GUILayout.Label(MageUITheme.Caption(entry.name), GUILayout.Width(350)); GUILayout.Label(BindingLabel(entry.action), GUILayout.Width(100));
            GUI.enabled = listening < 0;
            if (GUILayout.Button(RiftText.Get("interface.change"), GUILayout.Height(30))) { listening = i; captureFrame = Time.frameCount; messageText = () => RiftText.Get("interface.press_a_key_for") + MageUITheme.Caption(entry.name) + RiftText.Get("interface.esc_cancels"); }
            GUI.enabled = true; GUILayout.EndHorizontal();
        }
        GUILayout.Label(MageUITheme.Caption(message), new GUIStyle(GUI.skin.label) { wordWrap = true });
        if (listening >= 0 && GUILayout.Button(RiftText.Get("interface.cancel_change"))) listening = -1;
        if (GUILayout.Button(RiftText.Get("interface.restore_default_hotkeys"), GUILayout.Height(30))) ResetBindings();
    }

    private void DrawLegacyPause()
    {
        if (!paused || completionBlocked) return;
        GUI.depth = -100;
        var oldMatrix = GUI.matrix;
        float scale = Mathf.Min(Screen.width / 960f, Screen.height / 720f);
        GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 960 * scale) / 2, (Screen.height - 720 * scale) / 2), Quaternion.identity, Vector3.one * scale);
        GUI.Box(new Rect(-960, -720, 2880, 2160), GUIContent.none);
        GUILayout.BeginArea(new Rect(170, 30, 620, 660), GUI.skin.window);
        GUILayout.Label(RiftText.Get("interface.paused"), new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter });
        GUILayout.Space(12);
        GUILayout.Label(RiftText.Get("interface.skill_hotkeys"), new GUIStyle(GUI.skin.label) { fontSize = 18 });
        GUILayout.Label(RiftText.Get("interface.bindings_are_saved_automatically_choosing_another_spell_s_key_swaps_them"));
        GUILayout.Space(10);
        legacyScroll = GUILayout.BeginScrollView(legacyScroll, GUILayout.Height(460));
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var progression = GetComponent<PlayerSkillProgression>();
            string rankLabel = progression == null ? "" : progression.Rank(entry.skillId) == 0 ? RiftText.Get("interface.locked") : RiftText.Get("interface.r") + progression.Rank(entry.skillId);
            GUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent(entry.name + rankLabel, progression?.Stats(entry.skillId)?.LocalizedDescription() ?? RiftText.Get("interface.find_its_scroll_to_learn_this_ability")), GUILayout.Width(280), GUILayout.Height(38));
            GUILayout.Label(BindingLabel(entry.action), GUILayout.Width(125));
            GUI.enabled = listening < 0;
            if (GUILayout.Button(RiftText.Get("interface.change"), GUILayout.Height(32))) { listening = i; captureFrame = Time.frameCount; messageText = () => RiftText.Get("interface.press_a_key_for") + MageUITheme.Caption(entry.name) + RiftText.Get("interface.esc_cancels"); }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }
        GUILayout.Space(12);
        GUILayout.Label(message, new GUIStyle(GUI.skin.label) { wordWrap = true }, GUILayout.Height(50));
        if (listening >= 0 && GUILayout.Button(RiftText.Get("interface.cancel_change"), GUILayout.Height(32))) listening = -1;
        if (GUILayout.Button(RiftText.Get("interface.reset_ability_hotkeys"), GUILayout.Height(36))) ResetBindings();
        MagePlayground.Rendering.MageGraphicsSettings.DrawSettings(false);
        GUILayout.EndScrollView();
        GUILayout.Space(8);
        if (GUILayout.Button(RiftText.Get("interface.resume_game_esc"), GUILayout.Height(42))) SetPaused(false);
        GUILayout.EndArea();
        GUI.matrix = oldMatrix;
    }

    private void OnDisable()
    {
        completionBlocked = false;
        if (paused) SetPaused(false);
        BlocksGameplay = false;
        // Shared action assets must not retain runtime overrides after Play mode ends.
        foreach (var entry in entries) entry.action.RemoveBindingOverride(entry.binding);
    }
}
