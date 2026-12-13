using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(70)]
[DisallowMultipleComponent]
public sealed class PlayerGameplayHUD : MonoBehaviour
{
    private static readonly Color Ink = new Color(0.035f, 0.055f, 0.09f, 0.94f);
    private static readonly Color Muted = new Color(0.57f, 0.66f, 0.76f);
    private static readonly Color Gold = new Color(1f, 0.76f, 0.35f);
    private static readonly Color Fire = new Color(1f, 0.43f, 0.25f);
    private static readonly Color Ice = new Color(0.35f, 0.83f, 1f);
    private static readonly Color Shield = new Color(0.68f, 0.57f, 1f);
    private Font font;
    private Canvas canvas;
    private PlayerCombatHealth health;
    private PlayerSpellCaster caster;
    private PlayerMagicShield shield;
    private PlayerMageSkills skills;
    private PlayerSkillProgression progression;
    private Text discoveryText;
    private string discoverySource,discoveryLocalized;
    private RectTransform skillHint;
    private Text skillHintText;
    private PlayerCarry carry;
    private PlayerInteractor interactor;
    private PlayerLocomotionAnimator animationDriver;
    private Text healthText, shieldText, inventoryText, promptText, cursorText, bossText, deathText;
    private RectTransform prompt, bossPanel, deathPanel, cursorPanel;
    private Image[] healthPips, shieldPips, bossShieldPips;
    private Image bossHealthFill;
    private Image[] reticle;
    private Text combatFeedbackText;
    private RectTransform impactMarker;
    private readonly List<Card> cards = new List<Card>();
    private int arcaneCard = -1;
    private float nextBossSearch;
    private EnemyHealth boss;
    private int previousHealth;
    private float damageUntil;
    private Image vitalsAccent;
    private Text fpsText;
    private Text experienceText;
    private Image experienceFill;
    private Text staminaText, explorationText;
    private Image staminaFill;
    private PlayerStamina stamina;
    private PlayerRunSession run;
    private PlayerPotionInventory potions;
    private Text potionCount, potionStatus, potionKey;
    private RectTransform secondaryEmpty;
    private Text secondaryKey, secondaryState;
    private Text controlsText;
    private float fpsSampleTime;
    private int fpsSampleFrames;
    private sealed class Card
    {
        public Text state;
        public Text key;
        public RectTransform panel;
        public Text rank;
        public Image fill;
        public CombatHudGlyph glyph;
        public MageUIFrame frame;
        public MageSkillSlot visual;
        public Color color;
        public string defensiveId;
    }

    public Canvas HudCanvas => canvas;

    private void Awake()
    {
        if (GetComponent<PlayerPauseMenu>() == null) gameObject.AddComponent<PlayerPauseMenu>();
        health = GetComponent<PlayerCombatHealth>();
        caster = GetComponent<PlayerSpellCaster>();
        shield = GetComponent<PlayerMagicShield>();
        skills = GetComponent<PlayerMageSkills>();
        progression = GetComponent<PlayerSkillProgression>();
        stamina = GetComponent<PlayerStamina>(); run = GetComponent<PlayerRunSession>();
        potions = GetComponent<PlayerPotionInventory>();
        carry = GetComponent<PlayerCarry>();
        interactor = GetComponent<PlayerInteractor>();
        animationDriver = GetComponent<PlayerLocomotionAnimator>();
        previousHealth = health != null ? health.RemainingHits : 0;
        Build();
        Refresh();
    }

    private RectTransform Box(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color? color = null)
    {
        var root = new GameObject(name, typeof(RectTransform));
        var rect = root.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        if (color.HasValue)
        {
            var image = root.AddComponent<Image>();
            image.color = color.Value;
            image.raycastTarget = false;
        }
        return rect;
    }

    private Text Label(string name, Transform parent, Vector2 position, Vector2 size, string text, int fontSize, Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var rect = Box(name, parent, new Vector2(0, 1), position, size);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = fontSize;
        label.color = color;
        label.text = text;
        RiftText.BindInitial(label,text);
        label.alignment = alignment;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        return label;
    }

    private Image[] Pips(Transform parent, string name, int count, Vector2 position, float width, Color color)
    {
        var result = new Image[count];
        float size = (width - (count - 1) * 6f) / count;
        for (int i = 0; i < count; i++)
            result[i] = Box(name + " " + (i + 1), parent, new Vector2(0,1), position + Vector2.right * i * (size + 6f), new Vector2(size, 10), color).GetComponent<Image>();
        return result;
    }

