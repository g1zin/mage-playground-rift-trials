using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed class MageSelectionManager : MonoBehaviour
{
    [SerializeField] private MageSpecializationData[] specializations;
    [SerializeField] private string gameplayScene = "Assets/Scenes/MagePlayground_01.unity";
    private Transform root;
    private GameObject home, selection, guide, guideReturnScreen, guideReturnFocus;
    private Text guideTitle, guideBody, guidePageLabel;
    private int guidePage;
    private Button[] choices;
    private Button play;
    private Button[] worldChoices;
    private int selected;
    private bool loading;
    public MageSpecializationData Selected => specializations[selected];
    private void Start()
    {
        PlayerRunSession.DiscardPendingTransition();
        Time.timeScale = 1; AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        var canvas = new GameObject("Mage menu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.transform.SetParent(transform, false);
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1600, 900); scaler.matchWidthOrHeight = 1;
        root = canvas.transform;
        var background = MageUI.Panel(root, "Background", Vector2.zero, new Vector2(1600, 900), new Color(0.025f, 0.035f, 0.065f));
        background.anchorMin = Vector2.zero; background.anchorMax = Vector2.one; background.offsetMin = background.offsetMax = Vector2.zero;
        var backgroundArt = background.GetComponent<Image>(); backgroundArt.sprite = MageUIArt.Background;
        if (backgroundArt.sprite != null)
        {
            backgroundArt.color = Color.white; backgroundArt.raycastTarget = false;
            var fit = background.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = backgroundArt.sprite.rect.width / backgroundArt.sprite.rect.height;
        }
        home = new GameObject("Main menu", typeof(RectTransform)); home.transform.SetParent(root, false);
        MageUI.Logo(home.transform, new Vector2(0, 155), new Vector2(660, 218));
        var rule=MageUI.Panel(home.transform,"Brand rule",new Vector2(0,18),new Vector2(120,2),MageUITheme.Gold); rule.GetComponent<Image>().raycastTarget=false;
        bool hasCheckpoint = MageCheckpointSave.TryRead(out _);
        Button continueButton = hasCheckpoint ? MageUI.Button(home.transform, RiftText.Get("menu.continue"), new Vector2(0, -46), ContinueCheckpoint) : null;
        float menuOffset = hasCheckpoint ? -80 : 0;
        play=MageUI.Button(home.transform, RiftText.Get("menu.play"), new Vector2(0, -46+menuOffset), OpenSelection);
        MageUI.Button(home.transform, RiftText.Get("interface.help_and_tutorials"), new Vector2(0, -126+menuOffset), OpenGuide);
        MageUI.Button(home.transform, RiftText.Get("menu.quit"), new Vector2(0, -206+menuOffset), Quit);
        MageUI.Button(home.transform,RiftText.Get("guidecredits.audio_credits"),new Vector2(0,-286+menuOffset),()=>{OpenGuide();guidePage=4;ChangeGuidePage(0);});
        selection = new GameObject("Mage selection", typeof(RectTransform)); selection.transform.SetParent(root, false);
        MageUI.Label(selection.transform, RiftText.Get("menu.choose_mage"), new Vector2(0, 360), new Vector2(950, 60), 40);
        choices = new Button[specializations.Length];
        for (int i = 0; i < choices.Length; i++)
        {
            int index = i;
            choices[i] = MageUI.Button(selection.transform, MageUITheme.School(specializations[i].school), new Vector2((i - 1) * 350, 100), () => Select(index));
            var card = choices[i].GetComponent<RectTransform>(); card.sizeDelta = new Vector2(270,405);
            choices[i].GetComponentInChildren<MageUIFrame>().SetStyle(MageUIFrame.Style.Portrait);
            var caption = choices[i].GetComponentInChildren<Text>(); caption.rectTransform.anchoredPosition = new Vector2(0,-175); caption.rectTransform.sizeDelta = new Vector2(250,44);
            var portrait = MageUI.Panel(card,"School portrait",new Vector2(0,25),new Vector2(250,345),Color.white).GetComponent<Image>();
            portrait.sprite = MageUIArt.Portrait(specializations[i].school); portrait.preserveAspect = true; portrait.raycastTarget = false;
            caption.transform.SetAsLastSibling();
        }
        worldChoices=new[] {
            MageUI.Button(selection.transform,RiftText.Get("menu.day"),new Vector2(-165,-175),()=>SelectTimeOfDay(MageTimeOfDay.Day)),
            MageUI.Button(selection.transform,RiftText.Get("menu.night"),new Vector2(165,-175),()=>SelectTimeOfDay(MageTimeOfDay.Night))
        };
        MageUI.Button(selection.transform, RiftText.Get("interface.help_and_tutorials"), new Vector2(0, -260), OpenGuide);
        MageUI.Button(selection.transform, RiftText.Get("menu.confirm_play"), new Vector2(175, -350), Confirm);
        MageUI.Button(selection.transform, RiftText.Get("menu.back"), new Vector2(-175, -350), Back);
        BuildGuide();
        BuildLanguageSettings();
        RiftText.Changed += RefreshGuide;
        RefreshTimeOfDay();
        selection.SetActive(false);
        Select((int)MageSelectionState.Selected);
        if (EventSystem.current == null)
        {
            var input = new GameObject("Menu input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            input.transform.SetParent(transform, false); input.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }
        EventSystem.current?.SetSelectedGameObject((continueButton != null ? continueButton : play).gameObject);
    }

    GameObject languageSettings;
    GameObject languageReturnScreen,languageReturnFocus;
    Button languageSettingsAccess;
    void BuildLanguageSettings()
    {
        languageSettingsAccess=MageUI.Button(root,RiftText.Get("settings.title"),new Vector2(610,390),OpenLanguageSettings);
        languageSettings=MageUI.Panel(root,"Language settings",Vector2.zero,new Vector2(760,400),MageUITheme.Panel).gameObject;
        MageUI.Label(languageSettings.transform,RiftText.Get("settings.title"),new Vector2(0,140),new Vector2(680,55),32).color=MageUITheme.Gold;
        MageUI.Label(languageSettings.transform,RiftText.Get("settings.language.label"),new Vector2(0,75),new Vector2(680,40),23);
        MageUI.Button(languageSettings.transform,RiftText.Get("settings.language.portuguese"),new Vector2(-175,-10),()=>RiftText.Select("pt-BR"));
        MageUI.Button(languageSettings.transform,RiftText.Get("settings.language.english"),new Vector2(175,-10),()=>RiftText.Select("en"));
        var current=MageUI.Label(languageSettings.transform,"",new Vector2(0,-76),new Vector2(680,26),18);
        RiftText.Bind(current,()=>RiftText.Get(RiftText.IsEnglish?"settings.language.english":"settings.language.portuguese"));
        MageUI.Button(languageSettings.transform,RiftText.Get("menu.back"),new Vector2(0,-130),CloseLanguageSettings);
        languageSettings.SetActive(false);
    }
    void OpenLanguageSettings()
    {
        if(languageSettings.activeSelf)return;
        languageReturnScreen=guide.activeSelf?guide:selection.activeSelf?selection:home;
        languageReturnFocus=EventSystem.current?.currentSelectedGameObject;
        home.SetActive(false);selection.SetActive(false);guide.SetActive(false);languageSettings.SetActive(true);
        EventSystem.current?.SetSelectedGameObject(languageSettings.GetComponentsInChildren<Button>()[0].gameObject);
    }
    void CloseLanguageSettings()
    {
        languageSettings.SetActive(false);languageReturnScreen.SetActive(true);RefreshGuide();
        EventSystem.current?.SetSelectedGameObject(languageReturnFocus!=null&&languageReturnFocus.activeInHierarchy?languageReturnFocus:languageSettingsAccess.gameObject);
    }
    void RefreshGuide(){if(guide!=null&&guide.activeSelf)ChangeGuidePage(0);}
    void OnDestroy(){RiftText.Changed-=RefreshGuide;}

    public void OpenSelection() { if (loading) return; home.SetActive(false); selection.SetActive(true); EventSystem.current?.SetSelectedGameObject(choices[selected].gameObject); }
    public void Select(int index)
    {
        if (loading || index < 0 || index >= specializations.Length) return;
        selected = index;
        if (choices == null) return;
        for (int i = 0; i < choices.Length; i++)
        {
            choices[i].GetComponent<Image>().color = i == index ? specializations[i].color * 0.7f : new Color(0.12f, 0.15f, 0.22f);
            choices[i].GetComponent<Outline>().effectColor = i == index ? specializations[i].color : new Color(.94f,.74f,.40f,.25f);
            choices[i].GetComponent<Outline>().effectDistance = Vector2.one * (i == index ? 2 : 1);
            choices[i].GetComponentInChildren<MageUIFrame>().SetState(specializations[i].color, i == index);
        }
    }
    public void Back() { if (loading) return; selection.SetActive(false); home.SetActive(true); EventSystem.current?.SetSelectedGameObject(play.gameObject); }
    public void SelectTimeOfDay(MageTimeOfDay value)
    {
        if(loading)return;
        MageWorldTimeState.Select(value);RefreshTimeOfDay();
    }
    void RefreshTimeOfDay()
    {
        for(int i=0;i<worldChoices.Length;i++)
        {
            bool active=(int)MageWorldTimeState.Preferred==i;
            worldChoices[i].GetComponent<Image>().color=active?new Color(.31f,.25f,.15f):new Color(.12f,.15f,.22f);
            worldChoices[i].GetComponent<Outline>().effectColor=active?MageUITheme.Gold:new Color(.94f,.74f,.40f,.25f);
            worldChoices[i].GetComponentInChildren<MageUIFrame>().SetState(MageUITheme.Gold,active);
        }
    }
    void BuildGuide()
    {
        guide = new GameObject("Help and tutorials", typeof(RectTransform));
        guide.transform.SetParent(root, false);
        var panel = MageUI.Panel(guide.transform, "Guide panel", Vector2.zero, new Vector2(1000,740), new Color(.025f,.043f,.073f,.98f));
        MageUI.Label(panel,RiftText.Get("interface.help_and_tutorials_2"),new Vector2(0,300),new Vector2(900,55),36).color=MageUITheme.Gold;
        guideTitle=MageUI.Label(panel,"",new Vector2(0,215),new Vector2(850,55),28);
        guideBody=MageUI.Label(panel,"",new Vector2(0,15),new Vector2(830,320),24);
        guideBody.alignment=TextAnchor.UpperLeft;guideBody.lineSpacing=1.3f;
        guidePageLabel=MageUI.Label(panel,"",new Vector2(0,-170),new Vector2(300,30),18);
        MageUI.Button(panel,RiftText.Get("guidecredits.previous"),new Vector2(-175,-235),()=>ChangeGuidePage(-1));
        MageUI.Button(panel,RiftText.Get("guidecredits.next"),new Vector2(175,-235),()=>ChangeGuidePage(1));
        MageUI.Button(panel,RiftText.Get("menu.back"),new Vector2(0,-315),CloseGuide);
        guide.SetActive(false);
    }
    public void OpenGuide()
    {
        if(loading || guide.activeSelf)return;
        guideReturnScreen=selection.activeSelf?selection:home;
        guideReturnFocus=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
        home.SetActive(false);selection.SetActive(false);guide.SetActive(true);
        guidePage=0;ChangeGuidePage(0);
        EventSystem.current?.SetSelectedGameObject(guide.GetComponentsInChildren<Button>()[1].gameObject);
    }
    public void CloseGuide()
    {
        guide.SetActive(false);guideReturnScreen.SetActive(true);
        EventSystem.current?.SetSelectedGameObject(guideReturnFocus!=null && guideReturnFocus.activeInHierarchy ? guideReturnFocus :
            guideReturnScreen==selection?choices[selected].gameObject:play.gameObject);
    }
    public void ChangeGuidePage(int direction)
    {
        if(direction!=0)MageAudio.UI(MageSound.PageTurn);
        guidePage=(guidePage+direction+MageGameGuide.Titles.Length)%MageGameGuide.Titles.Length;
        guideTitle.text=MageGameGuide.Titles[guidePage];guideBody.text=MageGameGuide.Page(guidePage);
        guideBody.fontSize=guidePage>=4?20:24;guideBody.lineSpacing=guidePage>=4?1.1f:1.3f;
        while(guideBody.fontSize>18&&guideBody.preferredHeight>guideBody.rectTransform.rect.height)guideBody.fontSize--;
        guidePageLabel.text=(guidePage+1)+" / "+MageGameGuide.Titles.Length;
    }
    void Update()
    {
        if(languageSettings!=null && languageSettings.activeSelf && UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame==true){CloseLanguageSettings();return;}
        if(guide!=null && guide.activeSelf && UnityEngine.InputSystem.Keyboard.current!=null &&
            UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)CloseGuide();
    }
    public void Confirm()
    {
        if (loading || Selected == null || Selected.startingSpell == null) return;
        MageCheckpointSave.Clear();
        loading = true; MageSelectionState.Select(Selected.school); MageWorldTimeState.BeginRun(); Time.timeScale = 1; AudioListener.pause = false;
        if(!MageArrivalScreen.Load(gameplayScene,()=>loading=false)) loading=false;
    }
    public void ContinueCheckpoint()
    {
        if (loading) return;
        loading = true;
        if (!PlayerRunSession.ContinueSavedGame()) loading = false;
    }
    public static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}

// Shared lightweight UI construction for selection and the existing HUD extension.
internal static class MageUI
{
    public static Image Logo(Transform parent, Vector2 position, Vector2 size)
    {
        var image = Panel(parent, "Game logo", position, size, Color.white).GetComponent<Image>();
        image.sprite = MageUIArt.Logo;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }
    public static RectTransform Panel(Transform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = obj.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f); rect.anchoredPosition = position; rect.sizeDelta = size;
        obj.GetComponent<Image>().color = color;
        return rect;
    }
    public static Text Label(Transform parent, string value, Vector2 position, Vector2 size, int fontSize)
    {
        var obj = new GameObject("Label", typeof(RectTransform), typeof(Text));
        var rect = obj.GetComponent<RectTransform>(); rect.SetParent(parent, false); rect.anchoredPosition = position; rect.sizeDelta = size;
        var text = obj.GetComponent<Text>(); text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.text = value;
        RiftText.BindInitial(text,value);
        text.fontSize = fontSize; text.color = Color.white; text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false;
        return text;
    }
    public static Button Button(Transform parent, string value, Vector2 position, UnityEngine.Events.UnityAction action)
    {
        var rect = Panel(parent, RiftText.InternalName(value), position, new Vector2(310, 60), new Color(0.12f, 0.15f, 0.22f));
        var button = rect.gameObject.AddComponent<MageMenuButton>(); button.onClick.AddListener(action);
        var colors=button.colors; colors.highlightedColor=new Color(1.25f,1.2f,1.1f); colors.selectedColor=new Color(1.35f,1.25f,1.1f); colors.pressedColor=new Color(.75f,.75f,.75f); button.colors=colors;
        var edge=rect.gameObject.AddComponent<Outline>(); edge.effectColor=new Color(.94f,.74f,.40f,.4f); edge.effectDistance=Vector2.one;
        button.targetGraphic=MageUIFrame.Attach(rect,MageUIFrame.Style.Button,MageUITheme.Gold);
        var caption=Label(rect, value, Vector2.zero, rect.sizeDelta-new Vector2(38,0), 23);
        caption.color=new Color(1,.89f,.66f); caption.fontStyle=FontStyle.Bold;
        return button;
    }
}
