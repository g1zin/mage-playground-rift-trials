using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

// Presentation only. Gameplay identities, snapshots and input bindings never pass through this service.
public static class RiftText
{
    public const string PreferenceKey="Mage.Localization.Locale.v1";
    public static readonly string[] Collections={"Interface","Gameplay","Content","GuideCredits"};
    static readonly Dictionary<string,string>[] text={new Dictionary<string,string>(StringComparer.Ordinal),new Dictionary<string,string>(StringComparer.Ordinal)};
    static readonly Dictionary<string,string> aliases=new Dictionary<string,string>(StringComparer.Ordinal);
    static readonly Dictionary<string[],string[][]> lists=new Dictionary<string[],string[][]>();
    static readonly HashSet<string> missing=new HashSet<string>();
    static readonly CultureInfo portuguese=CultureInfo.GetCultureInfo("pt-BR"),english=CultureInfo.GetCultureInfo("en");
    static bool initialized,initializing;
    static string code="en";
    public static string LocaleCode=>code;
    public static bool IsEnglish=>code=="en";
    public static CultureInfo Culture=>IsEnglish?english:portuguese;
    public static IReadOnlyCollection<string> MissingKeys=>missing;
    public static event Action Changed;
    [Serializable] sealed class AliasFile { public Alias[] aliases; }
    [Serializable] sealed class Alias { public string source,key; }