    private string Ui(string original,string localized) => run != null ? localized : original;
    private void Build()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var root = new GameObject("Gameplay HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.matchWidthOrHeight = 0.5f;
        var fpsPanel = Box("FPS counter", root.transform, new Vector2(1,0), new Vector2(-28,145), new Vector2(126,36), Ink);
        fpsText = Label("FPS value", fpsPanel, new Vector2(10,-4), new Vector2(106,28), RiftText.Get("gameplay.fps"), 17, Color.white, TextAnchor.MiddleRight);
        var vitals = Box("Vitals", root.transform, new Vector2(0,1), new Vector2(28,-28), new Vector2(310,145), Ink);
        vitalsAccent = Box("Vitals accent", vitals, new Vector2(0,1), Vector2.zero, new Vector2(3,145), Gold).GetComponent<Image>();
        healthText = Label("Health status", vitals, new Vector2(20,-14), new Vector2(270,28), "", 23, Color.white);
        healthPips = Pips(vitals, "Health pip", health != null ? health.MaximumHits : 5, new Vector2(20,-53), 270, Fire);
        if (progression != null && progression.UsesTalentPoints && GetComponent<PlayerRunSession>() != null)
        {
            var xpPanel = Box("Run progression", root.transform, new Vector2(0,1), new Vector2(28,-185), new Vector2(310,90), Ink);
            experienceText = Label("XP level points", xpPanel, new Vector2(16,-8), new Vector2(278,64), "", 16, Gold);
            var xpTrack = Box("XP track", xpPanel, new Vector2(0,1), new Vector2(16,-78), new Vector2(278,4), Muted);
            experienceFill = Fill("XP progress", xpTrack, Gold);
        }
        if (stamina != null && run != null)
        {
            var budget = Box("Sprint stamina", root.transform, new Vector2(0,1), new Vector2(28,-285), new Vector2(310,70), Ink);
            staminaText = Label("Stamina status", budget, new Vector2(16,-8), new Vector2(278,40), "", 16, Gold);
            var staminaTrack = Box("Stamina track", budget, new Vector2(0,1), new Vector2(16,-54), new Vector2(278,6), Muted);
            staminaFill = Fill("Stamina progress", staminaTrack, Gold);
            var progress = Box("Exploration status", root.transform, new Vector2(0,1), new Vector2(28,-365), new Vector2(310,60), Ink);
            explorationText = Label("Exploration counter", progress, new Vector2(16,-6), new Vector2(278,48), "", 15, Muted);
        }
        shieldText = Label("Shield protection", vitals, new Vector2(20,-75), new Vector2(270,23), "", 15, Muted);
        shieldPips = Pips(vitals, "Shield pip", Mathf.Max(3, shield != null ? shield.MaximumHits : 3), new Vector2(20,-112), 270, Shield);

        var inventory = Box("Inventory", root.transform, new Vector2(0,0), new Vector2(28,28), new Vector2(280,83), Ink);
        Label("Inventory title", inventory, new Vector2(16,-10), new Vector2(248,22), Ui(RiftText.Get("gameplay.inventory"),RiftText.Get("gameplay.inventory")), 13, Gold);
        inventoryText = Label("Inventory state", inventory, new Vector2(16,-36), new Vector2(248,34), "", 16, Color.white);
        if (potions != null)
        {
            var potionSlot = Box("Potion slot", root.transform, new Vector2(0,0), new Vector2(328,28), new Vector2(126,105), Ink);
            Box("Potion accent", potionSlot, new Vector2(0,1), Vector2.zero, new Vector2(126,3), Fire);
            potionKey = Label("Potion hotkey", potionSlot, new Vector2(8,-6), new Vector2(110,18), "H", 13, Gold, TextAnchor.MiddleRight);
            var potionArt = Box("Potion artwork", potionSlot, new Vector2(0,1), new Vector2(9,-26), new Vector2(32,36), Color.white).GetComponent<Image>();
            potionArt.sprite = MageUIArt.Icon("health-potion"); potionArt.preserveAspect = true;
            potionCount = Label("Potion count", potionSlot, new Vector2(44,-27), new Vector2(76,32), "x0", 22, Color.white);
            potionStatus = Label("Potion status", potionSlot, new Vector2(8,-67), new Vector2(110,34), RiftText.Get("gameplay.health_2_hp"), 12, Muted, TextAnchor.MiddleCenter);
        }
        var discovery = Box("Scroll discovery", root.transform, new Vector2(0.5f,1), new Vector2(0,-122), new Vector2(650,72), Ink);
        discoveryText = Label("Scroll discovery text", discovery, new Vector2(16,-6), new Vector2(618,60), "", 18, Gold, TextAnchor.MiddleCenter);

        bool expanded = skills != null && skills.SlotCount > 0;
        AddCard(root.transform, expanded ? -234 : -78, RiftText.Get("gameplay.firebolt"), "LMB", RiftText.Get("gameplay.hold_to_charge"), CombatHudGlyph.Symbol.Fire, Fire);
        AddCard(root.transform, expanded ? -156 : 0, RiftText.Get("gameplay.ice_spikes"), "Q", RiftText.Get("gameplay.special_attack"), CombatHudGlyph.Symbol.Ice, Ice);
        AddCard(root.transform, expanded ? -78 : 78, RiftText.Get("gameplay.magic_shield"), "R", RiftText.Get("gameplay.automatic_barrier"), CombatHudGlyph.Symbol.Shield, Shield);
        if(expanded) for(int i=0;i<skills.SlotCount;i++)
        {
            var skill=skills.Definition(i);
            var symbol=skill.type==MageSkillType.StoneWall ? CombatHudGlyph.Symbol.Wall : skill.type==MageSkillType.WindGust ? CombatHudGlyph.Symbol.Gust :
                skill.type==MageSkillType.GraspingRoots || skill.type==MageSkillType.ThornSpear ? CombatHudGlyph.Symbol.Roots :
                skill.type==MageSkillType.FireDragon ? CombatHudGlyph.Symbol.Fire : skill.type==MageSkillType.IcePrison ? CombatHudGlyph.Symbol.Ice :
                MageNewMagicContent.IsNew(skill.type) ? CombatHudGlyph.Symbol.Arcane : CombatHudGlyph.Symbol.Blink;
            AddCard(root.transform,i*78,skill.LocalizedName(),skills.KeyLabel(i),"",symbol,skill.color,skill.LocalizedShortName());
        }
        if (GetComponent<PlayerAbilityLoadout>() != null)
        {
            secondaryEmpty=Box("Second basic slot",root.transform,new Vector2(.5f,0),new Vector2(-198,28),new Vector2(run!=null?92:68,run!=null?112:84),Ink);
            secondaryKey=Label("Second basic hotkey",secondaryEmpty,new Vector2(4,-4),new Vector2(80,18),"RMB",12,Gold,TextAnchor.MiddleRight);
            Label("Second basic title",secondaryEmpty,new Vector2(4,-38),new Vector2(84,24),RiftText.Get("gameplay.basic_ii"),12,Muted,TextAnchor.MiddleCenter);
            secondaryState=Label("Second basic state",secondaryEmpty,new Vector2(4,-67),new Vector2(84,32),RiftText.Get("gameplay.level_10_2"),12,Gold,TextAnchor.MiddleCenter);
        }
        skillHint=Box("Skill aiming hint",root.transform,new Vector2(0.5f,0),new Vector2(0,185),new Vector2(610,38),Ink);
        skillHintText=Label("Skill aiming instructions",skillHint,new Vector2(12,-5),new Vector2(586,28),"",14,Gold,TextAnchor.MiddleCenter);

        prompt = Box("Interaction", root.transform, new Vector2(0.5f,0), new Vector2(0,132), new Vector2(360,44), Ink);
        promptText = Label("Interaction text", prompt, new Vector2(12,-7), new Vector2(336,30), "", 18, Color.white, TextAnchor.MiddleCenter);

        var controls = Box("Controls", root.transform, new Vector2(1,0), new Vector2(-28,28), new Vector2(285,105), Ink);
        Label("Controls title", controls, new Vector2(16,-10), new Vector2(253,22), RiftText.Get("gameplay.movement_actions"), 13, Gold);
        controlsText=Label("Controls text", controls, new Vector2(16,-38), new Vector2(253,52),
            GetComponent<PlayerRunSession>() != null ?
            RiftText.Get("gameplay.wasd_move_shift_sprint_space_jump_ctrl_roll_f_interact_rmb_cancel") :
            RiftText.Get("gameplay.wasd_move_shift_sprint_space_jump_esc_pause_change_skill_hotkeys_f"), 12, Muted);

        cursorPanel = Box("Cursor hint", root.transform, new Vector2(0.5f,1), new Vector2(0,-122), new Vector2(470,39), Ink);
        cursorText = Label("Cursor hint text", cursorPanel, new Vector2(12,-4), new Vector2(446,31), Ui(RiftText.Get("gameplay.click_to_aim_esc_menu"),RiftText.Get("gameplay.click_to_aim_esc_menu")), 15, Gold, TextAnchor.MiddleCenter);

        bossPanel = Box("Boss encounter", root.transform, new Vector2(0.5f,1), new Vector2(0,-28), new Vector2(440,80), Ink);
        bossText = Label("Boss name", bossPanel, new Vector2(16,-8), new Vector2(408,27), "MINE LORD", 19, Gold, TextAnchor.MiddleCenter);
        var track = Box("Boss health track", bossPanel, new Vector2(0,1), new Vector2(16,-42), new Vector2(408,8), new Color(0.14f,0.18f,0.25f));
        bossHealthFill = Fill("Boss health", track, Fire);
        bossShieldPips = Pips(bossPanel, "Boss shield", 6, new Vector2(16,-60), 408, Gold);

        reticle = new Image[5];
        var feedbackPanel = Box("Combat feedback", root.transform, new Vector2(0.5f,0.5f), new Vector2(0,-42), new Vector2(380,24), null);
        combatFeedbackText = Label("Combat feedback text", feedbackPanel, new Vector2(0,-1), new Vector2(380,22), "", 13, Color.white, TextAnchor.MiddleCenter);
        impactMarker = Box("Cover impact marker", root.transform, new Vector2(0.5f,0.5f), Vector2.zero, new Vector2(12,12), null);
        for(int edge=0;edge<4;edge++)
            Box("Cover edge",impactMarker,new Vector2(0.5f,0.5f),edge<2 ? new Vector2(edge==0?-6:6,0) : new Vector2(0,edge==2?-6:6),
                edge<2 ? new Vector2(2,12) : new Vector2(12,2),Gold);
        Vector2[] positions = { new Vector2(-10,0), new Vector2(10,0), new Vector2(0,-10), new Vector2(0,10), Vector2.zero };
        for (int i = 0; i < 5; i++)
        {
            var rect = Box("Aim reticle " + i, root.transform, new Vector2(0.5f,0.5f), positions[i], i < 2 ? new Vector2(6,2) : i < 4 ? new Vector2(2,6) : new Vector2(3,3), Color.white);
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = Vector2.one;
            reticle[i] = rect.GetComponent<Image>();
        }

        deathPanel = Box("Defeat overlay", root.transform, new Vector2(0.5f,0.5f), Vector2.zero, new Vector2(540,160), Ink);
        Label("Defeat title", deathPanel, new Vector2(20,-23), new Vector2(500,46), Ui("DEFEATED","DERROTA"), 34, Fire, TextAnchor.MiddleCenter);
        deathText = Label("Defeat countdown", deathPanel, new Vector2(20,-84), new Vector2(500,42), "", 18, Color.white, TextAnchor.MiddleCenter);
    }

