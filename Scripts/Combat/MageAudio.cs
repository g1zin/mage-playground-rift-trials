using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum MageSound
{
    ChargeFire,ChargeIce,ChargeArcane,FireCast,IceCast,ArcaneCast,FireImpact,IceImpact,ArcaneImpact,StoneImpact,
    StoneCast,RootsCast,Blink,ShieldCast,ShieldBlock,EnemyShot,EnemyDeath,PlayerHurt,PotionPickup,PotionDrink,
    PortalSpawn,PortalOpen,PortalSeal,UltimateFire,UltimateFrost,UltimateArcane,LevelUp,SkillLearn,WaveStart,
    Victory,Defeat,Step,Jump,Roll,MineTick,ForestLoop,ArenaLoop,FrostChannel,ArcaneChannel,
    ShieldBreak,EnemyHurt,EnemyAlert,EnemyAttack,FlyingAlert,FlyingDeath,BossRoar,BossDeath,BossLand,Land,
    MenuHover,MenuConfirm,MenuBack,MenuOpen,MenuClose,PageTurn,Equip,Checkpoint,
    LightningCast,LightningImpact,VortexCast,GravityCast,DragonCast,ThornCast,PrisonCast,NightLoop,StepStone,StepWood
}
public enum MageAudioLane { World,Feedback,Interface }

