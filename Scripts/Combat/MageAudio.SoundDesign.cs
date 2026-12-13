using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class MageAudio
{
    public const string MainMenuScene="Assets/Scenes/MageMainMenu.unity";
    static float music=.5f;
    readonly AudioSource[] musicSources=new AudioSource[2];
    readonly float[] musicWeights=new float[2];
    readonly float[] appliedMusicVolumes={-1,-1};
    AudioClip[][] variants;
    int[] previousTake;
    int musicTarget=-1;
    string musicTrack;
    Scene audioScene;
    EndlessArenaController musicArena;
    AudioListener activeListener,menuListener;
    float combatMusicUntil,duck=1,nextListenerCheck;
    bool creditsOpen,loopsPaused;
    public static float Music { get { LoadSettings();return music; } }
    public string MusicTrack=>musicTrack;
    static bool SupportedScene(Scene scene)=>IsGameplay(scene)||scene.path==MainMenuScene;
    static bool IsStep(MageSound sound)=>sound==MageSound.Step||sound==MageSound.StepStone||sound==MageSound.StepWood;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void RegisterSceneAudio()
    {
        SceneManager.sceneLoaded-=AudioSceneLoaded;SceneManager.sceneLoaded+=AudioSceneLoaded;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartSceneAudio()=>Ensure();
    static void AudioSceneLoaded(Scene scene,LoadSceneMode mode)
    {
        if(mode!=LoadSceneMode.Single)return;
        if(!SupportedScene(scene)){if(instance!=null)Destroy(instance.gameObject);return;}
        Ensure()?.ConfigureScene(scene);
    }
    void InitializeSoundDesign()
    {
        music=Mathf.Clamp01(PlayerPrefs.GetFloat("MageAudio.Music",.5f));
        variants=new AudioClip[clips.Length][];previousTake=new int[clips.Length];
        for(int i=0;i<clips.Length;i++)
        {
            var list=new System.Collections.Generic.List<AudioClip>();if(clips[i]!=null)list.Add(clips[i]);
            for(int n=1;n<=3;n++){var clip=Resources.Load<AudioClip>("MageAudio/Variants/"+(MageSound)i+"_"+n);if(clip!=null)list.Add(clip);}
            variants[i]=list.ToArray();previousTake[i]=-1;
        }
        for(int i=0;i<2;i++)
        {
            musicSources[i]=MakeSource("Music crossfade "+i);musicSources[i].loop=true;musicSources[i].ignoreListenerPause=true;musicSources[i].priority=24;
        }
    }
    AudioClip Variant(int id)
    {
        var choices=variants[id];if(choices.Length==0)return clips[id];
        int next=variation.Next(choices.Length);
        if(choices.Length>1 && next==previousTake[id])next=(next+1+variation.Next(choices.Length-1))%choices.Length;
        previousTake[id]=next;return choices[next];
    }
    void ConfigureScene(Scene scene)
    {
        if(audioScene==scene)return;audioScene=scene;combatMusicUntil=0;creditsOpen=false;loopsPaused=false;activeListener=null;
        if(menuListener!=null)menuListener.enabled=scene.path==MainMenuScene;
        for(int i=0;i<18;i++){voices[i].Stop();remaining[i]=0;manualPaused[i]=false;}
        channel.Stop();channelId=-1;ambient.Stop();ambient.clip=null;
        if(IsGameplay(scene))
        {
            var sound=scene.path==PlayerRunSession.ArenaScene?MageSound.ArenaLoop:MageWorldTimeState.CurrentRun==MageTimeOfDay.Night?MageSound.NightLoop:MageSound.ForestLoop;
            ambient.clip=clips[(int)sound];if(ambient.clip!=null)ambient.Play();
        }
        musicArena=FindFirstObjectByType<EndlessArenaController>();
        ChooseMusic(scene.path==MainMenuScene?"Menu":"Exploration");AttachSceneLimiter();
    }
    void AttachSceneLimiter()
    {
        if(activeListener!=null && activeListener.isActiveAndEnabled)return;
        activeListener=null;
        foreach(var candidate in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            if(candidate.isActiveAndEnabled){activeListener=candidate;break;}
        if(activeListener==null && audioScene.path==MainMenuScene)
        {
            menuListener=gameObject.GetComponent<AudioListener>();
            if(menuListener==null)menuListener=gameObject.AddComponent<AudioListener>();
            menuListener.enabled=true;activeListener=menuListener;
        }
        if(activeListener!=null && activeListener.GetComponent<MageAudioLimiter>()==null)activeListener.gameObject.AddComponent<MageAudioLimiter>();
    }
    public static bool UI(MageSound sound=MageSound.MenuConfirm)=>Play(sound,Vector3.zero,MageAudioLane.Interface);
    void NotifyCombatSound(MageSound sound,MageAudioLane lane,Vector3 position)
    {
        if(lane==MageAudioLane.Interface)return;
        if(lane==MageAudioLane.World && activeListener!=null && (activeListener.transform.position-position).sqrMagnitude>30*30)return;
        switch(sound)
        {
            case MageSound.FireCast:case MageSound.IceCast:case MageSound.ArcaneCast:case MageSound.EnemyShot:
            case MageSound.PlayerHurt:case MageSound.EnemyHurt:case MageSound.BossRoar:case MageSound.LightningCast:
            case MageSound.DragonCast:case MageSound.GravityCast:case MageSound.VortexCast:case MageSound.PrisonCast:case MageSound.ThornCast:
            case MageSound.StoneCast:case MageSound.RootsCast:case MageSound.UltimateFire:case MageSound.UltimateFrost:case MageSound.UltimateArcane:
                combatMusicUntil=Time.time+6;break;
        }
    }
    void ChooseMusic(string name)
    {
        if(name==musicTrack)return;var clip=Resources.Load<AudioClip>("MageAudio/Music/"+name);if(clip==null)return;
        int next=musicTarget<0?0:1-musicTarget;
        for(int i=0;i<2;i++)if(musicSources[i].clip==clip){next=i;break;}
        if(musicSources[next].clip!=clip)
        {musicSources[next].Stop();musicSources[next].clip=clip;musicWeights[next]=0;musicSources[next].volume=0;appliedMusicVolumes[next]=0;musicSources[next].Play();}
        else if(!musicSources[next].isPlaying)musicSources[next].Play();
        musicTarget=next;musicTrack=name;
    }
    void ApplyMusicVolume()
    {
        for(int i=0;i<2;i++)if(musicSources[i]!=null)
        {
            float volume=.42f*(muted?0:master)*music*duck*Mathf.Sin(musicWeights[i]*Mathf.PI*.5f);
            if(appliedMusicVolumes[i]==volume)continue;
            appliedMusicVolumes[i]=volume;musicSources[i].volume=volume;
        }
    }
    void UpdateSoundDesign(bool blocked)
    {
        if(Time.unscaledTime>=nextListenerCheck){nextListenerCheck=Time.unscaledTime+1;AttachSceneLimiter();}
        if(IsGameplay(audioScene)&&!blocked)
            ChooseMusic(musicArena!=null&&musicArena.Phase==EndlessArenaController.ArenaPhase.Fighting||Time.time<combatMusicUntil?"Battle":"Exploration");
        duck=Mathf.MoveTowards(duck,IsGameplay(audioScene)&&blocked?.35f:1,Time.unscaledDeltaTime*2);
        for(int i=0;i<2;i++)
        {
            musicWeights[i]=Mathf.MoveTowards(musicWeights[i],i==musicTarget?1:0,Time.unscaledDeltaTime/1.8f);
            if(i!=musicTarget&&musicWeights[i]==0&&musicSources[i].isPlaying)musicSources[i].Stop();
        }
        ApplyMusicVolume();
    }
    public static void SetMusicVolume(float volume)
    {
        music=Mathf.Clamp01(volume);PlayerPrefs.SetFloat("MageAudio.Music",music);instance?.ApplyMusicVolume();
    }
    static void DrawAudioCredits()
    {
        var host=Ensure();if(host==null)return;
        if(GUILayout.Button(host.creditsOpen?RiftText.Get("guidecredits.hide_audio_credits"):RiftText.Get("guidecredits.audio_credits"),GUILayout.Height(30)))host.creditsOpen=!host.creditsOpen;
        if(host.creditsOpen)GUILayout.Label(RiftAudioCredits.Contents,new GUIStyle(GUI.skin.label){fontSize=13,wordWrap=true});
    }
}