    private Image Fill(string name, RectTransform track, Color color)
    {
        var fill = Box(name, track, new Vector2(0,0.5f), Vector2.zero, track.sizeDelta, color).GetComponent<Image>();
        return fill;
    }

    private void AddCard(Transform parent, float x, string title, string key, string subtitle, CombatHudGlyph.Symbol symbol, Color color, string shortTitle = null)
    {
        var panel = Box(title, parent, new Vector2(0.5f,0), new Vector2(x,28), new Vector2(68,84), Ink);
        var edge = panel.gameObject.AddComponent<Outline>();
        edge.effectColor = new Color(color.r, color.g, color.b, 0.45f);
        edge.effectDistance = Vector2.one;
        Box("Accent", panel, new Vector2(0,1), Vector2.zero, new Vector2(68,2), color);
        var glyph = Box("Spell glyph", panel, new Vector2(0,1), new Vector2(20,-9), new Vector2(28,30)).gameObject.AddComponent<CombatHudGlyph>();
        glyph.symbol = symbol;
        glyph.Artwork = MageUIArt.Symbol(symbol);
        glyph.color = color;
        glyph.raycastTarget = false;
        var keyText = Label("Key binding", panel, new Vector2(2,-4), new Vector2(64,15), key, 10, Color.white, TextAnchor.MiddleRight);
        Label("Spell title", panel, new Vector2(4,-43), new Vector2(60,13), shortTitle != null ? Ui(shortTitle,MageUITheme.Caption(shortTitle)) : (symbol == CombatHudGlyph.Symbol.Fire ? Ui(RiftText.Get("gameplay.fire"),RiftText.Get("gameplay.fire")) : symbol == CombatHudGlyph.Symbol.Ice ? Ui(RiftText.Get("gameplay.ice"),RiftText.Get("gameplay.ice")) : Ui(RiftText.Get("gameplay.shield_2"),RiftText.Get("gameplay.shield_2"))), 10, Muted, TextAnchor.MiddleCenter);
        var status = Label("Spell state", panel, new Vector2(4,-57), new Vector2(60,18), Ui(RiftText.Get("content.ready"),RiftText.Get("content.ready")), 13, color, TextAnchor.MiddleCenter);
        var rankText = Label("Skill rank", panel, new Vector2(4,-74), new Vector2(60,10), "", 9, Gold, TextAnchor.MiddleCenter);
        var track = Box("Cooldown track", panel, new Vector2(0,0), new Vector2(6,5), new Vector2(56,2), new Color(0.16f,0.2f,0.28f));
        var frame=run!=null?MageUIFrame.Attach(panel,MageUIFrame.Style.Skill,color):null;
        if(frame!=null)panel.Find("Accent").gameObject.SetActive(false);
        var fill=Fill("Cooldown progress",track,color);
        string defensiveId = run!=null ? symbol==CombatHudGlyph.Symbol.Shield ? SkillProgressionDefinition.Shield : symbol==CombatHudGlyph.Symbol.Blink ? "blink-step" : null : null;
        var visual=run!=null?MageSkillSlot.Create(panel,glyph,keyText,status,defensiveId!=null?MageSkillSlot.DefenseSize:MageSkillSlot.Size):null;
        if(visual!=null)track.gameObject.SetActive(false);
        cards.Add(new Card { panel = panel, rank = rankText, key = keyText, state = status, fill = fill, glyph = glyph, color = color, frame=frame, visual=visual, defensiveId=defensiveId });
    }

