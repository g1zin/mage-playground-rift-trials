using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// A scene-independent cover keeps loading and its confirmation outside the HUD.
[DefaultExecutionOrder(-1000)]
public sealed class MageArrivalScreen : MonoBehaviour
{
    static MageArrivalScreen instance;
    static int releaseInputFrame=-1;
    AsyncOperation operation;
    CanvasGroup cover;
    Image fadeBackground;
    MageArrivalWalk arrivalWalk;
    Text prompt;
    RectTransform progressFill;
    float resumeTimeScale;
    bool resumeAudioPause,restored,inputArmed,accepted;
    CursorLockMode resumeCursorLock;
    bool resumeCursorVisible;
    int readyFrame;
    Action failed;
    public static bool BlocksGameplay=>instance!=null || Time.frameCount<=releaseInputFrame;
    public bool IsReady { get; private set; }
    public float Progress { get; private set; }
    public bool HasAcceptedInput=>accepted;
    public static bool IsWalking=>instance!=null && instance.arrivalWalk!=null && !instance.arrivalWalk.IsComplete;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance=null;releaseInputFrame=-1; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CoverDirectEntry()
    {
        // Also cover starting the exploration scene directly from the Editor.
        // Ordinary retries/arena transitions do not replay the opening story.
        if(instance==null && SceneManager.GetActiveScene().path==PlayerRunSession.ExplorationScene)
        {
            var screen=Create();screen.StartCoroutine(screen.PrepareLoadedScene());
        }
    }
    static MageArrivalScreen Create()=>new GameObject("Arrival / prologue and loading").AddComponent<MageArrivalScreen>();
    public static bool Load(string scenePath,Action onFailure=null)
    {
        if(instance!=null || string.IsNullOrEmpty(scenePath))return false;
        var screen=Create();screen.failed=onFailure;
        screen.StartCoroutine(screen.LoadScene(scenePath));return true;
    }
    void Awake()
    {
        instance=this;DontDestroyOnLoad(gameObject);
        resumeTimeScale=Time.timeScale>0 ? Time.timeScale : 1;
        resumeAudioPause=AudioListener.pause;
        resumeCursorLock=Cursor.lockState;resumeCursorVisible=Cursor.visible;
        Time.timeScale=0;AudioListener.pause=true;
        Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        EventSystem.current?.SetSelectedGameObject(null);
        Build();
    }
    IEnumerator LoadScene(string path)
    {
        // Render the cover before starting any expensive scene work.
        yield return null;
        try
        {
#if UNITY_EDITOR
            operation=UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path,new LoadSceneParameters(LoadSceneMode.Single));
#else
            operation=SceneManager.LoadSceneAsync(path,LoadSceneMode.Single);
#endif
            if(operation==null)throw new InvalidOperationException("Scene loading did not start: "+path);
            operation.allowSceneActivation=false;
        }
        catch(Exception error)
        {
            Debug.LogException(error,this);failed?.Invoke();Destroy(gameObject);yield break;
        }
        while(operation.progress<.9f)
        {
            SetProgress(operation.progress/.9f);yield return null;
        }
        Ready();
        while(!accepted)yield return null;
        operation.allowSceneActivation=true;
        while(!operation.isDone)yield return null;
        yield return FinishArrival();
    }
    IEnumerator PrepareLoadedScene()
    {
        // Starts (equipment, portals and narrative records) still run at timeScale 0.
        yield return null;yield return null;
        Ready();
        while(!accepted)yield return null;
        yield return FinishArrival();
    }
    void Ready()
    {
        SetProgress(1);IsReady=true;readyFrame=Time.frameCount;
        progressFill.parent.gameObject.SetActive(false);
        prompt.text=RiftText.Get("gameplay.press_any_key_to_continue");
    }
    void SetProgress(float value)
    {
        Progress=Mathf.Clamp01(value);
        progressFill.anchorMax=new Vector2(Progress,1);
    }
    void Update()
    {
        if(!IsReady || accepted || Time.frameCount<=readyFrame)return;
        prompt.color=Color.Lerp(MageUITheme.Gold,Color.white,.12f+.10f*Mathf.Sin(Time.unscaledTime*2));
        // The click/Enter used to confirm the school, and keys held during
        // loading, must be released before a new press can start the journey.
        if(!inputArmed) { if(!AnyButton(false))inputArmed=true;return; }
        if(!AnyButton(true))return;
        accepted=true;prompt.text=RiftText.Get("gameplay.entering_the_village");
    }
    static bool AnyButton(bool pressedThisFrame)
    {
        foreach(var device in InputSystem.devices)
            foreach(var control in device.allControls)
                if(control is ButtonControl button && (pressedThisFrame?button.wasPressedThisFrame:button.isPressed))return true;
        return false;
    }
    IEnumerator FinishArrival()
    {
        // Let the first gameplay frame initialize under an opaque cover.
        yield return null;yield return null;
        while(AnyButton(false))yield return null;
        yield return null;
        // Replace the prologue with a clean black cover before revealing movement.
        foreach(Transform child in cover.transform)
            if(child!=fadeBackground.transform)child.gameObject.SetActive(false);
        foreach(Transform child in fadeBackground.transform)child.gameObject.SetActive(false);
        fadeBackground.color=Color.black;
        var player=FindAnyObjectByType<PlayerRunSession>();
        if(player!=null && player.gameObject.scene.path==PlayerRunSession.ExplorationScene)
        {
            arrivalWalk=player.gameObject.AddComponent<MageArrivalWalk>();
            arrivalWalk.Begin();
        }
        float elapsed=0;
        while(elapsed<.8f)
        {
            elapsed+=Time.unscaledDeltaTime;cover.alpha=1-Mathf.SmoothStep(0,1,elapsed/.8f);yield return null;
        }
        while(arrivalWalk!=null && !arrivalWalk.IsComplete)yield return null;
        // Buttons pressed during the walk also belong to the opening, not gameplay.
        while(AnyButton(false))yield return null;
        yield return null;
        releaseInputFrame=Time.frameCount+1;
        Restore(true);Destroy(gameObject);
    }
    void LateUpdate()
    {
        if(restored)return;
        Time.timeScale=0;AudioListener.pause=true;
        // Gameplay camera OnEnable may capture the cursor during scene activation.
        Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
    }
    void Restore(bool gameplay)
    {
        if(restored)return;restored=true;
        Time.timeScale=resumeTimeScale;AudioListener.pause=resumeAudioPause;
        Cursor.lockState=gameplay?CursorLockMode.Locked:resumeCursorLock;
        Cursor.visible=gameplay?false:resumeCursorVisible;
    }
    void OnDestroy()
    {
        if(instance!=this)return;
        if(arrivalWalk!=null) { arrivalWalk.Restore();Destroy(arrivalWalk); }
        if(operation!=null && !operation.isDone)operation.allowSceneActivation=true;
        Restore(false);instance=null;
    }
    void Build()
    {
        var canvasObject=new GameObject("Arrival canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster),typeof(CanvasGroup));
        canvasObject.transform.SetParent(transform,false);
        var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32760;
        var scaler=canvasObject.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1600,900);scaler.matchWidthOrHeight=.5f;
        cover=canvasObject.GetComponent<CanvasGroup>();
        var background=MageUI.Panel(canvas.transform,"Midnight village",Vector2.zero,Vector2.zero,new Color(.018f,.029f,.052f));
        fadeBackground=background.GetComponent<Image>();
        background.anchorMin=Vector2.zero;background.anchorMax=Vector2.one;background.offsetMin=background.offsetMax=Vector2.zero;
        var artwork=new GameObject("Village and falling magic",typeof(RectTransform),typeof(CanvasRenderer),typeof(MageArrivalBackdrop));
        artwork.transform.SetParent(background,false);var artRect=(RectTransform)artwork.transform;
        artRect.anchorMin=Vector2.zero;artRect.anchorMax=Vector2.one;artRect.offsetMin=artRect.offsetMax=Vector2.zero;
        artwork.GetComponent<MageArrivalBackdrop>().raycastTarget=false;
        Label(canvas.transform,RiftText.Get("gameplay.at_the_village_gates"),48,48,new Color(.94f,.94f,.98f));
        var track=MageUI.Panel(canvas.transform,"Loading progress",new Vector2(0,-110),new Vector2(240,2),new Color(.2f,.25f,.30f));
        progressFill=MageUI.Panel(track,"Progress",Vector2.zero,Vector2.zero,MageUITheme.Gold);
        progressFill.anchorMin=Vector2.zero;progressFill.anchorMax=new Vector2(0,1);progressFill.offsetMin=progressFill.offsetMax=Vector2.zero;
        prompt=Label(canvas.transform,RiftText.Get("gameplay.loading"),-62,19,MageUITheme.Gold);
        RiftText.Bind(prompt,()=>RiftText.Get(accepted?"gameplay.entering_the_village":IsReady?"gameplay.press_any_key_to_continue":"gameplay.loading"));
    }
    static Text Label(Transform parent,string value,float y,int size,Color color)
    {
        var text=MageUI.Label(parent,value,new Vector2(0,y),new Vector2(780,size*1.8f),size);text.color=color;return text;
    }
}

