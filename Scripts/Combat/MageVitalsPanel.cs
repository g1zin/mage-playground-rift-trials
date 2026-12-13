using UnityEngine;
using UnityEngine.UI;

// Presentation only: reads the same combat and progression state as the HUD.
[DefaultExecutionOrder(360)]
[DisallowMultipleComponent]
public sealed class MageVitalsPanel : MonoBehaviour
{
    static readonly Color Life=new Color(.92f,.055f,.12f);
    static readonly Color Guard=new Color(.10f,.31f,1f);
    static readonly Color Breath=new Color(.20f,.72f,.56f);
    static readonly Color Frost=new Color(.35f,.80f,1);
    RectTransform panel;
    MageUIFrame frame;
    MageResourceOrb lifeBar,shieldBar;
    MageResourceBar staminaBar,xpBar;
    Text levelNumber;
    Text lifeLabel,lifeValue,shieldLabel,shieldValue,staminaLabel,staminaValue,levelLabel,xpValue;
    PlayerCombatHealth health;
    PlayerMagicShield shield;
    PlayerStamina stamina;
    PlayerSkillProgression progression;
    MageUltimateEffect ultimate;
    int previousHealth;
    float damageUntil;
    public bool Applied => panel!=null;

    void Start()
    {
        health=GetComponent<PlayerCombatHealth>();shield=GetComponent<PlayerMagicShield>();
        stamina=GetComponent<PlayerStamina>();progression=GetComponent<PlayerSkillProgression>();
        previousHealth=health.RemainingHits;
        var canvas=GetComponent<PlayerGameplayHUD>().HudCanvas;
        float rowWidth=MageSkillSlot.RowWidth, orbSize=92, orbGap=12;
        float width=rowWidth+2*(orbSize+orbGap), rightOrb=width-orbSize;
        panel=MageUI.Panel(canvas.transform,"Mage resources",new Vector2(0,12),new Vector2(width,112),MageUITheme.Panel);
        panel.anchorMin=panel.anchorMax=new Vector2(.5f,0);panel.pivot=new Vector2(.5f,0);
        panel.SetAsFirstSibling();
        panel.GetComponent<Image>().raycastTarget=false;
        frame=MageUIFrame.Attach(panel,MageUIFrame.Style.HudRail,MageUITheme.Gold);frame.raycastTarget=false;
        lifeBar=Rect("Resource health orb",panel,new Vector2(0,-12),new Vector2(orbSize,orbSize)).gameObject.AddComponent<MageResourceOrb>();lifeBar.raycastTarget=false;
        shieldBar=Rect("Resource shield orb",panel,new Vector2(rightOrb,-12),new Vector2(orbSize,orbSize)).gameObject.AddComponent<MageResourceOrb>();shieldBar.raycastTarget=false;
        lifeLabel=Label("Resource health caption",new Vector2(-34,10),new Vector2(160,18),13);
        lifeLabel.alignment=TextAnchor.MiddleCenter;Shadow(lifeLabel);
        lifeValue=Label("Resource health value",new Vector2(0,-64),new Vector2(orbSize,24),18);
        lifeValue.alignment=TextAnchor.MiddleCenter;Shadow(lifeValue);
        shieldLabel=Label("Resource shield caption",new Vector2(rightOrb-34,10),new Vector2(160,18),13);
        shieldLabel.alignment=TextAnchor.MiddleCenter;Shadow(shieldLabel);
        shieldValue=Label("Resource shield value",new Vector2(rightOrb,-64),new Vector2(orbSize,24),15);
        shieldValue.alignment=TextAnchor.MiddleCenter;Shadow(shieldValue);
        var breathPanel=Rect("Resource stamina frame",panel,new Vector2(orbSize+orbGap,-12),new Vector2(rowWidth,6));
        staminaLabel=Label("Resource stamina caption",new Vector2(0,15),new Vector2(126,14),10,false,breathPanel);
        staminaValue=Label("Resource stamina value",new Vector2(rowWidth-64,15),new Vector2(64,14),10,true,breathPanel);
        staminaBar=Bar("Resource stamina bar",Vector2.zero,new Vector2(rowWidth,6),breathPanel);
        var xpPanel=MageUI.Panel(canvas.transform,"Mage experience",new Vector2(28,-28),new Vector2(330,76),MageUITheme.Panel);
        xpPanel.anchorMin=xpPanel.anchorMax=xpPanel.pivot=new Vector2(0,1);xpPanel.GetComponent<Image>().raycastTarget=false;
        MageUIFrame.Attach(xpPanel,MageUIFrame.Style.HudPanel,MageUITheme.Gold).raycastTarget=false;
        levelNumber=Label("Resource level number",new Vector2(14,-14),new Vector2(48,48),28,false,xpPanel);levelNumber.alignment=TextAnchor.MiddleCenter;levelNumber.color=MageUITheme.Gold;
        levelLabel=Label("Resource level",new Vector2(78,-9),new Vector2(234,24),14,false,xpPanel);
        xpValue=Label("Resource experience value",new Vector2(78,-52),new Vector2(234,18),12,true,xpPanel);
        xpBar=Bar("Resource experience bar",new Vector2(78,-39),new Vector2(234,9),xpPanel);
        Refresh();
    }
    static RectTransform Rect(string name,Transform parent,Vector2 position,Vector2 size)
    {
        var node=new GameObject(name,typeof(RectTransform));var rect=node.GetComponent<RectTransform>();
        rect.SetParent(parent,false);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);
        rect.anchoredPosition=position;rect.sizeDelta=size;return rect;
    }
    Text Label(string name,Vector2 position,Vector2 size,int fontSize,bool right=false,Transform parent=null)
    {
        var text=Rect(name,parent!=null?parent:panel,position,size).gameObject.AddComponent<Text>();
        text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=fontSize;
        text.alignment=right?TextAnchor.MiddleRight:TextAnchor.MiddleLeft;
        text.color=MageUITheme.Muted;text.raycastTarget=false;text.horizontalOverflow=HorizontalWrapMode.Overflow;
        text.verticalOverflow=VerticalWrapMode.Truncate;return text;
    }
    static void Shadow(Text text)
    {
        var shadow=text.gameObject.AddComponent<Outline>();shadow.effectColor=new Color(0,0,0,.9f);shadow.effectDistance=new Vector2(1,-1);
    }
    MageResourceBar Bar(string name,Vector2 position,Vector2 size,Transform parent=null)
    {
        var bar=Rect(name,parent!=null?parent:panel,position,size).gameObject.AddComponent<MageResourceBar>();
        bar.raycastTarget=false;return bar;
    }
    void LateUpdate(){if(panel!=null)Refresh();}
    void Refresh()
    {
        int hp=health.RemainingHits;
        if(hp<previousHealth)damageUntil=Time.time+.45f;
        previousHealth=hp;
        bool low=hp<=1 && !health.IsDead;
        lifeLabel.text=health.IsDead?RiftText.Get("gameplay.defeated"):low?RiftText.Get("gameplay.low_health"):RiftText.Get("gameplay.health");
        lifeLabel.color=low?new Color(1,.57f,.38f):MageUITheme.Gold;
        lifeValue.text=hp+" / "+health.MaximumHits;lifeValue.color=Color.white;
        lifeBar.SetState((float)hp/health.MaximumHits,Time.time<damageUntil?new Color(1,.16f,.12f):Life);
        frame.SetState(Time.time<damageUntil?Life:MageUITheme.Gold,Time.time<damageUntil);
        if(ultimate==null)ultimate=GetComponent<MageUltimateEffect>();
        bool frost=ultimate!=null && ultimate.HasFrostProtection;
        int charges=shield!=null?shield.RemainingHits:0,max=shield!=null?shield.MaximumHits:1;
        shieldLabel.text=frost?RiftText.Get("gameplay.ice_barrier"):shield!=null && shield.IsRaised?RiftText.Get("gameplay.guarding"):RiftText.Get("gameplay.shield_2");
        shieldLabel.color=frost?Frost:new Color(.65f,.80f,1);
        shieldValue.text=frost?RiftText.Get("gameplay.protected"):shield!=null && shield.IsCasting?"…":charges+" / "+max;
        shieldValue.color=frost||charges>0?Color.white:MageUITheme.Muted;
        shieldBar.SetState(frost?1:(float)charges/max,frost?Frost:Guard);
        bool exhausted=stamina!=null && stamina.Exhausted;
        staminaLabel.text=exhausted?RiftText.Get("gameplay.recovering"):RiftText.Get("gameplay.stamina");
        staminaLabel.gameObject.SetActive(exhausted);
        staminaLabel.color=exhausted?new Color(1,.72f,.32f):MageUITheme.Muted;
        staminaValue.text=Mathf.CeilToInt(stamina!=null?stamina.Current:0)+" / 100";
        staminaValue.gameObject.SetActive(stamina!=null && stamina.Current<SprintStaminaState.Maximum);
        staminaBar.SetState(stamina!=null?stamina.Current/SprintStaminaState.Maximum:0,exhausted?new Color(.90f,.58f,.20f):Breath);
        bool capped=progression!=null && progression.Level>=progression.MaximumLevel;
        int points=progression!=null?progression.AvailableTalentPoints:0;
        levelNumber.text=(progression!=null?progression.Level:1).ToString();
        levelLabel.text=RiftText.Get("gameplay.level")+(progression!=null?progression.Level:1)+(points>0?"  ·  +"+points+RiftText.Get("gameplay.talent")+(points>1?"S":""):"");
        levelLabel.color=MageUITheme.Gold;
        xpValue.text=capped?RiftText.Get("gameplay.max"):(progression!=null?progression.ExperienceInLevel+" / "+progression.ExperienceToNextLevel:"0 / 0")+" XP";
        xpBar.SetState(capped?1:progression!=null && progression.ExperienceToNextLevel>0?(float)progression.ExperienceInLevel/progression.ExperienceToNextLevel:0,MageUITheme.Gold);
    }
}
