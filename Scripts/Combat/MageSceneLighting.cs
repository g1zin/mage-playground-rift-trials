using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using MagePlayground.Rendering;

// Presentation is scene-local. No scene, material asset, physics or combat data is mutated.
public sealed class MageSceneLighting : MonoBehaviour
{
    public const int PortalLightLimit=4;
    [Header("Exploration lighting")]
    [Tooltip("Warm grazing sunlight, cooler ambient fill and clearer distance layers. Arena lighting is preserved.")]
    public bool EnhancedExplorationLighting=true;
    Light sun;
    Color baseSun,baseSky,baseEquator,baseGround,baseFog;
    float baseIntensity,baseShadowStrength,baseFogStart,baseFogEnd,baseFogDensity;
    Quaternion baseRotation;
    bool baseFogEnabled;
    FogMode baseFogMode;
    AmbientMode baseAmbientMode;
    SphericalHarmonicsL2 baseProbe;
    Material baseSkybox,skybox;
    MageNightWayfinding nightWayfinding;
    MageVillageLighting villageLighting;
    public bool IsNight { get; private set; }
    Volume volume;
    VolumeProfile profile;
    readonly Light[] portalLights=new Light[PortalLightLimit];
    readonly ExplorationSpawnPortal[] nearest=new ExplorationSpawnPortal[PortalLightLimit];
    ExplorationSpawnPortal[] portals;
    Transform player;
    float nextRefresh;
    bool arena,applied,appliedEnhancedExplorationLighting;
    float authoredExposure,authoredContrast,ambientFillStrength;
    Color authoredSky,authoredEquator,authoredGround;
    public bool Applied=>applied;
    public Light KeyLight=>sun;
    public Volume PresentationVolume=>volume;
    public float VisualTime { get; private set; }
    void OnEnable() => MageGraphicsSettings.Changed+=RefreshVisualPreferences;
    void OnDisable() => MageGraphicsSettings.Changed-=RefreshVisualPreferences;

