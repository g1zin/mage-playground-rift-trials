using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(400)]
public sealed class MageNarrative : MonoBehaviour
{
    public static string Introduction => RiftText.Get("guidecredits.you_are_a_mage_newly_arrived_in_the_village_beneath_its_quiet");
    
    private static readonly string[] TitlesKeys = {"guidecredits.i_the_first_sign","guidecredits.ii_what_we_left_behind","guidecredits.iii_beyond_the_guardian"};
    public static string[] Titles => RiftText.List(TitlesKeys);
    
    private static readonly string[] StoriesKeys = {
        "guidecredits.the_first_construct_arrived_without_warning_we_thought_it_was_part_of",
        "guidecredits.during_the_retreat_we_split_up_our_equipment_so_it_would_not",
        "guidecredits.the_guardian_watches_over_the_final_passage_but_it_is_not_the"
    };
    public static string[] Stories => RiftText.List(StoriesKeys);
    readonly HashSet<int> read=new HashSet<int>();
    readonly List<MageNarrativeFragment> fragments=new List<MageNarrativeFragment>();
    PlayerRunSession run;
    PlayerCombatHealth health;
    RectTransform panel;
    Text title,body,footer;
    CanvasGroup group;
    float remaining;
    int activeId=-1;
    public int ReadCount=>read.Count;
    public bool Visible=>panel!=null && panel.gameObject.activeSelf;
    public float Remaining=>remaining;
    public IReadOnlyList<MageNarrativeFragment> Fragments=>fragments;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded-=Loaded; SceneManager.sceneLoaded+=Loaded; Ensure(SceneManager.GetActiveScene());
    }
    static void Loaded(Scene scene,LoadSceneMode mode)=>Ensure(scene);
    static void Ensure(Scene scene)
    {
        if(scene.path!=PlayerRunSession.ExplorationScene) return;
        foreach(var root in scene.GetRootGameObjects()) if(root.GetComponent<MageNarrative>()!=null) return;
        var rootObject=new GameObject("Exploration narrative"); SceneManager.MoveGameObjectToScene(rootObject,scene); rootObject.AddComponent<MageNarrative>();
    }
    System.Collections.IEnumerator Start()
    {
        // The sceneLoaded hook adds this component during scene initialization.
        // Wait for authored encounter Start methods to create their portal anchors.
        yield return null;
        run=FindAnyObjectByType<PlayerRunSession>(); health=run.GetComponent<PlayerCombatHealth>();
        var hud=run.GetComponent<PlayerGameplayHUD>();
        panel=MageUI.Panel(hud.HudCanvas.transform,"Narrative panel",new Vector2(0,-265),new Vector2(760,166),MageUITheme.Panel);
        panel.anchorMin=panel.anchorMax=panel.pivot=new Vector2(.5f,1); panel.GetComponent<Image>().raycastTarget=false;
        group=panel.gameObject.AddComponent<CanvasGroup>(); group.blocksRaycasts=false; group.interactable=false;
        title=MageUI.Label(panel,"",new Vector2(0,61),new Vector2(712,28),20); title.color=MageUITheme.Gold;
        body=MageUI.Label(panel,"",new Vector2(0,0),new Vector2(712,90),18); body.alignment=TextAnchor.MiddleLeft;
        footer=MageUI.Label(panel,"",new Vector2(0,-64),new Vector2(712,22),13); footer.color=MageUITheme.Muted;
        RiftText.Bind(title,()=>activeId>=0?Titles[activeId]:"");
        RiftText.Bind(body,()=>activeId>=0?Stories[activeId]:"");
        RiftText.Bind(footer,()=>activeId>=0?RiftText.Get("guidecredits.records")+ReadCount+RiftText.Get("guidecredits.3_optional_f_again_to_close"):"");
        // Panel pivot is at its top; labels use a center anchor, so the offsets above are relative to its center.
        string[] encounters={"discovery","clearing-02","guardian"};
        var owners=FindObjectsByType<MagePlaygroundEncounterBindings>(FindObjectsInactive.Include,FindObjectsSortMode.None);
        for(int id=0;id<encounters.Length;id++)
            foreach(var owner in owners)
            {
                if(owner.EncounterId!=encounters[id] || owner.Members==null || owner.Members.Length==0) continue;
                // Guardian actors stay inactive until entry; use their authored home
                // before their encounter has created any runtime portals.
                Vector3 anchor=owner.Portals!=null && owner.Portals.Length>0
                    ? owner.Portals[0].transform.position : owner.Members[0].transform.position;
                if(!FindPoint(anchor,out var position)) { Debug.LogError("Could not place narrative fragment near "+encounters[id]); break; }
                var node=new GameObject("Narrative record "+(id+1)); node.transform.SetParent(transform,false); node.transform.position=position;
                var fragment=node.AddComponent<MageNarrativeFragment>(); fragment.Initialize(this,run,id); fragments.Add(fragment); break;
            }
        health.Damaged+=Close;
        if(fragments.Count!=3) Debug.LogError("Narrative requires three encounter records; placed "+fragments.Count+".");
        Close(); // The prologue now belongs to the arrival screen, before gameplay.
    }
    static bool FindPoint(Vector3 anchor,out Vector3 position)
    {
        foreach(var offset in new[]{new Vector3(4,0,-3),new Vector3(-4,0,-3),new Vector3(4,0,3),new Vector3(-4,0,3)})
        {
            if(!NavMesh.SamplePosition(anchor+offset,out var hit,3,NavMesh.AllAreas)) continue;
            var point=hit.position;
            if(Physics.CheckSphere(point+Vector3.up*.8f,.6f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
            bool occupied=false;
            foreach(var shape in Physics.OverlapSphere(point+Vector3.up*.7f,2.5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide))
                foreach(var behaviour in shape.GetComponentsInParent<MonoBehaviour>()) if(behaviour is IInteractable) occupied=true;
            if(occupied) continue;
            position=point+Vector3.up*.04f; return true;
        }
        position=default; return false;
    }
    public bool HasRead(int id)=>read.Contains(id);
    public bool Read(int id)
    {
        if(id<0 || id>=Stories.Length || health==null || health.IsDead || PlayerPauseMenu.BlocksGameplay || Time.timeScale<=0) return false;
        if(Visible && activeId==id) { Close(); return true; }
        read.Add(id); Show(id,Titles[id],Stories[id],RiftText.Get("guidecredits.records")+ReadCount+RiftText.Get("guidecredits.3_optional_f_again_to_close"),16); return true;
    }
    void Show(int id,string heading,string content,string hint,float seconds)
    {
        activeId=id; title.text=heading; body.text=content; footer.text=hint; remaining=seconds; group.alpha=1; panel.gameObject.SetActive(true);
    }
    public void Close() { remaining=0; if(panel!=null) panel.gameObject.SetActive(false); }
    void Update()
    {
        if(!Visible || PlayerPauseMenu.BlocksGameplay || Time.timeScale<=0) return;
        if(health.IsDead) { Close(); return; }
        remaining=Mathf.Max(0,remaining-Time.deltaTime); group.alpha=Mathf.Clamp01(remaining/.4f);
        if(remaining<=0) Close();
    }
    void OnDestroy() { if(health!=null) health.Damaged-=Close; }
}