// Local to the two final-gameplay scenes; volume preferences are global, run state is untouched.
public sealed partial class MageAudio : MonoBehaviour
{
    public const int VoiceLimit=20;
    static MageAudio instance;
    static bool settingsLoaded;
    static float master=.8f,effects=.8f,ambience=.4f;
    static bool muted;
    readonly AudioSource[] voices=new AudioSource[VoiceLimit];
    readonly float[] remaining=new float[VoiceLimit],gain=new float[VoiceLimit];
    readonly bool[] manualPaused=new bool[VoiceLimit];
    AudioSource ambient,channel;
    AudioClip[] clips;
    float[] lastPlayed;
    System.Random variation;
    int channelId=-1;
    public int PlayedCount { get; private set; }
    public int ActiveVoices { get { int count=0; foreach(float time in remaining) if(time>0) count++; return count; } }
    public static MageAudio Current => instance;
    public static float Master => master;
    public static float Effects => effects;
    public static float Ambience => ambience;
    public static bool Muted => muted;
    public static bool IsGameplay(Scene scene) => scene.path==PlayerRunSession.ExplorationScene || scene.path==PlayerRunSession.ArenaScene;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance=null; settingsLoaded=false; }
    static void LoadSettings()
    {
        if(settingsLoaded) return; settingsLoaded=true;
        master=Mathf.Clamp01(PlayerPrefs.GetFloat("MageAudio.Master",.8f)); effects=Mathf.Clamp01(PlayerPrefs.GetFloat("MageAudio.Effects",.8f));
        ambience=Mathf.Clamp01(PlayerPrefs.GetFloat("MageAudio.Ambience",.4f)); muted=PlayerPrefs.GetInt("MageAudio.Muted",0)!=0;
    }
    public static MageAudio Ensure()
    {
        var scene=SceneManager.GetActiveScene(); if(!SupportedScene(scene)) return null;
        if(instance!=null) { instance.ConfigureScene(scene); return instance; }
        var root=new GameObject("Mage audio mix"); instance=root.AddComponent<MageAudio>(); return instance;
    }
    void Awake()
    {
        if(instance!=null && instance!=this){Destroy(gameObject);return;}
        instance=this;DontDestroyOnLoad(gameObject);LoadSettings(); variation=new System.Random(92137);
        int count=Enum.GetValues(typeof(MageSound)).Length; clips=new AudioClip[count]; lastPlayed=new float[count];
        for(int i=0;i<count;i++) { clips[i]=Resources.Load<AudioClip>("MageAudio/"+(MageSound)i); lastPlayed[i]=-10000; }
        for(int i=0;i<VoiceLimit;i++) voices[i]=MakeSource("SFX voice "+i);
        ambient=MakeSource("Scene ambience"); ambient.loop=true; ambient.spatialBlend=0;
        channel=MakeSource("Ultimate channel"); channel.loop=true; channel.spatialBlend=.6f;
        var listener=FindFirstObjectByType<AudioListener>();
        if(listener!=null && listener.GetComponent<MageAudioLimiter>()==null) listener.gameObject.AddComponent<MageAudioLimiter>();
        InitializeSoundDesign();ConfigureScene(SceneManager.GetActiveScene());ApplyVolumes();
    }
    AudioSource MakeSource(string name)
    {
        var node=new GameObject(name); node.transform.SetParent(transform,false);
        var source=node.AddComponent<AudioSource>(); source.playOnAwake=false; source.dopplerLevel=0;
        source.rolloffMode=AudioRolloffMode.Linear; source.minDistance=5; source.maxDistance=38;
        source.priority=160; return source;
    }
    public static bool Play(MageSound sound,Vector3 position,MageAudioLane lane=MageAudioLane.World,float strength=1)
    {
        bool ui=lane==MageAudioLane.Interface;
        if(!ui && (PlayerPauseMenu.BlocksGameplay || Time.timeScale<=0 || AudioListener.pause)) return false;
        var host=Ensure();if(host==null)return false;
        host.NotifyCombatSound(sound,lane,position);return host.Emit(sound,position,lane,strength);
    }
    bool Emit(MageSound sound,Vector3 position,MageAudioLane lane,float strength)
    {
        int id=(int)sound; if(id<0 || id>=clips.Length || clips[id]==null || muted || master<=0 || effects<=0) return false;
        float now=Time.unscaledTime;
        float gap=IsStep(sound)?.1f:sound==MageSound.EnemyHurt?.12f:sound==MageSound.BossRoar?1.5f:sound==MageSound.MenuHover?.09f:.045f;
        if(now-lastPlayed[id]<gap) return false;
        if(lane==MageAudioLane.World)
        {
            var listener=activeListener;
            if(listener!=null && (listener.transform.position-position).sqrMagnitude>38*38) return false;
        }
        int first=lane==MageAudioLane.World?0:lane==MageAudioLane.Feedback?14:18;
        int end=lane==MageAudioLane.World?14:lane==MageAudioLane.Feedback?18:20;
        int priority=lane==MageAudioLane.World?IsStep(sound)?220:sound==MageSound.BossRoar||sound==MageSound.BossDeath?70:140:40;
        int selected=-1;
        for(int i=first;i<end;i++) if(remaining[i]<=0) { selected=i; break; }
        if(selected<0)
        {
            if(lane==MageAudioLane.World)
            {
                for(int i=first;i<end;i++)if(voices[i].priority>priority && (selected<0||voices[i].priority>voices[selected].priority))selected=i;
                if(selected<0)return false;
            }
            else {selected=first;for(int i=first+1;i<end;i++)if(remaining[i]<remaining[selected])selected=i;}
        }
        var source=voices[selected]; source.Stop(); source.transform.position=position;
        source.clip=Variant(id); source.spatialBlend=lane==MageAudioLane.World?1:0; source.ignoreListenerPause=lane==MageAudioLane.Interface;
        source.priority=priority; source.pitch=(float)(.97+variation.NextDouble()*.06);
        gain[selected]=Mathf.Clamp01(strength)*(IsStep(sound)?.28f:sound==MageSound.MenuHover?.2f:sound==MageSound.ChargeFire||sound==MageSound.ChargeIce||sound==MageSound.ChargeArcane?.32f:lane==MageAudioLane.Interface?.46f:.65f);
        remaining[selected]=source.clip.length/source.pitch+.04f; manualPaused[selected]=false;
        source.volume=gain[selected]*master*effects; source.Play(); lastPlayed[id]=now; PlayedCount++; return true;
    }
    public static void Channel(MageSound? sound,Vector3 position)
    {
        if(instance==null) return;
        int id=sound.HasValue?(int)sound.Value:-1;
        if(id>=0)instance.channel.transform.position=position;
        if(instance.channelId==id) return;
        instance.channel.Stop(); instance.channelId=id;
        if(id<0 || id>=instance.clips.Length) return;
        instance.channel.clip=instance.clips[id]; if(instance.channel.clip!=null) instance.channel.Play();
    }
    public static void SetSettings(float general,float sfx,float environment,bool mute)
    {
        LoadSettings(); master=Mathf.Clamp01(general); effects=Mathf.Clamp01(sfx); ambience=Mathf.Clamp01(environment); muted=mute;
        PlayerPrefs.SetFloat("MageAudio.Master",master); PlayerPrefs.SetFloat("MageAudio.Effects",effects);
        PlayerPrefs.SetFloat("MageAudio.Ambience",ambience); PlayerPrefs.SetInt("MageAudio.Muted",muted?1:0);
        instance?.ApplyVolumes();
    }
    public static void SaveSettings() { if(settingsLoaded) PlayerPrefs.Save(); }
    void ApplyVolumes()
    {
        float scale=muted?0:master;
        for(int i=0;i<VoiceLimit;i++) voices[i].volume=gain[i]*scale*effects;
        ambient.volume=.55f*scale*ambience; channel.volume=.3f*scale*effects;ApplyMusicVolume();
    }
    void Update()
    {
        bool blocked=PlayerPauseMenu.BlocksGameplay || Time.timeScale<=0 || AudioListener.pause;
        for(int i=0;i<VoiceLimit;i++)
        {
            if(remaining[i]<=0) continue;
            bool freeze=blocked && !voices[i].ignoreListenerPause;
            if(freeze) { if(!manualPaused[i]) { voices[i].Pause(); manualPaused[i]=true; } continue; }
            if(manualPaused[i]) { voices[i].UnPause(); manualPaused[i]=false; }
            remaining[i]-=Time.unscaledDeltaTime;
            if(remaining[i]<=0) voices[i].Stop();
        }
        if(blocked!=loopsPaused)
        {
            loopsPaused=blocked;
            if(blocked) { ambient.Pause(); channel.Pause(); }
            else { if(ambient.clip!=null) ambient.UnPause(); if(channelId>=0) channel.UnPause(); }
        }
        UpdateSoundDesign(blocked);
    }
    public static void DrawSettings(bool showHeading=true)
    {
        LoadSettings(); if(showHeading)GUILayout.Label(RiftText.Get("interface.audio"),new GUIStyle(GUI.skin.label){fontSize=22});
        float general=Slider(RiftText.Get("interface.master_volume"),master),sfx=Slider(RiftText.Get("interface.effects"),effects),environment=Slider(RiftText.Get("interface.ambience"),ambience),scoreVolume=Slider(RiftText.Get("interface.music"),Music);
        bool mute=GUILayout.Toggle(muted,RiftText.Get("interface.mute_all_sounds"));
        if(general!=master || sfx!=effects || environment!=ambience || mute!=muted) SetSettings(general,sfx,environment,mute);
        if(scoreVolume!=Music)SetMusicVolume(scoreVolume);
        if(GUILayout.Button(RiftText.Get("interface.test_sound"),GUILayout.Height(30))) Play(MageSound.PotionPickup,Vector3.zero,MageAudioLane.Interface);
        DrawAudioCredits();
    }
    static float Slider(string label,float value)
    {
        GUILayout.Label(label+" / "+Mathf.RoundToInt(value*100)+"%"); return GUILayout.HorizontalSlider(value,0,1);
    }
    void OnApplicationQuit() => SaveSettings();
    void OnDestroy() { if(instance==this) instance=null; }
}