// Lightweight UI geometry, independent of scene assets and bitmap resolution.
[RequireComponent(typeof(CanvasRenderer))]
sealed class MageArrivalBackdrop : MaskableGraphic
{
    float nextFrame;
    void Update()
    {
        // Calm movement continues while loading keeps the world paused.
        if(Time.unscaledTime<nextFrame)return;
        nextFrame=Time.unscaledTime+.04f;SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();var bounds=rectTransform.rect;
        Vector2 Point(float x,float y)=>new Vector2(bounds.xMin+x*bounds.width,bounds.yMin+y*bounds.height);
        void Polygon(Color tint,params Vector2[] points)
        {
            int start=mesh.currentVertCount;
            foreach(var p in points)mesh.AddVert(Point(p.x,p.y),tint,Vector2.zero);
            for(int i=1;i<points.Length-1;i++)mesh.AddTriangle(start,start+i,start+i+1);
        }
        int sky=mesh.currentVertCount;
        mesh.AddVert(Point(0,0),new Color(.065f,.045f,.12f),Vector2.zero);
        mesh.AddVert(Point(1,0),new Color(.065f,.045f,.12f),Vector2.zero);
        mesh.AddVert(Point(1,1),new Color(.025f,.055f,.12f),Vector2.zero);
        mesh.AddVert(Point(0,1),new Color(.025f,.055f,.12f),Vector2.zero);
        mesh.AddTriangle(sky,sky+1,sky+2);mesh.AddTriangle(sky,sky+2,sky+3);
        var ridge=new Color(.034f,.054f,.079f);
        Polygon(ridge,new Vector2(0,0),new Vector2(0,.25f),new Vector2(.14f,.34f),new Vector2(.28f,.26f),new Vector2(.43f,.30f),new Vector2(.62f,.24f),new Vector2(.79f,.34f),new Vector2(1,.26f),new Vector2(1,0));
        var village=new Color(.045f,.067f,.089f);
        for(int i=0;i<11;i++)
        {
            float x=.06f+i*.083f,y=.17f+(i%3)*.008f,width=.043f,height=.045f+(i%4)*.008f;
            Polygon(village,new Vector2(x-width,y),new Vector2(x-width,y+height),new Vector2(x,y+height+.035f),new Vector2(x+width,y+height),new Vector2(x+width,y));
            Polygon(new Color(.30f,.24f,.14f,.6f),new Vector2(x-.002f,y+.018f),new Vector2(x-.002f,y+.032f),new Vector2(x+.002f,y+.032f),new Vector2(x+.002f,y+.018f));
        }
        Polygon(new Color(.021f,.037f,.057f),new Vector2(0,0),new Vector2(0,.17f),new Vector2(.23f,.14f),new Vector2(.49f,.18f),new Vector2(.74f,.14f),new Vector2(1,.18f),new Vector2(1,0));
        Polygon(new Color(.043f,.052f,.065f),new Vector2(.36f,0),new Vector2(.53f,.16f),new Vector2(.54f,.16f),new Vector2(.57f,0));
        float time=Time.unscaledTime;
        for(int i=0;i<48;i++)
        {
            float seed=Mathf.Repeat(Mathf.Sin((i+1)*12.9898f)*43758.5453f,1);
            float x=Mathf.Repeat(seed+.012f*Mathf.Sin(time*.22f+i*2.4f),1);
            float height=Mathf.Repeat(Mathf.Sin((i+1)*78.233f)*23421.631f,1);
            float y=Mathf.Repeat(height-time*(.012f+.008f*Mathf.Repeat(i*.37f,1)),1);
            float size=1.6f+1.8f*Mathf.Repeat(i*.73f,1);
            float opacity=(.25f+.16f*Mathf.Sin(time*.65f+i)) * Mathf.Clamp01(y*12) * Mathf.Clamp01((1-y)*12);
            // Leave the reading area quieter than the edges.
            if(x>.22f && x<.78f && y>.35f && y<.68f)opacity*=.25f;
            var tint=i%3==0?new Color(.67f,.49f,1):new Color(.42f,.73f,1);
            var p=Point(x,y);
            void Diamond(float radius,float alpha)
            {
                int start=mesh.currentVertCount;var c=new Color(tint.r,tint.g,tint.b,alpha);
                mesh.AddVert(p+Vector2.up*radius,c,Vector2.zero);mesh.AddVert(p+Vector2.right*radius,c,Vector2.zero);
                mesh.AddVert(p+Vector2.down*radius,c,Vector2.zero);mesh.AddVert(p+Vector2.left*radius,c,Vector2.zero);
                mesh.AddTriangle(start,start+1,start+2);mesh.AddTriangle(start,start+2,start+3);
            }
            Diamond(size*3.2f,opacity*.08f);Diamond(size*1.8f,opacity*.17f);Diamond(size,opacity);
        }
    }
}