    void RefreshVisualPreferences()
    {
        if(profile==null || !applied) return;
        ApplyGradePreferences(); ApplyAmbientPreferences();
    }
    void ApplyGradePreferences()
    {
        if(!profile.TryGet<ColorAdjustments>(out var grade)) return;
        grade.postExposure.Override(authoredExposure+Mathf.Log(MageGraphicsSettings.Brightness,2));
        grade.contrast.Override(Mathf.Clamp(authoredContrast+MageGraphicsSettings.Contrast,-100,100));
    }
    void ApplyAmbientPreferences()
    {
        float fill=MageGraphicsSettings.ShadowFillMultiplier;
        Color Scale(Color color) { if(fill==1) return color; var scaled=(color.linear*fill).gamma; scaled.a=1; return scaled; }
        RenderSettings.ambientSkyColor=Scale(authoredSky);
        RenderSettings.ambientEquatorColor=Scale(authoredEquator);
        RenderSettings.ambientGroundColor=Scale(authoredGround);
        var probe=new SphericalHarmonicsL2();
        probe.AddAmbientLight(RenderSettings.ambientEquatorColor.linear*ambientFillStrength);
        probe.AddDirectionalLight(Vector3.up,RenderSettings.ambientSkyColor.linear,.6f);
        probe.AddDirectionalLight(Vector3.down,RenderSettings.ambientGroundColor.linear,.3f);
        RenderSettings.ambientProbe=probe;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded-=Loaded; SceneManager.sceneLoaded+=Loaded;
        Ensure(SceneManager.GetActiveScene());
    }
    static void Loaded(Scene scene,LoadSceneMode mode) => Ensure(scene);
    static void Ensure(Scene scene)
    {
        if(!MageAudio.IsGameplay(scene)) return;
        foreach(var root in scene.GetRootGameObjects()) if(root.GetComponent<MageSceneLighting>()!=null) return;
        var node=new GameObject("Mage scene lighting"); SceneManager.MoveGameObjectToScene(node,scene); node.AddComponent<MageSceneLighting>();
    }
    void Start()
    {
        arena=gameObject.scene.path==PlayerRunSession.ArenaScene;
        IsNight=gameObject.scene.path==PlayerRunSession.ExplorationScene && MageWorldTimeState.CurrentRun==MageTimeOfDay.Night;
        if(gameObject.scene.path==PlayerRunSession.ExplorationScene)
            foreach(var root in gameObject.scene.GetRootGameObjects())
                if((villageLighting=root.GetComponent<MageVillageLighting>())!=null)break;
        foreach(var light in FindObjectsByType<Light>())
            if(light.gameObject.scene==gameObject.scene && light.type==LightType.Directional && light.enabled) { sun=light; break; }
        baseSky=RenderSettings.ambientSkyColor; baseEquator=RenderSettings.ambientEquatorColor; baseGround=RenderSettings.ambientGroundColor;
        baseAmbientMode=RenderSettings.ambientMode; baseProbe=RenderSettings.ambientProbe; baseFogEnabled=RenderSettings.fog; baseFog=RenderSettings.fogColor;
        baseFogMode=RenderSettings.fogMode; baseFogStart=RenderSettings.fogStartDistance; baseFogEnd=RenderSettings.fogEndDistance; baseFogDensity=RenderSettings.fogDensity;
        baseSkybox=RenderSettings.skybox;
        var skySource=IsNight?Resources.Load<Material>("MageLighting/ExplorationNightSky"):baseSkybox;
        if(skySource!=null) { skybox=new Material(skySource){name=IsNight?"Exploration night sky instance":"Scene sky instance"}; }
        else if(IsNight)Debug.LogError("Missing exploration night sky material.",this);
        if(IsNight)
        {
            var beacons=Resources.Load<GameObject>("MageLighting/ExplorationNightBeacons");
            if(beacons!=null)nightWayfinding=Instantiate(beacons,transform,false).GetComponent<MageNightWayfinding>();
            else Debug.LogError("Missing exploration night beacons prefab.",this);
        }
        if(sun!=null) { baseSun=sun.color; baseIntensity=sun.intensity; baseRotation=sun.transform.rotation; baseShadowStrength=sun.shadowStrength; }
        player=FindAnyObjectByType<PlayerRunSession>()?.transform;
        for(int i=0;i<PortalLightLimit;i++)
        {
            var node=new GameObject("Portal light "+i); node.transform.SetParent(transform,false);
            var light=node.AddComponent<Light>(); light.type=LightType.Point; light.shadows=LightShadows.None;
            light.range=7; light.intensity=0; light.enabled=false; portalLights[i]=light;
        }
        profile=ScriptableObject.CreateInstance<VolumeProfile>(); profile.name="Scene lighting profile";
        // The serialized template also informs URP's build-time post-processing shader stripping.
        var template=Resources.Load<VolumeProfile>("MageLighting/Presentation");
        if(template!=null) foreach(var component in template.components) profile.components.Add(Instantiate(component));
        if(!profile.TryGet<Tonemapping>(out var tone)) tone=profile.Add<Tonemapping>(); tone.mode.Override(TonemappingMode.ACES);
        if(!profile.TryGet<ColorAdjustments>(out var grade)) grade=profile.Add<ColorAdjustments>(); grade.postExposure.Override(.2f);
        grade.contrast.Override(!arena && EnhancedExplorationLighting?6:3); grade.saturation.Override(arena?-6:-3);
        if(!profile.TryGet<Bloom>(out var bloom)) bloom=profile.Add<Bloom>(); bloom.threshold.Override(1.3f); bloom.intensity.Override(.12f); bloom.scatter.Override(.55f);
        volume=gameObject.AddComponent<Volume>(); volume.isGlobal=true; volume.priority=100; volume.sharedProfile=profile;
        SetPresentation(true);
    }
    public void SetPresentation(bool value)
    {
        if(profile==null) return;
        applied=value; volume.enabled=value;
        appliedEnhancedExplorationLighting=EnhancedExplorationLighting;
        bool enhanced=!arena && EnhancedExplorationLighting;
        bool night=value && IsNight;
        bool daylight=value && enhanced && !IsNight;
        if(profile.TryGet<ColorAdjustments>(out var grade))
        {
            authoredExposure=arena?.3f:night?.25f:enhanced?.1f:.2f;
            authoredContrast=arena?5:daylight?3:night?3:enhanced?6:3;
            ApplyGradePreferences();
        }
        RenderSettings.ambientMode=value?AmbientMode.Trilight:baseAmbientMode;
        RenderSettings.ambientSkyColor=value?(arena?new Color(.55f,.62f,.72f):enhanced?new Color(.60f,.69f,.82f):new Color(.64f,.70f,.80f)):baseSky;
        RenderSettings.ambientEquatorColor=value?(arena?new Color(.43f,.46f,.52f):enhanced?new Color(.46f,.50f,.55f):new Color(.52f,.55f,.48f)):baseEquator;
        RenderSettings.ambientGroundColor=value?(arena?new Color(.28f,.29f,.34f):enhanced?new Color(.35f,.38f,.43f):new Color(.30f,.32f,.25f)):baseGround;
        if(daylight)
        {
            // Daylight reaches shaded surfaces through the sky and bounced light.
            // Lift this fill instead of overexposing the sunlit parts of the scene.
            RenderSettings.ambientSkyColor=new Color(.66f,.74f,.84f);
            RenderSettings.ambientEquatorColor=new Color(.60f,.64f,.68f);
            RenderSettings.ambientGroundColor=new Color(.42f,.46f,.50f);
        }
        if(night)
        {
            RenderSettings.ambientSkyColor=new Color(.42f,.50f,.68f);
            RenderSettings.ambientEquatorColor=new Color(.34f,.41f,.53f);
            RenderSettings.ambientGroundColor=new Color(.24f,.30f,.40f);
        }
        if(value)
        {
            // Supply runtime SH explicitly; no baked probes or asynchronous GI refresh are required.
            authoredSky=RenderSettings.ambientSkyColor; authoredEquator=RenderSettings.ambientEquatorColor; authoredGround=RenderSettings.ambientGroundColor;
            ambientFillStrength=daylight?1.15f:.7f;
            ApplyAmbientPreferences();
        }
        else RenderSettings.ambientProbe=baseProbe;
        RenderSettings.fog=arena?false:value || baseFogEnabled; RenderSettings.fogMode=value?FogMode.Linear:baseFogMode;
        RenderSettings.fogColor=value?(arena?new Color(.30f,.37f,.49f):enhanced?new Color(.61f,.68f,.72f):new Color(.65f,.69f,.59f)):baseFog;
        RenderSettings.fogStartDistance=value?(arena?35:enhanced?50:42):baseFogStart;
        RenderSettings.fogEndDistance=value?(arena?110:enhanced?165:145):baseFogEnd;
        RenderSettings.fogDensity=baseFogDensity;
        if(night){RenderSettings.fogColor=new Color(.16f,.22f,.32f);RenderSettings.fogStartDistance=40;RenderSettings.fogEndDistance=150;}
        if(sun!=null)
        {
            sun.color=value?(arena?new Color(.95f,.97f,1):new Color(1,.93f,.82f)):baseSun;
            sun.intensity=value?(arena?1.3f:enhanced?1.55f:1.5f):baseIntensity;
            sun.shadowStrength=value?(daylight?.62f:.78f):baseShadowStrength;
            sun.transform.rotation=value?Quaternion.Euler(arena?new Vector3(48,-35,0):enhanced?new Vector3(35,-40,0):new Vector3(42,-28,0)):baseRotation;
            if(night){sun.color=new Color(.67f,.78f,1);sun.intensity=.8f;sun.shadowStrength=.60f;sun.transform.rotation=Quaternion.Euler(42,-35,0);}
        }
        if(value && skybox!=null)
        {
            if(skybox.HasProperty("_SkyTint")) skybox.SetColor("_SkyTint",arena?new Color(.34f,.41f,.55f):new Color(.50f,.56f,.63f));
            if(skybox.HasProperty("_Exposure")) skybox.SetFloat("_Exposure",night?.95f:arena?1f:1.1f);
        }
        RenderSettings.skybox=value && skybox!=null?skybox:baseSkybox;
        if(nightWayfinding!=null)nightWayfinding.gameObject.SetActive(night);
        if(villageLighting!=null)villageLighting.SetNight(night);
        foreach(var light in portalLights) if(light!=null) light.enabled=false;
        nextRefresh=0;
    }
    void Update()
    {
        // The runtime Inspector switch can compare both palettes, even paused.
        if(profile!=null && appliedEnhancedExplorationLighting!=EnhancedExplorationLighting) SetPresentation(applied);
        if(!applied || PlayerPauseMenu.BlocksGameplay || Time.timeScale<=0) return;
        VisualTime+=Time.deltaTime;
        if(portals==null) portals=FindObjectsByType<ExplorationSpawnPortal>();
        if(Time.time<nextRefresh) return; nextRefresh=Time.time+.2f;
        if(nightWayfinding!=null && nightWayfinding.gameObject.activeSelf)nightWayfinding.Refresh(player);
        if(villageLighting!=null)villageLighting.Refresh(player);
        for(int i=0;i<nearest.Length;i++) nearest[i]=null;
        if(player==null) return;
        foreach(var portal in portals)
        {
            if(portal==null || !portal.isActiveAndEnabled || portal.VisualOpenness<=.001f) continue;
            float distance=(portal.transform.position-player.position).sqrMagnitude;
            if(distance>35*35) continue;
            for(int i=0;i<nearest.Length;i++)
            {
                if(nearest[i]!=null && (nearest[i].transform.position-player.position).sqrMagnitude<=distance) continue;
                for(int j=nearest.Length-1;j>i;j--) nearest[j]=nearest[j-1]; nearest[i]=portal; break;
            }
        }
        for(int i=0;i<portalLights.Length;i++)
        {
            var light=portalLights[i]; var portal=nearest[i]; light.enabled=portal!=null;
            if(portal==null) continue;
            light.transform.position=portal.transform.position+Vector3.up*1.8f;
            light.color=player.GetComponent<PlayerRunSession>().EndlessEntrance==portal?new Color(.35f,.55f,1):new Color(1,.48f,.20f);
            light.intensity=(arena?1.7f:2.2f)*portal.VisualOpenness;
        }
    }
    void OnDestroy()
    {
        // Scene-scoped RenderSettings belong to Unity's loaded scene. Never restore them into the next scene.
        if(skybox!=null) Destroy(skybox);
        if(profile!=null) { foreach(var component in profile.components) Destroy(component); Destroy(profile); }
    }
}