    public static string SelectInitialCode(string saved,bool systemPortuguese) => saved=="pt-BR"||saved=="en" ? saved : systemPortuguese?"pt-BR":"en";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        LocalizationSettings.SelectedLocaleChanged-=LocaleChanged;
        initialized=initializing=false;code="en";Changed=null;missing.Clear();aliases.Clear();lists.Clear();text[0].Clear();text[1].Clear();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Initialize()
    {
        if(initialized||initializing)return;
        initializing=true;
        try
        {
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            foreach(var localeCode in new[]{"pt-BR","en"})
            {
                var locale=LocalizationSettings.AvailableLocales.GetLocale(localeCode);
                if(locale==null)throw new InvalidOperationException("Missing configured locale "+localeCode);
                var target=text[localeCode=="en"?1:0];
                foreach(var collection in Collections)
                {
                    var table=LocalizationSettings.StringDatabase.GetTableAsync(collection,locale).WaitForCompletion();
                    if(table==null)throw new InvalidOperationException("Missing localization table "+collection+" / "+localeCode);
                    foreach(var entry in table.Values)
                    {
                        string key=table.SharedData.GetKey(entry.KeyId);
                        if(string.IsNullOrEmpty(key)||string.IsNullOrEmpty(entry.Value)||target.ContainsKey(key))throw new InvalidOperationException("Invalid localization entry "+key);
                        target.Add(key,entry.Value);
                    }
                }
            }
            var source=Resources.Load<TextAsset>("Localization/Aliases");
            if(source==null)throw new InvalidOperationException("Missing localization presentation mappings");
            foreach(var alias in JsonUtility.FromJson<AliasFile>(source.text).aliases)aliases[alias.source]=alias.key;
            // Bindings for labels created once also recognize an already rendered table value.
            // This exact index is a compatibility adapter, never a gameplay identity or a translation key.
            foreach(var table in text)foreach(var pair in table)if(!aliases.ContainsKey(pair.Value))aliases.Add(pair.Value,pair.Key);
            code=SelectInitialCode(PlayerPrefs.GetString(PreferenceKey,""),Application.systemLanguage==SystemLanguage.Portuguese);
            initialized=true;
            LocalizationSettings.SelectedLocale=LocalizationSettings.AvailableLocales.GetLocale(code);
            LocalizationSettings.SelectedLocaleChanged+=LocaleChanged;
        }
        finally {initializing=false;}
    }
    static void LocaleChanged(Locale locale)
    {
        string next=locale?.Identifier.Code;
        if(!initialized||next==code||next!="en"&&next!="pt-BR")return;
        code=next;Changed?.Invoke();
    }
    public static void Select(string next)
    {
        if(next!="pt-BR"&&next!="en")throw new ArgumentException("Unsupported locale",nameof(next));
        Initialize();
        // Only this dedicated preference is written. No checkpoint, audio or binding resets.
        PlayerPrefs.SetString(PreferenceKey,next);PlayerPrefs.Save();
        if(code==next)return;
        code=next;LocalizationSettings.SelectedLocale=LocalizationSettings.AvailableLocales.GetLocale(next);Changed?.Invoke();
    }
    public static string Get(string key)
    {
        if(string.IsNullOrEmpty(key))return "";
        if(!initialized)Initialize();
        if(text[IsEnglish?1:0].TryGetValue(key,out var value))return value;
        if(missing.Add(key))Debug.LogError("Missing localization entry: "+key);
        return IsEnglish?"Text unavailable.":"Texto indisponível.";
    }
    public static string Format(string key,params object[] arguments)=>string.Format(Culture,Get(key),arguments);
    public static string Content(string source)
    {
        if(string.IsNullOrEmpty(source))return source??"";
        if(!initialized)Initialize();
        return aliases.TryGetValue(source,out var key)?Get(key):source;
    }
    public static string FromAsset(string source)
    {
        if(string.IsNullOrEmpty(source))return source;
        if(!initialized)Initialize();
        if(aliases.TryGetValue(source,out var key))return Get(key);
        if(missing.Add("asset:"+source))Debug.LogError("Unmapped serialized player text: "+source);
        return Get("localization.unavailable");
    }
    public static string Resolve(string keyOrSource)
    {
        if(string.IsNullOrEmpty(keyOrSource))return "";
        if(!initialized)Initialize();
        return text[0].ContainsKey(keyOrSource)?Get(keyOrSource):Content(keyOrSource);
    }
    public static string SourceKey(string rendered)
    {
        if(string.IsNullOrEmpty(rendered))return rendered;
        return aliases.TryGetValue(rendered,out var key)?key:rendered;
    }
    public static string InternalName(string rendered)
    {
        var key=SourceKey(rendered);return key!=null&&text[0].TryGetValue(key,out var value)?value:rendered;
    }
    public static string[] List(string[] keys)
    {
        if(!lists.TryGetValue(keys,out var translated))
        {
            if(!initialized)Initialize();
            translated=new string[2][];
            for(int lang=0;lang<2;lang++){translated[lang]=new string[keys.Length];for(int i=0;i<keys.Length;i++)translated[lang][i]=text[lang][keys[i]];}
            lists.Add(keys,translated);
        }
        return translated[IsEnglish?1:0];
    }
    public static void DrawSelector()
    {
        GUILayout.Label(Get("settings.language.label"));
        GUILayout.BeginHorizontal();
        bool pt=GUILayout.Toggle(!IsEnglish,Get("settings.language.portuguese"),GUI.skin.button);
        bool en=GUILayout.Toggle(IsEnglish,Get("settings.language.english"),GUI.skin.button);
        GUILayout.EndHorizontal();
        if(pt&&IsEnglish)Select("pt-BR");else if(en&&!IsEnglish)Select("en");
    }
    public static void Bind(Text target,Func<string> getter)
    {
        var binding=target.GetComponent<RiftLocalizedLabel>()??target.gameObject.AddComponent<RiftLocalizedLabel>();binding.Configure(getter,false);
    }
    public static void BindInitial(Text target,string source)
    {
        if(string.IsNullOrEmpty(source))return;
        if(!initialized)Initialize();
        if(aliases.TryGetValue(source,out var key))
        {
            var binding=target.GetComponent<RiftLocalizedLabel>()??target.gameObject.AddComponent<RiftLocalizedLabel>();binding.Configure(()=>Get(key),true);
        }
    }
}

[Serializable]
public sealed class RiftStartupLocaleSelector : IStartupLocaleSelector
{
    public Locale GetStartupLocale(ILocalesProvider availableLocales)=>availableLocales.GetLocale(RiftText.SelectInitialCode(PlayerPrefs.GetString(RiftText.PreferenceKey,""),Application.systemLanguage==SystemLanguage.Portuguese));
}