    private void Start()
    {
        if (caster == null || caster.ArcaneAction == null || canvas == null) return;
        arcaneCard = cards.Count;
        AddCard(canvas.transform, 0, RiftText.Get("gameplay.arcane_bolt"), "C", RiftText.Get("gameplay.hold_for_three_bolts"), CombatHudGlyph.Symbol.Arcane, new Color(0.7f, 0.35f, 1), Ui(RiftText.Get("gameplay.arcane"),RiftText.Get("gameplay.arcane")));
        if(run!=null && GetComponent<MageHudPresentation>()==null) gameObject.AddComponent<MageHudPresentation>();
    }

    private void LateUpdate()
    {
        RefreshFPS();
        Refresh();
    }

    private void RefreshFPS()
    {
        // Use real frame time so pause and slow motion do not distort the reading.
        float elapsed = Time.unscaledDeltaTime;
        if (fpsText == null || elapsed <= 0) return;
        fpsSampleTime += elapsed;
        fpsSampleFrames++;
        if (fpsSampleTime < 0.25f) return;
        fpsText.text = RiftText.Get("gameplay.fps_2") + Mathf.RoundToInt(fpsSampleFrames / fpsSampleTime);
        fpsSampleTime = 0;
        fpsSampleFrames = 0;
    }

    private string CardSkillId(int i) => i == arcaneCard ? SkillProgressionDefinition.Arcane : i == 0 ? SkillProgressionDefinition.Fire :
        i == 1 ? SkillProgressionDefinition.Ice : i == 2 ? SkillProgressionDefinition.Shield : skills.Definition(i-3)?.progression?.skillId;

