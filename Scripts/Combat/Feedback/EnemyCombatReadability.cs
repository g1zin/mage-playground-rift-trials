using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Scene-local presentation. Health, shields, AI, progression and the player's HUD
// remain authoritative. Pools are warmed during scene loading, not on each hit.
[DefaultExecutionOrder(400)]
public sealed class EnemyCombatReadability : MonoBehaviour
{
    public const int MaximumNumbers=32,MaximumBars=12;
    public static bool NumbersEnabled=true;
    public static bool HealthBarsEnabled=true;
    static EnemyCombatReadability instance;
    sealed class Target
    {
        public EnemyHealth health;public CombatEnemyBrain brain;public Vector3 anchor;
        public float pending,automaticUntil,nextEmit,nextVisibility,distance,refitAt;public bool visible,selected,dead;
        public EnemyHealthBarGraphic bar;
    }
    sealed class Number
    {public EnemyDamageNumberGraphic graphic;public EnemyHealth target;public Vector3 point;public float age,total;public bool active;}
    readonly List<Target> targets=new List<Target>(32);
    readonly Dictionary<EnemyHealth,Target> lookup=new Dictionary<EnemyHealth,Target>();
    readonly Number[] numbers=new Number[MaximumNumbers];
    readonly EnemyHealthBarGraphic[] bars=new EnemyHealthBarGraphic[MaximumBars];
    readonly bool[] barUsed=new bool[MaximumBars];
    readonly Rect[] placed=new Rect[MaximumBars];
    Canvas canvas;RectTransform surface;Camera view;Transform player;
    float nextPriority;int emittedThisFrame,emissionFrame=-1;
    public int ActiveNumberCount {get{int count=0;foreach(var n in numbers)if(n!=null&&n.active)count++;return count;}}
    public int ActiveBarCount {get{int count=0;foreach(var b in bars)if(b!=null&&b.gameObject.activeSelf)count++;return count;}}
    public int RegisteredCount=>targets.Count;
    public static EnemyCombatReadability Current=>instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset(){instance=null;NumbersEnabled=true;HealthBarsEnabled=true;SceneManager.sceneLoaded-=Loaded;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot(){SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;Loaded(SceneManager.GetActiveScene(),LoadSceneMode.Single);}
    static void Loaded(Scene scene,LoadSceneMode mode)
    {
        if(!MageVfxResources.IsGameplay(scene))return;
        if(instance!=null&&instance.gameObject.scene==scene)return;
        var root=new GameObject("Enemy combat feedback",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
        SceneManager.MoveGameObjectToScene(root,scene);instance=root.AddComponent<EnemyCombatReadability>();
    }
    public static void Register(EnemyHealth enemy)
    {
        if(enemy==null||!MageVfxResources.IsGameplay(enemy.gameObject.scene))return;
        if(instance==null||instance.gameObject.scene!=enemy.gameObject.scene)Loaded(enemy.gameObject.scene,LoadSceneMode.Single);
        instance.Add(enemy);
    }
    T Graphic<T>(string label,Vector2 size) where T:Graphic
    {
        var root=new GameObject(label,typeof(RectTransform),typeof(CanvasRenderer));root.transform.SetParent(transform,false);
        var graphic=root.AddComponent<T>();graphic.raycastTarget=false;graphic.rectTransform.sizeDelta=size;
        root.SetActive(false);return graphic;
    }
    void Awake()
    {
        canvas=GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=-1;
        view=Camera.main;
        surface=(RectTransform)transform;
        var scaler=GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1600,900);scaler.matchWidthOrHeight=1;
        for(int i=0;i<MaximumNumbers;i++)numbers[i]=new Number{graphic=Graphic<EnemyDamageNumberGraphic>("Damage "+i,new Vector2(96,18))};
        for(int i=0;i<MaximumBars;i++)bars[i]=Graphic<EnemyHealthBarGraphic>("Enemy health "+i,new Vector2(40,6));
    }
    void Add(EnemyHealth enemy)
    {
        if(lookup.ContainsKey(enemy))return;
        var target=new Target{health=enemy,brain=enemy.GetComponent<CombatEnemyBrain>(),nextEmit=Time.time+.15f,anchor=FindAnchor(enemy),refitAt=Time.time+.5f,distance=view!=null?(view.transform.position-enemy.transform.position).sqrMagnitude:float.PositiveInfinity};
        targets.Add(target);lookup.Add(enemy,target);enemy.DamageApplied+=Damage;enemy.Died+=Died;
    }
    Vector3 FindAnchor(EnemyHealth enemy)
    {
        var scale=enemy.transform.lossyScale;
        if(Mathf.Abs(scale.x)<.001f||Mathf.Abs(scale.y)<.001f||Mathf.Abs(scale.z)<.001f)return Vector3.up*1.8f;
        var bounds=new Bounds(enemy.DamagePoint,Vector3.one);bool found=false;
        foreach(var shape in enemy.GetComponentsInChildren<Collider>())
        {if(shape.isTrigger)continue;if(!found){bounds=shape.bounds;found=true;}else bounds.Encapsulate(shape.bounds);}
        foreach(var renderer in enemy.GetComponentsInChildren<Renderer>())
        {
            if(renderer is not MeshRenderer&&renderer is not SkinnedMeshRenderer)continue;
            if(!renderer.enabled||renderer.GetComponent<TextMesh>()!=null||renderer.GetComponent<EnemyOutlinePart>()!=null||renderer.name=="Enemy shield"||renderer.name=="Frozen body shell")continue;
            if(!found){bounds=renderer.bounds;found=true;}else bounds.Encapsulate(renderer.bounds);
        }
        return enemy.transform.InverseTransformPoint(new Vector3(bounds.center.x,bounds.max.y+.18f,bounds.center.z));
    }
    void Damage(EnemyHealth enemy,float amount)
    {
        if(amount<=0||!float.IsFinite(amount)||!lookup.TryGetValue(enemy,out var target))return;
        target.pending+=amount;target.automaticUntil=Time.time+3;
    }
    void Died(EnemyHealth enemy)
    {if(!lookup.TryGetValue(enemy,out var target))return;target.dead=true;if(target.pending>0)Emit(target);Release(target);}
    static int Nearest(Target a,Target b)=>a.distance.CompareTo(b.distance);
    Vector3 Anchor(Target target)=>target.health.transform.TransformPoint(target.anchor);
    bool Project(Vector3 point,out Vector2 position)
    {
        position=default;if(view==null)return false;Vector3 screen=view.WorldToScreenPoint(point);
        if(screen.z<=0||screen.x<8||screen.x>Screen.width-8||screen.y<24||screen.y>Screen.height-12)return false;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(surface,screen,null,out position);
        float scale=Mathf.Max(.01f,canvas.scaleFactor);position=new Vector2(Mathf.Round(position.x*scale)/scale,Mathf.Round(position.y*scale)/scale);return true;
    }
    bool Emit(Target target)
    {
        if(emissionFrame!=Time.frameCount){emissionFrame=Time.frameCount;emittedThisFrame=0;}
        if(!NumbersEnabled){target.pending=0;return true;}
        Vector3 point=Anchor(target);
        if(!Project(point,out _)||(view.transform.position-point).sqrMagnitude>50*50){target.pending=0;return true;}
        Number selected=null,youngest=null;int same=0;
        foreach(var n in numbers)
        {
            if(n.active&&n.target==target.health){same++;if(youngest==null||n.age<youngest.age)youngest=n;if(n.age<=.15f)selected=n;}
        }
        if(selected==null&&same>=2)selected=youngest;
        if(selected==null)
        {
            if(emittedThisFrame>=12)return false;
            foreach(var n in numbers)if(!n.active){selected=n;break;}
            if(selected==null)return false;
            selected.active=true;selected.age=0;selected.total=0;selected.point=point;selected.target=target.health;
            selected.graphic.gameObject.SetActive(true);selected.graphic.canvasRenderer.SetAlpha(1);emittedThisFrame++;
        }
        selected.total+=target.pending;target.pending=0;target.nextEmit=Time.time+.15f;
        string format=selected.total<.01f?"0.###":"0.##";selected.graphic.SetDigits(selected.total.ToString(format,CultureInfo.InvariantCulture));return true;
    }
    void Release(Target target)
    {
        if(target.bar==null)return;
        for(int i=0;i<bars.Length;i++)if(bars[i]==target.bar){barUsed[i]=false;break;}
        target.bar.gameObject.SetActive(false);target.bar=null;
    }
    void LateUpdate()
    {
        if(view==null)view=Camera.main;if(view==null)return;
        if(player==null){var run=FindAnyObjectByType<PlayerRunSession>();if(run!=null)player=run.transform;}
        for(int i=targets.Count-1;i>=0;i--)
        {
            var t=targets[i];
            if(t.health!=null&&t.refitAt>0&&Time.time>=t.refitAt){t.anchor=FindAnchor(t.health);t.refitAt=0;}
            if(t.health!=null&&t.pending>0&&(t.pending>=.1f||Time.time>=t.nextEmit||t.dead))Emit(t);
            if(t.health==null||t.dead||t.health.IsDead)
            {
                Release(t);if(t.health!=null){t.health.DamageApplied-=Damage;t.health.Died-=Died;}
                if(!ReferenceEquals(t.health,null))lookup.Remove(t.health);
                targets.RemoveAt(i);
            }
        }
        foreach(var n in numbers)
        {
            if(!n.active)continue;n.age+=Time.deltaTime;
            if(n.age>=.6f||!Project(n.point,out var position)) {n.active=false;n.target=null;n.graphic.gameObject.SetActive(false);continue;}
            position.y+=Mathf.Round(n.age/.6f*19);n.graphic.rectTransform.anchoredPosition=position;
            n.graphic.canvasRenderer.SetAlpha(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.3f,.6f,n.age)));
        }
        if(Time.time>=nextPriority)
        {foreach(var t in targets)t.distance=(view.transform.position-t.health.transform.position).sqrMagnitude;targets.Sort(Nearest);nextPriority=Time.time+.2f;}
        var mode=EnemyFeedbackSettings.HealthBars;int desired=0,visibilityBudget=4;
        foreach(var t in targets)
        {
            t.selected=false;
            bool eligible=HealthBarsEnabled&&mode!=EnemyHealthBarMode.Off&&t.distance<40*40&&t.health.isActiveAndEnabled&&
                (mode==EnemyHealthBarMode.Always||Time.time<t.automaticUntil||t.brain!=null&&t.brain.IsAlerted);
            if(!eligible||desired>=MaximumBars||!Project(Anchor(t),out _))continue;
            if(Time.time>=t.nextVisibility&&visibilityBudget>0){t.visible=CombatPhysics.Visible(view.transform.position,t.health.DamagePoint,player,t.health.transform);t.nextVisibility=Time.time+.15f;visibilityBudget--;}
            if(t.visible){t.selected=true;desired++;}
        }
        foreach(var t in targets)if(!t.selected)Release(t);
        int placedCount=0;
        foreach(var t in targets)
        {
            if(!t.selected||!Project(Anchor(t),out var position))continue;
            var rect=new Rect(position.x-22,position.y-4,44,8);bool overlap=false;
            for(int attempt=0;attempt<3;attempt++)
            {
                overlap=false;for(int i=0;i<placedCount;i++)if(placed[i].Overlaps(rect)){overlap=true;break;}
                if(!overlap)break;rect.y+=9;position.y+=9;
            }
            if(overlap){Release(t);continue;}placed[placedCount++]=rect;
            if(t.bar==null)for(int i=0;i<bars.Length;i++)if(!barUsed[i]){barUsed[i]=true;t.bar=bars[i];t.bar.gameObject.SetActive(true);break;}
            if(t.bar==null)continue;t.bar.SetHealth(t.health.Health/t.health.MaximumHealth);
            if((t.bar.rectTransform.anchoredPosition-position).sqrMagnitude>.01f)t.bar.rectTransform.anchoredPosition=position;
        }
    }
    void OnDestroy()
    {
        foreach(var t in targets)if(t.health!=null){t.health.DamageApplied-=Damage;t.health.Died-=Died;}
        if(instance==this)instance=null;
    }
}
