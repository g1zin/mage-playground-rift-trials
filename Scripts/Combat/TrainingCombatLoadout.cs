using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

// Training-only school selection; the production selection flow is unchanged.
[DefaultExecutionOrder(-500)]
public sealed class TrainingCombatLoadout : MonoBehaviour
{
    [SerializeField] private MageSchool startingSchool;
    [SerializeField] private EpicStaffData[] staffs;
    private static MageSchool? requestedSchool;
    private MageLoadoutController loadout;
    private void Awake()
    {
        MageSelectionState.Select(requestedSchool ?? startingSchool);
        requestedSchool = null;
        loadout = GetComponent<MageLoadoutController>();
    }
    private void Start()
    {
        for(int i=0;i<staffs.Length;i++)
        {
            if(staffs[i]==null) continue;
            var root=new GameObject("Training staff / "+staffs[i].school);
            SceneManager.MoveGameObjectToScene(root,gameObject.scene);
            root.transform.position=new Vector3(-3+i*3,0,-13);
            var shape=root.AddComponent<SphereCollider>(); shape.isTrigger=true; shape.radius=0.7f; shape.center=Vector3.up;
            root.AddComponent<EpicStaffPickup>().Initialize(staffs[i],loadout);
        }
    }
    public void SwitchSchool(MageSchool school)
    {
        if(PlayerPauseMenu.BlocksGameplay || GetComponent<PlayerCombatHealth>()?.IsDead==true) return;
        GetComponent<MageUltimateEffect>()?.Cancel();
        requestedSchool=school;
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(gameObject.scene.path,new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(gameObject.scene.path);
#endif
    }
    private void Update()
    {
        if(Keyboard.current==null || PlayerPauseMenu.BlocksGameplay) return;
        if(Keyboard.current.f5Key.wasPressedThisFrame) SwitchSchool(MageSchool.Fire);
        else if(Keyboard.current.f6Key.wasPressedThisFrame) SwitchSchool(MageSchool.Frost);
        else if(Keyboard.current.f7Key.wasPressedThisFrame) SwitchSchool(MageSchool.Arcane);
    }
    private void OnGUI()
    {
        if(PlayerPauseMenu.BlocksGameplay) return;
        GUILayout.BeginArea(new Rect(18,155,300,150),GUI.skin.box);
        GUILayout.Label("TREINO / "+MageSelectionState.Selected);
        GUILayout.Label("Trocar escola reinicia o treino:");
        GUILayout.Label("F5: Fogo / F6: Gelo / F7: Arcano");
        GUILayout.Label("Colete o cajado da sua escola com F.\nV: ultimate / V ou RMB: cancelar.");
        GUILayout.EndArea();
    }
}