    private void Refresh()
    {
        if (canvas == null) return;
        if (potionCount != null)
        {
            potionCount.text = "x" + potions.HealthPotions;
            potionKey.text = PlayerPauseMenu.BindingLabel(potions.UseAction, "H");
            potionStatus.text = RiftText.Get("gameplay.health_2_hp_2") + (potions.HealthPotions == 0 ? RiftText.Get("gameplay.no_potions") : health.IsDead ? RiftText.Get("gameplay.defeated") : health.RemainingHits == health.MaximumHits ? RiftText.Get("gameplay.full_health") : RiftText.Get("gameplay.use"));
            potionCount.color = potions.CanUse ? Color.white : Muted;
        }
        if (staminaText != null)
        {
            staminaText.text = Ui(RiftText.Get("gameplay.stamina_2"),RiftText.Get("gameplay.stamina_2")) + Mathf.CeilToInt(stamina.Current) + "/100" + (stamina.Exhausted ? RiftText.Get("gameplay.recovering_stamina") : RiftText.Get("gameplay.shift_sprint"));
            staminaFill.rectTransform.sizeDelta = new Vector2(278f * stamina.Current / SprintStaminaState.Maximum, 6);
            float time = run.ExplorationCompletedAt >= 0 ? run.ExplorationCompletedAt : run.ElapsedSeconds;
            explorationText.text = GetComponent<EndlessArenaController>() is EndlessArenaController arena ? arena.HudStatus : RiftText.Get("gameplay.encounters") + run.CompletedEncounters + "/5\n" +
                (run.ExplorationCompletedAt >= 0 ? RiftText.Get("gameplay.exploration") : RiftText.Get("gameplay.time")) + Mathf.FloorToInt(time / 60).ToString("00") + ":" + Mathf.FloorToInt(time % 60).ToString("00");
        }
        if (experienceText != null)
        {
            bool capped = progression.Level == progression.MaximumLevel;
            experienceText.text = Ui(RiftText.Get("gameplay.level"),RiftText.Get("gameplay.level")) + progression.Level + "/" + progression.MaximumLevel +
                (capped ? RiftText.Get("gameplay.max_2") : RiftText.Get("gameplay.xp") + progression.ExperienceInLevel + "/" + progression.ExperienceToNextLevel) +
                RiftText.Get("gameplay.points") + progression.AvailableTalentPoints + RiftText.Get("gameplay.esc_talents_and_abilities");
            experienceFill.rectTransform.sizeDelta = new Vector2(278f * (capped ? 1f : (float)progression.ExperienceInLevel/progression.ExperienceToNextLevel), 4);
        }
        if (progression != null)
        {
            int visible = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                int rank = i == arcaneCard ? progression.Rank(SkillProgressionDefinition.Arcane) : i == 0 ? progression.Rank(SkillProgressionDefinition.Fire) : i == 1 ? progression.Rank(SkillProgressionDefinition.Ice) :
                    i == 2 ? progression.Rank(SkillProgressionDefinition.Shield) : skills.Rank(i-3);
                string id = CardSkillId(i);
                cards[i].glyph.Artwork = MageUIArt.Icon(id) ?? MageUIArt.Symbol(cards[i].glyph.symbol);
                bool equipped = rank > 0 && PlayerAbilityLoadout.Allows(gameObject, id);
                cards[i].panel.gameObject.SetActive(equipped || cards[i].defensiveId!=null);
                if(cards[i].defensiveId!=null)
                    cards[i].panel.anchoredPosition=MageSkillSlot.DefensePosition(id==SkillProgressionDefinition.Shield?0:1);
                cards[i].rank.text = RiftText.Get("gameplay.rank_2") + rank;
                if (equipped) visible++;
            }
            int position = 0;
            var loadout = GetComponent<PlayerAbilityLoadout>();
            if (loadout == null)
            {
                foreach (var card in cards) if (card.panel.gameObject.activeSelf)
                    card.panel.anchoredPosition = new Vector2((position++ - (visible-1)*0.5f)*78, 28);
            }
            else for (int slot = -2; slot < PlayerAbilityLoadout.CommonSlotCount; slot++)
            {
                string id = slot == -2 ? loadout.Primary : slot == -1 ? (loadout.HasSecondary ? loadout.Secondary : null) : loadout.Common(slot);
                if (id == null) continue;
                for (int i = 0; i < cards.Count; i++)
                    if (CardSkillId(i) == id && cards[i].panel.gameObject.activeSelf)
                        cards[i].panel.anchoredPosition = run!=null ? MageSkillSlot.Position(slot+3) : new Vector2((position++ - (visible-1)*0.5f)*78, 28);
            }
            if (secondaryEmpty != null)
            {
                secondaryEmpty.gameObject.SetActive(loadout != null && !loadout.HasSecondary);
                secondaryKey.text=PlayerPauseMenu.BindingLabel(GetComponent<PlayerSlotHotkeys>()?.Secondary,"RMB");
                if(run==null)secondaryState.text=loadout != null && loadout.SecondaryUnlocked ? RiftText.Get("gameplay.empty_esc_abilities") : RiftText.Get("gameplay.level_10_2");
            }
        }
        bool checkpointNotice = run != null && Time.unscaledTime < run.CheckpointNoticeUntil;
        discoveryText.transform.parent.gameObject.SetActive(checkpointNotice || progression != null && Time.unscaledTime < progression.DiscoveryUntil);
        string discovery=checkpointNotice ? run.CheckpointMessage : progression?.LastDiscovery ?? "";
        if(discovery!=discoverySource) { discoverySource=discovery; discoveryLocalized=run!=null?MageUITheme.Description(discovery):discovery; }
        discoveryText.text = discoveryLocalized ?? "";
        cards[0].key.text = PlayerPauseMenu.BindingLabel(caster?.BasicAction, "LMB");
        cards[1].key.text = PlayerPauseMenu.BindingLabel(caster?.IceAction, "Q");
        cards[2].key.text = PlayerPauseMenu.BindingLabel(shield?.ShieldAction, "R");
        if (skills != null) for (int i = 0; i < skills.SlotCount; i++) cards[i+3].key.text = skills.KeyLabel(i);
        if (arcaneCard >= 0)
        {
            cards[arcaneCard].key.text = PlayerPauseMenu.BindingLabel(caster.ArcaneAction, "C");
            UpdateCard(cards[arcaneCard], caster.ArcaneCooldownRemaining, caster.ArcaneCooldownDuration, caster.IsArcaneCasting ? caster.ArcaneChargeFraction >= 1 ? Ui(RiftText.Get("gameplay.3x_ready"),RiftText.Get("gameplay.3x_ready")) : Mathf.FloorToInt(caster.ArcaneChargeFraction * 100) + "%" : null);
        }
        bool dead = health != null && health.IsDead;
        int hp = health != null ? health.RemainingHits : 5;
        if (hp < previousHealth) damageUntil = Time.time + 0.5f;
        previousHealth = hp;
        healthText.text = (hp <= 1 && !dead ? Ui(RiftText.Get("gameplay.low_health"),RiftText.Get("gameplay.low_health")) : Ui(RiftText.Get("gameplay.health"),RiftText.Get("gameplay.health"))) + "   " + hp + " / " + healthPips.Length;
        healthText.color = hp <= 1 ? Fire : Color.white;
        vitalsAccent.color = Time.time < damageUntil ? Fire : Gold;
        SetPips(healthPips, hp, Fire);
        int protectedHits = shield != null ? shield.RemainingHits : 0;
        shieldText.text = protectedHits > 0 ? Ui(RiftText.Get("gameplay.shield_3"),RiftText.Get("gameplay.shield_3")) + protectedHits + Ui(RiftText.Get("gameplay.hits"),RiftText.Get("gameplay.hits")) +
            RiftText.Get("gameplay.barrier_active") : Ui(RiftText.Get("gameplay.shield_not_cast"),RiftText.Get("gameplay.shield_not_cast"));
        shieldText.color = protectedHits > 0 ? Shield : Muted;
        SetPips(shieldPips, protectedHits, Shield);
        inventoryText.text = carry != null && (carry.HasRedKey || carry.HasStone)
            ? (carry.HasRedKey ? Ui(RiftText.Get("gameplay.red_key"),RiftText.Get("gameplay.red_key")) : Ui(RiftText.Get("gameplay.no_key"),RiftText.Get("gameplay.no_key"))) + (carry.HasStone ? Ui(RiftText.Get("gameplay.stone"),RiftText.Get("gameplay.stone")) : Ui(RiftText.Get("gameplay.empty_hands"),RiftText.Get("gameplay.empty_hands"))) : Ui(RiftText.Get("gameplay.empty_hands_2"),RiftText.Get("gameplay.empty_hands_2"));
        UpdateCard(cards[0], caster != null ? caster.BasicCooldownRemaining : 0f, caster != null ? caster.BasicCooldownDuration : 1f,
            caster != null && caster.IsCharging ? caster.ChargeFraction >= 1 ? Ui(RiftText.Get("gameplay.2x_ready"),RiftText.Get("gameplay.2x_ready")) : Mathf.FloorToInt(caster.ChargeFraction * 100) + "%" : caster != null && caster.IsCasting && !caster.IsIceCasting && !caster.IsArcaneCasting ? "CASTING" : null);
        if(caster!=null && caster.IsCharging)
            cards[0].fill.rectTransform.sizeDelta=new Vector2((run!=null?80f:56f)*caster.ChargeFraction,2);
        UpdateCard(cards[1], caster != null ? caster.IceCooldownRemaining : 0f, caster != null ? caster.IceCooldownDuration : 3f,
            caster != null && caster.GatheredIceSpikes > 0 ? caster.GatheredIceSpikes + "/3" : caster != null && caster.IsIceCasting ? "CASTING" : null);
        if(caster!=null && caster.GatheredIceSpikes>0)
            cards[1].fill.rectTransform.sizeDelta=new Vector2((run!=null?80f:56f)*caster.GatheredIceSpikes/caster.MaximumIceSpikes,2);
        UpdateCard(cards[2], shield != null ? shield.CooldownRemaining : 0f, shield != null ? shield.CooldownDuration : 120f,
            shield != null && shield.IsCasting ? "CASTING" : shield != null && shield.IsActive ? "ACTIVE" : null);
        if(skills!=null) for(int i=0;i<skills.SlotCount;i++)
            UpdateCard(cards[i+3],skills.CooldownRemaining(i),skills.Definition(i).cooldown,
                skills.SelectedSlot==i ? skills.IsHoldingRock ? "SEGURANDO" : skills.IsTargeting ? "AIM" : "CASTING" : null);
        skillHint.gameObject.SetActive(!dead && (skills!=null && (skills.IsTargeting || skills.IsHoldingRock) || caster!=null && (caster.IsCharging || caster.GatheredIceSpikes>0)));
        if(caster!=null && caster.GatheredIceSpikes>0)
        {
            skillHintText.text=RiftText.Get("gameplay.ice_2")+caster.GatheredIceSpikes+RiftText.Get("gameplay.of") + caster.MaximumIceSpikes + RiftText.Get("gameplay.spikes_release") + PlayerPauseMenu.BindingLabel(caster.IceAction) + RiftText.Get("gameplay.to_fire_rmb_cancel")+
                (caster.GatheredIceSpikes==3 ? RiftText.Get("gameplay.1s_freeze") : "");
            skillHintText.color=Ice;
            if(run!=null) skillHintText.text=RiftText.Get("gameplay.ice_2")+caster.GatheredIceSpikes+"/"+caster.MaximumIceSpikes+RiftText.Get("gameplay.spikes_release_2")+PlayerPauseMenu.BindingLabel(caster.IceAction)+RiftText.Get("content.rmb_cancels");
        }
        if(caster!=null && caster.IsCharging)
        {
            skillHintText.text=(caster.ChargeFraction>=1 ? RiftText.Get("gameplay.fireball_fully_charged_2x_damage") : RiftText.Get("gameplay.fireball_hold") + PlayerPauseMenu.BindingLabel(caster.BasicAction) + RiftText.Get("gameplay.to_charge"))+RiftText.Get("gameplay.release_to_fire_rmb_cancel");
            skillHintText.color=Fire;
            if(run!=null) skillHintText.text=(caster.ChargeFraction>=1?RiftText.Get("gameplay.fire_full_charge_damage_x2"):RiftText.Get("gameplay.fire_hold")+PlayerPauseMenu.BindingLabel(caster.BasicAction)+RiftText.Get("gameplay.to_charge_2"))+RiftText.Get("gameplay.release_to_cast_rmb_cancels");
        }
        if(skills!=null && skills.IsTargeting)
        {
            skillHintText.text=skills.Definition(skills.SelectedSlot).LocalizedName().ToUpperInvariant()+" / "+skills.TargetMessage+RiftText.Get("gameplay.rmb_cancel")+
                (skills.Definition(skills.SelectedSlot).type==MageSkillType.StoneWall ? RiftText.Get("gameplay.x_rotate") : "");
            skillHintText.color=skills.TargetValid ? Gold : Fire;
        }
        if(skills!=null && skills.IsHoldingRock)
        {
            skillHintText.text=RiftText.Get("gameplay.rock_impact_release")+skills.KeyLabel(skills.SelectedSlot)+RiftText.Get("gameplay.to_throw_rmb_cancels");
            skillHintText.color=Gold;
        }
        string interaction = interactor != null && interactor.HasTarget ? interactor.InteractionLabel : carry != null && carry.HasStone ? RiftText.Get("gameplay.drop_stone") : null;
        string contextKey=PlayerSlotHotkeys.ContextLabel(gameObject);
        skillHintText.text=skillHintText.text.Replace("RMB",contextKey);
        shieldText.text=shieldText.text.Replace("RMB",contextKey);
        cards[2].state.text=cards[2].state.text.Replace("RMB",contextKey);
        if(controlsText!=null && run!=null)controlsText.text=RiftText.Get("gameplay.wasd_move_shift_sprint_space_jump_ctrl_roll_f_interact")+contextKey+RiftText.Get("gameplay.cancel_2");
        prompt.gameObject.SetActive(!dead && interaction != null);
        promptText.text = "[ F ]  " + interaction;
        bool aiming = Cursor.lockState == CursorLockMode.Locked && !dead;
        var feedback = caster != null ? caster.Feedback : null;
        bool confirming = feedback != null && feedback.IsVisible;
        Color confirmationColor = confirming ? feedback.Kind==CombatFeedbackKind.Shield ? Shield : feedback.Kind==CombatFeedbackKind.Frozen ? Ice : feedback.Kind==CombatFeedbackKind.Blocked ? Fire : Gold : Color.white;
        string confirmation = !confirming ? "" : feedback.Kind==CombatFeedbackKind.Shield ? Ui(RiftText.Get("gameplay.shield_absorbed"),RiftText.Get("gameplay.shield_absorbed")) : feedback.Kind==CombatFeedbackKind.Frozen ? Ui(RiftText.Get("gameplay.frozen_1s"),RiftText.Get("gameplay.frozen_1s")) : feedback.Kind==CombatFeedbackKind.Blocked ? Ui(RiftText.Get("gameplay.cast_blocked"),RiftText.Get("gameplay.cast_blocked")) : feedback.Kind==CombatFeedbackKind.ChargedHit ? Ui(RiftText.Get("gameplay.charged_hit"),RiftText.Get("gameplay.charged_hit")) : Ui(RiftText.Get("gameplay.hit"),RiftText.Get("gameplay.hit"));
        combatFeedbackText.gameObject.SetActive(aiming && caster != null && (confirming || !string.IsNullOrEmpty(caster.AimStatus)));
        combatFeedbackText.text=confirming ? confirmation : caster != null ? caster.AimStatus : "";
        combatFeedbackText.color=confirming ? confirmationColor : caster!=null && caster.IsAimBlocked ? Fire : Shield;
        bool coverMarker=aiming && caster!=null && caster.IsAimBlocked && Vector3.Distance(caster.FlightImpactPoint,caster.AimPoint)>0.4f;
        impactMarker.gameObject.SetActive(coverMarker);
        if(coverMarker)
        {
            var aimCamera=caster.AimCamera;
            var point=aimCamera.WorldToViewportPoint(caster.FlightImpactPoint);
            impactMarker.gameObject.SetActive(point.z>0 && point.x>=0 && point.x<=1 && point.y>=0 && point.y<=1);
            impactMarker.anchoredPosition=new Vector2((point.x-0.5f)*((RectTransform)canvas.transform).rect.width,(point.y-0.5f)*((RectTransform)canvas.transform).rect.height);
        }
        cursorPanel.gameObject.SetActive(!aiming && !dead);
        for (int i = 0; i < reticle.Length; i++)
        {
            reticle[i].gameObject.SetActive(aiming && caster != null && caster.ShowCrosshair);
            reticle[i].color = skills!=null && skills.IsTargeting ? skills.TargetValid ? Gold : Fire : caster != null && caster.IsAimBlocked ? Fire : Color.white;
            if(confirming && feedback.Kind!=CombatFeedbackKind.Blocked)reticle[i].color=confirmationColor;
            reticle[i].rectTransform.localScale=Vector3.one*(confirming ? 1.2f : 1f);
        }
        if (Time.time >= nextBossSearch)
        {
            nextBossSearch = Time.time + 0.5f;
            boss = null;
            float nearestBoss = float.PositiveInfinity;
            foreach (var enemy in FindObjectsByType<EnemyHealth>())
                if (enemy.IsBoss && !enemy.IsDead && enemy.gameObject.scene == gameObject.scene)
                {
                    float distance = (enemy.transform.position - transform.position).sqrMagnitude;
                    if (distance < nearestBoss) { nearestBoss = distance; boss = enemy; }
                }
        }
        bool showBoss = boss != null && !boss.IsDead && !dead && Vector3.Distance(transform.position, boss.transform.position) < 40f;
        bossPanel.gameObject.SetActive(showBoss);
        if (showBoss)
        {
            bossText.text = boss.DisplayName + "   " + boss.Health.ToString("0.#",RiftText.Culture) + " / " + boss.MaximumHealth;
            bossHealthFill.rectTransform.sizeDelta = new Vector2(408f * boss.Health / boss.MaximumHealth,8);
            SetPips(bossShieldPips, boss.GetComponent<EnemyShield>()?.RemainingHits ?? 0, Gold);
        }
        deathPanel.gameObject.SetActive(dead && GetComponent<EndlessArenaController>() == null);
        if (dead) deathText.text = (run != null && run.HasCheckpoint ? RiftText.Get("gameplay.returning_to_checkpoint_in") : Ui(RiftText.Get("gameplay.encounter_resets_in"),RiftText.Get("gameplay.retrying_in"))) + Mathf.CeilToInt(health.RestartRemaining) + "s";
        // Taunt has no cooldown or gameplay effect; its state belongs in the hint.
        if (!dead && animationDriver != null && animationDriver.IsTaunting) { prompt.gameObject.SetActive(true); promptText.text = Ui(RiftText.Get("gameplay.taunting_move_or_attack_to_stop"),RiftText.Get("gameplay.taunting_move_or_attack_to_stop_2")); }
    }

    private static void SetPips(Image[] images, int active, Color color)
    {
        for (int i = 0; i < images.Length; i++) images[i].color = i < active ? color : new Color(0.15f,0.19f,0.25f);
    }

    private void UpdateCard(Card card, float remaining, float duration, string action)
    {
        bool locked=card.defensiveId!=null && progression.Rank(card.defensiveId)==0;
        if(card.frame!=null)card.frame.SetState(card.color,action!=null,locked || remaining>0f&&action==null);
        // The icon overlay owns this same Text. Writing the legacy status first
        // changed it twice every frame, forcing mesh rebuilds even while idle.
        if(card.visual==null)
        {
            int seconds = Mathf.CeilToInt(remaining);
            card.state.text = action != null ? action=="CASTING" ? Ui(RiftText.Get("gameplay.cast"),RiftText.Get("gameplay.cast")) : action : remaining > 0.01f ? (remaining >= 60f ? seconds / 60 + ":" + (seconds % 60).ToString("00") : remaining.ToString("0.0",RiftText.Culture) + "s") : Ui(RiftText.Get("content.ready"),RiftText.Get("content.ready"));
            card.state.color = remaining > 0f && action == null ? Muted : card.color;
        }
        card.fill.rectTransform.sizeDelta = new Vector2((run!=null?80f:56f) * (1f - Mathf.Clamp01(remaining / Mathf.Max(0.1f,duration))), run!=null?3:2);
        card.glyph.color = remaining > 0f ? Color.Lerp(card.color, Muted, 0.55f) : card.color;
        card.glyph.ArtworkTint = locked || remaining > 0f ? new Color(.55f,.55f,.55f,1) : Color.white;
        if(card.visual!=null)card.visual.SetState(remaining,duration,isLocked:locked,action:action);
    }

    private void OnDisable() { if (canvas != null) canvas.gameObject.SetActive(false); }
    private void OnEnable() { if (canvas != null) canvas.gameObject.SetActive(true); }
}
