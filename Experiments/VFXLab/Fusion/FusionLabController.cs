using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VFXLab.Fusion
{
    [DisallowMultipleComponent]
    public sealed class FusionLabController : MonoBehaviour
    {
        public const string ScenePath = "Assets/Experiments/VFXLab/VFXLab_Firebolt.unity";
        public FusionCatalog catalog;
        public FireballVFXDemo originalDemo;
        public Transform launchPoint;
        public Material probeMaterial, effectMaterial;
        [Range(1,15)] public int powerLevel = 1;
        public bool fusionMode = true;
        public int first = FusionCatalog.Fire, second = FusionCatalog.Rock;
        public bool Automatic;
        public FusionLabCast ActiveCast { get; private set; }
        public IReadOnlyList<FusionLabTarget> Targets => probes;
        readonly List<FusionLabTarget> probes = new List<FusionLabTarget>();
        GameObject instruments;
        Vector2 recipesScroll, ingredientsScroll;
        string search = "", message = "";
        bool compact, previousMode, originalEnabled;
        bool walkingProbes;
        float nextCast;
        public static readonly Vector3 Ground = new Vector3(1.4f,.08f,0);

        void Start()
        {
            if (gameObject.scene.path != ScenePath || catalog == null || !catalog.Validate(out _))
            { enabled = false; return; }
            originalEnabled = originalDemo != null && originalDemo.enabled;
            if (originalDemo != null) { originalDemo.SetAutomatic(false); originalDemo.ClearEffects(); }
            CreateProbes(); previousMode = !fusionMode; ApplyMode();
        }
        void CreateProbes()
        {
            instruments = new GameObject("Fusion lab probes - runtime only"); instruments.transform.SetParent(transform, false);
            var offsets = new[]{Vector3.zero,new Vector3(1.4f,0,1.1f),new Vector3(-1.3f,0,-1.2f),
                new Vector3(3.8f,0,1.4f),new Vector3(-3.4f,0,-1.7f),new Vector3(0,0,2),new Vector3(0,0,-2)};
            for (int i = 0; i < offsets.Length; i++)
            {
                var node = GameObject.CreatePrimitive(PrimitiveType.Capsule); node.name = i == 5 ? "Boss resistance probe" : i == 6 ? "Shield resistance probe" : "Fusion target " + (i+1);
                node.transform.SetParent(instruments.transform, false); node.transform.position = Ground + offsets[i] + Vector3.up * .8f;
                node.transform.localScale = new Vector3(.45f,.8f,.45f); node.GetComponent<Collider>().isTrigger = true;
                node.GetComponent<Renderer>().sharedMaterial = probeMaterial;
                var probe = node.AddComponent<FusionLabTarget>(); probe.boss = i == 5; probe.shielded = i == 6;
                probe.Initialize(300, i == 5 ? new Color(.7f,.2f,.65f) : new Color(.8f,.65f,.3f));
                probe.CasterPoint = launchPoint.position; probes.Add(probe);
            }
        }
        void ApplyMode()
        {
            if (previousMode == fusionMode) return;
            Clear(); if (originalDemo != null) { originalDemo.ClearEffects(); originalDemo.SetAutomatic(false); originalDemo.enabled = !fusionMode; }
            if (instruments != null) instruments.SetActive(fusionMode);
            previousMode = fusionMode;
        }
        public void Clear()
        {
            if (ActiveCast != null) { ActiveCast.gameObject.SetActive(false); Destroy(ActiveCast.gameObject); ActiveCast = null; }
            foreach (var probe in probes) if (probe != null) probe.ResetProbe();
        }
        public FusionLabCast Cast()
        {
            var recipe = catalog.Find(first, second);
            if (!fusionMode || recipe == null || launchPoint == null) return null;
            Clear();
            var node = new GameObject("Fusion / " + recipe.id); node.transform.SetParent(instruments.transform, false);
            ActiveCast = node.AddComponent<FusionLabCast>();
            ActiveCast.Initialize(catalog, recipe, powerLevel, launchPoint.position, Ground, probes, effectMaterial);
            nextCast = Time.time + FusionLabCast.Duration + .5f;
            message = recipe.title + " / nível " + powerLevel; return ActiveCast;
        }
        public void Select(int a, int b)
        {
            if (a < 0 || b < 0 || a >= catalog.ingredients.Length || b >= catalog.ingredients.Length || a == b) return;
            Automatic = false; Clear(); first = a; second = b;
        }
        void Update()
        {
            ApplyMode();
            if (!fusionMode) return;
            if (Keyboard.current?.f2Key.wasPressedThisFrame == true) compact = !compact;
            if (Keyboard.current?.spaceKey.wasPressedThisFrame == true) { Automatic = false; Cast(); }
            bool left = Keyboard.current?.leftArrowKey.wasPressedThisFrame == true;
            bool right = Keyboard.current?.rightArrowKey.wasPressedThisFrame == true;
            if (left || right)
            {
                int index = System.Array.IndexOf(catalog.recipes,catalog.Find(first,second));
                var next = catalog.recipes[index < 0 ? (left ? catalog.recipes.Length-1 : 0) :
                    (index + catalog.recipes.Length + (left ? -1 : 1)) % catalog.recipes.Length];
                Select(next.first,next.second);
            }
            if (Automatic && (ActiveCast == null || Time.time >= nextCast)) Cast();
        }
        void OnGUI()
        {
            if (catalog == null) return;
            // Separate selector from the existing pixel-preview controls at the bottom.
            float scale = Mathf.Min(Screen.width / 1100f, Screen.height / 720f);
            var matrix = GUI.matrix; GUI.matrix = Matrix4x4.Scale(Vector3.one * Mathf.Max(.45f,scale));
            if (GUI.Button(new Rect(20, 8, 430, 28), fusionMode ? "LAB / FUSÕES — voltar às magias originais" : "LAB / abrir fusões selecionadas"))
            { fusionMode = !fusionMode; Automatic = false; ApplyMode(); }
            if (!fusionMode) { GUI.matrix = matrix; return; }
            if (GUI.Button(new Rect(460,8,175,28), compact ? "Abrir painel [F2]" : "Ocultar painel [F2]")) compact = !compact;
            if (!compact)
            {
                GUILayout.BeginArea(new Rect(20,44,420,620),GUI.skin.box);
                GUILayout.Label("RIFT / LABORATÓRIO DE FUSÕES");
                GUILayout.Label(catalog.recipes.Length + " fusões selecionadas · duas magias viram uma");
                GUILayout.BeginHorizontal(); GUILayout.Label("Poder: " + powerLevel, GUILayout.Width(80));
                int newLevel = Mathf.RoundToInt(GUILayout.HorizontalSlider(powerLevel,1,15));
                if (newLevel != powerLevel) { powerLevel = newLevel; Automatic = false; Clear(); }
                GUILayout.EndHorizontal();
                bool moving = GUILayout.Toggle(walkingProbes,"Sondas avançam para testar lentidão e controle");
                if (moving != walkingProbes)
                {
                    walkingProbes = moving; foreach (var probe in probes) probe.WalkToCaster = moving;
                    Automatic = false; Clear();
                }
                var labels = catalog.ingredients.Select(s=>s.title).ToArray();
                ingredientsScroll = GUILayout.BeginScrollView(ingredientsScroll,GUILayout.Height(205));
                GUILayout.Label("Ingrediente A"); int a = GUILayout.SelectionGrid(first,labels,3);
                GUILayout.Label("Ingrediente B"); int b = GUILayout.SelectionGrid(second,labels,3);
                if (a != first || b != second)
                {
                    if (a == b) message = "Escolha duas magias diferentes.";
                    else Select(a,b);
                }
                GUILayout.EndScrollView();
                var recipe = catalog.Find(first,second);
                GUILayout.Label(recipe != null ? recipe.title : "Este par ainda não possui uma fusão projetada.");
                GUILayout.Label(recipe != null ? recipe.description : "Escolha outro ingrediente ou uma receita abaixo.", new GUIStyle(GUI.skin.label){wordWrap=true});
                if (recipe != null) GUILayout.Label("Dano base: " + (recipe.baseDamage*(1+.18f*(powerLevel-1))).ToString("F1") +
                    " · CD proposto: " + recipe.cooldown.ToString("F0") + "s");
                GUILayout.BeginHorizontal();
                GUI.enabled = recipe != null;
                if (GUILayout.Button("Conjurar")) { Automatic = false; Cast(); }
                if (GUILayout.Button(Automatic ? "Parar auto" : "Repetir")) Automatic = !Automatic;
                GUI.enabled = true;
                if (GUILayout.Button("Limpar")) { Automatic = false; Clear(); }
                GUILayout.EndHorizontal();
                GUILayout.Label("Fusões disponíveis / pesquisar:"); search = GUILayout.TextField(search);
                recipesScroll = GUILayout.BeginScrollView(recipesScroll,GUILayout.Height(125));
                foreach (var item in catalog.recipes)
                {
                    string label = item.title + "  [" + catalog.ingredients[item.first].title + " + " + catalog.ingredients[item.second].title + "]";
                    if (!string.IsNullOrEmpty(search) && label.IndexOf(search,System.StringComparison.OrdinalIgnoreCase)<0) continue;
                    if (GUILayout.Button(label)) Select(item.first,item.second);
                }
                GUILayout.EndScrollView(); GUILayout.Label(message);
                GUILayout.EndArea();
            }
            if (!compact) {
            GUILayout.BeginArea(new Rect(Screen.width / Mathf.Max(.45f,scale)-330,300,310,275),GUI.skin.box);
            GUILayout.Label("SONDAS / valores de laboratório");
            foreach (var probe in probes) if (probe != null)
                GUILayout.Label(probe.name.Replace("Fusion target ","Alvo ") + ": " + probe.Health.ToString("F0") + " / " + probe.Status);
            if (ActiveCast != null)
                GUILayout.Label("Eventos: " + ActiveCast.DamageEvents + " · Bloqueios: " + ActiveCast.Blocks +
                    "\nConduções: " + ActiveCast.ChainHops + " · Vida conjurador: " + ActiveCast.CasterHealth.ToString("F0"));
            GUILayout.Label("Espaço: conjurar · Setas: receita\nP: filtro pixel · [ / ]: escala · F2: painel");
            GUILayout.EndArea(); }
            GUI.matrix = matrix;
        }
        void OnDestroy()
        {
            if (originalDemo != null) originalDemo.enabled = originalEnabled;
            if (instruments != null) Destroy(instruments);
        }
    }
}
